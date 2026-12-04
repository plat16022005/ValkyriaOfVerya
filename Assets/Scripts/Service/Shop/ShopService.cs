using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Service] Quản lý nghiệp vụ Cửa hàng: tải danh mục theo ngày, lọc theo tab, kiểm tra tài nguyên
/// và đồng bộ Wallet / Inventory / Equipments vào <see cref="PlayerDataManager"/> sau khi mua.
/// </summary>
public class ShopService
{
    private static ShopService instance;
    public static ShopService Instance => instance ?? (instance = new ShopService());

    private readonly ShopRepository repository;

    public ShopCatalogData CurrentCatalog { get; private set; }
    public bool IsBusy { get; private set; }
    public bool IsSyncedFromServer { get; private set; }

    public event Action OnShopStateChanged;

    public ShopService() : this(ShopRepository.Instance)
    {
    }

    public ShopService(ShopRepository customRepo)
    {
        repository = customRepo ?? ShopRepository.Instance;
        CurrentCatalog = ShopDefaultCatalog.CreateFallback();
    }

    public List<ShopOfferData> GetOffersByCategory(ShopCategory category)
    {
        var list = new List<ShopOfferData>();
        if (CurrentCatalog == null || CurrentCatalog.Offers == null) return list;

        for (int i = 0; i < CurrentCatalog.Offers.Count; i++)
        {
            var offer = CurrentCatalog.Offers[i];
            if (offer != null && offer.Category == category)
            {
                list.Add(offer);
            }
        }
        return list;
    }

    public bool CanAfford(ShopOfferData offer, int quantity)
    {
        if (offer == null || quantity < 1) return false;
        long total = offer.Price * quantity;
        var mgr = PlayerDataManager.Instance;
        if (mgr == null || mgr.Wallet == null) return true;

        return offer.CurrencyType == ShopCurrencyType.Gold
            ? mgr.Wallet.Gold >= total
            : mgr.Wallet.Gems >= total;
    }

    public void RefreshCatalog(
        Action<ShopCatalogData> onSuccess = null,
        Action<string> onFailure = null)
    {
        IsBusy = true;
        OnShopStateChanged?.Invoke();

        repository.GetShopCatalog(
            ResolveServerId(),
            onSuccess: catalog =>
            {
                IsBusy = false;
                if (catalog != null && catalog.Offers != null && catalog.Offers.Count > 0)
                {
                    CurrentCatalog = catalog;
                    IsSyncedFromServer = true;
                }
                OnShopStateChanged?.Invoke();
                onSuccess?.Invoke(CurrentCatalog);
            },
            onFailure: err =>
            {
                IsBusy = false;
                OnShopStateChanged?.Invoke();
                onFailure?.Invoke(err);
            });
    }

    public void PurchaseOffer(
        ShopOfferData offer,
        int quantity,
        Action<ShopPurchaseResult> onSuccess = null,
        Action<string> onFailure = null)
    {
        if (offer == null || string.IsNullOrWhiteSpace(offer.OfferId))
        {
            onFailure?.Invoke("Mặt hàng không hợp lệ.");
            return;
        }

        int clampedQty = offer.RewardType == ShopRewardType.Equipment
            ? 1
            : Mathf.Clamp(quantity, 1, 10);

        if (offer.IsSoldOut || clampedQty > offer.RemainingStock)
        {
            onFailure?.Invoke("Mặt hàng này đã hết lượt mua trong ngày.");
            return;
        }

        if (!CanAfford(offer, clampedQty))
        {
            string unit = offer.CurrencyType == ShopCurrencyType.Gold ? "Vàng" : "Kim Cương";
            onFailure?.Invoke($"Không đủ {unit} để mua {offer.Title}.");
            return;
        }

        IsBusy = true;
        OnShopStateChanged?.Invoke();

        repository.PurchaseShopItem(
            ResolveServerId(),
            offer.OfferId,
            clampedQty,
            onSuccess: result =>
            {
                IsBusy = false;
                ApplyPurchaseResultToManagers(offer, result);
                OnShopStateChanged?.Invoke();
                onSuccess?.Invoke(result);
            },
            onFailure: err =>
            {
                IsBusy = false;
                OnShopStateChanged?.Invoke();
                onFailure?.Invoke(err);
            });
    }

    private void ApplyPurchaseResultToManagers(ShopOfferData offer, ShopPurchaseResult result)
    {
        if (result == null) return;

        if (offer != null)
        {
            offer.PurchasedToday = result.PurchasedToday;
        }
        if (CurrentCatalog?.Offers != null)
        {
            for (int i = 0; i < CurrentCatalog.Offers.Count; i++)
            {
                var o = CurrentCatalog.Offers[i];
                if (o != null && string.Equals(o.OfferId, result.OfferId, StringComparison.Ordinal))
                {
                    o.PurchasedToday = result.PurchasedToday;
                }
            }
        }

        var mgr = PlayerDataManager.Instance;
        if (mgr == null) return;

        if (result.UpdatedWallet != null)
        {
            mgr.ApplyWallet(result.UpdatedWallet);
        }

        if (result.InventoryDelta != null && result.InventoryDelta.Count > 0)
        {
            var inv = mgr.Inventory ?? new PlayerInventoryDocument();
            if (inv.Items == null) inv.Items = new Dictionary<string, int>();
            foreach (var kv in result.InventoryDelta)
            {
                inv.Items[kv.Key] = kv.Value;
            }
            mgr.ApplyInventory(inv);
        }

        if (result.GrantedEquipments != null && result.GrantedEquipments.Count > 0)
        {
            var eqDoc = mgr.Equipments ?? new PlayerEquipmentsDocument();
            for (int i = 0; i < result.GrantedEquipments.Count; i++)
            {
                eqDoc.Upsert(result.GrantedEquipments[i]);
            }
            mgr.ApplyEquipments(eqDoc);
            EquipmentService.Instance?.NotifyChanged();
        }
    }

    private static string ResolveServerId()
    {
        return PlayerSessionManager.Instance != null && !string.IsNullOrWhiteSpace(PlayerSessionManager.Instance.CurrentServerId)
            ? PlayerSessionManager.Instance.CurrentServerId
            : "server-1";
    }
}
