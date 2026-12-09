using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [Controller] Điều khiển chế độ Tự Động Chiến Đấu (Auto-Battle) cho nút Auto.
/// <para>
/// <b>Cơ Chế Hoạt Động Chuẩn:</b>
/// - Trận đấu khởi đầu luôn ở chế độ THỦ CÔNG (Manual) để chờ người chơi bấm chiêu. Tuyệt đối không tự động đánh khi chưa nhấn Auto.
/// - Đồng bộ hoàn hảo với ActionButton: Khi nhấn ON, nút chuyển sang màu vàng và nhấp nháy êm ái; đồng thời kích hoạt Auto trong CombatBattleController.
/// - Nhấn lần nữa (OFF): Nút trở về màu ban đầu, dừng nhấp nháy; đồng thời tắt Auto quay lại điều khiển tay.
/// </para>
/// </summary>
public class AutoBattleToggleController : MonoBehaviour
{
    private const string PREF_KEY_DEFAULT = "Valkyria_Combat_AutoBattle_Enabled";

    [Header("── Tham Chiếu Nút ───────────────────────────────────")]
    [Tooltip("Component Button của nút Auto (Tự tìm nếu để trống)")]
    [SerializeField] private Button uiButton;

    [Tooltip("Component ActionButton đi kèm trên nút Auto (Tự tìm nếu để trống)")]
    [SerializeField] private ActionButton actionButton;

    [Tooltip("Panel khóa nằm bên trong nút Auto (hiện khi vào Đấu trường để ngăn đổi trạng thái Auto)")]
    [SerializeField] private GameObject lockPanel;

    [Header("── Phím Tắt Bàn Phím (Hotkey) ───────────────────────")]
    [Tooltip("Phím tắt kích hoạt bật/tắt Auto (Tùy chọn, mặc định None để không cản trở)")]
    [SerializeField] private KeyCode toggleHotkey = KeyCode.None;

    [Header("── Lưu Trữ Thiết Bị (PlayerPrefs) ──────────────────────")]
    [Tooltip("Mặc định FALSE: Trận đấu luôn bắt đầu ở chế độ Thủ Công, chỉ đánh tự động khi người chơi chủ động nhấn nút Auto")]
    [SerializeField] private bool persistInPlayerPrefs = false;

    [Tooltip("Khóa lưu trạng thái Auto trong PlayerPrefs")]
    [SerializeField] private string prefKey = PREF_KEY_DEFAULT;

    private bool isAuto = false;
    private bool isLocked = false;
    private bool isExternalLocked = false;
    private bool isInitialized = false;

    public static AutoBattleToggleController Instance { get; private set; }

    public bool IsAuto => isAuto;
    public bool IsLocked => isLocked;
    public Component TargetButtonComponent => uiButton != null ? (Component)uiButton : actionButton;

    private void Awake()
    {
        Instance = this;
        EnsureReferences();
        CleanUnwantedShineBorder();
        WipeSavedAutoState();
    }

    private void OnEnable()
    {
        EnsureReferences();
        CleanUnwantedShineBorder();

        if (actionButton != null)
        {
            actionButton.OnToggleChanged -= HandleActionButtonToggleChanged;
            actionButton.OnToggleChanged += HandleActionButtonToggleChanged;
        }

        if (uiButton != null && actionButton == null)
        {
            uiButton.onClick.RemoveListener(HandleButtonClick);
            uiButton.onClick.AddListener(HandleButtonClick);
        }

        if (CombatBattleController.Instance != null)
        {
            CombatBattleController.Instance.OnAutoBattleToggled -= HandleExternalAutoToggled;
            CombatBattleController.Instance.OnAutoBattleToggled += HandleExternalAutoToggled;
            CombatBattleController.Instance.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
            CombatBattleController.Instance.OnBattlefieldPrepared += HandleBattlefieldPrepared;
        }

        if (isInitialized)
        {
            ApplyInitialState();
        }
    }

    private void Start()
    {
        isInitialized = true;
        EnsureReferences();
        CleanUnwantedShineBorder();

        if (CombatBattleController.Instance != null)
        {
            CombatBattleController.Instance.OnAutoBattleToggled -= HandleExternalAutoToggled;
            CombatBattleController.Instance.OnAutoBattleToggled += HandleExternalAutoToggled;
            CombatBattleController.Instance.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
            CombatBattleController.Instance.OnBattlefieldPrepared += HandleBattlefieldPrepared;
        }

        ApplyInitialState();
    }

    private void Update()
    {
        if (!isLocked && toggleHotkey != KeyCode.None && Input.GetKeyDown(toggleHotkey))
        {
            Toggle();
        }
    }

    private void OnDisable()
    {
        if (actionButton != null)
        {
            actionButton.OnToggleChanged -= HandleActionButtonToggleChanged;
        }

        if (uiButton != null)
        {
            uiButton.onClick.RemoveListener(HandleButtonClick);
        }

        if (CombatBattleController.Instance != null)
        {
            CombatBattleController.Instance.OnAutoBattleToggled -= HandleExternalAutoToggled;
            CombatBattleController.Instance.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void EnsureReferences()
    {
        if (uiButton == null)
        {
            uiButton = GetComponent<Button>() ?? GetComponentInChildren<Button>(true);
        }

        if (actionButton == null)
        {
            actionButton = GetComponent<ActionButton>() ?? GetComponentInChildren<ActionButton>(true);
        }

        if (lockPanel == null)
        {
            Transform lockTf = transform.Find("Panel")
                ?? (uiButton != null ? uiButton.transform.Find("Panel") : null);
            if (lockTf != null)
            {
                lockPanel = lockTf.gameObject;
            }
        }
    }

    /// <summary>
    /// Xóa bỏ trạng thái Auto cũ đã từng lưu trong PlayerPrefs để tránh việc vào trận mới tự động đánh.
    /// </summary>
    private void WipeSavedAutoState()
    {
        if (!persistInPlayerPrefs && PlayerPrefs.HasKey(prefKey))
        {
            PlayerPrefs.DeleteKey(prefKey);
            PlayerPrefs.Save();
            Debug.Log($"🧹 [AutoBattleToggleController] Đã xóa PlayerPrefs '{prefKey}' - Đảm bảo trận đấu bắt đầu ở chế độ Thủ Công.");
        }
    }

    /// <summary>
    /// Dọn dẹp GameObject viền ShineBorder nếu còn sót lại.
    /// </summary>
    private void CleanUnwantedShineBorder()
    {
        Transform shineBorder = transform.Find("ShineBorder");
        if (shineBorder != null)
        {
            shineBorder.gameObject.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(shineBorder.gameObject);
            }
        }
    }

    private void HandleBattlefieldPrepared()
    {
        ApplyInitialState();
    }

    private void ApplyLockState(bool locked)
    {
        isLocked = locked;

        if (lockPanel != null)
        {
            lockPanel.SetActive(locked);
            if (locked)
            {
                lockPanel.transform.SetAsLastSibling();
            }
        }

        if (actionButton != null)
        {
            actionButton.SetLocked(locked);
        }

        if (uiButton != null)
        {
            uiButton.interactable = !locked;
        }
    }

    public void SetExternalLock(bool locked, bool? forceAuto = null)
    {
        isExternalLocked = locked;
        EnsureReferences();

        bool isArena = ArenaBattleContext.HasActiveArenaMatch;
        bool effectiveLocked = isArena || isExternalLocked;

        if (locked && forceAuto.HasValue && !isArena)
        {
            isAuto = forceAuto.Value;
            if (actionButton != null)
            {
                actionButton.SetOn(isAuto, notify: false);
            }
            if (CombatBattleController.Instance != null)
            {
                CombatBattleController.Instance.SetAutoBattle(isAuto);
            }
        }

        ApplyLockState(effectiveLocked);
    }

    /// <summary>
    /// Áp dụng trạng thái khởi đầu: Mặc định luôn là FALSE (Thủ công), nút không nhấp nháy, chờ người chơi bấm.
    /// Riêng trong Đấu trường luôn BẬT Auto và khóa nút Auto.
    /// </summary>
    public void ApplyInitialState()
    {
        bool isArena = ArenaBattleContext.HasActiveArenaMatch;
        bool effectiveLocked = isArena || isExternalLocked;
        bool shouldAuto = isArena;

        if (!shouldAuto && !isExternalLocked && persistInPlayerPrefs && PlayerPrefs.HasKey(prefKey))
        {
            shouldAuto = PlayerPrefs.GetInt(prefKey, 0) == 1;
        }

        isAuto = shouldAuto;
        ApplyLockState(effectiveLocked);

        if (actionButton != null)
        {
            actionButton.SetOn(isAuto, notify: false);
        }

        if (CombatBattleController.Instance != null)
        {
            CombatBattleController.Instance.SetAutoBattle(isAuto);
        }

        Debug.Log($"🤖 [AutoBattleToggleController] Khởi tạo trận đấu: Chế độ Auto {(isAuto ? "<color=yellow>BẬT</color>" : "<color=white>TẮT (Chờ người chơi nhấn)</color>")}{(isArena ? " [ĐẤU TRƯỜNG - ĐÃ KHÓA]" : "")}");
    }

    private void HandleButtonClick()
    {
        if (isLocked) return;
        Toggle();
    }

    private void HandleActionButtonToggleChanged(bool isOn)
    {
        if (isLocked)
        {
            if (actionButton != null && actionButton.IsOn != isAuto)
            {
                actionButton.SetOn(isAuto, notify: false);
            }
            return;
        }

        if (isAuto == isOn) return;
        ApplyAuto(isOn, saveToPrefs: persistInPlayerPrefs);
    }

    public void Toggle()
    {
        if (isLocked) return;

        if (actionButton != null)
        {
            actionButton.SetOn(!isAuto);
        }
        else
        {
            ApplyAuto(!isAuto, saveToPrefs: persistInPlayerPrefs);
        }
    }

    private void HandleExternalAutoToggled(bool auto)
    {
        if (isLocked && auto != isAuto) return;
        if (isAuto == auto) return;
        isAuto = auto;

        if (actionButton != null && actionButton.IsOn != auto)
        {
            actionButton.SetOn(auto);
        }

        if (persistInPlayerPrefs)
        {
            PlayerPrefs.SetInt(prefKey, auto ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public void ApplyAuto(bool auto, bool saveToPrefs)
    {
        if (isLocked && auto != isAuto) return;

        isAuto = auto;

        if (actionButton != null && actionButton.IsOn != auto)
        {
            actionButton.SetOn(auto);
        }

        if (CombatBattleController.Instance != null)
        {
            CombatBattleController.Instance.SetAutoBattle(auto);
        }

        if (saveToPrefs && persistInPlayerPrefs)
        {
            PlayerPrefs.SetInt(prefKey, auto ? 1 : 0);
            PlayerPrefs.Save();
            Debug.Log($"💾 [AutoBattleToggleController] Đã lưu trạng thái Auto vào PlayerPrefs: {(auto ? "BẬT (1)" : "TẮT (0)")}");
        }
    }

    [ContextMenu("🗑️ Xóa Cài Đặt Auto Trong PlayerPrefs")]
    public void ClearSavedPlayerPrefs()
    {
        if (PlayerPrefs.HasKey(prefKey))
        {
            PlayerPrefs.DeleteKey(prefKey);
            PlayerPrefs.Save();
            Debug.Log($"🗑️ [AutoBattleToggleController] Đã xóa PlayerPrefs: {prefKey}");
        }
    }
}
