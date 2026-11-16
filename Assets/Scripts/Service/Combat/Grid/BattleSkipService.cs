using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kết quả tổng kết sau khi mô phỏng nhanh để Skip trận đấu.
/// </summary>
public struct BattleSkipResult
{
    public BattleState FinalState;
    public int SimulatedTurns;
    public int UltimatesExecuted;
    public bool ReachedSafetyLimit;

    public bool IsVictory => FinalState == BattleState.Victory;
    public bool IsDefeat => FinalState == BattleState.Defeat;
}

/// <summary>
/// [Service Interface] Định nghĩa dịch vụ tính toán nhanh / bỏ qua trận đấu (Battle Skip).
/// </summary>
public interface IBattleSkipService
{
    BattleSkipResult FastResolve(GridBattleManager battleManager, int maxSafetyTurns = 150);
}

/// <summary>
/// [Service] Dịch vụ tính toán mô phỏng nhanh trận đấu (Instant Battle Skip Service).
/// <para>
/// <b>Nguyên Tắc Cốt Lõi:</b>
/// - Hoạt động độc lập hoàn toàn với MonoBehaviour / Coroutine / Animation (Pure C# Domain Service).
/// - Nhận trạng thái hiện tại từ <see cref="GridBattleManager"/>:
///   + Lấy chính xác Máu (HP), Nộ Khí (Rage), Khiên Chắn (Shield) hiện tại của từng nhân vật.
///   + Lấy toàn bộ Buffs, Debuffs, Khống chế (Choáng/Đóng Băng), DoT/HoT đang hiệu lực.
///   + Sử dụng lượng Điểm Chiến Kỹ (SP) hiện tại của đội.
///   + Giữ nguyên thứ tự lượt và điểm hành động (Action Value) trong TurnQueue.
/// - Tự động xả Tuyệt Kỹ (Cut-in Interrupt) cho bất kỳ tướng nào (cả Ta lẫn Địch) đạt đủ 100 Nộ.
/// - Trả về kết quả thắng/thua cuối cùng (<see cref="BattleSkipResult"/>) cho Controller cập nhật View.
/// </para>
/// </summary>
public class BattleSkipService : IBattleSkipService
{
    /// <summary>
    /// Tính toán mô phỏng ngầm toàn bộ phần còn lại của trận đấu từ trạng thái thời gian thực hiện tại.
    /// </summary>
    /// <param name="battleManager">Bộ điều phối trận đấu đang diễn ra</param>
    /// <param name="maxSafetyTurns">Số lượt tối đa cho phép để tránh vòng lặp vô hạn</param>
    /// <returns>Kết quả thắng/thua và thống kê sau khi skip</returns>
    public BattleSkipResult FastResolve(GridBattleManager battleManager, int maxSafetyTurns = 150)
    {
        if (battleManager == null || battleManager.State != BattleState.InProgress)
        {
            return new BattleSkipResult
            {
                FinalState = battleManager != null ? battleManager.State : BattleState.NotStarted,
                SimulatedTurns = 0,
                UltimatesExecuted = 0,
                ReachedSafetyLimit = false
            };
        }

        int simulatedTurns = 0;
        int ultimatesExecuted = 0;

        // 1. Nếu đang có tướng ở giữa lượt (ví dụ đang dừng chờ người chơi chọn chiêu):
        // Cho tướng đó xả nộ nếu đủ 100 Nộ, rồi hoàn tất lượt hành động hiện tại
        HeroCombatController currentHero = battleManager.CurrentActiveHero;
        if (currentHero != null && !currentHero.IsDead && battleManager.State == BattleState.InProgress)
        {
            if (currentHero.CanUnleashUltimate && currentHero.CanAct && !currentHero.IsStunned)
            {
                ExecuteInstantUltimate(battleManager, currentHero);
                ultimatesExecuted++;
            }

            if (battleManager.State == BattleState.InProgress && currentHero != null && !currentHero.IsDead)
            {
                battleManager.ExecuteTurnAction(verboseLog: false);
            }
        }

        // 2. VÒNG LẶP TÍNH TOÁN NHANH TOÀN BỘ CÁC LƯỢT TIẾP THEO
        while (battleManager.State == BattleState.InProgress && maxSafetyTurns-- > 0)
        {
            simulatedTurns++;

            // a. Ưu tiên xử lý xả Tuyệt Kỹ (Cut-in) cho bất kỳ ai đầy 100 Nộ (cả Ta lẫn Địch)
            ultimatesExecuted += ExecuteReadyUltimates(battleManager);

            if (battleManager.State != BattleState.InProgress) break;

            // b. Tiến hành 1 lượt đấu tiếp theo trong Turn Queue:
            // - Pha 1: Trừ máu DoT, hồi máu HoT, giảm thời hạn Buff/Debuff, kiểm tra Choáng/Đóng Băng (BeginTurn)
            // - Pha 2: AI tự động chọn chiêu dựa trên HP, Nộ, SP hiện tại của 2 bên (ExecuteTurnAction)
            bool canContinue = battleManager.StepNextTurn(verboseLog: false);
            if (!canContinue && battleManager.State != BattleState.InProgress)
            {
                break;
            }

            // c. Sau khi kết thúc lượt, kiểm tra lại xem có tướng nào vừa tích lũy đủ 100 Nộ sau lượt vừa rồi không
            ultimatesExecuted += ExecuteReadyUltimates(battleManager);
        }

        // Đảm bảo chốt thắng/thua nếu chạm mốc giới hạn an toàn
        if (battleManager.State == BattleState.InProgress)
        {
            battleManager.CheckBattleEnd(verboseLog: true);
        }

        return new BattleSkipResult
        {
            FinalState = battleManager.State,
            SimulatedTurns = simulatedTurns,
            UltimatesExecuted = ultimatesExecuted,
            ReachedSafetyLimit = maxSafetyTurns <= 0
        };
    }

    /// <summary>
    /// Quét toàn bộ tướng sống của cả 2 phe và thi triển Tuyệt Kỹ tức thì cho những ai đạt đủ 100 Nộ.
    /// </summary>
    private int ExecuteReadyUltimates(GridBattleManager battleManager)
    {
        if (battleManager == null || battleManager.State != BattleState.InProgress || battleManager.Grid == null)
        {
            return 0;
        }

        int count = 0;
        var allHeroes = battleManager.Grid.GetAllAliveHeroes();

        foreach (var hero in allHeroes)
        {
            if (hero != null && !hero.IsDead && hero.CanUnleashUltimate && hero.CanAct && !hero.IsStunned)
            {
                ExecuteInstantUltimate(battleManager, hero);
                count++;

                if (battleManager.State != BattleState.InProgress)
                {
                    break;
                }
            }
        }

        return count;
    }

    /// <summary>
    /// Thi triển tức thì một đòn Tuyệt Kỹ thuần logic cho tướng chỉ định.
    /// </summary>
    private void ExecuteInstantUltimate(GridBattleManager battleManager, HeroCombatController caster)
    {
        if (battleManager == null || caster == null || caster.IsDead) return;

        TeamSide heroTeam = battleManager.Grid.FindHeroCell(caster)?.Team ?? TeamSide.Ally;
        TeamSide opponentTeam = heroTeam == TeamSide.Ally ? TeamSide.Enemy : TeamSide.Ally;

        List<HeroCombatController> allies = battleManager.Grid.GetHeroes(heroTeam, aliveOnly: true);
        List<HeroCombatController> opponents = battleManager.Grid.GetHeroes(opponentTeam, aliveOnly: true);

        if (opponents.Count == 0) return;

        var config = caster.SkillService?.Config;
        TargetScope scope = config?.UltimateSkill != null && config.UltimateSkill.hits.Count > 0
            ? config.UltimateSkill.hits[0].targetScope
            : TargetScope.AllEnemies;

        HeroCombatController target = TargetScopeService.Instance.GetDefaultTarget(scope, caster, allies, opponents);

        try
        {
            caster.CastUltimate(target, allies, opponents);
        }
        catch (Exception ex)
        {
            Debug.LogError($"❌ [BattleSkipService] Lỗi khi xả Tuyệt Kỹ ngầm của 【{caster.HeroName}】 trong lúc Skip: {ex}");
        }

        battleManager.Grid.CleanDeadUnits();
        battleManager.CheckBattleEnd(verboseLog: false);
    }
}
