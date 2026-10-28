using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Hero Service] Triển khai toàn bộ logic bộ kỹ năng của Tướng Hitomi (Kiếm Sĩ / Lôi Điện).
/// <para>
/// - Các kỹ năng Đánh Thường, Chiến Kỹ và Tuyệt Kỹ: Kế thừa hoàn toàn từ <see cref="DefaultHeroSkillService"/>,
///   tự động đọc thông số thức đánh (TargetScope, DamageMultiplier, SP, Nộ) từ file cấu hình HeroSkillConfig (HitomiSkill.asset).
/// - Nội Tại (Passive - Nhiễm Điện): Lắng nghe sự kiện <see cref="HeroCombatController.OnHitLanded"/>,
///   mỗi khi đòn đánh chém trúng mục tiêu sẽ có 40% xác suất gây debuff Nhiễm Điện (DoT Lôi) trong 2 lượt.
/// </para>
/// </summary>
public class HitomiSkillService : DefaultHeroSkillService
{
    public override void Initialize(HeroCombatController owner, HeroSkillConfig config, ISkillPointService skillPointService)
    {
        if (Owner != null)
        {
            Owner.OnHitLanded -= HandleHitLanded;
        }

        base.Initialize(owner, config, skillPointService);

        if (Owner != null)
        {
            Owner.OnHitLanded += HandleHitLanded;
        }
    }

    private void HandleHitLanded(int hitIndex, HeroCombatController target, DamageResult damage)
    {
        ApplyPassiveSkill(target);
    }

    // ── NỘI TẠI (NHIỄM ĐIỆN - 40% XÁC SUẤT GÂY HIỆU ỨNG NHIỄM ĐIỆN) ─────────
    public override void ApplyPassiveSkill(
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (allEnemies == null) return;
        foreach (var enemy in allEnemies)
        {
            ApplyPassiveSkill(enemy);
        }
    }

    /// <summary>
    /// Tính xác suất 40% và gán debuff DotStatusEffect (Nhiễm Điện) lên mục tiêu.
    /// </summary>
    public void ApplyPassiveSkill(HeroCombatController target)
    {
        if (Owner == null || Owner.IsDead || target == null || target.IsDead || target == Owner) return;

        // 40% xác suất gây hiệu ứng nhiễm điện
        if (Random.value <= 0.4f)
        {
            var shockEffect = new DotStatusEffect(
                effectId: "effect_shock",
                effectName: "Nhiễm Điện",
                durationTurns: 2,
                scalingValue: 50f, // 50% ATK của Hitomi mỗi lượt
                calculationType: DotCalculationType.PercentCasterAtk,
                maxStacks: 1,
                element: DotElement.Lightning
            ).SetPersistentVfx("VFX/VFX_Shock_Body", EffectVfxSocket.Chest);

            target.ApplyEffect(shockEffect, Owner);
            Debug.Log($"⚡ [Nhiễm Điện] {target.name} bị dính hiệu ứng Nhiễm Điện từ đòn đánh của {Owner.name} (40% xác suất)!");
        }
    }
}
