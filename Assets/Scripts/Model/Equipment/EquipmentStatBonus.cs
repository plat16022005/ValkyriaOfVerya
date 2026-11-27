using System;

/// <summary>
/// Mã loại chỉ số dùng cho trang bị động (khớp 1:1 với STAT_TYPES trên Backend).
/// </summary>
public enum EquipStatType
{
    None = 0,
    Hp = 1,
    Atk = 2,
    Def = 3,
    Speed = 4,
    CritRate = 5,
    CritDamage = 6,
    DodgeRate = 7,
    ParryRate = 8,
    HpPercent = 9,
    AtkPercent = 10,
    DefPercent = 11
}

/// <summary>
/// Tiện ích hiển thị & quy đổi theo từng loại chỉ số trang bị.
/// </summary>
public static class EquipStatUtil
{
    public static bool IsValid(int statType) => statType >= 1 && statType <= 11;

    public static bool IsInteger(EquipStatType type) =>
        type == EquipStatType.Hp || type == EquipStatType.Atk || type == EquipStatType.Def;

    public static bool IsPercent(EquipStatType type) =>
        type == EquipStatType.CritRate ||
        type == EquipStatType.CritDamage ||
        type == EquipStatType.DodgeRate ||
        type == EquipStatType.ParryRate ||
        type == EquipStatType.HpPercent ||
        type == EquipStatType.AtkPercent ||
        type == EquipStatType.DefPercent;

    public static string GetDisplayName(EquipStatType type)
    {
        switch (type)
        {
            case EquipStatType.Hp: return "HP";
            case EquipStatType.Atk: return "ATK";
            case EquipStatType.Def: return "DEF";
            case EquipStatType.Speed: return "Speed";
            case EquipStatType.CritRate: return "Crit Rate";
            case EquipStatType.CritDamage: return "Crit Damage";
            case EquipStatType.DodgeRate: return "Né tránh";
            case EquipStatType.ParryRate: return "Đỡ đòn";
            case EquipStatType.HpPercent: return "HP%";
            case EquipStatType.AtkPercent: return "ATK%";
            case EquipStatType.DefPercent: return "DEF%";
            default: return "";
        }
    }

    public static string FormatValue(EquipStatType type, float value, bool withSign = true)
    {
        string num = IsInteger(type) ? value.ToString("N0") : value.ToString("0.##");
        string unit = IsPercent(type) ? "%" : "";
        return withSign ? $"+{num}{unit}" : $"{num}{unit}";
    }

    public static void AddToBonus(ref EquipmentStatBonus bonus, int rawType, float value)
    {
        switch ((EquipStatType)rawType)
        {
            case EquipStatType.Hp: bonus.Hp += value; break;
            case EquipStatType.Atk: bonus.Atk += value; break;
            case EquipStatType.Def: bonus.Def += value; break;
            case EquipStatType.Speed: bonus.Speed += value; break;
            case EquipStatType.CritRate: bonus.CritRate += value; break;
            case EquipStatType.CritDamage: bonus.CritDamage += value; break;
            case EquipStatType.DodgeRate: bonus.DodgeRate += value; break;
            case EquipStatType.ParryRate: bonus.ParryRate += value; break;
            case EquipStatType.HpPercent: bonus.HpPercent += value; break;
            case EquipStatType.AtkPercent: bonus.AtkPercent += value; break;
            case EquipStatType.DefPercent: bonus.DefPercent += value; break;
        }
    }
}

/// <summary>
/// [Model] Bộ chỉ số cộng thêm từ Trang bị (hoặc chênh lệch giữa 2 bộ chỉ số).
/// </summary>
[Serializable]
public struct EquipmentStatBonus
{
    public float Hp;
    public float Atk;
    public float Def;
    public float Speed;
    public float CritRate;
    public float CritDamage;
    public float DodgeRate;
    public float ParryRate;
    public float HpPercent;
    public float AtkPercent;
    public float DefPercent;

    public static EquipmentStatBonus Zero => default;

    public static EquipmentStatBonus operator +(EquipmentStatBonus a, EquipmentStatBonus b)
    {
        return new EquipmentStatBonus
        {
            Hp = a.Hp + b.Hp,
            Atk = a.Atk + b.Atk,
            Def = a.Def + b.Def,
            Speed = a.Speed + b.Speed,
            CritRate = a.CritRate + b.CritRate,
            CritDamage = a.CritDamage + b.CritDamage,
            DodgeRate = a.DodgeRate + b.DodgeRate,
            ParryRate = a.ParryRate + b.ParryRate,
            HpPercent = a.HpPercent + b.HpPercent,
            AtkPercent = a.AtkPercent + b.AtkPercent,
            DefPercent = a.DefPercent + b.DefPercent
        };
    }

    public static EquipmentStatBonus operator -(EquipmentStatBonus a, EquipmentStatBonus b)
    {
        return new EquipmentStatBonus
        {
            Hp = a.Hp - b.Hp,
            Atk = a.Atk - b.Atk,
            Def = a.Def - b.Def,
            Speed = a.Speed - b.Speed,
            CritRate = a.CritRate - b.CritRate,
            CritDamage = a.CritDamage - b.CritDamage,
            DodgeRate = a.DodgeRate - b.DodgeRate,
            ParryRate = a.ParryRate - b.ParryRate,
            HpPercent = a.HpPercent - b.HpPercent,
            AtkPercent = a.AtkPercent - b.AtkPercent,
            DefPercent = a.DefPercent - b.DefPercent
        };
    }

    /// <summary>
    /// Điểm sức mạnh quy đổi cùng trọng số với công thức Lực chiến (khớp scoreStats() trên Backend).
    /// </summary>
    public long Score =>
        (long)Math.Round(
            Hp * 0.2 + Atk * 5.0 + Def * 3.0 + Speed * 15.0 +
            CritRate * 25.0 + CritDamage * 15.0 +
            DodgeRate * 12.0 + ParryRate * 12.0 +
            HpPercent * 18.0 + AtkPercent * 35.0 + DefPercent * 15.0,
            MidpointRounding.AwayFromZero);
}
