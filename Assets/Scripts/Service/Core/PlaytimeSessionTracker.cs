using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [Core Service] Theo dõi thời gian chơi thực tế (foreground playtime) và phiên chơi (session)
/// trên Client, gửi nhịp heartbeat định kỳ lên Cloud Function <c>recordPlaytimeHeartbeat</c>.
/// Tự động tạm dừng khi ẩn ứng dụng/mất focus, tách phiên mới nếu ẩn quá 5 phút,
/// và xả dữ liệu còn tồn khi chuyển server, đăng xuất hoặc thoát game.
/// </summary>
public class PlaytimeSessionTracker : MonoBehaviour
{
    private const float HeartbeatIntervalSeconds = 180f;
    private const float FpsRecordIntervalSeconds = 30f;
    private const float MinFlushSeconds = 5f;
    private const float SessionTimeoutSeconds = 300f;
    private const float MaxFrameDeltaSeconds = 2f;
    private const float MaxValidFpsFrameDeltaSeconds = 0.25f;
    private const float MaxPendingCarryoverSeconds = 600f;
    private const float MaxValidFps = 300f;
    private const int WarmupFramesAfterTransition = 3;

    private static PlaytimeSessionTracker instance;

    public static bool HasInstance => instance != null;

    public static PlaytimeSessionTracker Instance
    {
        get
        {
            if (instance == null && Application.isPlaying)
            {
                instance = FindAnyObjectByType<PlaytimeSessionTracker>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[PlaytimeSessionTracker]");
                    instance = go.AddComponent<PlaytimeSessionTracker>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    private bool isTracking;
    private bool isPaused;
    private bool isFocused = true;
    private bool isAppInForeground = true;
    private bool isFlushing;

    private string trackedUid = "";
    private string trackedServerId = "";
    private string sessionId = "";

    private float pendingSeconds;
    private float sessionElapsedSeconds;
    private float pausedAtRealtime;

    // ── Biến đếm & ghi nhận FPS trung bình dưới local mỗi 30 giây ────────────
    private int fpsWindowFrames;
    private float fpsWindowSeconds;
    private float pendingFpsWeightedSum;
    private float pendingFpsWeightSeconds;
    private float sessionFpsWeightedSum;
    private float sessionFpsWeightSeconds;
    private int warmupSkipFrames;

    [Header("── Local FPS Stats (Cập nhật mỗi 30s) ──")]
    [SerializeField] private string currentPlatformCategory = "pc";
    [SerializeField] private float lastRecordedWindowFps;
    [SerializeField] private float sessionAverageFps;

    public string CurrentPlatformCategory => currentPlatformCategory;
    public float LastRecordedWindowFps => lastRecordedWindowFps;
    public float SessionAverageFps => sessionAverageFps;

    private PlayerSessionManager subscribedSessionManager;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapOnLoad()
    {
        if (Application.isPlaying)
        {
            _ = Instance;
        }
    }

    /// <summary>
    /// Bắt đầu hoặc tiếp tục phiên theo dõi thời gian chơi nếu người chơi đã đăng nhập và nạp dữ liệu xong.
    /// </summary>
    public static void EnsureAndStartSession()
    {
        if (!Application.isPlaying) return;

        string uid = FirebaseAuthService.Instance != null && FirebaseAuthService.Instance.CurrentUser != null
            ? FirebaseAuthService.Instance.CurrentUser.UserId
            : (PlayerDataManager.Instance != null ? PlayerDataManager.Instance.CurrentUserId : "");

        if (string.IsNullOrEmpty(uid)) return;

        string serverId = PlayerSessionManager.Instance != null
            ? PlayerSessionManager.Instance.CurrentServerId
            : "server-1";

        Instance.StartOrResumeSession(uid, serverId);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TrySubscribeServerChanged();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        if (subscribedSessionManager != null)
        {
            subscribedSessionManager.OnServerChanged -= HandleServerChanged;
            subscribedSessionManager = null;
        }

        if (instance == this)
        {
            instance = null;
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        warmupSkipFrames = WarmupFramesAfterTransition;
    }

    private void TrySubscribeServerChanged()
    {
        if (subscribedSessionManager != null) return;
        if (PlayerSessionManager.Instance != null)
        {
            subscribedSessionManager = PlayerSessionManager.Instance;
            subscribedSessionManager.OnServerChanged += HandleServerChanged;
        }
    }

    private void HandleServerChanged(ServerInfo newServer)
    {
        if (!isTracking || newServer == null || string.IsNullOrEmpty(newServer.ServerId)) return;
        if (string.Equals(trackedServerId, newServer.ServerId, StringComparison.OrdinalIgnoreCase)) return;

        StartOrResumeSession(trackedUid, newServer.ServerId);
    }

    /// <summary>
    /// Khởi tạo phiên theo dõi cho cặp UID + ServerId hiện tại.
    /// </summary>
    public void StartOrResumeSession(string uid, string serverId)
    {
        if (string.IsNullOrEmpty(uid)) return;

        string cleanServerId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim();
        TrySubscribeServerChanged();

        if (isTracking &&
            string.Equals(trackedUid, uid, StringComparison.Ordinal) &&
            string.Equals(trackedServerId, cleanServerId, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrEmpty(sessionId))
        {
            return;
        }

        if (isTracking && !string.IsNullOrEmpty(trackedUid) && pendingSeconds >= MinFlushSeconds)
        {
            if (FirebaseAuthService.Instance != null &&
                FirebaseAuthService.Instance.CurrentUser != null &&
                string.Equals(FirebaseAuthService.Instance.CurrentUser.UserId, trackedUid, StringComparison.Ordinal))
            {
                FlushNow(isSessionEnd: true);
            }
        }

        trackedUid = uid;
        trackedServerId = cleanServerId;
        currentPlatformCategory = ResolvePlatformCategory();
        sessionId = CreateSessionId();
        pendingSeconds = 0f;
        sessionElapsedSeconds = 0f;
        pausedAtRealtime = 0f;
        ResetFpsCounters();
        warmupSkipFrames = WarmupFramesAfterTransition;
        isTracking = true;
    }

    /// <summary>
    /// Xả nốt thời gian chơi chưa gửi và kết thúc phiên hiện tại (gọi trước khi Auth SignOut).
    /// </summary>
    public void EndSessionAndFlush()
    {
        if (!isTracking) return;

        FlushNow(isSessionEnd: true);

        isTracking = false;
        trackedUid = "";
        trackedServerId = "";
        sessionId = "";
        pendingSeconds = 0f;
        sessionElapsedSeconds = 0f;
        pausedAtRealtime = 0f;
        ResetFpsCounters();
    }

    private void Update()
    {
        if (!isTracking || !isAppInForeground) return;

        if (FirebaseAuthService.Instance == null ||
            FirebaseAuthService.Instance.CurrentUser == null ||
            PlayerDataManager.Instance == null ||
            !PlayerDataManager.Instance.IsDataLoaded)
        {
            return;
        }

        float rawDt = Time.unscaledDeltaTime;
        float dt = Mathf.Min(rawDt, MaxFrameDeltaSeconds);
        if (dt <= 0f) return;

        pendingSeconds += dt;
        sessionElapsedSeconds += dt;

        // Bỏ qua các frame chuyển scene / resume / giật cục (> 0.25s) để không kéo tụt FPS trung bình
        if (warmupSkipFrames > 0)
        {
            warmupSkipFrames--;
        }
        else if (rawDt > 0.0005f && rawDt <= MaxValidFpsFrameDeltaSeconds)
        {
            // Gom mẫu khung hình dưới local; cứ mỗi 30s mới ghi nhận lại FPS trung bình mới
            fpsWindowFrames++;
            fpsWindowSeconds += rawDt;
            if (fpsWindowSeconds >= FpsRecordIntervalSeconds)
            {
                CommitFpsSampleWindow();
            }
        }

        if (!isFlushing && pendingSeconds >= HeartbeatIntervalSeconds)
        {
            FlushNow(isSessionEnd: false);
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        isPaused = pauseStatus;
        EvaluateForegroundState();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        isFocused = hasFocus;
        EvaluateForegroundState();
    }

    private void OnApplicationQuit()
    {
        if (isTracking && pendingSeconds >= MinFlushSeconds)
        {
            FlushNow(isSessionEnd: true);
        }
    }

    private void EvaluateForegroundState()
    {
        bool nextForeground = !isPaused && isFocused;
        if (nextForeground == isAppInForeground) return;

        isAppInForeground = nextForeground;

        if (!nextForeground)
        {
            pausedAtRealtime = Time.realtimeSinceStartup;
            if (isTracking && pendingSeconds >= MinFlushSeconds)
            {
                FlushNow(isSessionEnd: false);
            }
        }
        else
        {
            warmupSkipFrames = WarmupFramesAfterTransition;
            if (isTracking && pausedAtRealtime > 0f)
            {
                float awaySeconds = Time.realtimeSinceStartup - pausedAtRealtime;
                if (awaySeconds >= SessionTimeoutSeconds)
                {
                    sessionId = CreateSessionId();
                    sessionElapsedSeconds = 0f;
                    ResetFpsCounters();
                }
            }
            pausedAtRealtime = 0f;
        }
    }

    private void FlushNow(bool isSessionEnd)
    {
        if (!isTracking || string.IsNullOrEmpty(trackedUid) || string.IsNullOrEmpty(sessionId))
        {
            return;
        }

        int deltaToSend = Mathf.FloorToInt(pendingSeconds);
        if (deltaToSend < (int)MinFlushSeconds) return;

        if (FirebaseAuthService.Instance == null || FirebaseAuthService.Instance.CurrentUser == null)
        {
            return;
        }

        pendingSeconds = Mathf.Max(0f, pendingSeconds - deltaToSend);

        // Chốt phần mẫu FPS còn lại (>= 5s) trước khi gửi heartbeat để phiên ngắn vẫn có số liệu FPS
        if (fpsWindowSeconds >= MinFlushSeconds && fpsWindowFrames > 0)
        {
            CommitFpsSampleWindow();
        }

        float sentFpsWeightedSum = pendingFpsWeightedSum;
        float sentFpsWeightSeconds = pendingFpsWeightSeconds;
        float avgFpsToSend = sentFpsWeightSeconds > 0f
            ? Mathf.Clamp(Mathf.Round((sentFpsWeightedSum / sentFpsWeightSeconds) * 10f) / 10f, 1f, MaxValidFps)
            : 0f;
        int fpsSampleSecToSend = Mathf.FloorToInt(sentFpsWeightSeconds);

        pendingFpsWeightedSum = 0f;
        pendingFpsWeightSeconds = 0f;

        string targetServerId = string.IsNullOrEmpty(trackedServerId) ? "server-1" : trackedServerId;
        string targetSessionId = sessionId;
        int elapsedSec = Mathf.FloorToInt(sessionElapsedSeconds);
        string platformCategory = ResolvePlatformCategory();
        currentPlatformCategory = platformCategory;

        PlaytimeHeartbeatRequest req = new PlaytimeHeartbeatRequest
        {
            serverId = targetServerId,
            sessionId = targetSessionId,
            deltaSeconds = deltaToSend,
            sessionElapsedSeconds = elapsedSec,
            isSessionEnd = isSessionEnd,
            platform = platformCategory,
            rawPlatform = Application.platform.ToString(),
            avgFps = avgFpsToSend,
            fpsSampleSeconds = fpsSampleSecToSend
        };

        string json = JsonUtility.ToJson(req);
        isFlushing = true;

        FirebaseFunctionsCaller.CallFunction(
            "recordPlaytimeHeartbeat",
            json,
            onSuccess: _ =>
            {
                isFlushing = false;
            },
            onFailure: _ =>
            {
                isFlushing = false;
                if (isTracking && sessionId == targetSessionId)
                {
                    pendingSeconds = Mathf.Min(MaxPendingCarryoverSeconds, pendingSeconds + deltaToSend);
                    pendingFpsWeightedSum += sentFpsWeightedSum;
                    pendingFpsWeightSeconds += sentFpsWeightSeconds;
                }
            });
    }

    private void CommitFpsSampleWindow()
    {
        if (fpsWindowSeconds <= 0.01f || fpsWindowFrames <= 0)
        {
            fpsWindowFrames = 0;
            fpsWindowSeconds = 0f;
            return;
        }

        float windowFps = Mathf.Clamp(fpsWindowFrames / fpsWindowSeconds, 1f, MaxValidFps);
        lastRecordedWindowFps = Mathf.Round(windowFps * 10f) / 10f;

        pendingFpsWeightedSum += windowFps * fpsWindowSeconds;
        pendingFpsWeightSeconds += fpsWindowSeconds;

        sessionFpsWeightedSum += windowFps * fpsWindowSeconds;
        sessionFpsWeightSeconds += fpsWindowSeconds;
        sessionAverageFps = Mathf.Round((sessionFpsWeightedSum / sessionFpsWeightSeconds) * 10f) / 10f;

        fpsWindowFrames = 0;
        fpsWindowSeconds = 0f;
    }

    private void ResetFpsCounters()
    {
        fpsWindowFrames = 0;
        fpsWindowSeconds = 0f;
        pendingFpsWeightedSum = 0f;
        pendingFpsWeightSeconds = 0f;
        sessionFpsWeightedSum = 0f;
        sessionFpsWeightSeconds = 0f;
        lastRecordedWindowFps = 0f;
        sessionAverageFps = 0f;
    }

    /// <summary>
    /// Chuẩn hóa nền tảng đang chạy về nhóm khảo sát: <c>pc</c>, <c>web</c>, <c>android</c>, <c>ios</c> hoặc <c>other</c>.
    /// </summary>
    public static string ResolvePlatformCategory()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return "web";
#elif UNITY_ANDROID && !UNITY_EDITOR
        return "android";
#elif UNITY_IOS && !UNITY_EDITOR
        return "ios";
#else
        switch (Application.platform)
        {
            case RuntimePlatform.Android:
                return "android";
            case RuntimePlatform.WebGLPlayer:
                return "web";
            case RuntimePlatform.IPhonePlayer:
                return "ios";
            case RuntimePlatform.WindowsPlayer:
            case RuntimePlatform.WindowsEditor:
            case RuntimePlatform.OSXPlayer:
            case RuntimePlatform.OSXEditor:
            case RuntimePlatform.LinuxPlayer:
            case RuntimePlatform.LinuxEditor:
                return "pc";
            default:
                return "other";
        }
#endif
    }

    private static string CreateSessionId()
    {
        return Guid.NewGuid().ToString("N").Substring(0, 16);
    }

    [Serializable]
    private class PlaytimeHeartbeatRequest
    {
        public string serverId;
        public string sessionId;
        public int deltaSeconds;
        public int sessionElapsedSeconds;
        public bool isSessionEnd;
        public string platform;
        public string rawPlatform;
        public float avgFps;
        public int fpsSampleSeconds;
    }
}
