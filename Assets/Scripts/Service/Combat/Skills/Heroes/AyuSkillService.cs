using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Hero Service] Triển khai toàn bộ logic bộ kỹ năng của Tướng Ayu (Xạ Thủ / Laser).
/// <para>
/// - Đánh thường, Chiến Kỹ và Tuyệt Kỹ: Kế thừa toàn bộ từ <see cref="DefaultHeroSkillService"/>,
///   tự động đọc cấu hình đòn đánh từ AyuSkill.asset (Đánh thường bắn 1 viên đạn, Chiến kỹ bắn đạn mạnh, Tuyệt kỹ bắn laser quét hàng dọc).
/// - Nội Tại (Passive - Chiến Ý): Khi vào trận đấu, tự động tăng 10% Sức tấn công (ATK) cho Ayu trong suốt trận đấu.
/// </para>
/// </summary>
public class AyuSkillService : DefaultHeroSkillService
{
    public const string PASSIVE_EFFECT_ID = "passive_ayu_atk";
    public const float BONUS_ATK_PERCENT = 10f; // +10% Sức Tấn Công khi vào trận

    private bool passiveApplied = false;

    public override void Initialize(HeroCombatController owner, HeroSkillConfig config, ISkillPointService skillPointService)
    {
        if (Owner != null)
        {
            Owner.OnCombatStarted -= HandleCombatStarted;
        }

        base.Initialize(owner, config, skillPointService);

        passiveApplied = false;

        if (Owner != null)
        {
            Owner.OnCombatStarted += HandleCombatStarted;
        }
    }

    private void HandleCombatStarted(List<HeroCombatController> allAllies, List<HeroCombatController> allEnemies)
    {
        ApplyPassiveSkill(allAllies, allEnemies);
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

        float oldAtk = Owner.RuntimeStats.Atk;
        float bonusAtk = oldAtk * (BONUS_ATK_PERCENT / 100f);
        Owner.RuntimeStats.Atk += bonusAtk;

        string passiveName = !string.IsNullOrEmpty(Config?.PassiveSkill?.passiveName) 
            ? Config.PassiveSkill.passiveName 
            : "Chiến Ý (Nội Tại)";

        Debug.Log($"🎯 [Nội Tại Ayu - {passiveName}] Kích hoạt khi vào trận trên {Owner.name}: " +
                  $"+{BONUS_ATK_PERCENT}% Sức Tấn Công ({oldAtk:F1} ➔ {Owner.RuntimeStats.Atk:F1}, +{bonusAtk:F1} ATK)!");
    }
}
