using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện 1 thẻ mặt hàng trong Cửa hàng (<c>ShopItemCard.prefab</c>).
/// </summary>
public class ShopItemCardView : MonoBehaviour
{
    [Header("── Tham Chiếu Card UI ───────────────────────────")]
    [SerializeField] private Image rarityBorderImage;
    [SerializeField] private Image iconBorderImage;
    [SerializeField] private Image itemIconImage;
    [SerializeField] private GameObject discountBadgeRoot;
    [SerializeField] private TMP_Text discountBadgeText;
    [SerializeField] private TMP_Text stockText;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private Button buyButton;
    [SerializeField] private Image buyButtonImage;
    [SerializeField] private Image currencyIconImage;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private GameObject soldOutOverlay;

    private static readonly Color AffordablePriceColor = Color.white;
    private static readonly Color UnaffordablePriceColor = new Color(1f, 0.42f, 0.42f, 1f);
    private static readonly Color GoldBuyBtnColor = new Color(0.28f, 0.20f, 0.48f, 1f);
    private static readonly Color SoldOutBtnColor = new Color(0.22f, 0.19f, 0.30f, 0.85f);

    private ShopOfferData boundOffer;
    private Action<ShopOfferData> onClickedCallback;

    private void Awake()
    {
        AutoFindReferences();
    }

    public void AutoFindReferences()
    {
        if (rarityBorderImage == null) rarityBorderImage = transform.Find("RarityBorder")?.GetComponent<Image>();
        if (discountBadgeRoot == null) discountBadgeRoot = transform.Find("DiscountBadge")?.gameObject;
        if (discountBadgeText == null) discountBadgeText = transform.Find("DiscountBadge/Text")?.GetComponent<TMP_Text>();
        if (stockText == null) stockText = transform.Find("StockBadge/Text")?.GetComponent<TMP_Text>();

        Transform iconBox = transform.Find("IconBox");
        if (iconBox != null)
        {
            if (iconBorderImage == null) iconBorderImage = iconBox.Find("IconBorder")?.GetComponent<Image>();
            if (itemIconImage == null) itemIconImage = iconBox.Find("Icon")?.GetComponent<Image>();
            if (quantityText == null) quantityText = iconBox.Find("QuantityBadge/Text")?.GetComponent<TMP_Text>();
        }

        if (nameText == null) nameText = transform.Find("NameText")?.GetComponent<TMP_Text>();
        if (subtitleText == null) subtitleText = transform.Find("SubtitleText")?.GetComponent<TMP_Text>();

        Transform buyTr = transform.Find("BuyButton");
        if (buyTr != null)
        {
            if (buyButton == null) buyButton = buyTr.GetComponent<Button>();
            if (buyButtonImage == null) buyButtonImage = buyTr.GetComponent<Image>();
            if (currencyIconImage == null) currencyIconImage = buyTr.Find("CurrencyIcon")?.GetComponent<Image>();
            if (priceText == null) priceText = buyTr.Find("PriceText")?.GetComponent<TMP_Text>();
        }

        if (soldOutOverlay == null) soldOutOverlay = transform.Find("SoldOutOverlay")?.gameObject;
    }

    public void Bind(
        ShopOfferData offer,
        Sprite itemIcon,
        Sprite currencyIcon,
        Color rarityColor,
        bool canAfford,
        Action<ShopOfferData> onClicked)
    {
        AutoFindReferences();
        boundOffer = offer;
        onClickedCallback = onClicked;

        if (offer == null) return;

        if (rarityBorderImage != null)
        {
            Color c = rarityColor;
            c.a = 0.88f;
            rarityBorderImage.color = c;
        }
        if (iconBorderImage != null)
        {
            Color ic = rarityColor;
            ic.a = 0.94f;
            iconBorderImage.color = ic;
        }

        if (itemIconImage != null)
        {
            itemIconImage.sprite = itemIcon;
            itemIconImage.enabled = itemIcon != null;
            itemIconImage.preserveAspect = true;
        }

        if (discountBadgeRoot != null) discountBadgeRoot.SetActive(offer.HasDiscount);
        if (discountBadgeText != null && offer.HasDiscount)
        {
            discountBadgeText.text = $"-{offer.DiscountPercent}%";
        }

        if (stockText != null)
        {
            stockText.text = $"Còn {offer.RemainingStock}/{offer.DailyLimit}";
            stockText.color = offer.IsSoldOut
                ? new Color(1f, 0.45f, 0.45f, 1f)
                : new Color(0.75f, 0.94f, 1f, 1f);
        }

        if (quantityText != null)
        {
            if (offer.RewardType == ShopRewardType.Gold || offer.RewardType == ShopRewardType.Energy)
            {
                quantityText.text = $"+{PlayerWalletDocument.FormatCurrency(offer.RewardQuantity)}";
            }
            else
            {
                quantityText.text = $"×{offer.RewardQuantity}";
            }
        }

        if (nameText != null)
        {
            nameText.text = offer.Title;
            nameText.color = Color.white;
        }

        if (subtitleText != null)
        {
            subtitleText.text = offer.Subtitle;
        }

        if (currencyIconImage != null)
        {
            currencyIconImage.sprite = currencyIcon;
            currencyIconImage.enabled = currencyIcon != null;
            currencyIconImage.preserveAspect = true;
        }

        bool soldOut = offer.IsSoldOut;
        if (soldOutOverlay != null) soldOutOverlay.SetActive(soldOut);

        if (priceText != null)
        {
            priceText.text = soldOut ? "HẾT LƯỢT" : PlayerWalletDocument.FormatCurrency(offer.Price);
            priceText.color = soldOut
                ? new Color(0.85f, 0.82f, 0.92f, 1f)
                : (canAfford ? AffordablePriceColor : UnaffordablePriceColor);
        }

        if (buyButtonImage != null)
        {
            buyButtonImage.color = soldOut ? SoldOutBtnColor : GoldBuyBtnColor;
        }

        if (buyButton != null)
        {
            buyButton.interactable = !soldOut;
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(HandleClicked);
        }
    }

    private void HandleClicked()
    {
        if (boundOffer == null || boundOffer.IsSoldOut) return;
        onClickedCallback?.Invoke(boundOffer);
    }
}
