using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [Controller] Điều khiển tốc độ trận đấu (x1 / x2 TimeScale) thông qua nút ActionButton.
/// <para>
/// <b>Tính năng PlayerPrefs:</b>
/// - Tự động lưu trạng thái bật/tắt x2 vào PlayerPrefs khi người chơi bấm nút.
/// - Khi người chơi vào game / vào trận: Tự động kiểm tra xem thiết bị này trước đó có bật x2 không.
/// - Nếu CÓ: Tự động làm sáng nút (vàng kim + viền ánh sáng chạy) và kích hoạt tốc độ x2 (TimeScale = 2f).
/// </para>
/// </summary>
public class SpeedUpController : MonoBehaviour
{
    private const string PREF_KEY_DEFAULT = "Valkyria_Combat_SpeedUp_Enabled";

    [Header("── Tham Chiếu Nút Hành Động ──────────────────────────")]
    [Tooltip("Nút ActionButton điều khiển tốc độ (Tự tìm nếu để trống)")]
    [SerializeField] private ActionButton button;

    [Header("── Cấu Hình Tốc Độ (TimeScale) ─────────────────────────")]
    [Tooltip("Tốc độ bình thường (mặc định: 1x)")]
    [SerializeField, Min(0.01f)] private float normalTimeScale = 1f;

    [Tooltip("Tốc độ khi bật tăng tốc (mặc định: 2x)")]
    [SerializeField, Min(0.01f)] private float speedUpTimeScale = 2f;

    [Header("── Lưu Trữ Thiết Bị (PlayerPrefs) ──────────────────────")]
    [Tooltip("Tự động lưu và khôi phục trạng thái x2 qua PlayerPrefs trên thiết bị này")]
    [SerializeField] private bool persistInPlayerPrefs = true;

    [Tooltip("Khóa lưu trạng thái x2 trong PlayerPrefs")]
    [SerializeField] private string prefKey = PREF_KEY_DEFAULT;

    private bool isSpeedUp;
    private bool isLocked;
    private bool isInitialized = false;
    private bool isApplyingSavedState = false;
    private static SpeedUpController instance;

    public static float ResumeTimeScale => instance != null && instance.isSpeedUp
        ? instance.speedUpTimeScale
        : instance != null ? instance.normalTimeScale : 1f;

    public bool IsSpeedUp => isSpeedUp;
    public bool IsLocked => isLocked;
    public ActionButton SpeedButton => button;

    private void Awake()
    {
        instance = this;
        EnsureButtonReference();
    }

    private void OnEnable()
    {
        EnsureButtonReference();

        if (button != null)
        {
            button.OnToggleChanged -= HandleToggleChanged;
            button.OnToggleChanged += HandleToggleChanged;
        }

        // Khôi phục trạng thái nếu component được bật lại sau khi đã khởi tạo
        if (isInitialized)
        {
            ApplySavedState();
        }
    }

    private void Start()
    {
        // Khôi phục trạng thái khi người chơi vào game / vào trận đấu
        isInitialized = true;
        ApplySavedState();
    }

    private void OnDisable()
    {
        if (button != null)
        {
            button.OnToggleChanged -= HandleToggleChanged;
        }

        if (instance == this)
        {
            instance = null;
            Time.timeScale = 1f;
        }
    }

    private void EnsureButtonReference()
    {
        if (button == null)
        {
            button = GetComponent<ActionButton>() ?? GetComponentInChildren<ActionButton>(true);
        }
    }

    public void SetLocked(bool locked, bool forceNormalSpeed = false)
    {
        isLocked = locked;
        EnsureButtonReference();

        if (locked && forceNormalSpeed)
        {
            isSpeedUp = false;
            isApplyingSavedState = true;
            try
            {
                if (button != null)
                {
                    button.SetOn(false, notify: false);
                }
                if (Time.timeScale > 0f)
                {
                    Time.timeScale = normalTimeScale;
                }
            }
            finally
            {
                isApplyingSavedState = false;
            }
        }
        else if (!locked && isInitialized)
        {
            ApplySavedState();
        }

        if (button != null)
        {
            button.SetLocked(locked);
        }

        var uiBtn = GetComponent<Button>() ?? GetComponentInChildren<Button>(true);
        if (uiBtn != null)
        {
            uiBtn.interactable = !locked;
        }
    }

    /// <summary>
    /// Đọc trạng thái từ PlayerPrefs của thiết bị và áp dụng:
    /// - Làm sáng nút (vàng kim + viền chạy) nếu thiết bị bật x2.
    /// - Kích hoạt tốc độ TimeScale x2 tương ứng.
    /// </summary>
    public void ApplySavedState()
    {
        if (isLocked)
        {
            isSpeedUp = false;
            isApplyingSavedState = true;
            try
            {
                if (button != null)
                {
                    button.SetOn(false, notify: false);
                }
                ApplySpeed(false, saveToPrefs: false);
            }
            finally
            {
                isApplyingSavedState = false;
            }

            if (button != null)
            {
                button.SetLocked(true);
            }
            var lockedUiBtn = GetComponent<Button>() ?? GetComponentInChildren<Button>(true);
            if (lockedUiBtn != null)
            {
                lockedUiBtn.interactable = false;
            }
            return;
        }

        bool shouldSpeedUp = false;

        if (persistInPlayerPrefs)
        {
            if (PlayerPrefs.HasKey(prefKey))
            {
                shouldSpeedUp = PlayerPrefs.GetInt(prefKey, 0) == 1;
            }
            else
            {
                shouldSpeedUp = button != null && button.IsOn;
            }
        }
        else
        {
            shouldSpeedUp = button != null && button.IsOn;
        }

        isApplyingSavedState = true;
        try
        {
            // 1. Làm sáng nút và kích hoạt viền sáng chạy nếu bật x2
            if (button != null)
            {
                button.SetOn(shouldSpeedUp);
            }

            // 2. Kích hoạt tốc độ TimeScale tương ứng (x2 hoặc x1)
            ApplySpeed(shouldSpeedUp, saveToPrefs: false);
        }
        finally
        {
            isApplyingSavedState = false;
        }

        Debug.Log($"⏩ [SpeedUpController] Khởi tạo trận đấu: Thiết bị {(shouldSpeedUp ? "<color=yellow>ĐANG BẬT x2</color> (Làm sáng nút & bật tốc độ x2)" : "<color=white>TẮT x2</color> (Tốc độ 1x)")}");
    }

    /// <summary>
    /// Xử lý sự kiện khi người chơi bấm nút chuyển đổi tốc độ trên UI.
    /// </summary>
    private void HandleToggleChanged(bool speed)
    {
        if (isLocked)
        {
            if (button != null && button.IsOn != isSpeedUp)
            {
                button.SetOn(isSpeedUp, notify: false);
            }
            return;
        }

        if (isApplyingSavedState) return;
        ApplySpeed(speed, saveToPrefs: true);
    }

    /// <summary>
    /// Áp dụng tốc độ TimeScale và lưu vào PlayerPrefs nếu được yêu cầu.
    /// </summary>
    public void ApplySpeed(bool speed, bool saveToPrefs)
    {
        isSpeedUp = speed;

        if (Time.timeScale > 0f)
        {
            Time.timeScale = speed ? speedUpTimeScale : normalTimeScale;
        }

        if (saveToPrefs && persistInPlayerPrefs)
        {
            PlayerPrefs.SetInt(prefKey, speed ? 1 : 0);
            PlayerPrefs.Save();
            Debug.Log($"💾 [SpeedUpController] Đã lưu trạng thái Speed x2 vào PlayerPrefs: {(speed ? "BẬT (1)" : "TẮT (0)")}");
        }
    }

    /// <summary>
    /// Xóa dữ liệu PlayerPrefs đã lưu về tốc độ x2 (tiện ích cho debug/test).
    /// </summary>
    [ContextMenu("🗑️ Xóa Cài Đặt Speed Trong PlayerPrefs")]
    public void ClearSavedPlayerPrefs()
    {
        if (PlayerPrefs.HasKey(prefKey))
        {
            PlayerPrefs.DeleteKey(prefKey);
            PlayerPrefs.Save();
            Debug.Log($"🗑️ [SpeedUpController] Đã xóa PlayerPrefs: {prefKey}");
        }
    }
}
