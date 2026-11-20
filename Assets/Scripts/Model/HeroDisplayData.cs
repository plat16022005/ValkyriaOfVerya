using System;
using UnityEngine;

/// <summary>
/// [Model / DTO] Đóng gói dữ liệu hiển thị hoàn chỉnh của một Tướng sở hữu cho giao diện người dùng (UI).
/// Kết hợp giữa dữ liệu động người chơi (PlayerHeroEntry: Level, Star) và cấu hình tĩnh (HeroStats: Tên, Avatar, Phẩm chất, Chỉ số gốc).
/// </summary>
[Serializable]
public class HeroDisplayData
{
    public string HeroId { get; set; } = "";
    public string HeroName { get; set; } = "Valkyrie";
    public int Level { get; set; } = 1;
    public int Star { get; set; } = 1;
    public int Quality { get; set; } = 0;
    public long CombatPower { get; set; } = 1000;
    public HeroRarity Rarity { get; set; } = HeroRarity.SSR;
    public HeroRole RoleType { get; set; } = HeroRole.Warrior;
    public string Role { get; set; } = "Chiến Binh";
    public Sprite RoleSprite { get; set; }
    public Sprite Avatar { get; set; }
    public Sprite FullBodyImage { get; set; }
    public Sprite RaritySprite { get; set; }
    public UserHeroData HeroData { get; set; }
    public UserHeroData PlayerEntry { get => HeroData; set => HeroData = value; }
    public HeroStats ConfigStats { get; set; }

    /// <summary>Giới hạn cấp độ tối đa theo phẩm chất hiện tại.</summary>
    public int MaxLevel => HeroQualityConfig.GetMaxLevel(Quality);

    /// <summary>Màu sắc đại diện cho bậc phẩm chất hiện tại.</summary>
    public Color QualityColor => HeroQualityConfig.GetQualityColor(Quality);

    /// <summary>Tên bậc phẩm chất hiện tại (Thường, Lục, Lam, Tím, Vàng, Đỏ).</summary>
    public string QualityName => HeroQualityConfig.GetQualityName(Quality);

    /// <summary>Chuỗi hiển thị Cấp độ (VD: "LV: 1/20")</summary>
    public string FormattedLevel => $"LV: {Level}/{MaxLevel}";

    /// <summary>Chuỗi hiển thị Lực chiến (VD: "Lực chiến: 1,200")</summary>
    public string FormattedCombatPower => $"Lực chiến: {PlayerWalletDocument.FormatCurrency(CombatPower)}";

    /// <summary>Chuỗi hiển thị Phẩm chất (VD: "SSR")</summary>
    public string FormattedRarity => Rarity.ToString();
}

