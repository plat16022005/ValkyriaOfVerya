using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

/// <summary>
/// [View] Quản lý toàn bộ giao diện Nâng Cấp Tướng (PanelLevelUpHero).
/// <para>
/// Kiến trúc & Luồng hoạt động chuẩn Clean Architecture / MVC:
/// 1. Pure View (MVC 5 Lớp): View chỉ hiển thị dữ liệu do <see cref="HeroLevelUpController"/> truyền xuống và phát sự kiện thao tác người dùng.
/// 2. Pre-Selection & Batch Upgrade: Bấm các thẻ EXP (item_01, item_02, item_03) để chọn số lượng muốn dùng.
/// 3. Simulation Preview: Mô phỏng tức thời cấp độ, EXP và chỉ số dự kiến trước khi bấm Xác Nhận.
/// 4. Confirm Button [ NÂNG CẤP ]: Gửi lệnh batch upgrade xuống Service -> Cloud Function, trừ thẻ 1 lần duy nhất.
/// 5. Smooth EXP Slider Animation: Hiệu ứng thanh EXP chạy mượt ngang (horizontal Lerp/Tween) kèm số đếm EXP.
/// 6. Post-Upgrade Result Panel: Hiển thị PanelLevelUpSuccess với Avatar Tướng, Level và bảng so sánh ATK, DEF, HP.
/// </para>
/// </summary>
public class HeroLevelUpView : MonoBehaviour
{
    [Header("── Khung Chính & Sub-Panels Theo Tab ──────────")]
    [Tooltip("Khung nền chính của PanelLevelUpHero (PanelLevelUpHero/Image - đổi màu theo phẩm chất)")]
    [SerializeField] private Image panelFrameImage;

    [Tooltip("Sub-panel nâng Cấp độ (Level)")]
    [SerializeField] private GameObject levelSubPanel;

    [Tooltip("Sub-panel nâng Phẩm chất (quality)")]
    [SerializeField] private GameObject qualitySubPanel;

    [Tooltip("Sub-panel nâng Cấp sao (Star)")]
    [SerializeField] private GameObject starSubPanel;

    [Tooltip("Sub-panel xem Kỹ năng (Skill)")]
    [SerializeField] private GameObject skillSubPanel;

    [Tooltip("Sub-panel xem Thông tin chi tiết (Information)")]
    [SerializeField] private GameObject infoSubPanel;

    [Serializable]
    public class HeroSkillSlotUI
    {
        [Tooltip("Root GameObject của ô kỹ năng (SkillDetail)")]
        public GameObject root;

        [Tooltip("Ảnh biểu tượng kỹ năng (SkillDetail/Image/Image)")]
        public Image iconImage;

        [Tooltip("Viền khung kỹ năng (SkillDetail/Border)")]
        public Image borderImage;

        [Tooltip("Nhãn tên kỹ năng (SkillDetail/Text (TMP))")]
        public TextMeshProUGUI skillNameText;

        [Tooltip("Nhãn phân loại kỹ năng (SkillDetail/Text (TMP) (2): Đánh thường / Chiến kỹ / Tuyệt kỹ / Nội tại)")]
        public TextMeshProUGUI skillTypeText;

        [Tooltip("Nhãn mô tả chi tiết kỹ năng (SkillDetail/Text (TMP) (1))")]
        public TextMeshProUGUI descriptionText;
    }

    [Header("── Chi Tiết Nhân Vật (Tab Cấp Độ) ─────────────")]
    [Tooltip("Nhãn tên Tướng (HeroName)")]
    [SerializeField] private TextMeshProUGUI heroNameText;

    [Tooltip("Nhãn vai trò / chức nghiệp (Role/HeroName (1))")]
    [SerializeField] private TextMeshProUGUI roleText;

    [Tooltip("Ảnh biểu tượng vai trò / chức nghiệp (Role/Image)")]
    [SerializeField] private Image roleIconImage;

    [Tooltip("Nhãn Cấp độ (Level)")]
    [SerializeField] private TextMeshProUGUI levelText;

    [Tooltip("Ảnh hiển thị Phẩm chất / Độ hiếm (Quality)")]
    [SerializeField] private Image qualityImage;

    [Header("── Điều Khiển Panel ────────────────────────────")]
    [Tooltip("Nút quay lại (Back)")]
    [SerializeField] private Button backButton;

    [Tooltip("Root GameObject của PanelLevelUpHero")]
    [SerializeField] private GameObject panelRoot;

    [Header("── Danh Sách Tướng (CharacterSelect ScrollView) ──")]
    [Tooltip("Container chứa các thẻ Tướng (ListCharacters/Scroll View/Viewport/Content)")]
    [SerializeField] private RectTransform contentContainer;

    [Tooltip("Prefab CharacterSelect")]
    [SerializeField] private GameObject characterSelectPrefab;

    [Header("── Các Nút Tab Chức Năng ────────────────────────")]
    [Tooltip("Tab Cấp độ")]
    [SerializeField] private Button tabLevelButton;

    [Tooltip("Tab Phẩm chất")]
    [SerializeField] private Button tabQualityButton;

    [Tooltip("Tab Cấp sao")]
    [SerializeField] private Button tabStarButton;

    [Tooltip("Tab Kỹ năng")]
    [SerializeField] private Button tabSkillButton;

    [Tooltip("Tab Thông tin")]
    [SerializeField] private Button tabInfoButton;

    [Header("── Hệ Thống Thẻ EXP Nâng Cấp Tướng ──────────────")]
    [Tooltip("Thanh tiến trình kinh nghiệm (Slider)")]
    [SerializeField] private Slider expSlider;

    [Tooltip("Nhãn kinh nghiệm hiện tại / tối đa (CurrentExp: VD 104/1000)")]
    [SerializeField] private TextMeshProUGUI currentExpText;

    [Tooltip("Nút thẻ EXP sơ cấp (Exp1 - item_01: +200 XP)")]
    [SerializeField] private Button exp1Button;
    [SerializeField] private TextMeshProUGUI exp1CountText;

    [Tooltip("Nút thẻ EXP trung cấp (Exp2 - item_02: +2,000 XP)")]
    [SerializeField] private Button exp2Button;
    [SerializeField] private TextMeshProUGUI exp2CountText;

    [Tooltip("Nút thẻ EXP cao cấp (Exp3 - item_03: +20,000 XP)")]
    [SerializeField] private Button exp3Button;
    [SerializeField] private TextMeshProUGUI exp3CountText;

    [Header("── Giao Diện Tab Phẩm Chất (quality) ────────────")]
    [SerializeField] private TextMeshProUGUI qualityHeroNameText;
    [SerializeField] private TextMeshProUGUI qualityRoleText;
    [SerializeField] private Image qualityRoleIconImage;
    [SerializeField] private Image qualityRarityBadgeImage;
    [SerializeField] private Image qualityMaterialIconImage;
    [SerializeField] private TextMeshProUGUI qualityMaterialCountText;
    [SerializeField] private Button qualityConfirmButton;
    [SerializeField] private TextMeshProUGUI qualityConfirmButtonText;

    [Header("── Giao Diện Tab Cấp Sao (Star) ─────────────────")]
    [SerializeField] private TextMeshProUGUI starHeroNameText;
    [SerializeField] private TextMeshProUGUI starRoleText;
    [SerializeField] private Image starRoleIconImage;
    [SerializeField] private Image starRarityBadgeImage;
    [SerializeField] private Image starMaterialIconImage;
    [SerializeField] private TextMeshProUGUI starMaterialCountText;
    [SerializeField] private Button starConfirmButton;
    [SerializeField] private TextMeshProUGUI starConfirmButtonText;

    [Header("── Giao Diện Tab Kỹ Năng (Skill) ────────────────")]
    [SerializeField] private TextMeshProUGUI skillHeroNameText;
    [SerializeField] private TextMeshProUGUI skillRoleText;
    [SerializeField] private Image skillRoleIconImage;
    [SerializeField] private Image skillRarityBadgeImage;
    [SerializeField] private ScrollRect skillScrollRect;
    [SerializeField] private RectTransform skillContentContainer;
    [SerializeField] private List<HeroSkillSlotUI> skillSlots = new List<HeroSkillSlotUI>();

    [Header("── Giao Diện Tab Thông Tin (Information) ────────")]
    [SerializeField] private TextMeshProUGUI infoHeroNameText;
    [SerializeField] private TextMeshProUGUI infoRoleText;
    [SerializeField] private Image infoRoleIconImage;
    [SerializeField] private Image infoRarityBadgeImage;
    [SerializeField] private ScrollRect infoScrollRect;
    [SerializeField] private RectTransform infoContentContainer;
    [SerializeField] private TextMeshProUGUI infoBodyText;

    [Header("── Điều Khiển Xác Nhận & Kết Quả ──────────────────")]
    [Tooltip("Nút Xác nhận nâng cấp (Cofirm / Confirm trong scene)")]
    [SerializeField] private Button confirmButton;

    [Tooltip("Nhãn văn bản trên nút xác nhận")]
    [SerializeField] private TextMeshProUGUI confirmButtonText;

    [Tooltip("Bảng thông báo thăng cấp thành công (PanelLevelUpSuccess)")]
    [SerializeField] private GameObject levelUpSuccessPopup;

    [Tooltip("View điều khiển nội dung PanelLevelUpSuccess")]
    [SerializeField] private LevelUpSuccessView levelUpSuccessView;

    [Tooltip("Chỉ hiện bảng LevelUpSuccess khi Tướng thực sự lên cấp (NewLevel > OldLevel)")]
    [SerializeField] private bool showSuccessPopupOnlyOnLevelUp = false;

    [Header("── Hiệu Ứng Nhãn Level Khi Thăng Cấp ───────────")]
    [Tooltip("Tỉ lệ phóng to tối đa của nhãn Level khi đang chạy thanh nâng cấp")]
    [SerializeField] private float levelPulseScale = 1.25f;

    [Tooltip("Thời gian mỗi nhịp phóng to -> về bình thường (giây)")]
    [SerializeField] private float levelPulseCycleDuration = 0.34f;

    private enum UpgradeTab
    {
        Level = 0,
        Quality = 1,
        Star = 2,
        Skill = 3,
        Information = 4
    }

    // Dữ liệu nội bộ
    private HeroDisplayData currentHeroData;
    private HeroRosterView currentRosterView;
    private UpgradeTab activeTab = UpgradeTab.Level;
    private float panelFrameBaseAlpha = 0.98039216f;
    private bool hasCachedPanelFrameAlpha = false;
    private readonly List<CharacterSelectView> spawnedItems = new List<CharacterSelectView>();

    // Trạng thái chọn trước thẻ EXP (ItemId -> Số lượng đang chọn để nâng cấp)
    private readonly Dictionary<string, int> pendingSelectedItems = new Dictionary<string, int>();

    // Cờ khóa UI khi đang trong quá trình gửi mạng hoặc chạy animation
    private bool isUpgrading = false;
    private Coroutine popupPunchCoroutine;
    private Coroutine levelPulseCoroutine;
    private bool isLevelPulsing = false;
    private bool hasCachedLevelTextPos = false;
    private Vector2 levelTextBaseAnchoredPos;
    private TextMeshProUGUI cachedLevelTextRef;

    private readonly Dictionary<string, int> cachedOwnedExpCounts = new Dictionary<string, int>();
    private Coroutine holdAddExpCoroutine;
    private string activeHoldExpItemId;
    private string suppressedClickExpItemId;

    public Button BackButton => backButton;
    public Button ConfirmButton => confirmButton;
    public Button Exp1Button => exp1Button;
    public Button Exp2Button => exp2Button;
    public Button Exp3Button => exp3Button;
    public Button LevelUpSuccessConfirmButton
    {
        get
        {
            EnsureSuccessPanelReady(hideOnInit: false);
            return levelUpSuccessView != null ? levelUpSuccessView.ConfirmButton : null;
        }
    }
    public GameObject PanelRoot => panelRoot != null ? panelRoot : gameObject;
    public HeroDisplayData CurrentHeroData => currentHeroData;
    public bool IsUpgrading => isUpgrading;

    public static event Action<string> OnExpItemSelected;
    public static event Action<HeroLevelUpResult> OnLevelUpSuccessPopupShown;

    public event Action OnBackClicked;
    public event Action<HeroDisplayData> OnHeroSelected;
    public event Action<bool> OnRefreshDataRequested;
    public event Action<string, Dictionary<string, int>> OnConfirmExpUpgradeRequested;
    public event Action<string> OnConfirmQualityPromoteRequested;
    public event Action<string> OnConfirmStarPromoteRequested;

    public Dictionary<string, int> GetPendingSelectedItemsSnapshot()
    {
        return new Dictionary<string, int>(pendingSelectedItems);
    }

    public void RefreshQualityFrameColor()
    {
        if (currentHeroData != null)
        {
            ApplyQualityFrameColor(currentHeroData.Quality);
        }
    }

    private void Awake()
    {
        AutoFindReferences();
        BindButtons();
        EnsureSuccessPanelReady(hideOnInit: true);
        EnsureControllerAttached();
    }

    private void OnEnable()
    {
        AutoFindReferences();
        BindButtons();
        EnsureControllerAttached();

        ApplyActiveTabState();
        RequestRefreshAll(resetScroll: false);
    }

    private void OnDisable()
    {
        StopHoldAddExp();
        pendingSelectedItems.Clear();
        isUpgrading = false;
        StopLevelPulseImmediate();
    }

    private void EnsureControllerAttached()
    {
        if (!Application.isPlaying) return;
        if (GetComponent<HeroLevelUpController>() == null)
        {
            gameObject.AddComponent<HeroLevelUpController>();
        }
    }

    private void RequestRefreshAll(bool resetScroll = false)
    {
        EnsureControllerAttached();
        OnRefreshDataRequested?.Invoke(resetScroll);
    }

    private void RefreshAllUpgradeDisplays()
    {
        RequestRefreshAll(resetScroll: false);
    }

    private void BindButtons()
    {
        if (backButton != null)
        {
            backButton.onClick.RemoveListener(HandleBackClicked);
            backButton.onClick.AddListener(HandleBackClicked);
        }

        if (tabLevelButton != null)
        {
            tabLevelButton.onClick.RemoveListener(HandleSelectLevelTab);
            tabLevelButton.onClick.AddListener(HandleSelectLevelTab);
        }
        if (tabQualityButton != null)
        {
            tabQualityButton.onClick.RemoveListener(HandleSelectQualityTab);
            tabQualityButton.onClick.AddListener(HandleSelectQualityTab);
        }
        if (tabStarButton != null)
        {
            tabStarButton.onClick.RemoveListener(HandleSelectStarTab);
            tabStarButton.onClick.AddListener(HandleSelectStarTab);
        }
        if (tabSkillButton != null)
        {
            tabSkillButton.onClick.RemoveListener(HandleSelectSkillTab);
            tabSkillButton.onClick.AddListener(HandleSelectSkillTab);
        }
        if (tabInfoButton != null)
        {
            tabInfoButton.onClick.RemoveListener(HandleSelectInfoTab);
            tabInfoButton.onClick.AddListener(HandleSelectInfoTab);
        }

        if (exp1Button != null)
        {
            exp1Button.onClick.RemoveListener(HandleClickExp1);
            exp1Button.onClick.AddListener(HandleClickExp1);
            BindExpButtonHoldEvents(exp1Button, "item_01");
        }
        if (exp2Button != null)
        {
            exp2Button.onClick.RemoveListener(HandleClickExp2);
            exp2Button.onClick.AddListener(HandleClickExp2);
            BindExpButtonHoldEvents(exp2Button, "item_02");
        }
        if (exp3Button != null)
        {
            exp3Button.onClick.RemoveListener(HandleClickExp3);
            exp3Button.onClick.AddListener(HandleClickExp3);
            BindExpButtonHoldEvents(exp3Button, "item_03");
        }

        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(HandleConfirmUpgrade);
            confirmButton.onClick.AddListener(HandleConfirmUpgrade);
        }

        if (qualityConfirmButton != null)
        {
            qualityConfirmButton.onClick.RemoveListener(HandleConfirmQualityPromote);
            qualityConfirmButton.onClick.AddListener(HandleConfirmQualityPromote);
        }

        if (starConfirmButton != null)
        {
            starConfirmButton.onClick.RemoveListener(HandleConfirmStarPromote);
            starConfirmButton.onClick.AddListener(HandleConfirmStarPromote);
        }
    }

    private void HandleSelectLevelTab() => SwitchTab(UpgradeTab.Level);
    private void HandleSelectQualityTab() => SwitchTab(UpgradeTab.Quality);
    private void HandleSelectStarTab() => SwitchTab(UpgradeTab.Star);
    private void HandleSelectSkillTab() => SwitchTab(UpgradeTab.Skill);
    private void HandleSelectInfoTab() => SwitchTab(UpgradeTab.Information);

    private void SwitchTab(UpgradeTab tab)
    {
        if (isUpgrading) return;
        activeTab = tab;
        ApplyActiveTabState();
        bool resetScroll = tab == UpgradeTab.Skill || tab == UpgradeTab.Information;
        RequestRefreshAll(resetScroll);
    }

    private void ApplyActiveTabState()
    {
        if (levelSubPanel != null)
        {
            levelSubPanel.SetActive(activeTab == UpgradeTab.Level);
        }
        if (qualitySubPanel != null)
        {
            qualitySubPanel.SetActive(activeTab == UpgradeTab.Quality);
        }
        if (starSubPanel != null)
        {
            starSubPanel.SetActive(activeTab == UpgradeTab.Star);
        }
        if (skillSubPanel != null)
        {
            skillSubPanel.SetActive(activeTab == UpgradeTab.Skill);
        }
        if (infoSubPanel != null)
        {
            infoSubPanel.SetActive(activeTab == UpgradeTab.Information);
        }
    }

    private void HandleBackClicked()
    {
        pendingSelectedItems.Clear();
        OnBackClicked?.Invoke();
    }

    // ── XỬ LÝ CHỌN THẺ EXP (PRE-SELECTION, GIỮ ĐÈ THÊM NHANH & GIỚI HẠN CẤP) ──

    private void HandleClickExp1() => HandleExpButtonClick("item_01");
    private void HandleClickExp2() => HandleExpButtonClick("item_02");
    private void HandleClickExp3() => HandleExpButtonClick("item_03");

    private void BindExpButtonHoldEvents(Button btn, string itemId)
    {
        if (btn == null) return;
        var listener = btn.GetComponent<ExpButtonHoldListener>();
        if (listener == null)
        {
            listener = btn.gameObject.AddComponent<ExpButtonHoldListener>();
        }
        listener.Bind(this, itemId);
    }

    private void HandleExpButtonClick(string itemId)
    {
        if (suppressedClickExpItemId == itemId)
        {
            suppressedClickExpItemId = null;
            return;
        }
        HandleToggleSelectExp(itemId);
    }

    private void StartHoldAddExp(string itemId)
    {
        StopHoldAddExp();
        if (isUpgrading || currentHeroData == null) return;

        suppressedClickExpItemId = itemId;
        activeHoldExpItemId = itemId;

        // Nhịp nhấn đầu tiên thực hiện ngay lập tức
        bool addedFirst = HandleToggleSelectExp(itemId);
        if (!addedFirst)
        {
            return;
        }

        if (isActiveAndEnabled)
        {
            holdAddExpCoroutine = StartCoroutine(HoldAddExpRoutine(itemId));
        }
    }

    private void StopHoldAddExp(string itemId = null, bool clearSuppressClick = false)
    {
        if (!string.IsNullOrEmpty(itemId) && activeHoldExpItemId != itemId)
        {
            return;
        }

        if (holdAddExpCoroutine != null)
        {
            StopCoroutine(holdAddExpCoroutine);
            holdAddExpCoroutine = null;
        }
        activeHoldExpItemId = null;

        if (clearSuppressClick)
        {
            suppressedClickExpItemId = null;
        }
    }

    private IEnumerator HoldAddExpRoutine(string itemId)
    {
        const float initialDelay = 0.28f;
        yield return new WaitForSecondsRealtime(initialDelay);

        float holdElapsed = 0f;
        while (activeHoldExpItemId == itemId && !isUpgrading && currentHeroData != null)
        {
            int stepCount = 1;
            float interval = 0.075f;

            if (holdElapsed >= 1.8f)
            {
                stepCount = 5;
                interval = 0.04f;
            }
            else if (holdElapsed >= 0.8f)
            {
                stepCount = 2;
                interval = 0.055f;
            }

            bool added = TryAddExpCardCount(itemId, stepCount);
            if (!added)
            {
                break;
            }

            yield return new WaitForSecondsRealtime(interval);
            holdElapsed += interval;
        }

        holdAddExpCoroutine = null;
    }

    /// <summary>
    /// Bấm hoặc nhấn giữ vào ô thẻ EXP để chọn số lượng muốn sử dụng.
    /// - Click bình thường: +1 thẻ.
    /// - Nhấn giữ (Hold): Tự động cộng tăng tốc liên tục cho đến khi đạt giới hạn cấp hoặc hết thẻ.
    /// - Giữ Shift khi click: +5 thẻ.
    /// - Giữ Ctrl khi click: Chọn Tối đa cần thiết (Max).
    /// - Giữ Alt khi click: Reset về 0 (Bỏ chọn).
    /// - Khi đã đạt số lượng tối đa (theo kho hoặc theo giới hạn cấp), giữ nguyên ở mức tối đa và KHÔNG quay về 0.
    /// </summary>
    private bool HandleToggleSelectExp(string itemId)
    {
        if (isUpgrading || currentHeroData == null) return false;

        int curLevel = currentHeroData.PlayerEntry != null ? currentHeroData.PlayerEntry.Level : currentHeroData.Level;
        int curQuality = currentHeroData.PlayerEntry != null
            ? HeroQualityConfig.ClampQuality(currentHeroData.PlayerEntry.Quality)
            : HeroQualityConfig.ClampQuality(currentHeroData.Quality);
        int maxLevel = HeroQualityConfig.GetMaxLevel(curQuality);
        if (curLevel >= maxLevel)
        {
            Debug.LogWarning($"[HeroLevelUpView] Tướng đã đạt giới hạn Lv.{maxLevel}. Hãy tăng phẩm chất để mở giới hạn cấp!");
            return false;
        }

        int owned = cachedOwnedExpCounts.TryGetValue(itemId, out int count) ? count : 0;
        if (owned <= 0)
        {
            Debug.LogWarning($"[HeroLevelUpView] Bạn không sở hữu thẻ {itemId} trong túi đồ.");
            return false;
        }

        // Hỗ trợ phím tắt tiện lợi khi kiểm thử trong Editor / PC
        if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
        {
            if (GetPendingSelectedCount(itemId) > 0)
            {
                pendingSelectedItems[itemId] = 0;
                RequestRefreshAll(resetScroll: false);
            }
            return false;
        }

        int requestedAdd = 1;
        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
        {
            requestedAdd = owned;
        }
        else if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        {
            requestedAdd = 5;
        }

        return TryAddExpCardCount(itemId, requestedAdd);
    }

    private bool TryAddExpCardCount(string itemId, int requestedAdd)
    {
        if (isUpgrading || currentHeroData == null || requestedAdd <= 0) return false;

        int owned = cachedOwnedExpCounts.TryGetValue(itemId, out int count) ? count : 0;
        int currentSelected = GetPendingSelectedCount(itemId);
        int remainingOwned = Mathf.Max(0, owned - currentSelected);
        if (remainingOwned <= 0)
        {
            // Đã chọn tối đa số thẻ đang sở hữu -> giữ nguyên, không quay về 0
            return false;
        }

        int totalNeededToCap = GetTotalExpNeededToReachMaxLevel();
        int currentTotalSelectedExp = GetCurrentSelectedTotalExp();
        int remainingExpToCap = totalNeededToCap - currentTotalSelectedExp;
        if (remainingExpToCap <= 0)
        {
            // Đã đủ EXP đạt giới hạn cấp tối đa -> chặn không cho truyền thêm thẻ EXP và không quay về 0
            return false;
        }

        int expPerCard = GetExpPerCard(itemId);
        int maxCardsNeededForCap = (remainingExpToCap + expPerCard - 1) / expPerCard;
        int maxAllowedAdd = Mathf.Min(remainingOwned, maxCardsNeededForCap);
        if (maxAllowedAdd <= 0)
        {
            return false;
        }

        int actualAdd = Mathf.Clamp(requestedAdd, 1, maxAllowedAdd);
        pendingSelectedItems[itemId] = currentSelected + actualAdd;

        // Nếu vừa chọn thêm thẻ lớn khiến các thẻ nhỏ đã chọn trước đó trở nên dư thừa so với trần cấp độ, tự động hoàn trả bớt thẻ nhỏ
        TrimRedundantSmallerCards(totalNeededToCap);

        RequestRefreshAll(resetScroll: false);
        OnExpItemSelected?.Invoke(itemId);
        return true;
    }

    private int GetTotalExpNeededToReachMaxLevel()
    {
        if (currentHeroData == null) return 0;
        int curLevel = currentHeroData.PlayerEntry != null ? currentHeroData.PlayerEntry.Level : currentHeroData.Level;
        int curExp = currentHeroData.PlayerEntry != null ? currentHeroData.PlayerEntry.Exp : 0;
        int curQuality = currentHeroData.PlayerEntry != null
            ? HeroQualityConfig.ClampQuality(currentHeroData.PlayerEntry.Quality)
            : HeroQualityConfig.ClampQuality(currentHeroData.Quality);
        int maxLevel = HeroQualityConfig.GetMaxLevel(curQuality);

        if (InventoryService.Instance != null)
        {
            return InventoryService.Instance.GetRemainingExpToMaxLevel(curLevel, curExp, maxLevel);
        }

        if (curLevel >= maxLevel) return 0;
        long needed = -Mathf.Max(0, curExp);
        for (int lv = curLevel; lv < maxLevel; lv++)
        {
            needed += (long)lv * 1000L;
        }
        return (int)Mathf.Max(0L, Math.Min(int.MaxValue, needed));
    }

    private int GetCurrentSelectedTotalExp()
    {
        long total = 0;
        foreach (var kvp in pendingSelectedItems)
        {
            if (kvp.Value <= 0) continue;
            total += (long)kvp.Value * GetExpPerCard(kvp.Key);
        }
        return (int)Math.Min(int.MaxValue, total);
    }

    private static int GetExpPerCard(string itemId)
    {
        if (InventoryService.Instance != null)
        {
            return Mathf.Max(1, InventoryService.Instance.GetExpValueForItem(itemId));
        }
        if (itemId == "item_01") return 200;
        if (itemId == "item_02") return 2000;
        if (itemId == "item_03") return 20000;
        return 200;
    }

    private void TrimRedundantSmallerCards(int totalNeededToCap)
    {
        int totalSelectedExp = GetCurrentSelectedTotalExp();
        if (totalSelectedExp <= totalNeededToCap) return;

        string[] tierOrder = { "item_01", "item_02", "item_03" };
        foreach (var id in tierOrder)
        {
            int excessExp = totalSelectedExp - totalNeededToCap;
            int selectedCount = GetPendingSelectedCount(id);
            int expPerCard = GetExpPerCard(id);
            if (selectedCount > 0 && excessExp >= expPerCard)
            {
                int removable = Mathf.Min(selectedCount, excessExp / expPerCard);
                if (removable > 0)
                {
                    pendingSelectedItems[id] = selectedCount - removable;
                    totalSelectedExp -= removable * expPerCard;
                }
            }
        }
    }

    private sealed class ExpButtonHoldListener : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private HeroLevelUpView owner;
        private string itemId;

        public void Bind(HeroLevelUpView viewOwner, string expItemId)
        {
            owner = viewOwner;
            itemId = expItemId;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (owner == null || string.IsNullOrEmpty(itemId)) return;
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
            owner.StartHoldAddExp(itemId);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (owner == null) return;
            owner.StopHoldAddExp(itemId, clearSuppressClick: false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (owner == null) return;
            owner.StopHoldAddExp(itemId, clearSuppressClick: true);
        }
    }

    private int GetPendingSelectedCount(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return 0;
        return pendingSelectedItems.TryGetValue(itemId, out int count) ? count : 0;
    }

    // ── XỬ LÝ BẤM NÚT XÁC NHẬN [ NÂNG CẤP ] ──────────────────────────────────

    private void HandleConfirmUpgrade()
    {
        if (isUpgrading || currentHeroData == null) return;

        int totalSelectedCount = 0;
        foreach (var count in pendingSelectedItems.Values) totalSelectedCount += count;

        if (totalSelectedCount <= 0)
        {
            Debug.LogWarning("[HeroLevelUpView] Chưa chọn thẻ EXP nào. Hãy bấm vào các ô Exp1, Exp2, Exp3 trước!");
            return;
        }

        isUpgrading = true;
        if (confirmButton != null) confirmButton.interactable = false;

        var itemsToUse = new Dictionary<string, int>(pendingSelectedItems);
        pendingSelectedItems.Clear();

        Debug.Log($"<color=cyan>[HeroLevelUpView] Gửi yêu cầu nâng cấp Tướng: {currentHeroData.HeroName} với {totalSelectedCount} thẻ EXP...</color>");
        EnsureControllerAttached();
        OnConfirmExpUpgradeRequested?.Invoke(currentHeroData.HeroId, itemsToUse);
    }

    public void PlayExpUpgradeSuccess(HeroLevelUpResult result)
    {
        if (result == null)
        {
            HandleExpUpgradeFailed();
            return;
        }
        StartCoroutine(AnimateExpBarAndShowResult(result));
    }

    public void HandleExpUpgradeFailed()
    {
        isUpgrading = false;
    }

    // ── ANIMATION THANH KINH NGHIỆM CHẠY NGANG (EXP BAR SMOOTH TWEEN) ─────────

    /// <summary>
    /// Coroutine tạo hiệu ứng chuyển động mượt mà cho thanh Slider EXP và chữ số đếm.
    /// Xử lý mượt mà cả trường hợp cùng cấp lẫn thăng nhiều cấp liên tiếp.
    /// </summary>
    private IEnumerator AnimateExpBarAndShowResult(HeroLevelUpResult result)
    {
        isUpgrading = true;

        int oldLevel = result.OldLevel;
        int newLevel = result.NewLevel;
        int oldExp = result.OldExp;
        int newExp = result.NewExp;
        int maxExpForNewLevel = result.MaxExpForNewLevel;

        int oldMaxExp = Mathf.Max(500, oldLevel * 1000);

        if (newLevel == oldLevel)
        {
            // ── Trường hợp 1: Tăng EXP nhưng chưa đủ lên cấp ─────────────────
            float startRatio = Mathf.Clamp01((float)oldExp / oldMaxExp);
            float endRatio = Mathf.Clamp01((float)newExp / maxExpForNewLevel);

            float duration = 0.65f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (expSlider != null)
                {
                    expSlider.value = Mathf.Lerp(startRatio, endRatio, smoothT);
                }

                int currentExpDisplay = (int)Mathf.Lerp(oldExp, newExp, smoothT);
                if (currentExpText != null)
                {
                    currentExpText.text = $"{currentExpDisplay:N0}/{maxExpForNewLevel:N0}";
                }

                yield return null;
            }

            if (expSlider != null) expSlider.value = endRatio;
            if (currentExpText != null) currentExpText.text = $"{newExp:N0}/{maxExpForNewLevel:N0}";
        }
        else
        {
            // ── Trường hợp 2: Thăng Cấp (Có thể lên 1 hoặc nhiều cấp liên tiếp) ──
            float startRatio = Mathf.Clamp01((float)oldExp / oldMaxExp);
            float durationToFull = 0.45f;
            float elapsed = 0f;

            // 1. Chạy từ oldExp đến 1.0 (Đầy cây EXP cũ)
            while (elapsed < durationToFull)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / durationToFull);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (expSlider != null)
                {
                    expSlider.value = Mathf.Lerp(startRatio, 1f, smoothT);
                }

                int currentExpDisplay = (int)Mathf.Lerp(oldExp, oldMaxExp, smoothT);
                if (currentExpText != null)
                {
                    currentExpText.text = $"{currentExpDisplay:N0}/{oldMaxExp:N0}";
                }

                yield return null;
            }

            if (expSlider != null) expSlider.value = 1f;

            // 2. Lần lượt thăng từng cấp độ với hiệu ứng phóng to rồi về bình thường liên tục
            StartLevelPulse();

            for (int lv = oldLevel + 1; lv <= newLevel; lv++)
            {
                if (levelText != null)
                {
                    levelText.text = $"Lv.{lv}";
                    levelText.ForceMeshUpdate();
                }

                yield return new WaitForSecondsRealtime(0.1f);

                // Reset Slider về 0
                if (expSlider != null) expSlider.value = 0f;

                bool isLastLevel = (lv == newLevel);
                int targetMax = Mathf.Max(500, lv * 1000);
                float targetRatio = isLastLevel ? Mathf.Clamp01((float)newExp / targetMax) : 1f;
                int targetExpEnd = isLastLevel ? newExp : targetMax;

                float fillDuration = isLastLevel ? 0.5f : 0.22f;
                float fillElapsed = 0f;

                while (fillElapsed < fillDuration)
                {
                    fillElapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(fillElapsed / fillDuration);
                    float smoothT = Mathf.SmoothStep(0f, 1f, t);

                    if (expSlider != null)
                    {
                        expSlider.value = Mathf.Lerp(0f, targetRatio, smoothT);
                    }

                    int currentExpDisplay = (int)Mathf.Lerp(0, targetExpEnd, smoothT);
                    if (currentExpText != null)
                    {
                        currentExpText.text = $"{currentExpDisplay:N0}/{targetMax:N0}";
                    }

                    yield return null;
                }

                if (expSlider != null) expSlider.value = targetRatio;
            }

            // Chờ nhịp phóng hiện tại thu về đúng kích thước bình thường (1.0)
            yield return FinishLevelPulseRoutine();
        }

        // Cập nhật trạng thái Tướng
        if (currentHeroData != null)
        {
            currentHeroData.Level = newLevel;
            if (currentHeroData.PlayerEntry != null)
            {
                currentHeroData.PlayerEntry.Level = newLevel;
                currentHeroData.PlayerEntry.Exp = newExp;
            }

            if (currentRosterView != null)
            {
                currentRosterView.DisplayHeroDetail(currentHeroData);
            }
        }

        yield return new WaitForSecondsRealtime(0.15f);

        // Hiển thị Popup chúc mừng thăng cấp
        ShowLevelUpSuccessPopup(result);

        isUpgrading = false;
        RequestRefreshAll(resetScroll: false);
    }

    private void StartLevelPulse()
    {
        if (levelText == null) return;

        if (!hasCachedLevelTextPos || cachedLevelTextRef != levelText)
        {
            cachedLevelTextRef = levelText;
            levelTextBaseAnchoredPos = levelText.rectTransform.anchoredPosition;
            hasCachedLevelTextPos = true;
        }

        isLevelPulsing = true;
        if (levelPulseCoroutine == null)
        {
            levelPulseCoroutine = StartCoroutine(PulseLevelTextLoop());
        }
    }

    private IEnumerator FinishLevelPulseRoutine()
    {
        isLevelPulsing = false;
        if (levelPulseCoroutine != null)
        {
            yield return levelPulseCoroutine;
            levelPulseCoroutine = null;
        }
        ApplyAnchoredLevelTextScale(1f);
    }

    private void StopLevelPulseImmediate()
    {
        isLevelPulsing = false;
        if (levelPulseCoroutine != null)
        {
            StopCoroutine(levelPulseCoroutine);
            levelPulseCoroutine = null;
        }

        if (levelText != null)
        {
            levelText.rectTransform.localScale = Vector3.one;
            if (hasCachedLevelTextPos && cachedLevelTextRef == levelText)
            {
                levelText.rectTransform.anchoredPosition = levelTextBaseAnchoredPos;
            }
        }
    }

    private IEnumerator PulseLevelTextLoop()
    {
        float cycle = Mathf.Max(0.15f, levelPulseCycleDuration);
        float peak = Mathf.Max(1.05f, levelPulseScale);
        float elapsed = 0f;
        int completedCycles = 0;

        while (true)
        {
            elapsed += Time.unscaledDeltaTime;
            int currentCycle = Mathf.FloorToInt(elapsed / cycle);

            // Chỉ kết thúc khi hoàn thành trọn vẹn nhịp thu về bình thường (scale = 1.0)
            if (!isLevelPulsing && currentCycle > completedCycles)
            {
                break;
            }
            completedCycles = currentCycle;

            float phase = (elapsed % cycle) / cycle;
            float wave = 0.5f * (1f - Mathf.Cos(phase * Mathf.PI * 2f));
            float scale = Mathf.Lerp(1f, peak, wave);
            ApplyAnchoredLevelTextScale(scale);

            yield return null;
        }

        ApplyAnchoredLevelTextScale(1f);
        levelPulseCoroutine = null;
    }

    private void ApplyAnchoredLevelTextScale(float scale)
    {
        if (levelText == null) return;

        RectTransform rt = levelText.rectTransform;
        if (!hasCachedLevelTextPos || cachedLevelTextRef != levelText)
        {
            cachedLevelTextRef = levelText;
            levelTextBaseAnchoredPos = rt.anchoredPosition;
            hasCachedLevelTextPos = true;
        }

        // Bù trừ tọa độ theo tâm chữ đang hiển thị để tránh chữ canh trái bị giật ngang khi phóng to
        float width = rt.rect.width;
        float textCenterLocalX = (0.5f - rt.pivot.x) * width;
        HorizontalAlignmentOptions hAlign = levelText.horizontalAlignment;

        if (hAlign == HorizontalAlignmentOptions.Left)
        {
            float textWidth = Mathf.Clamp(levelText.preferredWidth, 0f, width);
            textCenterLocalX = (-width * rt.pivot.x) + (textWidth * 0.5f);
        }
        else if (hAlign == HorizontalAlignmentOptions.Right)
        {
            float textWidth = Mathf.Clamp(levelText.preferredWidth, 0f, width);
            textCenterLocalX = (width * (1f - rt.pivot.x)) - (textWidth * 0.5f);
        }

        rt.localScale = new Vector3(scale, scale, 1f);
        rt.anchoredPosition = levelTextBaseAnchoredPos + new Vector2(textCenterLocalX * (1f - scale), 0f);
    }

    private IEnumerator PunchScale(Transform target, float scaleMultiplier, float duration)
    {
        if (target == null) yield break;
        Vector3 orig = Vector3.one;
        Vector3 max = orig * scaleMultiplier;
        float half = duration * 0.5f;
        float el = 0f;

        while (el < half)
        {
            el += Time.unscaledDeltaTime;
            target.localScale = Vector3.Lerp(orig, max, Mathf.SmoothStep(0f, 1f, el / half));
            yield return null;
        }

        el = 0f;
        while (el < half)
        {
            el += Time.unscaledDeltaTime;
            target.localScale = Vector3.Lerp(max, orig, Mathf.SmoothStep(0f, 1f, el / half));
            yield return null;
        }
        target.localScale = orig;
    }

    // ── CẬP NHẬT GIAO DIỆN & MÔ PHỎNG (PURE VIEW RENDER) ──────────────────────

    /// <summary>
    /// [Pure View Render] Cập nhật giao diện thẻ EXP, thanh Slider và chế độ Mô Phỏng (Preview) từ dữ liệu của <see cref="HeroLevelUpController"/>.
    /// </summary>
    public void RenderExpState(
        int exp1Owned,
        int exp2Owned,
        int exp3Owned,
        int targetLevel,
        int targetExp,
        int targetMaxExp)
    {
        if (currentHeroData == null) return;

        cachedOwnedExpCounts["item_01"] = exp1Owned;
        cachedOwnedExpCounts["item_02"] = exp2Owned;
        cachedOwnedExpCounts["item_03"] = exp3Owned;

        int exp1Selected = GetPendingSelectedCount("item_01");
        int exp2Selected = GetPendingSelectedCount("item_02");
        int exp3Selected = GetPendingSelectedCount("item_03");

        UpdateExpSlotDisplay(exp1CountText, exp1Owned, exp1Selected);
        UpdateExpSlotDisplay(exp2CountText, exp2Owned, exp2Selected);
        UpdateExpSlotDisplay(exp3CountText, exp3Owned, exp3Selected);

        int curExp = currentHeroData.PlayerEntry != null ? currentHeroData.PlayerEntry.Exp : 0;
        int level = currentHeroData.PlayerEntry != null ? currentHeroData.PlayerEntry.Level : currentHeroData.Level;
        int quality = currentHeroData.PlayerEntry != null
            ? HeroQualityConfig.ClampQuality(currentHeroData.PlayerEntry.Quality)
            : HeroQualityConfig.ClampQuality(currentHeroData.Quality);
        int maxLevel = HeroQualityConfig.GetMaxLevel(quality);
        int maxExp = Mathf.Max(500, level * 1000);

        int totalSelectedCount = exp1Selected + exp2Selected + exp3Selected;

        if (isUpgrading) return;

        if (level >= maxLevel)
        {
            pendingSelectedItems.Clear();

            if (levelText != null)
            {
                levelText.text = $"Lv.{level}/{maxLevel}";
            }

            if (currentExpText != null)
            {
                currentExpText.text = quality < HeroQualityConfig.MAX_QUALITY
                    ? "<color=#FFB733>Đạt giới hạn (Cần tăng phẩm)</color>"
                    : "<color=#FFB733>Đã đạt cấp tối đa</color>";
            }

            if (expSlider != null)
            {
                expSlider.value = 1f;
            }

            if (confirmButton != null)
            {
                confirmButton.interactable = false;
            }

            if (confirmButtonText != null)
            {
                confirmButtonText.text = quality < HeroQualityConfig.MAX_QUALITY ? "CẦN TĂNG PHẨM" : "ĐÃ TỐI ĐA";
            }
            return;
        }

        if (totalSelectedCount > 0)
        {
            int totalExpGained = (exp1Selected * 200) + (exp2Selected * 2000) + (exp3Selected * 20000);

            if (levelText != null)
            {
                if (targetLevel > level)
                {
                    int levelsGained = targetLevel - level;
                    levelText.text = $"Lv.{level}/{maxLevel} <color=#4EFC85>(+{levelsGained})</color>";
                }
                else
                {
                    levelText.text = $"Lv.{level}/{maxLevel}";
                }
            }

            if (currentExpText != null)
            {
                if (targetLevel >= maxLevel)
                {
                    currentExpText.text = $"<color=#4EFC85>+{totalExpGained:N0} EXP</color>  <color=#FFB733>(Đạt giới hạn Lv.{maxLevel})</color>";
                }
                else
                {
                    currentExpText.text = $"<color=#4EFC85>+{totalExpGained:N0} EXP</color>  ({targetExp:N0}/{targetMaxExp:N0})";
                }
            }

            if (expSlider != null)
            {
                expSlider.value = targetLevel >= maxLevel
                    ? 1f
                    : Mathf.Clamp01((float)targetExp / Mathf.Max(1, targetMaxExp));
            }

            if (confirmButton != null)
            {
                confirmButton.interactable = true;
            }

            if (confirmButtonText != null)
            {
                confirmButtonText.text = $"NÂNG CẤP (+{totalExpGained:N0})";
            }
        }
        else
        {
            if (levelText != null)
            {
                levelText.text = $"Lv.{level}/{maxLevel}";
            }

            if (currentExpText != null)
            {
                currentExpText.text = $"{curExp:N0}/{maxExp:N0}";
            }

            if (expSlider != null)
            {
                expSlider.value = Mathf.Clamp01((float)curExp / maxExp);
            }

            if (confirmButton != null)
            {
                confirmButton.interactable = false;
            }

            if (confirmButtonText != null)
            {
                confirmButtonText.text = "XÁC NHẬN";
            }
        }
    }

    /// <summary>
    /// [Pure View Render] Hiển thị trạng thái Tab Phẩm chất do <see cref="HeroLevelUpController"/> truyền xuống.
    /// </summary>
    public void RenderQualityState(Sprite materialIcon, int ownedCores, int requiredCores, bool isMaxed)
    {
        ApplyPromoteMaterialSlotUI(
            qualityMaterialIconImage,
            qualityMaterialCountText,
            qualityConfirmButton,
            qualityConfirmButtonText,
            materialIcon,
            ownedCores,
            requiredCores,
            isMaxed,
            "THIẾU LÕI");
    }

    /// <summary>
    /// [Pure View Render] Hiển thị trạng thái Tab Cấp sao do <see cref="HeroLevelUpController"/> truyền xuống.
    /// </summary>
    public void RenderStarState(Sprite materialIcon, int ownedShards, int requiredShards, bool isMaxed)
    {
        ApplyPromoteMaterialSlotUI(
            starMaterialIconImage,
            starMaterialCountText,
            starConfirmButton,
            starConfirmButtonText,
            materialIcon,
            ownedShards,
            requiredShards,
            isMaxed,
            "THIẾU MẢNH");
    }

    /// <summary>
    /// [Pure View Render] Hiển thị danh sách Kỹ năng của Tướng do <see cref="HeroLevelUpController"/> truyền xuống.
    /// </summary>
    public void RenderSkillState(HeroSkillConfig skillConfig, HeroSkillConfigData remoteProfileInfo, bool resetScroll = false)
    {
        if (currentHeroData == null) return;

        if (skillSlots == null || skillSlots.Count == 0)
        {
            AutoFindSkillSubPanelReferences();
        }

        if (skillSlots != null && skillSlots.Count > 0)
        {
            if (skillSlots.Count > 0)
            {
                BindActiveSkillSlot(
                    skillSlots[0],
                    skillConfig != null ? skillConfig.NormalAttack : null,
                    GetRemoteSkillItemAt(remoteProfileInfo, 0),
                    "Đòn Đánh Thường");
            }

            if (skillSlots.Count > 1)
            {
                BindActiveSkillSlot(
                    skillSlots[1],
                    skillConfig != null ? skillConfig.ActiveSkill : null,
                    GetRemoteSkillItemAt(remoteProfileInfo, 1),
                    "Chiến Kỹ");
            }

            if (skillSlots.Count > 2)
            {
                BindActiveSkillSlot(
                    skillSlots[2],
                    skillConfig != null ? skillConfig.UltimateSkill : null,
                    GetRemoteSkillItemAt(remoteProfileInfo, 2),
                    "Tuyệt Kỹ");
            }

            if (skillSlots.Count > 3)
            {
                BindPassiveSkillSlot(
                    skillSlots[3],
                    skillConfig != null ? skillConfig.PassiveSkill : null,
                    GetRemoteSkillItemAt(remoteProfileInfo, 3),
                    "Nội Tại");
            }
        }

        if (resetScroll && skillScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            skillScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private static HeroSkillInfoItem GetRemoteSkillItemAt(HeroSkillConfigData remoteInfo, int slotIndex)
    {
        if (remoteInfo == null) return null;
        return remoteInfo.GetSkillForSlot(slotIndex);
    }

    private void BindActiveSkillSlot(HeroSkillSlotUI slot, SkillConfigEntry entry, HeroSkillInfoItem remoteItem, string defaultCategoryLabel)
    {
        if (slot == null) return;
        if (slot.root != null) slot.root.SetActive(true);

        if (entry == null && remoteItem == null)
        {
            if (slot.skillNameText != null) slot.skillNameText.text = defaultCategoryLabel;
            if (slot.skillTypeText != null) slot.skillTypeText.text = defaultCategoryLabel;
            if (slot.descriptionText != null) slot.descriptionText.text = "Chưa có dữ liệu kỹ năng.";
            if (slot.iconImage != null) slot.iconImage.enabled = false;
            return;
        }

        string displayName = (remoteItem != null && !string.IsNullOrWhiteSpace(remoteItem.name))
            ? remoteItem.name
            : (entry != null && !string.IsNullOrWhiteSpace(entry.skillName) && entry.skillName != "Tên Kỹ Năng"
                ? entry.skillName
                : defaultCategoryLabel);

        string typeLabel = (remoteItem != null && !string.IsNullOrWhiteSpace(remoteItem.type))
            ? remoteItem.type
            : (entry != null && !string.IsNullOrWhiteSpace(entry.skillType)
                ? entry.skillType
                : defaultCategoryLabel);

        string description = (remoteItem != null && !string.IsNullOrWhiteSpace(remoteItem.desc))
            ? remoteItem.desc
            : (entry != null && !string.IsNullOrWhiteSpace(entry.description) && entry.description != "Mô tả chiêu thức..."
                ? entry.description
                : BuildFallbackSkillDescription(entry, typeLabel));

        if (slot.skillNameText != null) slot.skillNameText.text = displayName;
        if (slot.skillTypeText != null) slot.skillTypeText.text = typeLabel;
        if (slot.descriptionText != null) slot.descriptionText.text = description;
        SetImageSprite(slot.iconImage, entry != null ? entry.icon : null);
    }

    private void BindPassiveSkillSlot(HeroSkillSlotUI slot, PassiveConfigEntry entry, HeroSkillInfoItem remoteItem, string defaultCategoryLabel)
    {
        if (slot == null) return;
        if (slot.root != null) slot.root.SetActive(true);

        if (entry == null && remoteItem == null)
        {
            if (slot.skillNameText != null) slot.skillNameText.text = defaultCategoryLabel;
            if (slot.skillTypeText != null) slot.skillTypeText.text = defaultCategoryLabel;
            if (slot.descriptionText != null) slot.descriptionText.text = "Chưa có dữ liệu nội tại.";
            if (slot.iconImage != null) slot.iconImage.enabled = false;
            return;
        }

        string displayName = (remoteItem != null && !string.IsNullOrWhiteSpace(remoteItem.name))
            ? remoteItem.name
            : (entry != null && !string.IsNullOrWhiteSpace(entry.passiveName) && entry.passiveName != "Tên Nội Tại"
                ? entry.passiveName
                : defaultCategoryLabel);

        string typeLabel = (remoteItem != null && !string.IsNullOrWhiteSpace(remoteItem.type))
            ? remoteItem.type
            : (entry != null && !string.IsNullOrWhiteSpace(entry.skillType)
                ? entry.skillType
                : defaultCategoryLabel);

        string description = (remoteItem != null && !string.IsNullOrWhiteSpace(remoteItem.desc))
            ? remoteItem.desc
            : (entry != null && !string.IsNullOrWhiteSpace(entry.description) && entry.description != "Mô tả nội tại..."
                ? entry.description
                : "Kích hoạt hiệu ứng nội tại đặc biệt khi tham chiến.");

        if (slot.skillNameText != null) slot.skillNameText.text = displayName;
        if (slot.skillTypeText != null) slot.skillTypeText.text = typeLabel;
        if (slot.descriptionText != null) slot.descriptionText.text = description;
        SetImageSprite(slot.iconImage, entry != null ? entry.icon : null);
    }

    private static string BuildFallbackSkillDescription(SkillConfigEntry entry, string categoryLabel)
    {
        if (entry == null) return "";
        if (entry.IsHealSkill)
        {
            int healPct = Mathf.RoundToInt(entry.healMultiplier * 100f);
            return $"{categoryLabel} hồi phục lượng Máu tương đương {healPct}% Tấn công.";
        }

        int totalPct = Mathf.RoundToInt(entry.TotalDamageMultiplier * 100f);
        int hitCount = entry.HitCount;
        TargetScope scope = (entry.hits != null && entry.hits.Count > 0) ? entry.hits[0].targetScope : TargetScope.SingleEnemy;
        string scopeText = GetTargetScopeDisplayText(scope);

        if (hitCount > 1)
        {
            return $"Tung liên hoàn {hitCount} đòn tấn công vào {scopeText}, gây tổng sát thương bằng {totalPct}% Tấn công.";
        }
        return $"Tấn công {scopeText}, gây sát thương bằng {totalPct}% Tấn công.";
    }

    private static string GetTargetScopeDisplayText(TargetScope scope)
    {
        switch (scope)
        {
            case TargetScope.SingleEnemy:     return "một mục tiêu kẻ địch";
            case TargetScope.EnemyRow:        return "toàn bộ kẻ địch cùng hàng ngang";
            case TargetScope.EnemyColumn:     return "toàn bộ kẻ địch cùng cột dọc";
            case TargetScope.FrontRowEnemies: return "kẻ địch ở hàng tiền đạo";
            case TargetScope.MidRowEnemies:   return "kẻ địch ở hàng giữa";
            case TargetScope.BackRowEnemies:  return "kẻ địch ở hàng hậu phương";
            case TargetScope.AdjacentEnemies: return "mục tiêu và kẻ địch lân cận";
            case TargetScope.CrossEnemies:    return "kẻ địch theo phạm vi chữ thập";
            case TargetScope.AllEnemies:      return "toàn bộ kẻ địch trên sân";
            case TargetScope.LowestHpEnemy:   return "kẻ địch có lượng máu thấp nhất";
            case TargetScope.RandomEnemy:     return "kẻ địch ngẫu nhiên";
            case TargetScope.Self:            return "bản thân";
            case TargetScope.SingleAlly:      return "một đồng đội";
            case TargetScope.LowestHpAlly:    return "đồng đội thấp máu nhất";
            case TargetScope.AllAllies:       return "toàn bộ đồng đội";
            case TargetScope.DiagonalEnemies: return "kẻ địch trên đường chéo";
            default:                          return "mục tiêu";
        }
    }

    /// <summary>
    /// [Pure View Render] Hiển thị văn bản hồ sơ & chỉ số chiến đấu của Tướng do <see cref="HeroLevelUpController"/> truyền xuống.
    /// </summary>
    public void RenderInformationState(string formattedInfoText, bool resetScroll = false)
    {
        if (currentHeroData == null) return;

        if (infoBodyText == null || infoContentContainer == null)
        {
            AutoFindInformationSubPanelReferences();
        }

        if (infoBodyText == null) return;

        infoBodyText.text = formattedInfoText ?? "";
        UpdateInformationContentSize();

        if (resetScroll && infoScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            infoScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private void UpdateInformationContentSize()
    {
        if (infoBodyText == null) return;

        RectTransform textRt = infoBodyText.rectTransform;
        textRt.anchorMin = new Vector2(0f, 1f);
        textRt.anchorMax = new Vector2(1f, 1f);
        textRt.pivot = new Vector2(0.5f, 1f);
        textRt.offsetMin = new Vector2(24f, textRt.offsetMin.y);
        textRt.offsetMax = new Vector2(-24f, textRt.offsetMax.y);
        textRt.anchoredPosition = new Vector2(0f, -12f);

        infoBodyText.textWrappingMode = TextWrappingModes.Normal;
        infoBodyText.overflowMode = TextOverflowModes.Overflow;
        infoBodyText.richText = true;
        infoBodyText.alignment = TextAlignmentOptions.TopLeft;

        Canvas.ForceUpdateCanvases();

        float availWidth = infoContentContainer != null ? infoContentContainer.rect.width - 48f : 0f;
        if (availWidth <= 10f && infoScrollRect != null && infoScrollRect.viewport != null)
        {
            availWidth = infoScrollRect.viewport.rect.width - 48f;
        }
        if (availWidth <= 10f) availWidth = 1043.8f;

        Vector2 pref = infoBodyText.GetPreferredValues(infoBodyText.text, availWidth, 0f);
        float neededTextHeight = Mathf.Max(200f, pref.y + 8f);
        textRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, neededTextHeight);

        if (infoContentContainer != null)
        {
            float viewportHeight = (infoScrollRect != null && infoScrollRect.viewport != null && infoScrollRect.viewport.rect.height > 10f)
                ? infoScrollRect.viewport.rect.height
                : 829.25f;
            float targetContentHeight = Mathf.Max(viewportHeight, neededTextHeight + 36f);
            infoContentContainer.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, targetContentHeight);
        }
    }

    private void ApplyPromoteMaterialSlotUI(
        Image iconImage,
        TextMeshProUGUI countText,
        Button confirmBtn,
        TextMeshProUGUI confirmBtnText,
        Sprite materialIcon,
        int owned,
        int required,
        bool isMaxed,
        string missingButtonLabel)
    {
        if (iconImage != null && materialIcon != null)
        {
            iconImage.sprite = materialIcon;
            iconImage.preserveAspect = true;
            iconImage.enabled = true;
        }

        if (isMaxed)
        {
            if (countText != null) countText.text = $"{owned} (MAX)";
            if (confirmBtn != null) confirmBtn.interactable = false;
            if (confirmBtnText != null) confirmBtnText.text = "ĐÃ TỐI ĐA";
            return;
        }

        bool hasEnough = owned >= required;
        string colorHex = hasEnough ? "#4EFC85" : "#FF5A5A";
        if (countText != null) countText.text = $"<color={colorHex}>{owned}/{required}</color>";
        if (confirmBtn != null) confirmBtn.interactable = !isUpgrading && hasEnough;
        if (confirmBtnText != null) confirmBtnText.text = hasEnough ? "XÁC NHẬN" : missingButtonLabel;
    }

    private void HandleConfirmQualityPromote()
    {
        if (isUpgrading || currentHeroData == null) return;
        isUpgrading = true;
        if (qualityConfirmButton != null) qualityConfirmButton.interactable = false;
        EnsureControllerAttached();
        OnConfirmQualityPromoteRequested?.Invoke(currentHeroData.HeroId);
    }

    private void HandleConfirmStarPromote()
    {
        if (isUpgrading || currentHeroData == null) return;
        isUpgrading = true;
        if (starConfirmButton != null) starConfirmButton.interactable = false;
        EnsureControllerAttached();
        OnConfirmStarPromoteRequested?.Invoke(currentHeroData.HeroId);
    }

    public void HandlePromoteComplete()
    {
        isUpgrading = false;
    }

    public void ApplyQualityPromoteSuccess(HeroQualityPromoteResult result)
    {
        isUpgrading = false;
        if (result == null) return;

        if (currentHeroData != null)
        {
            currentHeroData.Quality = result.NewQuality;
            if (currentHeroData.PlayerEntry != null)
            {
                currentHeroData.PlayerEntry.Quality = result.NewQuality;
            }
            ApplyQualityFrameColor(result.NewQuality);
            if (currentRosterView != null)
            {
                currentRosterView.DisplayHeroDetail(currentHeroData);
            }
        }

        ShowQualityPromoteSuccessPopup(result);
    }

    public void ApplyStarPromoteSuccess(HeroStarPromoteResult result)
    {
        isUpgrading = false;
        if (result == null) return;

        if (currentHeroData != null)
        {
            currentHeroData.Star = result.NewStar;
            if (currentHeroData.PlayerEntry != null)
            {
                currentHeroData.PlayerEntry.Star = result.NewStar;
            }
            if (currentRosterView != null)
            {
                currentRosterView.DisplayHeroDetail(currentHeroData);
            }
        }

        ShowStarPromoteSuccessPopup(result);
    }

    private void ShowQualityPromoteSuccessPopup(HeroQualityPromoteResult result)
    {
        if (result == null) return;
        OpenSuccessPopup(result.HeroId, avatar => levelUpSuccessView.ShowQualityPromote(result, avatar));
    }

    private void ShowStarPromoteSuccessPopup(HeroStarPromoteResult result)
    {
        if (result == null) return;
        OpenSuccessPopup(result.HeroId, avatar => levelUpSuccessView.ShowStarPromote(result, avatar));
    }

    private void ApplyQualityFrameColor(int quality)
    {
        if (panelFrameImage == null) return;
        float alpha = hasCachedPanelFrameAlpha ? panelFrameBaseAlpha : 0.98039216f;
        panelFrameImage.color = HeroQualityConfig.GetQualityColorWithAlpha(quality, alpha);
    }

    private void UpdateExpSlotDisplay(TextMeshProUGUI countText, int owned, int selected)
    {
        if (countText == null) return;
        if (selected > 0)
        {
            int remaining = Mathf.Max(0, owned - selected);
            countText.text = $"{remaining} <color=#4EFC85>(+{selected})</color>";
        }
        else
        {
            countText.text = owned.ToString();
        }
    }

    // ── BẢNG KẾT QUẢ THĂNG CẤP THÀNH CÔNG (PANEL LEVEL UP SUCCESS) ─────────────

    /// <summary>
    /// Hiển thị bảng PanelLevelUpSuccess với Avatar Tướng, Level cũ/mới và chỉ số ATK/DEF/HP.
    /// </summary>
    public void ShowLevelUpSuccessPopup(HeroLevelUpResult result)
    {
        if (result == null) return;
        if (showSuccessPopupOnlyOnLevelUp && !result.DidLevelUp) return;

        if (!OpenSuccessPopup(result.HeroId, avatar => levelUpSuccessView.Show(result, avatar)))
        {
            Debug.LogWarning("[HeroLevelUpView] Không tìm thấy PanelLevelUpSuccess trong PanelLevelUpHero.");
        }
        else
        {
            OnLevelUpSuccessPopupShown?.Invoke(result);
        }
    }

    private bool OpenSuccessPopup(string heroId, Action<Sprite> showViewAction)
    {
        EnsureSuccessPanelReady(hideOnInit: false);
        if (levelUpSuccessPopup == null) return false;

        Sprite heroAvatar = ResolveResultHeroAvatar(heroId);
        Transform punchTarget;

        if (levelUpSuccessView != null && showViewAction != null)
        {
            showViewAction(heroAvatar);
            punchTarget = levelUpSuccessView.CardContainer;
        }
        else
        {
            levelUpSuccessPopup.SetActive(true);
            punchTarget = levelUpSuccessPopup.transform.Find("Image")
                       ?? levelUpSuccessPopup.transform.Find("CardContainer")
                       ?? levelUpSuccessPopup.transform;
        }

        if (popupPunchCoroutine != null)
        {
            StopCoroutine(popupPunchCoroutine);
        }
        popupPunchCoroutine = StartCoroutine(PunchScale(punchTarget, 1.05f, 0.25f));
        return true;
    }

    public void CloseLevelUpSuccessPopup()
    {
        if (popupPunchCoroutine != null)
        {
            StopCoroutine(popupPunchCoroutine);
            popupPunchCoroutine = null;
        }

        if (levelUpSuccessView != null)
        {
            levelUpSuccessView.Hide();
            return;
        }

        if (levelUpSuccessPopup != null)
        {
            levelUpSuccessPopup.SetActive(false);
        }
    }

    /// <summary>
    /// Tìm kiếm và khởi tạo View điều khiển cho PanelLevelUpSuccess trong Scene.
    /// </summary>
    private void EnsureSuccessPanelReady(bool hideOnInit)
    {
        FindSuccessPanelReference();
        if (levelUpSuccessPopup == null) return;

        if (levelUpSuccessView == null && Application.isPlaying)
        {
            levelUpSuccessView = levelUpSuccessPopup.GetComponent<LevelUpSuccessView>()
                              ?? levelUpSuccessPopup.AddComponent<LevelUpSuccessView>();
        }

        if (levelUpSuccessView != null)
        {
            levelUpSuccessView.AutoFindReferences();
            levelUpSuccessView.BindButtons();
            levelUpSuccessView.OnConfirmClicked -= HandleSuccessPopupConfirm;
            levelUpSuccessView.OnConfirmClicked += HandleSuccessPopupConfirm;
        }

        if (hideOnInit)
        {
            CloseLevelUpSuccessPopup();
        }
    }

    private void FindSuccessPanelReference()
    {
        if (levelUpSuccessPopup == null)
        {
            var found = FindDeepChildRaw(transform, "PanelLevelUpSuccess")
                     ?? FindDeepChildRaw(transform, "LevelUpSuccessPopup");
            if (found != null)
            {
                levelUpSuccessPopup = found.gameObject;
            }
        }

        if (levelUpSuccessPopup != null && levelUpSuccessView == null)
        {
            levelUpSuccessView = levelUpSuccessPopup.GetComponent<LevelUpSuccessView>();
        }
    }

    private void HandleSuccessPopupConfirm()
    {
        CloseLevelUpSuccessPopup();
    }

    private Sprite ResolveResultHeroAvatar(string heroId)
    {
        if (currentHeroData != null)
        {
            if (currentHeroData.Avatar != null) return currentHeroData.Avatar;
            if (currentHeroData.ConfigStats != null)
            {
                return currentHeroData.ConfigStats.AvatarImage != null
                    ? currentHeroData.ConfigStats.AvatarImage
                    : currentHeroData.ConfigStats.Avatar;
            }
        }
        return null;
    }

    // ── TỰ ĐỘNG TÌM KIẾM THAM CHIẾU (AUTO FIND REFERENCES) ────────────────────

    /// <summary>
    /// Tự động tìm kiếm các component UI theo đúng cấu trúc Hierarchy của PanelLevelUpHero.
    /// </summary>
    public void AutoFindReferences()
    {
        if (panelRoot == null) panelRoot = gameObject;
        FindSuccessPanelReference();

        // 0. Tìm Khung nền chính (PanelLevelUpHero/Image) và 2 sub-panel Level / quality
        if (panelFrameImage == null)
        {
            var frameTrans = transform.Find("Image");
            if (frameTrans != null) panelFrameImage = frameTrans.GetComponent<Image>();
        }
        if (panelFrameImage != null && !hasCachedPanelFrameAlpha)
        {
            panelFrameBaseAlpha = panelFrameImage.color.a > 0.01f ? panelFrameImage.color.a : 0.98039216f;
            hasCachedPanelFrameAlpha = true;
        }

        Transform frameScope = panelFrameImage != null ? panelFrameImage.transform : transform;
        if (levelSubPanel == null)
        {
            var lvl = frameScope.Find("Level") ?? FindDeepChild(frameScope, "Level");
            if (lvl != null) levelSubPanel = lvl.gameObject;
        }
        if (qualitySubPanel == null)
        {
            var ql = frameScope.Find("quality") ?? FindDeepChild(frameScope, "quality");
            if (ql != null) qualitySubPanel = ql.gameObject;
        }
        if (starSubPanel == null)
        {
            var st = frameScope.Find("Star") ?? FindDeepChild(frameScope, "Star");
            if (st != null) starSubPanel = st.gameObject;
        }
        if (skillSubPanel == null)
        {
            var sk = frameScope.Find("Skill") ?? FindDeepChild(frameScope, "Skill");
            if (sk != null) skillSubPanel = sk.gameObject;
        }
        if (infoSubPanel == null)
        {
            var inf = frameScope.Find("Information") ?? FindDeepChild(frameScope, "Information");
            if (inf != null) infoSubPanel = inf.gameObject;
        }

        Transform levelScope = levelSubPanel != null ? levelSubPanel.transform : frameScope;

        // 1. Tìm nút Back
        if (backButton == null)
        {
            var b = transform.Find("Back");
            if (b != null) backButton = b.GetComponent<Button>();
            if (backButton == null)
            {
                var found = FindDeepChild(transform, "Back");
                if (found != null) backButton = found.GetComponent<Button>();
            }
        }

        // 2. Tìm HeroName Text (Tab Cấp độ)
        if (heroNameText == null)
        {
            var t = FindDeepChild(levelScope, "HeroName");
            if (t != null) heroNameText = t.GetComponent<TextMeshProUGUI>() ?? t.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        // 3. Tìm Role Text & Role Icon Image (Tab Cấp độ)
        var roleTransform = FindDeepChild(levelScope, "Role");
        if (roleTransform != null)
        {
            if (roleText == null)
            {
                var rText = roleTransform.Find("HeroName (1)") ?? roleTransform.Find("HeroName") ?? roleTransform.Find("Text (TMP)");
                if (rText != null) roleText = rText.GetComponent<TextMeshProUGUI>();
                if (roleText == null)
                {
                    var tmps = roleTransform.GetComponentsInChildren<TextMeshProUGUI>(true);
                    if (tmps.Length > 0) roleText = tmps[0];
                }
            }

            if (roleIconImage == null)
            {
                var rImg = roleTransform.Find("Image") ?? roleTransform.Find("Icon");
                if (rImg != null) roleIconImage = rImg.GetComponent<Image>();
                if (roleIconImage == null)
                {
                    var imgs = roleTransform.GetComponentsInChildren<Image>(true);
                    for (int i = 0; i < imgs.Length; i++)
                    {
                        if (imgs[i].transform != roleTransform)
                        {
                            roleIconImage = imgs[i];
                            break;
                        }
                    }
                }
            }
        }

        // 4. Tìm Level Text
        if (levelText == null)
        {
            var t = FindDeepChild(levelScope, "Level");
            if (t != null) levelText = t.GetComponent<TextMeshProUGUI>() ?? t.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        // 5. Tìm Quality Image (biểu tượng R/SR/SSR/UR)
        if (qualityImage == null)
        {
            var q = FindDeepChild(levelScope, "Quality");
            if (q != null) qualityImage = q.GetComponent<Image>();
        }

        // 6. Tìm Content Container trong ListCharacters/Scroll View/Viewport/Content
        if (contentContainer == null)
        {
            var listCharTrans = FindDeepChild(transform, "ListCharacters");
            if (listCharTrans != null)
            {
                var cTrans = listCharTrans.Find("Scroll View/Viewport/Content");
                if (cTrans != null) contentContainer = cTrans as RectTransform;
            }

            if (contentContainer == null)
            {
                var scroll = GetComponentInChildren<ScrollRect>(true);
                if (scroll != null && scroll.content != null) contentContainer = scroll.content;
            }
        }

        // 7. Tìm các nút Tab chức năng
        FindTabButtons();

        // 8. Tự động load Prefab CharacterSelect
        if (characterSelectPrefab == null)
        {
            characterSelectPrefab = Resources.Load<GameObject>("UI/CharacterSelect")
                                 ?? Resources.Load<GameObject>("CharacterSelect");
#if UNITY_EDITOR
            if (characterSelectPrefab == null)
            {
                characterSelectPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/CharacterSelect.prefab");
            }
#endif
        }

        // 9. Tìm thanh tiến trình EXP Slider & CurrentExp Text
        if (expSlider == null)
        {
            var sl = FindDeepChild(transform, "Slider");
            if (sl != null) expSlider = sl.GetComponent<Slider>();
        }

        if (currentExpText == null)
        {
            var ce = FindDeepChild(transform, "CurrentExp");
            if (ce != null) currentExpText = ce.GetComponent<TextMeshProUGUI>() ?? ce.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        // 10. Tìm các ô thẻ EXP (Exp1, Exp2, Exp3)
        AutoFindExpSlot("Exp1", ref exp1Button, ref exp1CountText);
        AutoFindExpSlot("Exp2", ref exp2Button, ref exp2CountText);
        AutoFindExpSlot("Exp3", ref exp3Button, ref exp3CountText);

        // 11. Tìm nút Xác nhận nâng cấp (Cofirm trong scene hoặc Confirm thuộc Level)
        if (confirmButton == null)
        {
            var cb = FindDeepChild(levelScope, "Cofirm") ?? FindDeepChild(levelScope, "Confirm") ?? FindDeepChild(levelScope, "ButtonConfirm");
            if (cb != null)
            {
                confirmButton = cb.GetComponent<Button>();
                if (confirmButtonText == null)
                {
                    confirmButtonText = cb.GetComponentInChildren<TextMeshProUGUI>(true);
                }
            }
        }

        // 12. Tìm các thành phần trong Sub-panel Phẩm chất (quality) & Cấp sao (Star)
        AutoFindPromoteSubPanelReferences(
            qualitySubPanel,
            ref qualityHeroNameText,
            ref qualityRoleText,
            ref qualityRoleIconImage,
            ref qualityRarityBadgeImage,
            ref qualityMaterialIconImage,
            ref qualityMaterialCountText,
            ref qualityConfirmButton,
            ref qualityConfirmButtonText);

        AutoFindPromoteSubPanelReferences(
            starSubPanel,
            ref starHeroNameText,
            ref starRoleText,
            ref starRoleIconImage,
            ref starRarityBadgeImage,
            ref starMaterialIconImage,
            ref starMaterialCountText,
            ref starConfirmButton,
            ref starConfirmButtonText);

        // 13. Tìm các thành phần trong Sub-panel Kỹ năng (Skill) & Thông tin (Information)
        AutoFindSkillSubPanelReferences();
        AutoFindInformationSubPanelReferences();

        // Dọn dẹp nút test runtime nếu còn sót lại từ trước
        var oldCheatBtn = FindDeepChild(transform, "BtnAddExpTest");
        if (oldCheatBtn != null)
        {
            Destroy(oldCheatBtn.gameObject);
        }
    }

    private void AutoFindPromoteSubPanelReferences(
        GameObject subPanel,
        ref TextMeshProUGUI heroNameTxt,
        ref TextMeshProUGUI roleTxt,
        ref Image roleImg,
        ref Image rarityImg,
        ref Image materialIconImg,
        ref TextMeshProUGUI materialCountTxt,
        ref Button confirmBtn,
        ref TextMeshProUGUI confirmBtnTxt)
    {
        if (subPanel == null) return;
        Transform scope = subPanel.transform;

        if (heroNameTxt == null)
        {
            var t = scope.Find("HeroName") ?? FindDeepChild(scope, "HeroName");
            if (t != null) heroNameTxt = t.GetComponent<TextMeshProUGUI>();
        }

        var roleTrans = scope.Find("Role") ?? FindDeepChild(scope, "Role");
        if (roleTrans != null)
        {
            if (roleTxt == null)
            {
                var rt = roleTrans.Find("HeroName (1)") ?? roleTrans.Find("HeroName") ?? roleTrans.Find("Text (TMP)");
                if (rt != null) roleTxt = rt.GetComponent<TextMeshProUGUI>();
            }
            if (roleImg == null)
            {
                var ri = roleTrans.Find("Image") ?? roleTrans.Find("Icon");
                if (ri != null) roleImg = ri.GetComponent<Image>();
            }
        }

        if (rarityImg == null)
        {
            var qb = scope.Find("Quality") ?? FindDeepChild(scope, "Quality");
            if (qb != null) rarityImg = qb.GetComponent<Image>();
        }

        if (confirmBtn == null)
        {
            var cb = scope.Find("Cofirm") ?? scope.Find("Confirm") ?? FindDeepChild(scope, "Cofirm") ?? FindDeepChild(scope, "Confirm");
            if (cb != null)
            {
                confirmBtn = cb.GetComponent<Button>();
                if (confirmBtnTxt == null)
                {
                    confirmBtnTxt = cb.GetComponentInChildren<TextMeshProUGUI>(true);
                }
            }
        }

        var slotTrans = scope.Find("Image");
        if (slotTrans != null)
        {
            if (materialIconImg == null)
            {
                var iconTrans = slotTrans.Find("Image");
                if (iconTrans != null) materialIconImg = iconTrans.GetComponent<Image>();
            }
            if (materialCountTxt == null)
            {
                materialCountTxt = slotTrans.GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }
    }

    private void AutoFindScrollSubPanelCommon(
        GameObject subPanel,
        ref TextMeshProUGUI heroNameTxt,
        ref TextMeshProUGUI roleTxt,
        ref Image roleImg,
        ref Image rarityImg,
        ref ScrollRect scrollRectRef,
        ref RectTransform contentRt)
    {
        if (subPanel == null) return;
        Transform scope = subPanel.transform;

        if (heroNameTxt == null)
        {
            var t = scope.Find("HeroName") ?? FindDeepChild(scope, "HeroName");
            if (t != null) heroNameTxt = t.GetComponent<TextMeshProUGUI>();
        }

        var roleTrans = scope.Find("Role") ?? FindDeepChild(scope, "Role");
        if (roleTrans != null)
        {
            if (roleTxt == null)
            {
                var rt = roleTrans.Find("HeroName (1)") ?? roleTrans.Find("HeroName") ?? roleTrans.Find("Text (TMP)");
                if (rt != null) roleTxt = rt.GetComponent<TextMeshProUGUI>();
            }
            if (roleImg == null)
            {
                var ri = roleTrans.Find("Image") ?? roleTrans.Find("Icon");
                if (ri != null) roleImg = ri.GetComponent<Image>();
            }
        }

        if (rarityImg == null)
        {
            var qb = scope.Find("Quality") ?? FindDeepChild(scope, "Quality");
            if (qb != null) rarityImg = qb.GetComponent<Image>();
        }

        if (scrollRectRef == null)
        {
            var srTrans = scope.Find("Scroll View") ?? FindDeepChild(scope, "Scroll View");
            if (srTrans != null) scrollRectRef = srTrans.GetComponent<ScrollRect>();
            if (scrollRectRef == null) scrollRectRef = scope.GetComponentInChildren<ScrollRect>(true);
        }

        if (contentRt == null)
        {
            var contentTrans = scope.Find("Scroll View/Viewport/Content");
            if (contentTrans != null)
            {
                contentRt = contentTrans as RectTransform;
            }
            else if (scrollRectRef != null && scrollRectRef.content != null)
            {
                contentRt = scrollRectRef.content;
            }
        }
    }

    private void AutoFindSkillSubPanelReferences()
    {
        if (skillSubPanel == null) return;
        AutoFindScrollSubPanelCommon(
            skillSubPanel,
            ref skillHeroNameText,
            ref skillRoleText,
            ref skillRoleIconImage,
            ref skillRarityBadgeImage,
            ref skillScrollRect,
            ref skillContentContainer);

        if (skillContentContainer != null)
        {
            bool needsRebuild = skillSlots == null || skillSlots.Count != skillContentContainer.childCount;
            if (!needsRebuild && skillSlots != null)
            {
                for (int i = 0; i < skillSlots.Count; i++)
                {
                    if (skillSlots[i] == null || skillSlots[i].root == null || skillSlots[i].skillNameText == null)
                    {
                        needsRebuild = true;
                        break;
                    }
                }
            }

            if (needsRebuild)
            {
                if (skillSlots == null) skillSlots = new List<HeroSkillSlotUI>();
                else skillSlots.Clear();

                for (int i = 0; i < skillContentContainer.childCount; i++)
                {
                    Transform itemTrans = skillContentContainer.GetChild(i);
                    if (itemTrans == null) continue;

                    var slot = new HeroSkillSlotUI
                    {
                        root = itemTrans.gameObject
                    };

                    // Tìm Icon Kỹ năng (SkillDetail/Image/Image)
                    Transform imgContainer = itemTrans.Find("Image");
                    if (imgContainer != null)
                    {
                        Transform innerImg = imgContainer.Find("Image") ?? imgContainer.Find("Icon");
                        if (innerImg != null)
                        {
                            slot.iconImage = innerImg.GetComponent<Image>();
                        }
                        if (slot.iconImage == null)
                        {
                            var childImgs = imgContainer.GetComponentsInChildren<Image>(true);
                            for (int c = 0; c < childImgs.Length; c++)
                            {
                                if (childImgs[c].transform != imgContainer)
                                {
                                    slot.iconImage = childImgs[c];
                                    break;
                                }
                            }
                        }
                    }

                    // Tìm Border
                    Transform borderTrans = itemTrans.Find("Border");
                    if (borderTrans != null)
                    {
                        slot.borderImage = borderTrans.GetComponent<Image>();
                    }

                    // Tìm 3 nhãn TMP:
                    // - "Text (TMP)"     : Tên kỹ năng
                    // - "Text (TMP) (2)" : Phân loại kỹ năng (Đánh thường / Chiến kỹ / Tuyệt kỹ / Nội tại)
                    // - "Text (TMP) (1)" : Mô tả chi tiết kỹ năng
                    Transform nameTrans = itemTrans.Find("Text (TMP)") ?? itemTrans.Find("SkillName");
                    if (nameTrans != null) slot.skillNameText = nameTrans.GetComponent<TextMeshProUGUI>();

                    Transform typeTrans = itemTrans.Find("Text (TMP) (2)") ?? itemTrans.Find("SkillType");
                    if (typeTrans != null) slot.skillTypeText = typeTrans.GetComponent<TextMeshProUGUI>();

                    Transform descTrans = itemTrans.Find("Text (TMP) (1)") ?? itemTrans.Find("Description");
                    if (descTrans != null) slot.descriptionText = descTrans.GetComponent<TextMeshProUGUI>();

                    skillSlots.Add(slot);
                }
            }
        }
    }

    private void AutoFindInformationSubPanelReferences()
    {
        if (infoSubPanel == null) return;
        AutoFindScrollSubPanelCommon(
            infoSubPanel,
            ref infoHeroNameText,
            ref infoRoleText,
            ref infoRoleIconImage,
            ref infoRarityBadgeImage,
            ref infoScrollRect,
            ref infoContentContainer);

        if (infoBodyText == null && infoContentContainer != null)
        {
            Transform txtTrans = infoContentContainer.Find("Text (TMP)") ?? infoContentContainer.Find("InfoText");
            infoBodyText = txtTrans != null
                ? txtTrans.GetComponent<TextMeshProUGUI>()
                : infoContentContainer.GetComponentInChildren<TextMeshProUGUI>(true);
        }
    }

    private void AutoFindExpSlot(string slotName, ref Button btn, ref TextMeshProUGUI countText)
    {
        var t = FindDeepChild(transform, slotName);
        if (t != null)
        {
            if (btn == null) btn = t.GetComponent<Button>();
            if (countText == null)
            {
                var tmps = t.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (tmps != null && tmps.Length > 0)
                {
                    countText = tmps[0];
                }
            }
        }
    }

    private void FindTabButtons()
    {
        var buttons = GetComponentsInChildren<Button>(true);
        foreach (var btn in buttons)
        {
            if (btn == backButton || btn == confirmButton) continue;
            if (levelUpSuccessPopup != null && btn.transform.IsChildOf(levelUpSuccessPopup.transform)) continue;

            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp == null) continue;

            string txt = tmp.text.Trim();
            if (txt.Contains("Cấp độ") && tabLevelButton == null) tabLevelButton = btn;
            else if (txt.Contains("Phẩm chất") && tabQualityButton == null) tabQualityButton = btn;
            else if (txt.Contains("Cấp sao") && tabStarButton == null) tabStarButton = btn;
            else if (txt.Contains("Kỹ năng") && tabSkillButton == null) tabSkillButton = btn;
            else if (txt.Contains("Thông tin") && tabInfoButton == null) tabInfoButton = btn;
        }
    }

    private Transform FindDeepChild(Transform parent, string childName)
    {
        return FindDeepChildInternal(parent, childName, ignoreSuccessPopup: true);
    }

    private Transform FindDeepChildRaw(Transform parent, string childName)
    {
        return FindDeepChildInternal(parent, childName, ignoreSuccessPopup: false);
    }

    private Transform FindDeepChildInternal(Transform parent, string childName, bool ignoreSuccessPopup)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (ignoreSuccessPopup &&
                (child.name.Equals("PanelLevelUpSuccess", StringComparison.OrdinalIgnoreCase) ||
                 child.name.Equals("LevelUpSuccessPopup", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (child.name.Equals(childName, StringComparison.OrdinalIgnoreCase)) return child;
            Transform found = FindDeepChildInternal(child, childName, ignoreSuccessPopup);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>
    /// Hiển thị chi tiết Tướng (Tên, Role, Level, Phẩm chất) lên PanelLevelUpHero.
    /// </summary>
    public void DisplayHeroDetail(HeroDisplayData data, HeroRosterView rosterView = null)
    {
        if (data == null) return;
        AutoFindReferences();
        StopLevelPulseImmediate();
        CloseLevelUpSuccessPopup();

        // Xóa lựa chọn thẻ cũ khi đổi Tướng
        pendingSelectedItems.Clear();

        if (levelText != null) levelText.text = data.FormattedLevel;

        Sprite rSprite = data.RoleSprite != null ? data.RoleSprite : (rosterView != null ? rosterView.GetRoleSprite(data.RoleType) : null);
        Sprite qSprite = data.RaritySprite != null ? data.RaritySprite : (rosterView != null ? rosterView.GetRaritySprite(data.Rarity) : null);

        ApplySubPanelHeroHeader(data.HeroName, data.Role, rSprite, qSprite, heroNameText, roleText, roleIconImage, qualityImage);
        ApplySubPanelHeroHeader(data.HeroName, data.Role, rSprite, qSprite, qualityHeroNameText, qualityRoleText, qualityRoleIconImage, qualityRarityBadgeImage);
        ApplySubPanelHeroHeader(data.HeroName, data.Role, rSprite, qSprite, starHeroNameText, starRoleText, starRoleIconImage, starRarityBadgeImage);
        ApplySubPanelHeroHeader(data.HeroName, data.Role, rSprite, qSprite, skillHeroNameText, skillRoleText, skillRoleIconImage, skillRarityBadgeImage);
        ApplySubPanelHeroHeader(data.HeroName, data.Role, rSprite, qSprite, infoHeroNameText, infoRoleText, infoRoleIconImage, infoRarityBadgeImage);

        currentHeroData = data;
        currentRosterView = rosterView;
        ApplyQualityFrameColor(data.Quality);
        RefreshAllUpgradeDisplays();
        BindButtons();

        Debug.Log($"[HeroLevelUpView] Đang hiển thị chi tiết Tướng: {data.HeroName} | {data.FormattedLevel} | Sao: {data.Star} | Phẩm: {data.QualityName} | {data.Role} | Độ hiếm: {data.Rarity}");
    }

    private static void ApplySubPanelHeroHeader(
        string heroName,
        string roleName,
        Sprite roleSprite,
        Sprite raritySprite,
        TextMeshProUGUI nameText,
        TextMeshProUGUI roleTxt,
        Image roleImg,
        Image rarityImg)
    {
        if (nameText != null) nameText.text = heroName;
        if (roleTxt != null) roleTxt.text = roleName;
        SetImageSprite(roleImg, roleSprite);
        SetImageSprite(rarityImg, raritySprite);
    }

    private static void SetImageSprite(Image img, Sprite sprite)
    {
        if (img == null) return;
        if (sprite != null)
        {
            img.sprite = sprite;
            img.preserveAspect = true;
            img.enabled = true;
        }
        else
        {
            img.enabled = false;
        }
    }

    /// <summary>
    /// Nạp danh sách các Tướng sở hữu vào Scroll View của PanelLevelUpHero bằng Prefab CharacterSelect.
    /// </summary>
    public List<CharacterSelectView> PopulateCharacters(List<HeroDisplayData> heroes, Action<HeroDisplayData> onSelect)
    {
        AutoFindReferences();

        if (contentContainer == null)
        {
            Debug.LogError("[HeroLevelUpView] Không tìm thấy contentContainer (ListCharacters/Scroll View/Viewport/Content)!");
            return spawnedItems;
        }

        if (characterSelectPrefab == null)
        {
            Debug.LogError("[HeroLevelUpView] Chưa gán characterSelectPrefab (Assets/Prefabs/UI/CharacterSelect.prefab)!");
            return spawnedItems;
        }

        var existingItems = new List<CharacterSelectView>();
        for (int i = 0; i < contentContainer.childCount; i++)
        {
            var child = contentContainer.GetChild(i);
            var itemView = child.GetComponent<CharacterSelectView>();
            if (itemView != null)
            {
                existingItems.Add(itemView);
            }
        }

        spawnedItems.Clear();

        for (int i = 0; i < heroes.Count; i++)
        {
            var heroData = heroes[i];
            if (heroData == null) continue;

            CharacterSelectView itemView = null;
            if (i < existingItems.Count)
            {
                itemView = existingItems[i];
            }
            else
            {
                GameObject newObj = Instantiate(characterSelectPrefab, contentContainer);
                newObj.transform.localScale = Vector3.one;
                itemView = newObj.GetComponent<CharacterSelectView>() ?? newObj.AddComponent<CharacterSelectView>();
            }

            if (itemView != null)
            {
                itemView.gameObject.SetActive(true);
                itemView.name = $"CharacterSelect_{heroData.HeroName}";
                itemView.Bind(heroData, h =>
                {
                    OnHeroSelected?.Invoke(h);
                    onSelect?.Invoke(h);
                });
                spawnedItems.Add(itemView);
            }
        }

        for (int i = heroes.Count; i < existingItems.Count; i++)
        {
            existingItems[i].gameObject.SetActive(false);
        }

        return spawnedItems;
    }

    /// <summary>
    /// Đánh dấu chọn viền vàng cho nhân vật hiện tại trong ScrollView.
    /// </summary>
    public void SetSelectedCharacter(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return;

        for (int i = 0; i < spawnedItems.Count; i++)
        {
            var item = spawnedItems[i];
            if (item != null && item.Data != null)
            {
                bool isThis = item.Data.HeroId.Equals(heroId, StringComparison.OrdinalIgnoreCase);
                item.SetSelected(isThis);
            }
        }
    }

    /// <summary>
    /// Điều khiển hiển thị PanelLevelUpHero.
    /// </summary>
    public void SetPanelVisible(bool visible)
    {
        if (PanelRoot != null)
        {
            PanelRoot.SetActive(visible);
        }
        else
        {
            gameObject.SetActive(visible);
        }

        if (visible)
        {
            activeTab = UpgradeTab.Level;
            ApplyActiveTabState();
        }
        else
        {
            isUpgrading = false;
            pendingSelectedItems.Clear();
            StopLevelPulseImmediate();
            CloseLevelUpSuccessPopup();
        }
    }

#if UNITY_EDITOR
    private void Reset()
    {
        AutoFindReferences();
    }

    private void OnValidate()
    {
        AutoFindReferences();
        if (characterSelectPrefab == null)
        {
            characterSelectPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/CharacterSelect.prefab");
        }
    }
#endif
}
