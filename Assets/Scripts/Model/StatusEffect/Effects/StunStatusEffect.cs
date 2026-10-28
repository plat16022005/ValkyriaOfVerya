using UnityEngine;

/// <summary>
/// [Effect/Control] Hiệu ứng Khống Chế Cứng (Choáng / Đóng Băng / Hóa Đá).
/// <para>
/// Ghi đè <see cref="CanAct"/> trả về false để làm mục tiêu mất lượt hành động.
/// </para>
/// </summary>
public class StunStatusEffect : BaseStatusEffect
{
    public StunStatusEffect(string effectId = "effect_stun", string effectName = "Choáng", int durationTurns = 1, Sprite icon = null, string vfxPath = null, EffectVfxSocket socket = EffectVfxSocket.Chest)
    {
        EffectId = effectId;
        EffectName = effectName;
        DurationTurns = durationTurns;
        MaxStacks = 1;
        CurrentStacks = 1;
        IsDebuff = true;
        Icon = icon;
        VfxPath = vfxPath;
        VfxSocket = socket;
    }

    /// <summary>
    /// Cấm hành động khi đang chịu hiệu ứng Choáng.
    /// </summary>
    public override bool CanAct()
    {
        Debug.Log($"💫 [{EffectName}] {Target.name} đang bị khống chế cứng, MẤT LƯỢT hành động!");
        return false;
    }

    public override string GetDescription()
    {
        if (!string.IsNullOrEmpty(Description)) return Description;
        return "Bị choáng, hoàn toàn không thể thực hiện hành động trong thời gian hiệu lực.";
    }
}
