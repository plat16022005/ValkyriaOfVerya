using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Service] Triển khai kỹ năng mặc định cho các Hero.
/// Tự động đọc và thực thi toàn bộ thông số từ HeroSkillConfig (SP, Nộ, từng Thức Đánh TargetScope và Sát thương/Hồi máu).
/// </summary>
public class DefaultHeroSkillService : BaseHeroSkillService
{
    // ── 1. ĐÁNH THƯỜNG MẶC ĐỊNH ───────────────────────────────────────────────
    public override SkillResult ExecuteNormalAttack(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (Owner == null || Owner.IsDead) return SkillResult.Failed("Hero đã chết, không thể ra đòn!");
        if (mainTarget == null || mainTarget.IsDead) return SkillResult.Failed("Mục tiêu không hợp lệ!");

        SkillConfigEntry normalConfig = Config != null ? Config.NormalAttack : null;
        int spDelta = normalConfig != null && normalConfig.skillPointDelta != 0 ? normalConfig.skillPointDelta : 1;
        float rageGain = normalConfig != null ? normalConfig.rageGain : 25f;

        // 1. Hồi SP
        if (spDelta > 0)
        {
            SkillPointService?.AddPoints(spDelta);
        }

        SkillResult result = SkillResult.Create(Owner, SkillType.NormalAttack);

        // 2. Thực thi các thức đánh trong Config
        List<SkillHitEntry> hits = normalConfig != null && normalConfig.hits != null && normalConfig.hits.Count > 0
            ? normalConfig.hits
            : new List<SkillHitEntry> { new SkillHitEntry("Đòn Đơn", TargetScope.SingleEnemy, 1.0f) };

        ExecuteHits(hits, mainTarget, allAllies, allEnemies, result);

        // 3. Nạp Nộ cá nhân
        AddRage(rageGain);

        ApplyPassiveSkill(allAllies, allEnemies);
        return result;
    }

    // ── 2. ACTIVE SKILL MẶC ĐỊNH ──────────────────────────────────────────────
    public override SkillResult ExecuteActiveSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (Owner == null || Owner.IsDead) return SkillResult.Failed("Hero đã chết, không thể ra đòn!");

        SkillConfigEntry activeConfig = Config != null ? Config.ActiveSkill : null;
        int spCost = activeConfig != null ? Mathf.Abs(activeConfig.skillPointDelta) : 1;
        if (spCost <= 0) spCost = 1;
        float rageGain = activeConfig != null ? activeConfig.rageGain : 30f;

        // 1. Tiêu hao SP
        if (SkillPointService != null && !SkillPointService.TryConsume(spCost))
        {
            return SkillResult.Failed("Không đủ Điểm Kỹ Năng (SP) chung!");
        }

        SkillResult result = SkillResult.Create(Owner, SkillType.ActiveSkill);

        // 2. Xử lý Hồi máu hoặc Tấn công
        if (activeConfig != null && activeConfig.IsHealSkill)
        {
            TargetScope scope = activeConfig.hits != null && activeConfig.hits.Count > 0 ? activeConfig.hits[0].targetScope : TargetScope.LowestHpAlly;
            List<HeroCombatController> healTargets = TargetScopeService.GetAffectedTargets(scope, Owner, mainTarget, allAllies, allEnemies);
            foreach (var ally in healTargets)
            {
                if (ally == null || ally.IsDead) continue;
                int reqHeal = Mathf.RoundToInt(Owner.RuntimeStats.Atk * activeConfig.healMultiplier);
                int actualHealed = ally.ReceiveHeal(reqHeal, Owner);
                result.AddHealInfo(ally, actualHealed, reqHeal);
            }
        }
        else
        {
            List<SkillHitEntry> hits = activeConfig != null && activeConfig.hits != null && activeConfig.hits.Count > 0
                ? activeConfig.hits
                : new List<SkillHitEntry> { new SkillHitEntry("Đòn Đơn", TargetScope.SingleEnemy, 1.6f) };

            ExecuteHits(hits, mainTarget, allAllies, allEnemies, result);
        }

        // 3. Nạp Nộ
        AddRage(rageGain);

        ApplyPassiveSkill(allAllies, allEnemies);
        return result;
    }

    // ── 3. TUYỆT KỸ MẶC ĐỊNH ──────────────────────────────────────────────────
    public override SkillResult ExecuteUltimateSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (!CanCastUltimate()) return SkillResult.Failed("Chưa đủ Nộ Khí để tung Tuyệt Kỹ!");

        SkillConfigEntry ultConfig = Config != null ? Config.UltimateSkill : null;
        float rageCost = ultConfig != null && ultConfig.rageCost > 0f ? ultConfig.rageCost : 100f;

        // 1. Tiêu hao Nộ
        ConsumeRage(rageCost);

        SkillResult result = SkillResult.Create(Owner, SkillType.Ultimate);

        // 2. Xử lý Hồi máu hoặc Tấn công
        if (ultConfig != null && ultConfig.IsHealSkill)
        {
            TargetScope scope = ultConfig.hits != null && ultConfig.hits.Count > 0 ? ultConfig.hits[0].targetScope : TargetScope.AllAllies;
            List<HeroCombatController> healTargets = TargetScopeService.GetAffectedTargets(scope, Owner, mainTarget, allAllies, allEnemies);
            foreach (var ally in healTargets)
            {
                if (ally == null || ally.IsDead) continue;
                int reqHeal = Mathf.RoundToInt(Owner.RuntimeStats.Atk * ultConfig.healMultiplier);
                int actualHealed = ally.ReceiveHeal(reqHeal, Owner);
                result.AddHealInfo(ally, actualHealed, reqHeal);
            }
        }
        else
        {
            List<SkillHitEntry> hits = ultConfig != null && ultConfig.hits != null && ultConfig.hits.Count > 0
                ? ultConfig.hits
                : new List<SkillHitEntry> { new SkillHitEntry("Đòn Đơn", TargetScope.SingleEnemy, 2.5f) };

            ExecuteHits(hits, mainTarget, allAllies, allEnemies, result);
        }

        ApplyPassiveSkill(allAllies, allEnemies);
        return result;
    }

    // ── HELPER THỰC THI DANH SÁCH THỨC ĐÁNH ──────────────────────────────────
    private void ExecuteHits(
        List<SkillHitEntry> hits, 
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies, 
        List<HeroCombatController> allEnemies, 
        SkillResult result)
    {
        foreach (var hit in hits)
        {
            List<HeroCombatController> targets = TargetScopeService.GetAffectedTargets(hit.targetScope, Owner, mainTarget, allAllies, allEnemies);
            if (targets.Count == 0 && mainTarget != null && !mainTarget.IsDead) targets.Add(mainTarget);

            float originalCrit = Owner.RuntimeStats.CritRate;
            if (hit.bonusCritRate > 0f)
            {
                Owner.RuntimeStats.CritRate = Mathf.Clamp(originalCrit + hit.bonusCritRate, 0f, 100f);
            }

            foreach (var target in targets)
            {
                if (target == null || target.IsDead) continue;
                DamageResult dmg = DamageCalculator.Instance.CalculateDamage(Owner.RuntimeStats, target.RuntimeStats, hit.damageMultiplier);
                target.ReceiveDamage(dmg, Owner);
                result.AddDamageInfo(target, dmg);
            }

            Owner.RuntimeStats.CritRate = originalCrit;
        }
    }
}
