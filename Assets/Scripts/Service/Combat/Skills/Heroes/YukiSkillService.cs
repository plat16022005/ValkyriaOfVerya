using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Hero Service] Triển khai toàn bộ logic bộ kỹ năng của Tướng Yuki (Sát Thủ / Kiếm Khách).
/// <para>
/// - Đánh thường, Chiến Kỹ và Tuyệt Kỹ: Kế thừa toàn bộ từ <see cref="DefaultHeroSkillService"/>,
///   tự động đọc cấu hình đòn đánh từ YukiSkill.asset (Chiến kỹ đâm 6 hit liên hoàn, Tuyệt kỹ đâm xuyên).
/// - Nội Tại (Passive - Nhãn Thần / Tuyệt Kỹ Chí Mạng):
///   Tự động tăng vĩnh viễn +10% Tỷ Lệ Chí Mạng (Crit Rate) và +100% Sát Thương Chí Mạng (Crit Damage) cho Yuki.
/// </para>
/// </summary>
public class YukiSkillService : DefaultHeroSkillService
{
    public const string PASSIVE_EFFECT_ID = "passive_yuki_crit";

    public const float BONUS_CRIT_RATE = 10f;       // +10% Tỷ Lệ Chí Mạng
    public const float BONUS_CRIT_DAMAGE = 100f;    // +100% Sát Thương Chí Mạng

    private bool passiveApplied = false;

    public override void Initialize(HeroCombatController owner, HeroSkillConfig config, ISkillPointService skillPointService)
    {
        base.Initialize(owner, config, skillPointService);
        passiveApplied = false;
        ApplyPassiveSkill();
    }

    public override void OnCombatStart(
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        base.OnCombatStart(allAllies, allEnemies);
        ApplyPassiveSkill(allAllies, allEnemies);
    }

    public override void ApplyPassiveSkill(
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (passiveApplied || Owner == null || Owner.RuntimeStats == null) return;
        passiveApplied = true;

        // 1. Tăng vĩnh viễn chỉ số vào RuntimeStats của Yuki
        float oldCritRate = Owner.RuntimeStats.CritRate;
        float oldCritDamage = Owner.RuntimeStats.CritDamage;

        Owner.RuntimeStats.CritRate = Mathf.Clamp(Owner.RuntimeStats.CritRate + BONUS_CRIT_RATE, 0f, 100f);
        Owner.RuntimeStats.CritDamage += BONUS_CRIT_DAMAGE;

        string passiveName = !string.IsNullOrEmpty(Config?.PassiveSkill?.passiveName) 
            ? Config.PassiveSkill.passiveName 
            : "Nhãn Thần Tuyệt Sát (Nội Tại)";

        Debug.Log($"🗡️ [Nội Tại Yuki - {passiveName}] Kích hoạt thành công trên {Owner.name}: " +
                  $"+{BONUS_CRIT_RATE}% Tỷ Lệ Chí Mạng ({oldCritRate:F1}% ➔ {Owner.RuntimeStats.CritRate:F1}%), " +
                  $"+{BONUS_CRIT_DAMAGE}% Sát Thương Chí Mạng ({oldCritDamage:F1}% ➔ {Owner.RuntimeStats.CritDamage:F1}%)!");
    }
}
