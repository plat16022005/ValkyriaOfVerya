using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Hero Service] Triển khai toàn bộ logic bộ kỹ năng của Tướng Irina (Hỗ Trợ / Trị Liệu).
/// <para>
/// - Các kỹ năng Đánh Thường, Chiến Kỹ và Tuyệt Kỹ: Kế thừa hoàn toàn từ <see cref="DefaultHeroSkillService"/>, 
///   tự động đọc thông số từ file cấu hình HeroSkillConfig (IrinaSkill.asset).
/// - Nội Tại (Passive): Lắng nghe sự kiện <see cref="HeroCombatController.OnCombatStarted"/>, 
///   khi trận đấu bắt đầu sẽ cung cấp hiệu ứng Hồi Máu Liên Tục (HoT) cho đồng đội bằng 50% Sức tấn công (ATK) của Irina mỗi lượt.
/// </para>
/// </summary>
public class IrinaSkillService : DefaultHeroSkillService
{
    public const string PASSIVE_EFFECT_ID = "effect_hot_irina";

    private bool passiveApplied = false;

    public override void Initialize(HeroCombatController owner, HeroSkillConfig config, ISkillPointService skillPointService)
    {
        // Hủy đăng ký cũ nếu đã từng gán
        if (Owner != null)
        {
            Owner.OnCombatStarted -= HandleCombatStarted;
        }

        base.Initialize(owner, config, skillPointService);

        passiveApplied = false;

        // Lắng nghe sự kiện trước khi bắt đầu trận đấu để kích hoạt nội tại đầu trận
        if (Owner != null)
        {
            Owner.OnCombatStarted += HandleCombatStarted;
        }
    }

    /// <summary>
    /// Handler xử lý sự kiện khi bắt đầu trận đấu (OnCombatStarted).
    /// </summary>
    private void HandleCombatStarted(List<HeroCombatController> allAllies, List<HeroCombatController> allEnemies)
    {
        ApplyPassiveSkill(allAllies, allEnemies);
    }

    /// <summary>
    /// Kích hoạt Nội Tại: Cung cấp hiệu ứng Hồi Máu Liên Tục (HoT) = 50% ATK của Irina mỗi lượt cho đồng đội.
    /// Chỉ kích hoạt một lần duy nhất khi bắt đầu trận chiến.
    /// </summary>
    public override void ApplyPassiveSkill(
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (passiveApplied || Owner == null || Owner.IsDead) return;
        passiveApplied = true;

        // Xác định danh sách nhận buff: toàn bộ đồng minh phe ta (bao gồm cả Irina)
        List<HeroCombatController> recipients = new List<HeroCombatController>();
        if (allAllies != null && allAllies.Count > 0)
        {
            recipients.AddRange(allAllies);
        }
        else
        {
            recipients.Add(Owner);
        }

        string passiveName = !string.IsNullOrEmpty(Config?.PassiveSkill?.passiveName) 
            ? Config.PassiveSkill.passiveName 
            : "Hồi Máu Liên Tục";

        foreach (var ally in recipients)
        {
            if (ally == null || ally.IsDead) continue;

            // Hiệu ứng HoT hồi máu mỗi lượt = 50% ATK thời gian thực của Irina
            var hotEffect = new HotStatusEffect(
                effectId: PASSIVE_EFFECT_ID,
                effectName: passiveName,
                durationTurns: 3,
                scalingValue: 50f, // 50% ATK Irina
                calculationType: HotCalculationType.PercentCasterAtk,
                maxStacks: 1,
                icon: Config?.PassiveSkill?.icon
            ).SetVfx("VFX/Heal_VFX_Irina", EffectVfxSocket.Root); //SetPersistentVfx khi muốn có vfx vĩnh viễn đến khi hết hiệu ứng hoặc muốn thời gian biến mất cụ thể thì thêm tham số thời gian vào.

            ally.ApplyEffect(hotEffect, Owner);
            Debug.Log($"🌸 [Nội Tại Irina] {ally.name} nhận buff [{passiveName}] (Hồi 50% ATK Irina mỗi lượt, duy trì 3 lượt)!");
        }
    }
}
