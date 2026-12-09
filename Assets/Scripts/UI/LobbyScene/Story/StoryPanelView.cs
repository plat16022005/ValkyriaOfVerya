using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Giao diện riêng của Bảng Chiến Dịch Cốt Truyện (<c>PanelStory</c>) theo chuẩn MVC 5 lớp.
/// <para>
/// Trách nhiệm thuần View (gắn trực tiếp trên <c>PanelStory</c>):
/// - Quản lý hiển thị bản đồ Chương (<c>Chapter1</c>), các nút ải (<c>1-1</c> đến <c>1-5</c>), icon ổ khóa và 3 ngôi sao trên mỗi ải.
/// - Quản lý khung chi tiết ải bên phải (<c>Target</c>, <c>Conditional</c>, <c>Reward</c>, <c>Require</c>, nút <c>VÀO ẢI</c>).
/// - Quản lý thanh tiến trình sao Chương (<c>Slider</c>) và danh sách Rương mốc sao (<c>RewardChest</c>) tự do theo <see cref="CampaignChapterSO"/>.
/// - Quản lý 3 nút chuẩn bị nhanh (<c>Valkyria</c>, <c>Trang bị</c>, <c>Đội hình</c>) và nút <c>Quay lại</c>.
/// </para>
/// </summary>
public class StoryPanelView : MonoBehaviour
{
    [Header("── 1. Header & Bản Đồ Chương (PanelStory) ────")]
    [Tooltip("Nút Quay lại ở góc trên trái PanelStory (quay về bảng chọn chế độ PanelSelectBattle)")]
    [SerializeField] private Button backButton;

    [Tooltip("Gốc chứa bản đồ Chương hiện tại (Chapter1 prefab instance)")]
    [SerializeField] private Transform currentChapterMapRoot;

    [Tooltip("Nhãn mã Chương trong ChapterDetail (VD: Chương 1)")]
    [SerializeField] private TextMeshProUGUI chapterCodeText;

    [Tooltip("Nhãn tên Chương trong ChapterDetail (VD: Lục địa Veyra)")]
    [SerializeField] private TextMeshProUGUI chapterTitleText;

    [Tooltip("Nhãn mô tả cốt truyện Chương trong ChapterDetail")]
    [SerializeField] private TextMeshProUGUI chapterDescriptionText;

    [Header("── 2. Khung Chi Tiết Ải Bên Phải (Stage Detail) ─")]
    [Tooltip("Khung thông tin chi tiết ải bên phải (Image 183877126)")]
    [SerializeField] private GameObject stageDetailRoot;

    [Tooltip("Text hiển thị mã ải đang chọn (VD: 1-1)")]
    [SerializeField] private TextMeshProUGUI selectedStageCodeText;

    [Tooltip("Text hiển thị nội dung Mục tiêu (Target)")]
    [SerializeField] private TextMeshProUGUI targetObjectiveText;

    [Tooltip("3 dòng Text hiển thị 3 Điều kiện đạt Sao (Conditional)")]
    [SerializeField] private List<TextMeshProUGUI> conditionTexts = new List<TextMeshProUGUI>();

    [Tooltip("3 Icon ngôi sao tương ứng với 3 Điều kiện đạt Sao")]
    [SerializeField] private List<Image> conditionStarImages = new List<Image>();

    [Tooltip("Transform Content của Scroll View Quà tặng vượt ải")]
    [SerializeField] private Transform stageRewardContent;

    [Tooltip("Prefab mẫu ô quà tặng vượt ải (RewardStory.prefab)")]
    [SerializeField] private GameObject rewardStoryTemplate;

    [Tooltip("Text hiển thị Lực chiến đề cử (Require)")]
    [SerializeField] private TextMeshProUGUI recommendedPowerText;

    [Tooltip("Nút VÀO ẢI")]
    [SerializeField] private Button enterStageButton;

    [Tooltip("Nhãn chữ trên nút VÀO ẢI")]
    [SerializeField] private TextMeshProUGUI enterStageButtonLabel;

    [Header("── 3. Thanh Tiến Trình Sao & Rương Mốc Sao ──")]
    [Tooltip("Khung thanh tiến trình sao dưới đáy (Reward 2021645187)")]
    [SerializeField] private GameObject bottomRewardBarRoot;

    [Tooltip("Slider tiến trình sao Chương")]
    [SerializeField] private Slider chapterStarSlider;

    [Tooltip("Container chứa các Rương mốc sao (RewardContent 90796290)")]
    [SerializeField] private Transform chestMilestoneContainer;

    [Tooltip("Prefab mẫu Rương mốc sao (RewardChest.prefab)")]
    [SerializeField] private GameObject rewardChestTemplate;

    [Tooltip("Text hiển thị tổng số sao hiện tại của Chương")]
    [SerializeField] private TextMeshProUGUI chapterStarCountText;

    [Header("── 4. Cụm Nút Chuẩn Bị Nhanh (ButtonGroup) ──")]
    [Tooltip("Nút mở nhanh Panel Tướng (Valkyria)")]
    [SerializeField] private Button quickHeroButton;

    [Tooltip("Nút mở nhanh Panel Trang bị (Gear)")]
    [SerializeField] private Button quickEquipmentButton;

    [Tooltip("Nút mở nhanh Panel Túi đồ (Inventory)")]
    [SerializeField] private Button quickInventoryButton;

    [Tooltip("Nút mở nhanh màn Xếp đội hình 3x3 (Infor / Đội hình)")]
    [SerializeField] private Button quickFormationButton;

    private class StageNodeRefs
    {
        public GameObject Root;
        public Button Button;
        public TextMeshProUGUI StageCodeLabel;
        public readonly List<Image> StarImages = new List<Image>();
        public GameObject LockIconObject;
        public Image SelectionFrame;
    }

    private readonly List<StageNodeRefs> stageNodes = new List<StageNodeRefs>();
    private readonly List<GameObject> spawnedStageRewardSlots = new List<GameObject>();
    private readonly List<GameObject> chestSlotObjects = new List<GameObject>();
    private int activeOpenChestPopupIndex = -1;

    private static readonly Color StarEarnedColor = new Color(1f, 0.90f, 0.20f, 1f);
    private static readonly Color StarUnearnedColor = new Color(0.45f, 0.43f, 0.52f, 0.55f);
    private static readonly Color DarkDetailBodyColor = new Color(0.16f, 0.11f, 0.26f, 1f);
    private static readonly Color ConditionMetTextColor = new Color(0.08f, 0.45f, 0.18f, 1f);
    private static readonly Color ConditionUnmetTextColor = new Color(0.22f, 0.17f, 0.32f, 0.95f);
    private static readonly Color PowerSufficientColor = new Color(1f, 1f, 1f, 1f);
    private static readonly Color PowerInsufficientColor = new Color(1f, 0.35f, 0.32f, 1f);
    private static readonly Color ChestLockedColor = new Color(0.72f, 0.72f, 0.72f, 0.92f);
    private static readonly Color ChestReadyColor = new Color(1f, 1f, 1f, 1f);
    private static readonly Color ChestClaimedColor = new Color(0.45f, 0.45f, 0.45f, 0.65f);

    // ── Events phát lên StoryPanelController ─────────────────────────────────
    public event Action<int> OnStageNodeSelected;
    public event Action OnEnterStageClicked;
    public event Action<int> OnChestMilestoneClicked;
    public event Action OnBackClicked;
    public event Action OnQuickHeroClicked;
    public event Action OnQuickEquipmentClicked;
    public event Action OnQuickInventoryClicked;
    public event Action OnQuickFormationClicked;

    public Button EnterStageButton => enterStageButton;
    public Button QuickHeroButton => quickHeroButton;
    public Button QuickEquipmentButton => quickEquipmentButton;
    public Button QuickInventoryButton => quickInventoryButton;
    public Button QuickFormationButton => quickFormationButton;

    private void Awake()
    {
        AutoFindReferences();
        BindUIEvents();
    }

    public void AutoFindReferences()
    {
        // Hỗ trợ cả trường hợp gắn trực tiếp trên PanelStory hoặc tìm con PanelStory
        Transform storyRoot = gameObject.name.Equals("PanelStory", StringComparison.OrdinalIgnoreCase)
            ? transform
            : (transform.Find("PanelStory") ?? transform);

        if (backButton == null)
        {
            Transform headerTr = storyRoot.Find("Image");
            if (headerTr != null)
            {
                backButton = headerTr.GetComponentInChildren<Button>(true);
            }
        }

        if (currentChapterMapRoot == null)
        {
            for (int i = 0; i < storyRoot.childCount; i++)
            {
                Transform child = storyRoot.GetChild(i);
                if (child != null && child.name.StartsWith("Chapter", StringComparison.OrdinalIgnoreCase))
                {
                    currentChapterMapRoot = child;
                    break;
                }
            }
        }

        CacheChapterMapNodes();

        if (stageDetailRoot == null)
        {
            for (int i = 0; i < storyRoot.childCount; i++)
            {
                Transform child = storyRoot.GetChild(i);
                if (child != null && child.Find("Target") != null)
                {
                    stageDetailRoot = child.gameObject;
                    break;
                }
            }
        }

        if (stageDetailRoot != null)
        {
            Transform sd = stageDetailRoot.transform;

            if (selectedStageCodeText == null)
            {
                Transform headerBox = sd.Find("Image");
                if (headerBox != null)
                {
                    selectedStageCodeText = headerBox.GetComponentInChildren<TextMeshProUGUI>(true);
                }
            }

            if (targetObjectiveText == null)
            {
                Transform targetTr = sd.Find("Target");
                if (targetTr != null)
                {
                    var tmps = targetTr.GetComponentsInChildren<TextMeshProUGUI>(true);
                    if (tmps.Length >= 2) targetObjectiveText = tmps[1];
                    else if (tmps.Length == 1) targetObjectiveText = tmps[0];
                }
            }

            if (conditionTexts.Count == 0 || conditionStarImages.Count == 0)
            {
                conditionTexts.Clear();
                conditionStarImages.Clear();
                Transform condTr = sd.Find("Conditional/RawImage") ?? sd.Find("Conditional");
                if (condTr != null)
                {
                    for (int i = 0; i < condTr.childCount; i++)
                    {
                        Transform row = condTr.GetChild(i);
                        if (row == null) continue;
                        var rowImg = row.GetComponent<Image>();
                        var rowTmp = row.GetComponentInChildren<TextMeshProUGUI>(true);
                        if (rowImg != null && rowTmp != null)
                        {
                            conditionStarImages.Add(rowImg);
                            conditionTexts.Add(rowTmp);
                        }
                    }
                }
            }

            if (stageRewardContent == null)
            {
                Transform rewTr = sd.Find("Reward");
                if (rewTr != null)
                {
                    var sr = rewTr.GetComponentInChildren<ScrollRect>(true);
                    if (sr != null && sr.content != null)
                    {
                        stageRewardContent = sr.content;
                    }
                }
            }

            if (stageRewardContent != null && rewardStoryTemplate == null && stageRewardContent.childCount > 0)
            {
                rewardStoryTemplate = stageRewardContent.GetChild(0).gameObject;
            }

            if (recommendedPowerText == null)
            {
                Transform reqTr = sd.Find("Require");
                if (reqTr != null)
                {
                    var tmps = reqTr.GetComponentsInChildren<TextMeshProUGUI>(true);
                    if (tmps.Length >= 2) recommendedPowerText = tmps[1];
                    else if (tmps.Length == 1) recommendedPowerText = tmps[0];
                }
            }

            if (enterStageButton == null)
            {
                Transform enterBtnTr = sd.Find("Button");
                if (enterBtnTr != null)
                {
                    enterStageButton = enterBtnTr.GetComponent<Button>();
                }
            }

            if (enterStageButton != null && enterStageButtonLabel == null)
            {
                enterStageButtonLabel = enterStageButton.GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }

        if (bottomRewardBarRoot == null)
        {
            Transform rewBarTr = storyRoot.Find("Reward")
                              ?? (storyRoot.parent != null ? storyRoot.parent.Find("Reward") : null);
            if (rewBarTr != null) bottomRewardBarRoot = rewBarTr.gameObject;
        }

        if (bottomRewardBarRoot != null)
        {
            if (chapterStarSlider == null)
            {
                chapterStarSlider = bottomRewardBarRoot.GetComponentInChildren<Slider>(true);
            }

            if (chapterStarSlider != null)
            {
                chapterStarSlider.interactable = false;
                if (chestMilestoneContainer == null)
                {
                    Transform rc = chapterStarSlider.transform.Find("RewardContent");
                    if (rc != null) chestMilestoneContainer = rc;
                }
            }

            if (chestMilestoneContainer != null && rewardChestTemplate == null && chestMilestoneContainer.childCount > 0)
            {
                rewardChestTemplate = chestMilestoneContainer.GetChild(0).gameObject;
            }

            if (chapterStarCountText == null)
            {
                Transform starBadgeTr = bottomRewardBarRoot.transform.Find("Image");
                if (starBadgeTr != null)
                {
                    chapterStarCountText = starBadgeTr.GetComponentInChildren<TextMeshProUGUI>(true);
                }
            }
        }

        Transform btnGroupTr = storyRoot.Find("ButtonGroup")
                            ?? (storyRoot.parent != null ? storyRoot.parent.Find("ButtonGroup") : null);
        if (btnGroupTr != null)
        {
            if (quickHeroButton == null)
            {
                Transform vTr = btnGroupTr.Find("Valkyria");
                if (vTr != null) quickHeroButton = vTr.GetComponent<Button>();
            }
            if (quickEquipmentButton == null)
            {
                Transform gTr = btnGroupTr.Find("Gear");
                if (gTr != null) quickEquipmentButton = gTr.GetComponent<Button>();
            }
            if (quickInventoryButton == null)
            {
                Transform invTr = btnGroupTr.Find("Inventory")
                               ?? btnGroupTr.Find("InventoryButton")
                               ?? btnGroupTr.Find("Bag");
                if (invTr != null) quickInventoryButton = invTr.GetComponent<Button>();
            }
            if (quickFormationButton == null)
            {
                Transform iTr = btnGroupTr.Find("Infor");
                if (iTr != null) quickFormationButton = iTr.GetComponent<Button>();
            }
        }
    }

    private void CacheChapterMapNodes()
    {
        stageNodes.Clear();
        if (currentChapterMapRoot == null) return;

        for (int i = 0; i < currentChapterMapRoot.childCount; i++)
        {
            Transform child = currentChapterMapRoot.GetChild(i);
            if (child == null) continue;

            if (child.name.StartsWith("Level", StringComparison.OrdinalIgnoreCase))
            {
                var btn = child.GetComponent<Button>();
                if (btn == null) continue;

                var node = new StageNodeRefs
                {
                    Root = child.gameObject,
                    Button = btn
                };

                for (int c = 0; c < child.childCount; c++)
                {
                    Transform sub = child.GetChild(c);
                    if (sub == null) continue;

                    var directTmp = sub.GetComponent<TextMeshProUGUI>();
                    if (directTmp != null && string.Equals(directTmp.text?.Trim(), "Button", StringComparison.OrdinalIgnoreCase))
                    {
                        directTmp.text = "";
                        sub.gameObject.SetActive(false);
                        continue;
                    }

                    Transform starContentTr = sub.Find("StarContent");
                    if (starContentTr != null)
                    {
                        for (int s = 0; s < starContentTr.childCount; s++)
                        {
                            var starImg = starContentTr.GetChild(s).GetComponent<Image>();
                            if (starImg != null) node.StarImages.Add(starImg);
                        }

                        var tmps = sub.GetComponentsInChildren<TextMeshProUGUI>(true);
                        for (int t = 0; t < tmps.Length; t++)
                        {
                            if (tmps[t] != null && tmps[t].transform.parent == sub)
                            {
                                node.StageCodeLabel = tmps[t];
                                break;
                            }
                        }
                    }
                    else if (sub.childCount >= 2 && node.LockIconObject == null)
                    {
                        Transform lockTr = sub.GetChild(sub.childCount - 1);
                        if (lockTr != null)
                        {
                            node.LockIconObject = lockTr.gameObject;
                        }
                    }
                    else if (sub.childCount == 0)
                    {
                        var frameImg = sub.GetComponent<Image>();
                        if (frameImg != null)
                        {
                            node.SelectionFrame = frameImg;
                        }
                    }
                }

                stageNodes.Add(node);
            }
            else if (child.name.Equals("ChapterDetail", StringComparison.OrdinalIgnoreCase))
            {
                var detailTexts = child.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (detailTexts.Length >= 1 && chapterTitleText == null) chapterTitleText = detailTexts[0];
                if (detailTexts.Length >= 2 && chapterCodeText == null) chapterCodeText = detailTexts[1];
                if (detailTexts.Length >= 3 && chapterDescriptionText == null) chapterDescriptionText = detailTexts[2];
            }
        }
    }

    public void BindUIEvents()
    {
        for (int i = 0; i < stageNodes.Count; i++)
        {
            int stageIndex = i;
            var node = stageNodes[i];
            if (node?.Button == null) continue;
            node.Button.onClick.RemoveAllListeners();
            node.Button.onClick.AddListener(() => OnStageNodeSelected?.Invoke(stageIndex));
        }

        if (enterStageButton != null)
        {
            enterStageButton.onClick.RemoveListener(HandleEnterStageButtonClicked);
            enterStageButton.onClick.AddListener(HandleEnterStageButtonClicked);
        }

        if (backButton != null)
        {
            backButton.onClick.RemoveListener(HandleBackButtonClicked);
            backButton.onClick.AddListener(HandleBackButtonClicked);
        }

        if (quickHeroButton != null)
        {
            quickHeroButton.onClick.RemoveListener(HandleQuickHeroButtonClicked);
            quickHeroButton.onClick.AddListener(HandleQuickHeroButtonClicked);
        }

        if (quickEquipmentButton != null)
        {
            quickEquipmentButton.onClick.RemoveListener(HandleQuickEquipmentButtonClicked);
            quickEquipmentButton.onClick.AddListener(HandleQuickEquipmentButtonClicked);
        }

        if (quickInventoryButton != null)
        {
            quickInventoryButton.onClick.RemoveListener(HandleQuickInventoryButtonClicked);
            quickInventoryButton.onClick.AddListener(HandleQuickInventoryButtonClicked);
        }

        if (quickFormationButton != null)
        {
            quickFormationButton.onClick.RemoveListener(HandleQuickFormationButtonClicked);
            quickFormationButton.onClick.AddListener(HandleQuickFormationButtonClicked);
        }
    }

    private void HandleEnterStageButtonClicked() => OnEnterStageClicked?.Invoke();
    private void HandleBackButtonClicked() => OnBackClicked?.Invoke();
    private void HandleQuickHeroButtonClicked() => OnQuickHeroClicked?.Invoke();
    private void HandleQuickEquipmentButtonClicked() => OnQuickEquipmentClicked?.Invoke();
    private void HandleQuickInventoryButtonClicked() => OnQuickInventoryClicked?.Invoke();
    private void HandleQuickFormationButtonClicked() => OnQuickFormationClicked?.Invoke();

    // ── Pure View Render Methods (Được gọi từ StoryPanelController) ──────────

    public void RenderChapterHeader(CampaignChapterSO chapter)
    {
        if (chapter == null) return;
        if (chapterCodeText != null) chapterCodeText.text = chapter.ChapterLabel;
        if (chapterTitleText != null) chapterTitleText.text = chapter.ChapterTitle;
        if (chapterDescriptionText != null) chapterDescriptionText.text = chapter.ChapterDescription;
    }

    public void RenderStageNodes(
        IReadOnlyList<CampaignStageConfig> stages,
        int selectedStageIndex,
        Func<string, bool> isStageUnlockedFunc,
        Func<string, int> getStageStarsFunc)
    {
        if (stageNodes.Count == 0)
        {
            CacheChapterMapNodes();
            BindUIEvents();
        }

        int stageCount = stages != null ? stages.Count : 0;
        for (int i = 0; i < stageNodes.Count; i++)
        {
            var node = stageNodes[i];
            if (node == null || node.Root == null) continue;

            if (i >= stageCount || stages[i] == null)
            {
                node.Root.SetActive(false);
                continue;
            }

            node.Root.SetActive(true);
            var st = stages[i];
            bool unlocked = isStageUnlockedFunc == null || isStageUnlockedFunc(st.stageId);
            int stars = getStageStarsFunc != null ? Mathf.Clamp(getStageStarsFunc(st.stageId), 0, 3) : 0;
            bool isSelected = (i == selectedStageIndex);

            if (node.StageCodeLabel != null)
            {
                node.StageCodeLabel.text = st.stageId;
            }

            if (node.Button != null)
            {
                node.Button.interactable = true;
            }

            if (node.LockIconObject != null)
            {
                node.LockIconObject.SetActive(!unlocked);
            }

            for (int s = 0; s < node.StarImages.Count; s++)
            {
                var starImg = node.StarImages[s];
                if (starImg == null) continue;
                starImg.gameObject.SetActive(unlocked);
                starImg.color = (s < stars) ? StarEarnedColor : StarUnearnedColor;
            }

            if (node.SelectionFrame != null)
            {
                node.SelectionFrame.gameObject.SetActive(true);
                node.SelectionFrame.color = isSelected
                    ? new Color(1f, 0.90f, 0.25f, 1f)
                    : new Color(1f, 1f, 1f, unlocked ? 0.85f : 0.45f);
            }
        }
    }

    public void RenderStageDetail(
        CampaignStageConfig stage,
        bool isUnlocked,
        int earnedStars,
        long currentTeamCombatPower,
        IReadOnlyList<CampaignRewardDisplayItem> rewardItems,
        bool isBusy)
    {
        if (stage == null) return;

        if (selectedStageCodeText != null)
        {
            selectedStageCodeText.text = stage.stageId;
        }

        if (targetObjectiveText != null)
        {
            targetObjectiveText.enableAutoSizing = true;
            targetObjectiveText.fontSizeMin = 20f;
            targetObjectiveText.fontSizeMax = 36f;
            targetObjectiveText.color = DarkDetailBodyColor;
            targetObjectiveText.text = string.IsNullOrWhiteSpace(stage.targetObjective)
                ? "Tiêu diệt toàn bộ kẻ địch"
                : stage.targetObjective;
        }

        var conditions = stage.GetValidatedStarConditions();
        for (int i = 0; i < conditionTexts.Count; i++)
        {
            bool starAchieved = earnedStars > i;
            if (conditionTexts[i] != null)
            {
                conditionTexts[i].enableAutoSizing = true;
                conditionTexts[i].fontSizeMin = 18f;
                conditionTexts[i].fontSizeMax = 32f;
                conditionTexts[i].text = i < conditions.Count && conditions[i] != null
                    ? conditions[i].GetDescription()
                    : "Hoàn thành điều kiện ải";
                conditionTexts[i].color = starAchieved ? ConditionMetTextColor : ConditionUnmetTextColor;
            }

            if (i < conditionStarImages.Count && conditionStarImages[i] != null)
            {
                conditionStarImages[i].color = starAchieved ? StarEarnedColor : StarUnearnedColor;
            }
        }

        if (recommendedPowerText != null)
        {
            recommendedPowerText.text = PlayerWalletDocument.FormatCurrency(stage.recommendedPower);
            recommendedPowerText.color = (currentTeamCombatPower >= stage.recommendedPower)
                ? PowerSufficientColor
                : PowerInsufficientColor;
        }

        if (enterStageButton != null)
        {
            enterStageButton.interactable = isUnlocked && !isBusy;
        }

        RenderStageRewardList(rewardItems);
    }

    private void RenderStageRewardList(IReadOnlyList<CampaignRewardDisplayItem> rewardItems)
    {
        if (stageRewardContent == null) return;

        if (spawnedStageRewardSlots.Count == 0)
        {
            for (int i = 0; i < stageRewardContent.childCount; i++)
            {
                var childGo = stageRewardContent.GetChild(i).gameObject;
                if (childGo != null)
                {
                    spawnedStageRewardSlots.Add(childGo);
                }
            }
        }

        int count = rewardItems != null ? rewardItems.Count : 0;
        while (spawnedStageRewardSlots.Count < count && rewardStoryTemplate != null)
        {
            var clone = Instantiate(rewardStoryTemplate, stageRewardContent);
            clone.name = $"RewardStory_{spawnedStageRewardSlots.Count + 1}";
            spawnedStageRewardSlots.Add(clone);
        }

        for (int i = 0; i < spawnedStageRewardSlots.Count; i++)
        {
            var slotGo = spawnedStageRewardSlots[i];
            if (slotGo == null) continue;

            if (i >= count || rewardItems[i] == null)
            {
                slotGo.SetActive(false);
                continue;
            }

            slotGo.SetActive(true);
            var data = rewardItems[i];

            Transform iconTr = slotGo.transform.childCount > 0 ? slotGo.transform.GetChild(0) : null;
            Image iconImg = iconTr != null ? iconTr.GetComponent<Image>() : null;
            if (iconImg != null && data.Icon != null)
            {
                iconImg.sprite = data.Icon;
                iconImg.preserveAspect = true;
            }

            var qtyTmp = slotGo.GetComponentInChildren<TextMeshProUGUI>(true);
            if (qtyTmp != null)
            {
                qtyTmp.text = PlayerWalletDocument.FormatCurrency(data.Quantity);
                qtyTmp.color = data.AlreadyClaimedFirstClear
                    ? new Color(0.75f, 0.75f, 0.75f, 1f)
                    : Color.white;
            }

            if (iconImg != null)
            {
                iconImg.color = data.AlreadyClaimedFirstClear
                    ? new Color(0.55f, 0.55f, 0.55f, 0.75f)
                    : Color.white;
            }
        }
    }

    public void RenderChapterStarProgressAndChests(
        int chapterEarnedStars,
        int chapterMaxStars,
        float normalizedSliderValue,
        IReadOnlyList<CampaignChestDisplayItem> chestItems)
    {
        if (chapterStarCountText != null)
        {
            chapterStarCountText.text = chapterEarnedStars.ToString();
        }

        if (chapterStarSlider != null)
        {
            chapterStarSlider.minValue = 0f;
            chapterStarSlider.maxValue = 1f;
            chapterStarSlider.value = Mathf.Clamp01(normalizedSliderValue);
        }

        if (chestMilestoneContainer == null) return;

        if (chestSlotObjects.Count == 0)
        {
            for (int i = 0; i < chestMilestoneContainer.childCount; i++)
            {
                var childGo = chestMilestoneContainer.GetChild(i).gameObject;
                if (childGo != null)
                {
                    chestSlotObjects.Add(childGo);
                }
            }
        }

        int chestCount = chestItems != null ? chestItems.Count : 0;
        while (chestSlotObjects.Count < chestCount && rewardChestTemplate != null)
        {
            var clone = Instantiate(rewardChestTemplate, chestMilestoneContainer);
            clone.name = $"RewardChest_{chestSlotObjects.Count + 1}";
            chestSlotObjects.Add(clone);
        }

        for (int i = 0; i < chestSlotObjects.Count; i++)
        {
            var chestGo = chestSlotObjects[i];
            if (chestGo == null) continue;

            if (i >= chestCount || chestItems[i] == null)
            {
                chestGo.SetActive(false);
                continue;
            }

            chestGo.SetActive(true);
            var item = chestItems[i];
            int capturedIndex = i;

            // 1. Nhãn số sao yêu cầu dưới đáy rương (cạnh icon ngôi sao nhỏ)
            Transform reqStarTr = chestGo.transform.Find("Text (TMP)");
            TextMeshProUGUI reqStarTmp = reqStarTr != null
                ? reqStarTr.GetComponent<TextMeshProUGUI>()
                : null;
            if (reqStarTmp != null)
            {
                reqStarTmp.enableAutoSizing = true;
                reqStarTmp.fontSizeMin = 16f;
                reqStarTmp.fontSizeMax = 36f;
                reqStarTmp.text = item.RequiredStars.ToString();
                reqStarTmp.color = item.IsClaimed
                    ? new Color(0.68f, 0.68f, 0.68f, 1f)
                    : (item.IsUnlocked ? StarEarnedColor : Color.white);
            }

            // 2. Nút hình Rương (Chest): Bấm vào để Bật/Tắt khung xem chi tiết quà & nút Nhận
            Transform chestBtnTr = chestGo.transform.Find("Chest");
            Button chestBtn = chestBtnTr != null
                ? chestBtnTr.GetComponent<Button>()
                : null;
            Image chestImg = chestBtnTr != null
                ? chestBtnTr.GetComponent<Image>()
                : null;

            if (chestBtn != null)
            {
                chestBtn.interactable = true;
                chestBtn.onClick.RemoveAllListeners();
                chestBtn.onClick.AddListener(() => ToggleChestDetailPopup(capturedIndex));
            }

            if (chestImg != null)
            {
                if (item.ChestSprite != null)
                {
                    chestImg.sprite = item.ChestSprite;
                    chestImg.preserveAspect = true;
                }

                if (item.IsClaimed)
                {
                    chestImg.color = ChestClaimedColor;
                }
                else if (item.IsUnlocked)
                {
                    chestImg.color = ChestReadyColor;
                }
                else
                {
                    chestImg.color = ChestLockedColor;
                }
            }

            // 3. Khung Popup xem chi tiết quà và nút Nhận bên trong RewardChest
            Transform detailPopupTr = FindChestDetailPopupTransform(chestGo.transform);
            if (detailPopupTr != null)
            {
                bool isPopupOpen = (activeOpenChestPopupIndex == i);
                detailPopupTr.gameObject.SetActive(isPopupOpen);

                // Render danh sách vật phẩm thưởng trong rương (Scroll View/Viewport/Content)
                var popupScroll = detailPopupTr.GetComponentInChildren<ScrollRect>(true);
                Transform popupContent = popupScroll != null && popupScroll.content != null
                    ? popupScroll.content
                    : detailPopupTr.Find("Scroll View/Viewport/Content");

                if (popupContent != null)
                {
                    RenderChestPopupRewardSlots(popupContent, item.RewardDisplayItems, item.IsClaimed);
                }

                // Nút Nhận trong khung chi tiết rương
                Transform claimBtnTr = detailPopupTr.Find("Button");
                Button claimBtn = claimBtnTr != null
                    ? claimBtnTr.GetComponent<Button>()
                    : detailPopupTr.GetComponentInChildren<Button>(true);

                if (claimBtn != null)
                {
                    claimBtn.interactable = item.IsUnlocked && !item.IsClaimed;
                    claimBtn.onClick.RemoveAllListeners();
                    claimBtn.onClick.AddListener(() => OnChestMilestoneClicked?.Invoke(capturedIndex));
                }
            }
        }
    }

    /// <summary>
    /// Bật/tắt khung chi tiết quà của Rương mốc sao tại vị trí <paramref name="chestIndex"/> (đóng các khung rương khác).
    /// </summary>
    public void ToggleChestDetailPopup(int chestIndex)
    {
        if (activeOpenChestPopupIndex == chestIndex)
        {
            activeOpenChestPopupIndex = -1;
        }
        else
        {
            activeOpenChestPopupIndex = chestIndex;
        }

        UpdateChestDetailPopupVisibility();
    }

    /// <summary>
    /// Đóng toàn bộ khung xem chi tiết quà của các Rương mốc sao.
    /// </summary>
    public void CloseAllChestDetailPopups()
    {
        activeOpenChestPopupIndex = -1;
        UpdateChestDetailPopupVisibility();
    }

    private void UpdateChestDetailPopupVisibility()
    {
        for (int i = 0; i < chestSlotObjects.Count; i++)
        {
            var chestGo = chestSlotObjects[i];
            if (chestGo == null) continue;

            Transform popupTr = FindChestDetailPopupTransform(chestGo.transform);
            if (popupTr != null)
            {
                bool shouldShow = (i == activeOpenChestPopupIndex);
                if (popupTr.gameObject.activeSelf != shouldShow)
                {
                    popupTr.gameObject.SetActive(shouldShow);
                }
            }
        }
    }

    private static Transform FindChestDetailPopupTransform(Transform chestRoot)
    {
        if (chestRoot == null) return null;

        for (int i = 0; i < chestRoot.childCount; i++)
        {
            Transform child = chestRoot.GetChild(i);
            if (child != null && (child.Find("Scroll View") != null || child.GetComponentInChildren<ScrollRect>(true) != null))
            {
                return child;
            }
        }

        return null;
    }

    private void RenderChestPopupRewardSlots(
        Transform popupContent,
        IReadOnlyList<CampaignRewardDisplayItem> rewards,
        bool isChestClaimed)
    {
        if (popupContent == null) return;

        GameObject slotTemplate = popupContent.childCount > 0
            ? popupContent.GetChild(0).gameObject
            : rewardStoryTemplate;

        int rewardCount = rewards != null ? rewards.Count : 0;
        while (popupContent.childCount < rewardCount && slotTemplate != null)
        {
            var clone = Instantiate(slotTemplate, popupContent);
            clone.name = $"RewardStory_{popupContent.childCount}";
        }

        for (int i = 0; i < popupContent.childCount; i++)
        {
            GameObject slotGo = popupContent.GetChild(i).gameObject;
            if (slotGo == null) continue;

            if (i >= rewardCount || rewards[i] == null)
            {
                slotGo.SetActive(false);
                continue;
            }

            slotGo.SetActive(true);
            var data = rewards[i];

            Transform iconTr = slotGo.transform.childCount > 0 ? slotGo.transform.GetChild(0) : null;
            Image iconImg = iconTr != null ? iconTr.GetComponent<Image>() : null;
            if (iconImg != null)
            {
                if (data.Icon != null)
                {
                    iconImg.sprite = data.Icon;
                    iconImg.preserveAspect = true;
                }
                iconImg.color = isChestClaimed
                    ? new Color(0.55f, 0.55f, 0.55f, 0.75f)
                    : Color.white;
            }

            var qtyTmp = slotGo.GetComponentInChildren<TextMeshProUGUI>(true);
            if (qtyTmp != null)
            {
                qtyTmp.text = PlayerWalletDocument.FormatCurrency(data.Quantity);
                qtyTmp.color = isChestClaimed
                    ? new Color(0.75f, 0.75f, 0.75f, 1f)
                    : Color.white;
            }
        }
    }
}
