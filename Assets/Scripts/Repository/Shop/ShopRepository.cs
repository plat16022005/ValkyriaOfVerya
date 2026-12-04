using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Repository] Giao tiếp với 2 Cloud Functions của Cửa hàng:
/// <c>getShopCatalog</c> và <c>purchaseShopItem</c>.
/// </summary>
public class ShopRepository
{
    private static ShopRepository instance;
    public static ShopRepository Instance => instance ?? (instance = new ShopRepository());

    [Serializable]
    private class ServerOnlyPayload
    {
        public string serverId;
    }

    [Serializable]
    private class PurchasePayload
    {
        public string serverId;
        public string offerId;
        public int quantity;
    }

    public void GetShopCatalog(
        string serverId,
        Action<ShopCatalogData> onSuccess,
        Action<string> onFailure)
    {
        string payload = JsonUtility.ToJson(new ServerOnlyPayload
        {
            serverId = NormalizeServerId(serverId),
        });

        FirebaseFunctionsCaller.CallFunction(
            "getShopCatalog",
            payload,
            onSuccess: json =>
            {
                try
                {
                    if (!TryGetResultDict(json, out var res))
                    {
                        onFailure?.Invoke("Phản hồi getShopCatalog không hợp lệ.");
                        return;
                    }

                    var catalog = new ShopCatalogData
                    {
                        Success = GetBool(res, "success", true),
                        ResetDateUtc = GetString(res, "resetDateUtc", ""),
                    };

                    if (res.TryGetValue("items", out var itemsObj) && itemsObj is IEnumerable<object> rawList)
                    {
                        foreach (var item in rawList)
                        {
                            if (item is IDictionary<string, object> d)
                            {
                                catalog.Offers.Add(ParseOffer(d));
                            }
                        }
                    }

                    onSuccess?.Invoke(catalog);
                }
                catch (Exception ex)
                {
                    onFailure?.Invoke($"Lỗi phân giải dữ liệu Cửa hàng: {ex.Message}");
                }
            },
            onFailure: err => onFailure?.Invoke(err));
    }

    public void PurchaseShopItem(
        string serverId,
        string offerId,
        int quantity,
        Action<ShopPurchaseResult> onSuccess,
        Action<string> onFailure)
    {
        string payload = JsonUtility.ToJson(new PurchasePayload
        {
            serverId = NormalizeServerId(serverId),
            offerId = (offerId ?? "").Trim(),
            quantity = Mathf.Clamp(quantity, 1, 10),
        });

        FirebaseFunctionsCaller.CallFunction(
            "purchaseShopItem",
            payload,
            onSuccess: json =>
            {
                try
                {
                    if (!TryGetResultDict(json, out var res))
                    {
                        onFailure?.Invoke("Phản hồi purchaseShopItem không hợp lệ.");
                        return;
                    }

                    var result = new ShopPurchaseResult
                    {
                        Success = GetBool(res, "success", true),
                        Message = GetString(res, "message", "Mua thành công!"),
                        OfferId = GetString(res, "offerId", offerId),
                        Quantity = GetInt(res, "quantity", quantity),
                        PurchasedToday = GetInt(res, "purchasedToday", 0),
                        RemainingStock = GetInt(res, "remainingStock", 0),
                    };

                    if (res.TryGetValue("wallet", out var wObj) && wObj is IDictionary<string, object> wDict)
                    {
                        result.UpdatedWallet = PlayerWalletDocument.FromDictionary(wDict);
                    }

                    if (res.TryGetValue("inventoryDelta", out var invObj) && invObj is IDictionary<string, object> invDict)
                    {
                        foreach (var kv in invDict)
                        {
                            if (kv.Value == null) continue;
                            try
                            {
                                result.InventoryDelta[kv.Key] = Convert.ToInt32(kv.Value);
                            }
                            catch { }
                        }
                    }

                    if (res.TryGetValue("grantedEquipments", out var eqObj) && eqObj is IEnumerable<object> eqList)
                    {
                        foreach (var item in eqList)
                        {
                            if (item is IDictionary<string, object> eqDict)
                            {
                                string uid = GetString(eqDict, "EquipUid", "");
                                result.GrantedEquipments.Add(UserEquipmentData.FromDictionary(uid, eqDict));
                            }
                        }
                    }

                    onSuccess?.Invoke(result);
                }
                catch (Exception ex)
                {
                    onFailure?.Invoke($"Lỗi phân giải kết quả mua hàng: {ex.Message}");
                }
            },
            onFailure: err => onFailure?.Invoke(err));
    }

    private static ShopOfferData ParseOffer(IDictionary<string, object> d)
    {
        return new ShopOfferData
        {
            OfferId = GetString(d, "offerId", ""),
            Category = ParseCategory(GetString(d, "category", "daily")),
            Title = GetString(d, "title", ""),
            Subtitle = GetString(d, "subtitle", ""),
            Description = GetString(d, "description", ""),
            RewardType = ParseRewardType(GetString(d, "rewardType", "item")),
            ItemId = GetString(d, "itemId", ""),
            RewardQuantity = Mathf.Max(1, GetInt(d, "rewardQuantity", 1)),
            CurrencyType = ParseCurrencyType(GetString(d, "currencyType", "gold")),
            Price = Math.Max(0L, GetLong(d, "price", 0)),
            OriginalPrice = Math.Max(0L, GetLong(d, "originalPrice", 0)),
            DiscountPercent = Mathf.Max(0, GetInt(d, "discountPercent", 0)),
            DailyLimit = Mathf.Max(1, GetInt(d, "dailyLimit", 1)),
            PurchasedToday = Mathf.Max(0, GetInt(d, "purchasedToday", 0)),
            Rarity = Mathf.Max(0, GetInt(d, "rarity", 0)),
            EquipSlot = Mathf.Max(0, GetInt(d, "equipSlot", 0)),
            MinRarity = Mathf.Max(0, GetInt(d, "minRarity", 0)),
            MaxRarity = Mathf.Max(0, GetInt(d, "maxRarity", 0)),
        };
    }

    private static ShopCategory ParseCategory(string raw)
    {
        switch ((raw ?? "").Trim().ToLowerInvariant())
        {
            case "equipment": return ShopCategory.Equipment;
            case "shards": return ShopCategory.Shards;
            case "special": return ShopCategory.Special;
            default: return ShopCategory.Daily;
        }
    }

    private static ShopCurrencyType ParseCurrencyType(string raw)
    {
        return string.Equals((raw ?? "").Trim(), "gems", StringComparison.OrdinalIgnoreCase)
            ? ShopCurrencyType.Gems
            : ShopCurrencyType.Gold;
    }

    private static ShopRewardType ParseRewardType(string raw)
    {
        switch ((raw ?? "").Trim().ToLowerInvariant())
        {
            case "equipment": return ShopRewardType.Equipment;
            case "gold": return ShopRewardType.Gold;
            case "energy": return ShopRewardType.Energy;
            default: return ShopRewardType.Item;
        }
    }

    private static string NormalizeServerId(string serverId)
    {
        return string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant();
    }

    private static bool TryGetResultDict(string json, out Dictionary<string, object> result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        var root = Valkyria.Utils.MiniJson.Deserialize(json) as Dictionary<string, object>;
        if (root == null) return false;
        if (root.TryGetValue("result", out var resObj) && resObj is Dictionary<string, object> resDict)
        {
            result = resDict;
            return true;
        }
        result = root;
        return true;
    }

    private static string GetString(IDictionary<string, object> d, string key, string fallback)
    {
        return d != null && d.TryGetValue(key, out var v) && v != null ? v.ToString() : fallback;
    }

    private static int GetInt(IDictionary<string, object> d, string key, int fallback)
    {
        if (d != null && d.TryGetValue(key, out var v) && v != null)
        {
            try { return Convert.ToInt32(v); } catch { }
        }
        return fallback;
    }

    private static long GetLong(IDictionary<string, object> d, string key, long fallback)
    {
        if (d != null && d.TryGetValue(key, out var v) && v != null)
        {
            try { return Convert.ToInt64(v); } catch { }
        }
        return fallback;
    }

    private static bool GetBool(IDictionary<string, object> d, string key, bool fallback)
    {
        if (d != null && d.TryGetValue(key, out var v) && v != null)
        {
            if (v is bool b) return b;
            if (bool.TryParse(v.ToString(), out bool parsed)) return parsed;
        }
        return fallback;
    }
}
