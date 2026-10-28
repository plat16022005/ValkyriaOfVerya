using UnityEngine;

public enum StatType
{
    MaxHp,      // Máu Tối Đa
    Atk,        // Sức Tấn Công
    Def,        // Phòng Thủ
    Speed,      // Tốc Độ
    CritRate,   // Tỷ Lệ Chí Mạng
    CritDamage  // Sát Thương Chí Mạng
}

public enum ModifierType
{
    Flat,       // Cộng/trừ chỉ số cố định (VD: +50 ATK)
    Percent     // Cộng/trừ theo phần trăm chỉ số hiện tại (VD: +20% ATK)
}

/// <summary>
/// [Effect/Stat] Hiệu ứng Tăng/Giảm Chỉ Số (Buff / Debuff ATK, DEF, Speed, Crit...).
/// <para>
/// Tự động áp dụng thay đổi chỉ số trong <see cref="OnApply"/> và hoàn trả lại khi hết hạn trong <see cref="OnRemove"/>.
/// </para>
/// </summary>
public class StatModifierEffect : BaseStatusEffect
{
    public StatType Stat { get; private set; }
    public ModifierType ModType { get; private set; }
    public float ModifierValue { get; private set; }

    private float _appliedDelta = 0f;

    public StatModifierEffect(
        string effectId, 
        string effectName, 
        int durationTurns, 
        StatType stat, 
        ModifierType modType, 
        float modifierValue, 
        bool isDebuff = false, 
        Sprite icon = null)
    {
        EffectId = effectId;
        EffectName = effectName;
        DurationTurns = durationTurns;
        Stat = stat;
        ModType = modType;
        ModifierValue = modifierValue;
        IsDebuff = isDebuff;
        Icon = icon;
    }

    public override void OnApply()
    {
        if (Target == null || Target.RuntimeStats == null) return;

        var stats = Target.RuntimeStats;
        float baseVal = GetStatValue(stats, Stat);

        _appliedDelta = ModType == ModifierType.Flat ? ModifierValue : baseVal * (ModifierValue / 100f);
        ApplyDelta(stats, Stat, _appliedDelta);

        if (Stat == StatType.MaxHp)
        {
            Target.NotifyHpChanged();
        }

        string sign = _appliedDelta >= 0 ? "+" : "";
        Debug.Log($"✨ [{EffectName}] trên {Target.name}: {Stat} {sign}{_appliedDelta:F1} (Giá trị mới: {GetStatValue(stats, Stat):F1})");
    }

    /// <summary>
    /// Khi nhận lại cùng một loại Buff/Debuff: Làm mới số lượt và tự động nâng cấp nếu giá trị mới mạnh hơn!
    /// </summary>
    public override void OnRefresh(BaseStatusEffect newEffect)
    {
        base.OnRefresh(newEffect);

        if (newEffect is StatModifierEffect newMod && Target != null && Target.RuntimeStats != null)
        {
            // Nếu hiệu ứng mới có giá trị mạnh hơn (vd: 70% > 50% hoặc giảm giáp -60% > -40%)
            if (Mathf.Abs(newMod.ModifierValue) > Mathf.Abs(ModifierValue))
            {
                var stats = Target.RuntimeStats;

                // 1. Hoàn trả lại lượng chỉ số cũ
                ApplyDelta(stats, Stat, -_appliedDelta);

                // 2. Nâng cấp sang giá trị mới mạnh hơn
                ModifierValue = newMod.ModifierValue;
                ModType = newMod.ModType;

                float baseVal = GetStatValue(stats, Stat);
                _appliedDelta = ModType == ModifierType.Flat ? ModifierValue : baseVal * (ModifierValue / 100f);
                ApplyDelta(stats, Stat, _appliedDelta);

                if (Stat == StatType.MaxHp)
                {
                    Target.NotifyHpChanged();
                }

                Debug.Log($"🔥 [{EffectName}] trên {Target.name} NÂNG CẤP LÊN MỨC CAO HƠN: {Stat} {_appliedDelta:F1}!");
            }
        }
    }

    public override void OnRemove()
    {
        if (Target == null || Target.RuntimeStats == null || Mathf.Approximately(_appliedDelta, 0f)) return;

        var stats = Target.RuntimeStats;
        // Hoàn trả lại chỉ số đã thay đổi
        ApplyDelta(stats, Stat, -_appliedDelta);

        if (Stat == StatType.MaxHp)
        {
            Target.NotifyHpChanged();
        }

        Debug.Log($"⌛ [{EffectName}] trên {Target.name} HẾT HẠN: Hoàn trả {Stat} (Giá trị hiện tại: {GetStatValue(stats, Stat):F1})");
    }

    private float GetStatValue(HeroRuntimeStats stats, StatType stat)
    {
        switch (stat)
        {
            case StatType.MaxHp: return stats.MaxHp;
            case StatType.Atk: return stats.Atk;
            case StatType.Def: return stats.Def;
            case StatType.Speed: return stats.Speed;
            case StatType.CritRate: return stats.CritRate;
            case StatType.CritDamage: return stats.CritDamage;
            default: return 0f;
        }
    }

    private void ApplyDelta(HeroRuntimeStats stats, StatType stat, float delta)
    {
        switch (stat)
        {
            case StatType.MaxHp:
                stats.MaxHp = Mathf.Max(1f, stats.MaxHp + delta);
                if (delta > 0f)
                {
                    // Tăng MaxHP thì tăng cả máu hiện tại tương ứng
                    stats.CurrentHp = Mathf.Min(stats.MaxHp, stats.CurrentHp + delta);
                }
                else
                {
                    // Giảm MaxHP thì giới hạn máu hiện tại không vượt quá MaxHP mới
                    stats.CurrentHp = Mathf.Min(stats.CurrentHp, stats.MaxHp);
                }
                break;
            case StatType.Atk: stats.Atk = Mathf.Max(0f, stats.Atk + delta); break;
            case StatType.Def: stats.Def = Mathf.Max(0f, stats.Def + delta); break;
            case StatType.Speed: stats.Speed = Mathf.Max(1f, stats.Speed + delta); break;
            case StatType.CritRate: stats.CritRate = Mathf.Clamp(stats.CritRate + delta, 0f, 100f); break;
            case StatType.CritDamage: stats.CritDamage = Mathf.Max(100f, stats.CritDamage + delta); break;
        }
    }

    public override string GetDescription()
    {
        if (!string.IsNullOrEmpty(Description)) return Description;
        string statName = Stat switch
        {
            StatType.MaxHp => "HP Tối Đa",
            StatType.Atk => "Tấn Công",
            StatType.Def => "Phòng Thủ",
            StatType.Speed => "Tốc Độ",
            StatType.CritRate => "Tỷ Lệ Bạo Kích",
            StatType.CritDamage => "Sát Thương Bạo Kích",
            _ => Stat.ToString()
        };
        string valStr = ModType == ModifierType.Percent ? $"{ModifierValue:0.#}%" : $"{ModifierValue:0.#}";
        string actionStr = IsDebuff ? "Giảm" : "Tăng";
        string fromStr = (Caster != null && Target != null && Target != Caster) ? $" (từ {Caster.HeroName})" : "";
        return $"{actionStr} {statName} thêm {valStr}{fromStr}.";
    }
}
