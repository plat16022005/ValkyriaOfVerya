using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;


/// <summary>
/// [Manager] Bộ điều phối vòng đời và các lượt chiến đấu trên Lưới 3x3.
/// Hỗ trợ kiểm thử trực tiếp qua Console với các thông báo và sơ đồ trực quan.
/// </summary>
public class GridBattleManager
{
    public BattleGrid Grid { get; private set; }
    public BattleTurnQueue TurnQueue { get; private set; }
    public ISkillPointService SkillPointService { get; private set; }
    public BattleState State { get; private set; } = BattleState.NotStarted;

    public int CurrentTurnNumber { get; private set; } = 0;
    public HeroCombatController CurrentActiveHero { get; private set; }

    // Events
    public event Action<HeroCombatController> OnTurnStarted;
    public event Action<HeroCombatController, SkillResult> OnSkillCast;
    public event Action<HeroCombatController> OnTurnFinished;
    public event Action<BattleState> OnBattleEnded;

    public static GridBattleManager Instance { get; private set; }

    public GridBattleManager(BattleGrid grid = null, ISkillPointService spService = null)
    {
        Instance = this;
        Grid = grid ?? new BattleGrid();
        SkillPointService = spService ?? new SkillPointService(startPoints: 3, maxPoints: 5);
        TurnQueue = new BattleTurnQueue();
    }

    /// <summary>
    /// Thưởng thêm một lượt hành động tức thì cho Tướng (Extra Turn - ví dụ: Nội tại Setsuna khi hạ gục địch).
    /// </summary>
    public void GrantExtraTurn(HeroCombatController hero)
    {
        if (hero == null || hero.IsDead) return;
        TurnQueue?.GrantExtraTurn(hero);
    }

    /// <summary>
    /// Bắt đầu trận chiến với đội hình đã được bố trí sẵn trên Lưới.
    /// </summary>
    public void StartBattle(bool verboseLog = true)
    {
        Instance = this;
        State = BattleState.InProgress;
        CurrentTurnNumber = 0;

        List<HeroCombatController> allAllies = Grid.GetHeroes(TeamSide.Ally, aliveOnly: true);
        List<HeroCombatController> allEnemies = Grid.GetHeroes(TeamSide.Enemy, aliveOnly: true);

        if (verboseLog)
        {
            Debug.Log("╔════════════════════════════════════════════════════════════════════════╗");
            Debug.Log("║            ⚔️ BẮT ĐẦU TRẬN ĐẤU TRÊN LƯỚI TRẬN HÌNH 3x3 ⚔️             ║");
            Debug.Log("╚════════════════════════════════════════════════════════════════════════╝");
            Debug.Log($"💎 Điểm Kỹ Năng Đội (Team SP): [{SkillPointService.CurrentPoints}/{SkillPointService.MaxPoints}]");
            Debug.Log(Grid.GetAsciiGrid());
        }

        // 1. Kích hoạt nội tại đầu trận (Combat Start)
        foreach (var hero in allAllies)
        {
            hero.OnCombatStart(allAllies, allEnemies);
        }
        foreach (var enemy in allEnemies)
        {
            enemy.OnCombatStart(allEnemies, allAllies);
        }

        // 2. Nạp hàng đợi lượt theo Speed
        TurnQueue.Initialize(Grid.GetAllAliveHeroes());
    }

    /// <summary>
    /// Thực hiện 1 lượt đánh tiếp theo trong Turn Queue.
    /// Tự động kích hoạt hiệu ứng đầu lượt (DoT, HoT, Choáng), quyết định hành động và dọn dẹp tử trận.
    /// </summary>
    public bool StepNextTurn(bool verboseLog = true)
    {
        if (!BeginTurn(verboseLog)) return State == BattleState.InProgress;
        return ExecuteTurnAction(verboseLog);
    }

    /// <summary>
    /// Pha 1 của lượt: chọn Tướng, kích hoạt hiệu ứng đầu lượt (DoT/HoT/Choáng).
    /// Trả về true nếu Tướng có thể hành động (cần gọi tiếp <see cref="ExecuteTurnAction"/>),
    /// false nếu lượt đã được kết thúc sớm (chết/choáng/trận kết thúc).
    /// </summary>
    public bool BeginTurn(bool verboseLog = true)
    {
        if (State != BattleState.InProgress)
        {
            if (verboseLog) Debug.LogWarning($"[GridBattleManager] Trận đấu đã kết thúc với kết quả: {State}");
            return false;
        }

        Grid.CleanDeadUnits();
        CheckBattleEnd(verboseLog);
        if (State != BattleState.InProgress)
        {
            return false;
        }

        // 1. Lấy Tướng đến lượt tiếp theo
        var aliveHeroes = Grid.GetAllAliveHeroes();
        CurrentActiveHero = TurnQueue.GetNextTurnHero(aliveHeroes);
        if (CurrentActiveHero == null || CurrentActiveHero.IsDead)
        {
            CheckBattleEnd(verboseLog);
            return false;
        }

        CurrentTurnNumber++;
        TeamSide heroTeam = Grid.FindHeroCell(CurrentActiveHero)?.Team ?? TeamSide.Ally;
        TeamSide opponentTeam = heroTeam == TeamSide.Ally ? TeamSide.Enemy : TeamSide.Ally;

        if (verboseLog)
        {
            Debug.Log("──────────────────────────────────────────────────────────────────────────");
            Debug.Log($"⏳ [ROUND #{TurnQueue.CurrentRoundNumber} - LƯỢT #{TurnQueue.CurrentTurnInRound}/{TurnQueue.TotalUnitsInRound}] 【{CurrentActiveHero.name}】 ({heroTeam}) | Speed: {CurrentActiveHero.RuntimeStats.Speed} | Vị Trí: [Row {CurrentActiveHero.GridRow}, Col {CurrentActiveHero.GridColumn}] | Máu: {CurrentActiveHero.RuntimeStats.CurrentHp:F0}/{CurrentActiveHero.RuntimeStats.MaxHp:F0} | Nộ: {CurrentActiveHero.RuntimeStats.CurrentRage:F0}/100 | SP: {SkillPointService.CurrentPoints}");
            PrintUpcomingTurnsLog();
        }

        OnTurnStarted?.Invoke(CurrentActiveHero);

        // 2. Kích hoạt hiệu ứng đầu lượt (DoT, HoT, Choáng)
        bool canAct = CurrentActiveHero.OnTurnStart();

        if (CurrentActiveHero.IsDead)
        {
            if (verboseLog) Debug.Log($"   💀 {CurrentActiveHero.name} đã tử trận do hiệu ứng sát thương duy trì (DoT) đầu lượt!");
            Grid.CleanDeadUnits();
            CheckBattleEnd(verboseLog);
            return false;
        }

        if (!canAct)
        {
            if (verboseLog) Debug.Log($"   🚫 【{CurrentActiveHero.name}】 đang bị khống chế (Choáng/Đóng Băng) nên bị mất lượt!");
            CurrentActiveHero.OnTurnEnd();
            OnTurnFinished?.Invoke(CurrentActiveHero);
            Grid.CleanDeadUnits();
            CheckBattleEnd(verboseLog);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Pha 2 của lượt: Tướng đang hoạt động ra quyết định hành động, kết thúc lượt và kiểm tra thắng/thua.
    /// </summary>
    public bool ExecuteTurnAction(bool verboseLog = true)
    {
        if (State != BattleState.InProgress || CurrentActiveHero == null) return false;

        TeamSide heroTeam = Grid.FindHeroCell(CurrentActiveHero)?.Team ?? TeamSide.Ally;
        TeamSide opponentTeam = heroTeam == TeamSide.Ally ? TeamSide.Enemy : TeamSide.Ally;

        // 3. Tự động ra quyết định hành động (Skill hoặc Normal Attack)
        List<HeroCombatController> allies = Grid.GetHeroes(heroTeam, aliveOnly: true);
        List<HeroCombatController> opponents = Grid.GetHeroes(opponentTeam, aliveOnly: true);

        DecideAndExecuteAutoAction(CurrentActiveHero, allies, opponents, verboseLog);

        // 4. Kết thúc lượt
        CurrentActiveHero.OnTurnEnd();
        Grid.CleanDeadUnits();
        OnTurnFinished?.Invoke(CurrentActiveHero);

        if (verboseLog)
        {
            Debug.Log(Grid.GetAsciiGrid(activeHero: CurrentActiveHero));
        }

        CheckBattleEnd(verboseLog);
        return State == BattleState.InProgress;
    }

    /// <summary>
    /// Cho phép Người Chơi chủ động chọn kỹ năng và mục tiêu cho tướng đang đi lượt.
    /// </summary>
    public SkillResult ExecutePlayerAction(
        BattleSkillType skillType, 
        HeroCombatController target, 
        bool verboseLog = true)
    {
        if (CurrentActiveHero == null || CurrentActiveHero.IsDead)
        {
            return SkillResult.Failed("Không có tướng hợp lệ trong lượt hiện tại!");
        }

        TeamSide heroTeam = Grid.FindHeroCell(CurrentActiveHero)?.Team ?? TeamSide.Ally;
        TeamSide opponentTeam = heroTeam == TeamSide.Ally ? TeamSide.Enemy : TeamSide.Ally;

        List<HeroCombatController> allies = Grid.GetHeroes(heroTeam, aliveOnly: true);
        List<HeroCombatController> opponents = Grid.GetHeroes(opponentTeam, aliveOnly: true);

        SkillResult result;
        switch (skillType)
        {
            case BattleSkillType.Ultimate:
                result = CurrentActiveHero.CastUltimate(target, allies, opponents);
                break;

            case BattleSkillType.ActiveSkill:
                result = CurrentActiveHero.CastActiveSkill(target, allies, opponents);
                break;

            case BattleSkillType.NormalAttack:
            default:
                result = CurrentActiveHero.CastNormalAttack(target, allies, opponents);
                break;
        }

        if (result.IsSuccess)
        {
            LogSkillExecution(CurrentActiveHero, skillType.ToString(), target, result, verboseLog);
            OnSkillCast?.Invoke(CurrentActiveHero, result);
        }
        else if (verboseLog)
        {
            Debug.LogWarning($"   ⚠️ Thi triển kỹ năng thất bại: {result.Message}");
        }

        return result;
    }

    /// <summary>
    /// Cho phép Người Chơi thi triển kỹ năng đã chọn cho Tướng trong lượt và hoàn tất các thủ tục kết thúc lượt.
    /// </summary>
    public bool ExecutePlayerTurnAction(
        BattleSkillType skillType, 
        HeroCombatController target = null, 
        bool verboseLog = true)
    {
        if (State != BattleState.InProgress || CurrentActiveHero == null || CurrentActiveHero.IsDead) return false;

        TeamSide heroTeam = Grid.FindHeroCell(CurrentActiveHero)?.Team ?? TeamSide.Ally;
        TeamSide opponentTeam = heroTeam == TeamSide.Ally ? TeamSide.Enemy : TeamSide.Ally;

        List<HeroCombatController> allies = Grid.GetHeroes(heroTeam, aliveOnly: true);
        List<HeroCombatController> opponents = Grid.GetHeroes(opponentTeam, aliveOnly: true);

        if (opponents.Count == 0)
        {
            Grid.CleanDeadUnits();
            CheckBattleEnd(verboseLog);
            return false;
        }

        // Tự động tìm mục tiêu mặc định nếu chưa chỉ định mục tiêu cụ thể
        if (target == null)
        {
            var config = CurrentActiveHero.SkillService?.Config;
            TargetScope scope = TargetScope.SingleEnemy;
            if (skillType == BattleSkillType.ActiveSkill)
            {
                scope = config?.ActiveSkill != null && config.ActiveSkill.hits.Count > 0
                    ? config.ActiveSkill.hits[0].targetScope
                    : TargetScope.EnemyRow;
            }
            else if (skillType == BattleSkillType.Ultimate)
            {
                scope = config?.UltimateSkill != null && config.UltimateSkill.hits.Count > 0
                    ? config.UltimateSkill.hits[0].targetScope
                    : TargetScope.AllEnemies;
            }
            else
            {
                scope = config?.NormalAttack != null && config.NormalAttack.hits.Count > 0
                    ? config.NormalAttack.hits[0].targetScope
                    : TargetScope.SingleEnemy;
            }

            target = TargetScopeService.Instance.GetDefaultTarget(scope, CurrentActiveHero, allies, opponents);
        }

        SkillResult result = ExecutePlayerAction(skillType, target, verboseLog);
        if (!result.IsSuccess) return false;

        // Kết thúc lượt
        CurrentActiveHero.OnTurnEnd();
        Grid.CleanDeadUnits();
        OnTurnFinished?.Invoke(CurrentActiveHero);

        if (verboseLog)
        {
            Debug.Log(Grid.GetAsciiGrid(activeHero: CurrentActiveHero));
        }

        CheckBattleEnd(verboseLog);
        return State == BattleState.InProgress;
    }

    /// <summary>
    /// Chạy mô phỏng toàn bộ trận đấu tự động từ đầu đến cuối (tối đa maxTurns lượt).
    /// </summary>
    public BattleState RunFullSimulation(int maxTurns = 50, bool verboseLog = true)
    {
        StartBattle(verboseLog);

        while (State == BattleState.InProgress && CurrentTurnNumber < maxTurns)
        {
            StepNextTurn(verboseLog);
        }

        if (CurrentTurnNumber >= maxTurns && State == BattleState.InProgress)
        {
            Debug.LogWarning($"[GridBattleManager] Trận đấu vượt quá giới hạn {maxTurns} lượt -> Hòa trận!");
        }

        return State;
    }

    // ── AI TỰ ĐỘNG CHỌN CHIÊU VÀ MỤC TIÊU ────────────────────────────────────

    private void DecideAndExecuteAutoAction(
        HeroCombatController caster, 
        List<HeroCombatController> allies, 
        List<HeroCombatController> opponents, 
        bool verboseLog)
    {
        if (opponents.Count == 0) return;

        var skillService = caster.SkillService;
        var config = skillService?.Config;

        // 1. Ưu tiên xả Tuyệt Kỹ nếu đủ 100 Nộ
        if (caster.CanUnleashUltimate)
        {
            TargetScope ultScope = config?.UltimateSkill != null && config.UltimateSkill.hits.Count > 0 
                ? config.UltimateSkill.hits[0].targetScope 
                : TargetScope.AllEnemies;

            HeroCombatController defaultTarget = TargetScopeService.Instance.GetDefaultTarget(ultScope, caster, allies, opponents);
            var result = caster.CastUltimate(defaultTarget, allies, opponents);
            LogSkillExecution(caster, config?.UltimateSkill?.skillName ?? "Tuyệt Kỹ", defaultTarget, result, verboseLog);
            OnSkillCast?.Invoke(caster, result);
            return;
        }

        // 2. Dùng Chiến Kỹ nếu đội còn SP (> 0)
        ISkillPointService spService = caster.SkillPointService ?? SkillPointService;
        bool hasEnoughSp = spService == null || spService.CurrentPoints > 0;
        if (caster.CanCastActiveSkill && hasEnoughSp)
        {
            TargetScope activeScope = config?.ActiveSkill != null && config.ActiveSkill.hits.Count > 0 
                ? config.ActiveSkill.hits[0].targetScope 
                : TargetScope.EnemyRow;

            HeroCombatController defaultTarget = TargetScopeService.Instance.GetDefaultTarget(activeScope, caster, allies, opponents);
            var result = caster.CastActiveSkill(defaultTarget, allies, opponents);
            LogSkillExecution(caster, config?.ActiveSkill?.skillName ?? "Chiến Kỹ", defaultTarget, result, verboseLog);
            OnSkillCast?.Invoke(caster, result);
            return;
        }

        // 3. Fallback đánh thường nạp SP và Nộ
        TargetScope normalScope = config?.NormalAttack != null && config.NormalAttack.hits.Count > 0 
            ? config.NormalAttack.hits[0].targetScope 
            : TargetScope.SingleEnemy;

        HeroCombatController target = TargetScopeService.Instance.GetDefaultTarget(normalScope, caster, allies, opponents);
        var normalResult = caster.CastNormalAttack(target, allies, opponents);
        LogSkillExecution(caster, config?.NormalAttack?.skillName ?? "Đánh Thường", target, normalResult, verboseLog);
        OnSkillCast?.Invoke(caster, normalResult);
    }

    private void LogSkillExecution(
        HeroCombatController caster, 
        string skillName, 
        HeroCombatController mainTarget, 
        SkillResult result, 
        bool verboseLog)
    {
        if (!verboseLog || !result.IsSuccess) return;

        string targetName = mainTarget != null ? mainTarget.name : "Không xác định";
        Debug.Log($"   🎯 【{caster.name}】 thi triển [【{skillName}】] nhắm vào 【{targetName}】 (Trúng {result.TargetDamages.Count} mục tiêu):");

        foreach (var td in result.TargetDamages)
        {
            if (td.Target == null) continue;
            string critTag = td.Damages.Any(d => d.IsCrit) ? "💥 [CRIT!]" : "";
            Debug.Log($"      ➔ 【{td.Target.name}】 (Row {td.Target.GridRow}, Col {td.Target.GridColumn}) nhận {td.TotalDamage:F0} sát thương {critTag} | HP còn: {td.Target.RuntimeStats.CurrentHp:F0}/{td.Target.RuntimeStats.MaxHp:F0}");
        }
    }

    private void PrintUpcomingTurnsLog()
    {
        Debug.Log($"   {TurnQueue.GetActionBarAscii()}");
    }

    // ── KIỂM TRA THẮNG / THUA ────────────────────────────────────────────────

    public void CheckBattleEnd(bool verboseLog = true)
    {
        if (State != BattleState.InProgress) return;

        bool anyAllyAlive = Grid.GetHeroes(TeamSide.Ally, aliveOnly: true).Count > 0;
        bool anyEnemyAlive = Grid.GetHeroes(TeamSide.Enemy, aliveOnly: true).Count > 0;

        if (!anyEnemyAlive && anyAllyAlive)
        {
            State = BattleState.Victory;
            if (verboseLog)
            {
                Debug.Log("╔════════════════════════════════════════════════════════════════════════╗");
                Debug.Log("║                    🎉 CHIẾN THẮNG (VICTORY)! 🎉                       ║");
                Debug.Log("║         Phe Đồng Minh đã quét sạch toàn bộ kẻ địch trên Lưới!          ║");
                Debug.Log("╚════════════════════════════════════════════════════════════════════════╝");
            }
            OnBattleEnded?.Invoke(State);
        }
        else if (!anyAllyAlive && anyEnemyAlive)
        {
            State = BattleState.Defeat;
            if (verboseLog)
            {
                Debug.Log("╔════════════════════════════════════════════════════════════════════════╗");
                Debug.Log("║                     💀 THẤT BẠI (DEFEAT)! 💀                          ║");
                Debug.Log("║          Toàn bộ Tướng Đồng Minh đã ngã xuống trên Lưới!               ║");
                Debug.Log("╚════════════════════════════════════════════════════════════════════════╝");
            }
            OnBattleEnded?.Invoke(State);
        }
        else if (!anyAllyAlive && !anyEnemyAlive)
        {
            State = BattleState.Defeat;
            OnBattleEnded?.Invoke(State);
        }
    }

    /// <summary>
    /// Bỏ qua phần còn lại của trận đấu và tính toán tức thì kết quả thông qua BattleSkipService.
    /// Giữ nguyên 100% Buffs, Debuffs, Máu, Nộ, SP và thứ tự lượt hiện tại.
    /// </summary>
    public BattleSkipResult FastResolveRemainingBattle(int maxSafetyTurns = 150)
    {
        IBattleSkipService service = new BattleSkipService();
        return service.FastResolve(this, maxSafetyTurns);
    }
}
