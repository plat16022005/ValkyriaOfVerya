using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [Controller] Điều khiển nút Bỏ Qua Trận Đấu (Skip Battle).
/// <para>
/// <b>Cơ Chế Hoạt Động (Service-Driven Skip):</b>
/// - Trực tiếp quản lý và gọi <see cref="IBattleSkipService"/> (<see cref="BattleSkipService"/>).
/// - Khi người chơi nhấn nút Skip (hoặc phím tắt):
///   1. Yêu cầu CombatBattleController tạm dừng diễn hoạt và chuẩn bị môi trường mô phỏng.
///   2. Gọi trực tiếp Service thuần C# để tính toán tức thì toàn bộ các lượt đấu còn lại
///      dựa CHÍNH XÁC trên trạng thái hiện tại (Máu, Nộ, Buff/Debuff, Điểm SP, Tướng sống/chết) của cả 2 đội.
///   3. Chuyển kết quả tính toán cho CombatBattleController để đồng bộ lại View và hiển thị kết quả.
/// - Đồng bộ visual với ActionButton: Khi kích hoạt Skip, nút chuyển sang màu vàng và nhấp nháy xác nhận.
/// </para>
/// </summary>
public class BattleSkipController : MonoBehaviour
{
    [Header("── Tham Chiếu Nút ───────────────────────────────────")]
    [Tooltip("Component Button của nút Skip (Tự tìm nếu để trống)")]
    [SerializeField] private Button uiButton;

    [Tooltip("Component ActionButton đi kèm trên nút Skip (Tự tìm nếu để trống)")]
    [SerializeField] private ActionButton actionButton;

    [Header("── Phím Tắt Bàn Phím (Hotkey) ───────────────────────")]
    [Tooltip("Phím tắt kích hoạt nhanh Skip (Tùy chọn, mặc định None)")]
    [SerializeField] private KeyCode skipHotkey = KeyCode.None;

    [Header("── Dịch Vụ Mô Phỏng Bỏ Qua Trận Đấu (Skip Service) ──")]
    private IBattleSkipService skipService = new BattleSkipService();
    private bool isExecutingSkip = false;
    private bool isLocked = false;

    public bool IsLocked => isLocked;

    /// <summary>
    /// Dịch vụ tính toán mô phỏng ngầm kết quả trận đấu.
    /// Cho phép inject service khác nếu cần unit test hoặc tùy biến luật.
    /// </summary>
    public IBattleSkipService SkipService
    {
        get => skipService ??= new BattleSkipService();
        set => skipService = value;
    }

    public static BattleSkipController Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
        EnsureReferences();
    }

    private void OnEnable()
    {
        EnsureReferences();

        if (actionButton != null)
        {
            actionButton.OnToggleChanged -= HandleActionButtonToggleChanged;
            actionButton.OnToggleChanged += HandleActionButtonToggleChanged;
        }
        else if (uiButton != null)
        {
            uiButton.onClick.RemoveListener(HandleButtonClick);
            uiButton.onClick.AddListener(HandleButtonClick);
        }

        if (CombatBattleController.Instance != null)
        {
            CombatBattleController.Instance.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
            CombatBattleController.Instance.OnBattlefieldPrepared += HandleBattlefieldPrepared;
        }
    }

    private void Start()
    {
        if (CombatBattleController.Instance != null)
        {
            CombatBattleController.Instance.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
            CombatBattleController.Instance.OnBattlefieldPrepared += HandleBattlefieldPrepared;
        }

        ResetForNewBattle();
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
            CombatBattleController.Instance.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (!isLocked && skipHotkey != KeyCode.None && Input.GetKeyDown(skipHotkey))
        {
            ExecuteSkip();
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
    }

    private void HandleBattlefieldPrepared()
    {
        ResetForNewBattle();
    }

    /// <summary>
    /// Đặt lại trạng thái nút Skip về OFF khi bắt đầu hoặc restart trận đấu.
    /// </summary>
    public void ResetForNewBattle()
    {
        isExecutingSkip = false;
        EnsureReferences();

        if (actionButton != null)
        {
            actionButton.SetOn(false, notify: false);
        }
    }

    public void SetLocked(bool locked)
    {
        isLocked = locked;
        EnsureReferences();

        if (actionButton != null)
        {
            actionButton.SetLocked(locked);
        }

        if (uiButton != null)
        {
            uiButton.interactable = !locked;
        }
    }

    private void HandleButtonClick()
    {
        if (isLocked) return;
        ExecuteSkip();
    }

    private void HandleActionButtonToggleChanged(bool isOn)
    {
        if (isLocked)
        {
            if (actionButton != null && actionButton.IsOn)
            {
                actionButton.SetOn(false, notify: false);
            }
            return;
        }

        if (isOn && !isExecutingSkip)
        {
            ExecuteSkip();
        }
    }

    /// <summary>
    /// Kích hoạt bỏ qua trận đấu: Trực tiếp gọi BattleSkipService tính toán và yêu cầu Controller đồng bộ.
    /// </summary>
    public void ExecuteSkip()
    {
        if (isLocked || isExecutingSkip) return;

        var battleCtrl = CombatBattleController.Instance;
        if (battleCtrl == null || battleCtrl.BattleManager == null)
        {
            Debug.LogWarning("⚠️ [BattleSkipController] Không tìm thấy CombatBattleController hoặc BattleManager!");
            return;
        }

        if (battleCtrl.CurrentBattleState != BattleState.InProgress)
        {
            Debug.LogWarning("⚠️ [BattleSkipController] Trận đấu hiện không ở trạng thái InProgress để Skip!");
            return;
        }

        try
        {
            isExecutingSkip = true;

            // Bật visual vàng nhấp nháy trên nút (notify: false để triệt tiêu mọi khả năng tạo vòng lặp sự kiện)
            if (actionButton != null)
            {
                actionButton.SetOn(true, notify: false);
            }

            Debug.Log("⏩ [BattleSkipController] ════ BẮT ĐẦU SKIP QUA BATTLESKIPSERVICE ════");

            // 1. Yêu cầu CombatBattleController tạm dừng các coroutine diễn hoạt và bật cờ IsSkippingBattle
            battleCtrl.BeginSkipBattle();

            // 2. BattleSkipController TRỰC TIẾP gọi BattleSkipService để tính toán ngầm
            BattleSkipResult result = SkipService.FastResolve(battleCtrl.BattleManager);

            Debug.Log($"🏁 [BattleSkipController] BattleSkipService tính xong: {result.SimulatedTurns} lượt (Xả {result.UltimatesExecuted} Tuyệt Kỹ) ➔ Kết Quả: {result.FinalState}");

            // 3. Yêu cầu CombatBattleController cập nhật lại View và hiển thị kết quả
            battleCtrl.EndSkipBattle(result);
        }
        finally
        {
            isExecutingSkip = false;
        }
    }
}
