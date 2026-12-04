using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Repository] Gọi Cloud Function <c>getPlayerFullProfile</c> để lấy toàn bộ hồ sơ người chơi:
/// Profile, toàn bộ tướng sở hữu, trang bị đang mặc và cả 3 đội hình (Team1/2/3).
/// </summary>
public class PlayerProfileInspectRepository
{
    private static PlayerProfileInspectRepository instance;
    public static PlayerProfileInspectRepository Instance => instance ?? (instance = new PlayerProfileInspectRepository());

    [Serializable]
    private class GetFullProfilePayload
    {
        public string serverId;
        public string targetUserId;
    }

    public void GetPlayerFullProfile(
        string serverId,
        string targetUserId,
        string currentUserId,
        Action<PlayerFullProfileData> onSuccess,
        Action<string> onFailure)
    {
        string payload = JsonUtility.ToJson(new GetFullProfilePayload
        {
            serverId = NormalizeServerId(serverId),
            targetUserId = (targetUserId ?? "").Trim(),
        });

        FirebaseFunctionsCaller.CallFunction(
            "getPlayerFullProfile",
            payload,
            onSuccess: json =>
            {
                try
                {
                    if (!TryGetResultDict(json, out var res))
                    {
                        onFailure?.Invoke("Phản hồi getPlayerFullProfile không hợp lệ.");
                        return;
                    }

                    if (!res.TryGetValue("profile", out var profObj) ||
                        !(profObj is Dictionary<string, object> profDict))
                    {
                        onFailure?.Invoke("Không có dữ liệu hồ sơ người chơi.");
                        return;
                    }

                    string uid = GetString(profDict, "userId", targetUserId);
                    var profile = new PlayerFullProfileData
                    {
                        Success = GetBool(res, "success", true),
                        IsDetailedLoaded = true,
                        UserId = uid,
                        IsSelf = !string.IsNullOrEmpty(currentUserId) &&
                                 string.Equals(uid, currentUserId, StringComparison.Ordinal),
                        InGameName = GetString(profDict, "inGameName", "Valkyrie"),
                        Level = Mathf.Max(1, GetInt(profDict, "level", 1)),
                        AvatarId = GetString(profDict, "avatarId", "avatar_default"),
                        FrameId = GetString(profDict, "frameId", "frame_default"),
                        AvatarHeroId = GetString(profDict, "avatarHeroId", "hero_hitomi"),
                        TotalCombatPower = GetLong(profDict, "totalCombatPower", 0),
                        MaxStage = GetString(profDict, "maxStage", "1-1"),
                        TotalCampaignStars = GetInt(profDict, "totalCampaignStars", 0),
                        ArenaRank = GetInt(profDict, "arenaRank", 0),
                        ArenaWins = GetInt(profDict, "arenaWins", 0),
                        ArenaLosses = GetInt(profDict, "arenaLosses", 0),
                        OwnedHeroCount = GetInt(profDict, "ownedHeroCount", 0),
                        ActiveTeamIndex = PlayerFormationDocument.ClampTeamIndex(GetInt(profDict, "activeTeamIndex", 1)),
                        Team1 = profDict.TryGetValue("team1", out var t1) ? ParseTeamList(t1) : new List<FormationSlotData>(),
                        Team2 = profDict.TryGetValue("team2", out var t2) ? ParseTeamList(t2) : new List<FormationSlotData>(),
                        Team3 = profDict.TryGetValue("team3", out var t3) ? ParseTeamList(t3) : new List<FormationSlotData>(),
                        Team1CombatPower = GetLong(profDict, "team1Cp", 0),
                        Team2CombatPower = GetLong(profDict, "team2Cp", 0),
                        Team3CombatPower = GetLong(profDict, "team3Cp", 0),
                    };

                    if (profDict.TryGetValue("heroes", out var hObj) && hObj is IDictionary<string, object> hDict)
                    {
                        profile.Heroes = PlayerHeroesDocument.FromDictionary(hDict);
                    }

                    if (profDict.TryGetValue("equipments", out var eObj) && eObj is IDictionary<string, object> eDict)
                    {
                        profile.Equipments = PlayerEquipmentsDocument.FromDictionary(eDict);
                    }

                    if (profile.OwnedHeroCount <= 0 && profile.Heroes?.Heroes != null)
                    {
                        profile.OwnedHeroCount = profile.Heroes.Heroes.Count;
                    }

                    onSuccess?.Invoke(profile);
                }
                catch (Exception ex)
                {
                    onFailure?.Invoke($"Lỗi phân giải hồ sơ người chơi: {ex.Message}");
                }
            },
            onFailure: err => onFailure?.Invoke(err));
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

    private static List<FormationSlotData> ParseTeamList(object teamObj)
    {
        var list = new List<FormationSlotData>();
        if (teamObj is IEnumerable<object> rawList)
        {
            foreach (var item in rawList)
            {
                if (item is IDictionary<string, object> itemDict)
                {
                    string hid = "";
                    if (itemDict.TryGetValue("HeroId", out var h) && h != null) hid = h.ToString();
                    else if (itemDict.TryGetValue("heroId", out var hl) && hl != null) hid = hl.ToString();

                    int slot = 0;
                    if (itemDict.TryGetValue("SlotIndex", out var s) && s != null) slot = Convert.ToInt32(s);
                    else if (itemDict.TryGetValue("slotIndex", out var sl) && sl != null) slot = Convert.ToInt32(sl);

                    if (!string.IsNullOrWhiteSpace(hid))
                    {
                        list.Add(new FormationSlotData(hid.Trim(), slot));
                    }
                }
            }
        }
        return list;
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
