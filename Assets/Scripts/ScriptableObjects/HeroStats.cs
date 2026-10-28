using System;
using Unity.VisualScripting;
using UnityEngine;

/// <summary>
/// [ScriptableObject] Định nghĩa cấu hình chỉ số gốc (Level 1) và tốc độ tăng trưởng của Tướng.
/// </summary>
[CreateAssetMenu(fileName = "NewHeroStats", menuName = "Game Config/Hero Stats")]
public class HeroStats : ScriptableObject
{
    [Header("── Thông Tin Cơ Bản ──────────────────────")]
    [Tooltip("Mã định danh duy nhất của Tướng (VD: hero_ayu, hero_mei)")]
    [SerializeField] private string heroId = "hero_default";

    [Tooltip("Tên hiển thị của Tướng")]
    [SerializeField] private string heroName = "Hero Name";

    [Tooltip("Ảnh đại diện / Avatar của Tướng (hiển thị trên UI)")]
    [SerializeField] private Sprite avatarImage;

    [Tooltip("Ảnh toàn thân / Full Body của Tướng (hiển thị trên UI chi tiết / banner)")]
    [SerializeField] private Sprite fullBodyImage;

    [Tooltip("Phẩm chất / Độ hiếm của Tướng (R, SR, SSR, UR)")]
    [SerializeField] private HeroRarity rarity = HeroRarity.SSR;

    [Header("── Chỉ Số Gốc (Level 1) ─────────────────")]
    [Tooltip("Máu tối đa cơ bản ở Level 1")]
    [SerializeField] private float baseHp = 1000f;

    [Tooltip("Lượng Máu tăng thêm mỗi khi lên 1 Level")]
    [SerializeField] private float hpGrowthPerLevel = 100f;

    [Tooltip("Tấn công cơ bản ở Level 1")]
    [SerializeField] private float baseAtk = 100f;

    [Tooltip("Lượng Tấn công tăng thêm mỗi khi lên 1 Level")]
    [SerializeField] private float atkGrowthPerLevel = 10f;

    [Tooltip("Phòng thủ cơ bản ở Level 1")]
    [SerializeField] private float baseDef = 50f;

    [Tooltip("Lượng Phòng thủ tăng thêm mỗi khi lên 1 Level")]
    [SerializeField] private float defGrowthPerLevel = 5f;

    [Tooltip("Tốc độ đánh / Tốc độ đi lượt cơ bản")]
    [SerializeField] private float baseSpeed = 100f;

    [Header("── Bạo Kích & Nộ Khí ────────────────────")]
    [Tooltip("Tỷ lệ bạo kích cơ bản (tính theo %, VD: 5 = 5%)")]
    [Range(0f, 100f)]
    [SerializeField] private float baseCritRate = 5f;

    [Tooltip("Sát thương bạo kích cơ bản (tính theo %, VD: 150 = 150% = 1.5x ATK)")]
    [SerializeField] private float baseCritDamage = 150f;

    [Tooltip("Nộ khí tối đa cần để thi triển Ultimate (Cố định 100)")]
    [SerializeField] private float maxRage = 100f;

    [Header("── Thông số kỹ năng của nhân vật ───────")]
    [Tooltip("Data kỹ năng của nhân vật")]
    [SerializeField] private HeroSkillConfig HeroSkill;

    // ── Public Getters ────────────────────────────────────────────────────────
    public string HeroId => heroId;
    public string HeroName => heroName;
    public Sprite AvatarImage => avatarImage;
    public Sprite Avatar => avatarImage;
    public Sprite FullBodyImage => fullBodyImage;
    public HeroRarity Rarity => rarity;
    public float BaseHp => baseHp;
    public float HpGrowthPerLevel => hpGrowthPerLevel;
    public float BaseAtk => baseAtk;
    public float AtkGrowthPerLevel => atkGrowthPerLevel;
    public float BaseDef => baseDef;
    public float DefGrowthPerLevel => defGrowthPerLevel;
    public float BaseSpeed => baseSpeed;
    public float BaseCritRate => baseCritRate;
    public float BaseCritDamage => baseCritDamage;
    public float MaxRage => maxRage;
    public HeroSkillConfig HeroSkillConfig => HeroSkill;

    public static HeroStats Create(
        string id = "hero_default", 
        string name = "Hero Name", 
        float hp = 1000f, 
        float atk = 100f, 
        float def = 50f, 
        float speed = 100f, 
        float critRate = 5f, 
        float critDamage = 150f, 
        float maxRage = 100f, 
        HeroSkillConfig skillConfig = null,
        Sprite avatarImage = null,
        Sprite fullBodyImage = null,
        HeroRarity rarity = HeroRarity.SSR)
    {
        var stats = ScriptableObject.CreateInstance<HeroStats>();
        stats.heroId = id;
        stats.heroName = name;
        stats.rarity = rarity;
        stats.avatarImage = avatarImage;
        stats.fullBodyImage = fullBodyImage;
        stats.baseHp = hp;
        stats.baseAtk = atk;
        stats.baseDef = def;
        stats.baseSpeed = speed;
        stats.baseCritRate = critRate;
        stats.baseCritDamage = critDamage;
        stats.maxRage = maxRage;
        stats.HeroSkill = skillConfig;
        return stats;
    }

    // ── Validation Trong Unity Editor ─────────────────────────────────────────
    private void OnValidate()
    {
        if (baseHp < 1f) baseHp = 1f;
        if (baseAtk < 0f) baseAtk = 0f;
        if (baseDef < 0f) baseDef = 0f;
        if (baseSpeed < 1f) baseSpeed = 1f;
        if (baseCritRate < 0f) baseCritRate = 0f;
        if (baseCritDamage < 100f) baseCritDamage = 100f;
        if (maxRage < 1f) maxRage = 100f;
    }
}
