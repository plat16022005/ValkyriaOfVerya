using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Hero Service] Triển khai toàn bộ logic bộ kỹ năng của Tướng Hitomi (Kiếm Sĩ).
/// Đọc các thông số (TargetScope, DamageMultiplier, SP, Nộ) trực tiếp từ file HeroSkillConfig.
/// </summary>
public class HitomiSkillService : BaseHeroSkillService
{
    private bool isPassiveTriggered = false;

    // ── 1. ĐÁNH THƯỜNG (KIẾM KHÍ TRẢM) ─────────────────────────────────────────
    public override SkillResult ExecuteNormalAttack(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (Owner == null || Owner.IsDead) return SkillResult.Failed("Hitomi đã bị hạ gục!");
        if (mainTarget == null || mainTarget.IsDead) return SkillResult.Failed("Mục tiêu không hợp lệ!");

        SkillConfigEntry normalConfig = Config != null ? Config.NormalAttack : null;
        int spDelta = normalConfig != null && normalConfig.skillPointDelta != 0 ? normalConfig.skillPointDelta : 1;
        float rageGain = normalConfig != null ? normalConfig.rageGain : 25f;

        // 1. Hồi Điểm Kỹ Năng chung (+1 SP)
        if (spDelta > 0)
        {
            SkillPointService?.AddPoints(spDelta);
        }

        SkillResult result = SkillResult.Create(Owner, SkillType.NormalAttack);

        // 2. Duyệt qua các thức đánh trong Config (mặc định là đòn đơn SingleEnemy)
        List<SkillHitEntry> hits = normalConfig != null && normalConfig.hits != null && normalConfig.hits.Count > 0
            ? normalConfig.hits
            : new List<SkillHitEntry> { new SkillHitEntry("Đòn Chém Đơn", TargetScope.SingleEnemy, 1.0f) };

        foreach (var hit in hits)
        {
            List<HeroCombatController> targets = TargetScopeService.GetAffectedTargets(hit.targetScope, Owner, mainTarget, allAllies, allEnemies);
            if (targets.Count == 0 && mainTarget != null && !mainTarget.IsDead) targets.Add(mainTarget);

            foreach (var target in targets)
            {
                if (target == null || target.IsDead) continue;
                DamageResult dmg = DamageCalculator.Instance.CalculateDamage(Owner.RuntimeStats, target.RuntimeStats, hit.damageMultiplier);
                target.ReceiveDamage(dmg, Owner);
                result.AddDamageInfo(target, dmg);
            }
        }

        // 3. Nạp Nộ Khí cá nhân (+25 Nộ)
        AddRage(rageGain);

        ApplyPassiveSkill(allAllies, allEnemies);
        return result;
    }

    // ── 2. KỸ NĂNG ĐẶC BIỆT (BÃO KIẾM - QUÉT HÀNG NGANG) ───────────────────────
    public override SkillResult ExecuteActiveSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (Owner == null || Owner.IsDead) return SkillResult.Failed("Hitomi đã bị hạ gục!");
        if (mainTarget == null || mainTarget.IsDead) return SkillResult.Failed("Mục tiêu không hợp lệ!");

        SkillConfigEntry activeConfig = Config != null ? Config.ActiveSkill : null;
        int spCost = activeConfig != null ? Mathf.Abs(activeConfig.skillPointDelta) : 1;
        if (spCost <= 0) spCost = 1;
        float rageGain = activeConfig != null ? activeConfig.rageGain : 30f;

        // 1. Tiêu hao Điểm Kỹ Năng chung (-1 SP)
        if (SkillPointService != null && !SkillPointService.TryConsume(spCost))
        {
            return SkillResult.Failed("Không đủ Điểm Kỹ Năng (SP) chung!");
        }

        SkillResult result = SkillResult.Create(Owner, SkillType.ActiveSkill);

        // 2. Duyệt qua các thức đánh trong Active Skill (Đọc TargetScope: EnemyRow từ Config)
        List<SkillHitEntry> hits = activeConfig != null && activeConfig.hits != null && activeConfig.hits.Count > 0
            ? activeConfig.hits
            : new List<SkillHitEntry> { new SkillHitEntry("Chém Quét Ngang", TargetScope.EnemyRow, 1.6f) };

        foreach (var hit in hits)
        {
            List<HeroCombatController> targets = TargetScopeService.GetAffectedTargets(hit.targetScope, Owner, mainTarget, allAllies, allEnemies);
            if (targets.Count == 0 && mainTarget != null && !mainTarget.IsDead) targets.Add(mainTarget);

            foreach (var target in targets)
            {
                if (target == null || target.IsDead) continue;
                DamageResult dmg = DamageCalculator.Instance.CalculateDamage(Owner.RuntimeStats, target.RuntimeStats, hit.damageMultiplier);
                target.ReceiveDamage(dmg, Owner);
                result.AddDamageInfo(target, dmg);
            }
        }

        // 3. Nạp Nộ Khí cá nhân (+30 Nộ)
        AddRage(rageGain);

        ApplyPassiveSkill(allAllies, allEnemies);
        return result;
    }

    // ── 3. TUYỆT KỸ: TRẢM NGUYỆT TAM THỨC (NGANG -> DỌC -> TOÀN THỂ) ──────────
    public override SkillResult ExecuteUltimateSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (!CanCastUltimate()) return SkillResult.Failed("Chưa đủ 100 Nộ Khí để tung Tuyệt Kỹ!");
        if (mainTarget == null || mainTarget.IsDead) return SkillResult.Failed("Mục tiêu không hợp lệ!");

        SkillConfigEntry ultConfig = Config != null ? Config.UltimateSkill : null;
        float rageCost = ultConfig != null && ultConfig.rageCost > 0f ? ultConfig.rageCost : 100f;

        // 1. Tiêu hao 100 Nộ Khí
        ConsumeRage(rageCost);

        SkillResult result = SkillResult.Create(Owner, SkillType.Ultimate);

        // 2. Đọc danh sách 3 thức đánh từ Config (Ngang -> Dọc -> Toàn Sân)
        List<SkillHitEntry> hits = ultConfig != null && ultConfig.hits != null && ultConfig.hits.Count > 0
            ? ultConfig.hits
            : new List<SkillHitEntry>
            {
                new SkillHitEntry("Thức 1: Hoành Trảm", TargetScope.EnemyRow, 0.5f, 0f),
                new SkillHitEntry("Thức 2: Tung Trảm", TargetScope.EnemyColumn, 0.7f, 0f),
                new SkillHitEntry("Thức 3: Thiên Tuyệt Trảm", TargetScope.AllEnemies, 1.6f, 20f)
            };

        // 3. Thi triển tuần tự từng thức đánh
        for (int i = 0; i < hits.Count; i++)
        {
            var hit = hits[i];
            List<HeroCombatController> targets = TargetScopeService.GetAffectedTargets(hit.targetScope, Owner, mainTarget, allAllies, allEnemies);
            if (targets.Count == 0 && mainTarget != null && !mainTarget.IsDead) targets.Add(mainTarget);

            // Áp dụng tỷ lệ bạo kích riêng của thức này nếu có (VD: +20% ở Thức 3)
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

        ApplyPassiveSkill(allAllies, allEnemies);
        return result;
    }

    // ── 4. NỘI TẠI (HUYẾT KIẾM - TĂNG 20% ATK KHI MÁU < 50%) ───────────────────
    public override void ApplyPassiveSkill(
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (isPassiveTriggered || Owner == null || Owner.IsDead || Owner.RuntimeStats == null) return;

        float hpThreshold = 50f;
        float atkBonus = 20f;

        if (Owner.RuntimeStats.HpNormalized * 100f <= hpThreshold)
        {
            isPassiveTriggered = true;
            float addedAtk = Owner.RuntimeStats.Atk * (atkBonus / 100f);
            Owner.RuntimeStats.Atk += addedAtk;

            Debug.Log($"🔥 [PASSIVE KÍCH HOẠT] {Owner.name} kích hoạt Huyết Kiếm! Máu <= {hpThreshold}%, tăng +{addedAtk} ATK (Hiện tại: {Owner.RuntimeStats.Atk})");
        }
    }
}
