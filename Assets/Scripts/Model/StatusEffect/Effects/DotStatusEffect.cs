using UnityEngine;

/// <summary>
/// Kiểu công thức tính toán Sát Thương Theo Lượt (DoT).
/// </summary>
public enum DotCalculationType
{
    Flat,                   // Sát thương cố định mỗi lượt (VD: 150 dmg)
    PercentCasterAtk,       // % Sức tấn công (ATK) thời gian thực của Tướng thi triển (Caster)
    PercentTargetMaxHp,     // % Máu tối đa (Max HP) của Mục tiêu (Target)
    PercentTargetCurrentHp  // % Máu hiện tại (Current HP) của Mục tiêu (Target)
}

/// <summary>
/// Hệ nguyên tố của DoT, quyết định màu số sát thương mặc định.
/// </summary>
public enum DotElement
{
    None,       // Không đổi màu (dùng màu sát thương thường)
    Fire,       // Thiêu đốt - Đỏ
    Lightning,  // Giật điện - Tím
    Poison,     // Độc - Xanh lá
    Bleed,      // Chảy máu - Đỏ sẫm
    Ice         // Băng - Xanh dương nhạt
}

/// <summary>
/// [Effect/DoT] Hiệu ứng Gây Sát Thương Theo Lượt (Damage Over Time: Thiêu Đốt, Độc Tố, Chảy Máu).
/// <para>
/// Hỗ trợ cả tính theo Sát thương cố định (Flat), % ATK thời gian thực (Dynamic Real-time),
/// hoặc % Máu tối đa của mục tiêu (Max HP % Burn).
/// Sát thương mỗi lượt = (Sát thương cơ sở) * CurrentStacks.
/// </para>
/// </summary>
public class DotStatusEffect : BaseStatusEffect
{
    public DotCalculationType CalculationType { get; private set; }
    public float ScalingValue { get; private set; }
    public DotElement Element { get; private set; }

    /// <summary>Màu riêng đạp lên màu theo Element (nếu gán). Đặt qua <see cref="SetTextColor"/>.</summary>
    private Color? _customTextColor;

    /// <summary>Màu hiển thị số sát thương của DoT này; null nếu dùng màu mặc định.</summary>
    public Color? DamageTextColor => _customTextColor ?? GetElementColor(Element);

    public DotStatusEffect SetElement(DotElement element)
    {
        Element = element;
        return this;
    }

    public DotStatusEffect SetTextColor(Color color)
    {
        _customTextColor = color;
        return this;
    }

    private static Color? GetElementColor(DotElement element)
    {
        switch (element)
        {
            case DotElement.Fire:      return new Color(1f, 0.15f, 0.1f, 1f);
            case DotElement.Lightning: return new Color(0.7f, 0.3f, 1f, 1f);
            case DotElement.Poison:    return new Color(0.12f, 0.55f, 0.12f, 1f); // Xanh lá đậm (Dark Forest Green)
            case DotElement.Bleed:     return new Color(0.7f, 0.05f, 0.1f, 1f);
            case DotElement.Ice:       return new Color(0.5f, 0.85f, 1f, 1f);
            default:                   return null;
        }
    }

    // Lưu lại ATK lúc gán hiệu ứng làm dự phòng (fallback) nếu Caster tử trận
    private float _snapshotCasterAtk;

    public float DamagePerTurn => ScalingValue;

    /// <summary>
    /// Khởi tạo DoT với giá trị cố định (Flat Damage).
    /// </summary>
    public DotStatusEffect(string effectId, string effectName, int durationTurns, float damagePerTurn, int maxStacks = 3, Sprite icon = null)
        : this(effectId, effectName, durationTurns, damagePerTurn, DotCalculationType.Flat, maxStacks, icon)
    {
    }

    /// <summary>
    /// Khởi tạo DoT linh hoạt theo nhiều kiểu tính toán (Flat / % ATK Caster / % HP Target).
    /// </summary>
    public DotStatusEffect(
        string effectId, 
        string effectName, 
        int durationTurns, 
        float scalingValue, 
        DotCalculationType calculationType, 
        int maxStacks = 3, 
        Sprite icon = null,
        DotElement element = DotElement.None,
        string vfxPath = null,
        EffectVfxSocket socket = EffectVfxSocket.Chest)
    {
        EffectId = effectId;
        EffectName = effectName;
        DurationTurns = durationTurns;
        ScalingValue = Mathf.Max(0f, scalingValue);
        CalculationType = calculationType;
        MaxStacks = Mathf.Max(1, maxStacks);
        CurrentStacks = 1;
        IsDebuff = true;
        Icon = icon;
        Element = element;
        VfxPath = vfxPath;
        VfxSocket = socket;
    }

    public override void OnApply()
    {
        base.OnApply();
        // Ghi nhận chỉ số ATK ban đầu của Caster
        if (Caster != null && Caster.RuntimeStats != null)
        {
            _snapshotCasterAtk = Caster.RuntimeStats.Atk;
        }
    }

    public override void OnRefresh(BaseStatusEffect newEffect)
    {
        base.OnRefresh(newEffect);
        if (newEffect is DotStatusEffect newDot)
        {
            // Cập nhật lại snapshot mới nhất nếu có
            if (newDot.Caster != null && newDot.Caster.RuntimeStats != null)
            {
                _snapshotCasterAtk = newDot.Caster.RuntimeStats.Atk;
            }
        }
    }

    /// <summary>
    /// Kích hoạt sát thương DoT ở đầu lượt của Target.
    /// </summary>
    public override void OnTurnStart()
    {
        if (Target == null || Target.IsDead || Target.RuntimeStats == null) return;

        float baseDamage = CalculateBaseDamage();
        int totalDamage = Mathf.RoundToInt(baseDamage * CurrentStacks);

        if (totalDamage <= 0) return;

        Debug.Log($"🔥 [{EffectName}] (x{CurrentStacks} Tầng - Kiểu: {CalculationType}) giật {totalDamage} Sát thương DoT lên {Target.name}!");

        // Tạo DamageResult DoT (không tính giáp DEF, không chí mạng, không sạc nộ)
        DamageResult dotResult = new DamageResult(totalDamage, totalDamage, 0, false);
        Color? textColor = DamageTextColor;
        if (textColor.HasValue) dotResult = dotResult.WithTextColor(textColor.Value);
        Target.ReceiveDamage(dotResult, Caster, gainRage: false);
    }

    /// <summary>
    /// Tính toán sát thương cơ sở cho 1 tầng theo kiểu công thức được cấu hình.
    /// </summary>
    private float CalculateBaseDamage()
    {
        switch (CalculationType)
        {
            case DotCalculationType.PercentCasterAtk:
                // Lấy ATK thời gian thực của Caster (nếu Caster còn sống), hoặc fallback về snapshot ban đầu
                float currentAtk = (Caster != null && Caster.RuntimeStats != null && !Caster.IsDead) 
                    ? Caster.RuntimeStats.Atk 
                    : _snapshotCasterAtk;
                return currentAtk * (ScalingValue / 100f);

            case DotCalculationType.PercentTargetMaxHp:
                // Tính theo % Máu Tối Đa của mục tiêu (Rút máu Tanker)
                return Target.RuntimeStats.MaxHp * (ScalingValue / 100f);

            case DotCalculationType.PercentTargetCurrentHp:
                // Tính theo % Máu Hiện Tại của mục tiêu
                return Target.RuntimeStats.CurrentHp * (ScalingValue / 100f);

            case DotCalculationType.Flat:
            default:
                return ScalingValue;
        }
    }

    public override string GetDescription()
    {
        if (!string.IsNullOrEmpty(Description)) return Description;
        string elemStr = Element switch
        {
            DotElement.Fire => "Hỏa",
            DotElement.Lightning => "Lôi",
            DotElement.Poison => "Độc",
            DotElement.Bleed => "Chảy Máu",
            DotElement.Ice => "Băng",
            _ => ""
        };
        string elemPart = string.IsNullOrEmpty(elemStr) ? "" : $" ({elemStr})";
        string dmgStr = CalculationType switch
        {
            DotCalculationType.PercentCasterAtk => $"{ScalingValue:0.#}% Tấn Công của {CasterName}",
            DotCalculationType.PercentTargetMaxHp => $"{ScalingValue:0.#}% HP Tối Đa mục tiêu",
            DotCalculationType.PercentTargetCurrentHp => $"{ScalingValue:0.#}% HP Hiện Tại mục tiêu",
            _ => $"{ScalingValue:0.#} sát thương"
        };
        string stackInfo = MaxStacks > 1 ? $" (Cộng dồn: {CurrentStacks}/{MaxStacks} tầng)" : "";
        string fromStr = (CalculationType == DotCalculationType.Flat && Caster != null && Target != null && Target != Caster)
            ? $" từ {Caster.HeroName}"
            : "";
        return $"Gây {dmgStr}{elemPart}{fromStr} mỗi khi bắt đầu lượt đi{stackInfo}.";
    }
}
