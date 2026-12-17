using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối toàn bộ vòng đời của Màn Chiến Đấu (Combat Scene / Grid Battle).
/// <para>
/// 1. Tự động đọc dữ liệu Đội hình Người chơi (<see cref="FormationStorageService"/>) qua <see cref="CombatFormationSpawner"/>.
/// 2. Bố trí các Tướng Phe Ta và Phe Địch vào đúng ô trên Lưới 3x3 (<see cref="BattleGrid"/>).
/// 3. Khởi tạo và điều khiển luồng chiến đấu (<see cref="GridBattleManager"/>).
/// 4. Hỗ trợ chạy tự động từng lượt hoặc theo nhịp thời gian thực qua Coroutine.
/// 5. Cung cấp bảng điều khiển nhanh OnGUI và ContextMenu tiện lợi trong Unity Editor.
/// </para>
/// </summary>
public class CombatBattleController : MonoBehaviour
{
    [Header("── Các Thành Phần Liên Quan (Components) ─────────")]
    [SerializeField] private CombatBattlefieldLayout battlefieldLayout;
    [SerializeField] private CombatFormationSpawner formationSpawner;

    [Header("── Thiết Lập Trận Đấu (Battle Settings) ───────────")]
    [Tooltip("Tự động đọc đội hình và bắt đầu trận đấu khi bấm Play")]
    [SerializeField] private bool autoStartOnPlay = false;

    [Tooltip("Thời gian trễ giữa các lượt khi chạy Auto Battle (giây)")]
    [Range(0.2f, 3.0f)]
    [SerializeField] private float turnIntervalSeconds = 1.0f;

    [Tooltip("Thời gian chờ kết toán sau khi kích hoạt nội tại đầu trận để người chơi nhìn rõ hiệu ứng trước khi vào lượt (giây)")]
    [Range(0f, 4.0f)]
    [SerializeField] private float combatStartSettleSeconds = 1.2f;

    [Tooltip("Thời gian chờ để người chơi nhìn rõ hiệu ứng đầu lượt (DoT/HoT...) trước khi Tướng ra chiêu (giây)")]
    [Range(0f, 3.0f)]
    [SerializeField] private float turnStartEffectSettleSeconds = 0.9f;

    [Tooltip("Thời gian chốt (kết toán) sau khi chiêu thức xong để hiệu ứng trúng đòn/sát thương kịp hiển thị trước khi sang lượt sau (giây)")]
    [Range(0f, 3.0f)]
    [SerializeField] private float postActionEffectSettleSeconds = 0.7f;

    [Tooltip("Số Điểm Kỹ Năng khởi đầu của Phe Ta (Mặc định: 3/5 SP)")]
    [SerializeField] private int initialSkillPoints = 3;
    [SerializeField] private int maxSkillPoints = 5;

    [Header("── Giao Diện Kiểm Thử (Debug GUI) ─────────────────")]
    [SerializeField] private bool showDebugGui = true;

    // Runtime Objects
    public BattleGrid BattleGrid { get; private set; }
    public GridBattleManager BattleManager { get; private set; }
    public ISkillPointService AllySkillPoints { get; private set; }
    public BattleState CurrentBattleState => BattleManager != null ? BattleManager.State : BattleState.NotStarted;
    public bool IsCombatStarting { get; private set; }

    public static CombatBattleController Instance { get; private set; }

    /// <summary>
    /// Cho biết trận đấu có đang hoạt động (đang chuẩn bị/diễn hoạt đầu trận hoặc đang InProgress) hay không.
    /// </summary>
    public static bool IsBattleActive => Instance != null && (Instance.CurrentBattleState == BattleState.InProgress || Instance.IsCombatStarting);

    public List<HeroCombatController> Allies { get; private set; } = new List<HeroCombatController>();
    public List<HeroCombatController> Enemies { get; private set; } = new List<HeroCombatController>();

    // Events
    public event Action OnBattlefieldPrepared;
    public event Action OnBattleStarted;
    public event Action<HeroCombatController> OnTurnStarted;
    public event Action<HeroCombatController> OnTurnFinished;
    public event Action<HeroCombatController> OnTurnVisualCompleted;
    public event Action<BattleState> OnBattleEnded;

    // ── Hàng Đợi Cắt Lượt Tuyệt Kỹ (Ultimate Interrupt Queue) ──────────
    private readonly Queue<HeroCombatController> ultimateQueue = new Queue<HeroCombatController>();
    private Coroutine processUltimateQueueCoroutine;

    /// <summary>Có Tuyệt Kỹ nào đang chờ trong hàng đợi cắt lượt hay không.</summary>
    public bool HasPendingUltimates => ultimateQueue != null && ultimateQueue.Count > 0;

    /// <summary>Đang trong quá trình thi triển một Tuyệt Kỹ cắt lượt hay không.</summary>
    public bool IsExecutingUltimate { get; private set; }

    /// <summary>Tướng đang trực tiếp thi triển Tuyệt Kỹ trong lượt cắt lượt hiện tại (nếu có).</summary>
    public HeroCombatController CurrentUltimateCaster { get; private set; }

    /// <summary>Bắn ra khi có một Tuyệt Kỹ được yêu cầu đưa vào hàng đợi: (Caster).</summary>
    public event Action<HeroCombatController> OnUltimateRequested;

    /// <summary>Bắn ra khi một Tuyệt Kỹ cắt lượt bắt đầu thi triển: (Caster).</summary>
    public event Action<HeroCombatController> OnUltimateStarted;

    /// <summary>Bắn ra khi một Tuyệt Kỹ cắt lượt thi triển xong hoàn toàn: (Caster).</summary>
    public event Action<HeroCombatController> OnUltimateExecuted;

    /// <summary>Bắn ra khi một Tuyệt Kỹ cắt lượt kết thúc hoàn toàn (bao gồm diễn hoạt và dọn dẹp) trở lại lượt đấu: (Caster).</summary>
    public event Action<HeroCombatController> OnUltimateEnded;

    // ── Điều Khiển Lượt Người Chơi (Manual Player Turns) ───────────────
    [Header("── Điều Khiển Lượt Người Chơi (Manual Player Turns) ──")]
    [Tooltip("BẬT: Khi đến lượt Phe Ta sẽ chờ người chơi nhấn nút trên PanelButtonSkill.\nTẮT: Tự động hoàn toàn (Auto Battle).")]
    [SerializeField] private bool manualPlayerTurns = true;
    public bool IsManualPlayerTurns
    {
        get => manualPlayerTurns;
        set => SetAutoBattle(!value);
    }

    /// <summary>
    /// Cho biết trận đấu có đang ở chế độ Tự Động (Auto-Battle) hay không.
    /// Khi BẬT: Tất cả Tướng Đồng Minh (Ally) sẽ tự động hành động tương tự như Kẻ Địch (Enemy),
    /// bao gồm tự động xả Tuyệt Kỹ chen lượt khi đầy 100 Nộ, dùng Chiến Kỹ nếu đủ SP và đánh thường nạp điểm.
    /// </summary>
    public bool IsAutoBattle
    {
        get => !manualPlayerTurns;
        set => SetAutoBattle(value);
    }

    /// <summary>Bắn ra khi trạng thái Tự Động (Auto-Battle) thay đổi: (isAuto).</summary>
    public event Action<bool> OnAutoBattleToggled;

    /// <summary>
    /// Bật hoặc tắt chế độ Tự Động (Auto Battle).
    /// </summary>
    public void SetAutoBattle(bool enabled)
    {
        if (ArenaBattleContext.HasActiveArenaMatch && !enabled)
        {
            enabled = true;
        }

        manualPlayerTurns = !enabled;
        Debug.Log($"🤖 [CombatBattleController] Chế độ Tự Động (Auto Battle): {(enabled ? "<color=yellow>BẬT (Allies tự động đánh & xả nộ như quái)</color>" : "<color=white>TẮT (Điều khiển tay)</color>")}");

        OnAutoBattleToggled?.Invoke(enabled);

        if (enabled)
        {
            // 1. Nếu đang dừng chờ người chơi bấm chiêu, lập tức hủy chờ và cho Tướng tự đánh ngay
            if (IsWaitingForPlayerInput)
            {
                Debug.Log("🤖 [CombatBattleController] Đang trong lượt Phe Ta -> Tự động ra chiêu ngay lập tức!");
                IsWaitingForPlayerInput = false;
                hasReceivedPlayerInput = false;
                if (skillPanelUI != null)
                {
                    skillPanelUI.HandleTurnEnded();
                }
            }

            // 2. Kích hoạt xả Tuyệt Kỹ ngay cho bất kỳ Ally nào đã sẵn sàng 100 Nộ
            if (Allies != null)
            {
                foreach (var ally in Allies)
                {
                    if (ally != null && ally.CanUnleashUltimate)
                    {
                        CheckAndTriggerAutoUltimate(ally);
                    }
                }
            }
        }
    }

    [Header("── Cơ Chế Tuyệt Kỹ Chen Lượt Kẻ Địch (Enemy Cut-In Ultimate) ──")]
    [Tooltip("Cho phép Kẻ Địch chen lượt (Cut-In) ngay lập tức khi đầy 100 Nộ khí (Chuẩn Honkai Star Rail), kích hoạt trọn bộ hiệu ứng: làm tối cảnh, rọi đèn, zoom cận cảnh camera 2s và Cut-In UI Phe Địch (Team = 1).")]
    [SerializeField] private bool allowEnemyCutInUltimate = true;
    public bool AllowEnemyCutInUltimate
    {
        get => allowEnemyCutInUltimate;
        set => allowEnemyCutInUltimate = value;
    }

    [Header("── Giao Diện Kỹ Năng Người Chơi (Skill Panel UI) ──")]
    [SerializeField] private CombatSkillPanelUI skillPanelUI;
    public CombatSkillPanelUI SkillPanelUI => skillPanelUI;

    [Header("── Bảng Tổng Sát Thương (Total Damage Panel) ────────")]
    [SerializeField] private PanelTotalDameUI totalDamePanelUI;
    public PanelTotalDameUI TotalDamePanelUI => totalDamePanelUI;

    [Header("── Bảng Thống Kê Chi Tiết Sát Thương (Dame Detail Panel) ──")]
    [SerializeField] private PanelDameDetailUI dameDetailPanelUI;
    public PanelDameDetailUI DameDetailPanelUI => dameDetailPanelUI;

    /// <summary>Cho biết trận đấu có đang trong quá trình mô phỏng nhanh để Skip trận hay không.</summary>
    public bool IsSkippingBattle { get; private set; }

    /// <summary>Cho biết trận đấu có đang tạm dừng chờ người chơi bấm nút chọn chiêu hay không.</summary>
    public bool IsWaitingForPlayerInput { get; private set; }

    /// <summary>Bắn ra khi đến lượt Tướng Phe Ta và bắt đầu chờ người chơi chọn chiêu thức trên Panel: (Hero).</summary>
    public event Action<HeroCombatController> OnAllyTurnWaitingForInput;

    /// <summary>Bắn ra khi người chơi đã chốt lệnh kỹ năng xong: (Hero, SkillType).</summary>
    public event Action<HeroCombatController, BattleSkillType> OnPlayerSkillSubmitted;

    private bool hasReceivedPlayerInput;
    private BattleSkillType selectedPlayerSkillType;
    private HeroCombatController selectedPlayerTarget;
    private bool hasProcessedCampaignCompletion;

    private Coroutine autoBattleCoroutine;

    // Cờ đánh dấu có hiệu ứng hiển thị (hồi máu / nhận sát thương) phát sinh trong pha đang đo
    private bool effectEventSinceMark;

    private void Awake()
    {
        Instance = this;
        if (battlefieldLayout == null) battlefieldLayout = GetComponent<CombatBattlefieldLayout>() ?? FindFirstObjectByType<CombatBattlefieldLayout>();
        if (formationSpawner == null) formationSpawner = GetComponent<CombatFormationSpawner>() ?? FindFirstObjectByType<CombatFormationSpawner>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        EnsureSkillPanelAttached();
        EnsureAutoBattleToggleControllerAttached();
        EnsureBattleSkipControllerAttached();
        EnsureBattlePauseControllerAttached();
        EnsureBattleResultControllerAttached();

        // Tự động kết nối TurnIndicatorManager để hiển thị VFX chỉ định lượt
        if (TurnIndicatorManager.Instance != null)
        {
            TurnIndicatorManager.Instance.ConnectToBattleController(this);
        }

        // Tự động kết nối UltimateSpotlightView để làm tối không gian và rọi đèn khi nộ
        if (UltimateSpotlightView.Instance != null)
        {
            UltimateSpotlightView.Instance.TryConnectToBattleController();
        }

        // Tự động kết nối và nạp PanelTotalDameUI
        if (totalDamePanelUI == null)
        {
            totalDamePanelUI = PanelTotalDameUI.EnsureInstanceAvailable();
        }

        if (dameDetailPanelUI == null)
        {
            dameDetailPanelUI = FindFirstObjectByType<PanelDameDetailUI>(FindObjectsInactive.Include);
        }

        OnBattleEnded -= HandleBattleEndedForCampaign;
        OnBattleEnded += HandleBattleEndedForCampaign;

        // Đảm bảo bộ nhớ đệm RAM luôn sẵn sàng (kể cả khi chạy trực tiếp BattleScene trong Editor)
        CombatResourceCache.EnsurePreloadedImmediate();

        // Nếu BattleScene đang được nạp bởi LoadingScene (và LoadingScene đang hiện diện trên màn hình),
        // LoadingScene sẽ chủ động gọi SetupBattlefieldFromSavedFormation(), làm nóng toàn bộ VFX/Animation vào RAM,
        // rồi mới gọi StartBattle() ngay trước khi gỡ màn hình Loading.
        if (BattleLoadingPreloadService.Instance.IsBattlePreloadInProgress &&
            UnityEngine.SceneManagement.SceneManager.GetSceneByName(BattleLoadingPreloadService.LOADING_SCENE_NAME).isLoaded)
        {
            return;
        }

        BattleLoadingPreloadService.Instance.ResetPreloadState();

        if (autoStartOnPlay || CampaignBattleContext.HasActiveCampaignStage)
        {
            SetupBattlefieldFromSavedFormation();
            StartBattle();
        }
    }

    public void EnsureSkillPanelAttached()
    {
        if (skillPanelUI == null)
        {
            skillPanelUI = FindFirstObjectByType<CombatSkillPanelUI>(FindObjectsInactive.Include);
        }
        if (skillPanelUI == null)
        {
            var panelObj = GameObject.Find("PanelButtonSkill");
            if (panelObj != null)
            {
                skillPanelUI = panelObj.GetComponent<CombatSkillPanelUI>() ?? panelObj.AddComponent<CombatSkillPanelUI>();
            }
            else
            {
                var allGameObjects = Resources.FindObjectsOfTypeAll<GameObject>();
                foreach (var go in allGameObjects)
                {
                    if (go.name.Equals("PanelButtonSkill", StringComparison.OrdinalIgnoreCase) && go.scene.isLoaded)
                    {
                        skillPanelUI = go.GetComponent<CombatSkillPanelUI>() ?? go.AddComponent<CombatSkillPanelUI>();
                        break;
                    }
                }
            }
        }

        if (skillPanelUI != null)
        {
            skillPanelUI.ConnectToBattleController(this);
            Debug.Log($"🔧 [CombatBattleController] Đã kết nối thành công với CombatSkillPanelUI trên '{skillPanelUI.gameObject.name}'!");
        }
    }

    public void EnsureAutoBattleToggleControllerAttached()
    {
        if (FindFirstObjectByType<AutoBattleToggleController>(FindObjectsInactive.Include) != null) return;

        var allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (var go in allObjects)
        {
            if (go.name.Equals("Auto", StringComparison.OrdinalIgnoreCase) && go.scene.isLoaded)
            {
                var toggleCtrl = go.GetComponent<AutoBattleToggleController>() ?? go.AddComponent<AutoBattleToggleController>();
                Debug.Log($"🤖 [CombatBattleController] Đã tự động kết nối AutoBattleToggleController với nút '{go.name}'!");
                break;
            }
        }
    }

    public void EnsureBattleSkipControllerAttached()
    {
        if (FindFirstObjectByType<BattleSkipController>(FindObjectsInactive.Include) != null) return;

        var allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (var go in allObjects)
        {
            if (go.name.Equals("Skip", StringComparison.OrdinalIgnoreCase) && go.scene.isLoaded)
            {
                var skipCtrl = go.GetComponent<BattleSkipController>() ?? go.AddComponent<BattleSkipController>();
                Debug.Log($"⏩ [CombatBattleController] Đã tự động kết nối BattleSkipController với nút '{go.name}'!");
                break;
            }
        }
    }

    public void EnsureBattlePauseControllerAttached()
    {
        if (FindFirstObjectByType<BattlePauseController>(FindObjectsInactive.Include) != null) return;

        var allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (var go in allObjects)
        {
            if (go.name.Equals("Pause", StringComparison.OrdinalIgnoreCase) && go.scene.isLoaded)
            {
                var pauseCtrl = go.GetComponent<BattlePauseController>() ?? go.AddComponent<BattlePauseController>();
                Debug.Log($"⏸️ [CombatBattleController] Đã tự động kết nối BattlePauseController với nút '{pauseCtrl.gameObject.name}'!");
                break;
            }
        }
    }

    public void EnsureBattleResultControllerAttached()
    {
        var existing = BattleResultController.Instance
                    ?? FindFirstObjectByType<BattleResultController>(FindObjectsInactive.Include);
        if (existing != null)
        {
            existing.EnsureView();
            existing.ConnectToBattleController(this);
            return;
        }

        GameObject targetHost = GameObject.Find("ViewUI") ?? gameObject;
        var resultCtrl = targetHost.GetComponent<BattleResultController>() ?? targetHost.AddComponent<BattleResultController>();
        resultCtrl.EnsureView();
        resultCtrl.ConnectToBattleController(this);
        Debug.Log($"🏆 [CombatBattleController] Đã tự động kết nối BattleResultController trên '{targetHost.name}'!");
    }

    // ── BƯỚC 1: ĐỌC ĐỘI HÌNH & XẾP LÊN SÂN ĐẤU ──────────────────────────────

    /// <summary>
    /// Đọc dữ liệu đội hình đã lưu của người chơi và sinh các tướng ra sân đấu 3x3.
    /// </summary>
    [ContextMenu("📂 1. Đọc Đội Hình Người Chơi & Xếp Lên Sân")]
    public void SetupBattlefieldFromSavedFormation()
    {
        ResetBattlefield();
        ApplyBattleEnvironmentMode();

        Debug.Log("╔════════════════════════════════════════════════════════════════════════╗");
        Debug.Log("║          🚀 KHỞI TẠO CHIẾN TRƯỜNG DỰA TRÊN ĐỘI HÌNH NGƯỜI CHƠI         ║");
        Debug.Log("╚════════════════════════════════════════════════════════════════════════╝");

        // 1. Khởi tạo Lưới Trận Hình theo Layout (Mặc định 3x3 theo quy chuẩn dự án)
        int rows = battlefieldLayout != null ? battlefieldLayout.GridRows : BattleGrid.DEFAULT_ROWS;
        int cols = battlefieldLayout != null ? battlefieldLayout.GridColumns : BattleGrid.DEFAULT_COLUMNS;
        BattleGrid = new BattleGrid(rows, cols);

        // 2. Khởi tạo Điểm Kỹ Năng Phe Ta
        AllySkillPoints = new SkillPointService(startPoints: initialSkillPoints, maxPoints: maxSkillPoints);
        AllySkillPoints.OnSkillPointsChanged += (cur, max) =>
        {
            Debug.Log($"   💎 [TEAM SP] Điểm Kỹ Năng Phe Ta: [{cur}/{max}]");
        };

        // 3. Đọc dữ liệu đội hình người chơi và sinh Phe Ta
        if (formationSpawner != null)
        {
            Allies = formationSpawner.SpawnPlayerFormation(BattleGrid, AllySkillPoints, transform);
            Enemies = formationSpawner.SpawnEnemyFormation(BattleGrid, transform);
        }
        else
        {
            Debug.LogError("[CombatBattleController] Thiếu CombatFormationSpawner trên Scene!");
            return;
        }

        // Tắt khả năng kéo thả DraggableHero trên tất cả tướng trên sân đấu
        DisableDraggableHeroesOnBattlefield();

        // 4. Đăng ký sự kiện sát thương, tử trận và chen lượt Tuyệt Kỹ
        RegisterCombatLogs(Allies);
        RegisterCombatLogs(Enemies);
        RegisterUltimateTriggers(Allies);
        RegisterUltimateTriggers(Enemies);

        // 5. Khởi tạo GridBattleManager
        BattleManager = new GridBattleManager(BattleGrid, AllySkillPoints);
        BattleManager.OnTurnStarted += (hero) => OnTurnStarted?.Invoke(hero);
        BattleManager.OnTurnFinished += (hero) => OnTurnFinished?.Invoke(hero);
        BattleManager.OnBattleEnded += (state) => OnBattleEnded?.Invoke(state);

        if (dameDetailPanelUI != null)
        {
            dameDetailPanelUI.SetupHeroes(this);
        }

        Debug.Log(BattleGrid.GetAsciiGrid());
        Debug.Log("✅ [CombatBattleController] Đã chuẩn bị xong chiến trường! Sẵn sàng bấm Bắt Đầu Trận Đấu.");

        OnBattlefieldPrepared?.Invoke();
    }

    /// <summary>
    /// Triệu hồi đồng minh chi viện (Guest / Tutorial) vào ô trống trên sân Phe Ta giữa trận đấu.
    /// </summary>
    public HeroCombatController SpawnAllyReinforcement(
        string heroId,
        int preferredSlotIndex = -1,
        float hpOverride = 0f,
        float atkOverride = 0f,
        float defOverride = 0f,
        float speedOverride = 0f,
        bool grantFullRage = true,
        bool pullToNextTurn = true,
        float rallyHealPercent = 0.30f)
    {
        if (string.IsNullOrWhiteSpace(heroId) || BattleGrid == null || formationSpawner == null)
        {
            return null;
        }

        string cleanHeroId = heroId.Trim();
        string bareTarget = cleanHeroId.StartsWith("hero_", StringComparison.OrdinalIgnoreCase)
            ? cleanHeroId.Substring("hero_".Length)
            : cleanHeroId;

        HeroCombatController existingAlive = Allies != null
            ? Allies.Find(a => a != null && !a.IsDead &&
                (string.Equals(a.HeroId, cleanHeroId, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(
                     a.HeroId.StartsWith("hero_", StringComparison.OrdinalIgnoreCase) ? a.HeroId.Substring("hero_".Length) : a.HeroId,
                     bareTarget,
                     StringComparison.OrdinalIgnoreCase)))
            : null;

        if (existingAlive != null)
        {
            if (existingAlive.RuntimeStats != null)
            {
                existingAlive.ReceiveHeal((int)Mathf.Max(1f, existingAlive.RuntimeStats.MaxHp), existingAlive);
                if (grantFullRage)
                {
                    existingAlive.RuntimeStats.SetRage(existingAlive.RuntimeStats.MaxRage);
                    existingAlive.NotifyRageChanged();
                }
            }
            if (pullToNextTurn)
            {
                BattleManager?.TurnQueue?.PullHeroToNext(existingAlive);
            }
            return existingAlive;
        }

        if (rallyHealPercent > 0f && Allies != null)
        {
            for (int i = 0; i < Allies.Count; i++)
            {
                var ally = Allies[i];
                if (ally != null && !ally.IsDead && ally.RuntimeStats != null)
                {
                    int healAmt = Mathf.Max(1, Mathf.RoundToInt(ally.RuntimeStats.MaxHp * rallyHealPercent));
                    ally.ReceiveHeal(healAmt, ally);
                }
            }
        }

        BattleGrid.CleanDeadUnits();
        int targetRow = -1;
        int targetCol = -1;

        if (preferredSlotIndex >= 0 && preferredSlotIndex <= 8)
        {
            int r = preferredSlotIndex / BattleGrid.Columns;
            int c = preferredSlotIndex % BattleGrid.Columns;
            var cell = BattleGrid.GetCell(r, c, TeamSide.Ally);
            if (cell != null && cell.Occupant == null)
            {
                targetRow = r;
                targetCol = c;
            }
        }

        if (targetRow < 0)
        {
            int[] fallbackOrder = { 3, 5, 0, 2, 1, 4, 6, 8, 7 };
            for (int i = 0; i < fallbackOrder.Length; i++)
            {
                int slotIdx = fallbackOrder[i];
                int r = slotIdx / BattleGrid.Columns;
                int c = slotIdx % BattleGrid.Columns;
                var cell = BattleGrid.GetCell(r, c, TeamSide.Ally);
                if (cell != null && cell.Occupant == null)
                {
                    targetRow = r;
                    targetCol = c;
                    break;
                }
            }
        }

        if (targetRow < 0)
        {
            Debug.LogWarning($"[CombatBattleController] Không còn ô trống trên lưới Phe Ta để chi viện {cleanHeroId}.");
            return null;
        }

        if (AllySkillPoints == null)
        {
            AllySkillPoints = new SkillPointService(initialSkillPoints, maxSkillPoints);
        }

        HeroCombatController reinforcement = formationSpawner.SpawnGuestAllyHero(
            cleanHeroId,
            targetRow,
            targetCol,
            AllySkillPoints,
            transform,
            hpOverride,
            atkOverride,
            defOverride,
            speedOverride);

        if (reinforcement == null) return null;

        BattleGrid.PlaceHero(reinforcement, targetRow, targetCol, TeamSide.Ally);
        if (Allies == null) Allies = new List<HeroCombatController>();
        Allies.Add(reinforcement);

        var singleList = new List<HeroCombatController> { reinforcement };
        RegisterCombatLogs(singleList);
        RegisterUltimateTriggers(singleList);

        List<HeroCombatController> aliveAllies = BattleGrid.GetHeroes(TeamSide.Ally, aliveOnly: true);
        List<HeroCombatController> aliveEnemies = BattleGrid.GetHeroes(TeamSide.Enemy, aliveOnly: true);
        reinforcement.OnCombatStart(aliveAllies, aliveEnemies);

        if (grantFullRage && reinforcement.RuntimeStats != null)
        {
            reinforcement.RuntimeStats.SetRage(reinforcement.RuntimeStats.MaxRage);
            reinforcement.NotifyRageChanged();
        }

        if (pullToNextTurn)
        {
            BattleManager?.TurnQueue?.PullHeroToNext(reinforcement);
        }

        var hudCtrl = FindFirstObjectByType<HeroFormationHUDController>(FindObjectsInactive.Include);
        hudCtrl?.BindLiveCombatUnits(Allies);
        dameDetailPanelUI?.AddHeroIfMissing(reinforcement);

        return reinforcement;
    }

    private void ApplyBattleEnvironmentMode()
    {
        if (!gameObject.scene.IsValid()) return;

        bool isArena = ArenaBattleContext.HasActiveArenaMatch;
        GameObject[] roots = gameObject.scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];
            if (root == null) continue;

            if (root.name.Equals("Arena", StringComparison.OrdinalIgnoreCase))
            {
                if (root.activeSelf != isArena) root.SetActive(isArena);
            }
            else if (root.name.Equals("Story", StringComparison.OrdinalIgnoreCase))
            {
                if (root.activeSelf == isArena) root.SetActive(!isArena);
            }
            else if (root.name.Equals("Raid", StringComparison.OrdinalIgnoreCase))
            {
                if (root.activeSelf) root.SetActive(false);
            }
        }

        if (isArena)
        {
            SetAutoBattle(true);
        }
    }

    // ── BƯỚC 2: BẮT ĐẦU TRẬN ĐẤU ─────────────────────────────────────────────

    private Coroutine combatStartCoroutine;

    /// <summary>
    /// Kích hoạt trạng thái InProgress, chạy nội tại đầu trận và nạp Turn Queue.
    /// Có chạy chuỗi diễn hoạt hoạt ảnh và kết toán thời gian trước khi vào lượt.
    /// </summary>
    [ContextMenu("⚔️ 2. Bắt Đầu Trận Đấu (Start Battle)")]
    public void StartBattle()
    {
        if (IsCombatStarting) return;

        DisableDraggableHeroesOnBattlefield();

        if (BattleManager == null || BattleManager.State != BattleState.NotStarted)
        {
            SetupBattlefieldFromSavedFormation();
        }

        if (BattleManager != null && BattleManager.State == BattleState.NotStarted)
        {
            if (combatStartCoroutine != null) StopCoroutine(combatStartCoroutine);
            combatStartCoroutine = StartCoroutine(PlayCombatStartRoutine());
        }
    }

    /// <summary>
    /// Chuỗi tiến trình khởi đầu trận đấu đầy đủ:
    /// 1. Kích hoạt nội tại đầu trận (OnCombatStart).
    /// 2. Các tướng phát hoạt ảnh khởi đầu (Started / Intro / Buff).
    /// 3. Chờ mọi hoạt ảnh của các tướng hoàn tất (WaitForAllHeroesIdle).
    /// 4. Chờ kết toán thời gian cho các hiệu ứng (DoT, HoT, Text, VFX) lắng xuống (combatStartSettleSeconds).
    /// 5. Bắn sự kiện OnBattleStarted và sẵn sàng bước vào lượt 1!
    /// </summary>
    public IEnumerator PlayCombatStartRoutine()
    {
        if (IsCombatStarting) yield break;

        if (BattleManager == null || BattleManager.State != BattleState.NotStarted)
        {
            SetupBattlefieldFromSavedFormation();
        }

        if (BattleManager == null || BattleManager.State != BattleState.NotStarted) yield break;

        IsCombatStarting = true;

        Debug.Log("╔════════════════════════════════════════════════════════════════════════╗");
        Debug.Log("║          ✨ KÍCH HOẠT NỘI TẠI & DIỄN HOẠT KHỞI ĐẦU TRẬN ĐẤU ✨         ║");
        Debug.Log("╚════════════════════════════════════════════════════════════════════════╝");

        // 1. Bật hàng đợi xếp lịch hiển thị hiệu ứng để không bị chồng chéo
        EffectPresentationQueue.IsStaggering = true;
        effectEventSinceMark = false;

        try
        {
            BattleManager.StartBattle(verboseLog: true);
        }
        finally
        {
            EffectPresentationQueue.IsStaggering = false;
        }

        // 2. Chờ 1 frame để Animator nhận bool và bắt đầu chuyển State
        yield return null;

        // 3. Chờ mọi hoạt ảnh (Started / Intro / Buff) của toàn bộ tướng hai phe hoàn tất
        yield return WaitForAllHeroesIdle();

        // 4. Chờ thời gian kết toán (Settle) cho mọi hiệu ứng hiển thị (Text, VFX) hoàn tất
        float remainingQueue = EffectPresentationQueue.RemainingSeconds;
        float totalWait = remainingQueue + combatStartSettleSeconds;
        if (totalWait > 0f)
        {
            yield return new WaitForSeconds(totalWait);
        }

        IsCombatStarting = false;
        combatStartCoroutine = null;

        OnBattleStarted?.Invoke();
        Debug.Log("✅ [CombatBattleController] Đã kết toán xong giai đoạn đầu trận! Sẵn sàng giao tranh.");

        // Kiểm tra nếu có Kẻ Địch hoặc Tướng Phe Ta (khi bật Auto) khởi đầu trận đấu đã đầy 100 Nộ thì kích hoạt chen lượt
        if (Enemies != null)
        {
            foreach (var enemy in Enemies)
            {
                if (enemy != null && enemy.CanUnleashUltimate)
                {
                    CheckAndTriggerAutoUltimate(enemy);
                }
            }
        }

        if (!manualPlayerTurns && Allies != null)
        {
            foreach (var ally in Allies)
            {
                if (ally != null && ally.CanUnleashUltimate)
                {
                    CheckAndTriggerAutoUltimate(ally);
                }
            }
        }

        // BẮT ĐẦU VÒNG LẶP TRẬN ĐẤU (AutoBattleRoutine)
        if (autoBattleCoroutine == null)
        {
            Debug.Log("▶️ [CombatBattleController] Tự động bắt đầu vòng lặp trận đấu (AutoBattleRoutine)...");
            RunAutoBattle();
        }
    }

    // ── BƯỚC 3: ĐI LƯỢT TIẾP THEO ────────────────────────────────────────────

    /// <summary>
    /// Thực hiện 1 lượt đánh tiếp theo trong Turn Queue.
    /// </summary>
    [ContextMenu("➡️ 3. Lượt Kế Tiếp (Step Next Turn)")]
    public bool StepNextTurn()
    {
        if (IsCombatStarting)
        {
            Debug.LogWarning("[CombatBattleController] Đang trong quá trình kích hoạt nội tại đầu trận, vui lòng chờ hoàn tất!");
            return false;
        }

        if (IsExecutingUltimate || HasPendingUltimates)
        {
            Debug.LogWarning("[CombatBattleController] Đang có Tuyệt Kỹ ưu tiên đang thi triển, vui lòng chờ hoàn tất!");
            return false;
        }

        if (BattleManager == null || BattleManager.State == BattleState.NotStarted)
        {
            StartBattle();
            return false;
        }

        if (BattleManager != null && BattleManager.State == BattleState.InProgress)
        {
            return BattleManager.StepNextTurn(verboseLog: true);
        }

        return false;
    }

    // ── BƯỚC 4: TỰ ĐỘNG ĐÁNH TOÀN TRẬN ───────────────────────────────────────

    /// <summary>
    /// Tự động chạy trận đấu theo Coroutine với khoảng thời gian chờ giữa các lượt.
    /// </summary>
    [ContextMenu("⏩ 4. Chạy Tự Động Toàn Trận (Auto Battle)")]
    public void RunAutoBattle()
    {
        if (autoBattleCoroutine != null)
        {
            StopCoroutine(autoBattleCoroutine);
        }

        autoBattleCoroutine = StartCoroutine(AutoBattleRoutine());
    }

    private IEnumerator AutoBattleRoutine()
    {
        if (BattleManager == null || BattleManager.State == BattleState.NotStarted)
        {
            yield return PlayCombatStartRoutine();
            if (!CheckAndFinalizeBattleEnd(verboseLog: true))
            {
                yield return new WaitForSeconds(turnIntervalSeconds);
            }
        }
        else if (IsCombatStarting)
        {
            while (IsCombatStarting) yield return null;
            if (!CheckAndFinalizeBattleEnd(verboseLog: true))
            {
                yield return new WaitForSeconds(turnIntervalSeconds);
            }
        }

        while (BattleManager != null && BattleManager.State == BattleState.InProgress)
        {
            // Chờ nếu có Ultimate đang xả hoặc đang chờ trong hàng đợi
            while (IsExecutingUltimate || HasPendingUltimates)
            {
                yield return null;
            }

            if (BattleManager.State != BattleState.InProgress) break;

            // PHA 1: Hiệu ứng đầu lượt (DoT/HoT/Choáng)
            effectEventSinceMark = false;
            EffectPresentationQueue.IsStaggering = true;
            bool canAct;
            try { canAct = BattleManager.BeginTurn(verboseLog: true); }
            finally { EffectPresentationQueue.IsStaggering = false; }

            if (effectEventSinceMark || EffectPresentationQueue.RemainingSeconds > 0f)
            {
                // Chờ cho tới khi mọi hiệu ứng đầu lượt đã xếp lịch hiển thị xong, cộng thêm thời gian lắng xuống
                float wait = EffectPresentationQueue.RemainingSeconds + turnStartEffectSettleSeconds;
                if (wait > 0f) yield return new WaitForSeconds(wait);
            }

            if (CheckAndFinalizeBattleEnd(verboseLog: true)) break;

            // Chờ nếu có Ultimate được bấm trong lúc đang diễn hoạt đầu lượt
            while (IsExecutingUltimate || HasPendingUltimates)
            {
                yield return null;
            }

            if (BattleManager.State != BattleState.InProgress) break;

            if (canAct && BattleManager.State == BattleState.InProgress)
            {
                // PHA 2: Tướng ra chiêu
                effectEventSinceMark = false;
                HeroCombatController activeHero = BattleManager.CurrentActiveHero;
                bool isAlly = activeHero != null && activeHero.Team == TeamSide.Ally;

                if (manualPlayerTurns && isAlly)
                {
                    // LƯỢT PHE TA: Mở bảng chọn kỹ năng và chờ Người Chơi bấm nút
                    IsWaitingForPlayerInput = true;
                    hasReceivedPlayerInput = false;
                    selectedPlayerSkillType = BattleSkillType.NormalAttack;
                    selectedPlayerTarget = null;

                    Debug.Log($"🎮 [CombatBattleController] ═══ LƯỢT PHE TA: 【{activeHero.HeroName}】 ═══ -> Chờ người chơi bấm chiêu trên PanelButtonSkill...");
                    if (skillPanelUI == null) EnsureSkillPanelAttached();
                    if (skillPanelUI != null)
                    {
                        skillPanelUI.HandleAllyTurnWaiting(activeHero);
                    }
                    OnAllyTurnWaitingForInput?.Invoke(activeHero);

                    while (IsWaitingForPlayerInput && !hasReceivedPlayerInput && BattleManager.State == BattleState.InProgress)
                    {
                        // Cho phép chen ngang Ultimate nếu người chơi bấm xả Tuyệt Kỹ trong lúc đang suy nghĩ
                        while (IsExecutingUltimate || HasPendingUltimates)
                        {
                            yield return null;
                        }

                        // Nếu Tướng bất ngờ bị tiêu diệt hoặc trận đấu kết thúc trong lúc chờ
                        if (activeHero == null || activeHero.IsDead || BattleManager.State != BattleState.InProgress)
                        {
                            break;
                        }

                        yield return null;
                    }

                    IsWaitingForPlayerInput = false;

                    if (hasReceivedPlayerInput && activeHero != null && !activeHero.IsDead && BattleManager.State == BattleState.InProgress)
                    {
                        BattleManager.ExecutePlayerTurnAction(selectedPlayerSkillType, selectedPlayerTarget, verboseLog: true);
                    }
                    else if (activeHero != null && !activeHero.IsDead && BattleManager.State == BattleState.InProgress)
                    {
                        // Nếu chuyển sang Auto giữa lúc đang chờ: kiểm tra xả nộ trước nếu đủ
                        if (activeHero.CanUnleashUltimate)
                        {
                            RequestUltimate(activeHero);
                            while (IsExecutingUltimate || HasPendingUltimates)
                            {
                                yield return null;
                            }

                            if (activeHero == null || activeHero.IsDead || BattleManager.State != BattleState.InProgress)
                            {
                                break;
                            }
                        }

                        BattleManager.ExecuteTurnAction(verboseLog: true);
                    }

                    if (skillPanelUI != null)
                    {
                        skillPanelUI.HandleTurnEnded();
                    }
                }
                else
                {
                    // LƯỢT PHE ĐỊCH hoặc chế độ Auto: AI tự động chọn chiêu
                    if (skillPanelUI != null)
                    {
                        skillPanelUI.HandleTurnEnded();
                    }

                    // Chờ nếu có Tuyệt Kỹ đang chen ngang hoàn tất
                    while (IsExecutingUltimate || HasPendingUltimates)
                    {
                        yield return null;
                    }

                    if (activeHero == null || activeHero.IsDead || BattleManager.State != BattleState.InProgress)
                    {
                        break;
                    }

                    // Nếu Tướng vào lượt mà vẫn còn đầy 100 Nộ (chạy qua chuỗi Cinematic cắt cảnh chuẩn):
                    if (activeHero.CanUnleashUltimate)
                    {
                        RequestUltimate(activeHero);
                        while (IsExecutingUltimate || HasPendingUltimates)
                        {
                            yield return null;
                        }

                        if (activeHero == null || activeHero.IsDead || BattleManager.State != BattleState.InProgress)
                        {
                            break;
                        }
                    }

                    BattleManager.ExecuteTurnAction(verboseLog: true);
                }

                // Chờ mọi Tướng (kể cả bên bị đánh) kết thúc hoạt ảnh, rồi để hiệu ứng lắng xuống
                yield return WaitForAllHeroesIdle();

                if (CheckAndFinalizeBattleEnd(verboseLog: true)) break;

                if (effectEventSinceMark && postActionEffectSettleSeconds > 0f)
                {
                    yield return new WaitForSeconds(postActionEffectSettleSeconds);
                }

                OnTurnVisualCompleted?.Invoke(activeHero);
            }

            // Chờ nếu có Ultimate được bấm trong lượt vừa rồi trước khi sang lượt kế tiếp!
            while (IsExecutingUltimate || HasPendingUltimates)
            {
                yield return null;
            }

            if (CheckAndFinalizeBattleEnd(verboseLog: true)) break;

            // Chờ giữa các lượt (nếu có bấm Ultimate trong lúc chờ thì ngắt chờ ngay lập tức để thi triển)
            float intervalTimer = 0f;
            while (intervalTimer < turnIntervalSeconds && !HasPendingUltimates && !IsExecutingUltimate)
            {
                intervalTimer += Time.deltaTime;
                yield return null;
            }
        }

        autoBattleCoroutine = null;
        Debug.Log($"🏁 [CombatBattleController] Trận đấu tự động kết thúc với kết quả: {CurrentBattleState}");
    }

    private bool HasAliveUnitsOnBothSides()
    {
        if (BattleGrid != null)
        {
            return BattleGrid.GetHeroes(TeamSide.Ally, aliveOnly: true).Count > 0
                && BattleGrid.GetHeroes(TeamSide.Enemy, aliveOnly: true).Count > 0;
        }

        return Allies.Exists(h => h != null && !h.IsDead)
            && Enemies.Exists(h => h != null && !h.IsDead);
    }

    private bool CheckAndFinalizeBattleEnd(bool verboseLog = true)
    {
        if (BattleGrid != null) BattleGrid.CleanDeadUnits();
        if (BattleManager != null)
        {
            if (BattleManager.Grid != null) BattleManager.Grid.CleanDeadUnits();
            BattleManager.CheckBattleEnd(verboseLog);
            if (BattleManager.State != BattleState.InProgress)
            {
                ultimateQueue.Clear();
                BattleManager.TurnQueue?.ClearUltimates();
                return true;
            }
        }
        return false;
    }

    private IEnumerator WaitForAllHeroesIdle()
    {
        float timer = 0f;
        const float maxWait = 15.0f;

        // Chờ 1 frame để các View kịp nhận sự kiện và bật IsActing
        yield return null;

        while (timer < maxWait && AnyHeroActing())
        {
            timer += Time.deltaTime;
            yield return null;
        }
    }

    private bool AnyHeroActing()
    {
        foreach (var hero in Allies)
        {
            if (IsHeroActing(hero)) return true;
        }
        foreach (var hero in Enemies)
        {
            if (IsHeroActing(hero)) return true;
        }
        return false;
    }

    private static bool IsHeroActing(HeroCombatController hero)
    {
        if (hero == null) return false;
        if (hero.HasPendingCounter) return true;
        var animView = hero.GetComponent<HeroCombatAnimationView>() ?? hero.GetComponentInChildren<HeroCombatAnimationView>();
        return animView != null && animView.IsActing;
    }

    private IEnumerator WaitForHeroActionComplete(HeroCombatController hero)
    {
        if (hero == null) yield break;
        var animView = hero.GetComponent<HeroCombatAnimationView>() ?? hero.GetComponentInChildren<HeroCombatAnimationView>();
        if (animView == null) yield break;

        float timer = 0f;
        float maxWait = 15.0f;
        while ((animView.IsActing || hero.HasPendingCounter) && timer < maxWait)
        {
            timer += Time.deltaTime;
            yield return null;
        }
    }

    // ── BƯỚC 4.5: BỎ QUA TRẬN ĐẤU (SKIP BATTLE) ──────────────────────────────

    /// <summary>
    /// Chuẩn bị môi trường để Skip trận đấu: Ngắt toàn bộ Coroutine diễn họa,
    /// thu hồi spotlight, làm sạch hàng đợi hiệu ứng và bật cờ IsSkippingBattle.
    /// Được gọi bởi BattleSkipController trước khi chạy BattleSkipService.
    /// </summary>
    public void BeginSkipBattle()
    {
        IsSkippingBattle = true;

        if (autoBattleCoroutine != null)
        {
            StopCoroutine(autoBattleCoroutine);
            autoBattleCoroutine = null;
        }

        if (processUltimateQueueCoroutine != null)
        {
            StopCoroutine(processUltimateQueueCoroutine);
            processUltimateQueueCoroutine = null;
        }

        if (combatStartCoroutine != null)
        {
            StopCoroutine(combatStartCoroutine);
            combatStartCoroutine = null;
        }

        IsCombatStarting = false;
        IsExecutingUltimate = false;
        CurrentUltimateCaster = null;
        IsWaitingForPlayerInput = false;
        hasReceivedPlayerInput = false;

        EffectPresentationQueue.IsStaggering = false;
        if (UltimateSpotlightView.Instance != null)
        {
            UltimateSpotlightView.Instance.RestoreLightingImmediate();
        }
    }

    /// <summary>
    /// Hoàn tất Skip trận đấu sau khi BattleSkipService đã tính toán xong:
    /// Đồng bộ lại Máu/Khiên/Nộ, tư thế tử trận, dọn dẹp Turn Indicator, bắn OnBattleEnded và mở Panel Thắng/Thua.
    /// </summary>
    public void EndSkipBattle(BattleSkipResult result)
    {
        SyncBattlefieldVisualsAfterSkip();

        if (skillPanelUI != null)
        {
            skillPanelUI.HandleTurnEnded();
        }

        IsSkippingBattle = false;
        OnBattleEnded?.Invoke(result.FinalState);

        if (totalDamePanelUI != null)
        {
            totalDamePanelUI.Hide();
        }

        if (dameDetailPanelUI != null)
        {
            dameDetailPanelUI.RefreshAllViews(immediate: true);
        }
    }

    /// <summary>
    /// Bỏ qua phần còn lại của trận đấu (Skip Battle).
    /// Ủy quyền thực thi cho BattleSkipController (nơi trực tiếp quản lý và gọi BattleSkipService).
    /// </summary>
    [ContextMenu("⏩ Bỏ Qua Trận Đấu (Skip Battle)")]
    public void SkipBattle()
    {
        if (BattleManager == null || BattleManager.State != BattleState.InProgress)
        {
            Debug.LogWarning("⚠️ [CombatBattleController] Không thể Skip: Trận đấu chưa bắt đầu hoặc đã kết thúc!");
            return;
        }

        if (BattleSkipController.Instance != null)
        {
            BattleSkipController.Instance.ExecuteSkip();
        }
        else
        {
            BeginSkipBattle();
            IBattleSkipService fallbackService = new BattleSkipService();
            BattleSkipResult result = fallbackService.FastResolve(BattleManager);
            EndSkipBattle(result);
        }
    }

    private void SyncBattlefieldVisualsAfterSkip()
    {
        List<HeroCombatController> allHeroes = new List<HeroCombatController>();
        if (Allies != null) allHeroes.AddRange(Allies);
        if (Enemies != null) allHeroes.AddRange(Enemies);

        foreach (var hero in allHeroes)
        {
            if (hero == null) continue;

            // Cập nhật lại UI thanh máu, nộ, giáp ảo
            hero.NotifyHpChanged();
            hero.NotifyShieldChanged();
            hero.NotifyRageChanged();

            var statusBar = hero.GetComponentInChildren<HeroStatusBarView>(true);
            if (statusBar != null)
            {
                statusBar.RefreshCurrentState();
            }

            var animView = hero.GetComponent<HeroCombatAnimationView>() ?? hero.GetComponentInChildren<HeroCombatAnimationView>();

            if (hero.IsDead)
            {
                if (animView != null)
                {
                    animView.TriggerDie();
                }
            }
            else
            {
                if (animView != null)
                {
                    animView.ResetAllActionBools();
                }
            }
        }

        if (TurnIndicatorManager.Instance != null)
        {
            TurnIndicatorManager.Instance.Hide(immediate: true);
        }
    }

    // ── BƯỚC 5: RESET CHIẾN TRƯỜNG ───────────────────────────────────────────

    /// <summary>
    /// Dọn dẹp chiến trường và các GameObject nhân vật.
    /// </summary>
    [ContextMenu("🔄 5. Reset Trận Đấu")]
    public void ResetBattlefield()
    {
        if (combatStartCoroutine != null)
        {
            StopCoroutine(combatStartCoroutine);
            combatStartCoroutine = null;
        }
        IsCombatStarting = false;

        if (autoBattleCoroutine != null)
        {
            StopCoroutine(autoBattleCoroutine);
            autoBattleCoroutine = null;
        }

        if (processUltimateQueueCoroutine != null)
        {
            StopCoroutine(processUltimateQueueCoroutine);
            processUltimateQueueCoroutine = null;
        }
        IsExecutingUltimate = false;
        ultimateQueue.Clear();
        BattleManager?.TurnQueue?.ClearUltimates();

        if (formationSpawner != null)
        {
            formationSpawner.CleanupSpawnedUnits();
        }

        Allies.Clear();
        Enemies.Clear();
        BattleGrid = null;
        BattleManager = null;
        AllySkillPoints = null;
        hasProcessedCampaignCompletion = false;

        Debug.Log("🧹 [CombatBattleController] Đã dọn dẹp toàn bộ chiến trường!");
    }

    private void HandleBattleEndedForCampaign(BattleState finalState)
    {
        if (hasProcessedCampaignCompletion) return;
        if (finalState != BattleState.Victory && finalState != BattleState.Defeat) return;

        hasProcessedCampaignCompletion = true;

        // Giao quyền hiển thị PanelVictory / PanelDefeat và đồng bộ thưởng cho BattleResultController
        EnsureBattleResultControllerAttached();
        if (BattleResultController.Instance != null)
        {
            return;
        }

        StartCoroutine(CompleteCampaignAndReturnToLobbyRoutine(finalState));
    }

    private IEnumerator CompleteCampaignAndReturnToLobbyRoutine(BattleState finalState)
    {
        bool isVictory = (finalState == BattleState.Victory);
        int totalRounds = BattleManager != null && BattleManager.TurnQueue != null
            ? Mathf.Max(1, BattleManager.TurnQueue.CurrentRoundNumber)
            : 1;

        int fallenAllies = 0;
        if (Allies != null)
        {
            for (int i = 0; i < Allies.Count; i++)
            {
                if (Allies[i] != null && Allies[i].IsDead)
                {
                    fallenAllies++;
                }
            }
        }

        bool serverCallbackDone = false;
        CampaignService.Instance.HandleBattleCompleted(
            isVictory,
            totalRounds,
            fallenAllies,
            onCompleted: _ =>
            {
                serverCallbackDone = true;
            });

        // Chờ ngắn để người chơi nhìn rõ đòn kết liễu và đồng bộ kết quả với Server
        yield return new WaitForSeconds(1.2f);

        float timeout = 4.0f;
        while (!serverCallbackDone && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }

        UnityEngine.SceneManagement.SceneManager.LoadScene("LobbyScene");
    }

    // ── BƯỚC 5b: NHẬN LỆNH KỸ NĂNG TỪ NGƯỜI CHƠI (PLAYER SKILL INPUT) ─────

    /// <summary>
    /// Được gọi từ PanelButtonSkill khi người chơi nhấn nút tung chiêu (Đánh Thường hoặc Chiến Kỹ).
    /// </summary>
    public bool SubmitPlayerSkillAction(BattleSkillType skillType, HeroCombatController target = null)
    {
        if (!IsWaitingForPlayerInput || BattleManager == null || BattleManager.State != BattleState.InProgress)
        {
            Debug.LogWarning("⚠️ [CombatBattleController] Hiện không ở trạng thái chờ người chơi chọn kỹ năng!");
            return false;
        }

        HeroCombatController caster = BattleManager.CurrentActiveHero;
        if (caster == null || caster.IsDead || caster.Team != TeamSide.Ally)
        {
            Debug.LogWarning("⚠️ [CombatBattleController] Tướng hiện tại không hợp lệ hoặc không thuộc Phe Ta!");
            return false;
        }

        if (skillType == BattleSkillType.ActiveSkill)
        {
            if (!caster.CanCastActiveSkill)
            {
                Debug.LogWarning($"⚠️ [CombatBattleController] 【{caster.HeroName}】 không thể dùng Chiến Kỹ lúc này!");
                return false;
            }
            if (AllySkillPoints != null && !AllySkillPoints.CanConsume(1))
            {
                Debug.LogWarning($"⚠️ [CombatBattleController] Không đủ Điểm Kỹ Năng (SP) để dùng Chiến Kỹ! (Hiện có: {AllySkillPoints.CurrentPoints})");
                return false;
            }
        }

        selectedPlayerSkillType = skillType;
        selectedPlayerTarget = target;
        hasReceivedPlayerInput = true;
        IsWaitingForPlayerInput = false;

        Debug.Log($"🎮 [CombatBattleController] Người chơi đã chọn 【{skillType}】 cho 【{caster.HeroName}】!");
        OnPlayerSkillSubmitted?.Invoke(caster, skillType);
        return true;
    }

    // ── BƯỚC 6: XỬ LÝ CẮT LƯỢT TUYỆT KỸ (ULTIMATE CUT-IN / INTERRUPT) ────────

    /// <summary>
    /// Kiểm tra xem một Tướng đã được xếp trong hàng đợi Tuyệt Kỹ hay chưa.
    /// </summary>
    public bool IsUltimateQueued(HeroCombatController hero)
    {
        return hero != null && ultimateQueue != null && ultimateQueue.Contains(hero);
    }

    /// <summary>
    /// Lấy danh sách toàn bộ Tướng đang chờ trong hàng đợi Tuyệt Kỹ chen ngang.
    /// </summary>
    public List<HeroCombatController> GetQueuedUltimates()
    {
        return ultimateQueue != null ? ultimateQueue.Where(h => h != null && !h.IsDead).ToList() : new List<HeroCombatController>();
    }

    /// <summary>
    /// Yêu cầu thi triển Tuyệt Kỹ ngay lập tức (Cắt lượt / Ultimate Interrupt Cut-in).
    /// <para>
    /// - Không cần chờ đến lượt của Tướng trong Turn Queue!
    /// - Nếu đang có nhân vật khác đang thực hiện dở hành động (tấn công/lướt/diễn hoạt), 
    ///   sẽ đưa vào hàng đợi ưu tiên và chờ nhân vật đó kết thúc hoàn toàn.
    /// - Ngay khi nhân vật hiện tại kết thúc hành động (hoặc nếu sân đấu đang rảnh), 
    ///   Tuyệt Kỹ sẽ được kích hoạt tức thì trước khi lượt bình thường tiếp diễn!
    /// </para>
    /// <summary>
    /// Cheat tiện ích: Nạp đầy nộ khí toàn bộ Tướng phe ta để test nhanh Ultimate trên HUD.
    /// </summary>
    [ContextMenu("⚡ Nạp Đầy Nộ Khí Toàn Bộ Phe Ta (Cheat Test Ultimate)")]
    public void CheatFillAlliesRage()
    {
        if (Allies != null)
        {
            foreach (var ally in Allies)
            {
                if (ally != null && ally.RuntimeStats != null)
                {
                    ally.RuntimeStats.CurrentRage = ally.RuntimeStats.MaxRage;
                    Debug.Log($"⚡ [Cheat] Đã nạp đầy {ally.RuntimeStats.MaxRage} Nộ khí cho 【{ally.HeroName}】!");
                }
            }
        }
    }

    /// <summary>
    /// Yêu cầu thi triển Tuyệt Kỹ (Ultimate) tức thì từ người chơi (thông qua HUD UI).
    /// </summary>
    public bool RequestUltimate(HeroCombatController hero)
    {
        if (BattleManager != null && BattleManager.State != BattleState.InProgress && !IsCombatStarting) return false;
        if (!HasAliveUnitsOnBothSides()) return false;

        if (hero == null || hero.IsDead)
        {
            Debug.LogWarning("⚠️ [CombatBattleController] Không thể dùng Tuyệt Kỹ: Tướng không tồn tại hoặc đã tử trận!");
            return false;
        }

        if (!hero.CanAct || hero.IsStunned)
        {
            Debug.LogWarning($"⚠️ [CombatBattleController] 【{hero.HeroName}】 đang bị Choáng/Khống chế cứng, không thể tung Tuyệt Kỹ!");
            return false;
        }

        if (!hero.CanUnleashUltimate)
        {
            Debug.LogWarning($"⚠️ [CombatBattleController] {hero.HeroName} chưa đủ Nộ khí ({hero.RuntimeStats.CurrentRage:F0}/{hero.RuntimeStats.MaxRage:F0}) để tung Tuyệt Kỹ!");
            return false;
        }

        if (ultimateQueue.Contains(hero))
        {
            Debug.Log($"⏳ [CombatBattleController] {hero.HeroName} đã được xếp vào hàng đợi Tuyệt Kỹ, đang chờ thời điểm thi triển!");
            return true;
        }

        Debug.Log($"⚡ [CombatBattleController] Nhận lệnh xả Tuyệt Kỹ tức thì từ 【{hero.HeroName}】! (Đã đưa vào hàng đợi cắt lượt ưu tiên)");
        ultimateQueue.Enqueue(hero);
        BattleManager?.TurnQueue?.EnqueueUltimate(hero);
        OnUltimateRequested?.Invoke(hero);

        if (processUltimateQueueCoroutine == null)
        {
            processUltimateQueueCoroutine = StartCoroutine(ProcessUltimateQueueRoutine());
        }

        return true;
    }

    private IEnumerator ProcessUltimateQueueRoutine()
    {
        IsExecutingUltimate = true;
        try
        {
            while (ultimateQueue.Count > 0)
            {
                HeroCombatController caster = ultimateQueue.Peek();
                if (caster == null || caster.IsDead || !caster.CanUnleashUltimate || !caster.CanAct || caster.IsStunned)
                {
                    ultimateQueue.Dequeue();
                    BattleManager?.TurnQueue?.RemoveUltimate(caster);
                    continue;
                }

                // 1. Chờ cho bất kỳ nhân vật nào đang ra đòn / di chuyển / diễn hoạt kết thúc hoàn toàn
                yield return WaitForAllHeroesIdle();

                if (CheckAndFinalizeBattleEnd(verboseLog: true)) break;

                // Chờ hiệu ứng kết toán lắng xuống nếu có
                if (effectEventSinceMark && postActionEffectSettleSeconds > 0f)
                {
                    yield return new WaitForSeconds(postActionEffectSettleSeconds);
                }

                // Kiểm tra lại sau khi chờ (phòng trường hợp caster bị tiêu diệt hoặc dính Choáng trong lúc nhân vật kia đánh)
                if (caster == null || caster.IsDead || !caster.CanUnleashUltimate || !caster.CanAct || caster.IsStunned)
                {
                    ultimateQueue.Dequeue();
                    BattleManager?.TurnQueue?.RemoveUltimate(caster);
                    continue;
                }

                caster = ultimateQueue.Dequeue();
                BattleManager?.TurnQueue?.RemoveUltimate(caster);
                CurrentUltimateCaster = caster;
                OnUltimateStarted?.Invoke(caster);

                // 2. Tìm mục tiêu phù hợp cho Tuyệt Kỹ của Caster
                HeroCombatController target = GetDefaultTargetForUltimate(caster);

                Debug.Log($"🔥 [CombatBattleController] ═══ ⚡ CẮT LƯỢT: 【{caster.HeroName}】 TUNG TUYỆT KỸ! ═══ (Mục tiêu: {target?.HeroName ?? "Toàn thể"})");

                List<HeroCombatController> allies = caster.Team == TeamSide.Ally ? Allies : Enemies;
                List<HeroCombatController> opponents = caster.Team == TeamSide.Ally ? Enemies : Allies;

                effectEventSinceMark = false;
                try
                {
                    caster.CastUltimate(target, allies, opponents);
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"❌ [CombatBattleController] Ngoại lệ khi thi triển Tuyệt Kỹ của 【{caster.HeroName}】: {ex}");
                }

                // 3. Chờ cho hoạt ảnh Tuyệt Kỹ này kết thúc hoàn toàn (MoveUp -> Attack -> MoveDown -> Idle)
                yield return WaitForAllHeroesIdle();

                if (effectEventSinceMark && postActionEffectSettleSeconds > 0f && HasAliveUnitsOnBothSides())
                {
                    yield return new WaitForSeconds(postActionEffectSettleSeconds);
                }

                HeroCombatController finishedCaster = caster;
                CurrentUltimateCaster = null;

                // Nếu không còn Tuyệt Kỹ nào trong hàng đợi, tắt cờ IsExecutingUltimate trước khi bắn sự kiện kết thúc
                if (ultimateQueue.Count == 0)
                {
                    IsExecutingUltimate = false;
                }

                // Thông báo kết thúc thi triển Tuyệt Kỹ sau khi đã hoàn tất diễn hoạt và dọn dẹp
                OnUltimateExecuted?.Invoke(finishedCaster);
                OnUltimateEnded?.Invoke(finishedCaster);

                // 4. Dọn dẹp xác chết và kiểm tra kết thúc trận đấu
                if (CheckAndFinalizeBattleEnd(verboseLog: true))
                {
                    break;
                }
            }
        }
        finally
        {
            HeroCombatController remainingCaster = CurrentUltimateCaster;
            CurrentUltimateCaster = null;
            IsExecutingUltimate = false;
            processUltimateQueueCoroutine = null;

            if (remainingCaster != null)
            {
                OnUltimateExecuted?.Invoke(remainingCaster);
                OnUltimateEnded?.Invoke(remainingCaster);
            }
        }
    }

    /// <summary>
    /// Tự động tìm mục tiêu mặc định phù hợp nhất cho Tuyệt Kỹ của một Tướng.
    /// </summary>
    public HeroCombatController GetDefaultTargetForUltimate(HeroCombatController caster)
    {
        if (caster == null) return null;

        var skillService = caster.SkillService;
        var config = skillService?.Config;
        var ult = config != null ? config.UltimateSkill : null;

        TargetScope ultScope = (ult != null && ult.hits != null && ult.hits.Count > 0)
            ? ult.hits[0].targetScope
            : TargetScope.AllEnemies;

        List<HeroCombatController> allies = (caster.Team == TeamSide.Ally) ? Allies : Enemies;
        List<HeroCombatController> opponents = (caster.Team == TeamSide.Ally) ? Enemies : Allies;

        var aliveAllies = allies != null ? allies.FindAll(h => h != null && !h.IsDead) : new List<HeroCombatController>();
        var aliveOpponents = opponents != null ? opponents.FindAll(h => h != null && !h.IsDead) : new List<HeroCombatController>();

        if (TargetScopeService.Instance != null)
        {
            HeroCombatController target = TargetScopeService.Instance.GetDefaultTarget(ultScope, caster, aliveAllies, aliveOpponents);
            if (target != null && !target.IsDead) return target;
        }

        if (ultScope == TargetScope.Self) return caster;
        if (ultScope == TargetScope.SingleAlly || ultScope == TargetScope.AllAllies)
        {
            return aliveAllies.Count > 0 ? aliveAllies[0] : caster;
        }

        return aliveOpponents.Count > 0 ? aliveOpponents[0] : null;
    }

    /// <summary>
    /// Vô hiệu hóa tính năng kéo thả DraggableHero trên tất cả các nhân vật tham chiến trên sân đấu.
    /// </summary>
    public void DisableDraggableHeroesOnBattlefield()
    {
        if (Allies != null)
        {
            foreach (var ally in Allies)
            {
                if (ally == null) continue;
                var draggables = ally.GetComponentsInChildren<DraggableHero>(true);
                foreach (var d in draggables)
                {
                    if (d != null)
                    {
                        d.CancelDrag();
                        d.CanDrag = false;
                        d.enabled = false;
                    }
                }
            }
        }

        if (Enemies != null)
        {
            foreach (var enemy in Enemies)
            {
                if (enemy == null) continue;
                var draggables = enemy.GetComponentsInChildren<DraggableHero>(true);
                foreach (var d in draggables)
                {
                    if (d != null)
                    {
                        d.CancelDrag();
                        d.CanDrag = false;
                        d.enabled = false;
                    }
                }
            }
        }
    }

    // ── HỖ TRỢ ĐĂNG KÝ LOG SỰ KIỆN ──────────────────────────────────────────

    private void RegisterCombatLogs(List<HeroCombatController> heroes)
    {
        foreach (var hero in heroes)
        {
            var unit = hero;
            unit.OnHealed += (amount, healer) => effectEventSinceMark = true;
            unit.OnTakeHit += (dmgResult, attacker) =>
            {
                effectEventSinceMark = true;
                string critTxt = dmgResult.IsCrit ? "💥 [CRIT!]" : "";
                string attackerName = attacker != null ? attacker.name : "Hiệu ứng / DoT";
                Debug.Log($"   🩸 【{unit.name}】 bị 【{attackerName}】 đánh trúng! Mất {dmgResult.FinalDamage:F0} HP {critTxt} ➔ Còn lại: {unit.RuntimeStats.CurrentHp:F0}/{unit.RuntimeStats.MaxHp:F0}");
            };

            unit.OnDied += (deadUnit) =>
            {
                Debug.Log($"   💀 【{deadUnit.name}】 đã tử trận!");
                if (BattleGrid != null)
                {
                    BattleGrid.CleanDeadUnits();
                }
            };
        }
    }

    private void RegisterUltimateTriggers(List<HeroCombatController> heroes)
    {
        if (heroes == null) return;
        foreach (var hero in heroes)
        {
            if (hero == null) continue;
            var unit = hero;

            unit.OnUltimateReady += () =>
            {
                CheckAndTriggerAutoUltimate(unit);
            };

            unit.OnRageChanged += (current, max) =>
            {
                if (current >= RageService.RAGE_ULTIMATE_THRESHOLD)
                {
                    CheckAndTriggerAutoUltimate(unit);
                }
            };
        }
    }

    /// <summary>
    /// Kiểm tra và tự động kích hoạt Chen Lượt (Cut-In) Tuyệt Kỹ cho Kẻ Địch hoặc Tướng Phe Ta khi đi Auto.
    /// </summary>
    public void CheckAndTriggerAutoUltimate(HeroCombatController unit)
    {
        if (unit == null || unit.IsDead) return;
        if (!unit.CanAct || unit.IsStunned) return;
        if (!unit.CanUnleashUltimate) return;
        if (BattleManager != null && BattleManager.State != BattleState.InProgress && !IsCombatStarting) return;
        if (!HasAliveUnitsOnBothSides()) return;

        // 1. Kẻ địch chen lượt ngay lập tức khi đầy 100 Nộ (Cơ chế 2 - Chuẩn Honkai Star Rail)
        if (unit.Team == TeamSide.Enemy && allowEnemyCutInUltimate)
        {
            Debug.Log($"⚡ [CombatBattleController] 🔴 KẺ ĐỊCH 【{unit.HeroName}】 đầy 100 Nộ! Kích hoạt Chen Lượt (Cut-In) Tuyệt Kỹ!");
            RequestUltimate(unit);
        }
        // 2. Phe ta trong chế độ Tự Động (Auto-Battle) khi người chơi tắt Manual Player Turns
        else if (unit.Team == TeamSide.Ally && !manualPlayerTurns)
        {
            Debug.Log($"⚡ [CombatBattleController] 🔵 TỰ ĐỘNG: 【{unit.HeroName}】 đầy 100 Nộ! Tự động xả Tuyệt Kỹ!");
            RequestUltimate(unit);
        }
    }

    // ── GIAO DIỆN DEBUG TRÊN MÀN HÌNH (PLAY MODE GUI) ────────────────────────

    private void OnGUI()
    {
        if (!showDebugGui) return;
        if (BattleResultController.Instance != null && BattleResultController.Instance.IsResultPanelOpen) return;

        // Bảng điều khiển góc trên bên trái
        GUILayout.BeginArea(new Rect(15, 15, 340, 360), GUI.skin.box);
        GUILayout.Label("⚔️ <b>VALKYRIA COMBAT CONTROLLER</b>");
        GUILayout.Space(4);

        if (IsCombatStarting)
        {
            GUILayout.Label("Trạng Thái: <b><color=magenta>✨ Đang Khởi Đầu & Kích Hoạt Nội Tại...</color></b>");
            GUILayout.Space(6);
            GUILayout.Label("<i>Đang chờ tướng hoàn tất diễn hoạt và kết toán hiệu ứng...</i>");
        }
        else if (BattleManager == null || BattleManager.State == BattleState.NotStarted)
        {
            GUILayout.Label("Trạng Thái: <color=yellow>Chưa Bắt Đầu</color>");
            GUILayout.Space(6);

            if (GUILayout.Button("📂 1. Đọc Đội Hình Người Chơi & Xếp Sân", GUILayout.Height(36)))
            {
                SetupBattlefieldFromSavedFormation();
            }

            if (GUILayout.Button("⚔️ 2. Bắt Đầu Trận Đấu (Start Battle)", GUILayout.Height(36)))
            {
                StartBattle();
            }
        }
        else
        {
            string stateColor = BattleManager.State == BattleState.InProgress ? "cyan" 
                : (BattleManager.State == BattleState.Victory ? "lime" : "red");

            GUILayout.Label($"Trạng Thái: <b><color={stateColor}>{BattleManager.State}</color></b>");
            int roundNum = BattleManager.TurnQueue != null ? BattleManager.TurnQueue.CurrentRoundNumber : 0;
            GUILayout.Label($"Lượt: <b>#{BattleManager.CurrentTurnNumber}</b> | Round: <b>#{roundNum}</b>");
            GUILayout.Label($"SP Phe Ta: <b>💎 [{AllySkillPoints?.CurrentPoints}/{AllySkillPoints?.MaxPoints}]</b>");

            if (BattleManager.CurrentActiveHero != null)
            {
                GUILayout.Label($"Đang Hành Động: <b>【{BattleManager.CurrentActiveHero.name}】</b>");
            }

            GUILayout.Space(6);

            if (BattleManager.State == BattleState.InProgress)
            {
                if (GUILayout.Button("➡️ Đi Lượt Tiếp Theo (Next Turn)", GUILayout.Height(32)))
                {
                    StepNextTurn();
                }

                string autoModeLabel = !manualPlayerTurns 
                    ? "🤖 Auto: <color=yellow>BẬT (Allies tự đánh như quái)</color>" 
                    : "🤖 Auto: <color=white>TẮT (Điều khiển tay)</color>";
                if (GUILayout.Button(autoModeLabel, GUILayout.Height(30)))
                {
                    SetAutoBattle(manualPlayerTurns);
                }

                if (GUILayout.Button("⏩ Skip Trận Đấu (Fast Resolve)", GUILayout.Height(30)))
                {
                    SkipBattle();
                }

                if (autoBattleCoroutine == null)
                {
                    if (GUILayout.Button("⏩ Vòng Lặp Trận Đấu (Run Battle Loop)", GUILayout.Height(32)))
                    {
                        RunAutoBattle();
                    }
                }
                else
                {
                    if (GUILayout.Button("⏸️ Tạm Dừng Vòng Lặp (Pause Battle Loop)", GUILayout.Height(32)))
                    {
                        StopCoroutine(autoBattleCoroutine);
                        autoBattleCoroutine = null;
                    }
                }
            }

            if (GUILayout.Button("🔄 Reset Làm Mới Chiến Trường", GUILayout.Height(28)))
            {
                ResetBattlefield();
            }
        }

        // Tóm tắt phe ta
        if (Allies.Count > 0)
        {
            GUILayout.Space(6);
            GUILayout.Label($"<b>Phe Ta ({Allies.Count}):</b>");
            foreach (var ally in Allies)
            {
                if (ally == null) continue;
                string status = ally.IsDead ? "<color=red>[Tử trận]</color>" : $"HP: {ally.RuntimeStats.CurrentHp:F0}/{ally.RuntimeStats.MaxHp:F0} | Nộ: {ally.RuntimeStats.CurrentRage:F0}";
                GUILayout.Label($"• {ally.name}: {status}");
            }
        }

        GUILayout.EndArea();
    }
}
