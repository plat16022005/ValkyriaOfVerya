using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện Bảng Cửa Hàng (<c>PanelShop</c>) trên <c>LobbyScene</c> theo chuẩn MVC 5 lớp.
/// </summary>
public class ShopPanelView : MonoBehaviour
{
    [Serializable]
    public class CategoryTabUI
    {
        public ShopCategory Category;
        public Button Button;
        public Image BackgroundImage;
        public TMP_Text LabelText;
    }

    private static readonly Color ActiveTabBg = new Color(0.45f, 0.20f, 0.82f, 0.96f);
    private static readonly Color InactiveTabBg = new Color(0.16f, 0.08f, 0.34f, 0.90f);
    private static readonly Color ActiveTabText = new Color(1f, 0.90f, 0.45f, 1f);
    private static readonly Color InactiveTabText = new Color(0.78f, 0.74f, 0.94f, 1f);

    [Header("── Header & Tài Nguyên ──────────────────────────")]
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text goldValueText;
    [SerializeField] private TMP_Text gemsValueText;
    [SerializeField] private TMP_Text energyValueText;
    [SerializeField] private TMP_Text resetInfoText;
    [SerializeField] private GameObject statusBadgeRoot;
    [SerializeField] private TMP_Text statusBadgeText;

    [Header("── Sprite Tiền Tệ ───────────────────────────────")]
    [SerializeField] private Sprite goldSprite;
    [SerializeField] private Sprite gemsSprite;
    [SerializeField] private Sprite energySprite;

    [Header("── Tab Danh Mục & Lưới Mặt Hàng ─────────────────")]
    [SerializeField] private List<CategoryTabUI> categoryTabs = new List<CategoryTabUI>();
    [SerializeField] private RectTransform gridContent;
    [SerializeField] private GameObject shopItemCardPrefab;
    [SerializeField] private TMP_Text emptyText;

    [Header("── Popup Xác Nhận Mua Hàng (PanelConfirmPurchase) ──")]
    [SerializeField] private GameObject confirmPopupRoot;
    [SerializeField] private Button confirmBackdropButton;
    [SerializeField] private Button confirmCloseButton;
    [SerializeField] private Image confirmIconBorder;
    [SerializeField] private Image confirmIconImage;
    [SerializeField] private TMP_Text confirmNameText;
    [SerializeField] private TMP_Text confirmDescText;
    [SerializeField] private TMP_Text confirmStockText;
    [SerializeField] private Button confirmQtyMinusBtn;
    [SerializeField] private Button confirmQtyPlusBtn;
    [SerializeField] private Button confirmQtyMaxBtn;
    [SerializeField] private TMP_Text confirmQtyValueText;
    [SerializeField] private Image confirmCurrencyIcon;
    [SerializeField] private TMP_Text confirmTotalPriceText;
    [SerializeField] private Button confirmBuyButton;
    [SerializeField] private TMP_Text confirmBuyLabel;
    [SerializeField] private Button confirmCancelButton;
    [SerializeField] private TMP_Text confirmErrorText;

    [Header("── Popup Kết Quả Mua Hàng (PanelPurchaseResult) ──")]
    [SerializeField] private GameObject resultPopupRoot;
    [SerializeField] private Button resultBackdropButton;
    [SerializeField] private Image resultIconBorder;
    [SerializeField] private Image resultIconImage;
    [SerializeField] private TMP_Text resultTitleText;
    [SerializeField] private TMP_Text resultBodyText;
    [SerializeField] private Button resultOkButton;

    [Header("── Toast Thông Báo ──────────────────────────────")]
    [SerializeField] private GameObject toastRoot;
    [SerializeField] private TMP_Text toastText;

    public Sprite GoldSprite => goldSprite;
    public Sprite GemsSprite => gemsSprite;
    public Sprite EnergySprite => energySprite;

    public event Action OnCloseClicked;
    public event Action<ShopCategory> OnCategorySelected;
    public event Action<ShopOfferData> OnOfferCardClicked;
    public event Action<int> OnConfirmQtyDelta;
    public event Action OnConfirmQtyMaxClicked;
    public event Action OnConfirmBuyClicked;
    public event Action OnConfirmCancelClicked;
    public event Action OnResultOkClicked;

    private readonly List<ShopItemCardView> pooledCards = new List<ShopItemCardView>();
    private bool isBound;

    private void Awake()
    {
        AutoFindReferences();
        BindUIEvents();
        HideConfirmPurchase();
        HidePurchaseResult();
        HideToast();
    }

    public void AutoFindReferences()
    {
        if (shopItemCardPrefab == null)
        {
            shopItemCardPrefab = Resources.Load<GameObject>("Prefabs/UI/ShopItemCard");
#if UNITY_EDITOR
            if (shopItemCardPrefab == null)
            {
                shopItemCardPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/ShopItemCard.prefab");
            }
#endif
        }

        Transform frame = transform.Find("WindowFrame");
        if (frame != null)
        {
            if (closeButton == null) closeButton = frame.Find("CloseButton")?.GetComponent<Button>();

            Transform header = frame.Find("HeaderBar");
            if (header != null)
            {
                if (goldValueText == null) goldValueText = header.Find("CurrencyGroup/GoldPill/ValueText")?.GetComponent<TMP_Text>();
                if (gemsValueText == null) gemsValueText = header.Find("CurrencyGroup/GemsPill/ValueText")?.GetComponent<TMP_Text>();
                if (energyValueText == null) energyValueText = header.Find("CurrencyGroup/EnergyPill/ValueText")?.GetComponent<TMP_Text>();
                if (resetInfoText == null) resetInfoText = header.Find("ResetInfoText")?.GetComponent<TMP_Text>();
                if (statusBadgeRoot == null) statusBadgeRoot = header.Find("StatusBadge")?.gameObject;
                if (statusBadgeText == null) statusBadgeText = header.Find("StatusBadge/Text")?.GetComponent<TMP_Text>();

                Transform tabs = header.Find("CategoryTabs");
                if (tabs != null && (categoryTabs == null || categoryTabs.Count < 4))
                {
                    categoryTabs = new List<CategoryTabUI>(4);
                    AddTabIfFound(tabs, "TabDaily", ShopCategory.Daily);
                    AddTabIfFound(tabs, "TabEquipment", ShopCategory.Equipment);
                    AddTabIfFound(tabs, "TabShards", ShopCategory.Shards);
                    AddTabIfFound(tabs, "TabSpecial", ShopCategory.Special);
                }
            }

            Transform cat = frame.Find("CatalogContainer");
            if (cat != null)
            {
                if (gridContent == null) gridContent = cat.Find("ShopScrollView/Viewport/Content")?.GetComponent<RectTransform>();
                if (emptyText == null) emptyText = cat.Find("EmptyText")?.GetComponent<TMP_Text>();
            }
        }

        if (confirmPopupRoot == null) confirmPopupRoot = transform.Find("PanelConfirmPurchase")?.gameObject;
        if (confirmPopupRoot != null)
        {
            if (confirmBackdropButton == null) confirmBackdropButton = confirmPopupRoot.GetComponent<Button>();
            Transform card = confirmPopupRoot.transform.Find("ConfirmCard");
            if (card != null)
            {
                if (confirmCloseButton == null) confirmCloseButton = card.Find("CloseButton")?.GetComponent<Button>();
                if (confirmIconBorder == null) confirmIconBorder = card.Find("IconBox/IconBorder")?.GetComponent<Image>();
                if (confirmIconImage == null) confirmIconImage = card.Find("IconBox/Icon")?.GetComponent<Image>();
                if (confirmNameText == null) confirmNameText = card.Find("NameText")?.GetComponent<TMP_Text>();
                if (confirmDescText == null) confirmDescText = card.Find("DescText")?.GetComponent<TMP_Text>();
                if (confirmStockText == null) confirmStockText = card.Find("StockText")?.GetComponent<TMP_Text>();
                if (confirmQtyMinusBtn == null) confirmQtyMinusBtn = card.Find("QuantityRow/MinusButton")?.GetComponent<Button>();
                if (confirmQtyPlusBtn == null) confirmQtyPlusBtn = card.Find("QuantityRow/PlusButton")?.GetComponent<Button>();
                if (confirmQtyMaxBtn == null) confirmQtyMaxBtn = card.Find("QuantityRow/MaxButton")?.GetComponent<Button>();
                if (confirmQtyValueText == null) confirmQtyValueText = card.Find("QuantityRow/QtyBox/ValueText")?.GetComponent<TMP_Text>();
                if (confirmCurrencyIcon == null) confirmCurrencyIcon = card.Find("TotalPriceRow/CurrencyIcon")?.GetComponent<Image>();
                if (confirmTotalPriceText == null) confirmTotalPriceText = card.Find("TotalPriceRow/TotalPriceText")?.GetComponent<TMP_Text>();
                if (confirmErrorText == null) confirmErrorText = card.Find("ErrorText")?.GetComponent<TMP_Text>();
                if (confirmBuyButton == null) confirmBuyButton = card.Find("ActionRow/BuyButton")?.GetComponent<Button>();
                if (confirmBuyLabel == null) confirmBuyLabel = card.Find("ActionRow/BuyButton/Text")?.GetComponent<TMP_Text>();
                if (confirmCancelButton == null) confirmCancelButton = card.Find("ActionRow/CancelButton")?.GetComponent<Button>();
            }
        }

        if (resultPopupRoot == null) resultPopupRoot = transform.Find("PanelPurchaseResult")?.gameObject;
        if (resultPopupRoot != null)
        {
            if (resultBackdropButton == null) resultBackdropButton = resultPopupRoot.GetComponent<Button>();
            Transform card = resultPopupRoot.transform.Find("ResultCard");
            if (card != null)
            {
                if (resultIconBorder == null) resultIconBorder = card.Find("IconBox/IconBorder")?.GetComponent<Image>();
                if (resultIconImage == null) resultIconImage = card.Find("IconBox/Icon")?.GetComponent<Image>();
                if (resultTitleText == null) resultTitleText = card.Find("TitleText")?.GetComponent<TMP_Text>();
                if (resultBodyText == null) resultBodyText = card.Find("BodyBox/BodyText")?.GetComponent<TMP_Text>();
                if (resultOkButton == null) resultOkButton = card.Find("OkButton")?.GetComponent<Button>();
            }
        }

        if (toastRoot == null) toastRoot = transform.Find("ToastBanner")?.gameObject;
        if (toastText == null && toastRoot != null) toastText = toastRoot.transform.Find("Text")?.GetComponent<TMP_Text>();
    }

    private void AddTabIfFound(Transform tabsRoot, string childName, ShopCategory cat)
    {
        Transform tr = tabsRoot.Find(childName);
        if (tr == null) return;
        categoryTabs.Add(new CategoryTabUI
        {
            Category = cat,
            Button = tr.GetComponent<Button>(),
            BackgroundImage = tr.GetComponent<Image>(),
            LabelText = tr.Find("Text")?.GetComponent<TMP_Text>(),
        });
    }

    public void BindUIEvents()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(HandleCloseClicked);
            closeButton.onClick.AddListener(HandleCloseClicked);
        }
        if (confirmBackdropButton != null)
        {
            confirmBackdropButton.onClick.RemoveListener(HandleConfirmCancel);
            confirmBackdropButton.onClick.AddListener(HandleConfirmCancel);
        }
        if (confirmCloseButton != null)
        {
            confirmCloseButton.onClick.RemoveListener(HandleConfirmCancel);
            confirmCloseButton.onClick.AddListener(HandleConfirmCancel);
        }
        if (confirmCancelButton != null)
        {
            confirmCancelButton.onClick.RemoveListener(HandleConfirmCancel);
            confirmCancelButton.onClick.AddListener(HandleConfirmCancel);
        }
        if (confirmBuyButton != null)
        {
            confirmBuyButton.onClick.RemoveListener(HandleConfirmBuy);
            confirmBuyButton.onClick.AddListener(HandleConfirmBuy);
        }
        if (confirmQtyMinusBtn != null)
        {
            confirmQtyMinusBtn.onClick.RemoveListener(HandleQtyMinus);
            confirmQtyMinusBtn.onClick.AddListener(HandleQtyMinus);
        }
        if (confirmQtyPlusBtn != null)
        {
            confirmQtyPlusBtn.onClick.RemoveListener(HandleQtyPlus);
            confirmQtyPlusBtn.onClick.AddListener(HandleQtyPlus);
        }
        if (confirmQtyMaxBtn != null)
        {
            confirmQtyMaxBtn.onClick.RemoveListener(HandleQtyMax);
            confirmQtyMaxBtn.onClick.AddListener(HandleQtyMax);
        }
        if (resultBackdropButton != null)
        {
            resultBackdropButton.onClick.RemoveListener(HandleResultOk);
            resultBackdropButton.onClick.AddListener(HandleResultOk);
        }
        if (resultOkButton != null)
        {
            resultOkButton.onClick.RemoveListener(HandleResultOk);
            resultOkButton.onClick.AddListener(HandleResultOk);
        }

        if (isBound) return;

        if (categoryTabs != null)
        {
            for (int i = 0; i < categoryTabs.Count; i++)
            {
                var tab = categoryTabs[i];
                if (tab == null || tab.Button == null) continue;
                ShopCategory capturedCat = tab.Category;
                tab.Button.onClick.RemoveAllListeners();
                tab.Button.onClick.AddListener(() => OnCategorySelected?.Invoke(capturedCat));
            }
        }

        isBound = true;
    }

    private void HandleCloseClicked() => OnCloseClicked?.Invoke();
    private void HandleConfirmCancel() => OnConfirmCancelClicked?.Invoke();
    private void HandleConfirmBuy() => OnConfirmBuyClicked?.Invoke();
    private void HandleQtyMinus() => OnConfirmQtyDelta?.Invoke(-1);
    private void HandleQtyPlus() => OnConfirmQtyDelta?.Invoke(1);
    private void HandleQtyMax() => OnConfirmQtyMaxClicked?.Invoke();
    private void HandleResultOk() => OnResultOkClicked?.Invoke();

    public void Show()
    {
        AutoFindReferences();
        BindUIEvents();
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    public void Hide()
    {
        HideConfirmPurchase();
        HidePurchaseResult();
        HideToast();
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    public void SetStatusBadge(bool visible, string message = "")
    {
        if (statusBadgeRoot != null) statusBadgeRoot.SetActive(visible);
        if (statusBadgeText != null && !string.IsNullOrEmpty(message)) statusBadgeText.text = message;
    }

    public void RenderWallet(long gold, int gems, int energy, int maxEnergy)
    {
        if (goldValueText != null) goldValueText.text = PlayerWalletDocument.FormatCurrency(gold);
        if (gemsValueText != null) gemsValueText.text = PlayerWalletDocument.FormatCurrency(gems);
        if (energyValueText != null) energyValueText.text = $"{energy}/{Mathf.Max(1, maxEnergy)}";
    }

    public void RenderResetInfo(string resetDateUtc)
    {
        if (resetInfoText != null)
        {
            resetInfoText.text = string.IsNullOrWhiteSpace(resetDateUtc)
                ? "Làm mới lượt mua mỗi ngày (00:00 UTC)"
                : $"Chu kỳ ngày UTC: {resetDateUtc}";
        }
    }

    public void RenderCategoryTabs(ShopCategory activeCategory)
    {
        if (categoryTabs == null) return;
        for (int i = 0; i < categoryTabs.Count; i++)
        {
            var tab = categoryTabs[i];
            if (tab == null) continue;
            bool isActive = tab.Category == activeCategory;
            if (tab.BackgroundImage != null) tab.BackgroundImage.color = isActive ? ActiveTabBg : InactiveTabBg;
            if (tab.LabelText != null) tab.LabelText.color = isActive ? ActiveTabText : InactiveTabText;
        }
    }

    public void RenderOffers(
        IReadOnlyList<ShopOfferData> offers,
        Func<ShopOfferData, Sprite> itemIconResolver,
        Func<ShopOfferData, bool> canAffordResolver)
    {
        if (gridContent == null || shopItemCardPrefab == null) return;

        int count = offers != null ? offers.Count : 0;
        if (emptyText != null) emptyText.gameObject.SetActive(count == 0);

        EnsurePooledCardCount(count);

        for (int i = 0; i < pooledCards.Count; i++)
        {
            var card = pooledCards[i];
            if (card == null) continue;

            if (i >= count || offers[i] == null)
            {
                card.gameObject.SetActive(false);
                continue;
            }

            ShopOfferData offer = offers[i];
            card.gameObject.SetActive(true);
            card.gameObject.name = $"ShopCard_{offer.OfferId}";

            Sprite icon = itemIconResolver != null ? itemIconResolver(offer) : null;
            Sprite curIcon = GetCurrencySprite(offer.CurrencyType);
            Color rarityColor = EquipmentConfig.GetRarityColor(offer.Rarity);
            bool canAfford = canAffordResolver != null && canAffordResolver(offer);

            card.Bind(offer, icon, curIcon, rarityColor, canAfford, o => OnOfferCardClicked?.Invoke(o));
        }
    }

    public void ClearSpawnedCards()
    {
        for (int i = pooledCards.Count - 1; i >= 0; i--)
        {
            if (pooledCards[i] != null)
            {
                if (Application.isPlaying) Destroy(pooledCards[i].gameObject);
                else DestroyImmediate(pooledCards[i].gameObject);
            }
        }
        pooledCards.Clear();

        if (gridContent != null)
        {
            for (int i = gridContent.childCount - 1; i >= 0; i--)
            {
                GameObject child = gridContent.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }
    }

    public void ShowConfirmPurchase(
        ShopOfferData offer,
        Sprite itemIcon,
        int quantity,
        bool canAfford,
        bool isBusy)
    {
        if (confirmPopupRoot == null || offer == null) return;

        Color rarityColor = EquipmentConfig.GetRarityColor(offer.Rarity);
        if (confirmIconBorder != null) confirmIconBorder.color = rarityColor;
        if (confirmIconImage != null)
        {
            confirmIconImage.sprite = itemIcon;
            confirmIconImage.enabled = itemIcon != null;
            confirmIconImage.preserveAspect = true;
        }

        if (confirmNameText != null)
        {
            confirmNameText.text = offer.Title;
            confirmNameText.color = rarityColor;
        }

        string rewardPerUnit = offer.RewardType == ShopRewardType.Gold || offer.RewardType == ShopRewardType.Energy
            ? $"+{PlayerWalletDocument.FormatCurrency(offer.RewardQuantity * quantity)}"
            : $"×{offer.RewardQuantity * quantity}";
        if (confirmDescText != null)
        {
            confirmDescText.text = $"{offer.Description}\n<color=#8CFFAA>Nhận tổng: {rewardPerUnit}</color>";
        }

        if (confirmStockText != null)
        {
            confirmStockText.text = $"Giới hạn hôm nay: còn {offer.RemainingStock}/{offer.DailyLimit}";
        }

        bool isEquip = offer.RewardType == ShopRewardType.Equipment;
        if (confirmQtyMinusBtn != null) confirmQtyMinusBtn.interactable = !isBusy && !isEquip && quantity > 1;
        if (confirmQtyPlusBtn != null) confirmQtyPlusBtn.interactable = !isBusy && !isEquip && quantity < offer.RemainingStock && quantity < 10;
        if (confirmQtyMaxBtn != null) confirmQtyMaxBtn.interactable = !isBusy && !isEquip && offer.RemainingStock > 1;
        if (confirmQtyValueText != null) confirmQtyValueText.text = quantity.ToString();

        if (confirmCurrencyIcon != null)
        {
            Sprite cur = GetCurrencySprite(offer.CurrencyType);
            confirmCurrencyIcon.sprite = cur;
            confirmCurrencyIcon.enabled = cur != null;
            confirmCurrencyIcon.preserveAspect = true;
        }

        long totalCost = offer.Price * quantity;
        if (confirmTotalPriceText != null)
        {
            confirmTotalPriceText.text = PlayerWalletDocument.FormatCurrency(totalCost);
            confirmTotalPriceText.color = canAfford ? Color.white : new Color(1f, 0.42f, 0.42f, 1f);
        }

        if (confirmErrorText != null)
        {
            confirmErrorText.text = canAfford ? "" : $"Không đủ {offer.CurrencyLabel}!";
        }

        if (confirmBuyButton != null) confirmBuyButton.interactable = !isBusy && canAfford && !offer.IsSoldOut;
        if (confirmBuyLabel != null) confirmBuyLabel.text = isBusy ? "ĐANG MUA..." : "MUA NGAY";
        if (confirmCancelButton != null) confirmCancelButton.interactable = !isBusy;

        confirmPopupRoot.SetActive(true);
        confirmPopupRoot.transform.SetAsLastSibling();
    }

    public void HideConfirmPurchase()
    {
        if (confirmPopupRoot != null && confirmPopupRoot.activeSelf)
        {
            confirmPopupRoot.SetActive(false);
        }
    }

    public void ShowPurchaseResult(string title, string body, Sprite icon, Color borderColor)
    {
        if (resultPopupRoot == null) return;

        if (resultIconBorder != null) resultIconBorder.color = borderColor;
        if (resultIconImage != null)
        {
            resultIconImage.sprite = icon;
            resultIconImage.enabled = icon != null;
            resultIconImage.preserveAspect = true;
        }
        if (resultTitleText != null) resultTitleText.text = title ?? "MUA THÀNH CÔNG!";
        if (resultBodyText != null) resultBodyText.text = body ?? "";

        resultPopupRoot.SetActive(true);
        resultPopupRoot.transform.SetAsLastSibling();
    }

    public void HidePurchaseResult()
    {
        if (resultPopupRoot != null && resultPopupRoot.activeSelf)
        {
            resultPopupRoot.SetActive(false);
        }
    }

    public void ShowToast(string message)
    {
        if (toastRoot == null) return;
        if (toastText != null) toastText.text = message ?? "";
        toastRoot.SetActive(true);
        toastRoot.transform.SetAsLastSibling();
    }

    public void HideToast()
    {
        if (toastRoot != null && toastRoot.activeSelf)
        {
            toastRoot.SetActive(false);
        }
    }

    public Sprite GetCurrencySprite(ShopCurrencyType currencyType)
    {
        return currencyType == ShopCurrencyType.Gold ? goldSprite : gemsSprite;
    }

    private void EnsurePooledCardCount(int required)
    {
        if (gridContent == null || shopItemCardPrefab == null) return;

        while (pooledCards.Count < required)
        {
            GameObject go = Instantiate(shopItemCardPrefab, gridContent);
            go.transform.localScale = Vector3.one;
            var cardView = go.GetComponent<ShopItemCardView>() ?? go.AddComponent<ShopItemCardView>();
            cardView.AutoFindReferences();
            pooledCards.Add(cardView);
        }
    }
}
