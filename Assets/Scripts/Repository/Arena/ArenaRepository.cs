using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Repository] Giao tiếp với 4 Cloud Functions của Đấu trường:
/// <c>enterArenaAndGetRankings</c>, <c>saveArenaFormation</c>, <c>startArenaChallenge</c>, <c>completeArenaChallenge</c>.
/// </summary>
public class ArenaRepository
{
    private static ArenaRepository instance;
    public static ArenaRepository Instance => instance ?? (instance = new ArenaRepository());

    [Serializable]
    private class ServerOnlyPayload
    {
        public string serverId;
    }

    [Serializable]
    private class FormationSlotDto
    {
        public string HeroId;
        public int SlotIndex;
    }

    [Serializable]
    private class SaveArenaFormationPayload
    {
        public string serverId;
        public List<FormationSlotDto> arenaTeam = new List<FormationSlotDto>();
    }

    [Serializable]
    private class StartChallengePayload
    {
        public string serverId;
        public string targetUserId;
    }

    [Serializable]
    private class CompleteChallengePayload
    {
        public string serverId;
        public string targetUserId;
        public bool isVictory;
    }

    public void EnterArenaAndGetRankings(
        string serverId,
        string currentUserId,
        Action<ArenaOverviewData> onSuccess,
        Action<string> onFailure)
    {
        string payload = JsonUtility.ToJson(new ServerOnlyPayload
        {
            serverId = NormalizeServerId(serverId),
        });

        FirebaseFunctionsCaller.CallFunction(
            "enterArenaAndGetRankings",
            payload,
            onSuccess: json =>
            {
                try
                {
                    if (!TryGetResultDict(json, out var res))
                    {
                        onFailure?.Invoke("Phản hồi enterArenaAndGetRankings không hợp lệ.");
                        return;
                    }

                    var overview = new ArenaOverviewData
                    {
                        Success = GetBool(res, "success", true),
                        RemainingAttempts = GetInt(res, "remainingAttempts", 10),
                        MaxDailyAttempts = GetInt(res, "maxDailyAttempts", 10),
                    };

                    if (res.TryGetValue("myEntry", out var myObj) && myObj is Dictionary<string, object> myDict)
                    {
                        overview.MyEntry = ParsePlayerEntry(myDict, currentUserId);
                    }

                    if (res.TryGetValue("players", out var playersObj) && playersObj is IEnumerable<object> list)
                    {
                        foreach (var item in list)
                        {
                            if (item is Dictionary<string, object> pDict)
                            {
                                overview.Players.Add(ParsePlayerEntry(pDict, currentUserId));
                            }
                        }
                    }

                    onSuccess?.Invoke(overview);
                }
                catch (Exception ex)
                {
                    onFailure?.Invoke($"Lỗi phân giải dữ liệu Đấu trường: {ex.Message}");
                }
            },
            onFailure: err => onFailure?.Invoke(err));
    }

    public void SaveArenaFormation(
        string serverId,
        List<FormationSlotData> arenaTeam,
        Action<List<FormationSlotData>, long, string> onSuccess,
        Action<string> onFailure)
    {
        var dtoList = new List<FormationSlotDto>();
        if (arenaTeam != null)
        {
            for (int i = 0; i < arenaTeam.Count; i++)
            {
                var slot = arenaTeam[i];
                if (slot != null && !string.IsNullOrWhiteSpace(slot.HeroId))
                {
                    dtoList.Add(new FormationSlotDto
                    {
                        HeroId = slot.HeroId.Trim(),
                        SlotIndex = Mathf.Clamp(slot.SlotIndex, 0, 8),
                    });
                }
            }
        }

        string payload = JsonUtility.ToJson(new SaveArenaFormationPayload
        {
            serverId = NormalizeServerId(serverId),
            arenaTeam = dtoList,
        });

        FirebaseFunctionsCaller.CallFunction(
            "saveArenaFormation",
            payload,
            onSuccess: json =>
            {
                try
                {
                    if (!TryGetResultDict(json, out var res))
                    {
                        onFailure?.Invoke("Phản hồi saveArenaFormation không hợp lệ.");
                        return;
                    }

                    var savedTeam = res.TryGetValue("arenaTeam", out var tObj)
                        ? ParseTeamList(tObj)
                        : new List<FormationSlotData>();
                    long cp = GetLong(res, "arenaCombatPower", 0);
                    string avatarHeroId = GetString(res, "avatarHeroId", "hero_hitomi");
                    onSuccess?.Invoke(savedTeam, cp, avatarHeroId);
                }
                catch (Exception ex)
                {
                    onFailure?.Invoke($"Lỗi phân giải saveArenaFormation: {ex.Message}");
                }
            },
            onFailure: err => onFailure?.Invoke(err));
    }

    public void StartArenaChallenge(
        string serverId,
        string targetUserId,
        Action<ArenaChallengeStartOutcome> onSuccess,
        Action<string> onFailure)
    {
        string payload = JsonUtility.ToJson(new StartChallengePayload
        {
            serverId = NormalizeServerId(serverId),
            targetUserId = (targetUserId ?? "").Trim(),
        });

        FirebaseFunctionsCaller.CallFunction(
            "startArenaChallenge",
            payload,
            onSuccess: json =>
            {
                try
                {
                    if (!TryGetResultDict(json, out var res))
                    {
                        onFailure?.Invoke("Phản hồi startArenaChallenge không hợp lệ.");
                        return;
                    }

                    var outcome = new ArenaChallengeStartOutcome
                    {
                        Success = GetBool(res, "success", true),
                        RemainingAttempts = GetInt(res, "remainingAttempts", 0),
                        MaxDailyAttempts = GetInt(res, "maxDailyAttempts", 10),
                        MyRank = GetInt(res, "myRank", 1),
                        MyArenaTeam = res.TryGetValue("myArenaTeam", out var myTeamObj)
                            ? ParseTeamList(myTeamObj)
                            : new List<FormationSlotData>(),
                    };

                    if (res.TryGetValue("opponent", out var oppObj) && oppObj is Dictionary<string, object> oppDict)
                    {
                        var opp = new ArenaOpponentSnapshot
                        {
                            UserId = GetString(oppDict, "userId", targetUserId),
                            InGameName = GetString(oppDict, "inGameName", "Đối thủ"),
                            Level = GetInt(oppDict, "level", 1),
                            Rank = GetInt(oppDict, "rank", 1),
                            AvatarHeroId = GetString(oppDict, "avatarHeroId", "hero_hitomi"),
                            ArenaCombatPower = GetLong(oppDict, "arenaCombatPower", 0),
                            ArenaTeam = oppDict.TryGetValue("arenaTeam", out var otObj)
                                ? ParseTeamList(otObj)
                                : new List<FormationSlotData>(),
                        };

                        if (oppDict.TryGetValue("heroes", out var hObj) && hObj is IDictionary<string, object> hDict)
                        {
                            opp.Heroes = PlayerHeroesDocument.FromDictionary(hDict);
                        }

                        if (oppDict.TryGetValue("equipments", out var eObj) && eObj is IDictionary<string, object> eDict)
                        {
                            opp.Equipments = PlayerEquipmentsDocument.FromDictionary(eDict);
                        }

                        outcome.Opponent = opp;
                    }

                    onSuccess?.Invoke(outcome);
                }
                catch (Exception ex)
                {
                    onFailure?.Invoke($"Lỗi phân giải dữ liệu đối thủ Đấu trường: {ex.Message}");
                }
            },
            onFailure: err => onFailure?.Invoke(err));
    }

    public void CompleteArenaChallenge(
        string serverId,
        string targetUserId,
        bool isVictory,
        Action<ArenaBattleOutcome> onSuccess,
        Action<string> onFailure)
    {
        string payload = JsonUtility.ToJson(new CompleteChallengePayload
        {
            serverId = NormalizeServerId(serverId),
            targetUserId = (targetUserId ?? "").Trim(),
            isVictory = isVictory,
        });

        FirebaseFunctionsCaller.CallFunction(
            "completeArenaChallenge",
            payload,
            onSuccess: json =>
            {
                try
                {
                    if (!TryGetResultDict(json, out var res))
                    {
                        onFailure?.Invoke("Phản hồi completeArenaChallenge không hợp lệ.");
                        return;
                    }

                    var outcome = new ArenaBattleOutcome
                    {
                        Success = GetBool(res, "success", true),
                        IsVictory = GetBool(res, "isVictory", isVictory),
                        OldRank = GetInt(res, "oldRank", 1),
                        NewRank = GetInt(res, "newRank", 1),
                        OpponentNewRank = GetInt(res, "opponentNewRank", 1),
                        RankClimbed = GetBool(res, "rankClimbed", false),
                        GoldReward = GetLong(res, "goldReward", isVictory ? ArenaService.ArenaVictoryGoldReward : 0L),
                    };

                    if (res.TryGetValue("wallet", out var walletObj) &&
                        walletObj is IDictionary<string, object> walletDict)
                    {
                        outcome.UpdatedWallet = PlayerWalletDocument.FromDictionary(walletDict);
                    }

                    onSuccess?.Invoke(outcome);
                }
                catch (Exception ex)
                {
                    onFailure?.Invoke($"Lỗi phân giải completeArenaChallenge: {ex.Message}");
                }
            },
            onFailure: err => onFailure?.Invoke(err));
    }

    public void GetArenaPlayerProfile(
        string serverId,
        string targetUserId,
        string currentUserId,
        Action<ArenaPlayerProfileData> onSuccess,
        Action<string> onFailure)
    {
        string payload = JsonUtility.ToJson(new StartChallengePayload
        {
            serverId = NormalizeServerId(serverId),
            targetUserId = (targetUserId ?? "").Trim(),
        });

        FirebaseFunctionsCaller.CallFunction(
            "getArenaPlayerProfile",
            payload,
            onSuccess: json =>
            {
                try
                {
                    if (!TryGetResultDict(json, out var res))
                    {
                        onFailure?.Invoke("Phản hồi getArenaPlayerProfile không hợp lệ.");
                        return;
                    }

                    if (!res.TryGetValue("profile", out var profObj) ||
                        !(profObj is Dictionary<string, object> profDict))
                    {
                        onFailure?.Invoke("Không có dữ liệu hồ sơ người chơi.");
                        return;
                    }

                    string uid = GetString(profDict, "userId", targetUserId);
                    var profile = new ArenaPlayerProfileData
                    {
                        Success = GetBool(res, "success", true),
                        IsDetailedLoaded = true,
                        UserId = uid,
                        InGameName = GetString(profDict, "inGameName", "Valkyrie"),
                        Level = GetInt(profDict, "level", 1),
                        Rank = GetInt(profDict, "rank", 0),
                        AvatarHeroId = GetString(profDict, "avatarHeroId", "hero_hitomi"),
                        ArenaCombatPower = GetLong(profDict, "arenaCombatPower", 0),
                        TotalCombatPower = GetLong(profDict, "totalCombatPower", 0),
                        Wins = GetInt(profDict, "wins", 0),
                        Losses = GetInt(profDict, "losses", 0),
                        MaxStage = GetString(profDict, "maxStage", "1-1"),
                        OwnedHeroCount = GetInt(profDict, "ownedHeroCount", 0),
                        IsSelf = !string.IsNullOrEmpty(currentUserId) &&
                                 string.Equals(uid, currentUserId, StringComparison.Ordinal),
                        ArenaTeam = profDict.TryGetValue("arenaTeam", out var teamObj)
                            ? ParseTeamList(teamObj)
                            : new List<FormationSlotData>(),
                    };

                    if (profDict.TryGetValue("heroes", out var hObj) && hObj is IDictionary<string, object> hDict)
                    {
                        profile.Heroes = PlayerHeroesDocument.FromDictionary(hDict);
                    }

                    if (profDict.TryGetValue("equipments", out var eObj) && eObj is IDictionary<string, object> eDict)
                    {
                        profile.Equipments = PlayerEquipmentsDocument.FromDictionary(eDict);
                    }

                    onSuccess?.Invoke(profile);
                }
                catch (Exception ex)
                {
                    onFailure?.Invoke($"Lỗi phân giải thông tin người chơi: {ex.Message}");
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

    private static ArenaPlayerEntry ParsePlayerEntry(Dictionary<string, object> d, string currentUserId)
    {
        string uid = GetString(d, "userId", "");
        var entry = new ArenaPlayerEntry
        {
            UserId = uid,
            InGameName = GetString(d, "inGameName", "Valkyrie"),
            Level = GetInt(d, "level", 1),
            AvatarHeroId = GetString(d, "avatarHeroId", "hero_hitomi"),
            Rank = GetInt(d, "rank", 1),
            ArenaCombatPower = GetLong(d, "arenaCombatPower", 0),
            Wins = GetInt(d, "wins", 0),
            Losses = GetInt(d, "losses", 0),
            IsSelf = !string.IsNullOrEmpty(currentUserId) &&
                     string.Equals(uid, currentUserId, StringComparison.Ordinal),
        };

        if (d.TryGetValue("arenaTeam", out var teamObj))
        {
            entry.ArenaTeam = ParseTeamList(teamObj);
        }

        return entry;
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
