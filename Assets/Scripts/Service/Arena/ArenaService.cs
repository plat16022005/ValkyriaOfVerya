using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Service] Tầng nghiệp vụ quản lý trạng thái Đấu trường (BXH, lượt đánh, đội hình Đấu trường, khiêu chiến PvP).
/// </summary>
public class ArenaService
{
    public const int ArenaVictoryGoldReward = 20000;

    private static ArenaService instance;
    public static ArenaService Instance => instance ?? (instance = new ArenaService());

    private readonly ArenaRepository repository;

    public ArenaPlayerEntry MyEntry { get; private set; }
    public List<ArenaPlayerEntry> Players { get; private set; } = new List<ArenaPlayerEntry>();
    public int RemainingAttempts { get; private set; } = 10;
    public int MaxDailyAttempts { get; private set; } = 10;
    public bool IsBusy { get; private set; }

    public event Action OnArenaStateChanged;

    public ArenaService() : this(ArenaRepository.Instance)
    {
    }

    public ArenaService(ArenaRepository customRepo)
    {
        repository = customRepo ?? ArenaRepository.Instance;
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

    /// <summary>
    /// Lấy đội hình Đấu trường của người chơi hiện tại (nếu chưa có thì mặc định setup Hitomi ở ô giữa).
    /// </summary>
    public List<FormationSlotData> GetMyArenaTeamOrDefault()
    {
        if (MyEntry != null && MyEntry.ArenaTeam != null && MyEntry.ArenaTeam.Count > 0)
        {
            return CloneTeam(MyEntry.ArenaTeam);
        }

        if (PlayerDataManager.Instance != null &&
            PlayerDataManager.Instance.Formation != null &&
            PlayerDataManager.Instance.Formation.ArenaTeam != null &&
            PlayerDataManager.Instance.Formation.ArenaTeam.Count > 0)
        {
            return CloneTeam(PlayerDataManager.Instance.Formation.ArenaTeam);
        }

        return new List<FormationSlotData>
        {
            new FormationSlotData("hero_hitomi", 4),
        };
    }

    public void EnterArenaAndRefresh(
        Action<ArenaOverviewData> onSuccess = null,
        Action<string> onFailure = null)
    {
        IsBusy = true;
        OnArenaStateChanged?.Invoke();

        repository.EnterArenaAndGetRankings(
            ResolveServerId(),
            ResolveCurrentUserId(),
            onSuccess: overview =>
            {
                IsBusy = false;
                MyEntry = overview.MyEntry;
                Players = overview.Players ?? new List<ArenaPlayerEntry>();
                RemainingAttempts = overview.RemainingAttempts;
                MaxDailyAttempts = overview.MaxDailyAttempts;

                SyncArenaTeamIntoPlayerDataManager(MyEntry?.ArenaTeam);
                OnArenaStateChanged?.Invoke();
                onSuccess?.Invoke(overview);
            },
            onFailure: err =>
            {
                IsBusy = false;
                OnArenaStateChanged?.Invoke();
                onFailure?.Invoke(err);
            });
    }

    public void SaveArenaFormation(
        List<FormationSlotData> arenaTeam,
        Action onSuccess = null,
        Action<string> onFailure = null)
    {
        if (arenaTeam == null || arenaTeam.Count < 1)
        {
            onFailure?.Invoke("Đội hình Đấu trường phải có ít nhất 1 nhân vật.");
            return;
        }

        IsBusy = true;
        OnArenaStateChanged?.Invoke();

        repository.SaveArenaFormation(
            ResolveServerId(),
            arenaTeam,
            onSuccess: (savedTeam, cp, avatarHeroId) =>
            {
                IsBusy = false;
                if (MyEntry != null)
                {
                    MyEntry.ArenaTeam = CloneTeam(savedTeam);
                    MyEntry.ArenaCombatPower = cp;
                    MyEntry.AvatarHeroId = avatarHeroId;
                }

                SyncArenaTeamIntoPlayerDataManager(savedTeam);
                OnArenaStateChanged?.Invoke();
                onSuccess?.Invoke();
            },
            onFailure: err =>
            {
                IsBusy = false;
                OnArenaStateChanged?.Invoke();
                onFailure?.Invoke(err);
            });
    }

    public void ChallengePlayer(
        ArenaPlayerEntry target,
        Action onReadyToEnterBattle,
        Action<string> onFailure = null)
    {
        if (target == null || string.IsNullOrWhiteSpace(target.UserId))
        {
            onFailure?.Invoke("Thông tin đối thủ không hợp lệ.");
            return;
        }

        if (target.IsSelf)
        {
            onFailure?.Invoke("Không thể khiêu chiến chính mình.");
            return;
        }

        if (RemainingAttempts <= 0)
        {
            onFailure?.Invoke("Bạn đã hết lượt khiêu chiến Đấu trường hôm nay.");
            return;
        }

        IsBusy = true;
        OnArenaStateChanged?.Invoke();

        repository.StartArenaChallenge(
            ResolveServerId(),
            target.UserId,
            onSuccess: outcome =>
            {
                IsBusy = false;
                RemainingAttempts = outcome.RemainingAttempts;
                MaxDailyAttempts = outcome.MaxDailyAttempts;

                var myTeam = outcome.MyArenaTeam != null && outcome.MyArenaTeam.Count > 0
                    ? outcome.MyArenaTeam
                    : GetMyArenaTeamOrDefault();

                SyncArenaTeamIntoPlayerDataManager(myTeam);
                ArenaBattleContext.SetActiveArenaMatch(outcome.Opponent, myTeam, outcome.MyRank);

                OnArenaStateChanged?.Invoke();
                onReadyToEnterBattle?.Invoke();
            },
            onFailure: err =>
            {
                IsBusy = false;
                OnArenaStateChanged?.Invoke();
                onFailure?.Invoke(err);
            });
    }

    public void CompleteArenaBattle(
        bool isVictory,
        Action<ArenaBattleOutcome> onCompleted = null)
    {
        if (!ArenaBattleContext.HasActiveArenaMatch || ArenaBattleContext.Opponent == null)
        {
            onCompleted?.Invoke(new ArenaBattleOutcome { Success = false, IsVictory = isVictory });
            return;
        }

        string targetUid = ArenaBattleContext.Opponent.UserId;
        repository.CompleteArenaChallenge(
            ResolveServerId(),
            targetUid,
            isVictory,
            onSuccess: outcome =>
            {
                if (MyEntry != null && outcome.NewRank > 0)
                {
                    MyEntry.Rank = outcome.NewRank;
                }
                if (outcome.UpdatedWallet != null && PlayerDataManager.Instance != null)
                {
                    PlayerDataManager.Instance.ApplyWallet(outcome.UpdatedWallet);
                }
                OnArenaStateChanged?.Invoke();
                onCompleted?.Invoke(outcome);
            },
            onFailure: err =>
            {
                Debug.LogWarning($"⚠️ [ArenaService] completeArenaChallenge lỗi: {err}");
                onCompleted?.Invoke(new ArenaBattleOutcome
                {
                    Success = false,
                    Message = err,
                    IsVictory = isVictory,
                    OldRank = ArenaBattleContext.MyInitialRank,
                    NewRank = ArenaBattleContext.MyInitialRank,
                });
            });
    }

    private static void SyncArenaTeamIntoPlayerDataManager(List<FormationSlotData> arenaTeam)
    {
        if (PlayerDataManager.Instance == null || arenaTeam == null) return;
        var formation = PlayerDataManager.Instance.Formation ?? new PlayerFormationDocument();
        formation.ArenaTeam = CloneTeam(arenaTeam);
        PlayerDataManager.Instance.ApplyFormation(formation);
    }

    private static List<FormationSlotData> CloneTeam(List<FormationSlotData> source)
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
}
