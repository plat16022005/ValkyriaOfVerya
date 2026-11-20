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

    /// <summary>
    /// Sao chép (Clone) instance HeroSkillConfig này thành một ScriptableObject runtime độc lập.
    /// Giữ nguyên toàn bộ Sprite Icon, Prefab VFX và AnimationCurve cục bộ nhưng không làm ghi đè
    /// lên file Asset trong Editor khi áp dụng thông số kỹ năng từ Cloud Firestore.
    /// </summary>
    public HeroSkillConfig Clone()
    {
        var clone = CreateInstance<HeroSkillConfig>();
        clone.name = this.name;
        clone.heroId = this.heroId;
        clone.normalAttack = this.normalAttack != null ? this.normalAttack.Clone() : new SkillConfigEntry();
        clone.activeSkill = this.activeSkill != null ? this.activeSkill.Clone() : new SkillConfigEntry();
        clone.ultimateSkill = this.ultimateSkill != null ? this.ultimateSkill.Clone() : new SkillConfigEntry();
        clone.passiveSkill = this.passiveSkill != null ? this.passiveSkill.Clone() : new PassiveConfigEntry();
        return clone;
    }

    /// <summary>
    /// Ghi đè/cập nhật các thông tin và thông số kỹ năng từ dữ liệu Cloud Firestore (<see cref="HeroSkillConfigData"/>),
    /// đồng thời bảo toàn các tài nguyên Unity cục bộ (Sprite icon, Area VFX Prefab, Dash Phases).
    /// </summary>
    public void ApplyRemoteConfig(HeroSkillConfigData remote)
    {
        if (remote == null) return;

        if (!string.IsNullOrEmpty(remote.HeroId))
        {
            this.heroId = remote.HeroId;
        }

        if (this.normalAttack == null) this.normalAttack = new SkillConfigEntry();
        this.normalAttack.ApplyRemoteEntry(remote.NormalAttack);

        if (this.activeSkill == null) this.activeSkill = new SkillConfigEntry();
        this.activeSkill.ApplyRemoteEntry(remote.ActiveSkill);

        if (this.ultimateSkill == null) this.ultimateSkill = new SkillConfigEntry();
        this.ultimateSkill.ApplyRemoteEntry(remote.UltimateSkill);

        if (this.passiveSkill == null) this.passiveSkill = new PassiveConfigEntry();
        this.passiveSkill.ApplyRemoteEntry(remote.PassiveSkill);
    }

    /// <summary>
    /// Tạo mới một HeroSkillConfig runtime từ dữ liệu Cloud Firestore (khi chưa có file ScriptableObject cục bộ).
    /// </summary>
    public static HeroSkillConfig CreateFromRemote(HeroSkillConfigData remote)
    {
        var instance = CreateInstance<HeroSkillConfig>();
        if (remote != null)
        {
            instance.name = !string.IsNullOrEmpty(remote.HeroId) ? $"{remote.HeroId}_SkillRuntime" : "HeroSkillRuntime";
            instance.ApplyRemoteConfig(remote);
        }
        return instance;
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

    // ── HIỆU ỨNG VÙNG / Ô LƯỚI (AREA VFX) ───────────────────────────────────
    [Header("── Hiệu Ứng Vùng / Ô Lưới (Area VFX) ────────────────")]
    [Tooltip("Prefab hiệu ứng vùng/ô lưới cho thức đánh này (Để trống nếu không dùng)")]
    public GameObject areaVfxPrefab;

    [Tooltip("BẬT: Sinh VFX tại từng ô bị tác động.\nTẮT: Sinh 1 VFX chung tại tâm giữa các ô tác động.")]
    public bool spawnPerTile = false;

    [Tooltip("Cao độ sàn Y-offset của hiệu ứng (mặc định 0.05m trên mặt sàn)")]
    public float vfxHeightOffset = 0.05f;

    [Tooltip("Góc xoay bù trừ Euler (VD: (0, 90, 0) nếu muốn quay ngang/dọc, (90, 0, 0) nếu muốn dựng đứng)")]
    public Vector3 vfxRotationOffset = Vector3.zero;

    [Tooltip("Tự động hủy GameObject sau số giây (đặt <= 0 nếu prefab đã tự hủy qua particle/script)")]
    public float vfxAutoDestroyDuration = 2.0f;

    public SkillHitEntry() { }

    public SkillHitEntry(string name, TargetScope scope, float mult, float crit = 0f)
    {
        hitName = name;
        targetScope = scope;
        damageMultiplier = mult;
        bonusCritRate = crit;
    }

    public SkillHitEntry(string name, TargetScope scope, float mult, GameObject areaVfx, bool perTile = false, float crit = 0f)
    {
        hitName = name;
        targetScope = scope;
        damageMultiplier = mult;
        areaVfxPrefab = areaVfx;
        spawnPerTile = perTile;
        bonusCritRate = crit;
    }

    public SkillHitEntry Clone()
    {
        return new SkillHitEntry
        {
            hitName = this.hitName,
            targetScope = this.targetScope,
            damageMultiplier = this.damageMultiplier,
            bonusCritRate = this.bonusCritRate,
            areaVfxPrefab = this.areaVfxPrefab,
            spawnPerTile = this.spawnPerTile,
            vfxHeightOffset = this.vfxHeightOffset,
            vfxRotationOffset = this.vfxRotationOffset,
            vfxAutoDestroyDuration = this.vfxAutoDestroyDuration
        };
    }

    public void ApplyRemoteHit(SkillHitEntryData remote)
    {
        if (remote == null) return;
        if (!string.IsNullOrEmpty(remote.HitName)) this.hitName = remote.HitName;
        if (Enum.IsDefined(typeof(TargetScope), remote.TargetScope))
        {
            this.targetScope = (TargetScope)remote.TargetScope;
        }
        this.damageMultiplier = remote.DamageMultiplier;
        this.bonusCritRate = remote.BonusCritRate;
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

    [Tooltip("Phân loại kỹ năng hiển thị trên UI (VD: Đòn Đánh Thường, Chiến Kỹ, Tuyệt Kỹ)")]
    public string skillType = "";

    [Tooltip("Mô tả chi tiết hiệu ứng và sát thương của kỹ năng")]
    [TextArea(2, 4)]
    public string description = "Mô tả chiêu thức...";

    [Tooltip("Hình ảnh Icon chiêu thức hiển thị trên nút bấm kỹ năng (UI)")]
    public Sprite icon;

    [Tooltip("Tên Trigger hoạt ảnh trong Animator (VD: Attack, Skill, Ultimate)")]
    public string animationTrigger = "Attack";

    [Tooltip("Kiểu di chuyển của nhân vật khi thi triển kỹ năng:\n" +
             "- AutoByTargetScope: Tự động dựa theo TargetScope của chiêu\n" +
             "- StayInPlace: Đứng tại chỗ tấn công (Pháp sư, Cung thủ, Buff, Hồi máu)\n" +
             "- InFrontOfTarget: Di chuyển đến trước mặt kẻ địch mục tiêu rồi tấn công\n" +
             "- InFrontOfEnemyRow: Di chuyển đến trước hàng ngang của địch rồi tấn công\n" +
             "- InFrontOfEnemyColumn: Di chuyển đến trước cột dọc của địch rồi tấn công\n" +
             "- InFrontOfEnemyFormation: Di chuyển đến trước toàn bộ đội hình địch rồi tấn công")]
    public SkillMovementType movementType = SkillMovementType.AutoByTargetScope;

    [Tooltip("Khoảng cách đứng cách mục tiêu sau khi MoveUp (đơn vị: mét).\n" +
             "- Để 0 (mặc định): Tự động dùng khoảng cách mặc định của nhân vật (meleeOffset trên HeroCombatAnimationView).\n" +
             "- Nếu > 0: Tự do tùy chỉnh khoảng cách riêng cho kỹ năng này (VD: 1.0m áp sát, 1.8m vũ khí dài, 2.5m tầm trung).")]
    public float moveUpDistanceOffset = 0f;

    // ── 2. CÁC THỨC ĐÁNH TRONG CHIÊU (MULTI-STRIKE / COMBO) ──────────────────
    [Header("── 2. Các Thức Đánh (Combo Strikes) ───────────────")]
    [Tooltip("Danh sách các thức đánh trong combo chiêu.\nMỗi thức có thể có TargetScope (Ngang/Dọc/AoE) và % ATK riêng biệt!")]
    public List<SkillHitEntry> hits = new List<SkillHitEntry>
    {
        new SkillHitEntry("Thức 1", TargetScope.SingleEnemy, 1.0f)
    };

    [Tooltip("BẬT: Cho phép tự do chọn mục tiêu ở bất kỳ hàng nào (bỏ qua quy tắc cản hàng trước, VD: Cung thủ, Bắn tỉa...)\nTẮT: Tuân thủ quy tắc chọn từng hàng từ trước ra sau (Front-to-Back).")]
    public bool allowFreeTargeting = false;

    [Tooltip("Hệ số hồi máu theo % ATK (Dành riêng cho Tướng Hỗ Trợ/Healer, để 0 nếu là tướng gây Dame)")]
    [Range(0f, 5f)]
    public float healMultiplier = 0f;

    [Tooltip("Sát thương Chí Mạng cộng thêm chung cho chiêu (Tính theo %, VD: 50 = +50% Crit Dmg)")]
    public float bonusCritDamage = 0f;

    // ── 2b. LƯỚT ĐÂM XUYÊN TRONG KHI TUNG CHIÊU (IN-ACTION DISPLACEMENT) ──────
    [Header("── 2b. Lướt Đâm Xuyên Trong Khi Tung Chiêu (In-Action Dash) ──")]
    [Tooltip("Bật tính năng lướt / đâm xuyên dịch chuyển trong lúc animation đang phát (VD: lướt xuyên mục tiêu từ trước ra sau, xuyên cột đội hình...)")]
    public bool enableInActionDash = false;

    [Tooltip("Danh sách các pha lướt đâm xuyên trong chiêu thức")]
    public List<SkillDashPhase> dashPhases = new List<SkillDashPhase>();

    /// <summary>Kỹ năng này có cấu hình lướt đâm xuyên hợp lệ hay không.</summary>
    public bool HasInActionDash => enableInActionDash && dashPhases != null && dashPhases.Count > 0;

    // ── 2c. HIỆU ỨNG VÙNG / Ô LƯỚI MẶC ĐỊNH (AREA VFX FALLBACK) ──────────────
    [Header("── 2c. Hiệu Ứng Vùng / Ô Lưới Mặc Định (Area VFX Fallback) ──")]
    [Tooltip("Prefab hiệu ứng vùng dùng chung cho toàn bộ kỹ năng nếu thức đánh không gán riêng")]
    public GameObject defaultAreaVfxPrefab;

    [Tooltip("BẬT: Sinh VFX tại từng ô bị tác động.\nTẮT: Sinh 1 VFX chung tại tâm giữa các ô tác động.")]
    public bool defaultSpawnPerTile = false;

    [Tooltip("Cao độ sàn Y-offset của hiệu ứng mặc định (mặc định 0.05m trên mặt sàn)")]
    public float defaultVfxHeightOffset = 0.05f;

    [Tooltip("Góc xoay bù trừ Euler mặc định (VD: (0, 90, 0) nếu muốn quay ngang/dọc, (90, 0, 0) nếu muốn dựng đứng)")]
    public Vector3 defaultVfxRotationOffset = Vector3.zero;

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

    [Tooltip("Lượng nộ mà đối thủ nhận được khi bị chiêu này đánh trúng (mặc định 15, tối đa 1 lần mỗi mục tiêu trong toàn bộ combo). Để 0 nếu chiêu không sạc nộ cho đối thủ.")]
    [Range(0f, 50f)]
    public float rageGivenToTarget = 15f;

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

    public SkillConfigEntry Clone()
    {
        var clone = new SkillConfigEntry
        {
            skillId = this.skillId,
            skillName = this.skillName,
            skillType = this.skillType,
            description = this.description,
            icon = this.icon,
            animationTrigger = this.animationTrigger,
            movementType = this.movementType,
            moveUpDistanceOffset = this.moveUpDistanceOffset,
            allowFreeTargeting = this.allowFreeTargeting,
            healMultiplier = this.healMultiplier,
            bonusCritDamage = this.bonusCritDamage,
            enableInActionDash = this.enableInActionDash,
            dashPhases = this.dashPhases != null ? new List<SkillDashPhase>(this.dashPhases) : new List<SkillDashPhase>(),
            defaultAreaVfxPrefab = this.defaultAreaVfxPrefab,
            defaultSpawnPerTile = this.defaultSpawnPerTile,
            defaultVfxHeightOffset = this.defaultVfxHeightOffset,
            defaultVfxRotationOffset = this.defaultVfxRotationOffset,
            skillPointDelta = this.skillPointDelta,
            rageGain = this.rageGain,
            rageCost = this.rageCost,
            rageGivenToTarget = this.rageGivenToTarget,
            hits = new List<SkillHitEntry>()
        };

        if (this.hits != null)
        {
            for (int i = 0; i < this.hits.Count; i++)
            {
                if (this.hits[i] != null)
                {
                    clone.hits.Add(this.hits[i].Clone());
                }
            }
        }

        return clone;
    }

    public void ApplyRemoteEntry(SkillEntryData remote)
    {
        if (remote == null) return;

        if (!string.IsNullOrEmpty(remote.SkillId)) this.skillId = remote.SkillId;
        if (!string.IsNullOrEmpty(remote.SkillName)) this.skillName = remote.SkillName;
        if (!string.IsNullOrEmpty(remote.SkillType)) this.skillType = remote.SkillType;
        if (!string.IsNullOrEmpty(remote.Description)) this.description = remote.Description;

        // Chỉ ghi đè thông số chiến đấu nếu trên Firestore có cấu hình chi tiết (Hits.Count > 0)
        // Nếu document là "HeroConfigs/{heroId}/Profile/info" chỉ chứa { name, type, desc }, giữ nguyên thông số chiến đấu từ ScriptableObject!
        if (remote.Hits != null && remote.Hits.Count > 0)
        {
            if (!string.IsNullOrEmpty(remote.AnimationTrigger)) this.animationTrigger = remote.AnimationTrigger;

            if (Enum.IsDefined(typeof(SkillMovementType), remote.MovementType))
            {
                this.movementType = (SkillMovementType)remote.MovementType;
            }

            this.moveUpDistanceOffset = remote.MoveUpDistanceOffset;
            this.allowFreeTargeting = remote.AllowFreeTargeting;
            this.healMultiplier = remote.HealMultiplier;
            this.bonusCritDamage = remote.BonusCritDamage;
            this.skillPointDelta = remote.SkillPointDelta;
            this.rageGain = remote.RageGain;
            this.rageCost = remote.RageCost;
            this.rageGivenToTarget = remote.RageGivenToTarget;

            if (this.hits == null) this.hits = new List<SkillHitEntry>();

            var mergedHits = new List<SkillHitEntry>(remote.Hits.Count);
            for (int i = 0; i < remote.Hits.Count; i++)
            {
                var remoteHit = remote.Hits[i];
                if (remoteHit == null) continue;

                SkillHitEntry hitEntry = (i < this.hits.Count && this.hits[i] != null)
                    ? this.hits[i].Clone()
                    : new SkillHitEntry();

                hitEntry.ApplyRemoteHit(remoteHit);
                mergedHits.Add(hitEntry);
            }

            this.hits = mergedHits;
        }
    }
}

[Serializable]
public class PassiveConfigEntry
{
    public string passiveId = "passive_default";
    public string passiveName = "Tên Nội Tại";
    public string skillType = "Nội Tại";
    [TextArea(2, 4)]
    public string description = "Mô tả nội tại...";
    public Sprite icon;

    public PassiveConfigEntry Clone()
    {
        return new PassiveConfigEntry
        {
            passiveId = this.passiveId,
            passiveName = this.passiveName,
            skillType = this.skillType,
            description = this.description,
            icon = this.icon
        };
    }

    public void ApplyRemoteEntry(PassiveEntryData remote)
    {
        if (remote == null) return;
        if (!string.IsNullOrEmpty(remote.PassiveId)) this.passiveId = remote.PassiveId;
        if (!string.IsNullOrEmpty(remote.PassiveName)) this.passiveName = remote.PassiveName;
        if (!string.IsNullOrEmpty(remote.SkillType)) this.skillType = remote.SkillType;
        if (!string.IsNullOrEmpty(remote.Description)) this.description = remote.Description;
    }
}

/// <summary>
/// [Enum] Kiểu di chuyển / vị trí xuất chiêu của nhân vật trong trận chiến:
/// <para>
/// - AutoByTargetScope: Tự động tính toán theo phạm vi chiêu thức (TargetScope)
/// - StayInPlace: Đứng tại chỗ tấn công (Pháp sư, cung thủ, buff/heal)
/// - InFrontOfTarget: Di chuyển lên trước mặt kẻ địch rồi tấn công
/// - InFrontOfEnemyRow: Đứng trước hàng ngang của địch rồi tấn công
/// - InFrontOfEnemyColumn: Đứng trước cột dọc của địch rồi tấn công
/// - InFrontOfEnemyFormation: Đứng trước toàn bộ đội hình địch rồi tấn công
/// </para>
/// </summary>
public enum SkillMovementType
{
    [InspectorName("Tự Động Theo Phạm Vi (Auto)")]
    AutoByTargetScope = 0,

    [InspectorName("Đứng Tại Chỗ Tấn Công (Stay In Place)")]
    StayInPlace = 1,

    [InspectorName("Đứng Trước Mặt Kẻ Địch (In Front of Target)")]
    InFrontOfTarget = 2,

    [InspectorName("Đứng Trước Hàng Ngang Của Địch (In Front of Enemy Row)")]
    InFrontOfEnemyRow = 3,

    [InspectorName("Đứng Trước Cột Dọc Của Địch (In Front of Enemy Column)")]
    InFrontOfEnemyColumn = 4,

    [InspectorName("Đứng Trước Toàn Bộ Đội Hình Địch (In Front of Enemy Formation)")]
    InFrontOfEnemyFormation = 5
}

public enum TargetScope
{
    // ── Nhóm Tấn Công Kẻ Địch ──────────────────────────────────
    SingleEnemy = 0,        // 1 kẻ địch được chọn (Đánh đơn)
    EnemyRow = 1,           // Cùng HÀNG NGANG với mục tiêu (Row 0, 1, hoặc 2)
    EnemyColumn = 2,        // Cùng HÀNG DỌC / CỘT với mục tiêu (Col 0, 1, hoặc 2 - Xuyên 3 hàng)
    FrontRowEnemies = 3,    // Toàn bộ kẻ địch ở Hàng Trước (Row 0)
    MidRowEnemies = 4,      // Toàn bộ kẻ địch ở Hàng Giữa (Row 1)
    BackRowEnemies = 5,     // Toàn bộ kẻ địch ở Hàng Sau (Row 2 - Sát thủ móc lốp)
    AdjacentEnemies = 6,    // Mục tiêu chính + các kẻ địch lân cận cùng hàng
    CrossEnemies = 7,       // Hình CHỮ THẬP (Mục tiêu chính + Trên, Dưới, Trái, Phải)
    AllEnemies = 8,         // Toàn bộ kẻ địch trên sân (AoE cả lưới 3x3)
    LowestHpEnemy = 9,      // Kẻ địch thấp máu nhất
    RandomEnemy = 10,       // Kẻ địch ngẫu nhiên

    // ── Nhóm Hỗ Trợ / Hồi Máu Đồng Đội ─────────────────────────
    Self = 11,              // Bản thân người dùng
    SingleAlly = 12,        // 1 đồng đội được chọn
    LowestHpAlly = 13,      // Đồng đội có % HP thấp nhất hiện tại
    AllAllies = 14,         // Toàn bộ đồng đội trên sân

    // ── Phạm Vi Đặc Biệt Mở Rộng ───────────────────────────────
    DiagonalEnemies = 15    // Đường CHÉO xuyên qua mục tiêu (Chéo chính ↘ hoặc chéo phụ ↗)
}

/// <summary>
/// [Enum] Kiểu quỹ đạo lướt đâm xuyên của nhân vật trong lúc animation đang phát:
/// <para>
/// - PierceTarget: Đâm xuyên qua mục tiêu (từ trước mặt lướt xuyên ra sau lưng mục tiêu)
/// - PierceColumn: Đâm xuyên suốt cột dọc đội hình địch (từ đầu cột đến sau hàng cuối cùng)
/// - PierceRow: Đâm xuyên suốt hàng ngang đội hình địch (từ đầu hàng đến cuối hàng)
/// - PierceFormation: Đâm xuyên toàn bộ đội hình địch (từ trước tiền tuyến đến sau hậu phương)
/// - DashForwardDistance: Lướt thẳng về phía trước theo cự ly cố định (mét)
/// - CustomOffset: Dịch chuyển theo khoảng lệch tọa độ tùy biến
/// </para>
/// </summary>
public enum SkillDashTrajectoryType
{
    [InspectorName("Đâm Xuyên Qua Mục Tiêu (Pierce Target)")]
    PierceTarget = 0,

    [InspectorName("Đâm Xuyên Cột Dọc Địch (Pierce Column)")]
    PierceColumn = 1,

    [InspectorName("Đâm Xuyên Hàng Ngang Địch (Pierce Row)")]
    PierceRow = 2,

    [InspectorName("Đâm Xuyên Toàn Bộ Đội Hình (Pierce Formation)")]
    PierceFormation = 3,

    [InspectorName("Lướt Thẳng Phía Trước Theo Cự Ly (Dash Forward Distance)")]
    DashForwardDistance = 4,

    [InspectorName("Khoảng Lệch Tùy Biến (Custom Offset)")]
    CustomOffset = 5
}

/// <summary>
/// [Enum] Cách xác định thời điểm bắt đầu và kết thúc lướt trong lúc phát clip:
/// <para>
/// - FrameIndex: Tính theo số Frame của Animation Clip (Frame A đến Frame B)
/// - NormalizedTime: Tính theo % tiến độ của Clip (0.0 đến 1.0)
/// - AnimationEvents: Kích hoạt trực tiếp qua sự kiện OnAnimDashStart / OnAnimDashEnd trên Timeline
/// </para>
/// </summary>
public enum SkillDashTimingMode
{
    [InspectorName("Theo Số Frame (Frame Index: Frame A -> Frame B)")]
    FrameIndex = 0,

    [InspectorName("Theo Tiến Độ Clip (Normalized Time: 0.0 -> 1.0)")]
    NormalizedTime = 1,

    [InspectorName("Theo Sự Kiện Timeline (Animation Events)")]
    AnimationEvents = 2
}

/// <summary>
/// [Enum] Hướng mặt nhân vật sau khi hoàn tất pha đâm xuyên qua đối thủ:
/// <para>
/// - KeepDashDirection: Giữ nguyên hướng lao tới (quay lưng ngầu với địch - phong cách Samurai/Iaijutsu)
/// - TurnToFaceTarget: Quay 180 độ đối diện lại mục tiêu sau khi xuyên qua
/// </para>
/// </summary>
public enum SkillDashFacing
{
    [InspectorName("Giữ Nguyên Hướng Lao (Quay Lưng Ngầu)")]
    KeepDashDirection = 0,

    [InspectorName("Quay Lại Đối Diện Mục Tiêu (Turn to Face Target)")]
    TurnToFaceTarget = 1
}

/// <summary>
/// [Data Model] Cấu hình một pha lướt đâm xuyên trong lúc thi triển kỹ năng (In-Action Dash Phase).
/// Hỗ trợ kiểm soát chính xác từ Frame A đến Frame B trên timeline của Animation Clip.
/// </summary>
[Serializable]
public class SkillDashPhase
{
    [Tooltip("Tên gợi nhớ của pha lướt (VD: Pha 1 - Đâm Xuyên Cột, Lướt Qua Lưng...)")]
    public string phaseName = "Pha 1 - Đâm Xuyên";

    [Tooltip("Kiểu quỹ đạo đâm xuyên")]
    public SkillDashTrajectoryType trajectoryType = SkillDashTrajectoryType.PierceTarget;

    [Tooltip("Cách xác định thời điểm lướt")]
    public SkillDashTimingMode timingMode = SkillDashTimingMode.FrameIndex;

    [Header("── Thời Điểm: Frame Index (Khi chọn FrameIndex) ──")]
    [Tooltip("Frame bắt đầu lướt đâm xuyên (Frame A, VD: Frame 12)")]
    public int startFrame = 12;

    [Tooltip("Frame kết thúc lướt đâm xuyên (Frame B, VD: Frame 26)")]
    public int endFrame = 26;

    [Tooltip("Tốc độ khung hình fps của animation clip (mặc định 30, nếu để 0 script sẽ tự lấy từ clip)")]
    public float frameRate = 30f;

    [Header("── Thời Điểm: Normalized Time (Khi chọn NormalizedTime) ──")]
    [Tooltip("Tiến độ clip bắt đầu lướt (0.0 = đầu clip, 1.0 = cuối clip)")]
    [Range(0f, 1f)] public float startNormalized = 0.2f;

    [Tooltip("Tiến độ clip kết thúc lướt (0.0 = đầu clip, 1.0 = cuối clip)")]
    [Range(0f, 1f)] public float endNormalized = 0.6f;

    [Header("── Khoảng Cách & Cự Ly (Mét) ──")]
    [Tooltip("Khoảng cách đứng sau lưng mục tiêu/đội hình sau khi đâm xuyên qua (mét)")]
    public float passThroughOffset = 1.3f;

    [Tooltip("Cự ly lướt tới nếu chọn kiểu DashForwardDistance (mét)")]
    public float forwardDistance = 3.5f;

    [Tooltip("Khoảng lệch tương đối nếu chọn kiểu CustomOffset (mét)")]
    public Vector3 customOffset = Vector3.zero;

    [Header("── Gia Tốc & Hướng Nhìn ──")]
    [Tooltip("Đường cong gia tốc lướt (mặc định EaseInOut giúp lướt nhanh dứt khoát)")]
    public AnimationCurve dashCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Tooltip("Hướng mặt nhân vật sau khi đâm xuyên qua")]
    public SkillDashFacing facingAfterDash = SkillDashFacing.KeepDashDirection;

    [Header("── Hiệu Ứng Bổ Trợ (VFX) ──")]
    [Tooltip("Bật chuỗi bóng mờ tàn ảnh (Ghost Trail) liên tục trong lúc lướt")]
    public bool enableGhostTrail = true;

    public SkillDashPhase() { }

    public SkillDashPhase(string name, SkillDashTrajectoryType trajectory, int startF, int endF, float offset = 1.3f)
    {
        phaseName = name;
        trajectoryType = trajectory;
        timingMode = SkillDashTimingMode.FrameIndex;
        startFrame = startF;
        endFrame = endF;
        passThroughOffset = offset;
    }
}