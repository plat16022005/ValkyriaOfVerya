using UnityEngine;

/// <summary>
/// [Effect/DoT] Hiệu ứng Gây Sát Thương Theo Lượt (Damage Over Time: Thiêu Đốt, Độc Tố, Chảy Máu).
/// <para>
/// Tự động kích hoạt trừ máu Target ở đầu lượt (<see cref="OnTurnStart"/>).
/// Sát thương tổng = DamagePerTurn * CurrentStacks.
/// </para>
/// </summary>
public class DotStatusEffect : BaseStatusEffect
{
    private readonly float _damagePerTurn;

    public float DamagePerTurn => _damagePerTurn;

    public DotStatusEffect(string effectId, string effectName, int durationTurns, float damagePerTurn, int maxStacks = 3, Sprite icon = null)
    {
        EffectId = effectId;
        EffectName = effectName;
        DurationTurns = durationTurns;
        MaxStacks = maxStacks;
        CurrentStacks = 1;
        _damagePerTurn = damagePerTurn;
        IsDebuff = true;
        Icon = icon;
    }

    /// <summary>
    /// Kích hoạt sát thương DoT ở đầu lượt của Target.
    /// </summary>
    public override void OnTurnStart()
    {
        if (Target == null || Target.IsDead) return;

        int totalDamage = Mathf.RoundToInt(_damagePerTurn * CurrentStacks);
        if (totalDamage <= 0) return;

        Debug.Log($"🔥 [{EffectName}] (x{CurrentStacks} Tầng) giật {totalDamage} Sát thương DoT lên {Target.name}!");

        // Tạo DamageResult DoT (không tính giáp, không chí mạng)
        DamageResult dotResult = new DamageResult(totalDamage, totalDamage, 0, false);
        Target.ReceiveDamage(dotResult, Caster);
    }
}
