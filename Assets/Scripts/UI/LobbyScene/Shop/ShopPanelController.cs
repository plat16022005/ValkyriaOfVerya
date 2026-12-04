using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối toàn bộ màn hình Cửa Hàng (<c>PanelShop</c>) trên <c>LobbyScene</c> theo chuẩn MVC 5 lớp.
/// </summary>
public class ShopPanelController : MonoBehaviour
{
    [SerializeField] private ShopPanelView view;

    public event Action OnCloseRequested;

    private ShopCategory activeCategory = ShopCategory.Daily;
    private ShopOfferData pendingOffer;
    private int pendingQuantity = 1;
    private float toastHideAtRealtime = -1f;

    private void Awake()
    {
        EnsureView();
        BindEvents();
    }

    private void OnEnable()
    {
        EnsureView();
        BindEvents();
        SubscribeServiceEvents();
    }

    private void OnDisable()
    {
        UnsubscribeServiceEvents();
    }

    private void OnDestroy()
    {
        UnsubscribeServiceEvents();
        UnbindEvents();
    }

    private void Update()
    {
        if (toastHideAtRealtime > 0f && Time.realtimeSinceStartup >= toastHideAtRealtime)
        {
            toastHideAtRealtime = -1f;
            view?.HideToast();
        }
    }

    private void EnsureView()
    {
        if (view == null)
        {
            view = GetComponent<ShopPanelView>() ?? gameObject.AddComponent<ShopPanelView>();
        }
        view.AutoFindReferences();
        view.BindUIEvents();
    }

    private void BindEvents()
    {
        if (view == null) return;
        UnbindEvents();

        view.OnCloseClicked += HandleCloseClicked;
        view.OnCategorySelected += HandleCategorySelected;
        view.OnOfferCardClicked += HandleOfferCardClicked;
        view.OnConfirmQtyDelta += HandleConfirmQtyDelta;
        view.OnConfirmQtyMaxClicked += HandleConfirmQtyMax;
        view.OnConfirmBuyClicked += HandleConfirmBuy;
        view.OnConfirmCancelClicked += HandleConfirmCancel;
        view.OnResultOkClicked += HandleResultOk;
    }

    private void UnbindEvents()
    {
        if (view == null) return;

        view.OnCloseClicked -= HandleCloseClicked;
        view.OnCategorySelected -= HandleCategorySelected;
        view.OnOfferCardClicked -= HandleOfferCardClicked;
        view.OnConfirmQtyDelta -= HandleConfirmQtyDelta;
        view.OnConfirmQtyMaxClicked -= HandleConfirmQtyMax;
        view.OnConfirmBuyClicked -= HandleConfirmBuy;
        view.OnConfirmCancelClicked -= HandleConfirmCancel;
        view.OnResultOkClicked -= HandleResultOk;
    }

    private void SubscribeServiceEvents()
    {
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnWalletUpdated -= HandleWalletUpdated;
            PlayerDataManager.Instance.OnWalletUpdated += HandleWalletUpdated;
        }
        if (ShopService.Instance != null)
        {
            ShopService.Instance.OnShopStateChanged -= HandleShopStateChanged;
            ShopService.Instance.OnShopStateChanged += HandleShopStateChanged;
        }
    }

    private void UnsubscribeServiceEvents()
    {
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnWalletUpdated -= HandleWalletUpdated;
        }
        if (ShopService.Instance != null)
        {
            ShopService.Instance.OnShopStateChanged -= HandleShopStateChanged;
        }
    }

    public void OpenShopPanel(ShopCategory initialCategory = ShopCategory.Daily)
    {
        EnsureView();
        BindEvents();
        SubscribeServiceEvents();

        activeCategory = initialCategory;
        pendingOffer = null;
        pendingQuantity = 1;
        toastHideAtRealtime = -1f;

        view.HideConfirmPurchase();
        view.HidePurchaseResult();
        view.HideToast();
        view.Show();
        view.SetStatusBadge(true, "Đang đồng bộ...");

        RenderAll();

        ShopService.Instance.RefreshCatalog(
            onSuccess: _ =>
            {
                if (this == null || view == null || !gameObject.activeInHierarchy) return;
                view.SetStatusBadge(false);
                RenderAll();
            },
            onFailure: err =>
            {
                if (this == null || view == null || !gameObject.activeInHierarchy) return;
                Debug.LogWarning($"⚠️ [ShopPanelController] Không tải được Shop từ Server: {err}");
                view.SetStatusBadge(true, "Danh mục ngoại tuyến");
                RenderAll();
            });
    }

    public void CloseShopPanel()
    {
        pendingOffer = null;
        toastHideAtRealtime = -1f;
        view?.Hide();
    }

    private void HandleCloseClicked()
    {
        CloseShopPanel();
        OnCloseRequested?.Invoke();
    }

    private void HandleCategorySelected(ShopCategory category)
    {
        if (activeCategory == category) return;
        activeCategory = category;
        RenderCatalog();
    }

    private void HandleOfferCardClicked(ShopOfferData offer)
    {
        if (offer == null || offer.IsSoldOut || ShopService.Instance.IsBusy) return;
        pendingOffer = offer;
        pendingQuantity = 1;
        RenderConfirmPopup();
    }

    private void HandleConfirmQtyDelta(int delta)
    {
        if (pendingOffer == null || pendingOffer.RewardType == ShopRewardType.Equipment) return;
        int maxAllowed = Mathf.Clamp(pendingOffer.RemainingStock, 1, 10);
        pendingQuantity = Mathf.Clamp(pendingQuantity + delta, 1, maxAllowed);
        RenderConfirmPopup();
    }

    private void HandleConfirmQtyMax()
    {
        if (pendingOffer == null || pendingOffer.RewardType == ShopRewardType.Equipment) return;
        pendingQuantity = Mathf.Clamp(pendingOffer.RemainingStock, 1, 10);
        RenderConfirmPopup();
    }

    private void HandleConfirmCancel()
    {
        if (ShopService.Instance.IsBusy) return;
        pendingOffer = null;
        view?.HideConfirmPurchase();
    }

    private void HandleConfirmBuy()
    {
        if (pendingOffer == null || ShopService.Instance.IsBusy) return;

        ShopOfferData targetOffer = pendingOffer;
        int targetQty = pendingQuantity;

        RenderConfirmPopup();

        ShopService.Instance.PurchaseOffer(
            targetOffer,
            targetQty,
            onSuccess: result =>
            {
                if (this == null || view == null) return;
                pendingOffer = null;
                view.HideConfirmPurchase();
                RenderAll();
                ShowResultForPurchase(targetOffer, result);
            },
            onFailure: err =>
            {
                if (this == null || view == null) return;
                RenderConfirmPopup();
                ShowToastMessage(err);
            });
    }

    private void HandleResultOk()
    {
        view?.HidePurchaseResult();
    }

    private void HandleWalletUpdated(PlayerWalletDocument _)
    {
        if (gameObject.activeInHierarchy) RenderAll();
    }

    private void HandleShopStateChanged()
    {
        if (gameObject.activeInHierarchy)
        {
            RenderCatalog();
            if (pendingOffer != null) RenderConfirmPopup();
        }
    }

    private void RenderAll()
    {
        if (view == null) return;
        RenderWallet();
        view.RenderResetInfo(ShopService.Instance.CurrentCatalog?.ResetDateUtc);
        RenderCatalog();
    }

    private void RenderWallet()
    {
        if (view == null) return;
        var wallet = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Wallet : null;
        if (wallet != null)
        {
            view.RenderWallet(wallet.Gold, wallet.Gems, wallet.Energy, wallet.MaxEnergy);
        }
        else
        {
            view.RenderWallet(0, 0, 0, 120);
        }
    }

    private void RenderCatalog()
    {
        if (view == null) return;
        view.RenderCategoryTabs(activeCategory);
        List<ShopOfferData> offers = ShopService.Instance.GetOffersByCategory(activeCategory);
        view.RenderOffers(
            offers,
            ResolveOfferIcon,
            offer => ShopService.Instance.CanAfford(offer, 1));
    }

    private void RenderConfirmPopup()
    {
        if (view == null || pendingOffer == null) return;
        bool canAfford = ShopService.Instance.CanAfford(pendingOffer, pendingQuantity);
        view.ShowConfirmPurchase(
            pendingOffer,
            ResolveOfferIcon(pendingOffer),
            pendingQuantity,
            canAfford,
            ShopService.Instance.IsBusy);
    }

    private void ShowResultForPurchase(ShopOfferData offer, ShopPurchaseResult result)
    {
        if (view == null || offer == null || result == null) return;

        Sprite icon = ResolveOfferIcon(offer);
        Color borderColor = EquipmentConfig.GetRarityColor(offer.Rarity);
        var sb = new StringBuilder(256);

        if (result.GrantedEquipments != null && result.GrantedEquipments.Count > 0)
        {
            UserEquipmentData eq = result.GrantedEquipments[0];
            EquipmentDisplayData disp = EquipmentService.Instance.BuildDisplayData(eq);
            if (disp != null)
            {
                borderColor = disp.RarityColor;
                if (disp.Icon != null) icon = disp.Icon;
                sb.AppendLine($"Bạn nhận được: <b>{disp.Name}</b> ({disp.RarityName})");
                sb.AppendLine();
                sb.Append(EquipmentUiHelper.BuildDetailMetaAndStatsText(disp));
            }
        }
        else
        {
            long totalReward = (long)offer.RewardQuantity * result.Quantity;
            string unitLabel = offer.RewardType == ShopRewardType.Gold
                ? "Vàng"
                : (offer.RewardType == ShopRewardType.Energy ? "Thể lực" : "");
            string amountStr = offer.RewardType == ShopRewardType.Gold || offer.RewardType == ShopRewardType.Energy
                ? $"+{PlayerWalletDocument.FormatCurrency(totalReward)} {unitLabel}"
                : $"×{totalReward}";
            sb.AppendLine($"Bạn đã nhận: <color=#8CFFAA><b>{offer.Title} {amountStr}</b></color>");
            sb.AppendLine();
            sb.Append($"Lượt mua còn lại hôm nay: {result.RemainingStock}/{offer.DailyLimit}");
        }

        view.ShowPurchaseResult("MUA THÀNH CÔNG!", sb.ToString().TrimEnd(), icon, borderColor);
    }

    private void ShowToastMessage(string message)
    {
        if (view == null || string.IsNullOrWhiteSpace(message)) return;
        view.ShowToast(message);
        toastHideAtRealtime = Time.realtimeSinceStartup + 3f;
    }

    private Sprite ResolveOfferIcon(ShopOfferData offer)
    {
        if (offer == null) return null;

        if (offer.RewardType == ShopRewardType.Gold) return view != null ? view.GoldSprite : null;
        if (offer.RewardType == ShopRewardType.Energy) return view != null ? view.EnergySprite : null;

        if (!string.IsNullOrWhiteSpace(offer.ItemId) && ItemDatabaseSO.Instance != null)
        {
            ItemConfigSO cfg = ItemDatabaseSO.Instance.GetItem(offer.ItemId);
            if (cfg != null && cfg.Icon != null) return cfg.Icon;
        }

        return null;
    }
}
