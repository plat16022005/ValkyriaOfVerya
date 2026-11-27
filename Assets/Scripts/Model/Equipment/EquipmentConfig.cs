using System;
using UnityEngine;

/// <summary>
/// Thông số một bậc Phẩm chất (Rarity Tier) của Trang bị động.
/// Level tối đa cách nhau 20 (+20/+40/+60/+80/+100), dòng phụ 1..5 tương ứng.
/// </summary>
public readonly struct EquipmentRarityTier
{
    public readonly int Rarity;
    public readonly string DisplayName;
    public readonly int MaxEnhance;
    public readonly int SubStatCount;
    public readonly float MainGrowth;
    public readonly float RarityBaseMult;
    public readonly int GoldBase;
    public readonly int GoldStep;
    public readonly int StoneBase;
    public readonly int StoneStepDiv;
    public readonly int SalvageGold;
    public readonly int SalvageStone;
    public readonly Color UiColor;

    public EquipmentRarityTier(
        int rarity, string name, int maxEnhance, int subStatCount,
        float mainGrowth, float rarityBaseMult,
        int goldBase, int goldStep, int stoneBase, int stoneStepDiv,
        int salvageGold, int salvageStone, Color color)
    {
        Rarity = rarity;
        DisplayName = name;
        MaxEnhance = maxEnhance;
        SubStatCount = subStatCount;
        MainGrowth = mainGrowth;
        RarityBaseMult = rarityBaseMult;
        GoldBase = goldBase;
        GoldStep = goldStep;
        StoneBase = stoneBase;
        StoneStepDiv = stoneStepDiv;
        SalvageGold = salvageGold;
        SalvageStone = salvageStone;
        UiColor = color;
    }
}

/// <summary>
/// [Config] Bảng cấu hình & công thức Trang bị động (5 bậc phẩm chất, cường hóa +20..+100, mốc +10 dòng phụ, phân giải).
/// PHẢI khớp 1:1 với functions/modules/shared/equipmentConfig.js trên Backend.
/// </summary>
public static class EquipmentConfig
{
    public const int MAX_EQUIPMENTS = 300;
    public const string ENHANCE_STONE_ITEM_ID = "item_07";
    public const double SALVAGE_REFUND_RATE = 0.7;
    public const int MILESTONE_STEP = 10;
    public const int MAX_SALVAGE_PER_CALL = 50;

    private static readonly EquipmentRarityTier[] Tiers =
    {
        new EquipmentRarityTier(0, "Phổ Thông",    20,  1, 0.040f, 1.00f,  300, 100, 1, 10,  200, 1, new Color(0.85f, 0.85f, 0.85f, 1f)),
        new EquipmentRarityTier(1, "Hiếm",         40,  2, 0.045f, 1.25f,  500, 150, 1, 10,  500, 2, new Color(0.25f, 0.65f, 1f,    1f)),
        new EquipmentRarityTier(2, "Sử Thi",       60,  3, 0.050f, 1.55f,  800, 220, 2, 12, 1000, 3, new Color(0.72f, 0.35f, 1f,    1f)),
        new EquipmentRarityTier(3, "Huyền Thoại",  80,  4, 0.055f, 1.92f, 1200, 300, 2, 12, 2000, 5, new Color(1f,    0.75f, 0.1f,  1f)),
        new EquipmentRarityTier(4, "Thần Thoại",  100,  5, 0.060f, 2.38f, 1600, 400, 3, 15, 4000, 8, new Color(1f,    0.22f, 0.35f, 1f))
    };

    public static int ClampRarity(int rarity) => Mathf.Clamp(rarity, 0, Tiers.Length - 1);

    public static EquipmentRarityTier GetTier(int rarity) => Tiers[ClampRarity(rarity)];

    public static int GetMaxEnhance(int rarity) => GetTier(rarity).MaxEnhance;

    public static int ClampEnhanceLevel(int level, int rarity) => Mathf.Clamp(level, 0, GetMaxEnhance(rarity));

    public static Color GetRarityColor(int rarity) => GetTier(rarity).UiColor;

    public static string GetRarityName(int rarity) => GetTier(rarity).DisplayName;

    public static int GetSubStatSlotCount(int rarity) => GetTier(rarity).SubStatCount;

    // Giá trị float từ Firestore (single) -> double sạch để khớp với Backend (double).
    private static double D(float v) => Math.Round((double)v, 4);

    private static float RoundInt(double val) => (float)Math.Round(val, MidpointRounding.AwayFromZero);

    private static float Round2(double val) => (float)(Math.Round(val * 100.0, MidpointRounding.AwayFromZero) / 100.0);

    /// <summary>
    /// Giá trị thực tế của dòng chỉ số chính tại cấp cường hóa `enhanceLevel`.
    /// </summary>
    public static float ComputeMainStatValue(int statType, float baseValue, int rarity, int enhanceLevel)
    {
        var type = (EquipStatType)statType;
        var tier = GetTier(rarity);
        int lv = ClampEnhanceLevel(enhanceLevel, rarity);
        double mult = 1.0 + lv * (double)D(tier.MainGrowth);
        double raw = (double)D(baseValue) * mult;
        return EquipStatUtil.IsInteger(type) ? RoundInt(raw) : Round2(raw);
    }

    /// <summary>
    /// Tổng chỉ số thực tế của thực thể trang bị tại cấp hiện tại.
    /// </summary>
    public static EquipmentStatBonus ComputeStats(UserEquipmentData eq)
    {
        if (eq == null) return EquipmentStatBonus.Zero;
        return ComputeStatsAtLevel(eq, eq.EnhanceLevel);
    }

    /// <summary>
    /// Tính bộ chỉ số giả lập của trang bị ở mức cường hóa `targetLevel` (dùng cho PreviewEnhance).
    /// Lưu ý: Phần buff ngẫu nhiên dòng phụ ở các mốc +10 chỉ thực sự roll trên Server khi xác nhận nâng.
    /// </summary>
    public static EquipmentStatBonus ComputeStatsAtLevel(UserEquipmentData eq, int targetLevel)
    {
        if (eq == null || !eq.IsDynamic) return EquipmentStatBonus.Zero;

        int rarity = ClampRarity(eq.Rarity);
        int lv = ClampEnhanceLevel(targetLevel, rarity);
        var bonus = EquipmentStatBonus.Zero;

        float mainVal = ComputeMainStatValue(eq.MainStat.StatType, eq.MainStat.BaseValue, rarity, lv);
        EquipStatUtil.AddToBonus(ref bonus, eq.MainStat.StatType, mainVal);

        if (eq.SubStats != null)
        {
            foreach (var sub in eq.SubStats)
            {
                if (sub == null) continue;
                EquipStatUtil.AddToBonus(ref bonus, sub.StatType, sub.Value);
            }
        }
        return bonus;
    }

    public static int CountMilestonesCrossed(int fromLevel, int toLevel)
    {
        if (toLevel <= fromLevel) return 0;
        return (toLevel / MILESTONE_STEP) - (fromLevel / MILESTONE_STEP);
    }

    public static int GetNextMilestoneLevel(int currentLevel, int maxLevel)
    {
        int next = ((Mathf.Max(0, currentLevel) / MILESTONE_STEP) + 1) * MILESTONE_STEP;
        return next <= maxLevel ? next : 0;
    }

    /// <summary>
    /// Chi phí cường hóa từ cấp fromLevel lên toLevel.
    /// </summary>
    public static void GetEnhanceCost(int rarity, int fromLevel, int toLevel, out long gold, out int stones)
    {
        var tier = GetTier(rarity);
        gold = 0;
        stones = 0;
        for (int l = fromLevel; l < toLevel; l++)
        {
            gold += (long)tier.GoldBase + (long)tier.GoldStep * l;
            stones += tier.StoneBase + (l / tier.StoneStepDiv);
        }
    }

    /// <summary>
    /// Phần thưởng phân giải: giá trị gốc + 70% tài nguyên đã đầu tư cường hóa.
    /// </summary>
    public static void GetSalvageReward(int rarity, int enhanceLevel, out long gold, out int stones)
    {
        var tier = GetTier(rarity);
        GetEnhanceCost(rarity, 0, enhanceLevel, out long investedGold, out int investedStones);
        gold = tier.SalvageGold + (long)Math.Floor(investedGold * SALVAGE_REFUND_RATE);
        stones = tier.SalvageStone + (int)Math.Floor(investedStones * SALVAGE_REFUND_RATE);
    }
}
