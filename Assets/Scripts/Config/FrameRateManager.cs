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
    private const string PREF_KEY_UNLOCK_MIGRATION = "Settings_FPSUnlockV2";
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
    [SerializeField] private int appliedAndroidDisplayModeId;

    private static FrameRateManager _instance;
    public static FrameRateManager Instance => _instance;

    private static int desiredTargetFps = DEFAULT_MOBILE_FPS;
    private static int lastAppliedAndroidModeId = -1;

    /// <summary>Tần số quét tối đa được phát hiện từ màn hình thiết bị.</summary>
    public static int DeviceRefreshRate { get; private set; } = 60;

    /// <summary>Tần số quét cao nhất phần cứng thiết bị hỗ trợ (Android Display.Mode / Screen.currentResolution).</summary>
    public static int MaxSupportedRefreshRate { get; private set; } = 60;

    /// <summary>Mức FPS mục tiêu hiện tại đang được thiết lập.</summary>
    public static int CurrentTargetFPS => Application.targetFrameRate;

    /// <summary>
    /// Trả về mức FPS không giới hạn an toàn cho Mobile (tránh truyền -1 khiến Android bị khóa 30 FPS).
    /// </summary>
    private static int ResolveUncappedTargetFps()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // WebGL phải dùng -1 để chạy requestAnimationFrame mượt theo tần số quét trình duyệt
        return -1;
#else
        return Mathf.Max(DEFAULT_MOBILE_FPS, DeviceRefreshRate);
#endif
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

        // 4. Migrate PlayerPrefs cũ từng lưu <= 60 FPS để thiết bị tự động mở khóa lại tần số quét cao
        if (PlayerPrefs.GetInt(PREF_KEY_UNLOCK_MIGRATION, 0) == 0)
        {
            if (PlayerPrefs.HasKey(PREF_KEY_FPS) && PlayerPrefs.GetInt(PREF_KEY_FPS, 0) <= 60)
            {
                PlayerPrefs.DeleteKey(PREF_KEY_FPS);
            }
            PlayerPrefs.SetInt(PREF_KEY_UNLOCK_MIGRATION, 1);
            PlayerPrefs.Save();
        }

        // 5. Mặc định mở khóa không giới hạn FPS (bỏ qua giá trị cũ <= 30 hoặc -1 để không bị kẹt 30 FPS)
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

        // 6. Tự động tạo GameObject DontDestroyOnLoad trong Hierarchy (không cần người dùng tự tạo)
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
        ReapplyCurrentFrameRate(reapplyNativeDisplayMode: false);
    }

    private static void ReapplyCurrentFrameRate(bool reapplyNativeDisplayMode = false)
    {
        QualitySettings.vSyncCount = 0;
#if UNITY_WEBGL && !UNITY_EDITOR
        int target = desiredTargetFps < 0 || desiredTargetFps >= 60 ? -1 : desiredTargetFps;
#else
        int target = desiredTargetFps > 0 ? desiredTargetFps : ResolveUncappedTargetFps();
#endif
        Application.targetFrameRate = target;

        if (reapplyNativeDisplayMode)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            ApplyAndroidPreferredRefreshRate(target);
#endif
        }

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
        ReapplyCurrentFrameRate(reapplyNativeDisplayMode: false);
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ReapplyCurrentFrameRate(reapplyNativeDisplayMode: false);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            ReapplyCurrentFrameRate(reapplyNativeDisplayMode: true);
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (!pauseStatus)
        {
            ReapplyCurrentFrameRate(reapplyNativeDisplayMode: true);
        }
    }

    /// <summary>
    /// Phát hiện tần số quét thực tế của màn hình (Hỗ trợ màn 60Hz, 90Hz, 120Hz, 144Hz,...).
    /// Trên Android 11+ đọc trực tiếp Display.getSupportedModes() để tránh bị kẹt thông số 60Hz mặc định.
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

#if UNITY_ANDROID && !UNITY_EDITOR
        int androidMaxRate = QueryAndroidMaxRefreshRate();
        if (androidMaxRate > detectedRate)
        {
            detectedRate = androidMaxRate;
        }
#endif

        if (detectedRate <= 0) detectedRate = 60;

        DeviceRefreshRate = detectedRate;
        MaxSupportedRefreshRate = detectedRate;
        return detectedRate;
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject GetAndroidDisplay(AndroidJavaObject activity)
    {
        if (activity == null) return null;

        int sdkInt = 0;
        try
        {
            using (AndroidJavaClass version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                sdkInt = version.GetStatic<int>("SDK_INT");
            }
        }
        catch
        {
            sdkInt = 0;
        }

        if (sdkInt >= 30)
        {
            try
            {
                AndroidJavaObject display = activity.Call<AndroidJavaObject>("getDisplay");
                if (display != null) return display;
            }
            catch
            {
                // Fallback sang WindowManager nếu thiết bị không trả getDisplay()
            }
        }

        using (AndroidJavaObject wm = activity.Call<AndroidJavaObject>("getWindowManager"))
        {
            return wm != null ? wm.Call<AndroidJavaObject>("getDefaultDisplay") : null;
        }
    }

    private static int QueryAndroidMaxRefreshRate()
    {
        int maxRate = 60;
        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                if (activity == null) return maxRate;

                using (AndroidJavaObject display = GetAndroidDisplay(activity))
                {
                    if (display == null) return maxRate;

                    int curW = 0;
                    int curH = 0;
                    using (AndroidJavaObject currentMode = display.Call<AndroidJavaObject>("getMode"))
                    {
                        if (currentMode != null)
                        {
                            curW = currentMode.Call<int>("getPhysicalWidth");
                            curH = currentMode.Call<int>("getPhysicalHeight");
                        }
                    }

                    AndroidJavaObject[] modes = display.Call<AndroidJavaObject[]>("getSupportedModes");
                    if (modes == null) return maxRate;

                    for (int i = 0; i < modes.Length; i++)
                    {
                        AndroidJavaObject mode = modes[i];
                        if (mode == null) continue;
                        try
                        {
                            int w = mode.Call<int>("getPhysicalWidth");
                            int h = mode.Call<int>("getPhysicalHeight");
                            if (curW > 0 && curH > 0 && (w != curW || h != curH))
                            {
                                continue;
                            }

                            float hz = mode.Call<float>("getRefreshRate");
                            int rounded = Mathf.RoundToInt(hz);
                            if (rounded > maxRate)
                            {
                                maxRate = rounded;
                            }
                        }
                        finally
                        {
                            mode.Dispose();
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[FrameRateManager] QueryAndroidMaxRefreshRate warning: {ex.Message}");
        }
        return maxRate;
    }

    private static void ApplyAndroidPreferredRefreshRate(int targetFps)
    {
        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                if (activity == null) return;

                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        using (AndroidJavaClass uiUnityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        using (AndroidJavaObject uiActivity = uiUnityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                        {
                            if (uiActivity == null) return;

                            int chosenId = -1;
                            float chosenRate = 0f;
                            float maxModeRate = 0f;
                            int maxModeId = -1;
                            int matchedModeId = -1;
                            float matchedModeRate = float.MaxValue;

                            using (AndroidJavaObject display = GetAndroidDisplay(uiActivity))
                            {
                                if (display == null) return;

                                int curW = 0;
                                int curH = 0;
                                using (AndroidJavaObject currentMode = display.Call<AndroidJavaObject>("getMode"))
                                {
                                    if (currentMode != null)
                                    {
                                        curW = currentMode.Call<int>("getPhysicalWidth");
                                        curH = currentMode.Call<int>("getPhysicalHeight");
                                    }
                                }

                                AndroidJavaObject[] modes = display.Call<AndroidJavaObject[]>("getSupportedModes");
                                if (modes == null) return;

                                for (int i = 0; i < modes.Length; i++)
                                {
                                    AndroidJavaObject mode = modes[i];
                                    if (mode == null) continue;
                                    try
                                    {
                                        int w = mode.Call<int>("getPhysicalWidth");
                                        int h = mode.Call<int>("getPhysicalHeight");
                                        if (curW > 0 && curH > 0 && (w != curW || h != curH))
                                        {
                                            continue;
                                        }

                                        int modeId = mode.Call<int>("getModeId");
                                        float hz = mode.Call<float>("getRefreshRate");

                                        if (hz > maxModeRate)
                                        {
                                            maxModeRate = hz;
                                            maxModeId = modeId;
                                        }

                                        if (hz >= targetFps - 1f && hz < matchedModeRate)
                                        {
                                            matchedModeRate = hz;
                                            matchedModeId = modeId;
                                        }
                                    }
                                    finally
                                    {
                                        mode.Dispose();
                                    }
                                }
                            }

                            if (maxModeId < 0) return;

                            if (targetFps >= maxModeRate - 1f || matchedModeId < 0)
                            {
                                chosenId = maxModeId;
                                chosenRate = maxModeRate;
                            }
                            else
                            {
                                chosenId = matchedModeId;
                                chosenRate = matchedModeRate;
                            }

                            using (AndroidJavaObject window = uiActivity.Call<AndroidJavaObject>("getWindow"))
                            {
                                if (window == null) return;
                                using (AndroidJavaObject attrs = window.Call<AndroidJavaObject>("getAttributes"))
                                {
                                    if (attrs == null) return;
                                    attrs.Set("preferredDisplayModeId", chosenId);
                                    attrs.Set("preferredRefreshRate", chosenRate);
                                    window.Call("setAttributes", attrs);
                                }
                            }

                            lastAppliedAndroidModeId = chosenId;
                            int maxRounded = Mathf.RoundToInt(maxModeRate);
                            if (maxRounded > MaxSupportedRefreshRate)
                            {
                                MaxSupportedRefreshRate = maxRounded;
                                DeviceRefreshRate = maxRounded;
                            }
                        }
                    }
                    catch (Exception uiEx)
                    {
                        Debug.LogWarning($"[FrameRateManager] Android UI thread DisplayMode warning: {uiEx.Message}");
                    }
                }));
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[FrameRateManager] ApplyAndroidPreferredRefreshRate warning: {ex.Message}");
        }
    }
#endif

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

#if UNITY_WEBGL && !UNITY_EDITOR
        if (fps <= 0 || fps >= 60)
        {
            finalFps = -1;
        }
        else
        {
            finalFps = Mathf.Clamp(fps, 30, 59);
        }
#else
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
#endif

        desiredTargetFps = finalFps;
        Application.targetFrameRate = finalFps;

#if UNITY_ANDROID && !UNITY_EDITOR
        ApplyAndroidPreferredRefreshRate(finalFps);
#endif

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
    /// Xóa cấu hình FPS đã lưu trong PlayerPrefs và khôi phục về chế độ mở khóa tối đa.
    /// </summary>
    public static void ResetToUnlimitedFPS()
    {
        PlayerPrefs.DeleteKey(PREF_KEY_FPS);
        PlayerPrefs.Save();
        SetToMaxRefreshRate(false);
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
        appliedAndroidDisplayModeId = lastAppliedAndroidModeId;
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
