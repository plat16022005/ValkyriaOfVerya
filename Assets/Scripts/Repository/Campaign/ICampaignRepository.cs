using System;
using System.Collections.Generic;

/// <summary>
/// [Repository Interface] Giao diện kết nối hệ thống Chiến dịch / Cốt truyện với Cloud Functions trên từng Server Shard.
/// </summary>
public interface ICampaignRepository
{
    void StartCampaignStage(
        string serverId,
        string stageId,
        int energyCost,
        Action<CampaignOperationOutcome> onSuccess,
        Action<string> onFailure);

    void ClaimBattleReward(
        string serverId,
        string stageId,
        int starsWon,
        string nextStageId,
        int energyCost,
        bool energyAlreadyDeducted,
        IReadOnlyList<CampaignRewardEntry> configuredRewards,
        Action<CampaignOperationOutcome> onSuccess,
        Action<string> onFailure);

    void ClaimCampaignChest(
        string serverId,
        int chapterNumber,
        string chestId,
        int requiredStars,
        IReadOnlyList<string> chapterStageIds,
        IReadOnlyList<CampaignRewardEntry> configuredRewards,
        Action<CampaignOperationOutcome> onSuccess,
        Action<string> onFailure);
}
