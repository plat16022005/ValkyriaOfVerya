using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Scripting;

/// <summary>
/// [System / Performance] Quản lý và mở khóa Tốc độ khung hình (FPS) trên Mobile / Desktop.
/// <para>
/// <b>Tính năng chính:</b>
/// <list type="bullet">
///   <item>Tự động kích hoạt trước khi bất kỳ Scene nào tải thông qua <see cref="RuntimeInitializeOnLoadMethod"/>.</item>
///   <item>Mở khóa mức giới hạn 30 FPS mặc định của Unity trên Mobile, nâng lên 60 FPS hoặc tần số quét tối đa của màn hình (90Hz / 120Hz).</item>
///   <item>Tắt <c>vSyncCount</c> để <c>Application.targetFrameRate</c> có hiệu lực tối đa trên các nền tảng.</item>
///   <item>Hỗ trợ lưu cấu hình lựa chọn của người chơi vào <see cref="PlayerPrefs"/>.</item>
///   <item>Tự động ngăn màn hình điện thoại tự tắt (Sleep Timeout) khi đang chơi game.</item>
/// </list>
/// </para>
/// </summary>
[Preserve]
public class FrameRateManager : MonoBehaviour
{
    public const string PREF_KEY_FPS = "Settings_TargetFPS";
    public const int DEFAULT_MOBILE_FPS = 240;

    public enum FPSMode
    {
        BatterySaver30 = 30,
        Standard60 = 60,
        High90 = 90,
        Ultra120 = 120,
        Unlimited = 240,
        MaxRefreshRate = -1
    }

    [Header("── Runtime Status (Chỉ Xem) ──")]
    [SerializeField] private int currentTargetFPS;
    [SerializeField] private int detectedDeviceRefreshRate;

    private static FrameRateManager _instance;
    public static FrameRateManager Instance => _instance;

    private static int desiredTargetFps = DEFAULT_MOBILE_FPS;

    /// <summary>Tần số quét tối đa được phát hiện từ màn hình thiết bị.</summary>
    public static int DeviceRefreshRate { get; private set; } = 60;

    /// <summary>Mức FPS mục tiêu hiện tại đang được thiết lập.</summary>
    public static int CurrentTargetFPS => Application.targetFrameRate;

    /// <summary>
    /// Trả về mức FPS không giới hạn an toàn cho Mobile (tránh truyền -1 khiến Android bị khóa 30 FPS).
    /// </summary>
    private static int ResolveUncappedTargetFps()
    {
        return Mathf.Max(DEFAULT_MOBILE_FPS, DeviceRefreshRate);
    }

    /// <summary>
    /// Tự động khởi chạy trước khi bất kỳ Scene nào được load.
    /// Không phụ thuộc vào GameObject trong Scene.
    /// </summary>
    [Preserve]
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInitialize()
    {
        // Giảm khựng JNI/StackTrace khi log trên thiết bị Android
        Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
        Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
#if !UNITY_EDITOR
        if (!Debug.isDebugBuild)
        {
            Debug.unityLogger.logEnabled = false;
        }
#endif

        // 1. Phát hiện tần số quét màn hình
        DetectScreenRefreshRate();

        // 2. Chống tắt màn hình khi đang chơi game trên Mobile
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        // 3. Tắt vSync để targetFrameRate có hiệu lực tuyệt đối
        QualitySettings.vSyncCount = 0;

        // 4. Mặc định mở khóa không giới hạn FPS (bỏ qua giá trị cũ <= 30 hoặc -1 để không bị kẹt 30 FPS)
        int targetFps = ResolveUncappedTargetFps();
        if (PlayerPrefs.HasKey(PREF_KEY_FPS))
        {
            int savedFps = PlayerPrefs.GetInt(PREF_KEY_FPS, targetFps);
            if (savedFps >= 60)
            {
                targetFps = savedFps;
            }
        }

        ApplyTargetFrameRate(targetFps, false);

        // 5. Tự động tạo GameObject DontDestroyOnLoad trong Hierarchy (không cần người dùng tự tạo)
        if (_instance == null)
        {
            GameObject go = new GameObject("[FrameRateManager]");
            _instance = go.AddComponent<FrameRateManager>();
            DontDestroyOnLoad(go);
        }

        Debug.Log($"🚀 [FrameRateManager] Đã khởi tạo FPS thành công! Target: {Application.targetFrameRate} FPS | Device Refresh Rate: {DeviceRefreshRate}Hz");
    }

    [Preserve]
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ReapplyAfterSceneLoad()
    {
        ReapplyCurrentFrameRate();
    }

    private static void ReapplyCurrentFrameRate()
    {
        QualitySettings.vSyncCount = 0;
        int target = desiredTargetFps > 0 ? desiredTargetFps : ResolveUncappedTargetFps();
        Application.targetFrameRate = target;
        if (_instance != null)
        {
            _instance.RefreshInspectorStatus();
        }
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);

        RefreshInspectorStatus();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void Start()
    {
        ReapplyCurrentFrameRate();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ReapplyCurrentFrameRate();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            ReapplyCurrentFrameRate();
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (!pauseStatus)
        {
            ReapplyCurrentFrameRate();
        }
    }

    /// <summary>
    /// Phát hiện tần số quét thực tế của màn hình (Hỗ trợ màn 60Hz, 90Hz, 120Hz, 144Hz,...).
    /// </summary>
    public static int DetectScreenRefreshRate()
    {
        int detectedRate = 60;

        try
        {
            // Unity 2022+ / Unity 6 dùng refreshRateRatio
            double rate = Screen.currentResolution.refreshRateRatio.value;
            if (rate > 10.0)
            {
                detectedRate = (int)Math.Round(rate);
            }
        }
        catch
        {
            detectedRate = 60;
        }

        if (detectedRate <= 0) detectedRate = 60;

        DeviceRefreshRate = detectedRate;
        return detectedRate;
    }

    /// <summary>
    /// Thiết lập mức FPS theo số cụ thể (30, 60, 90, 120 hoặc -1 cho max).
    /// </summary>
    /// <param name="fps">Mức FPS mục tiêu (ví dụ 60, 90, 120). Nếu truyền -1 hoặc số >= refresh rate sẽ lấy refresh rate tối đa.</param>
    /// <param name="saveToPrefs">Có lưu lựa chọn này vào PlayerPrefs hay không.</param>
    public static void ApplyTargetFrameRate(int fps, bool saveToPrefs = true)
    {
        // Đảm bảo vSyncCount tắt
        QualitySettings.vSyncCount = 0;

        int finalFps = fps;

        if (fps <= 0)
        {
            // Không truyền -1 trên Android vì Unity xem -1 là mặc định 30 FPS trên mobile
            DetectScreenRefreshRate();
            finalFps = ResolveUncappedTargetFps();
        }
        else
        {
            // Cho phép đến 300 FPS để chạy tối đa theo phần cứng thiết bị
            finalFps = Mathf.Clamp(fps, 30, 300);
        }

        desiredTargetFps = finalFps;
        Application.targetFrameRate = finalFps;

        if (saveToPrefs)
        {
            PlayerPrefs.SetInt(PREF_KEY_FPS, fps);
            PlayerPrefs.Save();
        }

        if (_instance != null)
        {
            _instance.RefreshInspectorStatus();
        }

        Debug.Log($"🎮 [FrameRateManager] Đã áp dụng mức FPS: {Application.targetFrameRate} FPS (vSync: {QualitySettings.vSyncCount})");
    }

    /// <summary>
    /// Thiết lập mức FPS bằng Enum tiện lợi.
    /// </summary>
    public static void SetFPSMode(FPSMode mode, bool saveToPrefs = true)
    {
        ApplyTargetFrameRate((int)mode, saveToPrefs);
    }

    /// <summary>
    /// Mở khóa không giới hạn FPS theo phần cứng thiết bị.
    /// </summary>
    public static void SetToMaxRefreshRate(bool saveToPrefs = true)
    {
        DetectScreenRefreshRate();
        ApplyTargetFrameRate(ResolveUncappedTargetFps(), saveToPrefs);
    }

    /// <summary>
    /// Đặt về mức 60 FPS tiêu chuẩn (Cân bằng giữa độ mượt và thời lượng pin/nhiệt độ).
    /// </summary>
    public static void SetToStandard60FPS(bool saveToPrefs = true)
    {
        ApplyTargetFrameRate(60, saveToPrefs);
    }

    private void RefreshInspectorStatus()
    {
        currentTargetFPS = Application.targetFrameRate;
        detectedDeviceRefreshRate = DeviceRefreshRate;
    }

#if UNITY_EDITOR
    [ContextMenu("⚡ Đặt 60 FPS")]
    private void ContextMenu60FPS() => SetToStandard60FPS(true);

    [ContextMenu("🔥 Mở Khóa Tần Số Quét Tối Đa (90Hz/120Hz)")]
    private void ContextMenuMaxFPS() => SetToMaxRefreshRate(true);

    [ContextMenu("🔋 Đặt 30 FPS (Tiết kiệm pin)")]
    private void ContextMenu30FPS() => SetFPSMode(FPSMode.BatterySaver30, true);
#endif
}
