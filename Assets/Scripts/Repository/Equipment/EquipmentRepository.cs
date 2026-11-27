using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Repository] Gửi yêu cầu thao tác Trang bị tới Cloud Functions (Zero-Trust Backend).
/// </summary>
public class EquipmentRepository : IEquipmentRepository
{
    public static IEquipmentRepository Instance { get; } = new EquipmentRepository();

    public void EquipHeroEquipment(string serverId, string heroId, string equipUid,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure)
    {
        var json = JsonUtility.ToJson(new HeroEquipPayload
        {
            serverId = serverId,
            heroId = heroId,
            equipUid = equipUid
        });
        CallMutation("equipHeroEquipment", json, onSuccess, onFailure);
    }

    public void UnequipHeroEquipment(string serverId, string heroId, EquipSlot slot,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure)
    {
        var json = JsonUtility.ToJson(new HeroSlotPayload
        {
            serverId = serverId,
            heroId = heroId,
            slot = (int)slot
        });
        CallMutation("unequipHeroEquipment", json, onSuccess, onFailure);
    }

    public void UnequipAllHeroEquipments(string serverId, string heroId,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure)
    {
        var json = JsonUtility.ToJson(new HeroOnlyPayload
        {
            serverId = serverId,
            heroId = heroId
        });
        CallMutation("unequipAllHeroEquipments", json, onSuccess, onFailure);
    }

    public void AutoEquipBestHero(string serverId, string heroId,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure)
    {
        var json = JsonUtility.ToJson(new HeroOnlyPayload
        {
            serverId = serverId,
            heroId = heroId
        });
        CallMutation("autoEquipBestHero", json, onSuccess, onFailure);
    }

    public void EnhanceEquipment(string serverId, string equipUid, int levels,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure)
    {
        var json = JsonUtility.ToJson(new EnhancePayload
        {
            serverId = serverId,
            equipUid = equipUid,
            levels = levels
        });
        CallMutation("enhanceEquipment", json, onSuccess, onFailure);
    }

    public void ToggleEquipmentLock(string serverId, string equipUid,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure)
    {
        var json = JsonUtility.ToJson(new EquipUidPayload
        {
            serverId = serverId,
            equipUid = equipUid
        });
        CallMutation("toggleEquipmentLock", json, onSuccess, onFailure);
    }

    public void SalvageEquipments(string serverId, List<string> equipUids,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure)
    {
        var json = JsonUtility.ToJson(new SalvagePayload
        {
            serverId = serverId,
            equipUids = equipUids ?? new List<string>()
        });
        CallMutation("salvageEquipments", json, onSuccess, onFailure);
    }

    public void GrantEquipments(string serverId, List<string> templateIds,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure)
    {
        var json = JsonUtility.ToJson(new GrantPayload
        {
            serverId = serverId,
            templateIds = templateIds ?? new List<string>()
        });
        CallMutation("grantEquipments", json, onSuccess, onFailure);
    }

    public void GrantRandomEquipments(string serverId, int count, int minRarity, int maxRarity, List<int> slots,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure)
    {
        var json = JsonUtility.ToJson(new RandomGrantPayload
        {
            serverId = serverId,
            count = count,
            minRarity = minRarity,
            maxRarity = maxRarity,
            slots = slots ?? new List<int>()
        });
        CallMutation("grantEquipments", json, onSuccess, onFailure);
    }

    public void SeedEquipmentConfigs(Action<string> onSuccess, Action<string> onFailure)
    {
        FirebaseFunctionsCaller.CallFunction("seedEquipmentConfigs", "{}",
            resp =>
            {
                string msg = "Nạp cấu hình trang bị thành công!";
                try
                {
                    var root = Valkyria.Utils.MiniJson.Deserialize(resp) as Dictionary<string, object>;
                    if (root != null && root.TryGetValue("result", out var resObj) &&
                        resObj is Dictionary<string, object> res &&
                        res.TryGetValue("message", out var msgObj) && msgObj != null)
                    {
                        msg = msgObj.ToString();
                    }
                }
                catch { }
                onSuccess?.Invoke(msg);
            },
            err => onFailure?.Invoke(err));
    }

    private static void CallMutation(string fnName, string jsonPayload,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure)
    {
        FirebaseFunctionsCaller.CallFunction(fnName, jsonPayload,
            resp =>
            {
                try
                {
                    var parsed = ParseResponse(resp);
                    onSuccess?.Invoke(parsed);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[EquipmentRepository] Lỗi đọc phản hồi {fnName}: {ex.Message}");
                    onFailure?.Invoke(ex.Message);
                }
            },
            err => onFailure?.Invoke(err));
    }

    private static EquipmentMutationResponse ParseResponse(string resp)
    {
        var result = new EquipmentMutationResponse();
        var root = Valkyria.Utils.MiniJson.Deserialize(resp) as Dictionary<string, object>;
        if (root == null || !root.TryGetValue("result", out var resObj) ||
            !(resObj is Dictionary<string, object> res))
        {
            return result;
        }

        if (res.TryGetValue("message", out var msgObj) && msgObj != null)
        {
            result.Message = msgObj.ToString();
        }

        if (!res.TryGetValue("data", out var dataObj) || !(dataObj is Dictionary<string, object> data))
        {
            return result;
        }

        if (data.TryGetValue("totalCombatPower", out var cpObj) && cpObj != null)
        {
            result.TotalCombatPower = Convert.ToInt64(cpObj);
        }

        if (data.TryGetValue("heroSlots", out var hsObj) && hsObj is Dictionary<string, object> hsDict)
        {
            foreach (var kv in hsDict)
            {
                result.HeroSlots[kv.Key] = UserHeroData.ParseEquippedSlots(kv.Value);
            }
        }

        if (data.TryGetValue("equipments", out var eqObj) && eqObj is Dictionary<string, object> eqDict)
        {
            foreach (var kv in eqDict)
            {
                if (kv.Value is Dictionary<string, object> sub)
                {
                    result.Equipments[kv.Key] = UserEquipmentData.FromDictionary(kv.Key, sub);
                }
            }
        }

        if (data.TryGetValue("removedEquipUids", out var remObj) && remObj is IEnumerable<object> remList)
        {
            foreach (var item in remList)
            {
                if (item != null) result.RemovedEquipUids.Add(item.ToString());
            }
        }

        if (data.TryGetValue("oldLevel", out var ol) && ol != null) result.OldLevel = Convert.ToInt32(ol);
        if (data.TryGetValue("newLevel", out var nl) && nl != null) result.NewLevel = Convert.ToInt32(nl);
        if (data.TryGetValue("goldSpent", out var gs) && gs != null) result.GoldSpent = Convert.ToInt64(gs);
        if (data.TryGetValue("stonesSpent", out var ss) && ss != null) result.StonesSpent = Convert.ToInt32(ss);
        if (data.TryGetValue("goldGained", out var gg) && gg != null) result.GoldGained = Convert.ToInt64(gg);
        if (data.TryGetValue("stonesGained", out var sg) && sg != null) result.StonesGained = Convert.ToInt32(sg);
        if (data.TryGetValue("newGold", out var ng) && ng != null) result.NewGold = Convert.ToInt64(ng);
        if (data.TryGetValue("remainingStones", out var rs) && rs != null) result.RemainingStones = Convert.ToInt32(rs);
        if (data.TryGetValue("isLocked", out var lk) && lk != null) result.IsLocked = Convert.ToBoolean(lk);

        return result;
    }

    [Serializable]
    private class HeroEquipPayload
    {
        public string serverId;
        public string heroId;
        public string equipUid;
    }

    [Serializable]
    private class HeroSlotPayload
    {
        public string serverId;
        public string heroId;
        public int slot;
    }

    [Serializable]
    private class HeroOnlyPayload
    {
        public string serverId;
        public string heroId;
    }

    [Serializable]
    private class EnhancePayload
    {
        public string serverId;
        public string equipUid;
        public int levels;
    }

    [Serializable]
    private class EquipUidPayload
    {
        public string serverId;
        public string equipUid;
    }

    [Serializable]
    private class SalvagePayload
    {
        public string serverId;
        public List<string> equipUids;
    }

    [Serializable]
    private class GrantPayload
    {
        public string serverId;
        public List<string> templateIds;
    }

    [Serializable]
    private class RandomGrantPayload
    {
        public string serverId;
        public int count;
        public int minRarity;
        public int maxRarity;
        public List<int> slots;
    }
}
