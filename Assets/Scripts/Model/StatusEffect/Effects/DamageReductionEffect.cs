using UnityEngine;

/// <summary>
/// [Effect/Defense] Hiệu ứng Giảm Sát Thương Nhận Vào (Damage Reduction Buff).
/// <para>
/// Can thiệp trực tiếp vào <see cref="BaseStatusEffect.OnTakeDamage"/> để giảm sát thương nhận vào
/// theo Tỷ lệ % (<see cref="ModifierType.Percent"/>) hoặc Giá trị cố định (<see cref="ModifierType.Flat"/>).
/// </para>
/// </summary>
public class DamageReductionEffect : BaseStatusEffect
{
    public ModifierType ReductionType { get; private set; }
    public float ReductionValue { get; private set; }

    public DamageReductionEffect(
        string effectId,
        string effectName,
        int durationTurns,
        float reductionValue,
        ModifierType reductionType = ModifierType.Percent,
        Sprite icon = null)
    {
        EffectId = effectId;
        EffectName = effectName;
        DurationTurns = durationTurns;
        ReductionValue = Mathf.Max(0f, reductionValue);
        ReductionType = reductionType;
        MaxStacks = 1;
        CurrentStacks = 1;
        IsDebuff = false; // Đây là Buff phòng ngự có lợi
        Icon = icon;
    }

    /// <summary>
    /// Can thiệp và giảm trừ trực tiếp sát thương nhận vào trước khi trừ Máu & Giáp Ảo.
    /// </summary>
    public override void OnTakeDamage(ref DamageResult damage, HeroCombatController attacker)
    {
        if (damage.FinalDamage <= 0) return;

        int reducedAmount = 0;

        if (ReductionType == ModifierType.Percent)
        {
            // Giảm theo % (VD: 30% sát thương nhận vào)
            float percent = Mathf.Clamp(ReductionValue, 0f, 100f);
            reducedAmount = Mathf.RoundToInt(damage.FinalDamage * (percent / 100f));
        }
        else
        {
            // Giảm theo điểm cố định (VD: Giảm 50 sát thương)
            reducedAmount = Mathf.RoundToInt(ReductionValue);
        }

        reducedAmount = Mathf.Clamp(reducedAmount, 0, damage.FinalDamage);

        // Cập nhật lại DamageResult
        damage.FinalDamage -= reducedAmount;
        damage.MitigatedDamage += reducedAmount;

        string attackerName = attacker != null ? attacker.name : "Ngoại cảnh";
        Debug.Log($"🛡️ [{EffectName}] trên {Target.name} đã giảm bớt {reducedAmount} sát thương từ {attackerName}! (Sát thương thực nhận còn: {damage.FinalDamage})");
    }

    /// <summary>
    /// Khi nhận lại cùng hiệu ứng: Làm mới số lượt và tự động nâng cấp nếu hiệu ứng mới giảm mạnh hơn.
    /// </summary>
    public override void OnRefresh(BaseStatusEffect newEffect)
    {
        base.OnRefresh(newEffect);

        if (newEffect is DamageReductionEffect newDmgRed)
        {
            if (newDmgRed.ReductionValue > ReductionValue)
            {
                ReductionValue = newDmgRed.ReductionValue;
                ReductionType = newDmgRed.ReductionType;
                Debug.Log($"✨ [{EffectName}] trên {Target.name} được NÂNG CẤP mức giảm sát thương lên {ReductionValue} (Loại: {ReductionType})!");
            }
        }
    }

    public override string GetDescription()
    {
        if (!string.IsNullOrEmpty(Description)) return Description;
        string redStr = ReductionType == ModifierType.Percent ? $"{ReductionValue:0.#}%" : $"{ReductionValue:0.#}";
        return $"Giảm {redStr} mọi sát thương phải gánh chịu.";
    }
}
