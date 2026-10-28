using System.Collections.Generic;

/// <summary>
/// [Interface] Hợp đồng kỹ năng chuẩn của một Hero trong chiến đấu.
/// Mỗi Tướng (VD: Hitomi, Ayu...) sẽ có một Service riêng kế thừa interface này để tùy biến logic chiêu thức.
/// </summary>
public interface ISkillService
{
    // ── Thuộc Tính Cơ Bản ───────────────────────────────────────────────────
    HeroCombatController Owner { get; }
    HeroSkillConfig Config { get; }

    // ── Khởi Tạo ────────────────────────────────────────────────────────────
    /// <summary>
    /// Nạp dữ liệu cấu hình và dịch vụ điểm chiến kỹ chung cho Hero.
    /// </summary>
    void Initialize(HeroCombatController owner, HeroSkillConfig config, ISkillPointService skillPointService);

    // ── 1. Đánh Thường (Normal Attack) ──────────────────────────────────────
    /// <summary>
    /// Thi triển đòn đánh thường:
    /// <para>- Hồi +1 Điểm Kỹ Năng chung (PointSkill) cho đội.</para>
    /// <para>- Tự nạp +25 Nộ Khí cá nhân.</para>
    /// </summary>
    SkillResult ExecuteNormalAttack(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null
    );

    // ── 2. Kỹ Năng Đặc Biệt / Chiến Kỹ (Active Skill) ───────────────────────
    /// <summary>
    /// Thi triển Kỹ năng đặc biệt:
    /// <para>- Tiêu hao 1 Điểm Kỹ Năng chung (PointSkill) của đội.</para>
    /// <para>- Tự nạp +25 Nộ Khí cá nhân.</para>
    /// <para>- Tác động theo phạm vi (Đánh đơn, Hàng Ngang, Hàng Dọc, AoE hoặc Hồi máu).</para>
    /// </summary>
    SkillResult ExecuteActiveSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null
    );

    // ── 3. Tuyệt Kỹ / Chiêu Nộ (Ultimate Skill) ─────────────────────────────
    /// <summary>
    /// Thi triển Tuyệt Kỹ khi Nộ Khí đạt >= 100:
    /// <para>- Tiêu hao 100 Nộ Khí cá nhân (không tốn PointSkill chung).</para>
    /// <para>- Sát thương cực lớn (hỗ trợ Multi-Hit, bạo kích hoặc đại hồi máu).</para>
    /// </summary>
    SkillResult ExecuteUltimateSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null
    );

    // ── 4. Nội Tại (Passive Skill) & Khởi Đầu Trận Đấu ──────────────────────
    /// <summary>
    /// Kích hoạt NGAY KHI VÀO TRẬN (trước khi tính toán thứ tự lượt).
    /// Dành cho các nội tại: Tăng tốc độ đầu trận, tự bật khiên, hiệu ứng hào quang (Aura)...
    /// </summary>
    void OnCombatStart(List<HeroCombatController> allAllies = null, List<HeroCombatController> allEnemies = null);

    /// <summary>
    /// Kiểm tra và kích hoạt hiệu ứng bị động khi thỏa mãn điều kiện (VD: HP <= 50% tăng 20% ATK).
    /// </summary>
    void ApplyPassiveSkill(List<HeroCombatController> allAllies = null, List<HeroCombatController> allEnemies = null);

    /// <summary>
    /// Cho phép can thiệp và sửa đổi kết quả sát thương gây ra (Outgoing Damage) trước khi truyền sang mục tiêu.
    /// Dành cho các nội tại tăng sát thương lên mục tiêu thấp máu, sát thương chuẩn, xuyên giáp...
    /// </summary>
    void ModifyOutgoingDamage(ref DamageResult damage, HeroCombatController target);

    /// <summary>
    /// Kích hoạt khi Hero bắt đầu lượt hành động của mình (OnTurnStart).
    /// </summary>
    void OnTurnStart();

    /// <summary>
    /// Kích hoạt khi Hero kết thúc lượt hành động của mình (OnTurnEnd).
    /// </summary>
    void OnTurnEnd();

    // ── Kiểm Tra Điều Kiện Thi Triển ────────────────────────────────────────
    /// <summary>Kiểm tra đội có đủ PointSkill để dùng Active Skill không.</summary>
    bool CanCastActiveSkill();

    /// <summary>Kiểm tra Hero có đủ 100 Nộ Khí để xả Tuyệt Kỹ không.</summary>
    bool CanCastUltimate();
}
