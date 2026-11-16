using System;
using UnityEngine;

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
public class FrameRateManager : MonoBehaviour
{
    public const string PREF_KEY_FPS = "Settings_TargetFPS";
    public const int DEFAULT_MOBILE_FPS = 60;

    public enum FPSMode
    {
        BatterySaver30 = 30,
        Standard60 = 60,
        High90 = 90,
        Ultra120 = 120,
        MaxRefreshRate = -1
    }

    [Header("── Runtime Status (Chỉ Xem) ──")]
    [SerializeField] private int currentTargetFPS;
    [SerializeField] private int detectedDeviceRefreshRate;

    private static FrameRateManager _instance;
    public static FrameRateManager Instance => _instance;

    /// <summary>Tần số quét tối đa được phát hiện từ màn hình thiết bị.</summary>
    public static int DeviceRefreshRate { get; private set; } = 60;

    /// <summary>Mức FPS mục tiêu hiện tại đang được thiết lập.</summary>
    public static int CurrentTargetFPS => Application.targetFrameRate;

    /// <summary>
    /// Tự động khởi chạy trước khi bất kỳ Scene nào được load.
    /// Không phụ thuộc vào GameObject trong Scene.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInitialize()
    {
        // 1. Phát hiện tần số quét màn hình
        DetectScreenRefreshRate();

        // 2. Chống tắt màn hình khi đang chơi game trên Mobile
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        // 3. Tắt vSync để targetFrameRate có hiệu lực tuyệt đối
        QualitySettings.vSyncCount = 0;

        // 4. Đọc cài đặt từ PlayerPrefs hoặc đặt mặc định 60 FPS
        int savedFps = PlayerPrefs.GetInt(PREF_KEY_FPS, DEFAULT_MOBILE_FPS);

        ApplyTargetFrameRate(savedFps, false);

        // 5. Tự động tạo GameObject DontDestroyOnLoad trong Hierarchy (không cần người dùng tự tạo)
        GameObject go = new GameObject("[FrameRateManager]");
        go.AddComponent<FrameRateManager>();
        DontDestroyOnLoad(go);

        Debug.Log($"🚀 [FrameRateManager] Đã khởi tạo FPS thành công! Target: {Application.targetFrameRate} FPS | Device Refresh Rate: {DeviceRefreshRate}Hz");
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

    private void Start()
    {
        RefreshInspectorStatus();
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
            // Tối đa theo màn hình thiết bị
            finalFps = DeviceRefreshRate > 0 ? DeviceRefreshRate : 60;
        }
        else
        {
            // Giới hạn trong khoảng an toàn (30 đến 240)
            finalFps = Mathf.Clamp(fps, 30, 240);
        }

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
    /// Đặt FPS tối đa theo tần số quét thực của điện thoại (Ví dụ 90Hz, 120Hz).
    /// </summary>
    public static void SetToMaxRefreshRate(bool saveToPrefs = true)
    {
        DetectScreenRefreshRate();
        ApplyTargetFrameRate(DeviceRefreshRate, saveToPrefs);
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
