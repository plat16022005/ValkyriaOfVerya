using UnityEngine;

/// <summary>
/// [Service] Xử lý tính toán tổng hợp chỉ số thời gian thực từ cấu hình tĩnh (<see cref="HeroStats"/>) và dữ liệu cấp độ người chơi (<see cref="UserHeroData"/>).
/// </summary>
public static class HeroStatService
{
    /// <summary>
    /// Tạo đối tượng <see cref="HeroRuntimeStats"/> từ HeroStats và UserHeroData.
    /// </summary>
    public static HeroRuntimeStats CreateRuntimeStats(HeroStats baseConfig, UserHeroData userData = null)
    {
        if (baseConfig == null)
        {
            Debug.LogError("[HeroStatService] baseConfig (HeroStats) không được để null!");
            return new HeroRuntimeStats(100f, 10f, 5f, 100f, 5f, 150f, 100f);
        }

        int level = userData != null ? Mathf.Max(1, userData.Level) : 1;
        int levelOffset = level - 1;
        int quality = userData != null ? HeroQualityConfig.ClampQuality(userData.Quality) : 0;
        float qualityMultiplier = HeroQualityConfig.GetStatMultiplier(quality);
        int star = userData != null ? HeroStarConfig.ClampStar(userData.Star) : HeroStarConfig.MIN_STAR;
        var starTier = HeroStarConfig.GetTier(star);
        float growthMultiplier = starTier.GrowthMultiplier;

        // Tăng Sao nâng hệ số tăng trưởng theo cấp (GrowthMultiplier) + chỉ số đặc biệt (Speed, Crit);
        // Tăng Phẩm nhân % trực tiếp lên bộ chỉ số nền theo cấp (HP, ATK, DEF).
        float finalMaxHp = (baseConfig.BaseHp + (levelOffset * baseConfig.HpGrowthPerLevel * growthMultiplier)) * qualityMultiplier;
        float finalAtk   = (baseConfig.BaseAtk + (levelOffset * baseConfig.AtkGrowthPerLevel * growthMultiplier)) * qualityMultiplier;
        float finalDef   = (baseConfig.BaseDef + (levelOffset * baseConfig.DefGrowthPerLevel * growthMultiplier)) * qualityMultiplier;
        float finalSpeed = baseConfig.BaseSpeed + starTier.BonusSpeed;
        float finalCritRate = baseConfig.BaseCritRate + starTier.BonusCritRate;
        float finalCritDamage = baseConfig.BaseCritDamage + starTier.BonusCritDamage;
        float maxRage = baseConfig.MaxRage;
        float dodgeRate = baseConfig.BaseDodgeRate;
        float parryRate = baseConfig.BaseParryRate;

        return new HeroRuntimeStats(
            maxHp: finalMaxHp,
            atk: finalAtk,
            def: finalDef,
            speed: finalSpeed,
            critRate: finalCritRate,
            critDamage: finalCritDamage,
            maxRage: maxRage,
            dodgeRate: dodgeRate,
            parryRate: parryRate
        );
    }
}
