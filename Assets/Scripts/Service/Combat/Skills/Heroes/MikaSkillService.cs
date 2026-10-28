using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Hero Service] Triển khai toàn bộ logic bộ kỹ năng của Tướng Mika (Đấu Sĩ / Hộ Vệ).
/// <para>
/// - Đánh thường: Kế thừa từ <see cref="DefaultHeroSkillService"/> (+1 SP, +25 Nộ).
/// - Chiến Kỹ (Active): Kế thừa logic gây sát thương từ Default, bổ sung hiệu ứng đặc thù: 40% xác suất gây Choáng (Stun) trong 1 lượt.
/// - Tuyệt Kỹ (Ultimate): Kế thừa logic tiêu hao Nộ từ Default, bổ sung hiệu ứng đặc thù: Tạo Giáp Ảo (Shield) bằng 40% Máu tối đa của Mika.
/// - Nội Tại (Passive - Bất Khuất): Lắng nghe sự kiện <see cref="HeroCombatController.OnHpChanged"/>,
///   khi Máu tụt dưới 50% tự động kích hoạt giảm 20% sát thương nhận vào trong 2 lượt.
/// </para>
/// </summary>
public class MikaSkillService : DefaultHeroSkillService
{
    public const string PASSIVE_EFFECT_ID = "passive_mika_damage_reduction";

    private bool appliedPassive = false;

    public override void Initialize(HeroCombatController owner, HeroSkillConfig config, ISkillPointService skillPointService)
    {
        // Hủy đăng ký cũ nếu đã từng gán
        if (Owner != null)
        {
            Owner.OnHpChanged -= HandleHpChanged;
        }

        base.Initialize(owner, config, skillPointService);

        // Lắng nghe trực tiếp sự kiện thay đổi Máu từ Controller
        if (Owner != null)
        {
            appliedPassive = false;
            Owner.OnHpChanged += HandleHpChanged;
        }
    }

    // ── 1. CHIẾN KỸ (HÚC - KẾ THỪA DEFAULT VÀ THÊM 40% XÁC SUẤT CHOÁNG) ──────
    public override SkillResult ExecuteActiveSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        // Thực thi đòn đánh và tiêu hao SP cơ bản từ DefaultHeroSkillService
        SkillResult result = base.ExecuteActiveSkill(mainTarget, allAllies, allEnemies);
        if (!result.IsSuccess) return result;

        // Xử lý hiệu ứng đặc thù của Mika: 40% xác suất gây Choáng (Stun) lên mục tiêu
        SkillConfigEntry activeConfig = Config != null ? Config.ActiveSkill : null;
        List<SkillHitEntry> hits = activeConfig != null && activeConfig.hits != null && activeConfig.hits.Count > 0
            ? activeConfig.hits
            : null;

        TargetScope scope = hits != null && hits.Count > 0 ? hits[0].targetScope : TargetScope.SingleEnemy;
        List<HeroCombatController> targets = TargetScopeService.GetAffectedTargets(scope, Owner, mainTarget, allAllies, allEnemies);
        if (targets.Count == 0 && mainTarget != null) targets.Add(mainTarget);

        foreach (var target in targets)
        {
            if (target == null || target.IsDead || target == Owner) continue;

            if (Random.value <= 0.4f)
            {
                var stunEffect = new StunStatusEffect(
                    effectId: "effect_stun_mika",
                    effectName: "Choáng",
                    durationTurns: 1
                ).SetPersistentVfx("VFX/VFX_Stun_Stars", EffectVfxSocket.Root);

                target.ApplyEffect(stunEffect, Owner);
                Debug.Log($"💫 [Choáng] {target.name} bị Choáng trong 1 lượt từ đòn đánh của {Owner.name} (40% xác suất)!");
            }
        }

        return result;
    }

    // ── 2. TUYỆT KỸ (HỘ THỂ - KẾ THỪA DEFAULT VÀ THÊM GIÁP ẢO = 40% MAX HP) ────
    public override SkillResult ExecuteUltimateSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        // Thực thi tiêu hao Nộ và Animation Hit Frame từ DefaultHeroSkillService
        SkillResult result = base.ExecuteUltimateSkill(mainTarget, allAllies, allEnemies);
        if (!result.IsSuccess) return result;

        // Xử lý hiệu ứng đặc thù của Mika: Tạo Giáp Ảo = 40% Máu tối đa của Mika
        float maxHp = Owner.RuntimeStats != null ? Owner.RuntimeStats.MaxHp : 1000f;
        float shieldAmount = maxHp * 0.40f;

        var shieldEffect = new ShieldStatusEffect(
            effectId: "effect_shield_mika",
            effectName: "Khiên Hộ Thể",
            durationTurns: 2,
            shieldAmount: shieldAmount
        ).SetVfx("VFX/VFX_ShieldMika", EffectVfxSocket.Root);

        Owner.ApplyEffect(shieldEffect, Owner);
        Debug.Log($"🛡️ [Tuyệt Kỹ - Hộ Thể] {Owner.name} nhận {shieldAmount:F0} Giáp Ảo (40% Max HP: {maxHp:F0})");

        return result;
    }

    // ── 3. NỘI TẠI (LẮNG NGHE ON HP CHANGED: < 50% MÁU -> GIẢM 20% SÁT THƯƠNG) ─
    private void HandleHpChanged(float currentHp, float maxHp)
    {
        if (Owner == null || Owner.IsDead || maxHp <= 0f) return;

        float hpRatio = currentHp / maxHp;

        if (hpRatio < 0.5f && !appliedPassive)
        {
            appliedPassive = true;

            if (Owner.EffectService != null && !Owner.EffectService.HasEffect(PASSIVE_EFFECT_ID))
            {
                var passiveDmgReduction = new DamageReductionEffect(
                    effectId: PASSIVE_EFFECT_ID,
                    effectName: Config?.PassiveSkill?.passiveName ?? "Bất Khuất (Nội Tại -20% Sát Thương)",
                    durationTurns: 2,
                    reductionValue: 20f,
                    reductionType: ModifierType.Percent,
                    icon: Config?.PassiveSkill?.icon
                ).SetPersistentVfx("VFX/ShieldRing", EffectVfxSocket.Chest);

                Owner.ApplyEffect(passiveDmgReduction, Owner);
                Debug.Log($"🔥 [Nội Tại - Event OnHpChanged] Máu của {Owner.name} tụt xuống {hpRatio * 100f:F1}% (< 50%)! KÍCH HOẠT hiệu ứng Giảm 20% Sát Thương trong 2 lượt!");
            }
        }
    }

    public override void ApplyPassiveSkill(
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (Owner?.RuntimeStats != null)
        {
            HandleHpChanged(Owner.RuntimeStats.CurrentHp, Owner.RuntimeStats.MaxHp);
        }
    }
}
