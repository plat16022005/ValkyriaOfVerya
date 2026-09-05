using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [ScriptableObject] Cấu hình toàn bộ bộ kỹ năng của một Hero (Đánh thường, Kỹ năng đặc biệt, Tuyệt kỹ, Nội tại).
/// </summary>
[CreateAssetMenu(fileName = "NewHeroSkillConfig", menuName = "Game Config/Hero Skill Config")]
public class HeroSkillConfig : ScriptableObject
{
    [Header("── Định Danh Tướng ─────────────────────────")]
    [Tooltip("Khớp với heroId trong HeroStats (VD: hero_hitomi, hero_ayu)")]
    [SerializeField] private string heroId = "hero_hitomi";

    [Header("── 1. Đánh Thường (Normal Attack) ──────────")]
    [SerializeField] private SkillConfigEntry normalAttack;

    [Header("── 2. Kỹ Năng Đặc Biệt (Active Skill) ──────")]
    [SerializeField] private SkillConfigEntry activeSkill;

    [Header("── 3. Tuyệt Kỹ (Ultimate Skill) ────────────")]
    [SerializeField] private SkillConfigEntry ultimateSkill;

    [Header("── 4. Nội Tại (Passive Skill) ──────────────")]
    [SerializeField] private PassiveConfigEntry passiveSkill;

    // Getters
    public string HeroId => heroId;
    public SkillConfigEntry NormalAttack => normalAttack;
    public SkillConfigEntry ActiveSkill => activeSkill;
    public SkillConfigEntry UltimateSkill => ultimateSkill;
    public PassiveConfigEntry PassiveSkill => passiveSkill;

    public static HeroSkillConfig Create(
        string heroId,
        SkillConfigEntry normal,
        SkillConfigEntry active,
        SkillConfigEntry ultimate,
        PassiveConfigEntry passive = null)
    {
        var config = ScriptableObject.CreateInstance<HeroSkillConfig>();
        config.heroId = heroId;
        config.normalAttack = normal;
        config.activeSkill = active;
        config.ultimateSkill = ultimate;
        config.passiveSkill = passive;
        return config;
    }
}

/// <summary>
/// [Data Model] Cấu hình chi tiết của một Thức Đánh / Đòn Đánh (Strike / Hit) trong combo chiêu.
/// Cho phép mỗi thức có Phạm vi mục tiêu (Hàng ngang, Hàng dọc, Toàn thể) và Sát thương riêng!
/// </summary>
[Serializable]
public class SkillHitEntry
{
    [Tooltip("Tên thức đánh (VD: Thức 1 - Hoành Trảm, Thức 2 - Tung Trảm...)")]
    public string hitName = "Thức 1";

    [Tooltip("Phạm vi mục tiêu của riêng thức này (Hàng Ngang, Hàng Dọc, AoE, Đánh đơn...)")]
    public TargetScope targetScope = TargetScope.SingleEnemy;

    [Tooltip("Hệ số sát thương tính theo % ATK của thức này (VD: 0.5 = 50% ATK, 1.6 = 160% ATK)")]
    public float damageMultiplier = 1.0f;

    [Tooltip("Tỷ lệ Chí Mạng cộng thêm riêng cho thức này (Tính theo %, VD: 20 = +20% Crit Rate)")]
    public float bonusCritRate = 0f;

    public SkillHitEntry() { }

    public SkillHitEntry(string name, TargetScope scope, float mult, float crit = 0f)
    {
        hitName = name;
        targetScope = scope;
        damageMultiplier = mult;
        bonusCritRate = crit;
    }
}

/// <summary>
/// [Data Model] Cấu hình tổng thể của 1 Kỹ Năng.
/// </summary>
[Serializable]
public class SkillConfigEntry
{
    // ── 1. THÔNG TIN HIỂN THỊ & HOẠT ẢNH ──────────────────────────────────────
    [Header("── 1. Thông Tin Hiển Thị ─────────────────────────")]
    [Tooltip("Mã định danh kỹ năng duy nhất (VD: skill_hitomi_normal, skill_hitomi_ultimate)")]
    public string skillId = "skill_default";

    [Tooltip("Tên hiển thị của kỹ năng trên giao diện UI")]
    public string skillName = "Tên Kỹ Năng";

    [Tooltip("Mô tả chi tiết hiệu ứng và sát thương của kỹ năng")]
    [TextArea(2, 4)]
    public string description = "Mô tả chiêu thức...";

    [Tooltip("Hình ảnh Icon chiêu thức hiển thị trên nút bấm kỹ năng (UI)")]
    public Sprite icon;

    [Tooltip("Tên Trigger hoạt ảnh trong Animator (VD: Attack, Skill, Ultimate)")]
    public string animationTrigger = "Attack";

    // ── 2. CÁC THỨC ĐÁNH TRONG CHIÊU (MULTI-STRIKE / COMBO) ──────────────────
    [Header("── 2. Các Thức Đánh (Combo Strikes) ───────────────")]
    [Tooltip("Danh sách các thức đánh trong combo chiêu.\nMỗi thức có thể có TargetScope (Ngang/Dọc/AoE) và % ATK riêng biệt!")]
    public List<SkillHitEntry> hits = new List<SkillHitEntry>
    {
        new SkillHitEntry("Thức 1", TargetScope.SingleEnemy, 1.0f)
    };

    [Tooltip("Hệ số hồi máu theo % ATK (Dành riêng cho Tướng Hỗ Trợ/Healer, để 0 nếu là tướng gây Dame)")]
    [Range(0f, 5f)]
    public float healMultiplier = 0f;

    [Tooltip("Sát thương Chí Mạng cộng thêm chung cho chiêu (Tính theo %, VD: 50 = +50% Crit Dmg)")]
    public float bonusCritDamage = 0f;

    // ── 3. TÀI NGUYÊN CHIẾN THUẬT (POINT SKILL & NỘ KHÍ) ────────────────────
    [Header("── 3. Tài Nguyên (PointSkill & Nộ Khí) ─────────────")]
    [Tooltip("Thay đổi Điểm Kỹ Năng (PointSkill) chung của cả đội:\n" +
             "- Đánh thường: +1 Điểm\n" +
             "- Chiến kỹ đặc biệt (Active): -1 Điểm\n" +
             "- Tuyệt kỹ (Ultimate): 0")]
    [Range(-5, 5)]
    public int skillPointDelta = 0;

    [Tooltip("Lượng Nộ Khí cá nhân nạp cho Tướng khi dùng chiêu (+25 cho đánh thường, +30 cho active)")]
    [Range(0f, 100f)]
    public float rageGain = 25f;

    [Tooltip("Lượng Nộ Khí cá nhân tiêu hao (0 cho thường/active, 100 cho Tuyệt Kỹ)")]
    [Range(0f, 100f)]
    public float rageCost = 0f;

    // ── 4. THUỘC TÍNH TIỆN ÍCH HỖ TRỢ CODE (GETTERS) ─────────────────────────
    /// <summary>Tổng hệ số sát thương của tất cả các thức đánh cộng lại.</summary>
    public float TotalDamageMultiplier
    {
        get
        {
            if (hits == null || hits.Count == 0) return 1.0f;
            float total = 0f;
            foreach (var hit in hits) total += hit.damageMultiplier;
            return total;
        }
    }

    /// <summary>Số thức đánh liên hoàn trong kỹ năng này.</summary>
    public int HitCount => hits != null && hits.Count > 0 ? hits.Count : 1;

    /// <summary>Kỹ năng này có nhiều thức đánh liên tiếp không?</summary>
    public bool IsMultiHit => HitCount > 1;

    /// <summary>Kỹ năng này có tính năng hồi máu không?</summary>
    public bool IsHealSkill => healMultiplier > 0f;

    /// <summary>Kỹ năng này có yêu cầu Nộ để xả không?</summary>
    public bool RequiresRage => rageCost > 0f;
}

[Serializable]
public class PassiveConfigEntry
{
    public string passiveId = "passive_default";
    public string passiveName = "Tên Nội Tại";
    [TextArea(2, 4)]
    public string description = "Mô tả nội tại...";
    public Sprite icon;
}

public enum TargetScope
{
    // ── Nhóm Tấn Công Kẻ Địch ──────────────────────────────────
    SingleEnemy,        // 1 kẻ địch được chọn (Đánh đơn)
    EnemyRow,           // Cùng HÀNG NGANG với mục tiêu (Row 0, 1, hoặc 2)
    EnemyColumn,        // Cùng HÀNG DỌC / CỘT với mục tiêu (Col 0, 1, hoặc 2 - Xuyên 3 hàng)
    FrontRowEnemies,    // Toàn bộ kẻ địch ở Hàng Trước (Row 0)
    MidRowEnemies,      // Toàn bộ kẻ địch ở Hàng Giữa (Row 1)
    BackRowEnemies,     // Toàn bộ kẻ địch ở Hàng Sau (Row 2 - Sát thủ móc lốp)
    AdjacentEnemies,    // Mục tiêu chính + các kẻ địch lân cận cùng hàng
    CrossEnemies,       // Hình CHỮ THẬP (Mục tiêu chính + Trên, Dưới, Trái, Phải)
    AllEnemies,         // Toàn bộ kẻ địch trên sân (AoE cả lưới 3x3)
    LowestHpEnemy,      // Kẻ địch thấp máu nhất
    RandomEnemy,        // Kẻ địch ngẫu nhiên

    // ── Nhóm Hỗ Trợ / Hồi Máu Đồng Đội ─────────────────────────
    Self,               // Bản thân người dùng
    SingleAlly,         // 1 đồng đội được chọn
    LowestHpAlly,       // Đồng đội có % HP thấp nhất hiện tại
    AllAllies           // Toàn bộ đồng đội trên sân
}