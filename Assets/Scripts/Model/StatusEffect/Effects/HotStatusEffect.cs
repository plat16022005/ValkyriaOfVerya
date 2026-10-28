using UnityEngine;

/// <summary>
/// Kiểu công thức tính toán Hồi Máu Theo Lượt (HoT - Heal Over Time).
/// </summary>
public enum HotCalculationType
{
    Flat,                   // Hồi máu cố định mỗi lượt (VD: 150 HP)
    PercentCasterAtk,       // % Sức tấn công (ATK) thời gian thực của Tướng thi triển (Caster)
    PercentTargetMaxHp      // % Máu tối đa (Max HP) của Mục tiêu (Target)
}

/// <summary>
/// [Effect/HoT] Hiệu ứng Hồi Phục Máu Theo Lượt (Heal Over Time / Tái Tạo Sinh Lực).
/// <para>
/// Kích hoạt ở đầu lượt của Target (OnTurnStart) thông qua Target.ReceiveHeal().
/// Hỗ trợ tính theo: Sát thương cơ sở (Flat), % ATK thời gian thực của Caster (VD: 50% ATK của Irina),
/// hoặc % Máu tối đa của mục tiêu.
/// </para>
/// </summary>
public class HotStatusEffect : BaseStatusEffect
{
    public HotCalculationType CalculationType { get; private set; }
    public float ScalingValue { get; private set; }

    // Lưu lại ATK lúc gán hiệu ứng làm dự phòng (fallback) nếu Caster tử trận
    private float _snapshotCasterAtk;

    public float HealPerTurn => ScalingValue;

    /// <summary>
    /// Khởi tạo HoT linh hoạt theo nhiều kiểu tính toán (Flat / % ATK Caster / % HP Target).
    /// </summary>
    public HotStatusEffect(
        string effectId, 
        string effectName, 
        int durationTurns, 
        float scalingValue, 
        HotCalculationType calculationType = HotCalculationType.PercentCasterAtk, 
        int maxStacks = 1, 
        Sprite icon = null,
        string vfxPath = null,
        EffectVfxSocket socket = EffectVfxSocket.Root)
    {
        EffectId = effectId;
        EffectName = effectName;
        DurationTurns = durationTurns;
        ScalingValue = Mathf.Max(0f, scalingValue);
        CalculationType = calculationType;
        MaxStacks = Mathf.Max(1, maxStacks);
        CurrentStacks = 1;
        IsDebuff = false;
        Icon = icon;
        VfxPath = vfxPath;
        VfxSocket = socket;
    }

    public override void OnApply()
    {
        base.OnApply();
        if (Caster != null && Caster.RuntimeStats != null)
        {
            _snapshotCasterAtk = Caster.RuntimeStats.Atk;
        }
    }

    public override void OnRefresh(BaseStatusEffect newEffect)
    {
        base.OnRefresh(newEffect);
        if (newEffect is HotStatusEffect newHot)
        {
            if (newHot.Caster != null && newHot.Caster.RuntimeStats != null)
            {
                _snapshotCasterAtk = newHot.Caster.RuntimeStats.Atk;
            }
        }
    }

    /// <summary>
    /// Kích hoạt hồi máu HoT ở đầu mỗi lượt của Target.
    /// </summary>
    public override void OnTurnStart()
    {
        if (Target == null || Target.IsDead || Target.RuntimeStats == null) return;

        float baseHeal = CalculateBaseHeal();
        int totalHeal = Mathf.RoundToInt(baseHeal * CurrentStacks);

        if (totalHeal <= 0) return;

        int actualHealed = Target.ReceiveHeal(totalHeal, Caster);
        Debug.Log($"💚 [{EffectName}] (Kiểu: {CalculationType}) hồi {actualHealed}/{totalHeal} HP cho {Target.name} ở đầu lượt!");
    }

    /// <summary>
    /// Tính toán lượng hồi máu cơ sở cho 1 tầng theo kiểu công thức được cấu hình.
    /// </summary>
    private float CalculateBaseHeal()
    {
        switch (CalculationType)
        {
            case HotCalculationType.PercentCasterAtk:
                float currentAtk = (Caster != null && Caster.RuntimeStats != null && !Caster.IsDead) 
                    ? Caster.RuntimeStats.Atk 
                    : _snapshotCasterAtk;
                return currentAtk * (ScalingValue / 100f);

            case HotCalculationType.PercentTargetMaxHp:
                return Target.RuntimeStats.MaxHp * (ScalingValue / 100f);

            case HotCalculationType.Flat:
            default:
                return ScalingValue;
        }
    }

    public override string GetDescription()
    {
        if (!string.IsNullOrEmpty(Description)) return Description;
        string healStr = CalculationType switch
        {
            HotCalculationType.PercentCasterAtk => $"{ScalingValue:0.#}% Tấn Công của {CasterName}",
            HotCalculationType.PercentTargetMaxHp => $"{ScalingValue:0.#}% HP Tối Đa mục tiêu",
            _ => $"{ScalingValue:0.#} Máu"
        };
        string stackInfo = MaxStacks > 1 ? $" (Cộng dồn: {CurrentStacks}/{MaxStacks} tầng)" : "";
        string fromStr = (CalculationType == HotCalculationType.Flat && Caster != null && Target != null && Target != Caster) 
            ? $" (từ {Caster.HeroName})" 
            : "";
        return $"Hồi phục {healStr}{fromStr} mỗi khi bắt đầu lượt đi{stackInfo}.";
    }
}
