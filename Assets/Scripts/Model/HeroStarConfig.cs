using System;
using UnityEngine;

/// <summary>
/// Cấu hình 5 bậc Sao (Star Tier: 1★ -> 5★) cho Tướng.
/// PHẢI đồng bộ 1:1 với functions/modules/shared/heroStar.js ở Cloud Functions:
/// - Tăng Sao tăng hệ số Growth theo cấp (Hp/Atk/DefGrowthPerLevel) và cộng trực tiếp chỉ số đặc biệt (Speed, CritRate, CritDamage).
/// - Chi phí Tăng Sao sử dụng chính Mảnh Tướng (ItemType.Shard) của Tướng đó.
/// </summary>
public static class HeroStarConfig
{
    public const int MIN_STAR = 1;
    public const int MAX_STAR = 5;
    public const float DUPLICATE_SHARD_RATIO = 0.5f;

    [Serializable]
    public struct StarTierInfo
    {
        public int Star;
        public string DisplayName;
        public float GrowthBonusPercent;
        public float BonusSpeed;
        public float BonusCritRate;
        public float BonusCritDamage;
        public float ShardStepMultiplier;

        public float GrowthMultiplier => 1f + GrowthBonusPercent;
    }

    private static readonly StarTierInfo[] Tiers = new StarTierInfo[]
    {
        new StarTierInfo
        {
            Star = 1,
            DisplayName = "1★",
            GrowthBonusPercent = 0f,
            BonusSpeed = 0f,
            BonusCritRate = 0f,
            BonusCritDamage = 0f,
            ShardStepMultiplier = 0.5f
        },
        new StarTierInfo
        {
            Star = 2,
            DisplayName = "2★",
            GrowthBonusPercent = 0.15f,
            BonusSpeed = 3f,
            BonusCritRate = 2f,
            BonusCritDamage = 10f,
            ShardStepMultiplier = 1.0f
        },
        new StarTierInfo
        {
            Star = 3,
            DisplayName = "3★",
            GrowthBonusPercent = 0.35f,
            BonusSpeed = 7f,
            BonusCritRate = 5f,
            BonusCritDamage = 20f,
            ShardStepMultiplier = 1.5f
        },
        new StarTierInfo
        {
            Star = 4,
            DisplayName = "4★",
            GrowthBonusPercent = 0.60f,
            BonusSpeed = 12f,
            BonusCritRate = 8f,
            BonusCritDamage = 35f,
            ShardStepMultiplier = 2.0f
        },
        new StarTierInfo
        {
            Star = 5,
            DisplayName = "5★",
            GrowthBonusPercent = 1.00f,
            BonusSpeed = 20f,
            BonusCritRate = 12f,
            BonusCritDamage = 50f,
            ShardStepMultiplier = 0f
        }
    };

    /// <summary>
    /// Giới hạn số Sao hợp lệ trong [MIN_STAR, MAX_STAR] (1..5).
    /// </summary>
    public static int ClampStar(int star)
    {
        return Mathf.Clamp(star, MIN_STAR, MAX_STAR);
    }

    /// <summary>
    /// Lấy thông tin cấu hình của một bậc Sao (1..5).
    /// </summary>
    public static StarTierInfo GetTier(int star)
    {
        return Tiers[ClampStar(star) - MIN_STAR];
    }

    /// <summary>
    /// Hệ số nhân tăng trưởng chỉ số theo cấp (Hp/Atk/DefGrowthPerLevel) ứng với bậc Sao.
    /// </summary>
    public static float GetGrowthMultiplier(int star)
    {
        return GetTier(star).GrowthMultiplier;
    }

    /// <summary>
    /// Số mảnh nền mặc định theo độ hiếm khi chưa cấu hình RequiredShardsToSummon trên vật phẩm Mảnh.
    /// </summary>
    public static int GetBaseShardUnitForRarity(HeroRarity rarity)
    {
        switch (rarity)
        {
            case HeroRarity.R: return 30;
            case HeroRarity.SR: return 50;
            case HeroRarity.SSR: return 100;
            case HeroRarity.UR: return 150;
            default: return 30;
        }
    }

    /// <summary>
    /// Lấy đơn vị mảnh gốc của Tướng (ưu tiên RequiredShardsToSummon từ Mảnh Tướng, fallback theo Rarity).
    /// </summary>
    public static int GetBaseShardUnit(HeroStats heroConfig, ItemConfigSO shardConfig = null)
    {
        if (shardConfig != null && shardConfig.RequiredShardsToSummon > 0)
        {
            return shardConfig.RequiredShardsToSummon;
        }

        return heroConfig != null ? GetBaseShardUnitForRarity(heroConfig.Rarity) : 30;
    }

    /// <summary>
    /// Số lượng Mảnh Tướng cần để tăng từ bậc Sao hiện tại lên bậc kế tiếp (0 nếu đã đạt 5★).
    /// </summary>
    public static int GetShardCostToNext(int currentStar, HeroStats heroConfig, ItemConfigSO shardConfig = null)
    {
        int clamped = ClampStar(currentStar);
        if (clamped >= MAX_STAR) return 0;

        float stepMult = GetTier(clamped).ShardStepMultiplier;
        if (stepMult <= 0f) return 0;

        int baseUnit = GetBaseShardUnit(heroConfig, shardConfig);
        return Mathf.Max(1, Mathf.RoundToInt(baseUnit * stepMult));
    }

    /// <summary>
    /// Số lượng Mảnh nhận được khi quay Gacha trùng Tướng (50% số mảnh cần để ghép tướng đó).
    /// </summary>
    public static int GetDuplicateShardAmount(HeroStats heroConfig, ItemConfigSO shardConfig = null)
    {
        int baseUnit = GetBaseShardUnit(heroConfig, shardConfig);
        return Mathf.Max(1, Mathf.FloorToInt(baseUnit * DUPLICATE_SHARD_RATIO));
    }

    /// <summary>
    /// Tìm vật phẩm Mảnh Tướng tương ứng trong ItemDatabaseSO (theo TargetHeroId hoặc ID shard_hero_*).
    /// </summary>
    public static ItemConfigSO FindShardConfigForHero(string heroId)
    {
        if (string.IsNullOrEmpty(heroId) || ItemDatabaseSO.Instance == null) return null;

        string targetKey = StripHeroPrefix(heroId);
        var shards = ItemDatabaseSO.Instance.GetItemsByType(ItemType.Shard);
        if (shards != null)
        {
            for (int i = 0; i < shards.Count; i++)
            {
                var shard = shards[i];
                if (shard == null) continue;
                if (!string.IsNullOrEmpty(shard.TargetHeroId) &&
                    string.Equals(StripHeroPrefix(shard.TargetHeroId), targetKey, StringComparison.OrdinalIgnoreCase))
                {
                    return shard;
                }
            }
        }

        return ItemDatabaseSO.Instance.GetItem($"shard_hero_{targetKey}")
            ?? ItemDatabaseSO.Instance.GetItem($"shard_{targetKey}");
    }

    /// <summary>
    /// Lấy ItemId chuẩn của Mảnh Tướng (vd: "shard_hero_hitomi").
    /// </summary>
    public static string ResolveShardItemId(string heroId, ItemConfigSO shardConfig = null)
    {
        if (shardConfig != null && !string.IsNullOrEmpty(shardConfig.ItemId))
        {
            return shardConfig.ItemId;
        }

        string targetKey = StripHeroPrefix(heroId);
        return string.IsNullOrEmpty(targetKey) ? string.Empty : $"shard_hero_{targetKey}";
    }

    private static string StripHeroPrefix(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return string.Empty;
        string normalized = heroId.Trim().ToLowerInvariant();
        return normalized.StartsWith("hero_")
            ? normalized.Substring("hero_".Length)
            : normalized;
    }
}
