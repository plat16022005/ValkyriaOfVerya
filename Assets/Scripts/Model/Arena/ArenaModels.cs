using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Model / DTO] Một người chơi trên bảng xếp hạng Đấu trường (Arena).
/// </summary>
[Serializable]
public class ArenaPlayerEntry
{
    public string UserId = "";
    public string InGameName = "Valkyrie";
    public int Level = 1;
    public string AvatarHeroId = "hero_hitomi";
    public int Rank = 1;
    public long ArenaCombatPower = 0;
    public List<FormationSlotData> ArenaTeam = new List<FormationSlotData>();
    public int Wins = 0;
    public int Losses = 0;
    public bool IsSelf = false;
}

/// <summary>
/// [Model / DTO] Dữ liệu tổng quan khi mở bảng Đấu trường.
/// </summary>
[Serializable]
public class ArenaOverviewData
{
    public bool Success;
    public string Message = "";
    public ArenaPlayerEntry MyEntry;
    public List<ArenaPlayerEntry> Players = new List<ArenaPlayerEntry>();
    public int RemainingAttempts = 10;
    public int MaxDailyAttempts = 10;
}

/// <summary>
/// [Model / DTO] Bản chụp dữ liệu chiến đấu thực tế của đối thủ khi khiêu chiến Đấu trường.
/// </summary>
[Serializable]
public class ArenaOpponentSnapshot
{
    public string UserId = "";
    public string InGameName = "Đối thủ";
    public int Level = 1;
    public int Rank = 1;
    public string AvatarHeroId = "hero_hitomi";
    public long ArenaCombatPower = 0;
    public List<FormationSlotData> ArenaTeam = new List<FormationSlotData>();
    public PlayerHeroesDocument Heroes = new PlayerHeroesDocument();
    public PlayerEquipmentsDocument Equipments = new PlayerEquipmentsDocument();
}

/// <summary>
/// [Model / DTO] Kết quả gọi Cloud Function <c>startArenaChallenge</c>.
/// </summary>
[Serializable]
public class ArenaChallengeStartOutcome
{
    public bool Success;
    public string Message = "";
    public int RemainingAttempts = 0;
    public int MaxDailyAttempts = 10;
    public int MyRank = 1;
    public List<FormationSlotData> MyArenaTeam = new List<FormationSlotData>();
    public ArenaOpponentSnapshot Opponent;
}

/// <summary>
/// [Model / DTO] Kết quả chốt trận Đấu trường từ Cloud Function <c>completeArenaChallenge</c>.
/// </summary>
[Serializable]
public class ArenaBattleOutcome
{
    public bool Success;
    public string Message = "";
    public bool IsVictory;
    public int OldRank;
    public int NewRank;
    public int OpponentNewRank;
    public bool RankClimbed;
    public long GoldReward;
    public PlayerWalletDocument UpdatedWallet;
}

/// <summary>
/// [Model / DTO] Hồ sơ chi tiết của một người chơi khi xem từ bảng xếp hạng Đấu trường.
/// </summary>
[Serializable]
public class ArenaPlayerProfileData
{
    public bool Success;
    public bool IsDetailedLoaded;
    public string Message = "";
    public string UserId = "";
    public string InGameName = "Valkyrie";
    public int Level = 1;
    public int Rank = 1;
    public string AvatarHeroId = "hero_hitomi";
    public long ArenaCombatPower = 0;
    public long TotalCombatPower = 0;
    public int Wins = 0;
    public int Losses = 0;
    public string MaxStage = "1-1";
    public int OwnedHeroCount = 0;
    public bool IsSelf = false;
    public List<FormationSlotData> ArenaTeam = new List<FormationSlotData>();
    public PlayerHeroesDocument Heroes = new PlayerHeroesDocument();
    public PlayerEquipmentsDocument Equipments = new PlayerEquipmentsDocument();

    public int WinRatePercent => (Wins + Losses) > 0
        ? Mathf.RoundToInt(Wins * 100f / (Wins + Losses))
        : 0;

    public static ArenaPlayerProfileData FromEntry(ArenaPlayerEntry entry)
    {
        var data = new ArenaPlayerProfileData();
        if (entry == null) return data;

        data.Success = true;
        data.IsDetailedLoaded = false;
        data.UserId = entry.UserId ?? "";
        data.InGameName = string.IsNullOrWhiteSpace(entry.InGameName) ? "Valkyrie" : entry.InGameName;
        data.Level = Mathf.Max(1, entry.Level);
        data.Rank = Mathf.Max(0, entry.Rank);
        data.AvatarHeroId = string.IsNullOrWhiteSpace(entry.AvatarHeroId) ? "hero_hitomi" : entry.AvatarHeroId;
        data.ArenaCombatPower = Math.Max(0L, entry.ArenaCombatPower);
        data.TotalCombatPower = Math.Max(0L, entry.ArenaCombatPower);
        data.Wins = Math.Max(0, entry.Wins);
        data.Losses = Math.Max(0, entry.Losses);
        data.IsSelf = entry.IsSelf;
        data.ArenaTeam = new List<FormationSlotData>();

        if (entry.ArenaTeam != null)
        {
            for (int i = 0; i < entry.ArenaTeam.Count; i++)
            {
                var s = entry.ArenaTeam[i];
                if (s != null && !string.IsNullOrWhiteSpace(s.HeroId))
                {
                    data.ArenaTeam.Add(new FormationSlotData(s.HeroId, s.SlotIndex));
                }
            }
        }

        return data;
    }
}

/// <summary>
/// [Model / Context] Lưu ngữ cảnh trận đấu Đấu trường (PvP) xuyên suốt LobbyScene <-> SetupGrid <-> BattleScene.
/// </summary>
public static class ArenaBattleContext
{
    public static bool HasActiveArenaMatch { get; private set; }
    public static ArenaOpponentSnapshot Opponent { get; private set; }
    public static List<FormationSlotData> MyArenaTeam { get; private set; } = new List<FormationSlotData>();
    public static int MyInitialRank { get; private set; } = 1;

    /// <summary>Cờ báo cho LobbyScene tự mở lại PanelBattleArena sau khi rời BattleScene.</summary>
    public static bool ReturnToArenaPanelOnLobbyLoad { get; set; }

    /// <summary>Cờ báo SetupGrid đang mở để chỉnh sửa đội hình Đấu trường (ArenaTeam) thay vì đội hình Chiến dịch 1/2/3.</summary>
    public static bool IsEditingArenaFormationInSetupGrid { get; set; }

    /// <summary>Thông báo kết quả trận Đấu trường (VD: thăng hạng) hiển thị khi quay lại bảng Đấu trường.</summary>
    public static string LastArenaSummaryMessage { get; set; } = "";

    public static void SetActiveArenaMatch(
        ArenaOpponentSnapshot opponent,
        List<FormationSlotData> myArenaTeam,
        int myRank)
    {
        CampaignBattleContext.ClearActiveStage();
        CampaignBattleContext.ReturnToCampaignPanelOnLobbyLoad = false;

        HasActiveArenaMatch = opponent != null;
        Opponent = opponent;
        MyArenaTeam = myArenaTeam != null ? new List<FormationSlotData>(myArenaTeam) : new List<FormationSlotData>();
        MyInitialRank = Mathf.Max(1, myRank);
    }

    public static void ClearActiveArenaMatch()
    {
        HasActiveArenaMatch = false;
        Opponent = null;
        MyArenaTeam = new List<FormationSlotData>();
        MyInitialRank = 1;
    }
}
