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

    [Tooltip("Vai trò / Chức nghiệp chiến thuật của Tướng (Đấu Sĩ, Đỡ Đòn, Sát Thủ, Pháp Sư, Xạ Thủ, Hỗ Trợ)")]
    [SerializeField] private HeroRole role = HeroRole.Warrior;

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

    [Header("── Đỡ Đòn & Tránh Né ────────────────────")]
    [Tooltip("Tỷ lệ né đòn cơ bản (tính theo %, VD: 5 = 5%). Né giúp miễn toàn bộ sát thương.")]
    [Range(0f, 100f)]
    [SerializeField] private float baseDodgeRate = 5f;

    [Tooltip("Tỷ lệ đỡ đòn cơ bản (tính theo %, VD: 5 = 5%). Đỡ giúp giảm 50% sát thương và phản kích 50% đòn đánh thường.")]
    [Range(0f, 100f)]
    [SerializeField] private float baseParryRate = 5f;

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
    public HeroRole Role => role;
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
    public float BaseDodgeRate => baseDodgeRate;
    public float BaseParryRate => baseParryRate;
    public HeroSkillConfig HeroSkillConfig => HeroSkill;

    /// <summary>
    /// Gán hoặc cập nhật instance HeroSkillConfig runtime (đã đồng bộ từ Firestore) cho HeroStats này.
    /// </summary>
    public void SetSkillConfig(HeroSkillConfig skillConfig)
    {
        if (skillConfig != null)
        {
            this.HeroSkill = skillConfig;
        }
    }

    /// <summary>
    /// Sao chép (Clone) instance HeroStats này thành một ScriptableObject runtime độc lập.
    /// Giúp việc áp dụng chỉ số từ Firebase không làm ghi đè trực tiếp lên Asset file trong Editor.
    /// </summary>
    public HeroStats Clone()
    {
        var clone = ScriptableObject.CreateInstance<HeroStats>();
        clone.heroId = this.heroId;
        clone.heroName = this.heroName;
        clone.avatarImage = this.avatarImage;
        clone.fullBodyImage = this.fullBodyImage;
        clone.rarity = this.rarity;
        clone.role = this.role;
        clone.baseHp = this.baseHp;
        clone.hpGrowthPerLevel = this.hpGrowthPerLevel;
        clone.baseAtk = this.baseAtk;
        clone.atkGrowthPerLevel = this.atkGrowthPerLevel;
        clone.baseDef = this.baseDef;
        clone.defGrowthPerLevel = this.defGrowthPerLevel;
        clone.baseSpeed = this.baseSpeed;
        clone.baseCritRate = this.baseCritRate;
        clone.baseCritDamage = this.baseCritDamage;
        clone.maxRage = this.maxRage;
        clone.baseDodgeRate = this.baseDodgeRate;
        clone.baseParryRate = this.baseParryRate;
        clone.HeroSkill = this.HeroSkill;
        return clone;
    }

    /// <summary>
    /// Ghi đè/cập nhật các thông số nhân vật từ dữ liệu Firebase (<see cref="HeroConfigData"/>).
    /// </summary>
    public void ApplyRemoteStats(HeroConfigData remote)
    {
        if (remote == null) return;
        if (!string.IsNullOrEmpty(remote.HeroName)) this.heroName = remote.HeroName;
        this.rarity = remote.Rarity;
        this.role = remote.Role;
        this.baseHp = remote.BaseHp;
        this.hpGrowthPerLevel = remote.HpGrowthPerLevel;
        this.baseAtk = remote.BaseAtk;
        this.atkGrowthPerLevel = remote.AtkGrowthPerLevel;
        this.baseDef = remote.BaseDef;
        this.defGrowthPerLevel = remote.DefGrowthPerLevel;
        this.baseSpeed = remote.BaseSpeed;
        this.baseCritRate = remote.BaseCritRate;
        this.baseCritDamage = remote.BaseCritDamage;
        this.maxRage = remote.MaxRage;
        this.baseDodgeRate = remote.BaseDodgeRate;
        this.baseParryRate = remote.BaseParryRate;
    }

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
        HeroRarity rarity = HeroRarity.SSR,
        HeroRole role = HeroRole.Warrior,
        float hpGrowth = 100f,
        float atkGrowth = 10f,
        float defGrowth = 5f,
        float dodgeRate = 5f,
        float parryRate = 5f)
    {
        var stats = ScriptableObject.CreateInstance<HeroStats>();
        stats.heroId = id;
        stats.heroName = name;
        stats.rarity = rarity;
        stats.role = role;
        stats.avatarImage = avatarImage;
        stats.fullBodyImage = fullBodyImage;
        stats.baseHp = hp;
        stats.hpGrowthPerLevel = hpGrowth;
        stats.baseAtk = atk;
        stats.atkGrowthPerLevel = atkGrowth;
        stats.baseDef = def;
        stats.defGrowthPerLevel = defGrowth;
        stats.baseSpeed = speed;
        stats.baseCritRate = critRate;
        stats.baseCritDamage = critDamage;
        stats.maxRage = maxRage;
        stats.baseDodgeRate = dodgeRate;
        stats.baseParryRate = parryRate;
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
        if (baseDodgeRate < 0f) baseDodgeRate = 0f;
        if (baseParryRate < 0f) baseParryRate = 0f;
    }
}
