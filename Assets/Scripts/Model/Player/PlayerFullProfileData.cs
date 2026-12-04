using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Model / DTO] Hồ sơ đầy đủ của một người chơi bất kỳ (dùng cho màn hình Xem Thông Tin Người Chơi tổng quát):
/// gồm thông tin cá nhân, 3 đội hình (Team 1/2/3), toàn bộ tướng đang sở hữu và trang bị đang mặc.
/// </summary>
[Serializable]
public class PlayerFullProfileData
{
    public bool Success;
    public bool IsDetailedLoaded;
    public bool IsSelf;
    public string Message = "";

    public string UserId = "";
    public string InGameName = "Valkyrie";
    public int Level = 1;
    public string AvatarId = "avatar_default";
    public string FrameId = "frame_default";
    public string AvatarHeroId = "hero_hitomi";

    public long TotalCombatPower = 0;
    public string MaxStage = "1-1";
    public int TotalCampaignStars = 0;
    public int ArenaRank = 0;
    public int ArenaWins = 0;
    public int ArenaLosses = 0;
    public int OwnedHeroCount = 0;

    public int ActiveTeamIndex = 1;
    public List<FormationSlotData> Team1 = new List<FormationSlotData>();
    public List<FormationSlotData> Team2 = new List<FormationSlotData>();
    public List<FormationSlotData> Team3 = new List<FormationSlotData>();

    public long Team1CombatPower = 0;
    public long Team2CombatPower = 0;
    public long Team3CombatPower = 0;

    public PlayerHeroesDocument Heroes = new PlayerHeroesDocument();
    public PlayerEquipmentsDocument Equipments = new PlayerEquipmentsDocument();

    public int WinRatePercent => (ArenaWins + ArenaLosses) > 0
        ? Mathf.RoundToInt(ArenaWins * 100f / (ArenaWins + ArenaLosses))
        : 0;

    public List<FormationSlotData> GetTeam(int teamIndex)
    {
        switch (PlayerFormationDocument.ClampTeamIndex(teamIndex))
        {
            case 2: return Team2 ?? (Team2 = new List<FormationSlotData>());
            case 3: return Team3 ?? (Team3 = new List<FormationSlotData>());
            default: return Team1 ?? (Team1 = new List<FormationSlotData>());
        }
    }

    public long GetTeamCombatPower(int teamIndex)
    {
        switch (PlayerFormationDocument.ClampTeamIndex(teamIndex))
        {
            case 2: return Team2CombatPower;
            case 3: return Team3CombatPower;
            default: return Team1CombatPower;
        }
    }

    public static PlayerFullProfileData CreatePlaceholder(string userId, string previewName = null, bool isSelf = false)
    {
        return new PlayerFullProfileData
        {
            Success = true,
            IsDetailedLoaded = false,
            IsSelf = isSelf,
            UserId = userId ?? "",
            InGameName = string.IsNullOrWhiteSpace(previewName) ? "Valkyrie" : previewName.Trim(),
            Level = 1,
            AvatarHeroId = "hero_hitomi",
            MaxStage = "1-1",
            ActiveTeamIndex = 1,
        };
    }
}
