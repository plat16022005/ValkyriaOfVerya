using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Repository] Giao tiếp với Cloud Function <c>getLeaderboard</c> để tải Bảng Xếp Hạng máy chủ.
/// </summary>
public class LeaderboardRepository
{
    private static LeaderboardRepository instance;
    public static LeaderboardRepository Instance => instance ?? (instance = new LeaderboardRepository());

    [Serializable]
    private class GetLeaderboardPayload
    {
        public string serverId;
        public string category;
        public int limit;
    }

    public void GetLeaderboard(
        string serverId,
        LeaderboardCategory category,
        int limit,
        Action<LeaderboardPageData> onSuccess,
        Action<string> onFailure)
    {
        string payload = JsonUtility.ToJson(new GetLeaderboardPayload
        {
            serverId = NormalizeServerId(serverId),
            category = LeaderboardCategoryUtil.ToApiKey(category),
            limit = Mathf.Clamp(limit, 1, 50),
        });

        FirebaseFunctionsCaller.CallFunction(
            "getLeaderboard",
            payload,
            onSuccess: json =>
            {
                try
                {
                    if (!TryGetResultDict(json, out var res))
                    {
                        onFailure?.Invoke("Phản hồi getLeaderboard không hợp lệ.");
                        return;
                    }

                    var page = new LeaderboardPageData
                    {
                        Success = GetBool(res, "success", true),
                        Category = LeaderboardCategoryUtil.FromApiKey(GetString(res, "category", LeaderboardCategoryUtil.ToApiKey(category))),
                        UpdatedAtUtc = GetString(res, "updatedAtUtc", ""),
                        TotalPlayers = GetInt(res, "totalPlayers", 0),
                        IsFromServer = true,
                    };

                    if (res.TryGetValue("entries", out var entriesObj) && entriesObj is IEnumerable<object> rawList)
                    {
                        foreach (var item in rawList)
                        {
                            if (item is IDictionary<string, object> d)
                            {
                                page.Entries.Add(ParseEntry(d));
                            }
                        }
                    }

                    if (res.TryGetValue("myEntry", out var myObj) && myObj is IDictionary<string, object> myDict)
                    {
                        page.MyEntry = ParseEntry(myDict);
                    }

                    onSuccess?.Invoke(page);
                }
                catch (Exception ex)
                {
                    onFailure?.Invoke($"Lỗi phân giải dữ liệu Bảng Xếp Hạng: {ex.Message}");
                }
            },
            onFailure: err => onFailure?.Invoke(err));
    }

    private static LeaderboardEntryData ParseEntry(IDictionary<string, object> d)
    {
        return new LeaderboardEntryData
        {
            Rank = Mathf.Max(1, GetInt(d, "rank", 1)),
            UserId = GetString(d, "userId", ""),
            PlayerName = GetString(d, "playerName", "Valkyrie"),
            Level = Mathf.Max(1, GetInt(d, "level", 1)),
            AvatarHeroId = GetString(d, "avatarHeroId", "hero_hitomi"),
            AvatarId = GetString(d, "avatarId", ""),
            PrimaryScore = GetLong(d, "primaryScore", 0),
            SecondaryScore = GetLong(d, "secondaryScore", 0),
            MetricDisplay = GetString(d, "metricDisplay", ""),
            SubtitleText = GetString(d, "subtitleText", ""),
            HeroId = GetString(d, "heroId", ""),
            HeroName = GetString(d, "heroName", ""),
            HeroLevel = GetInt(d, "heroLevel", 1),
            HeroStar = GetInt(d, "heroStar", 1),
            HeroQuality = GetInt(d, "heroQuality", 0),
            StageLabel = GetString(d, "stageLabel", "1-1"),
            TotalStars = GetInt(d, "totalStars", 0),
            Wins = GetInt(d, "wins", 0),
            Losses = GetInt(d, "losses", 0),
            IsCurrentUser = GetBool(d, "isCurrentUser", false),
        };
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
