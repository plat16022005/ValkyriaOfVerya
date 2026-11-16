using System;
using System.Collections.Generic;
using Firebase.Firestore;

/// <summary>
/// [Model / DTO] Cấu hình thông số gốc của một Tướng được lưu trữ và đồng bộ từ Cloud Firestore.
/// </summary>
[FirestoreData]
[Serializable]
public class HeroConfigData
{
    [FirestoreProperty] public string HeroId { get; set; } = "";
    [FirestoreProperty] public string HeroName { get; set; } = "";
    [FirestoreProperty] public HeroRarity Rarity { get; set; } = HeroRarity.SSR;
    [FirestoreProperty] public HeroRole Role { get; set; } = HeroRole.Warrior;

    // ── Chỉ Số Gốc (Level 1) ─────────────────────────────────────────────────
    [FirestoreProperty] public float BaseHp { get; set; } = 1000f;
    [FirestoreProperty] public float HpGrowthPerLevel { get; set; } = 100f;
    [FirestoreProperty] public float BaseAtk { get; set; } = 100f;
    [FirestoreProperty] public float AtkGrowthPerLevel { get; set; } = 10f;
    [FirestoreProperty] public float BaseDef { get; set; } = 50f;
    [FirestoreProperty] public float DefGrowthPerLevel { get; set; } = 5f;
    [FirestoreProperty] public float BaseSpeed { get; set; } = 100f;

    // ── Bạo Kích & Nộ Khí ────────────────────────────────────────────────────
    [FirestoreProperty] public float BaseCritRate { get; set; } = 5f;
    [FirestoreProperty] public float BaseCritDamage { get; set; } = 150f;
    [FirestoreProperty] public float MaxRage { get; set; } = 100f;

    // ── Đỡ Đòn & Tránh Né ─────────────────────────────────────────────────────
    [FirestoreProperty] public float BaseDodgeRate { get; set; } = 5f;
    [FirestoreProperty] public float BaseParryRate { get; set; } = 5f;

    public HeroConfigData() { }

    /// <summary>
    /// Tạo HeroConfigData từ ScriptableObject <see cref="HeroStats"/>.
    /// </summary>
    public static HeroConfigData FromHeroStats(HeroStats stats)
    {
        if (stats == null) return null;
        return new HeroConfigData
        {
            HeroId            = stats.HeroId,
            HeroName          = stats.HeroName,
            Rarity            = stats.Rarity,
            Role              = stats.Role,
            BaseHp            = stats.BaseHp,
            HpGrowthPerLevel  = stats.HpGrowthPerLevel,
            BaseAtk           = stats.BaseAtk,
            AtkGrowthPerLevel = stats.AtkGrowthPerLevel,
            BaseDef           = stats.BaseDef,
            DefGrowthPerLevel = stats.DefGrowthPerLevel,
            BaseSpeed         = stats.BaseSpeed,
            BaseCritRate      = stats.BaseCritRate,
            BaseCritDamage    = stats.BaseCritDamage,
            MaxRage           = stats.MaxRage,
            BaseDodgeRate     = stats.BaseDodgeRate,
            BaseParryRate     = stats.BaseParryRate
        };
    }

    /// <summary>
    /// Chuyển đổi Firestore DocumentSnapshot thành HeroConfigData (an toàn với kiểu số long/double/float).
    /// </summary>
    public static HeroConfigData FromSnapshot(DocumentSnapshot snap)
    {
        if (snap == null || !snap.Exists) return null;
        var data = snap.ToDictionary();
        var config = new HeroConfigData
        {
            HeroId = snap.Id
        };

        if (data.TryGetValue("HeroId", out object hId) && hId != null)
            config.HeroId = hId.ToString();

        if (data.TryGetValue("HeroName", out object hName) && hName != null)
            config.HeroName = hName.ToString();

        if (data.TryGetValue("Rarity", out object rar) && rar != null)
        {
            if (Enum.TryParse<HeroRarity>(rar.ToString(), true, out var parsedRarity))
                config.Rarity = parsedRarity;
            else
                config.Rarity = (HeroRarity)(int)ParseFloat(rar, 2f);
        }

        if (data.TryGetValue("Role", out object roleObj) && roleObj != null)
        {
            if (Enum.TryParse<HeroRole>(roleObj.ToString(), true, out var parsedRole))
                config.Role = parsedRole;
            else
                config.Role = (HeroRole)(int)ParseFloat(roleObj, 0f);
        }

        if (data.TryGetValue("BaseHp", out object hp)) config.BaseHp = ParseFloat(hp, 1000f);
        if (data.TryGetValue("HpGrowthPerLevel", out object hpg)) config.HpGrowthPerLevel = ParseFloat(hpg, 100f);
        if (data.TryGetValue("BaseAtk", out object atk)) config.BaseAtk = ParseFloat(atk, 100f);
        if (data.TryGetValue("AtkGrowthPerLevel", out object atkg)) config.AtkGrowthPerLevel = ParseFloat(atkg, 10f);
        if (data.TryGetValue("BaseDef", out object def)) config.BaseDef = ParseFloat(def, 50f);
        if (data.TryGetValue("DefGrowthPerLevel", out object defg)) config.DefGrowthPerLevel = ParseFloat(defg, 5f);
        if (data.TryGetValue("BaseSpeed", out object spd)) config.BaseSpeed = ParseFloat(spd, 100f);
        if (data.TryGetValue("BaseCritRate", out object cr)) config.BaseCritRate = ParseFloat(cr, 5f);
        if (data.TryGetValue("BaseCritDamage", out object cd)) config.BaseCritDamage = ParseFloat(cd, 150f);
        if (data.TryGetValue("MaxRage", out object mr)) config.MaxRage = ParseFloat(mr, 100f);
        if (data.TryGetValue("BaseDodgeRate", out object dr)) config.BaseDodgeRate = ParseFloat(dr, 5f);
        if (data.TryGetValue("BaseParryRate", out object pr)) config.BaseParryRate = ParseFloat(pr, 5f);

        return config;
    }

    /// <summary>
    /// Chuyển đổi đối tượng thành Dictionary để ghi lên Firestore.
    /// </summary>
    public Dictionary<string, object> ToFirestoreDictionary()
    {
        return new Dictionary<string, object>
        {
            { "HeroId", HeroId },
            { "HeroName", HeroName },
            { "Rarity", Rarity.ToString() },
            { "Role", Role.ToString() },
            { "BaseHp", BaseHp },
            { "HpGrowthPerLevel", HpGrowthPerLevel },
            { "BaseAtk", BaseAtk },
            { "AtkGrowthPerLevel", AtkGrowthPerLevel },
            { "BaseDef", BaseDef },
            { "DefGrowthPerLevel", DefGrowthPerLevel },
            { "BaseSpeed", BaseSpeed },
            { "BaseCritRate", BaseCritRate },
            { "BaseCritDamage", BaseCritDamage },
            { "MaxRage", MaxRage },
            { "BaseDodgeRate", BaseDodgeRate },
            { "BaseParryRate", BaseParryRate }
        };
    }

    private static float ParseFloat(object obj, float fallback = 0f)
    {
        if (obj == null) return fallback;
        if (obj is float f) return f;
        if (obj is double d) return (float)d;
        if (obj is long l) return (float)l;
        if (obj is int i) return (float)i;
        if (float.TryParse(obj.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out float parsed))
            return parsed;
        return fallback;
    }
}
