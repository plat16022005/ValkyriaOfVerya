using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Model / Context] Lưu ngữ cảnh trận đấu Chiến dịch hiện tại khi chuyển từ LobbyScene sang BattleScene
/// và cờ yêu cầu mở lại bảng Chiến dịch (PanelSelectBattle) ngay sau khi kết thúc trận đấu quay về LobbyScene.
/// </summary>
public static class CampaignBattleContext
{
    public static bool HasActiveCampaignStage { get; private set; }
    public static int ActiveChapterNumber { get; private set; } = 1;
    public static string ActiveStageId { get; private set; } = "1-1";
    public static CampaignStageConfig ActiveStageConfig { get; private set; }
    public static bool EnergyAlreadyDeducted { get; private set; }

    /// <summary>Cờ báo cho LobbySceneController tự động mở lại PanelSelectBattle ở đúng Chương vừa đánh khi quay về từ BattleScene.</summary>
    public static bool ReturnToCampaignPanelOnLobbyLoad { get; set; }
    public static int ReturnChapterNumber { get; set; } = 1;
    public static string ReturnStageId { get; set; } = "1-1";
    public static string LastBattleSummaryMessage { get; set; } = "";

    public static void SetActiveStage(int chapterNumber, CampaignStageConfig stageConfig, bool energyDeducted)
    {
        HasActiveCampaignStage = stageConfig != null;
        ActiveChapterNumber = Mathf.Max(1, chapterNumber);
        ActiveStageId = stageConfig != null && !string.IsNullOrWhiteSpace(stageConfig.stageId)
            ? stageConfig.stageId.Trim()
            : $"{ActiveChapterNumber}-1";
        ActiveStageConfig = stageConfig;
        EnergyAlreadyDeducted = energyDeducted;

        ReturnChapterNumber = ActiveChapterNumber;
        ReturnStageId = ActiveStageId;
    }

    public static void ClearActiveStage()
    {
        HasActiveCampaignStage = false;
        ActiveStageConfig = null;
        EnergyAlreadyDeducted = false;
    }

    public static void ClearActiveStageAndPrepareLobbyReturn(string summaryMessage = "")
    {
        ReturnToCampaignPanelOnLobbyLoad = true;
        ReturnChapterNumber = ActiveChapterNumber;
        ReturnStageId = ActiveStageId;
        LastBattleSummaryMessage = summaryMessage ?? "";

        HasActiveCampaignStage = false;
        ActiveStageConfig = null;
        EnergyAlreadyDeducted = false;
    }
}

/// <summary>
/// [DTO] Kết quả trả về từ Cloud Function khi bắt đầu vào ải (trừ 5 Năng lượng), hoàn thành ải hoặc nhận Rương mốc sao.
/// </summary>
[Serializable]
public class CampaignOperationOutcome
{
    public bool Success;
    public string Message = "";
    public string StageId = "";
    public string ChestId = "";
    public int StarsWon = 0;
    public bool IsFirstClear = false;
    public int EnergyDeducted = 0;
    public SystemMailRewardsData GrantedRewards = new SystemMailRewardsData();
}

/// <summary>
/// [ViewModel] Dữ liệu hiển thị cho một ô phần thưởng trên khung chi tiết ải (RewardStory.prefab).
/// </summary>
[Serializable]
public class CampaignRewardDisplayItem
{
    public CampaignRewardKind Kind;
    public string ItemId;
    public string DisplayName;
    public int Quantity;
    public bool FirstClearOnly;
    public bool AlreadyClaimedFirstClear;
    public Sprite Icon;
}

/// <summary>
/// [ViewModel] Dữ liệu hiển thị cho một Rương mốc sao Chương (RewardChest.prefab).
/// </summary>
[Serializable]
public class CampaignChestDisplayItem
{
    public string ChestId;
    public int ChapterNumber;
    public int RequiredStars;
    public int CurrentChapterStars;
    public bool IsUnlocked;
    public bool IsClaimed;
    public int ChestVisualTier;
    public Sprite ChestSprite;
    public List<CampaignRewardEntry> Rewards = new List<CampaignRewardEntry>();
    public List<CampaignRewardDisplayItem> RewardDisplayItems = new List<CampaignRewardDisplayItem>();
}
