using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Popup/Toolbox xem thông tin chi tiết trang bị ở chế độ chỉ đọc
/// (dùng chung cho <c>PanelViewPlayer</c> và <c>PanelPlayerProfile</c> khi nhấn vào ô trang bị của người chơi).
/// </summary>
public class EquipmentInspectTooltipView : MonoBehaviour
{
    [Header("── Thành Phần Popup ─────────────────────────────")]
    [SerializeField] private Button backdropButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private RectTransform tooltipCard;
    [SerializeField] private float verticalOffset = 18f;
    [SerializeField] private float edgePadding = 28f;
    [SerializeField] private Image cardBorderImage;
    [SerializeField] private Image iconBorderImage;
    [SerializeField] private Image iconImage;
    [SerializeField] private GameObject enhanceBadgeRoot;
    [SerializeField] private TMP_Text enhanceBadgeText;

    [Header("── Văn Bản Chi Tiết Trang Bị ────────────────────")]
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text metaText;
    [SerializeField] private TMP_Text powerText;
    [SerializeField] private TMP_Text mainStatValueText;
    [SerializeField] private TMP_Text subStatsText;
    [SerializeField] private TMP_Text descriptionText;

    public event Action OnClosed;

    public bool IsVisible => gameObject.activeSelf;

    private void Awake()
    {
        AutoFindReferences();
        BindEvents();
    }

    public void AutoFindReferences()
    {
        if (backdropButton == null) backdropButton = GetComponent<Button>();

        Transform card = transform.Find("TooltipCard");
        if (card == null) return;

        if (tooltipCard == null) tooltipCard = card as RectTransform;
        if (cardBorderImage == null) cardBorderImage = card.Find("CardBorder")?.GetComponent<Image>();
        if (closeButton == null) closeButton = card.Find("CloseButton")?.GetComponent<Button>();

        Transform header = card.Find("HeaderRow");
        if (header != null)
        {
            Transform iconBox = header.Find("IconBox");
            if (iconBox != null)
            {
                if (iconBorderImage == null) iconBorderImage = iconBox.Find("IconBorder")?.GetComponent<Image>();
                if (iconImage == null) iconImage = iconBox.Find("Icon")?.GetComponent<Image>();
                if (enhanceBadgeRoot == null) enhanceBadgeRoot = iconBox.Find("EnhanceBadge")?.gameObject;
                if (enhanceBadgeText == null) enhanceBadgeText = iconBox.Find("EnhanceBadge/Text")?.GetComponent<TMP_Text>();
            }

            Transform infoCol = header.Find("InfoCol");
            if (infoCol != null)
            {
                if (nameText == null) nameText = infoCol.Find("NameText")?.GetComponent<TMP_Text>();
                if (metaText == null) metaText = infoCol.Find("MetaText")?.GetComponent<TMP_Text>();
                if (powerText == null) powerText = infoCol.Find("PowerText")?.GetComponent<TMP_Text>();
            }
        }

        if (mainStatValueText == null)
        {
            mainStatValueText = card.Find("MainStatBox/MainStatValueText")?.GetComponent<TMP_Text>();
        }
        if (subStatsText == null)
        {
            subStatsText = card.Find("SubStatsBox/SubStatsText")?.GetComponent<TMP_Text>();
        }
        if (descriptionText == null)
        {
            descriptionText = card.Find("DescriptionText")?.GetComponent<TMP_Text>();
        }
    }

    public void BindEvents()
    {
        if (backdropButton != null)
        {
            backdropButton.onClick.RemoveListener(HandleClose);
            backdropButton.onClick.AddListener(HandleClose);
        }
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(HandleClose);
            closeButton.onClick.AddListener(HandleClose);
        }
    }

    private void HandleClose()
    {
        Hide();
        OnClosed?.Invoke();
    }

    public void Show(EquipmentDisplayData item, RectTransform anchorTarget = null)
    {
        if (item == null)
        {
            Hide();
            return;
        }

        AutoFindReferences();
        BindEvents();

        Color rarityColor = item.RarityColor;

        if (cardBorderImage != null)
        {
            Color border = rarityColor;
            border.a = 0.92f;
            cardBorderImage.color = border;
        }

        if (iconBorderImage != null)
        {
            Color ib = rarityColor;
            ib.a = 0.96f;
            iconBorderImage.color = ib;
        }

        if (iconImage != null)
        {
            iconImage.sprite = item.Icon;
            iconImage.enabled = item.Icon != null;
            iconImage.preserveAspect = true;
        }

        bool hasEnhance = item.EnhanceLevel > 0;
        if (enhanceBadgeRoot != null) enhanceBadgeRoot.SetActive(hasEnhance);
        if (enhanceBadgeText != null && hasEnhance) enhanceBadgeText.text = $"+{item.EnhanceLevel}";

        if (nameText != null)
        {
            nameText.text = item.Name;
            nameText.color = rarityColor;
        }

        if (metaText != null)
        {
            string slotLabel = EquipSlotUtil.GetDisplayName(item.Slot);
            metaText.text = $"{item.RarityName}  •  {slotLabel}  •  Cường hóa +{item.EnhanceLevel}/{item.MaxEnhanceLevel}";
        }

        if (powerText != null)
        {
            powerText.text = $"Lực chiến trang bị: {PlayerWalletDocument.FormatCurrency(item.Power)}";
        }

        if (item.IsDynamic && item.MainStat != null)
        {
            var mainType = item.MainStat.TypeEnum;
            if (mainStatValueText != null)
            {
                mainStatValueText.text = $"{EquipStatUtil.GetDisplayName(mainType)}   <color=#FFD166>+{EquipStatUtil.FormatValue(mainType, item.MainStatEffectiveValue).TrimStart('+')}</color>";
            }

            if (subStatsText != null)
            {
                if (item.SubStats != null && item.SubStats.Count > 0)
                {
                    var sb = new StringBuilder(160);
                    for (int i = 0; i < item.SubStats.Count; i++)
                    {
                        var sub = item.SubStats[i];
                        if (sub == null) continue;
                        var st = sub.TypeEnum;
                        string upgradeTag = sub.UpgradeCount > 0 ? $"  <color=#FFD166>[+{sub.UpgradeCount}]</color>" : "";
                        string valText = EquipStatUtil.FormatValue(st, sub.Value).TrimStart('+');
                        sb.AppendLine($"•  {EquipStatUtil.GetDisplayName(st)}:  <color=#8CFFAA>+{valText}</color>{upgradeTag}");
                    }
                    subStatsText.text = sb.ToString().TrimEnd();
                }
                else
                {
                    subStatsText.text = "<color=#9A94B8>Không có chỉ số phụ.</color>";
                }
            }
        }
        else
        {
            if (mainStatValueText != null)
            {
                mainStatValueText.text = item.FormatStatsSummary();
            }
            if (subStatsText != null)
            {
                subStatsText.text = "<color=#9A94B8>Trang bị chuẩn (không có dòng phụ ngẫu nhiên).</color>";
            }
        }

        if (descriptionText != null)
        {
            descriptionText.text = !string.IsNullOrWhiteSpace(item.Description)
                ? item.Description
                : "Nhấn ra ngoài hoặc nút X để đóng.";
        }

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        Canvas.ForceUpdateCanvases();
        PositionNearAnchor(anchorTarget);
    }

    private void PositionNearAnchor(RectTransform anchorTarget)
    {
        if (tooltipCard == null) return;
        var parentRt = transform as RectTransform;
        if (parentRt == null) return;

        Canvas canvas = GetComponentInParent<Canvas>();
        Camera uiCam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? canvas.worldCamera
            : null;

        Vector2 topLocal;
        Vector2 bottomLocal;

        if (anchorTarget != null)
        {
            Vector3[] corners = new Vector3[4];
            anchorTarget.GetWorldCorners(corners);
            Vector3 topWorld = (corners[1] + corners[2]) * 0.5f;
            Vector3 bottomWorld = (corners[0] + corners[3]) * 0.5f;

            Vector2 topScreen = RectTransformUtility.WorldToScreenPoint(uiCam, topWorld);
            Vector2 bottomScreen = RectTransformUtility.WorldToScreenPoint(uiCam, bottomWorld);

            RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, topScreen, uiCam, out topLocal);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, bottomScreen, uiCam, out bottomLocal);
        }
        else
        {
            Vector2 mouseScreen = Input.mousePosition;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, mouseScreen, uiCam, out topLocal);
            bottomLocal = topLocal;
        }

        Vector2 cardSize = tooltipCard.rect.size;
        if (cardSize.x <= 1f || cardSize.y <= 1f)
        {
            cardSize = tooltipCard.sizeDelta;
        }

        Rect parentRect = parentRt.rect;
        float halfW = cardSize.x * 0.5f;
        float halfH = cardSize.y * 0.5f;

        float posX = topLocal.x;
        float posY = topLocal.y + halfH + verticalOffset;

        if (posY + halfH > parentRect.yMax - edgePadding)
        {
            posY = bottomLocal.y - halfH - verticalOffset;
        }

        posX = Mathf.Clamp(posX, parentRect.xMin + halfW + edgePadding, parentRect.xMax - halfW - edgePadding);
        posY = Mathf.Clamp(posY, parentRect.yMin + halfH + edgePadding, parentRect.yMax - halfH - edgePadding);

        tooltipCard.anchorMin = new Vector2(0.5f, 0.5f);
        tooltipCard.anchorMax = new Vector2(0.5f, 0.5f);
        tooltipCard.pivot = new Vector2(0.5f, 0.5f);
        tooltipCard.anchoredPosition = new Vector2(posX, posY);
    }

    public void Hide()
    {
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }
}
