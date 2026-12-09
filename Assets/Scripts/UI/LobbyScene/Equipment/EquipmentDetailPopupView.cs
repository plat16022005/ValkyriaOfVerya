using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Popup chi tiết trang bị gọn nhẹ: hiển thị icon, tên, thông tin tóm tắt,
/// các nút Mặc/Tháo, Cường hóa (chuyển sang Trang Cường Hóa), Khóa/Mở khóa và Phân giải.
/// Tương thích sẵn với GameObject "Image" ẩn trong PanelEquipment; tự dựng các control con nếu chưa gắn thủ công trong Inspector.
/// </summary>
public class EquipmentDetailPopupView : MonoBehaviour
{
    [Header("── Thành Phần Popup (Có sẵn hoặc tự tìm) ───────")]
    [Tooltip("Nút đóng Popup Chi Tiết (Button con trực tiếp của Panel Popup). Để trống sẽ tự tìm Button trên popup.")]
    [SerializeField] private Button closeButton;
    [Tooltip("Image hiển thị icon món trang bị đang xem (Mask/EquipIcon trong Popup). Để trống sẽ tự tìm Image bên trong Mask.")]
    [SerializeField] private Image iconPreviewImage;
    [Tooltip("Image khung viền đổi màu theo phẩm chất quanh icon preview (tùy chọn, để trống sẽ tự lấy Image của Mask).")]
    [SerializeField] private Image iconBorderImage;

    [Header("── Văn Bản Chi Tiết (Tự tạo nếu để trống) ─────")]
    [Tooltip("Text tiêu đề tên trang bị và cấp cường hóa (vd: Kiếm Sắt +3). Để trống sẽ tự tạo trong vùng nội dung popup.")]
    [SerializeField] private TextMeshProUGUI titleText;
    [Tooltip("Text phụ hiển thị phẩm chất, loại ô, cấp, chỉ số chính và các dòng chỉ số phụ. Để trống sẽ tự tạo.")]
    [SerializeField] private TextMeshProUGUI metaText;

    [Header("── Các Nút Hành Động (Tự tạo nếu để trống) ─────")]
    [Tooltip("Nút Mặc hoặc Tháo trang bị cho tướng đang chọn. Để trống sẽ tự tạo hàng nút hành động mặc định.")]
    [SerializeField] private Button equipOrUnequipButton;
    [Tooltip("Text nhãn bên trong nút Mặc / Tháo (đổi tự động thành Mặc / Thay thế / Tháo trang bị). Để trống sẽ tự tìm Text con của nút.")]
    [SerializeField] private TextMeshProUGUI equipOrUnequipLabel;
    [Tooltip("Nút chuyển sang Trang Cường Hóa cho trang bị đang xem. Để trống sẽ tự tạo cạnh nút Mặc / Tháo.")]
    [SerializeField] private Button openEnhanceButton;
    [Tooltip("Text nhãn bên trong nút Cường hóa. Để trống sẽ tự tìm Text con của nút.")]
    [SerializeField] private TextMeshProUGUI openEnhanceLabel;
    [Tooltip("Nút Khóa / Mở khóa trang bị để tránh phân giải nhầm. Để trống sẽ tự tìm hoặc tự tạo.")]
    [SerializeField] private Button lockButton;
    [Tooltip("Image hiển thị sprite Khóa / Mở khóa (kéo Image con nếu icon tách khỏi nền nút; để trống sẽ tự lấy Image của Lock Button).")]
    [SerializeField] private Image lockIconImage = null;
    [Tooltip("Sprite hiển thị khi trang bị ĐANG KHÓA (vd: 'Bộ nút giao diện neon tím tương lai_1' — ổ khóa đóng tím).")]
    [SerializeField] private Sprite lockedSprite = null;
    [Tooltip("Sprite hiển thị khi trang bị CHƯA KHÓA / MỞ KHÓA (vd: 'Bộ nút giao diện neon tím tương lai_2' — ổ khóa mở sáng).")]
    [SerializeField] private Sprite unlockedSprite = null;
    [Tooltip("Text nhãn bên trong nút Khóa / Mở khóa (tùy chọn — bỏ trống nếu nút chỉ dùng 2 sprite Ổ khóa).")]
    [SerializeField] private TextMeshProUGUI lockLabel;
    [Tooltip("Nút Phân giải (Tách) trang bị thành đá cường hóa và vàng. Để trống sẽ tự tạo.")]
    [SerializeField] private Button salvageButton;
    [Tooltip("Text nhãn bên trong nút Phân giải. Để trống sẽ tự tìm Text con của nút.")]
    [SerializeField] private TextMeshProUGUI salvageLabel;

    private bool isInitialized;
    private bool isBusy;
    private string currentEquipUid;
    private bool isEquippedBySelectedHero;
    private TMP_FontAsset cachedFont;

    public Button CloseButton => closeButton;
    public Button EquipOrUnequipButton => equipOrUnequipButton;
    public Button OpenEnhanceButton => openEnhanceButton;

    public static event Action<EquipmentDisplayData> OnPopupShown;

    public event Action OnCloseRequested;
    public event Action<string> OnEquipRequested;
    public event Action<string> OnUnequipRequested;
    public event Action<string> OnOpenEnhanceRequested;
    public event Action<string> OnLockToggleRequested;
    public event Action<string> OnSalvageRequested;

    public void Initialize(TMP_FontAsset fallbackFont = null)
    {
        if (fallbackFont != null) cachedFont = fallbackFont;
        AutoFindOrBuildReferences();
        BindButtons();
    }

    public void Show(
        EquipmentDisplayData item,
        EquipmentCompareResult compare,
        EquipmentSalvageResult salvagePreview,
        string selectedHeroId)
    {
        if (item == null)
        {
            Hide();
            return;
        }

        AutoFindOrBuildReferences();
        BindButtons();

        gameObject.SetActive(true);
        currentEquipUid = item.EquipUid;
        isEquippedBySelectedHero = item.IsEquipped &&
            string.Equals(item.EquippedHeroId, selectedHeroId, StringComparison.OrdinalIgnoreCase);

        if (iconPreviewImage != null)
        {
            if (item.Icon != null)
            {
                iconPreviewImage.sprite = item.Icon;
                iconPreviewImage.preserveAspect = true;
                iconPreviewImage.color = Color.white;
                iconPreviewImage.enabled = true;
            }
            else
            {
                iconPreviewImage.enabled = false;
            }
        }

        if (iconBorderImage != null)
        {
            iconBorderImage.color = item.RarityColor;
        }

        if (titleText != null)
        {
            string lv = item.EnhanceLevel > 0 ? $" +{item.EnhanceLevel}" : "";
            titleText.text = $"{item.Name}{lv}";
            titleText.color = item.RarityColor;
        }

        if (metaText != null)
        {
            metaText.text = BuildMetaAndStatsText(item);
        }

        UpdateActionButtons(item, compare, salvagePreview);
        OnPopupShown?.Invoke(item);
    }

    public void Hide()
    {
        currentEquipUid = null;
        gameObject.SetActive(false);
    }

    public void SetBusy(bool busy)
    {
        isBusy = busy;

        if (equipOrUnequipButton != null) equipOrUnequipButton.interactable = !busy;
        if (openEnhanceButton != null) openEnhanceButton.interactable = !busy;
        if (lockButton != null) lockButton.interactable = !busy;
        if (salvageButton != null && busy) salvageButton.interactable = false;
    }

    private void UpdateActionButtons(
        EquipmentDisplayData item,
        EquipmentCompareResult compare,
        EquipmentSalvageResult salvagePreview)
    {
        if (equipOrUnequipLabel != null)
        {
            if (isEquippedBySelectedHero) equipOrUnequipLabel.text = "Tháo trang bị";
            else if (compare != null && compare.Current != null) equipOrUnequipLabel.text = "Thay thế";
            else equipOrUnequipLabel.text = "Mặc";
        }
        if (equipOrUnequipButton != null) equipOrUnequipButton.interactable = !isBusy;

        if (openEnhanceButton != null) openEnhanceButton.interactable = !isBusy;
        if (openEnhanceLabel != null) openEnhanceLabel.text = item.IsMaxLevel ? "Cường hóa (Max)" : "Cường hóa";

        bool hasLockSprites = lockedSprite != null && unlockedSprite != null;
        if (lockIconImage != null && hasLockSprites)
        {
            lockIconImage.sprite = item.IsLocked ? lockedSprite : unlockedSprite;
            lockIconImage.preserveAspect = true;
            lockIconImage.color = Color.white;
            lockIconImage.enabled = true;
        }
        if (lockLabel != null)
        {
            lockLabel.text = hasLockSprites
                ? (item.IsLocked ? "Đã khóa" : "Mở khóa")
                : (item.IsLocked ? "Mở khóa" : "Khóa");
        }
        if (lockButton != null) lockButton.interactable = !isBusy;

        bool canSalvage = !isBusy && !item.IsLocked && !item.IsEquipped;
        if (salvageButton != null) salvageButton.interactable = canSalvage;
        if (salvageLabel != null)
        {
            if (item.IsEquipped) salvageLabel.text = "Đang mặc";
            else if (item.IsLocked) salvageLabel.text = "Đang khóa";
            else if (salvagePreview != null && salvagePreview.Count > 0)
                salvageLabel.text = $"Phân giải (+{PlayerWalletDocument.FormatCurrency(salvagePreview.Gold)}G, +{salvagePreview.Stones} đá)";
            else
                salvageLabel.text = "Phân giải";
        }
    }

    private static string BuildMetaAndStatsText(EquipmentDisplayData item)
    {
        return EquipmentUiHelper.BuildDetailMetaAndStatsText(item);
    }

    private void AutoFindOrBuildReferences()
    {
        if (isInitialized) return;
        isInitialized = true;

        cachedFont = EquipmentUiHelper.ResolveFallbackFont(transform.root, cachedFont);

        if (closeButton == null)
        {
            var btnT = transform.Find("Button");
            if (btnT != null) closeButton = btnT.GetComponent<Button>();
            if (closeButton == null) closeButton = GetComponentInChildren<Button>(true);
        }

        var maskT = transform.Find("Mask");
        if (maskT != null && iconPreviewImage == null)
        {
            var existingIcon = maskT.Find("EquipIcon");
            if (existingIcon == null)
            {
                var go = new GameObject("EquipIcon", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(maskT, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.12f, 0.12f);
                rt.anchorMax = new Vector2(0.88f, 0.88f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                existingIcon = go.transform;
            }
            iconPreviewImage = existingIcon.GetComponent<Image>();
            iconPreviewImage.raycastTarget = false;
            iconBorderImage = iconBorderImage != null ? iconBorderImage : maskT.GetComponent<Image>();
        }

#if UNITY_EDITOR
        if (lockedSprite == null || unlockedSprite == null)
        {
            const string lockSheetPath = "Assets/Image/UI/Bộ nút giao diện neon tím tương lai.png";
            foreach (var obj in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(lockSheetPath))
            {
                if (!(obj is Sprite sp)) continue;
                if (lockedSprite == null && sp.name.EndsWith("_1", StringComparison.Ordinal))
                    lockedSprite = sp;
                else if (unlockedSprite == null && sp.name.EndsWith("_2", StringComparison.Ordinal))
                    unlockedSprite = sp;
            }
        }
#endif

        if (lockButton == null)
        {
            lockButton = EquipmentUiHelper.FindButtonByNames(transform, "LockButton", "Lock", "BtnLock");
        }
        if (lockButton != null && lockIconImage == null)
        {
            lockIconImage = lockButton.image ?? lockButton.GetComponent<Image>();
        }

        equipOrUnequipLabel = EquipmentUiHelper.EnsureButtonLabel(equipOrUnequipButton, equipOrUnequipLabel);
        openEnhanceLabel = EquipmentUiHelper.EnsureButtonLabel(openEnhanceButton, openEnhanceLabel);
        if (lockedSprite == null || unlockedSprite == null)
        {
            lockLabel = EquipmentUiHelper.EnsureButtonLabel(lockButton, lockLabel);
        }
        salvageLabel = EquipmentUiHelper.EnsureButtonLabel(salvageButton, salvageLabel);

        if (titleText != null && equipOrUnequipButton != null && openEnhanceButton != null) return;

        // Tự dựng khối nội dung chi tiết ở nửa dưới popup nếu người dùng chưa gắn UI trong Inspector
        var bodyT = transform.Find("AutoBody");
        if (bodyT != null) return;

        var bodyGo = new GameObject("AutoBody", typeof(RectTransform), typeof(VerticalLayoutGroup));
        bodyGo.transform.SetParent(transform, false);
        var bodyRt = bodyGo.GetComponent<RectTransform>();
        bodyRt.anchorMin = new Vector2(0.06f, 0.04f);
        bodyRt.anchorMax = new Vector2(0.94f, 0.60f);
        bodyRt.offsetMin = Vector2.zero;
        bodyRt.offsetMax = Vector2.zero;

        var vlg = bodyGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 14f;
        vlg.padding = new RectOffset(10, 10, 8, 8);
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        if (titleText == null)
            titleText = EquipmentUiHelper.CreateTmp(bodyGo.transform, "Title", 34f, FontStyles.Bold, TextAlignmentOptions.Center, cachedFont, 46f);
        if (metaText == null)
            metaText = EquipmentUiHelper.CreateTmp(bodyGo.transform, "Meta", 22f, FontStyles.Normal, TextAlignmentOptions.Center, cachedFont, 250f);

        var row1 = EquipmentUiHelper.CreateHorizontalRow(bodyGo.transform, "ActionRow1", 66f);
        if (equipOrUnequipButton == null)
            (equipOrUnequipButton, equipOrUnequipLabel) = EquipmentUiHelper.CreateButton(row1, "EquipBtn", "Mặc", new Color(0.22f, 0.65f, 0.95f, 1f), cachedFont);
        if (openEnhanceButton == null)
            (openEnhanceButton, openEnhanceLabel) = EquipmentUiHelper.CreateButton(row1, "OpenEnhanceBtn", "Cường hóa", new Color(0.55f, 0.35f, 0.95f, 1f), cachedFont);

        var row2 = EquipmentUiHelper.CreateHorizontalRow(bodyGo.transform, "ActionRow2", 62f);
        if (lockButton == null)
        {
            if (lockedSprite != null && unlockedSprite != null)
            {
                var row2Hlg = row2.GetComponent<HorizontalLayoutGroup>();
                if (row2Hlg != null) row2Hlg.childForceExpandWidth = false;

                var lockGo = new GameObject("LockBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                lockGo.transform.SetParent(row2, false);
                lockIconImage = lockGo.GetComponent<Image>();
                lockIconImage.sprite = unlockedSprite;
                lockIconImage.preserveAspect = true;
                lockIconImage.color = Color.white;
                lockButton = lockGo.GetComponent<Button>();

                var lockLe = lockGo.GetComponent<LayoutElement>();
                lockLe.minWidth = 64f;
                lockLe.preferredWidth = 64f;
                lockLe.flexibleWidth = 0f;
            }
            else
            {
                (lockButton, lockLabel) = EquipmentUiHelper.CreateButton(row2, "LockBtn", "Khóa", new Color(0.32f, 0.36f, 0.48f, 1f), cachedFont);
                lockIconImage = lockIconImage != null ? lockIconImage : lockButton.GetComponent<Image>();
            }
        }
        if (salvageButton == null)
        {
            (salvageButton, salvageLabel) = EquipmentUiHelper.CreateButton(row2, "SalvageBtn", "Phân giải", new Color(0.78f, 0.25f, 0.28f, 1f), cachedFont);
            var salvageLe = salvageButton.gameObject.GetComponent<LayoutElement>() ?? salvageButton.gameObject.AddComponent<LayoutElement>();
            salvageLe.flexibleWidth = 1f;
        }
    }

    private void BindButtons()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(HandleCloseButtonClicked);
            closeButton.onClick.AddListener(HandleCloseButtonClicked);
        }
        if (equipOrUnequipButton != null)
        {
            equipOrUnequipButton.onClick.RemoveListener(HandleEquipOrUnequipButtonClicked);
            equipOrUnequipButton.onClick.AddListener(HandleEquipOrUnequipButtonClicked);
        }
        if (openEnhanceButton != null)
        {
            openEnhanceButton.onClick.RemoveListener(HandleOpenEnhanceButtonClicked);
            openEnhanceButton.onClick.AddListener(HandleOpenEnhanceButtonClicked);
        }
        if (lockButton != null)
        {
            lockButton.onClick.RemoveListener(HandleLockButtonClicked);
            lockButton.onClick.AddListener(HandleLockButtonClicked);
        }
        if (salvageButton != null)
        {
            salvageButton.onClick.RemoveListener(HandleSalvageButtonClicked);
            salvageButton.onClick.AddListener(HandleSalvageButtonClicked);
        }
    }

    private void HandleCloseButtonClicked()
    {
        OnCloseRequested?.Invoke();
    }

    private void HandleEquipOrUnequipButtonClicked()
    {
        if (string.IsNullOrEmpty(currentEquipUid)) return;
        if (isEquippedBySelectedHero) OnUnequipRequested?.Invoke(currentEquipUid);
        else OnEquipRequested?.Invoke(currentEquipUid);
    }

    private void HandleOpenEnhanceButtonClicked()
    {
        if (!string.IsNullOrEmpty(currentEquipUid)) OnOpenEnhanceRequested?.Invoke(currentEquipUid);
    }

    private void HandleLockButtonClicked()
    {
        if (!string.IsNullOrEmpty(currentEquipUid)) OnLockToggleRequested?.Invoke(currentEquipUid);
    }

    private void HandleSalvageButtonClicked()
    {
        if (!string.IsNullOrEmpty(currentEquipUid)) OnSalvageRequested?.Invoke(currentEquipUid);
    }
}
