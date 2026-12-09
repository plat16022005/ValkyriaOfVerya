using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Trang Cường Hóa Trang Bị riêng (sub-panel trong PanelEquipment, mở từ nút Cường hóa trên Popup Chi Tiết).
/// Hỗ trợ danh sách chọn nhanh trang bị để cường hóa liên tục, xem trước chỉ số Trước -> Sau,
/// hiển thị Vàng & Đá cường hóa (item_07) hiện có/cần dùng, và thao tác +1 / Nhanh +5.
/// </summary>
public class EquipmentEnhancePanelView : MonoBehaviour
{
    [Header("── Khung Chính & Điều Hướng ───────────────────")]
    [Tooltip("Root GameObject của Trang Cường Hóa (để trống sẽ dùng chính GameObject gắn script này).")]
    [SerializeField] private GameObject panelRoot;
    [Tooltip("Nút Quay lại (Back) để đóng Trang Cường Hóa và trở về màn hình PanelEquipment chính.")]
    [SerializeField] private Button backButton;

    [Header("── Danh Sách Chọn Nhanh Trang Bị (Trái) ────────")]
    [Tooltip("RectTransform Content (có GridLayoutGroup hoặc VerticalLayoutGroup) bên trong Scroll View chứa danh sách trang bị để chọn nhanh.")]
    [SerializeField] private RectTransform equipmentListContent;
    [Tooltip("Prefab ô trang bị ItemEquipment (Assets/Prefabs/UI/ItemEquipment.prefab). Để trống sẽ tự tải prefab mặc định.")]
    [SerializeField] private GameObject itemEquipmentPrefab;
    [Tooltip("Text hiển thị khi chưa có trang bị nào trong kho (tùy chọn).")]
    [SerializeField] private TextMeshProUGUI emptyListText = null;

    [Header("── Thông Tin Trang Bị Đang Cường Hóa (Phải) ───")]
    [Tooltip("Image hiển thị icon lớn của món trang bị đang được chọn để cường hóa.")]
    [SerializeField] private Image equipIconImage;
    [Tooltip("Image khung viền đổi màu theo phẩm chất xung quanh icon trang bị (tùy chọn).")]
    [SerializeField] private Image equipBorderImage;
    [Tooltip("Text hiển thị tên trang bị và cấp hiện tại (vd: Kiếm Huyền Thoại +5).")]
    [SerializeField] private TextMeshProUGUI equipNameText;
    [Tooltip("Text phụ hiển thị phẩm chất, loại ô, tiến độ cấp hiện tại/tối đa và tướng đang mặc.")]
    [SerializeField] private TextMeshProUGUI equipMetaText;
    [Tooltip("Text ngắn hiển thị bước cấp sắp cường hóa (vd: +5 → +6 hoặc Cấp tối đa). Để trống nếu đã gộp vào tên/meta.")]
    [SerializeField] private TextMeshProUGUI levelStepText = null;
    [Tooltip("Text bảng chỉ số Trước → Sau khi cường hóa (+mức tăng dự kiến).")]
    [SerializeField] private TextMeshProUGUI statsPreviewText;

    [Header("── Nguyên Liệu & Chi Phí Cường Hóa ───────────")]
    [Tooltip("Text hiển thị tổng Vàng và Đá cường hóa người chơi đang sở hữu (tùy chọn).")]
    [SerializeField] private TextMeshProUGUI ownedResourcesText = null;
    [Tooltip("Image hiển thị icon Đá cường hóa item_07 (tùy chọn, sẽ tự nạp sprite Tinh Thạch nếu để trống sprite).")]
    [SerializeField] private Image stoneIconImage = null;
    [Tooltip("Text hiển thị chi phí Vàng (+1 cấp). Nếu Stone Cost Text để trống, chi phí Đá cũng sẽ gộp hiển thị chung vào ô này.")]
    [SerializeField] private TextMeshProUGUI goldCostText;
    [Tooltip("Text hiển thị chi phí Đá cường hóa item_07 (+1 cấp). Có thể để trống để gộp chung vào Gold Cost Text.")]
    [SerializeField] private TextMeshProUGUI stoneCostText = null;
    [Tooltip("Text thông báo kết quả ngay trên Trang Cường Hóa (Thành công / Không đủ vàng hoặc đá / Đã tối đa).")]
    [SerializeField] private TextMeshProUGUI feedbackText;

    [Header("── Các Nút Cường Hóa ──────────────────────────")]
    [Tooltip("Nút Cường hóa +1 cấp.")]
    [SerializeField] private Button enhance1Button;
    [Tooltip("Text nhãn bên trong nút Cường hóa +1 (để trống sẽ tự tìm Text con của nút).")]
    [SerializeField] private TextMeshProUGUI enhance1Label;
    [Tooltip("Nút Cường hóa nhanh +5 cấp.")]
    [SerializeField] private Button enhance5Button;
    [Tooltip("Text nhãn bên trong nút Cường hóa nhanh +5 (để trống sẽ tự tìm Text con của nút).")]
    [SerializeField] private TextMeshProUGUI enhance5Label;

    private readonly List<EquipmentSlotItemView> spawnedItems = new List<EquipmentSlotItemView>();
    private TMP_FontAsset cachedFont;
    private bool isInitialized;
    private bool isBusy;
    private string currentEquipUid;

    public bool IsVisible => (panelRoot != null ? panelRoot : gameObject).activeSelf;
    public Button BackButton => backButton;
    public Button Enhance1Button => enhance1Button;

    public static event Action OnPanelOpened;

    public event Action OnBackClicked;
    public event Action<EquipmentDisplayData> OnEquipmentSelected;
    public event Action<string, int> OnEnhanceRequested;

    private void Awake()
    {
        Initialize(itemEquipmentPrefab);
    }

    public void Initialize(GameObject sharedItemPrefab = null, TMP_FontAsset fallbackFont = null)
    {
        if (sharedItemPrefab != null && itemEquipmentPrefab == null)
        {
            itemEquipmentPrefab = sharedItemPrefab;
        }
        if (fallbackFont != null) cachedFont = fallbackFont;

        AutoFindOrBuildReferences();
        BindButtons();
    }

    public void SetPanelVisible(bool visible)
    {
        var root = panelRoot != null ? panelRoot : gameObject;
        if (visible)
        {
            AutoFindOrBuildReferences();
            BindButtons();
        }
        root.SetActive(visible);
        if (visible)
        {
            if (feedbackText != null) feedbackText.text = "";
            OnPanelOpened?.Invoke();
        }
        else
        {
            isBusy = false;
        }
    }

    public void PopulateEquipments(List<EquipmentDisplayData> items, string selectedEquipUid)
    {
        AutoFindOrBuildReferences();
        itemEquipmentPrefab = EquipmentUiHelper.ResolveItemEquipmentPrefab(itemEquipmentPrefab);
        int count = EquipmentUiHelper.PopulateEquipmentGrid(
            equipmentListContent,
            itemEquipmentPrefab,
            items,
            selectedEquipUid,
            spawnedItems,
            item => OnEquipmentSelected?.Invoke(item));

        if (emptyListText != null)
        {
            emptyListText.gameObject.SetActive(count == 0);
        }
    }

    public void DisplayTargetEquipment(
        EquipmentDisplayData item,
        EquipmentEnhancePreview preview1,
        EquipmentEnhancePreview preview5)
    {
        AutoFindOrBuildReferences();
        BindButtons();

        if (item == null)
        {
            currentEquipUid = null;
            if (equipIconImage != null) equipIconImage.enabled = false;
            if (equipNameText != null) equipNameText.text = "Chưa chọn trang bị";
            if (equipMetaText != null) equipMetaText.text = "Chọn một trang bị ở danh sách để cường hóa.";
            if (levelStepText != null) levelStepText.text = "";
            if (statsPreviewText != null) statsPreviewText.text = "";
            if (goldCostText != null) goldCostText.text = "";
            if (stoneCostText != null) stoneCostText.text = "";
            if (enhance1Button != null) enhance1Button.interactable = false;
            if (enhance5Button != null) enhance5Button.interactable = false;
            return;
        }

        bool itemChanged = !string.Equals(currentEquipUid, item.EquipUid, StringComparison.Ordinal);
        currentEquipUid = item.EquipUid;
        if (itemChanged && feedbackText != null) feedbackText.text = "";

        if (equipIconImage != null)
        {
            if (item.Icon != null)
            {
                equipIconImage.sprite = item.Icon;
                equipIconImage.preserveAspect = true;
                equipIconImage.color = Color.white;
                equipIconImage.enabled = true;
            }
            else
            {
                equipIconImage.enabled = false;
            }
        }

        if (equipBorderImage != null)
        {
            equipBorderImage.color = item.RarityColor;
        }

        if (stoneIconImage != null && stoneIconImage.sprite == null)
        {
            var sp = EquipmentUiHelper.GetEnhanceStoneIcon();
            if (sp != null)
            {
                stoneIconImage.sprite = sp;
                stoneIconImage.preserveAspect = true;
                stoneIconImage.enabled = true;
            }
        }

        if (equipNameText != null)
        {
            string lv = item.EnhanceLevel > 0 ? $" +{item.EnhanceLevel}" : "";
            equipNameText.text = $"{item.Name}{lv}";
            equipNameText.color = item.RarityColor;
        }

        if (equipMetaText != null)
        {
            string slotName = EquipSlotUtil.GetDisplayName(item.Slot);
            string owner = item.IsEquipped ? $"Đang mặc: {item.EquippedHeroName}" : "Trong kho";
            equipMetaText.text = $"{item.RarityName} • {slotName} • Cấp {item.EnhanceLevel}/{item.MaxEnhanceLevel} • {owner}";
        }

        if (levelStepText != null)
        {
            if (item.IsMaxLevel)
            {
                levelStepText.text = $"ĐÃ TỐI ĐA +{item.MaxEnhanceLevel}";
                levelStepText.color = new Color(1f, 0.84f, 0.3f, 1f);
            }
            else
            {
                int nextLv = preview1 != null ? preview1.ToLevel : item.EnhanceLevel + 1;
                levelStepText.text = $"+{item.EnhanceLevel}  →  +{nextLv}  (Tối đa +{item.MaxEnhanceLevel})";
                levelStepText.color = new Color(0.55f, 0.85f, 1f, 1f);
            }
        }

        if (statsPreviewText != null)
        {
            statsPreviewText.text = item.IsDynamic
                ? BuildDynamicStatsPreview(item, preview1, preview5)
                : BuildLegacyStatsPreview(item, preview1, preview5);
        }

        UpdateResourceAndCostTexts(item, preview1);
        UpdateEnhanceButtons(item, preview1, preview5);
    }

    private static string BuildDynamicStatsPreview(
        EquipmentDisplayData item,
        EquipmentEnhancePreview preview1,
        EquipmentEnhancePreview preview5)
    {
        var sb = new StringBuilder(320);

        // 1. Chỉ số chính (+1 tăng mỗi cấp)
        var mainType = item.MainStat.TypeEnum;
        float curMain = item.MainStatEffectiveValue;
        sb.AppendLine("<b>Chỉ số chính:</b>");
        sb.Append($"• {EquipStatUtil.GetDisplayName(mainType)}: {EquipStatUtil.FormatValue(mainType, curMain)}");
        if (!item.IsMaxLevel && preview1 != null)
        {
            float nextMain = EquipmentConfig.ComputeMainStatValue(
                item.MainStat.StatType, item.MainStat.BaseValue, item.RarityIndex, preview1.ToLevel);
            float gain = nextMain - curMain;
            if (gain > 0.0001f)
            {
                sb.Append($"  <color=#8CD6FF>→ {EquipStatUtil.FormatValue(mainType, nextMain)}</color>" +
                          $" <color=#6BFF8D>({EquipStatUtil.FormatValue(mainType, gain)})</color>");
            }
        }
        sb.AppendLine();

        // 2. Các dòng phụ (1..5 dòng theo phẩm chất; mốc +10 buff ngẫu nhiên 1 dòng)
        sb.AppendLine();
        int expectedSlots = EquipmentConfig.GetSubStatSlotCount(item.RarityIndex);
        if (expectedSlots == 0 || item.SubStats == null || item.SubStats.Count == 0)
        {
            sb.AppendLine("<color=#A8B0C2><b>Chỉ số phụ:</b> Không có</color>");
        }
        else
        {
            sb.AppendLine($"<b>Chỉ số phụ ({item.SubStats.Count}):</b>");
            foreach (var sub in item.SubStats)
            {
                if (sub == null) continue;
                var st = sub.TypeEnum;
                string badge = sub.UpgradeCount > 0 ? $"  <color=#FFD166>[+{sub.UpgradeCount} lần buff]</color>" : "";
                sb.AppendLine($"• {EquipStatUtil.GetDisplayName(st)}: {EquipStatUtil.FormatValue(st, sub.Value)}{badge}");
            }

            if (!item.IsMaxLevel)
            {
                if (preview1 != null && preview1.MilestonesCrossed > 0)
                {
                    sb.AppendLine($"<color=#6BFF8D>★ Mốc +{preview1.ToLevel}: Sẽ buff ngẫu nhiên 1 dòng phụ!</color>");
                }
                else
                {
                    int nextMilestone = EquipmentConfig.GetNextMilestoneLevel(item.EnhanceLevel, item.MaxEnhanceLevel);
                    if (nextMilestone > 0)
                    {
                        sb.AppendLine($"<color=#9CC2FF>Mốc buff dòng phụ tiếp theo: +{nextMilestone}</color>");
                    }
                }
            }
        }

        if (!item.IsMaxLevel && preview5 != null && preview5.ToLevel > (preview1 != null ? preview1.ToLevel : item.EnhanceLevel + 1))
        {
            int steps = preview5.ToLevel - preview5.FromLevel;
            string milestoneNote = preview5.MilestonesCrossed > 0 && item.SubStats != null && item.SubStats.Count > 0
                ? $" (qua {preview5.MilestonesCrossed} mốc +10)"
                : "";
            sb.Append($"\n<color=#FFD166>Nhanh +{steps} (→ +{preview5.ToLevel}{milestoneNote}): Vàng {PlayerWalletDocument.FormatCurrency(preview5.GoldCost)} | Đá {preview5.StoneCost:N0}</color>");
        }

        return sb.ToString().TrimEnd();
    }

    private static string BuildLegacyStatsPreview(
        EquipmentDisplayData item,
        EquipmentEnhancePreview preview1,
        EquipmentEnhancePreview preview5)
    {
        var nextStats = preview1 != null && !item.IsMaxLevel ? preview1.StatsAfter : item.Stats;
        string body = EquipmentUiHelper.FormatStatsComparison(
            item.Stats,
            nextStats,
            isEnhancePreview: true,
            showDeltaOrAfter: !item.IsMaxLevel);

        if (!item.IsMaxLevel && preview5 != null && preview5.ToLevel > (preview1 != null ? preview1.ToLevel : item.EnhanceLevel + 1))
        {
            int steps = preview5.ToLevel - preview5.FromLevel;
            body += $"\n\n<color=#FFD166>Nhanh +{steps} (→ +{preview5.ToLevel}): Vàng {PlayerWalletDocument.FormatCurrency(preview5.GoldCost)} | Đá {preview5.StoneCost:N0}</color>";
        }
        return body;
    }

    public void SetBusy(bool busy, string statusMsg = null)
    {
        isBusy = busy;
        if (feedbackText != null && statusMsg != null)
        {
            feedbackText.color = Color.white;
            feedbackText.text = statusMsg;
        }

        if (enhance1Button != null && busy) enhance1Button.interactable = false;
        if (enhance5Button != null && busy) enhance5Button.interactable = false;
        if (backButton != null) backButton.interactable = !busy;
    }

    public void ShowFeedback(string message, bool isError = false)
    {
        if (feedbackText == null) return;
        feedbackText.color = isError ? new Color(1f, 0.42f, 0.42f, 1f) : new Color(0.55f, 1f, 0.65f, 1f);
        feedbackText.text = message ?? "";
    }

    private void UpdateResourceAndCostTexts(EquipmentDisplayData item, EquipmentEnhancePreview p1)
    {
        long ownedGold = p1 != null ? p1.OwnedGold : 0L;
        int ownedStones = p1 != null ? p1.OwnedStones : 0;

        if (ownedResourcesText != null)
        {
            ownedResourcesText.text = $"Đang có:  Vàng {PlayerWalletDocument.FormatCurrency(ownedGold)}   |   Đá cường hóa: {ownedStones:N0}";
        }

        if (item.IsMaxLevel)
        {
            if (stoneCostText != null)
            {
                if (goldCostText != null) goldCostText.text = "-";
                stoneCostText.text = "Tối đa";
            }
            else if (goldCostText != null)
            {
                goldCostText.text = "<color=#FFD166>Trang bị đã đạt cấp cường hóa tối đa.</color>";
            }
            return;
        }

        if (p1 == null) return;
        string sCol = ownedStones >= p1.StoneCost ? "#FFFFFF" : "#FF6B6B";

        if (stoneCostText != null)
        {
            if (goldCostText != null)
            {
                string goldDeductText = $"-{PlayerWalletDocument.FormatCurrency(p1.GoldCost)}";
                goldCostText.text = ownedGold >= p1.GoldCost
                    ? goldDeductText
                    : $"<color=#FF6B6B>{goldDeductText}</color>";
            }
            stoneCostText.text = $"Đá: <color={sCol}>{ownedStones:N0} / {p1.StoneCost:N0}</color>";
        }
        else if (goldCostText != null)
        {
            string gCol = ownedGold >= p1.GoldCost ? "#FFFFFF" : "#FF6B6B";
            goldCostText.text = $"Cần cho +{p1.FromLevel} → +{p1.ToLevel}:\n" +
                                $"Vàng: <color={gCol}>{PlayerWalletDocument.FormatCurrency(ownedGold)} / {PlayerWalletDocument.FormatCurrency(p1.GoldCost)}</color>   |   " +
                                $"Đá: <color={sCol}>{ownedStones:N0} / {p1.StoneCost:N0}</color>";
        }
    }

    private void UpdateEnhanceButtons(EquipmentDisplayData item, EquipmentEnhancePreview p1, EquipmentEnhancePreview p5)
    {
        bool can1 = !isBusy && p1 != null && p1.CanEnhance;
        if (enhance1Button != null) enhance1Button.interactable = can1;
        if (enhance1Label != null) enhance1Label.text = item.IsMaxLevel ? "Cấp tối đa" : "Cường hóa +1";

        bool can5 = !isBusy && p5 != null && p5.CanEnhance && !item.IsMaxLevel;
        if (enhance5Button != null) enhance5Button.interactable = can5;
        if (enhance5Label != null)
        {
            int delta = p5 != null ? Mathf.Max(1, p5.ToLevel - p5.FromLevel) : 5;
            enhance5Label.text = item.IsMaxLevel ? "Tối đa" : $"Nhanh +{delta}";
        }
    }

    private void AutoFindOrBuildReferences()
    {
        if (isInitialized) return;
        isInitialized = true;

        if (panelRoot == null) panelRoot = gameObject;
        cachedFont = EquipmentUiHelper.ResolveFallbackFont(transform.root, cachedFont);
        itemEquipmentPrefab = EquipmentUiHelper.ResolveItemEquipmentPrefab(itemEquipmentPrefab);

        if (backButton == null)
        {
            backButton = EquipmentUiHelper.FindButtonByNames(transform, "Back", "BackButton", "Close", "CloseButton");
        }

        if (equipmentListContent == null)
        {
            var sr = GetComponentInChildren<ScrollRect>(true);
            if (sr != null) equipmentListContent = sr.content;
        }

        enhance1Label = EquipmentUiHelper.EnsureButtonLabel(enhance1Button, enhance1Label);
        enhance5Label = EquipmentUiHelper.EnsureButtonLabel(enhance5Button, enhance5Label);

        // Chỉ dựng layout mặc định khi GameObject chưa có cấu trúc UI con nào
        if (transform.childCount == 0 && enhance1Button == null && equipIconImage == null)
        {
            BuildDefaultLayout();
        }
    }

    private void BindButtons()
    {
        if (backButton != null)
        {
            backButton.onClick.RemoveListener(HandleBackButtonClicked);
            backButton.onClick.AddListener(HandleBackButtonClicked);
        }
        if (enhance1Button != null)
        {
            enhance1Button.onClick.RemoveListener(HandleEnhance1ButtonClicked);
            enhance1Button.onClick.AddListener(HandleEnhance1ButtonClicked);
        }
        if (enhance5Button != null)
        {
            enhance5Button.onClick.RemoveListener(HandleEnhance5ButtonClicked);
            enhance5Button.onClick.AddListener(HandleEnhance5ButtonClicked);
        }
    }

    private void HandleBackButtonClicked()
    {
        OnBackClicked?.Invoke();
    }

    private void HandleEnhance1ButtonClicked()
    {
        if (!string.IsNullOrEmpty(currentEquipUid)) OnEnhanceRequested?.Invoke(currentEquipUid, 1);
    }

    private void HandleEnhance5ButtonClicked()
    {
        if (!string.IsNullOrEmpty(currentEquipUid)) OnEnhanceRequested?.Invoke(currentEquipUid, 5);
    }

    private void BuildDefaultLayout()
    {
        var bg = gameObject.GetComponent<Image>() ?? gameObject.AddComponent<Image>();
        bg.color = new Color(0.06f, 0.05f, 0.12f, 0.96f);

        // 1. Tiêu đề & Nút Quay lại
        var header = new GameObject("Header", typeof(RectTransform));
        header.transform.SetParent(transform, false);
        var hRt = header.GetComponent<RectTransform>();
        hRt.anchorMin = new Vector2(0f, 1f);
        hRt.anchorMax = new Vector2(1f, 1f);
        hRt.pivot = new Vector2(0.5f, 1f);
        hRt.anchoredPosition = Vector2.zero;
        hRt.sizeDelta = new Vector2(0f, 110f);

        var headerTitle = EquipmentUiHelper.CreateTmp(header.transform, "Title", 42f, FontStyles.Bold, TextAlignmentOptions.Center, cachedFont);
        headerTitle.text = "CƯỜNG HÓA TRANG BỊ";
        var htRt = headerTitle.GetComponent<RectTransform>();
        htRt.anchorMin = Vector2.zero;
        htRt.anchorMax = Vector2.one;
        htRt.offsetMin = Vector2.zero;
        htRt.offsetMax = Vector2.zero;

        (backButton, _) = EquipmentUiHelper.CreateButton(header.transform, "BackButton", "Quay lại", new Color(0.32f, 0.34f, 0.45f, 1f), cachedFont, 26f);
        var backRt = backButton.GetComponent<RectTransform>();
        backRt.anchorMin = new Vector2(0f, 0.5f);
        backRt.anchorMax = new Vector2(0f, 0.5f);
        backRt.pivot = new Vector2(0f, 0.5f);
        backRt.anchoredPosition = new Vector2(36f, 0f);
        backRt.sizeDelta = new Vector2(180f, 64f);

        // 2. Cột trái: Danh sách trang bị chọn nhanh
        var leftGo = new GameObject("LeftEquipmentList", typeof(RectTransform), typeof(Image));
        leftGo.transform.SetParent(transform, false);
        leftGo.GetComponent<Image>().color = new Color(0.10f, 0.09f, 0.19f, 0.85f);
        var lRt = leftGo.GetComponent<RectTransform>();
        lRt.anchorMin = new Vector2(0.03f, 0.05f);
        lRt.anchorMax = new Vector2(0.45f, 0.87f);
        lRt.offsetMin = Vector2.zero;
        lRt.offsetMax = Vector2.zero;

        var scrollGo = new GameObject("Scroll View", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(Mask));
        scrollGo.transform.SetParent(leftGo.transform, false);
        scrollGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.02f);
        scrollGo.GetComponent<Mask>().showMaskGraphic = false;
        var sRt = scrollGo.GetComponent<RectTransform>();
        sRt.anchorMin = Vector2.zero;
        sRt.anchorMax = Vector2.one;
        sRt.offsetMin = new Vector2(18f, 18f);
        sRt.offsetMax = new Vector2(-18f, -18f);

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(scrollGo.transform, false);
        var cRt = contentGo.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(0f, 1f);
        cRt.anchorMax = new Vector2(1f, 1f);
        cRt.pivot = new Vector2(0.5f, 1f);
        cRt.anchoredPosition = Vector2.zero;
        cRt.sizeDelta = Vector2.zero;

        var glg = contentGo.GetComponent<GridLayoutGroup>();
        glg.cellSize = new Vector2(170f, 170f);
        glg.spacing = new Vector2(18f, 18f);
        glg.padding = new RectOffset(10, 10, 10, 10);
        glg.constraint = GridLayoutGroup.Constraint.Flexible;
        contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.viewport = sRt;
        scroll.content = cRt;
        scroll.horizontal = false;
        scroll.vertical = true;
        equipmentListContent = cRt;

        // 3. Cột phải: Bệ cường hóa món đang chọn
        var rightGo = new GameObject("RightEnhanceStage", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        rightGo.transform.SetParent(transform, false);
        rightGo.GetComponent<Image>().color = new Color(0.11f, 0.10f, 0.21f, 0.9f);
        var rRt = rightGo.GetComponent<RectTransform>();
        rRt.anchorMin = new Vector2(0.47f, 0.05f);
        rRt.anchorMax = new Vector2(0.97f, 0.87f);
        rRt.offsetMin = Vector2.zero;
        rRt.offsetMax = Vector2.zero;

        var vlg = rightGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 16f;
        vlg.padding = new RectOffset(36, 36, 28, 28);
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // Icon + Border căn giữa hình vuông 190x190
        var iconRow = new GameObject("IconRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        iconRow.transform.SetParent(rightGo.transform, false);
        var irHlg = iconRow.GetComponent<HorizontalLayoutGroup>();
        irHlg.childAlignment = TextAnchor.MiddleCenter;
        irHlg.childControlWidth = true;
        irHlg.childControlHeight = true;
        irHlg.childForceExpandWidth = false;
        irHlg.childForceExpandHeight = false;
        var irLe = iconRow.GetComponent<LayoutElement>();
        irLe.minHeight = 190f;
        irLe.preferredHeight = 190f;

        var iconHolder = new GameObject("IconFrame", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        iconHolder.transform.SetParent(iconRow.transform, false);
        equipBorderImage = iconHolder.GetComponent<Image>();
        equipBorderImage.color = Color.white;
        var ihLe = iconHolder.GetComponent<LayoutElement>();
        ihLe.minHeight = 190f;
        ihLe.preferredHeight = 190f;
        ihLe.minWidth = 190f;
        ihLe.preferredWidth = 190f;

        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(iconHolder.transform, false);
        var iRt = iconGo.GetComponent<RectTransform>();
        iRt.anchorMin = new Vector2(0.12f, 0.12f);
        iRt.anchorMax = new Vector2(0.88f, 0.88f);
        iRt.offsetMin = Vector2.zero;
        iRt.offsetMax = Vector2.zero;
        equipIconImage = iconGo.GetComponent<Image>();
        equipIconImage.raycastTarget = false;

        equipNameText = EquipmentUiHelper.CreateTmp(rightGo.transform, "Name", 34f, FontStyles.Bold, TextAlignmentOptions.Center, cachedFont, 46f);
        equipMetaText = EquipmentUiHelper.CreateTmp(rightGo.transform, "Meta", 22f, FontStyles.Normal, TextAlignmentOptions.Center, cachedFont, 34f);
        levelStepText = EquipmentUiHelper.CreateTmp(rightGo.transform, "LevelStep", 26f, FontStyles.Bold, TextAlignmentOptions.Center, cachedFont, 38f);
        statsPreviewText = EquipmentUiHelper.CreateTmp(rightGo.transform, "StatsPreview", 23f, FontStyles.Normal, TextAlignmentOptions.TopLeft, cachedFont, 280f);
        goldCostText = EquipmentUiHelper.CreateTmp(rightGo.transform, "EnhanceCost", 22f, FontStyles.Normal, TextAlignmentOptions.Center, cachedFont, 64f);
        feedbackText = EquipmentUiHelper.CreateTmp(rightGo.transform, "Feedback", 22f, FontStyles.Italic, TextAlignmentOptions.Center, cachedFont, 36f);

        var row = EquipmentUiHelper.CreateHorizontalRow(rightGo.transform, "EnhanceButtons", 70f, 20f);
        (enhance1Button, enhance1Label) = EquipmentUiHelper.CreateButton(row, "Enhance1Btn", "Cường hóa +1", new Color(0.32f, 0.52f, 0.95f, 1f), cachedFont, 26f);
        (enhance5Button, enhance5Label) = EquipmentUiHelper.CreateButton(row, "Enhance5Btn", "Nhanh +5", new Color(0.82f, 0.48f, 0.16f, 1f), cachedFont, 26f);
    }
}
