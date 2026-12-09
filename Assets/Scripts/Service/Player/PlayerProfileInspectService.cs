using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Service] Tầng nghiệp vụ tải và cache hồ sơ đầy đủ của một người chơi bất kỳ
/// (bao gồm toàn bộ tướng sở hữu, trang bị đang mặc và 3 đội hình) cho <c>PanelPlayerProfile</c>.
/// </summary>
public class PlayerProfileInspectService
{
    private static PlayerProfileInspectService instance;
    public static PlayerProfileInspectService Instance => instance ?? (instance = new PlayerProfileInspectService());

    private readonly PlayerProfileInspectRepository repository;
    private readonly Dictionary<string, CachedFullProfile> profileCache =
        new Dictionary<string, CachedFullProfile>(StringComparer.Ordinal);
    private const float CacheTtlSeconds = 60f;

    private struct CachedFullProfile
    {
        public PlayerFullProfileData Data;
        public float FetchedAtRealtime;
    }

    public PlayerProfileInspectService() : this(PlayerProfileInspectRepository.Instance)
    {
    }

    public PlayerProfileInspectService(PlayerProfileInspectRepository customRepo)
    {
        repository = customRepo ?? PlayerProfileInspectRepository.Instance;
    }

    public void ClearCache()
    {
        profileCache.Clear();
    }

    public void GetFullPlayerProfile(
        string targetUserId,
        Action<PlayerFullProfileData> onSuccess,
        Action<string> onFailure = null)
    {
        string currentUid = ResolveCurrentUserId();
        string resolvedTargetUid = string.IsNullOrWhiteSpace(targetUserId) ? currentUid : targetUserId.Trim();

        if (string.IsNullOrWhiteSpace(resolvedTargetUid))
        {
            onFailure?.Invoke("ID người chơi không hợp lệ.");
            return;
        }

        bool isSelf = !string.IsNullOrEmpty(currentUid) &&
                      string.Equals(resolvedTargetUid, currentUid, StringComparison.Ordinal);

        if (isSelf && PlayerDataManager.Instance != null && PlayerDataManager.Instance.IsDataLoaded)
        {
            onSuccess?.Invoke(BuildLocalSelfProfile(resolvedTargetUid));
            return;
        }

        if (profileCache.TryGetValue(resolvedTargetUid, out var cached) &&
            cached.Data != null &&
            (Time.realtimeSinceStartup - cached.FetchedAtRealtime) <= CacheTtlSeconds)
        {
            onSuccess?.Invoke(cached.Data);
            return;
        }

        repository.GetPlayerFullProfile(
            ResolveServerId(),
            resolvedTargetUid,
            currentUid,
            onSuccess: profile =>
            {
                if (profile != null)
                {
                    profileCache[resolvedTargetUid] = new CachedFullProfile
                    {
                        Data = profile,
                        FetchedAtRealtime = Time.realtimeSinceStartup,
                    };
                }
                onSuccess?.Invoke(profile);
            },
            onFailure: err => onFailure?.Invoke(err));
    }

    private static PlayerFullProfileData BuildLocalSelfProfile(string uid)
    {
        var mgr = PlayerDataManager.Instance;
        var formation = mgr.Formation ?? new PlayerFormationDocument();

        var t1 = CloneSlots(formation.GetTeam(1));
        var t2 = CloneSlots(formation.GetTeam(2));
        var t3 = CloneSlots(formation.GetTeam(3));
        int activeIdx = PlayerFormationDocument.ClampTeamIndex(formation.ActiveTeamIndex);

        long cp1 = ComputeLocalTeamCp(t1, mgr);
        long cp2 = ComputeLocalTeamCp(t2, mgr);
        long cp3 = ComputeLocalTeamCp(t3, mgr);
        long activeCp = activeIdx == 2 ? cp2 : (activeIdx == 3 ? cp3 : cp1);
        if (activeCp <= 0 && mgr.Profile != null) activeCp = mgr.Profile.TotalCombatPower;

        int totalStars = 0;
        if (mgr.Progress?.StarsWon != null)
        {
            foreach (var kv in mgr.Progress.StarsWon)
            {
                totalStars += Mathf.Max(0, kv.Value);
            }
        }

        var arenaEntry = ArenaService.Instance != null ? ArenaService.Instance.MyEntry : null;
        string avatarHero = arenaEntry != null && !string.IsNullOrWhiteSpace(arenaEntry.AvatarHeroId)
            ? arenaEntry.AvatarHeroId
            : PickFallbackAvatarHero(formation.GetActiveTeam(), mgr.Heroes);

        return new PlayerFullProfileData
        {
            Success = true,
            IsDetailedLoaded = true,
            IsSelf = true,
            UserId = uid,
            InGameName = mgr.Profile != null && !string.IsNullOrWhiteSpace(mgr.Profile.InGameName) ? mgr.Profile.InGameName : "Valkyrie",
            Level = mgr.Profile != null ? Mathf.Max(1, mgr.Profile.Level) : 1,
            AvatarId = mgr.Profile != null ? mgr.Profile.AvatarId : "avatar_default",
            FrameId = mgr.Profile != null ? mgr.Profile.FrameId : "frame_default",
            AvatarHeroId = avatarHero,
            TotalCombatPower = activeCp,
            MaxStage = mgr.Progress != null && !string.IsNullOrWhiteSpace(mgr.Progress.MaxStage) ? mgr.Progress.MaxStage : "1-1",
            TotalCampaignStars = totalStars,
            ArenaRank = arenaEntry != null ? arenaEntry.Rank : 0,
            ArenaWins = arenaEntry != null ? arenaEntry.Wins : 0,
            ArenaLosses = arenaEntry != null ? arenaEntry.Losses : 0,
            OwnedHeroCount = mgr.Heroes?.Heroes != null ? mgr.Heroes.Heroes.Count : 0,
            ActiveTeamIndex = activeIdx,
            Team1 = t1,
            Team2 = t2,
            Team3 = t3,
            Team1CombatPower = cp1,
            Team2CombatPower = cp2,
            Team3CombatPower = cp3,
            Heroes = mgr.Heroes ?? new PlayerHeroesDocument(),
            Equipments = mgr.Equipments ?? new PlayerEquipmentsDocument(),
        };
    }

    private static long ComputeLocalTeamCp(List<FormationSlotData> slots, PlayerDataManager mgr)
    {
        if (slots == null || mgr == null) return 0;
        long total = 0;
        for (int i = 0; i < slots.Count; i++)
        {
            var s = slots[i];
            if (s != null && !string.IsNullOrWhiteSpace(s.HeroId))
            {
                total += mgr.GetHeroCombatPower(s.HeroId);
            }
        }
        return total;
    }

    private static List<FormationSlotData> CloneSlots(List<FormationSlotData> source)
    {
        var list = new List<FormationSlotData>();
        if (source == null) return list;
        for (int i = 0; i < source.Count; i++)
        {
            var s = source[i];
            if (s != null && !string.IsNullOrWhiteSpace(s.HeroId))
            {
                list.Add(new FormationSlotData(s.HeroId, s.SlotIndex));
            }
        }
        return list;
    }

    private static string PickFallbackAvatarHero(List<FormationSlotData> activeTeam, PlayerHeroesDocument heroes)
    {
        if (activeTeam != null && activeTeam.Count > 0 && !string.IsNullOrWhiteSpace(activeTeam[0].HeroId))
        {
            return activeTeam[0].HeroId;
        }
        if (heroes?.Heroes != null)
        {
            foreach (var kv in heroes.Heroes)
            {
                if (!string.IsNullOrWhiteSpace(kv.Key)) return kv.Key;
            }
        }
        return "hero_hitomi";
    }

    private static string ResolveServerId()
    {
        return PlayerSessionManager.Instance != null && !string.IsNullOrWhiteSpace(PlayerSessionManager.Instance.CurrentServerId)
            ? PlayerSessionManager.Instance.CurrentServerId
            : "server-1";
    }

    private static string ResolveCurrentUserId()
    {
        if (FirebaseAuthService.Instance != null && FirebaseAuthService.Instance.CurrentUser != null)
        {
            return FirebaseAuthService.Instance.CurrentUser.UserId;
        }
        if (PlayerDataManager.Instance != null && !string.IsNullOrEmpty(PlayerDataManager.Instance.CurrentUserId))
        {
            return PlayerDataManager.Instance.CurrentUserId;
        }
        return "";
    }
}
