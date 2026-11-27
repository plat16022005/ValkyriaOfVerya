using UnityEngine;

/// <summary>
/// [Service] Xử lý tính toán tổng hợp chỉ số thời gian thực từ cấu hình tĩnh (<see cref="HeroStats"/>),
/// dữ liệu nâng cấp tướng (<see cref="UserHeroData"/>) và trang bị đang mặc.
/// </summary>
public static class HeroStatService
{
    /// <summary>
    /// Tạo đối tượng <see cref="HeroRuntimeStats"/> từ HeroStats và UserHeroData (đọc trang bị từ PlayerDataManager).
    /// </summary>
    public static HeroRuntimeStats CreateRuntimeStats(HeroStats baseConfig, UserHeroData userData = null)
    {
        return CreateRuntimeStats(baseConfig, userData, null);
    }

    /// <summary>
    /// Tạo đối tượng <see cref="HeroRuntimeStats"/> với tùy chọn truyền kho trang bị cụ thể (dùng cho mô phỏng/so sánh).
    /// </summary>
    public static HeroRuntimeStats CreateRuntimeStats(
        HeroStats baseConfig,
        UserHeroData userData,
        PlayerEquipmentsDocument equipmentsOverride)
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

        EquipmentStatBonus equipBonus = ComputeEquippedBonus(userData, equipmentsOverride);

        // Tăng Sao nâng hệ số tăng trưởng theo cấp (GrowthMultiplier) + chỉ số đặc biệt (Speed, Crit);
        // Tăng Phẩm nhân % trực tiếp lên bộ chỉ số nền theo cấp (HP, ATK, DEF);
        // Trang bị nhân % lên chỉ số sau Phẩm chất (HP%, ATK%, DEF%), rồi cộng thẳng chỉ số phẳng (Speed luôn cộng thẳng).
        float scaledHp  = (baseConfig.BaseHp + (levelOffset * baseConfig.HpGrowthPerLevel * growthMultiplier)) * qualityMultiplier;
        float scaledAtk = (baseConfig.BaseAtk + (levelOffset * baseConfig.AtkGrowthPerLevel * growthMultiplier)) * qualityMultiplier;
        float scaledDef = (baseConfig.BaseDef + (levelOffset * baseConfig.DefGrowthPerLevel * growthMultiplier)) * qualityMultiplier;

        float finalMaxHp = scaledHp * (1f + equipBonus.HpPercent / 100f) + equipBonus.Hp;
        float finalAtk   = scaledAtk * (1f + equipBonus.AtkPercent / 100f) + equipBonus.Atk;
        float finalDef   = scaledDef * (1f + equipBonus.DefPercent / 100f) + equipBonus.Def;
        float finalSpeed = baseConfig.BaseSpeed + starTier.BonusSpeed + equipBonus.Speed;
        float finalCritRate = baseConfig.BaseCritRate + starTier.BonusCritRate + equipBonus.CritRate;
        float finalCritDamage = baseConfig.BaseCritDamage + starTier.BonusCritDamage + equipBonus.CritDamage;
        float maxRage = baseConfig.MaxRage;
        float dodgeRate = baseConfig.BaseDodgeRate + equipBonus.DodgeRate;
        float parryRate = baseConfig.BaseParryRate + equipBonus.ParryRate;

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

    /// <summary>
    /// Cộng dồn chỉ số thực tế của toàn bộ trang bị đang mặc trên 6 ô của Tướng.
    /// </summary>
    public static EquipmentStatBonus ComputeEquippedBonus(
        UserHeroData userData,
        PlayerEquipmentsDocument equipmentsOverride = null)
    {
        if (userData == null || userData.EquippedSlots == null || userData.EquippedSlots.Count == 0)
        {
            return EquipmentStatBonus.Zero;
        }

        var equipDoc = equipmentsOverride ?? (PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Equipments : null);
        if (equipDoc == null) return EquipmentStatBonus.Zero;

        var total = EquipmentStatBonus.Zero;

        foreach (var kvp in userData.EquippedSlots)
        {
            if (string.IsNullOrEmpty(kvp.Value)) continue;
            var eq = equipDoc.GetByUid(kvp.Value);
            if (eq == null || eq.Slot != kvp.Key) continue;

            total += EquipmentConfig.ComputeStats(eq);
        }

        return total;
    }
}
