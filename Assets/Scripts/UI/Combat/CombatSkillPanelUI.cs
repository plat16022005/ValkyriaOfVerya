using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

/// <summary>
/// [UI Controller] Quản lý Bảng Nút Kỹ Năng (PanelButtonSkill) trong trận đấu.
/// <para>
/// 1. Tự động lắng nghe lượt đi của Tướng Phe Ta (Ally Turn).
/// 2. Thay đổi Sprite Icon tương ứng cho Đánh Thường (Normal Attack) và Chiến Kỹ (Active Skill).
/// 3. Khi người chơi nhấn nút tương ứng (hoặc phím tắt Q/E, 1/2), kích hoạt Tướng tung chiêu ngay lập tức.
/// 4. Quản lý khay điểm kỹ năng (PointSkill trong transform Content) và cập nhật text CountPoint hiển thị số điểm.
/// 5. Tự động kiểm tra SP: nếu không đủ SP thì làm mờ nút Active Skill và cấm bấm.
/// 6. KHI KHÔNG PHẢI LƯỢT PHE TA (Lượt địch, đầu trận, sau khi tung chiêu):
///    ẨN HẾT TẤT CẢ các nút chiêu thức, hình nền... CHỈ GIỮ LẠI HỘP CHỨA ĐIỂM KỸ NĂNG (SP Box) trên màn hình!
/// </para>
/// </summary>
public class CombatSkillPanelUI : MonoBehaviour
{
    [Header("── Khung Giao Diện (Panel Root) ──────────────────────")]
    [Tooltip("Gốc GameObject của PanelButtonSkill (Mặc định tự gán GameObject này)")]
    [SerializeField] private GameObject panelRoot;

    [Tooltip("Hình nền của Panel (sẽ ẩn đi khi không phải lượt phe ta để màn hình thoáng)")]
    [SerializeField] private Image panelBackgroundImage;

    [Tooltip("Tự động ẩn hình nền Panel khi không phải lượt phe ta")]
    [SerializeField] private bool hidePanelBackgroundWhenNotAllyTurn = true;

    [Header("── Hộp Chứa Điểm Kỹ Năng (Skill Point Box) ──────────")]
    [Tooltip("Hộp/Container chứa điểm kỹ năng (HỘP NÀY SẼ LUÔN LUÔN HIỂN THỊ, KHÔNG BỊ ẨN)")]
    [SerializeField] private GameObject skillPointBox;

    [Tooltip("Transform 'Content' chứa các GameObject: PointSkill")]
    [SerializeField] private Transform pointsContent;

    [Tooltip("Prefab của từng điểm kỹ năng (PointSkill.prefab) để sinh thêm nếu thiếu")]
    [SerializeField] private GameObject pointSkillPrefab;

    [Tooltip("Text hiển thị số điểm (TextMeshPro)")]
    [SerializeField] private TextMeshProUGUI countPointText;

    [Tooltip("Text hiển thị số điểm (Phụ / Legacy fallback)")]
    [SerializeField] private TextMeshProUGUI countPointLegacyText;

    [Tooltip("Số điểm tối đa hiển thị (Mặc định: 5 SP)")]
    [SerializeField] private int maxVisualPoints = 5;

    [Header("── Cụm Nút Kỹ Năng (Ẩn Đi Khi Chưa Tới Lượt) ────────")]
    [Tooltip("Container chứa các nút kỹ năng nếu có (tùy chọn)")]
    [SerializeField] private GameObject skillControlsRoot;

    [SerializeField] private Button normalAttackButton;
    [SerializeField] private Image normalAttackIcon;
    [SerializeField] private ActionButtonBorderUI normalAttackBorder;
    [SerializeField] private KeyCode normalAttackHotkey1 = KeyCode.Q;
    [SerializeField] private KeyCode normalAttackHotkey2 = KeyCode.Alpha1;

    [SerializeField] private Button activeSkillButton;
    [SerializeField] private Image activeSkillIcon;
    [SerializeField] private ActionButtonBorderUI activeSkillBorder;
    [SerializeField] private KeyCode activeSkillHotkey1 = KeyCode.E;
    [SerializeField] private KeyCode activeSkillHotkey2 = KeyCode.Alpha2;

    [Header("── Cấu Hình Bổ Sung ─────────────────────────────────")]
    [Tooltip("Hiển thị Tên Tướng đang đến lượt (nếu có Text)")]
    [SerializeField] private TextMeshProUGUI actingHeroNameText;

    [Tooltip("Bật phím tắt bàn phím (Q/1 cho Thường, E/2 cho Skill)")]
    [SerializeField] private bool enableKeyboardHotkeys = true;

    [Header("── Reticle Chọn Mục Tiêu (Target Preview) ────────")]
    [Tooltip("Prefab TargetReticleVfx - nếu để trống sẽ tự tìm trong scene")]
    [SerializeField] private TargetReticleParticleVfx targetReticlePrefab;

    // Runtime state
    private CanvasGroup canvasGroup;
    private HeroCombatController currentActingHero;

    public Button NormalAttackButton => normalAttackButton;
    public Button ActiveSkillButton => activeSkillButton;
    public GameObject SkillPointBox => skillPointBox;
    private ISkillPointService currentSpService;
    private CombatBattleController connectedBattleController;
    private readonly List<GameObject> activePointSkillList = new List<GameObject>();

    // ── Trạng Thái Preview Kỹ Năng & Chọn Mục Tiêu (2-tap confirm) ──────
    private BattleSkillType? pendingPreviewSkill = null; // null = chưa chọn
    private HeroCombatController currentSelectedTarget = null;
    private readonly List<HeroCombatController> currentSelectableTargets = new List<HeroCombatController>();
    private readonly HashSet<HeroCombatController> currentAffectedTargets = new HashSet<HeroCombatController>();
    private TargetReticleParticleVfx activeReticle;

    // Scale của từng nút khi preview
    private const float PreviewButtonScale = 1.2f;
    private const float ScaleAnimDuration  = 0.12f;
    private Vector3 normalAttackBaseScale;
    private Vector3 activeSkillBaseScale;
    private Vector3 normalAttackBorderBaseScale;
    private Vector3 activeSkillBorderBaseScale;
    private Coroutine normalAttackScaleCo;
    private Coroutine activeSkillScaleCo;

    private void Awake()
    {
        if (panelRoot == null) panelRoot = gameObject;
        EnsureCanvasGroup();
        AutoFindReferences();
        SetupButtonListeners();
        ConnectCombatServices();

        // Lưu scale gốc của từng nút để reset khi cần
        if (normalAttackButton != null) normalAttackBaseScale = normalAttackButton.transform.localScale;
        if (activeSkillButton  != null) activeSkillBaseScale  = activeSkillButton.transform.localScale;

        // Lưu scale gốc của viền (border)
        if (normalAttackBorder != null) normalAttackBorderBaseScale = normalAttackBorder.transform.localScale;
        if (activeSkillBorder  != null) activeSkillBorderBaseScale  = activeSkillBorder.transform.localScale;
    }

    private void Start()
    {
        ConnectCombatServices();
        RefreshPointsDisplay();

        // Luôn đảm bảo Panel gốc Active
        SetPanelVisible(true);

        // Ban đầu nếu chưa tới lượt phe ta: Ẩn hết, CHỈ GIỮ LẠI HỘP ĐIỂM SP
        bool isWaitingInput = CombatBattleController.Instance != null && CombatBattleController.Instance.IsWaitingForPlayerInput;
        SetSkillControlsVisible(isWaitingInput);
        SetButtonsInteractable(isWaitingInput);
    }

    private void OnDestroy()
    {
        DisconnectCombatServices();
    }

    private void Update()
    {
        // 1. Xử lý click/tap chọn mục tiêu hoặc xác nhận tấn công trên 3D scene khi đang preview kỹ năng
        if (pendingPreviewSkill.HasValue && CombatBattleController.Instance != null && CombatBattleController.Instance.IsWaitingForPlayerInput)
        {
            HandleTargetSelectionInput();
        }

        // 2. Xử lý phím tắt nhanh trên PC/Editor khi đang mở bảng chờ người chơi
        if (enableKeyboardHotkeys && CombatBattleController.Instance != null && CombatBattleController.Instance.IsWaitingForPlayerInput)
        {
            if (normalAttackButton != null && normalAttackButton.gameObject.activeInHierarchy && normalAttackButton.interactable)
            {
                if (Input.GetKeyDown(normalAttackHotkey1) || Input.GetKeyDown(normalAttackHotkey2))
                {
                    OnNormalAttackClicked();
                }
            }

            if (activeSkillButton != null && activeSkillButton.gameObject.activeInHierarchy && activeSkillButton.interactable)
            {
                if (Input.GetKeyDown(activeSkillHotkey1) || Input.GetKeyDown(activeSkillHotkey2))
                {
                    OnActiveSkillClicked();
                }
            }
        }
    }

    // ── QUẢN LÝ HIỂN THỊ (ẨN HẾT NGOẠI TRỪ HỘP SP) ───────────────────────────

    private void EnsureCanvasGroup()
    {
        if (canvasGroup == null)
        {
            GameObject target = panelRoot != null ? panelRoot : gameObject;
            canvasGroup = target.GetComponent<CanvasGroup>() ?? target.AddComponent<CanvasGroup>();
        }
    }

    /// <summary>
    /// Điều khiển hiển thị gốc của Panel (giữ nguyên GameObject active).
    /// </summary>
    public void SetPanelVisible(bool visible)
    {
        EnsureCanvasGroup();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
        }

        if (panelRoot != null && panelRoot != gameObject)
        {
            panelRoot.SetActive(visible);
        }
    }

    /// <summary>
    /// ẨN HẾT NGOẠI TRỪ HỘP CHỨA SKILL POINT:
    /// - Khi visible = false (Lượt địch hoặc chờ): Ẩn toàn bộ nút bấm, nền panel, tên tướng... chỉ giữ nguyên Hộp SP!
    /// - Khi visible = true (Lượt phe ta): Hiện lại toàn bộ các nút bấm và khung điều khiển.
    /// </summary>
    public void SetSkillControlsVisible(bool visible)
    {
        // 1. Nếu có gán root riêng cho phần chiêu thức
        if (skillControlsRoot != null)
        {
            skillControlsRoot.SetActive(visible);
        }

        // 2. Ẩn/Hiện hình nền Panel (nếu bật tùy chọn)
        if (panelBackgroundImage != null && hidePanelBackgroundWhenNotAllyTurn)
        {
            panelBackgroundImage.enabled = visible;
        }

        // 3. Duyệt qua tất cả các con trực tiếp của PanelButtonSkill:
        //    Giữ lại bất cứ thứ gì thuộc về Hộp SP, ẩn mọi thứ khác!
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == null) continue;

            if (IsSkillPointElement(child))
            {
                // Luôn giữ active cho hộp điểm SP
                child.gameObject.SetActive(true);
            }
            else
            {
                child.gameObject.SetActive(visible);
            }
        }

        // 4. Đồng bộ trực tiếp cho các nút chiêu thức và text
        if (normalAttackButton != null) normalAttackButton.gameObject.SetActive(visible);
        if (activeSkillButton != null) activeSkillButton.gameObject.SetActive(visible);
        if (actingHeroNameText != null) actingHeroNameText.gameObject.SetActive(visible);

        // 5. Đảm bảo Hộp SP và các phần tử con luôn luôn active
        if (skillPointBox != null)
        {
            skillPointBox.SetActive(true);
        }
        if (pointsContent != null)
        {
            pointsContent.gameObject.SetActive(true);
        }
        if (countPointText != null)
        {
            countPointText.gameObject.SetActive(true);
        }
        if (countPointLegacyText != null)
        {
            countPointLegacyText.gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// Kiểm tra xem một Transform có thuộc Hộp chứa SP hay không.
    /// </summary>
    private bool IsSkillPointElement(Transform t)
    {
        if (t == null) return false;

        if (skillPointBox != null)
        {
            if (t.gameObject == skillPointBox || t.IsChildOf(skillPointBox.transform) || skillPointBox.transform.IsChildOf(t))
                return true;
        }

        if (pointsContent != null)
        {
            if (t == pointsContent || t.IsChildOf(pointsContent) || pointsContent.IsChildOf(t))
                return true;
        }

        if (countPointText != null)
        {
            if (t == countPointText.transform || t.IsChildOf(countPointText.transform) || countPointText.transform.IsChildOf(t))
                return true;
        }

        if (countPointLegacyText != null)
        {
            if (t == countPointLegacyText.transform || t.IsChildOf(countPointLegacyText.transform) || countPointLegacyText.transform.IsChildOf(t))
                return true;
        }

        // Kiểm tra theo tên gợi ý
        string nameLower = t.name.ToLower();
        if (nameLower.Contains("point") || nameLower.Contains("content") || nameLower.Contains("count") || nameLower.Contains("sp"))
        {
            if (normalAttackButton != null && (t == normalAttackButton.transform || t.IsChildOf(normalAttackButton.transform))) return false;
            if (activeSkillButton != null && (t == activeSkillButton.transform || t.IsChildOf(activeSkillButton.transform))) return false;
            return true;
        }

        return false;
    }

    public void SetButtonsInteractable(bool interactable)
    {
        if (normalAttackButton != null) normalAttackButton.interactable = interactable;
        if (normalAttackBorder != null)
        {
            normalAttackBorder.SetState(interactable ? CombatActionButtonState.Ready : CombatActionButtonState.Disabled);
        }

        if (!interactable)
        {
            if (activeSkillButton != null) activeSkillButton.interactable = false;
            if (activeSkillBorder != null) activeSkillBorder.SetState(CombatActionButtonState.Disabled);
        }
        else
        {
            bool hasSP = currentSpService == null || currentSpService.CanConsume(1);
            bool canCastActive = currentActingHero == null || (currentActingHero.CanCastActiveSkill && hasSP);
            if (activeSkillButton != null) activeSkillButton.interactable = canCastActive;
            if (activeSkillBorder != null)
            {
                activeSkillBorder.SetState(canCastActive ? CombatActionButtonState.Ready : CombatActionButtonState.Disabled);
            }
        }
    }

    // ── KẾT NỐI HỆ THỐNG CHIẾN ĐẤU ───────────────────────────────────────────

    public void ConnectToBattleController(CombatBattleController controller)
    {
        if (controller == null) return;

        if (connectedBattleController != null && connectedBattleController != controller)
        {
            connectedBattleController.OnAllyTurnWaitingForInput -= HandleAllyTurnWaiting;
            connectedBattleController.OnTurnStarted -= HandleAnyTurnStarted;
            connectedBattleController.OnPlayerSkillSubmitted -= HandlePlayerSkillSubmitted;
            connectedBattleController.OnBattleEnded -= HandleBattleEnded;
            connectedBattleController.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
        }

        connectedBattleController = controller;

        controller.OnAllyTurnWaitingForInput -= HandleAllyTurnWaiting;
        controller.OnAllyTurnWaitingForInput += HandleAllyTurnWaiting;

        controller.OnTurnStarted -= HandleAnyTurnStarted;
        controller.OnTurnStarted += HandleAnyTurnStarted;

        controller.OnPlayerSkillSubmitted -= HandlePlayerSkillSubmitted;
        controller.OnPlayerSkillSubmitted += HandlePlayerSkillSubmitted;

        controller.OnBattleEnded -= HandleBattleEnded;
        controller.OnBattleEnded += HandleBattleEnded;

        controller.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
        controller.OnBattlefieldPrepared += HandleBattlefieldPrepared;

        // Kết nối Service Điểm Kỹ Năng (Team SP)
        SyncSkillPointService(controller, forceRefresh: true);
    }

    private void ConnectCombatServices()
    {
        var controller = CombatBattleController.Instance ?? FindFirstObjectByType<CombatBattleController>(FindObjectsInactive.Include);
        if (controller != null)
        {
            ConnectToBattleController(controller);
        }
    }

    private void DisconnectCombatServices()
    {
        if (connectedBattleController != null)
        {
            connectedBattleController.OnAllyTurnWaitingForInput -= HandleAllyTurnWaiting;
            connectedBattleController.OnTurnStarted -= HandleAnyTurnStarted;
            connectedBattleController.OnPlayerSkillSubmitted -= HandlePlayerSkillSubmitted;
            connectedBattleController.OnBattleEnded -= HandleBattleEnded;
            connectedBattleController.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
            connectedBattleController = null;
        }
        else if (CombatBattleController.Instance != null)
        {
            CombatBattleController.Instance.OnAllyTurnWaitingForInput -= HandleAllyTurnWaiting;
            CombatBattleController.Instance.OnTurnStarted -= HandleAnyTurnStarted;
            CombatBattleController.Instance.OnPlayerSkillSubmitted -= HandlePlayerSkillSubmitted;
            CombatBattleController.Instance.OnBattleEnded -= HandleBattleEnded;
            CombatBattleController.Instance.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
        }

        if (currentSpService != null)
        {
            currentSpService.OnSkillPointsChanged -= HandleSkillPointsChanged;
            currentSpService = null;
        }
    }

    private void SyncSkillPointService(CombatBattleController controller, bool forceRefresh = false)
    {
        if (controller == null) return;

        ISkillPointService latestSp = controller.AllySkillPoints ?? controller.BattleManager?.SkillPointService;
        if (latestSp == null) return;

        if (latestSp != currentSpService)
        {
            AttachSkillPointService(latestSp);
        }
        else if (forceRefresh)
        {
            RefreshPointsDisplay();
        }
    }

    private void HandleBattlefieldPrepared()
    {
        currentActingHero = null;
        CancelPreview();
        SetPanelVisible(true);
        SetSkillControlsVisible(false);
        SetButtonsInteractable(false);
        SyncSkillPointService(connectedBattleController ?? CombatBattleController.Instance, forceRefresh: true);
    }

    private void AttachSkillPointService(ISkillPointService service)
    {
        if (service == null || service == currentSpService) return;

        if (currentSpService != null)
        {
            currentSpService.OnSkillPointsChanged -= HandleSkillPointsChanged;
        }

        currentSpService = service;
        currentSpService.OnSkillPointsChanged += HandleSkillPointsChanged;
        RefreshPointsDisplay();
    }

    // ── XỬ LÝ LƯỢT ĐI VÀ CẬP NHẬT GIAO DIỆN ─────────────────────────────────

    /// <summary>
    /// Được gọi khi đến lượt Phe Ta: Hiện toàn bộ các nút kỹ năng và ảnh đại diện chiêu.
    /// </summary>
    public void HandleAllyTurnWaiting(HeroCombatController allyHero)
    {
        if (allyHero == null) return;
        currentActingHero = allyHero;
        SyncSkillPointService(connectedBattleController ?? CombatBattleController.Instance);

        Debug.Log($"🎯 [CombatSkillPanelUI] ═══ ĐẾN LƯỢT PHE TA: 【{allyHero.HeroName}】 ═══ -> Hiện toàn bộ nút chiêu thức!");

        SetPanelVisible(true);
        SetSkillControlsVisible(true);
        UpdateHeroSkillsDisplay(allyHero);
        SetButtonsInteractable(true);
    }

    /// <summary>
    /// Được gọi khi tới lượt Kẻ Địch hoặc khi người chơi đã chốt chiêu:
    /// ẨN HẾT MỌI THỨ, CHỈ GIỮ LẠI HỘP SP TRÊN MÀN HÌNH.
    /// </summary>
    public void HandleTurnEnded()
    {
        Debug.Log("🔒 [CombatSkillPanelUI] Ẩn toàn bộ chiêu thức, chỉ giữ lại hộp điểm kỹ năng (SP Box)!");
        CancelPreview();
        SetSkillControlsVisible(false);
        SetButtonsInteractable(false);
    }

    private void HandleAnyTurnStarted(HeroCombatController hero)
    {
        // Đảm bảo kết nối đúng SP service của trận hiện tại (kể cả sau khi restart trận)
        SyncSkillPointService(connectedBattleController ?? CombatBattleController.Instance);

        // TỚI LƯỢT KẺ ĐỊCH: Ẩn hết chiêu thức, chỉ để lại hộp SP
        if (hero != null && hero.Team == TeamSide.Enemy)
        {
            Debug.Log($"👾 [CombatSkillPanelUI] Lượt của Kẻ Địch 【{hero.HeroName}】 -> Ẩn các nút chiêu thức.");
            HandleTurnEnded();
        }
    }

    private void HandlePlayerSkillSubmitted(HeroCombatController hero, BattleSkillType skillType)
    {
        // Khi người chơi đã nhấn nút tung chiêu: Ẩn nút đi ngay để nhường chỗ diễn hoạt
        HandleTurnEnded();
    }

    private void HandleBattleEnded(BattleState state)
    {
        SetSkillControlsVisible(false);
    }

    /// <summary>
    /// Thay đổi Sprite Icon và trạng thái tương ứng của kỹ năng theo Tướng đang đến lượt.
    /// </summary>
    public void UpdateHeroSkillsDisplay(HeroCombatController hero)
    {
        if (hero == null) return;
        currentActingHero = hero;

        HeroSkillConfig config = hero.SkillService?.Config;
        if (config == null && hero.BaseStats != null)
        {
            config = hero.BaseStats.HeroSkillConfig;
        }

        if (actingHeroNameText != null)
        {
            actingHeroNameText.text = hero.HeroName;
            actingHeroNameText.gameObject.SetActive(true);
        }

        // 1. Cập nhật Nút Đánh Thường (Normal Attack)
        if (normalAttackButton != null)
        {
            Sprite normalIcon = config?.NormalAttack?.icon;
            if (normalAttackIcon != null && normalIcon != null)
            {
                normalAttackIcon.sprite = normalIcon;
                normalAttackIcon.enabled = true;
                Debug.Log($"🖼️ [CombatSkillPanelUI] Cập nhật Icon Đánh Thường: '{normalIcon.name}' cho 【{hero.HeroName}】");
            }

            normalAttackButton.interactable = hero.CanAct;
            if (normalAttackBorder != null)
            {
                normalAttackBorder.SetButtonType(CombatActionButtonType.NormalAttack);
                normalAttackBorder.SetState(hero.CanAct ? CombatActionButtonState.Ready : CombatActionButtonState.Disabled);
            }
        }

        // 2. Cập nhật Nút Chiến Kỹ (Active Skill)
        if (activeSkillButton != null)
        {
            Sprite activeIcon = config?.ActiveSkill?.icon;
            if (activeSkillIcon != null && activeIcon != null)
            {
                activeSkillIcon.sprite = activeIcon;
                activeSkillIcon.enabled = true;
                Debug.Log($"🖼️ [CombatSkillPanelUI] Cập nhật Icon Chiến Kỹ: '{activeIcon.name}' cho 【{hero.HeroName}】");
            }

            bool hasSP = currentSpService == null || currentSpService.CanConsume(1);
            bool canCastActive = hero.CanCastActiveSkill && hasSP;

            activeSkillButton.interactable = canCastActive;
            if (activeSkillBorder != null)
            {
                activeSkillBorder.SetButtonType(CombatActionButtonType.ActiveSkill);
                activeSkillBorder.SetState(canCastActive ? CombatActionButtonState.Ready : CombatActionButtonState.Disabled);
            }
        }

        RefreshPointsDisplay();
    }

    // ── XỬ LÝ CLICK NÚT KỸ NĂNG ─────────────────────────────────────────────

    private void SetupButtonListeners()
    {
        if (normalAttackButton != null)
        {
            NeutralizeButtonSelection(normalAttackButton);
            normalAttackButton.onClick.RemoveAllListeners();
            normalAttackButton.onClick.AddListener(OnNormalAttackClicked);
        }

        if (activeSkillButton != null)
        {
            NeutralizeButtonSelection(activeSkillButton);
            activeSkillButton.onClick.RemoveAllListeners();
            activeSkillButton.onClick.AddListener(OnActiveSkillClicked);
        }
    }

    private void NeutralizeButtonSelection(Button btn)
    {
        if (btn == null) return;
        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;

        if (btn.transition == Selectable.Transition.ColorTint)
        {
            var cb = btn.colors;
            cb.selectedColor = cb.normalColor;
            btn.colors = cb;
        }
    }

    /// <summary>
    /// Được gọi khi người chơi bấm nút Đánh Thường.
    /// Nhấn lần 1: Vào chế độ chọn mục tiêu (hiện reticle). Nhấn lần 2 (hoặc nhấn mục tiêu bị chọn): Xác nhận tung chiêu.
    /// </summary>
    public void OnNormalAttackClicked()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        if (currentActingHero != null && !currentActingHero.CanAct)
        {
            Debug.LogWarning("⚠️ [PanelButtonSkill] Tướng đang bị khống chế, không thể đánh thường!");
            return;
        }

        if (CombatBattleController.Instance == null || !CombatBattleController.Instance.IsWaitingForPlayerInput)
        {
            Debug.LogWarning("⚠️ [PanelButtonSkill] Chưa tới lượt Phe Ta hoặc trận đấu đang diễn hoạt!");
            return;
        }

        if (pendingPreviewSkill == BattleSkillType.NormalAttack)
        {
            // === Nhấn lần 2 vào nút: Xác nhận tấn công ===
            ConfirmSkillExecution();
        }
        else
        {
            // === Nhấn lần 1: Preview & Chọn mục tiêu ===
            StartPreview(BattleSkillType.NormalAttack);
        }
    }

    /// <summary>
    /// Được gọi khi người chơi bấm nút Chiến Kỹ (Active Skill).
    /// Nhấn lần 1: Vào chế độ chọn mục tiêu (hiện reticle). Nhấn lần 2 (hoặc nhấn mục tiêu bị chọn): Xác nhận tung chiêu.
    /// </summary>
    public void OnActiveSkillClicked()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        if (currentActingHero != null && !currentActingHero.CanCastActiveSkill)
        {
            Debug.LogWarning("⚠️ [PanelButtonSkill] Tướng không thể dùng Chiến Kỹ lúc này!");
            return;
        }

        if (currentSpService != null && !currentSpService.CanConsume(1))
        {
            Debug.LogWarning($"⚠️ [PanelButtonSkill] Không đủ SP! Hiện có: {currentSpService.CurrentPoints}/1");
            return;
        }

        if (CombatBattleController.Instance == null || !CombatBattleController.Instance.IsWaitingForPlayerInput)
        {
            Debug.LogWarning("⚠️ [PanelButtonSkill] Chưa tới lượt Phe Ta hoặc trận đấu đang diễn hoạt!");
            return;
        }

        if (pendingPreviewSkill == BattleSkillType.ActiveSkill)
        {
            // === Nhấn lần 2 vào nút: Xác nhận tung chiêu ===
            ConfirmSkillExecution();
        }
        else
        {
            // === Nhấn lần 1: Preview & Chọn mục tiêu ===
            StartPreview(BattleSkillType.ActiveSkill);
        }
    }

    // ── PREVIEW KỸ NĂNG & CHỌN MỤC TIÊU TÙY Ý (INTERACTIVE TARGETING) ─────────

    /// <summary>
    /// Nhấn lần 1: Khởi động chế độ chọn mục tiêu cho kỹ năng:
    /// - Gắn VFX lên tất cả mục tiêu có thể chọn.
    /// - Những mục tiêu bị chọn sẽ có VFX phóng to thu nhỏ liên tục.
    /// </summary>
    private void StartPreview(BattleSkillType skillType)
    {
        // Nếu đang preview kỹ năng khác thì huỷ trước
        if (pendingPreviewSkill.HasValue && pendingPreviewSkill != skillType)
        {
            CancelPreview();
        }

        pendingPreviewSkill = skillType;
        Debug.Log($"🔍 [PanelButtonSkill] Đang chọn mục tiêu cho 【{skillType}】 của 【{currentActingHero?.HeroName}】 - bấm nút lần nữa hoặc bấm mục tiêu bị chọn để tấn công!");

        // Phóng to nút được chọn, thu gọn nút kia
        if (skillType == BattleSkillType.NormalAttack)
        {
            AnimateButtonScale(normalAttackButton, PreviewButtonScale, ref normalAttackScaleCo);
            AnimateButtonScale(activeSkillButton,  1.0f,               ref activeSkillScaleCo);
        }
        else
        {
            AnimateButtonScale(activeSkillButton,  PreviewButtonScale, ref activeSkillScaleCo);
            AnimateButtonScale(normalAttackButton, 1.0f,               ref normalAttackScaleCo);
        }

        // 1. Thu thập tất cả mục tiêu có thể chọn cho kỹ năng này (tuân thủ nguyên tắc chọn từng hàng)
        currentSelectableTargets.Clear();
        currentSelectableTargets.AddRange(GetSelectableTargetsForPreview(skillType));

        // 2. Xác định mục tiêu chính ban đầu (mặc định)
        currentSelectedTarget = GetDefaultTargetForPreview(skillType, currentSelectableTargets);

        // 3. Tính toán toàn bộ mục tiêu bị ảnh hưởng dựa trên mục tiêu chính
        RefreshAffectedTargets(skillType, currentSelectedTarget);

        // 4. Gắn Reticle:
        //    - Mục tiêu bị ảnh hưởng: phóng to thu nhỏ liên tục
        //    - Mục tiêu có thể chọn cùng hàng: tĩnh
        //    - Mục tiêu ở hàng sau chưa tới lượt: không hiện reticle
        UpdateReticlesDisplay();
    }

    /// <summary>
    /// Cập nhật hiển thị Reticle trên các mục tiêu:
    /// - Những mục tiêu bị ảnh hưởng (currentAffectedTargets) -> Reticle phóng to thu nhỏ liên tục.
    /// - Những mục tiêu có thể chọn ở hàng hợp lệ (currentSelectableTargets) -> Reticle kích thước tĩnh.
    /// - Các mục tiêu ở hàng sau chưa tới lượt đánh -> Không hiển thị Reticle.
    /// </summary>
    private void UpdateReticlesDisplay()
    {
        EnsureReticle();
        if (activeReticle == null) return;

        var allVisible = new List<HeroCombatController>();
        var seen = new HashSet<HeroCombatController>();

        foreach (var t in currentAffectedTargets)
        {
            if (t != null && !t.IsDead && seen.Add(t)) allVisible.Add(t);
        }

        foreach (var t in currentSelectableTargets)
        {
            if (t != null && !t.IsDead && seen.Add(t)) allVisible.Add(t);
        }

        if (allVisible.Count > 0)
        {
            activeReticle.AttachToTargetsWithStatus(allVisible, currentAffectedTargets);
        }
        else
        {
            activeReticle.HideAll(true);
        }
    }

    /// <summary>
    /// Xác nhận thi triển kỹ năng hiện tại lên mục tiêu đã chọn và gửi lệnh cho trận đấu.
    /// </summary>
    private void ConfirmSkillExecution()
    {
        if (!pendingPreviewSkill.HasValue) return;

        BattleSkillType skillToCast = pendingPreviewSkill.Value;
        HeroCombatController target = currentSelectedTarget;

        Debug.Log($"✅ [PanelButtonSkill] Xác nhận thi triển 【{skillToCast}】 của 【{currentActingHero?.HeroName}】 lên 【{target?.HeroName ?? "Tự động"}】!");

        bool success = CombatBattleController.Instance.SubmitPlayerSkillAction(skillToCast, target);
        if (success)
        {
            CancelPreview();
        }
    }

    /// <summary>
    /// Huỷ preview và ẩn reticle (khi đổi kỹ năng, sau khi chốt đòn hoặc kết thúc lượt).
    /// </summary>
    private void CancelPreview()
    {
        pendingPreviewSkill = null;
        currentSelectedTarget = null;
        currentSelectableTargets.Clear();
        currentAffectedTargets.Clear();

        // Reset scale cả 2 nút về bình thường
        AnimateButtonScale(normalAttackButton, 1.0f, ref normalAttackScaleCo);
        AnimateButtonScale(activeSkillButton,  1.0f, ref activeSkillScaleCo);

        if (activeReticle != null)
        {
            activeReticle.HideAll(true);
        }
    }

    // ── XỬ LÝ CLICK / CHỌN MỤC TIÊU TRỰC TIẾP TRONG 3D SCENE ──────────────────

    /// <summary>
    /// Kiểm tra người chơi nhấp chuột / chạm màn hình vào các mục tiêu trong Scene.
    /// </summary>
    private void HandleTargetSelectionInput()
    {
        if (!pendingPreviewSkill.HasValue) return;

        if (Input.GetMouseButtonDown(0))
        {
            // Bỏ qua nếu bấm trúng UI (nút bấm, HUD...)
            if (IsPointerOverUI()) return;

            HeroCombatController clickedHero = RaycastTargetHero(Input.mousePosition);
            if (clickedHero != null)
            {
                OnTargetClicked(clickedHero);
            }
        }
    }

    /// <summary>Kiểm tra con trỏ hoặc ngón tay có đang đè lên UI hay không.</summary>
    private bool IsPointerOverUI()
    {
        if (EventSystem.current == null) return false;
        if (Input.touchCount > 0)
        {
            return EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
        }
        return EventSystem.current.IsPointerOverGameObject();
    }

    /// <summary>
    /// Tìm mục tiêu có hiển thị Reticle nằm dưới vị trí nhấp chuột / chạm.
    /// Sử dụng Physics Raycast kết hợp khoảng cách màn hình (Screen-Space fallback) cực kỳ chính xác.
    /// </summary>
    private HeroCombatController RaycastTargetHero(Vector3 screenPos)
    {
        Camera cam = Camera.main;
        if (cam == null) cam = FindFirstObjectByType<Camera>();
        if (cam == null) return null;

        Ray ray = cam.ScreenPointToRay(screenPos);

        // 1. Raycast trực tiếp vào 3D Collider của mục tiêu
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f);
        if (hits != null && hits.Length > 0)
        {
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                var hero = hit.collider.GetComponentInParent<HeroCombatController>();
                if (hero == null) hero = hit.collider.GetComponent<HeroCombatController>();
                if (hero != null && !hero.IsDead && (currentSelectableTargets.Contains(hero) || currentAffectedTargets.Contains(hero)))
                {
                    return hero;
                }
            }
        }

        // 2. Fallback: Kiểm tra khoảng cách pixel trên màn hình tới các mục tiêu có gắn Reticle
        HeroCombatController bestHero = null;
        float bestDist = 95f; // Bán kính pixel màn hình chấp nhận được (rộng rãi, dễ bấm)

        var candidateHeroes = new List<HeroCombatController>();
        var seen = new HashSet<HeroCombatController>();
        foreach (var h in currentSelectableTargets) if (h != null && !h.IsDead && seen.Add(h)) candidateHeroes.Add(h);
        foreach (var h in currentAffectedTargets) if (h != null && !h.IsDead && seen.Add(h)) candidateHeroes.Add(h);

        foreach (var hero in candidateHeroes)
        {
            Vector3 worldPos = hero.transform.position + Vector3.up * 1.0f;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z > 0) // Nằm trước mặt Camera
            {
                float d = Vector2.Distance(new Vector2(sp.x, sp.y), new Vector2(screenPos.x, screenPos.y));
                if (d < bestDist)
                {
                    bestDist = d;
                    bestHero = hero;
                }
            }
        }

        return bestHero;
    }

    /// <summary>
    /// Xử lý khi người chơi nhấp vào một mục tiêu:
    /// - Nếu nhấn vào mục tiêu đang bị chọn (đang pulsing phóng to thu nhỏ): Xác nhận tấn công!
    /// - Nếu nhấn vào mục tiêu có thể chọn khác cùng hàng: Chuyển mục tiêu chính sang đó và cập nhật lại phạm vi ảnh hưởng.
    /// </summary>
    private void OnTargetClicked(HeroCombatController clickedHero)
    {
        if (clickedHero == null || clickedHero.IsDead) return;

        // 1. Nhấn vào mục tiêu bị chọn -> Xác nhận tấn công ngay!
        if (currentAffectedTargets.Contains(clickedHero))
        {
            Debug.Log($"🎯 [PanelButtonSkill] Nhấp xác nhận tấn công mục tiêu bị chọn: 【{clickedHero.HeroName}】!");
            currentSelectedTarget = clickedHero;
            ConfirmSkillExecution();
            return;
        }

        // 2. Nhấn vào mục tiêu có thể chọn khác (hàng hợp lệ) -> Đổi mục tiêu chính sang đó
        if (currentSelectableTargets.Contains(clickedHero))
        {
            Debug.Log($"🔄 [PanelButtonSkill] Chuyển mục tiêu chính sang 【{clickedHero.HeroName}】!");
            currentSelectedTarget = clickedHero;
            if (pendingPreviewSkill.HasValue)
            {
                RefreshAffectedTargets(pendingPreviewSkill.Value, currentSelectedTarget);
                UpdateReticlesDisplay();
            }
        }
    }

    // ── PHÂN GIẢI PHẠM VI & MỤC TIÊU PREVIEW ─────────────────────────────────

    /// <summary>
    /// Lấy toàn bộ mục tiêu có thể chọn cho kỹ năng (Tuân thủ nguyên tắc chọn từng hàng từ trước ra sau).
    /// </summary>
    private List<HeroCombatController> GetSelectableTargetsForPreview(BattleSkillType skillType)
    {
        var result = new List<HeroCombatController>();
        if (currentActingHero == null) return result;

        var bc = CombatBattleController.Instance;
        if (bc == null) return result;

        var skillConfig = currentActingHero.SkillService?.Config;
        SkillConfigEntry entry = null;
        if (skillConfig != null)
        {
            entry = skillType == BattleSkillType.NormalAttack
                ? skillConfig.NormalAttack
                : skillConfig.ActiveSkill;
        }

        TargetScope primaryScope = (entry != null && entry.hits != null && entry.hits.Count > 0)
            ? entry.hits[0].targetScope
            : TargetScope.SingleEnemy;

        bool allowFree = entry != null && entry.allowFreeTargeting;

        var selectables = TargetScopeService.Instance.GetSelectableTargets(
            primaryScope, currentActingHero, bc.Allies, bc.Enemies, allowFree);

        if (selectables != null)
        {
            foreach (var t in selectables)
            {
                if (t != null && !t.IsDead) result.Add(t);
            }
        }

        return result;
    }


    /// <summary>
    /// Tìm mục tiêu mặc định ban đầu cho kỹ năng.
    /// </summary>
    private HeroCombatController GetDefaultTargetForPreview(BattleSkillType skillType, List<HeroCombatController> selectableTargets)
    {
        if (currentActingHero == null) return null;
        var bc = CombatBattleController.Instance;
        if (bc == null) return null;

        var skillConfig = currentActingHero.SkillService?.Config;
        SkillConfigEntry entry = null;
        if (skillConfig != null)
        {
            entry = skillType == BattleSkillType.NormalAttack
                ? skillConfig.NormalAttack
                : skillConfig.ActiveSkill;
        }

        TargetScope primaryScope = (entry != null && entry.hits != null && entry.hits.Count > 0)
            ? entry.hits[0].targetScope
            : TargetScope.SingleEnemy;

        var def = TargetScopeService.Instance.GetDefaultTarget(
            primaryScope, currentActingHero, bc.Allies, bc.Enemies);

        if (def != null && selectableTargets.Contains(def)) return def;
        return selectableTargets != null && selectableTargets.Count > 0 ? selectableTargets[0] : null;
    }

    /// <summary>
    /// Tính toán toàn bộ mục tiêu bị ảnh hưởng xuyên suốt mọi thức đánh dựa trên mục tiêu chính đã chọn.
    /// </summary>
    private void RefreshAffectedTargets(BattleSkillType skillType, HeroCombatController mainTarget)
    {
        currentAffectedTargets.Clear();
        if (currentActingHero == null || mainTarget == null) return;

        var bc = CombatBattleController.Instance;
        if (bc == null) return;

        var skillConfig = currentActingHero.SkillService?.Config;
        SkillConfigEntry entry = null;
        if (skillConfig != null)
        {
            entry = skillType == BattleSkillType.NormalAttack
                ? skillConfig.NormalAttack
                : skillConfig.ActiveSkill;
        }

        if (entry == null || entry.hits == null || entry.hits.Count == 0)
        {
            if (!mainTarget.IsDead) currentAffectedTargets.Add(mainTarget);
            return;
        }

        foreach (var hit in entry.hits)
        {
            var affected = TargetScopeService.Instance.GetAffectedTargets(
                hit.targetScope, currentActingHero, mainTarget, bc.Allies, bc.Enemies);
            if (affected != null)
            {
                foreach (var t in affected)
                {
                    if (t != null && !t.IsDead) currentAffectedTargets.Add(t);
                }
            }
        }

        if (!mainTarget.IsDead) currentAffectedTargets.Add(mainTarget);
    }

    /// <summary>
    /// Animate scale của một Button (và viền đi kèm) đến target scale trong ScaleAnimDuration giây.
    /// </summary>
    private void AnimateButtonScale(Button btn, float targetScale, ref Coroutine co)
    {
        if (btn == null) return;

        bool isNormal = (btn == normalAttackButton);
        Vector3 baseScale = isNormal ? normalAttackBaseScale : activeSkillBaseScale;
        if (baseScale == Vector3.zero) baseScale = Vector3.one;
        Vector3 targetVec = baseScale * targetScale;

        // Scale nút
        if (co != null) StopCoroutine(co);
        co = StartCoroutine(ScaleRoutine(btn.transform, targetVec));

        // Scale viền (border) đi kèm
        ActionButtonBorderUI border = isNormal ? normalAttackBorder : activeSkillBorder;
        if (border != null)
        {
            Vector3 borderBase = isNormal ? normalAttackBorderBaseScale : activeSkillBorderBaseScale;
            if (borderBase == Vector3.zero) borderBase = Vector3.one;
            // Chạy song song trên cùng 1 coroutine slot không cần theo dõi riêng
            StartCoroutine(ScaleRoutine(border.transform, borderBase * targetScale));
        }
    }

    private IEnumerator ScaleRoutine(Transform t, Vector3 to)
    {
        if (t == null) yield break;
        Vector3 from = t.localScale;
        float elapsed = 0f;
        while (elapsed < ScaleAnimDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float p = Mathf.SmoothStep(0f, 1f, elapsed / ScaleAnimDuration);
            t.localScale = Vector3.LerpUnclamped(from, to, p);
            yield return null;
        }
        t.localScale = to;
    }

    /// <summary>
    /// Đảm bảo có TargetReticleParticleVfx trong scene (spawn từ prefab nếu chưa có).
    /// </summary>
    private void EnsureReticle()
    {
        if (activeReticle != null) return;

        // Tìm trong scene trước
        activeReticle = FindFirstObjectByType<TargetReticleParticleVfx>(FindObjectsInactive.Include);
        if (activeReticle != null) return;

        // Sinh từ prefab
        if (targetReticlePrefab != null)
        {
            activeReticle = Instantiate(targetReticlePrefab);
            return;
        }

        // Truy xuất prefab từ bộ nhớ đệm RAM (CombatResourceCache)
        var prefab = CombatResourceCache.GetVfxComponent<TargetReticleParticleVfx>("Prefabs/VFX/TargetReticleVfx");
        if (prefab != null)
        {
            activeReticle = Instantiate(prefab);
        }
        else
        {
            Debug.LogWarning("[CombatSkillPanelUI] Không tìm thấy TargetReticleVfx. Hãy gán targetReticlePrefab trên Inspector!");
        }
    }

    // ── QUẢN LÝ ĐIỂM KỸ NĂNG (POINTSKILL TRONG CONTENT & COUNTPOINT) ─────────

    private void HandleSkillPointsChanged(int currentPoints, int maxPoints)
    {
        RefreshPointsDisplay(currentPoints, maxPoints);

        // Cập nhật lại độ khả dụng của nút Active Skill ngay lập tức khi SP tăng/giảm
        if (activeSkillButton != null && currentActingHero != null)
        {
            bool hasSP = currentPoints >= 1;
            bool canCast = currentActingHero.CanCastActiveSkill && hasSP;
            activeSkillButton.interactable = canCast;
            if (activeSkillBorder != null)
            {
                activeSkillBorder.SetState(canCast ? CombatActionButtonState.Ready : CombatActionButtonState.Disabled);
            }
        }
    }

    /// <summary>
    /// Đồng bộ toàn bộ các GameObject: PointSkill trong Transform Content và hiển thị CountPoint.
    /// </summary>
    public void RefreshPointsDisplay(int current = -1, int max = -1)
    {
        if (current < 0 && currentSpService != null)
        {
            current = currentSpService.CurrentPoints;
            max = currentSpService.MaxPoints;
        }
        else if (current < 0 && CombatBattleController.Instance != null)
        {
            var sp = CombatBattleController.Instance.AllySkillPoints ?? CombatBattleController.Instance.BattleManager?.SkillPointService;
            if (sp != null)
            {
                current = sp.CurrentPoints;
                max = sp.MaxPoints;
            }
        }

        if (current < 0) current = 3; // Mặc định 3/5 SP
        if (max <= 0) max = maxVisualPoints;

        // 1. Cập nhật các GameObject PointSkill trong Content
        if (pointsContent != null)
        {
            int requiredCount = Mathf.Clamp(max, 1, 10);
            EnsurePointGameObjects(requiredCount);

            for (int i = 0; i < pointsContent.childCount; i++)
            {
                Transform child = pointsContent.GetChild(i);
                if (child == null) continue;

                bool isWithinMax = i < requiredCount;
                bool isActivePoint = i < current;

                child.gameObject.SetActive(isWithinMax);

                var img = child.GetComponent<Image>() ?? child.GetComponentInChildren<Image>();
                if (img != null)
                {
                    img.color = isActivePoint ? Color.white : new Color(0.35f, 0.35f, 0.35f, 0.3f);
                }
            }
        }

        // 2. Đếm số lượng PointSkill và cập nhật lên text CountPoint
        int count = current;
        if (pointsContent != null)
        {
            int activeObjCount = 0;
            for (int i = 0; i < pointsContent.childCount; i++)
            {
                Transform child = pointsContent.GetChild(i);
                if (child != null && child.gameObject.activeSelf)
                {
                    var img = child.GetComponent<Image>() ?? child.GetComponentInChildren<Image>();
                    if (img != null && img.color.a > 0.5f)
                    {
                        activeObjCount++;
                    }
                    else if (img == null)
                    {
                        activeObjCount++;
                    }
                }
            }
            if (activeObjCount > 0) count = activeObjCount;
        }

        if (countPointText != null)
        {
            countPointText.text = count.ToString();
        }
        if (countPointLegacyText != null)
        {
            countPointLegacyText.text = count.ToString();
        }
    }

    private void EnsurePointGameObjects(int requiredTotal)
    {
        if (pointsContent == null || pointSkillPrefab == null) return;

        int currentChildren = pointsContent.childCount;
        if (currentChildren < requiredTotal)
        {
            int toSpawn = requiredTotal - currentChildren;
            for (int i = 0; i < toSpawn; i++)
            {
                GameObject obj = Instantiate(pointSkillPrefab, pointsContent);
                obj.name = $"PointSkill_{pointsContent.childCount}";
                obj.SetActive(true);
            }
        }
    }

    // ── TỰ ĐỘNG TÌM KIẾM CÁC THÀNH PHẦN TRONG PHÂN CẤP (AUTO-BINDING) ─────────

    [ContextMenu("🔍 Tự Động Tìm & Gán Tham Chiếu (Auto-Find)")]
    public void AutoFindReferences()
    {
        if (panelRoot == null) panelRoot = gameObject;
        EnsureCanvasGroup();

        // 0. Tìm Hình nền Panel nếu có
        if (panelBackgroundImage == null)
        {
            panelBackgroundImage = GetComponent<Image>();
        }

        // 1. Tìm Transform Content
        if (pointsContent == null)
        {
            pointsContent = transform.Find("Content") ?? 
                            transform.Find("PointContainer/Content") ?? 
                            transform.Find("PanelPoint/Content") ?? 
                            transform.Find("Points/Content") ?? 
                            FindChildRecursive(transform, "Content");
        }

        // 2. Tìm Hộp chứa Skill Point (SkillPointBox)
        if (skillPointBox == null && pointsContent != null)
        {
            if (pointsContent.parent != null && pointsContent.parent != transform)
            {
                skillPointBox = pointsContent.parent.gameObject;
            }
            else
            {
                Transform foundBox = transform.Find("PointContainer") ?? 
                                     transform.Find("PanelPoint") ?? 
                                     transform.Find("BoxPoint") ?? 
                                     transform.Find("SkillPointBox") ?? 
                                     transform.Find("PointBox");
                if (foundBox != null) skillPointBox = foundBox.gameObject;
            }
        }

        // 3. Tìm Prefab PointSkill
        if (pointSkillPrefab == null)
        {
#if UNITY_EDITOR
            pointSkillPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/PointSkill.prefab");
#endif
        }

        // 4. Tìm text CountPoint
        if (countPointText == null)
        {
            Transform t = transform.Find("CountPoint") ?? 
                          transform.Find("PointContainer/CountPoint") ?? 
                          transform.Find("Text_CountPoint") ?? 
                          FindChildRecursive(transform, "CountPoint");
            if (t != null)
            {
                countPointText = t.GetComponent<TextMeshProUGUI>() ?? t.GetComponentInChildren<TextMeshProUGUI>();
                if (countPointText == null)
                {
                    countPointLegacyText = t.GetComponent<TextMeshProUGUI>() ?? t.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
        }

        // 5. Tìm Container chứa nút nếu có
        if (skillControlsRoot == null)
        {
            Transform bCont = transform.Find("Buttons") ?? 
                              transform.Find("SkillButtons") ?? 
                              transform.Find("ActionButtons") ?? 
                              transform.Find("PanelButtons") ?? 
                              transform.Find("ListButton") ?? 
                              FindChildRecursive(transform, "Buttons");
            if (bCont != null) skillControlsRoot = bCont.gameObject;
        }

        // 6. Tìm Nút Đánh Thường (Normal Attack)
        if (normalAttackButton == null)
        {
            Button[] buttons = GetComponentsInChildren<Button>(true);
            foreach (var b in buttons)
            {
                string n = b.name.ToLower();
                if (n.Contains("normal") || n.Contains("attack") || n.Contains("basic") || n.Contains("thuong"))
                {
                    normalAttackButton = b;
                    break;
                }
            }

            if (normalAttackButton == null && buttons.Length > 0)
            {
                normalAttackButton = buttons[0];
            }
        }

        if (normalAttackButton != null)
        {
            if (normalAttackIcon == null)
            {
                Image[] allImgs = normalAttackButton.GetComponentsInChildren<Image>(true);
                foreach (var img in allImgs)
                {
                    string iname = img.name.ToLower();
                    if (iname.Contains("icon") || iname.Contains("skill") || iname.Contains("art") || iname.Contains("sprite"))
                    {
                        normalAttackIcon = img;
                        break;
                    }
                }
                if (normalAttackIcon == null && allImgs.Length > 0)
                {
                    normalAttackIcon = allImgs[0];
                }
            }

            if (normalAttackBorder == null)
            {
                normalAttackBorder = normalAttackButton.GetComponentInChildren<ActionButtonBorderUI>(true);
            }
        }

        // 7. Tìm Nút Chiến Kỹ (Active Skill)
        if (activeSkillButton == null)
        {
            Button[] buttons = GetComponentsInChildren<Button>(true);
            foreach (var b in buttons)
            {
                if (b == normalAttackButton) continue;
                string n = b.name.ToLower();
                if (n.Contains("skill") || n.Contains("active") || n.Contains("special") || n.Contains("chienky"))
                {
                    activeSkillButton = b;
                    break;
                }
            }

            if (activeSkillButton == null && buttons.Length > 1)
            {
                activeSkillButton = buttons[1] != normalAttackButton ? buttons[1] : (buttons.Length > 2 ? buttons[2] : null);
            }
        }

        if (activeSkillButton != null)
        {
            if (activeSkillIcon == null)
            {
                Image[] allImgs = activeSkillButton.GetComponentsInChildren<Image>(true);
                foreach (var img in allImgs)
                {
                    string iname = img.name.ToLower();
                    if (iname.Contains("icon") || iname.Contains("skill") || iname.Contains("art") || iname.Contains("sprite"))
                    {
                        activeSkillIcon = img;
                        break;
                    }
                }
                if (activeSkillIcon == null && allImgs.Length > 0)
                {
                    activeSkillIcon = allImgs[0];
                }
            }

            if (activeSkillBorder == null)
            {
                activeSkillBorder = activeSkillButton.GetComponentInChildren<ActionButtonBorderUI>(true);
            }
        }

        // Tắt navigation mode trên các nút để click siêu mượt
        if (normalAttackButton != null)
        {
            var nav = normalAttackButton.navigation;
            nav.mode = Navigation.Mode.None;
            normalAttackButton.navigation = nav;
        }
        if (activeSkillButton != null)
        {
            var nav = activeSkillButton.navigation;
            nav.mode = Navigation.Mode.None;
            activeSkillButton.navigation = nav;
        }

        Debug.Log($"🔧 [CombatSkillPanelUI] Đã tự động gán tham chiếu: SkillPointBox='{skillPointBox?.name}', NormalButton='{normalAttackButton?.name}', SkillButton='{activeSkillButton?.name}', Content='{pointsContent?.name}', CountPoint='{(countPointText != null ? countPointText.name : countPointLegacyText?.name)}'");
    }

    private static Transform FindChildRecursive(Transform parent, string childName)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name.Equals(childName, StringComparison.OrdinalIgnoreCase)) return child;
            Transform found = FindChildRecursive(child, childName);
            if (found != null) return found;
        }
        return null;
    }

#if UNITY_EDITOR
    private void Reset()
    {
        AutoFindReferences();
    }
#endif
}
