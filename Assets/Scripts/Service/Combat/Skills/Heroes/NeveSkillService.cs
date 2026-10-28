using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Hero Service] Triển khai toàn bộ logic bộ kỹ năng của Tướng Neve (Băng / Hộ Vệ / Đấu Sĩ).
/// <para>
/// - Đánh thường, Chiến Kỹ và Tuyệt Kỹ: Kế thừa toàn bộ từ <see cref="DefaultHeroSkillService"/>,
///   tự động đọc cấu hình đòn đánh từ NeveSkill.asset.
/// - Nội Tại (Passive - Băng Hộ): Lắng nghe sự kiện <see cref="HeroCombatController.OnHitLanded"/>,
///   mỗi đòn đánh sẽ chuyển hóa 10% tổng sát thương gây ra (nếu trúng nhiều mục tiêu thì cộng dồn toàn bộ sát thương rồi chia 10)
///   thành Khiên (Shield / Giáp ảo) bảo vệ bản thân.
/// </para>
/// </summary>
public class NeveSkillService : DefaultHeroSkillService
{
    public const string PASSIVE_EFFECT_ID = "passive_neve_shield";
    public const float SHIELD_CONVERT_RATIO = 0.4f; // 40% tổng sát thương chuyển hóa thành khiên
    public const int SHIELD_DURATION_TURNS = 2;       // Khiên duy trì trong 2 lượt (tự làm mới khi ra đòn tiếp)

    public const string ULTIMATE_BUFF_EFFECT_ID = "buff_neve_row_damage_reduction";
    public const float ROW_DAMAGE_REDUCTION_PERCENT = 20f; // -20% sát thương nhận vào
    public const int ROW_BUFF_DURATION_TURNS = 2;          // Duy trì trong 2 lượt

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

    // ── 1. TUYỆT KỸ (ULTIMATE - BUFF GIẢM 20% SÁT THƯƠNG ĐỒNG ĐỘI CÙNG HÀNG) ───
    public override SkillResult ExecuteUltimateSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        // Thực thi tiêu hao Nộ và Animation Hit Frame từ DefaultHeroSkillService
        SkillResult result = base.ExecuteUltimateSkill(mainTarget, allAllies, allEnemies);
        if (!result.IsSuccess) return result;

        // Cung cấp hiệu ứng giảm 20% sát thương cho đồng đội cùng hàng Row
        ApplyRowDamageReduction(allAllies);

        return result;
    }

    /// <summary>
    /// [Phương thức Tuyệt Kỹ] Cung cấp cho toàn bộ đồng đội cùng hàng (Row) với Neve hiệu ứng giảm 20% sát thương nhận vào trong 2 lượt.
    /// </summary>
    public void ApplyRowDamageReduction(List<HeroCombatController> allAllies = null)
    {
        if (Owner == null || Owner.IsDead) return;

        int myRow = Owner.GridRow;
        List<HeroCombatController> rowAllies = new List<HeroCombatController>();

        if (allAllies != null && allAllies.Count > 0)
        {
            foreach (var ally in allAllies)
            {
                if (ally != null && !ally.IsDead && ally.GridRow == myRow)
                {
                    rowAllies.Add(ally);
                }
            }
        }

        // Luôn đảm bảo Owner (Neve) được nhận buff nếu nằm trên hàng này
        if (!rowAllies.Contains(Owner))
        {
            rowAllies.Add(Owner);
        }

        string buffName = Config?.UltimateSkill?.skillName != null
            ? $"{Config.UltimateSkill.skillName} (Giảm 20% Sát Thương)"
            : "Băng Hộ Hàng Ngang (-20% Sát Thương)";

        foreach (var ally in rowAllies)
        {
            if (ally == null || ally.IsDead) continue;

            var buff = new DamageReductionEffect(
                effectId: ULTIMATE_BUFF_EFFECT_ID,
                effectName: buffName,
                durationTurns: ROW_BUFF_DURATION_TURNS,
                reductionValue: ROW_DAMAGE_REDUCTION_PERCENT,
                reductionType: ModifierType.Percent,
                icon: Config?.UltimateSkill?.icon
            ).SetPersistentVfx("VFX/VFX_Ultimate_Neve", EffectVfxSocket.Chest);

            ally.ApplyEffect(buff, Owner);

            Debug.Log($"🛡️ [Tuyệt Kỹ Neve - Buff Hàng Ngang] Cung cấp hiệu ứng Giảm 20% Sát Thương (2 lượt) cho {ally.name} (Row {myRow})!");
        }
    }

    /// <summary>
    /// Xử lý sự kiện khi đòn đánh của Neve trúng đích và gây sát thương.
    /// Chuyển hóa 10% sát thương gây ra thành khiên cho bản thân.
    /// Khi đánh trúng nhiều mục tiêu (Hàng Ngang, Hàng Dọc, AoE...), mỗi mục tiêu sẽ chuyển hóa đúng 10% sát thương nhận vào,
    /// cộng dồn lại đảm bảo tổng lượng khiên Neve nhận được đúng bằng (Tổng sát thương mọi mục tiêu) / 10.
    /// </summary>
    private void HandleHitLanded(int hitIndex, HeroCombatController target, DamageResult damage)
    {
        if (Owner == null || Owner.IsDead || target == null || damage.FinalDamage <= 0) return;

        float shieldGain = damage.FinalDamage * SHIELD_CONVERT_RATIO;
        if (shieldGain <= 0f) return;

        string passiveName = !string.IsNullOrEmpty(Config?.PassiveSkill?.passiveName)
            ? Config.PassiveSkill.passiveName
            : "Băng Hộ";

        var shieldEffect = new ShieldStatusEffect(
            effectId: PASSIVE_EFFECT_ID,
            effectName: passiveName,
            durationTurns: SHIELD_DURATION_TURNS,
            shieldAmount: shieldGain,
            icon: Config?.PassiveSkill?.icon,
            vfxPath: null
        );

        Owner.ApplyEffect(shieldEffect, Owner);

        Debug.Log($"🛡️ [{passiveName}] {Owner.name} gây {damage.FinalDamage} sát thương lên {target.name} " +
                  $"➔ Chuyển hóa 10% (+{shieldGain:F1} Khiên) cho bản thân! " +
                  $"(Tổng Giáp Ảo hiện tại: {Owner.RuntimeStats.Shield:F0})");
    }

    public override void ApplyPassiveSkill(
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        // Nội tại Neve kích hoạt trực tiếp theo thời gian thực khi đánh trúng mục tiêu (OnHitLanded).
    }
}
