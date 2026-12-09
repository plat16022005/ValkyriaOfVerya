using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Repository] Gọi Cloud Function <c>completeTutorial</c> để lưu danh sách ID tutorial đã hoàn tất vào <c>UserData/Progress</c>.
/// </summary>
public class TutorialRepository
{
    private static TutorialRepository instance;
    public static TutorialRepository Instance => instance ?? (instance = new TutorialRepository());

    [Serializable]
    private class CompleteTutorialPayload
    {
        public string serverId;
        public List<string> tutorialIds;
    }

    [Serializable]
    private class ClaimTutorialHeroPayload
    {
        public string serverId;
        public string heroId;
        public bool autoDeploy;
        public int preferredSlotIndex;
    }

    [Serializable]
    private class ClaimTutorialItemPayload
    {
        public string serverId;
        public string rewardKey;
    }

    public void CompleteTutorials(
        string serverId,
        IReadOnlyList<string> tutorialIds,
        Action onSuccess = null,
        Action<string> onFailure = null)
    {
        if (tutorialIds == null || tutorialIds.Count == 0)
        {
            onSuccess?.Invoke();
            return;
        }

        var ids = new List<string>(tutorialIds.Count);
        for (int i = 0; i < tutorialIds.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(tutorialIds[i]))
            {
                ids.Add(tutorialIds[i].Trim());
            }
        }

        if (ids.Count == 0)
        {
            onSuccess?.Invoke();
            return;
        }

        string payload = JsonUtility.ToJson(new CompleteTutorialPayload
        {
            serverId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant(),
            tutorialIds = ids,
        });

        FirebaseFunctionsCaller.CallFunction(
            "completeTutorial",
            payload,
            onSuccess: _ => onSuccess?.Invoke(),
            onFailure: err =>
            {
                Debug.LogWarning($"[TutorialRepository] Không thể lưu completeTutorial: {err}");
                onFailure?.Invoke(err);
            });
    }

    public void ClaimTutorialHeroReward(
        string serverId,
        string heroId,
        bool autoDeploy,
        int preferredSlotIndex,
        Action<PlayerHeroesDocument, PlayerFormationDocument, long> onSuccess = null,
        Action<string> onFailure = null)
    {
        if (string.IsNullOrWhiteSpace(heroId))
        {
            onFailure?.Invoke("Thiếu mã tướng.");
            return;
        }

        string payload = JsonUtility.ToJson(new ClaimTutorialHeroPayload
        {
            serverId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant(),
            heroId = heroId.Trim(),
            autoDeploy = autoDeploy,
            preferredSlotIndex = Mathf.Clamp(preferredSlotIndex, 0, 8),
        });

        FirebaseFunctionsCaller.CallFunction(
            "claimTutorialHeroReward",
            payload,
            onSuccess: responseJson =>
            {
                try
                {
                    var root = Valkyria.Utils.MiniJson.Deserialize(responseJson) as Dictionary<string, object>;
                    if (root == null || !root.TryGetValue("result", out var resObj) || !(resObj is Dictionary<string, object> res))
                    {
                        onSuccess?.Invoke(null, null, 0L);
                        return;
                    }

                    PlayerHeroesDocument heroes = res.TryGetValue("heroes", out var hObj) && hObj is Dictionary<string, object> hDict
                        ? PlayerHeroesDocument.FromDictionary(hDict)
                        : null;
                    PlayerFormationDocument formation = res.TryGetValue("formation", out var fObj) && fObj is Dictionary<string, object> fDict
                        ? PlayerFormationDocument.FromDictionary(fDict)
                        : null;
                    long totalCp = res.TryGetValue("totalCombatPower", out var cpObj) && cpObj != null
                        ? Convert.ToInt64(cpObj)
                        : 0L;

                    onSuccess?.Invoke(heroes, formation, totalCp);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[TutorialRepository] Lỗi đọc phản hồi claimTutorialHeroReward: {ex.Message}");
                    onFailure?.Invoke(ex.Message);
                }
            },
            onFailure: err =>
            {
                Debug.LogWarning($"[TutorialRepository] Không thể gọi claimTutorialHeroReward: {err}");
                onFailure?.Invoke(err);
            });
    }

    public class TutorialItemRewardResponse
    {
        public PlayerInventoryDocument Inventory;
        public PlayerEquipmentsDocument Equipments;
        public PlayerWalletDocument Wallet;
        public List<(string itemId, int qty)> GrantedItems = new List<(string itemId, int qty)>();
        public List<UserEquipmentData> GrantedEquipments = new List<UserEquipmentData>();
        public bool NewlyGranted;
    }

    public void ClaimTutorialItemReward(
        string serverId,
        string rewardKey,
        Action<TutorialItemRewardResponse> onSuccess = null,
        Action<string> onFailure = null)
    {
        if (string.IsNullOrWhiteSpace(rewardKey))
        {
            onFailure?.Invoke("Thiếu khóa gói quà tutorial.");
            return;
        }

        string payload = JsonUtility.ToJson(new ClaimTutorialItemPayload
        {
            serverId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant(),
            rewardKey = rewardKey.Trim(),
        });

        FirebaseFunctionsCaller.CallFunction(
            "claimTutorialItemReward",
            payload,
            onSuccess: responseJson =>
            {
                try
                {
                    var result = new TutorialItemRewardResponse();
                    var root = Valkyria.Utils.MiniJson.Deserialize(responseJson) as Dictionary<string, object>;
                    if (root == null || !root.TryGetValue("result", out var resObj) || !(resObj is Dictionary<string, object> res))
                    {
                        onSuccess?.Invoke(result);
                        return;
                    }

                    if (res.TryGetValue("inventory", out var invObj) && invObj is Dictionary<string, object> invDict)
                    {
                        result.Inventory = PlayerInventoryDocument.FromDictionary(invDict);
                    }

                    if (res.TryGetValue("equipments", out var eqObj) && eqObj is Dictionary<string, object> eqDict)
                    {
                        result.Equipments = PlayerEquipmentsDocument.FromDictionary(eqDict);
                    }

                    if (res.TryGetValue("wallet", out var wObj) && wObj is Dictionary<string, object> wDict)
                    {
                        result.Wallet = PlayerWalletDocument.FromDictionary(wDict);
                    }

                    result.NewlyGranted = res.TryGetValue("newlyGranted", out var ngObj) && ngObj != null && Convert.ToBoolean(ngObj);

                    if (res.TryGetValue("grantedItems", out var giObj) && giObj is IList<object> giList)
                    {
                        for (int i = 0; i < giList.Count; i++)
                        {
                            if (giList[i] is Dictionary<string, object> itemDict)
                            {
                                string itemId = itemDict.TryGetValue("ItemId", out var idVal) && idVal != null
                                    ? idVal.ToString()
                                    : string.Empty;
                                int qty = itemDict.TryGetValue("Quantity", out var qtyVal) && qtyVal != null
                                    ? Convert.ToInt32(qtyVal)
                                    : 0;
                                if (!string.IsNullOrEmpty(itemId) && qty > 0)
                                {
                                    result.GrantedItems.Add((itemId, qty));
                                }
                            }
                        }
                    }

                    if (res.TryGetValue("grantedEquipments", out var geObj) && geObj is IList<object> geList)
                    {
                        for (int i = 0; i < geList.Count; i++)
                        {
                            if (geList[i] is Dictionary<string, object> geDict)
                            {
                                string uid = geDict.TryGetValue("EquipUid", out var uidVal) && uidVal != null
                                    ? uidVal.ToString()
                                    : string.Empty;
                                var eq = UserEquipmentData.FromDictionary(uid, geDict);
                                if (eq != null) result.GrantedEquipments.Add(eq);
                            }
                        }
                    }

                    onSuccess?.Invoke(result);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[TutorialRepository] Lỗi đọc phản hồi claimTutorialItemReward: {ex.Message}");
                    onFailure?.Invoke(ex.Message);
                }
            },
            onFailure: err =>
            {
                Debug.LogWarning($"[TutorialRepository] Không thể gọi claimTutorialItemReward: {err}");
                onFailure?.Invoke(err);
            });
    }
}
