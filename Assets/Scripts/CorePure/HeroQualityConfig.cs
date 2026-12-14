using UnityEngine;

/// <summary>
/// Thông số một bậc Phẩm chất (Quality Tier) của Tướng.
/// </summary>
public readonly struct HeroQualityTier
{
    public readonly int Quality;
    public readonly string DisplayName;
    public readonly int MaxLevel;
    /// <summary>Tỷ lệ cộng thêm cho chỉ số cơ bản theo cấp (HP, ATK, DEF). VD: 0.25 = +25%.</summary>
    public readonly float StatBonusPercent;
    public readonly int CoreCostToNext;
    public readonly Color UiColor;

    public float StatMultiplier => 1f + StatBonusPercent;

    public HeroQualityTier(
        int quality,
        string displayName,
        int maxLevel,
        float statBonusPercent,
        int coreCostToNext,
        Color uiColor)
    {
        Quality = quality;
        DisplayName = displayName;
        MaxLevel = maxLevel;
        StatBonusPercent = statBonusPercent;
        CoreCostToNext = coreCostToNext;
        UiColor = uiColor;
    }
}

/// <summary>
/// [Config] Bảng cấu hình chuẩn hóa 6 bậc Phẩm chất (0 -> 5) dùng chung cho % Chỉ số nền (HP/ATK/DEF), Giới hạn Level và Màu UI.
/// PHẢI khớp 1:1 với functions/modules/shared/heroQuality.js trên Backend.
/// </summary>
public static class HeroQualityConfig
{
    public const int MAX_QUALITY = 5;
    public const string QUALITY_CORE_ITEM_ID = "item_06";

    private static readonly HeroQualityTier[] Tiers =
    {
        new HeroQualityTier(
            quality: 0,
            displayName: "Thường",
            maxLevel: 20,
            statBonusPercent: 0f,
            coreCostToNext: 1,
            uiColor: new Color(1f, 1f, 1f, 1f)
        ),
        new HeroQualityTier(
            quality: 1,
            displayName: "Lục",
            maxLevel: 40,
            statBonusPercent: 0.10f,
            coreCostToNext: 2,
            uiColor: new Color(0.306f, 0.894f, 0.463f, 1f)
        ),
        new HeroQualityTier(
            quality: 2,
            displayName: "Lam",
            maxLevel: 60,
            statBonusPercent: 0.25f,
            coreCostToNext: 4,
            uiColor: new Color(0.302f, 0.651f, 1f, 1f)
        ),
        new HeroQualityTier(
            quality: 3,
            displayName: "Tím",
            maxLevel: 80,
            statBonusPercent: 0.45f,
            coreCostToNext: 6,
            uiColor: new Color(0.702f, 0.400f, 1f, 1f)
        ),
        new HeroQualityTier(
            quality: 4,
            displayName: "Vàng",
            maxLevel: 90,
            statBonusPercent: 0.70f,
            coreCostToNext: 10,
            uiColor: new Color(1f, 0.718f, 0.200f, 1f)
        ),
        new HeroQualityTier(
            quality: 5,
            displayName: "Đỏ",
            maxLevel: 100,
            statBonusPercent: 1.00f,
            coreCostToNext: 0,
            uiColor: new Color(1f, 0.271f, 0.227f, 1f)
        )
    };

    public static int ClampQuality(int quality) => Mathf.Clamp(quality, 0, MAX_QUALITY);

    public static HeroQualityTier GetTier(int quality) => Tiers[ClampQuality(quality)];

    public static int GetMaxLevel(int quality) => GetTier(quality).MaxLevel;

    public static float GetStatBonusPercent(int quality) => GetTier(quality).StatBonusPercent;

    public static float GetStatMultiplier(int quality) => GetTier(quality).StatMultiplier;

    public static int GetCoreCostToNext(int quality) => GetTier(quality).CoreCostToNext;

    public static Color GetQualityColor(int quality) => GetTier(quality).UiColor;

    public static Color GetQualityColorWithAlpha(int quality, float alpha)
    {
        Color c = GetQualityColor(quality);
        c.a = Mathf.Clamp01(alpha);
        return c;
    }

    public static string GetQualityName(int quality) => GetTier(quality).DisplayName;
}
