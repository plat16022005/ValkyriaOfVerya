using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Hero Service] Triển khai toàn bộ logic bộ kỹ năng của Tướng Yuuha.
/// <para>
/// - Đánh thường, Chiến Kỹ và Tuyệt Kỹ: Kế thừa toàn bộ từ <see cref="DefaultHeroSkillService"/>,
///   tự động đọc cấu hình đòn đánh từ file cấu hình YuuhaSkill.asset.
/// - Nội Tại (Passive - Bộc Phá Ấn Ký):
///   Lắng nghe sự kiện <see cref="HeroCombatController.OnHitLanded"/>,
///   mỗi khi đòn đánh trúng mục tiêu sẽ tích 1 tầng Dấu Ấn. Khi tích đủ 5 tầng,
///   ngay lập tức kích nổ gây sát thương bộc phá bằng 100% Sức tấn công (ATK) của Yuuha.
/// </para>
/// </summary>
public class YuuhaSkillService : DefaultHeroSkillService
{
    public const string PASSIVE_EFFECT_ID = "effect_yuuha_mark";
    public const int REQUIRED_STACKS = 5;
    public const float BURST_DAMAGE_MULTIPLIER = 1.0f; // 100% Sức tấn công của Yuuha

    public override void Initialize(HeroCombatController owner, HeroSkillConfig config, ISkillPointService skillPointService)
    {
        // Hủy đăng ký cũ nếu đã từng gán trước đó
        if (Owner != null)
        {
            Owner.OnHitLanded -= HandleHitLanded;
        }

        base.Initialize(owner, config, skillPointService);

        // Lắng nghe sự kiện mỗi khi đòn đánh của Yuuha chạm trúng mục tiêu
        if (Owner != null)
        {
            Owner.OnHitLanded += HandleHitLanded;
        }
    }

    /// <summary>
    /// Xử lý tích tầng nội tại mỗi khi Yuuha tung đòn đánh trúng đích.
    /// </summary>
    private void HandleHitLanded(int hitIndex, HeroCombatController target, DamageResult damage)
    {
        if (Owner == null || Owner.IsDead || target == null || target.IsDead || target == Owner)
            return;

        Debug.Log($"🌸 [YuuhaSkillService] Đòn đánh của Yuuha chạm đích lên {target.name} (Hit {hitIndex}) -> Áp dụng nội tại!");
        ApplyPassiveToTarget(target);
    }

    /// <summary>
    /// Áp dụng hoặc cộng dồn Dấu Ấn Bộc Phá lên mục tiêu.
    /// </summary>
    public void ApplyPassiveToTarget(HeroCombatController target)
    {
        if (target == null || target.IsDead) return;

        string passiveName = !string.IsNullOrEmpty(Config?.PassiveSkill?.passiveName)
            ? Config.PassiveSkill.passiveName
            : "Ấn Ký Bộc Phá";

        var markEffect = new YuuhaPassiveMarkEffect(
            effectId: PASSIVE_EFFECT_ID,
            effectName: passiveName,
            durationTurns: 3,
            maxStacks: REQUIRED_STACKS,
            burstMultiplier: BURST_DAMAGE_MULTIPLIER,
            isTrueDamage: false, // Để false để trừ theo DEF mục tiêu; đổi thành true nếu muốn Sát Thương Chuẩn
            burstVfxPath: "VFX/VFX_Yuuha_BurstExplosion"
        );

        target.ApplyEffect(markEffect, Owner);
    }

    /// <summary>
    /// Hỗ trợ kiểm tra/áp dụng nội tại từ bên ngoài nếu cần.
    /// </summary>
    public override void ApplyPassiveSkill(
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        // Nội tại của Yuuha là On-Hit (khi đánh trúng), không phải dạng buff Aura đầu trận
    }
}
