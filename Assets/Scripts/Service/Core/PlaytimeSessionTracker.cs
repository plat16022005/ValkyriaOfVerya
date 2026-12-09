using System;
using UnityEngine;

/// <summary>
/// [Core Service] Theo dõi thời gian chơi thực tế (foreground playtime) và phiên chơi (session)
/// trên Client, gửi nhịp heartbeat định kỳ lên Cloud Function <c>recordPlaytimeHeartbeat</c>.
/// Tự động tạm dừng khi ẩn ứng dụng/mất focus, tách phiên mới nếu ẩn quá 5 phút,
/// và xả dữ liệu còn tồn khi chuyển server, đăng xuất hoặc thoát game.
/// </summary>
public class PlaytimeSessionTracker : MonoBehaviour
{
    private const float HeartbeatIntervalSeconds = 180f;
    private const float MinFlushSeconds = 5f;
    private const float SessionTimeoutSeconds = 300f;
    private const float MaxFrameDeltaSeconds = 2f;
    private const float MaxPendingCarryoverSeconds = 600f;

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
        TrySubscribeServerChanged();
    }

    private void OnDestroy()
    {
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
        sessionId = CreateSessionId();
        pendingSeconds = 0f;
        sessionElapsedSeconds = 0f;
        pausedAtRealtime = 0f;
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

        float dt = Mathf.Min(Time.unscaledDeltaTime, MaxFrameDeltaSeconds);
        if (dt <= 0f) return;

        pendingSeconds += dt;
        sessionElapsedSeconds += dt;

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
            if (isTracking && pausedAtRealtime > 0f)
            {
                float awaySeconds = Time.realtimeSinceStartup - pausedAtRealtime;
                if (awaySeconds >= SessionTimeoutSeconds)
                {
                    sessionId = CreateSessionId();
                    sessionElapsedSeconds = 0f;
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

        string targetServerId = string.IsNullOrEmpty(trackedServerId) ? "server-1" : trackedServerId;
        string targetSessionId = sessionId;
        int elapsedSec = Mathf.FloorToInt(sessionElapsedSeconds);

        PlaytimeHeartbeatRequest req = new PlaytimeHeartbeatRequest
        {
            serverId = targetServerId,
            sessionId = targetSessionId,
            deltaSeconds = deltaToSend,
            sessionElapsedSeconds = elapsedSec,
            isSessionEnd = isSessionEnd,
            platform = Application.platform.ToString()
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
                }
            });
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
    }
}
