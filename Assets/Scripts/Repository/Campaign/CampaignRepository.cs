using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Repository] Tầng giao tiếp với Cloud Functions (startCampaignStage, claimBattleReward, claimCampaignChest)
/// và đồng bộ trực tiếp Wallet, Inventory, Progress trả về từ Server vào PlayerDataManager.
/// </summary>
public class CampaignRepository : ICampaignRepository
{
    private static CampaignRepository instance;
    public static CampaignRepository Instance => instance ?? (instance = new CampaignRepository());

    [Serializable]
    private class RewardEntryDto
    {
        public string rewardKind;
        public string itemId;
        public string itemName;
        public int quantity;
        public bool firstClearOnly;
    }

    [Serializable]
    private class StartStagePayload
    {
        public string serverId;
        public string stageId;
        public int energyCost;
    }

    [Serializable]
    private class ClaimBattlePayload
    {
        public string serverId;
        public string stageId;
        public int starsWon;
        public string nextStageId;
        public int energyCost;
        public bool energyAlreadyDeducted;
        public List<RewardEntryDto> rewards = new List<RewardEntryDto>();
    }

    [Serializable]
    private class ClaimChestPayload
    {
        public string serverId;
        public int chapterNumber;
        public string chestId;
        public int requiredStars;
        public List<string> chapterStageIds = new List<string>();
        public List<RewardEntryDto> rewards = new List<RewardEntryDto>();
    }

    public void StartCampaignStage(
        string serverId,
        string stageId,
        int energyCost,
        Action<CampaignOperationOutcome> onSuccess,
        Action<string> onFailure)
    {
        string normalizedServer = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant();
        string normalizedStage = CampaignDatabaseSO.NormalizeStageId(stageId);

        string payload = JsonUtility.ToJson(new StartStagePayload
        {
            serverId = normalizedServer,
            stageId = normalizedStage,
            energyCost = Mathf.Max(0, energyCost)
        });

        FirebaseFunctionsCaller.CallFunction(
            "startCampaignStage",
            payload,
            onSuccess: json => ParseOperationResponse(json, normalizedStage, "", onSuccess, onFailure),
            onFailure: err => onFailure?.Invoke(err));
    }

    public void ClaimBattleReward(
        string serverId,
        string stageId,
        int starsWon,
        string nextStageId,
        int energyCost,
        bool energyAlreadyDeducted,
        IReadOnlyList<CampaignRewardEntry> configuredRewards,
        Action<CampaignOperationOutcome> onSuccess,
        Action<string> onFailure)
    {
        string normalizedServer = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant();
        string normalizedStage = CampaignDatabaseSO.NormalizeStageId(stageId);

        var dtoList = ConvertRewardsToDto(configuredRewards);
        string payload = JsonUtility.ToJson(new ClaimBattlePayload
        {
            serverId = normalizedServer,
            stageId = normalizedStage,
            starsWon = Mathf.Clamp(starsWon, 1, 3),
            nextStageId = CampaignDatabaseSO.NormalizeStageId(nextStageId),
            energyCost = Mathf.Max(0, energyCost),
            energyAlreadyDeducted = energyAlreadyDeducted,
            rewards = dtoList
        });

        FirebaseFunctionsCaller.CallFunction(
            "claimBattleReward",
            payload,
            onSuccess: json => ParseOperationResponse(json, normalizedStage, "", onSuccess, onFailure),
            onFailure: err => onFailure?.Invoke(err));
    }

    public void ClaimCampaignChest(
        string serverId,
        int chapterNumber,
        string chestId,
        int requiredStars,
        IReadOnlyList<string> chapterStageIds,
        IReadOnlyList<CampaignRewardEntry> configuredRewards,
        Action<CampaignOperationOutcome> onSuccess,
        Action<string> onFailure)
    {
        string normalizedServer = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant();
        string cleanChestId = (chestId ?? "").Trim();

        var stagesList = new List<string>();
        if (chapterStageIds != null)
        {
            for (int i = 0; i < chapterStageIds.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(chapterStageIds[i]))
                {
                    stagesList.Add(CampaignDatabaseSO.NormalizeStageId(chapterStageIds[i]));
                }
            }
        }

        string payload = JsonUtility.ToJson(new ClaimChestPayload
        {
            serverId = normalizedServer,
            chapterNumber = Mathf.Max(1, chapterNumber),
            chestId = cleanChestId,
            requiredStars = Mathf.Max(1, requiredStars),
            chapterStageIds = stagesList,
            rewards = ConvertRewardsToDto(configuredRewards)
        });

        FirebaseFunctionsCaller.CallFunction(
            "claimCampaignChest",
            payload,
            onSuccess: json => ParseOperationResponse(json, "", cleanChestId, onSuccess, onFailure),
            onFailure: err => onFailure?.Invoke(err));
    }

    private static List<RewardEntryDto> ConvertRewardsToDto(IReadOnlyList<CampaignRewardEntry> rewards)
    {
        var list = new List<RewardEntryDto>();
        if (rewards == null) return list;

        for (int i = 0; i < rewards.Count; i++)
        {
            var r = rewards[i];
            if (r == null || r.quantity <= 0) continue;

            list.Add(new RewardEntryDto
            {
                rewardKind = r.rewardKind.ToString().ToUpperInvariant(),
                itemId = r.ResolvedItemId,
                itemName = r.GetDisplayName(),
                quantity = r.quantity,
                firstClearOnly = r.firstClearOnly
            });
        }
        return list;
    }

    private static void ParseOperationResponse(
        string responseJson,
        string fallbackStageId,
        string fallbackChestId,
        Action<CampaignOperationOutcome> onSuccess,
        Action<string> onFailure)
    {
        try
        {
            var root = Valkyria.Utils.MiniJson.Deserialize(responseJson) as Dictionary<string, object>;
            if (root == null || !root.TryGetValue("result", out object resObj) || !(resObj is Dictionary<string, object> res))
            {
                onFailure?.Invoke("Phản hồi Chiến dịch từ máy chủ không hợp lệ.");
                return;
            }

            var outcome = new CampaignOperationOutcome
            {
                Success = SystemMailRewardItemData.TryGetBool(res, true, "success"),
                Message = SystemMailRewardItemData.TryGetString(res, "message"),
                StageId = fallbackStageId,
                ChestId = fallbackChestId
            };

            if (res.TryGetValue("data", out object dataObj) && dataObj is Dictionary<string, object> data)
            {
                string serverStage = SystemMailRewardItemData.TryGetString(data, "stageId", "StageId");
                if (!string.IsNullOrWhiteSpace(serverStage))
                {
                    outcome.StageId = CampaignDatabaseSO.NormalizeStageId(serverStage);
                }

                string serverChest = SystemMailRewardItemData.TryGetString(data, "chestId", "ChestId");
                if (!string.IsNullOrWhiteSpace(serverChest))
                {
                    outcome.ChestId = serverChest.Trim();
                }

                outcome.StarsWon = SystemMailRewardItemData.TryGetInt(data, 0, "starsWon", "StarsWon");
                outcome.IsFirstClear = SystemMailRewardItemData.TryGetBool(data, false, "isFirstClear", "IsFirstClear");
                outcome.EnergyDeducted = SystemMailRewardItemData.TryGetInt(data, 0, "energyDeducted", "EnergyDeducted");

                if (data.TryGetValue("rewards", out object rewObj) && rewObj is IDictionary<string, object> rewDict)
                {
                    outcome.GrantedRewards = SystemMailRewardsData.FromDictionary(rewDict);
                }

                var mgr = PlayerDataManager.Instance;
                if (mgr != null)
                {
                    if (data.TryGetValue("wallet", out object wObj) && wObj is IDictionary<string, object> wDict)
                    {
                        mgr.ApplyWallet(PlayerWalletDocument.FromDictionary(wDict));
                    }

                    if (data.TryGetValue("inventory", out object invObj) && invObj is IDictionary<string, object> invDict)
                    {
                        mgr.ApplyInventory(PlayerInventoryDocument.FromDictionary(invDict));
                        InventoryService.Instance?.NotifyInventoryChanged();
                    }

                    if (data.TryGetValue("progress", out object progObj) && progObj is IDictionary<string, object> progDict)
                    {
                        var parsedProgress = PlayerProgressDocument.FromDictionary(progDict);
                        if (!progDict.ContainsKey("CompletedTutorials") &&
                            !progDict.ContainsKey("completedTutorials") &&
                            mgr.Progress != null &&
                            mgr.Progress.CompletedTutorials != null)
                        {
                            foreach (string completedId in mgr.Progress.CompletedTutorials)
                            {
                                if (!string.IsNullOrWhiteSpace(completedId))
                                {
                                    parsedProgress.CompletedTutorials.Add(completedId);
                                }
                            }
                        }
                        mgr.ApplyProgress(parsedProgress);
                    }
                }
            }

            onSuccess?.Invoke(outcome);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[CampaignRepository] Lỗi phân giải phản hồi Chiến dịch: {ex.Message}");
            onFailure?.Invoke(ex.Message);
        }
    }
}
