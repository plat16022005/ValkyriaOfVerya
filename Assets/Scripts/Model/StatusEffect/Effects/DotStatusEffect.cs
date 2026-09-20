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
        Sprite icon = null)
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

        // Tạo DamageResult DoT (không tính giáp DEF, không chí mạng)
        DamageResult dotResult = new DamageResult(totalDamage, totalDamage, 0, false);
        Target.ReceiveDamage(dotResult, Caster);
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
}
