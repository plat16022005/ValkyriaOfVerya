using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Hero Service] Triển khai toàn bộ logic bộ kỹ năng của Tướng Setsuna (Sát Thủ / Kiếm Ma).
/// <para>
/// - Đánh thường, Chiến Kỹ và Tuyệt Kỹ: Kế thừa toàn bộ từ <see cref="DefaultHeroSkillService"/>,
///   tự động đọc cấu hình đòn đánh từ SetsunaSkill.asset.
/// - Nội Tại (Passive - Tuyệt Sát Hồi Lượt):
///   1. Kẻ địch dưới 50% HP chịu thêm 20% sát thương từ Setsuna.
///   2. Khi Setsuna tiêu diệt mục tiêu địch, Setsuna lập tức nhận một lượt bổ sung, hành động ngay lập tức (Extra Turn).
/// </para>
/// </summary>
public class SetsunaSkillService : DefaultHeroSkillService
{
    public const string PASSIVE_ID = "passive_setsuna";
    public const float EXECUTE_HP_THRESHOLD = 0.5f;     // Kẻ địch dưới 50% HP
    public const float BONUS_DAMAGE_RATIO = 0.20f;       // Chịu thêm 20% sát thương từ Setsuna

    private bool _extraTurnGrantedThisTurn = false;

    public override void Initialize(HeroCombatController owner, HeroSkillConfig config, ISkillPointService skillPointService)
    {
        if (Owner != null)
        {
            Owner.OnHitLanded -= HandleHitLanded;
            Owner.OnAttackPerformed -= HandleAttackPerformed;
        }

        base.Initialize(owner, config, skillPointService);

        _extraTurnGrantedThisTurn = false;

        if (Owner != null)
        {
            Owner.OnHitLanded += HandleHitLanded;
            Owner.OnAttackPerformed += HandleAttackPerformed;
        }
    }

    public override void OnTurnStart()
    {
        base.OnTurnStart();
        // Mỗi khi bắt đầu một lượt mới (dù là lượt thường hay lượt bổ sung), làm mới cờ cấp lượt
        _extraTurnGrantedThisTurn = false;
    }

    public override SkillResult ExecuteNormalAttack(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        _extraTurnGrantedThisTurn = false;
        return base.ExecuteNormalAttack(mainTarget, allAllies, allEnemies);
    }

    public override SkillResult ExecuteActiveSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        _extraTurnGrantedThisTurn = false;
        return base.ExecuteActiveSkill(mainTarget, allAllies, allEnemies);
    }

    public override SkillResult ExecuteUltimateSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        _extraTurnGrantedThisTurn = false;
        return base.ExecuteUltimateSkill(mainTarget, allAllies, allEnemies);
    }

    // ── NỘI TẠI 1: KẺ ĐỊCH DƯỚI 50% HP CHỊU THÊM 20% SÁT THƯƠNG TỪ SETSUNA ───
    public override void ModifyOutgoingDamage(ref DamageResult damage, HeroCombatController target)
    {
        if (Owner == null || Owner.IsDead || target == null || target.IsDead || target == Owner) return;

        // Chỉ áp dụng lên mục tiêu địch
        if (target.Team == Owner.Team) return;

        if (target.RuntimeStats == null || target.RuntimeStats.MaxHp <= 0f) return;

        float hpRatio = target.RuntimeStats.CurrentHp / target.RuntimeStats.MaxHp;

        // Kẻ địch dưới 50% HP
        if (hpRatio < EXECUTE_HP_THRESHOLD)
        {
            int bonusDamage = Mathf.RoundToInt(damage.FinalDamage * BONUS_DAMAGE_RATIO);
            if (bonusDamage <= 0 && damage.FinalDamage > 0) bonusDamage = 1;

            damage.FinalDamage += bonusDamage;
            damage.RawDamage += bonusDamage;

            // Cập nhật cờ dự đoán tử trận (tính cả Giáp Ảo / Khiên Chắn trước Máu)
            float effectiveHp = target.RuntimeStats.CurrentHp + Mathf.Max(0f, target.RuntimeStats.Shield);
            damage.IsDead = damage.FinalDamage > 0 && (effectiveHp - damage.FinalDamage) <= 0f;

            string passiveName = !string.IsNullOrEmpty(Config?.PassiveSkill?.passiveName)
                ? Config.PassiveSkill.passiveName
                : "Tuyệt Sát Hồi Lượt";

            Debug.Log($"🗡️⚡ [{passiveName}] Kẻ địch {target.name} dưới 50% HP ({hpRatio * 100f:F1}%) ➔ Chịu thêm 20% sát thương (+{bonusDamage} DMG)! Sát thương tổng: {damage.FinalDamage}");
        }
    }

    // ── NỘI TẠI 2: TIÊU DIỆT MỤC TIÊU ĐỊCH ➔ LẬP TỨC NHẬN MỘT LƯỢT BỔ SUNG ───
    private void HandleHitLanded(int hitIndex, HeroCombatController target, DamageResult damage)
    {
        CheckAndGrantKillExtraTurn(target, damage);
    }

    private void HandleAttackPerformed(HeroCombatController target, DamageResult damage)
    {
        CheckAndGrantKillExtraTurn(target, damage);
    }

    private void CheckAndGrantKillExtraTurn(HeroCombatController target, DamageResult damage)
    {
        if (Owner == null || Owner.IsDead) return;
        if (target == null || target == Owner) return;

        // Chỉ tính khi tiêu diệt mục tiêu phe địch
        if (target.Team == Owner.Team) return;

        // Kiểm tra mục tiêu đã thực sự bị tiêu diệt (Máu <= 0)
        // Tuyệt đối không dùng damage.IsDead vì đòn đánh có thể chỉ làm vỡ giáp ảo/khiên chắn trong khi mục tiêu vẫn còn sống!
        if (target.IsDead)
        {
            if (_extraTurnGrantedThisTurn)
            {
                Debug.Log($"🗡️ [Nội Tại Setsuna] {Owner.name} tiếp tục hạ gục kẻ địch {target.name} (Lượt bổ sung đã được kích hoạt trong đòn đánh này)!");
                return;
            }

            _extraTurnGrantedThisTurn = true;

            string passiveName = !string.IsNullOrEmpty(Config?.PassiveSkill?.passiveName)
                ? Config.PassiveSkill.passiveName
                : "Tuyệt Sát Hồi Lượt";

            Debug.Log($"🔥⚡ [{passiveName}] {Owner.name} ĐÃ HẠ GỤC {target.name}! LẬP TỨC NHẬN MỘT LƯỢT BỔ SUNG VÀ HÀNH ĐỘNG NGAY LẬP TỨC!");

            // 1. Thưởng thêm 1 lượt phụ chèn lên đầu hàng đợi lượt
            Owner.GrantExtraTurn();

            // 2. Hiển thị chữ nổi Floating Text riêng biệt (Màu vàng kim ánh sét) trên đầu Setsuna
            if (DamageTextManager.Instance != null)
            {
                DamageTextManager.Instance.ShowExtraTurn(
                    Owner.transform.position + Vector3.up * 2.2f,
                    "LƯỢT BỔ SUNG!"
                );
            }
        }
    }

    public override void ApplyPassiveSkill(
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        // Nội tại của Setsuna phản ứng tự động theo thời gian thực (ModifyOutgoingDamage & OnHitLanded).
    }
}
