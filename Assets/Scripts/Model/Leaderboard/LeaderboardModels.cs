using System;
using System.Collections.Generic;
using UnityEngine;

public enum LeaderboardCategory
{
    Level = 0,
    CombatPower = 1,
    Story = 2,
    Arena = 3,
    StrongestValkyria = 4,
}

public static class LeaderboardCategoryUtil
{
    public static readonly LeaderboardCategory[] AllCategories = new[]
    {
        LeaderboardCategory.Level,
        LeaderboardCategory.CombatPower,
        LeaderboardCategory.Story,
        LeaderboardCategory.Arena,
        LeaderboardCategory.StrongestValkyria,
    };

    public static string ToApiKey(LeaderboardCategory category)
    {
        switch (category)
        {
            case LeaderboardCategory.Level: return "level";
            case LeaderboardCategory.Story: return "story";
            case LeaderboardCategory.Arena: return "arena";
            case LeaderboardCategory.StrongestValkyria: return "strongest_valkyria";
            case LeaderboardCategory.CombatPower:
            default:
                return "combat_power";
        }
    }

    public static LeaderboardCategory FromApiKey(string key)
    {
        switch ((key ?? "").Trim().ToLowerInvariant())
        {
            case "level": return LeaderboardCategory.Level;
            case "story": return LeaderboardCategory.Story;
            case "arena": return LeaderboardCategory.Arena;
            case "strongest_valkyria": return LeaderboardCategory.StrongestValkyria;
            default: return LeaderboardCategory.CombatPower;
        }
    }

    public static string GetTabLabel(LeaderboardCategory category)
    {
        switch (category)
        {
            case LeaderboardCategory.Level: return "Cấp Độ";
            case LeaderboardCategory.CombatPower: return "Lực Chiến";
            case LeaderboardCategory.Story: return "Cốt Truyện";
            case LeaderboardCategory.Arena: return "Đấu Trường";
            case LeaderboardCategory.StrongestValkyria: return "Valkyria";
            default: return "Xếp Hạng";
        }
    }

    public static string GetScoreHeaderLabel(LeaderboardCategory category)
    {
        switch (category)
        {
            case LeaderboardCategory.Level: return "Cấp Hiện Tại";
            case LeaderboardCategory.CombatPower: return "Lực Chiến";
            case LeaderboardCategory.Story: return "Ải Cao Nhất";
            case LeaderboardCategory.Arena: return "Hạng Đấu Trường";
            case LeaderboardCategory.StrongestValkyria: return "Lực Chiến Tướng";
            default: return "Điểm";
        }
    }

    public static string GetPanelSubtitle(LeaderboardCategory category)
    {
        switch (category)
        {
            case LeaderboardCategory.Level:
                return "Xếp hạng theo Cấp độ Tài khoản (đồng cấp xét EXP & Lực chiến)";
            case LeaderboardCategory.CombatPower:
                return "Xếp hạng theo Tổng Lực Chiến đội hình xuất trận mạnh nhất";
            case LeaderboardCategory.Story:
                return "Xếp hạng theo Tiến độ ải Cốt truyện & Tổng số sao tích lũy";
            case LeaderboardCategory.Arena:
                return "Bảng xếp hạng vinh danh các đấu sĩ top đầu Đấu Trường PvP";
            case LeaderboardCategory.StrongestValkyria:
                return "Vinh danh Valkyria đơn thể sở hữu Lực Chiến cá nhân cao nhất máy chủ";
            default:
                return "";
        }
    }
}

/// <summary>
/// [Model / DTO] Một dòng trong Bảng Xếp Hạng tổng hợp.
/// </summary>
[Serializable]
public class LeaderboardEntryData
{
    public int Rank = 1;
    public string UserId = "";
    public string PlayerName = "Valkyrie";
    public int Level = 1;
    public string AvatarHeroId = "hero_hitomi";
    public string AvatarId = "";
    public long PrimaryScore = 0;
    public long SecondaryScore = 0;
    public string MetricDisplay = "";
    public string SubtitleText = "";

    // Dùng riêng cho Valkyria mạnh nhất
    public string HeroId = "";
    public string HeroName = "";
    public int HeroLevel = 1;
    public int HeroStar = 1;
    public int HeroQuality = 0;

    // Dùng cho Cốt truyện & Đấu trường
    public string StageLabel = "1-1";
    public int TotalStars = 0;
    public int Wins = 0;
    public int Losses = 0;

    public bool IsCurrentUser = false;

    public string ResolveDisplayTitle(LeaderboardCategory category)
    {
        if (category == LeaderboardCategory.StrongestValkyria && !string.IsNullOrEmpty(HeroName))
        {
            return HeroName;
        }
        return string.IsNullOrEmpty(PlayerName) ? "Valkyrie" : PlayerName;
    }

    public string ResolveAvatarHeroId(LeaderboardCategory category)
    {
        if (category == LeaderboardCategory.StrongestValkyria && !string.IsNullOrEmpty(HeroId))
        {
            return HeroId;
        }
        return string.IsNullOrEmpty(AvatarHeroId) ? "hero_hitomi" : AvatarHeroId;
    }
}

/// <summary>
/// [Model / DTO] Dữ liệu một trang Bảng Xếp Hạng trả về từ Cloud Function <c>getLeaderboard</c>.
/// </summary>
[Serializable]
public class LeaderboardPageData
{
    public bool Success;
    public LeaderboardCategory Category;
    public string UpdatedAtUtc = "";
    public int TotalPlayers;
    public List<LeaderboardEntryData> Entries = new List<LeaderboardEntryData>();
    public LeaderboardEntryData MyEntry;
    public bool IsFromServer;
}

/// <summary>
/// [Model / Fallback] Tạo dữ liệu hiển thị tức thì từ hồ sơ người chơi hiện tại trước khi Server phản hồi.
/// </summary>
public static class LeaderboardFallbackBuilder
{
    public static LeaderboardPageData CreateLocalFallback(LeaderboardCategory category)
    {
        var page = new LeaderboardPageData
        {
            Success = true,
            Category = category,
            UpdatedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm"),
            TotalPlayers = 1,
            IsFromServer = false,
        };

        var mgr = PlayerDataManager.Instance;
        if (mgr == null || !mgr.IsDataLoaded)
        {
            return page;
        }

        string uid = mgr.CurrentUserId ?? "";
        string playerName = mgr.Profile != null && !string.IsNullOrEmpty(mgr.Profile.InGameName)
            ? mgr.Profile.InGameName
            : "Bạn";
        int level = mgr.Profile != null ? Mathf.Max(1, mgr.Profile.Level) : 1;
        long exp = mgr.Profile != null ? Math.Max(0, mgr.Profile.Exp) : 0;
        long totalCp = mgr.Profile != null ? Math.Max(0L, mgr.Profile.TotalCombatPower) : 0L;

        string avatarHero = "hero_hitomi";
        if (mgr.Formation != null)
        {
            var active = mgr.Formation.GetActiveTeam();
            if (active != null && active.Count > 0 && !string.IsNullOrEmpty(active[0].HeroId))
            {
                avatarHero = active[0].HeroId;
            }
        }

        string maxStage = mgr.Progress != null && !string.IsNullOrEmpty(mgr.Progress.MaxStage)
            ? mgr.Progress.MaxStage
            : "1-1";
        int totalStars = 0;
        int clearedStages = 0;
        if (mgr.Progress != null && mgr.Progress.StarsWon != null)
        {
            foreach (var kv in mgr.Progress.StarsWon)
            {
                if (kv.Value > 0)
                {
                    totalStars += kv.Value;
                    clearedStages++;
                }
            }
        }

        LeaderboardEntryData selfEntry = null;

        switch (category)
        {
            case LeaderboardCategory.Level:
                selfEntry = new LeaderboardEntryData
                {
                    Rank = 1,
                    UserId = uid,
                    PlayerName = playerName,
                    Level = level,
                    AvatarHeroId = avatarHero,
                    PrimaryScore = level,
                    SecondaryScore = totalCp,
                    MetricDisplay = $"Lv.{level}",
                    SubtitleText = $"EXP {totalCpFormatted(exp)} · Lực chiến {totalCpFormatted(totalCp)}",
                    IsCurrentUser = true,
                };
                break;

            case LeaderboardCategory.Story:
                selfEntry = new LeaderboardEntryData
                {
                    Rank = 1,
                    UserId = uid,
                    PlayerName = playerName,
                    Level = level,
                    AvatarHeroId = avatarHero,
                    PrimaryScore = totalStars,
                    MetricDisplay = $"Ải {maxStage}",
                    SubtitleText = $"Lv.{level} · ★ {totalStars} Sao · {clearedStages} ải đã vượt",
                    StageLabel = maxStage,
                    TotalStars = totalStars,
                    IsCurrentUser = true,
                };
                break;

            case LeaderboardCategory.Arena:
                var arenaMine = ArenaService.Instance != null ? ArenaService.Instance.MyEntry : null;
                if (arenaMine != null)
                {
                    selfEntry = new LeaderboardEntryData
                    {
                        Rank = Mathf.Max(1, arenaMine.Rank),
                        UserId = uid,
                        PlayerName = string.IsNullOrEmpty(arenaMine.InGameName) ? playerName : arenaMine.InGameName,
                        Level = Mathf.Max(1, arenaMine.Level),
                        AvatarHeroId = string.IsNullOrEmpty(arenaMine.AvatarHeroId) ? avatarHero : arenaMine.AvatarHeroId,
                        PrimaryScore = arenaMine.ArenaCombatPower,
                        MetricDisplay = $"Hạng #{Mathf.Max(1, arenaMine.Rank)}",
                        SubtitleText = $"Lv.{Mathf.Max(1, arenaMine.Level)} · LC {totalCpFormatted(arenaMine.ArenaCombatPower)} · Thắng {arenaMine.Wins} / Bại {arenaMine.Losses}",
                        Wins = arenaMine.Wins,
                        Losses = arenaMine.Losses,
                        IsCurrentUser = true,
                    };
                }
                else
                {
                    selfEntry = new LeaderboardEntryData
                    {
                        Rank = 1,
                        UserId = uid,
                        PlayerName = playerName,
                        Level = level,
                        AvatarHeroId = avatarHero,
                        PrimaryScore = totalCp,
                        MetricDisplay = "Chưa xếp hạng",
                        SubtitleText = $"Lv.{level} · Lực chiến {totalCpFormatted(totalCp)}",
                        IsCurrentUser = true,
                    };
                }
                break;

            case LeaderboardCategory.StrongestValkyria:
                string bestHeroId = avatarHero;
                string bestHeroName = "Hitomi";
                long bestHeroCp = 0;
                int bestHeroLv = 1;
                int bestHeroStar = 1;
                int bestHeroQuality = 0;

                if (mgr.Heroes != null && mgr.Heroes.Heroes != null)
                {
                    foreach (var kv in mgr.Heroes.Heroes)
                    {
                        var h = kv.Value;
                        if (h == null) continue;
                        string hId = string.IsNullOrEmpty(h.HeroId) ? kv.Key : h.HeroId;
                        long cp = mgr.GetHeroCombatPower(hId);
                        if (cp > bestHeroCp || (cp == bestHeroCp && h.Star > bestHeroStar))
                        {
                            bestHeroCp = cp;
                            bestHeroId = hId;
                            bestHeroLv = Mathf.Max(1, h.Level);
                            bestHeroStar = Mathf.Max(1, h.Star);
                            bestHeroQuality = Mathf.Max(0, h.Quality);
                            HeroStats cfg = mgr.ResolveHeroStats(hId);
                            bestHeroName = cfg != null && !string.IsNullOrEmpty(cfg.HeroName) ? cfg.HeroName : hId;
                        }
                    }
                }

                selfEntry = new LeaderboardEntryData
                {
                    Rank = 1,
                    UserId = uid,
                    PlayerName = playerName,
                    Level = level,
                    AvatarHeroId = bestHeroId,
                    HeroId = bestHeroId,
                    HeroName = bestHeroName,
                    HeroLevel = bestHeroLv,
                    HeroStar = bestHeroStar,
                    HeroQuality = bestHeroQuality,
                    PrimaryScore = bestHeroCp,
                    MetricDisplay = totalCpFormatted(bestHeroCp),
                    SubtitleText = $"Chủ sở hữu: {playerName} (Lv.{level}) · ★{bestHeroStar} · Lv.{bestHeroLv}",
                    IsCurrentUser = true,
                };
                break;

            case LeaderboardCategory.CombatPower:
            default:
                selfEntry = new LeaderboardEntryData
                {
                    Rank = 1,
                    UserId = uid,
                    PlayerName = playerName,
                    Level = level,
                    AvatarHeroId = avatarHero,
                    PrimaryScore = totalCp,
                    MetricDisplay = totalCpFormatted(totalCp),
                    SubtitleText = $"Cấp {level} · Ải {maxStage} · ★ {totalStars} Sao",
                    StageLabel = maxStage,
                    TotalStars = totalStars,
                    IsCurrentUser = true,
                };
                break;
        }

        if (selfEntry != null)
        {
            page.MyEntry = selfEntry;
            page.Entries.Add(selfEntry);
        }

        return page;
    }

    private static string totalCpFormatted(long value)
    {
        return PlayerWalletDocument.FormatCurrency(Math.Max(0L, value));
    }
}
