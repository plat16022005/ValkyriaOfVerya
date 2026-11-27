using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Model / DTO] Gói dữ liệu hiển thị hoàn chỉnh của một trang bị cho UI:
/// dữ liệu thực thể sở hữu (UserEquipmentData — gồm Rarity, MainStat, SubStats) + mẫu hiển thị Icon/Tên (ItemConfigSO) + chỉ số thực tế.
/// </summary>
public class EquipmentDisplayData
{
    public UserEquipmentData Data { get; set; }
    public ItemConfigSO Config { get; set; }

    /// <summary>Chỉ số thực tế tại cấp +L (đã tính sẵn bởi EquipmentService).</summary>
    public EquipmentStatBonus Stats { get; set; }

    /// <summary>Tên tướng đang mặc (rỗng nếu chưa ai mặc).</summary>
    public string EquippedHeroName { get; set; } = "";

    public string EquipUid => Data != null ? Data.EquipUid : "";
    public string TemplateId => Data != null ? Data.TemplateId : "";
    public string Name => Config != null && !string.IsNullOrEmpty(Config.ItemName)
        ? Config.ItemName
        : EquipSlotUtil.GetDisplayName(Slot);
    public string Description => Config != null ? Config.Description : "";
    public Sprite Icon => Config != null ? Config.Icon : null;

    public EquipSlot Slot => Data != null && EquipSlotUtil.IsValid(Data.Slot) ? (EquipSlot)Data.Slot : EquipSlot.None;
    public int RarityIndex => Data != null ? EquipmentConfig.ClampRarity(Data.Rarity) : 0;
    public ItemRarity Rarity => (ItemRarity)RarityIndex;
    public Color RarityColor => EquipmentConfig.GetRarityColor(RarityIndex);
    public string RarityName => EquipmentConfig.GetRarityName(RarityIndex);

    public int EnhanceLevel => Data != null ? Data.EnhanceLevel : 0;
    public int MaxEnhanceLevel => EquipmentConfig.GetMaxEnhance(RarityIndex);
    public bool IsMaxLevel => EnhanceLevel >= MaxEnhanceLevel;
    public string FormattedLevel => EnhanceLevel > 0 ? $"+{EnhanceLevel}" : "";
    public string FormattedLevelWithMax => $"+{EnhanceLevel}/{MaxEnhanceLevel}";

    public bool IsLocked => Data != null && Data.IsLocked;
    public bool IsEquipped => Data != null && Data.IsEquipped;
    public string EquippedHeroId => Data != null ? Data.EquippedHeroId : "";

    public bool IsDynamic => Data != null && Data.IsDynamic;
    public EquipmentStatRoll MainStat => Data != null ? Data.MainStat : null;
    public List<EquipmentStatRoll> SubStats => Data != null ? Data.SubStats : null;

    public float MainStatEffectiveValue => IsDynamic
        ? EquipmentConfig.ComputeMainStatValue(MainStat.StatType, MainStat.BaseValue, RarityIndex, EnhanceLevel)
        : 0f;

    /// <summary>Điểm sức mạnh quy đổi của riêng món này.</summary>
    public long Power => Stats.Score;

    /// <summary>Chuỗi tóm tắt chỉ số thực tế (VD: "ATK +39 | ATK% +4.2% | Crit +1.05%").</summary>
    public string FormatStatsSummary()
    {
        var parts = new List<string>();
        if (Stats.Hp > 0) parts.Add($"HP +{Stats.Hp:N0}");
        if (Stats.HpPercent > 0) parts.Add($"HP% +{Stats.HpPercent:0.##}%");
        if (Stats.Atk > 0) parts.Add($"ATK +{Stats.Atk:N0}");
        if (Stats.AtkPercent > 0) parts.Add($"ATK% +{Stats.AtkPercent:0.##}%");
        if (Stats.Def > 0) parts.Add($"DEF +{Stats.Def:N0}");
        if (Stats.DefPercent > 0) parts.Add($"DEF% +{Stats.DefPercent:0.##}%");
        if (Stats.Speed > 0) parts.Add($"SPD +{Stats.Speed:0.##}");
        if (Stats.CritRate > 0) parts.Add($"Crit +{Stats.CritRate:0.##}%");
        if (Stats.CritDamage > 0) parts.Add($"Crit Dmg +{Stats.CritDamage:0.##}%");
        if (Stats.DodgeRate > 0) parts.Add($"Né +{Stats.DodgeRate:0.##}%");
        if (Stats.ParryRate > 0) parts.Add($"Đỡ +{Stats.ParryRate:0.##}%");
        return parts.Count > 0 ? string.Join(" | ", parts) : "Không có chỉ số";
    }
}
