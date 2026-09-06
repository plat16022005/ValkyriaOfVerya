using UnityEngine;

/// <summary>
/// [Effect/Defense] Hiệu ứng Khiên Chắn (Shield / Giáp Ảo).
/// <para>
/// Cộng thẳng Giáp Ảo vào <see cref="HeroRuntimeStats.Shield"/> của Target trong <see cref="OnApply"/>.
/// Sát thương nhận vào sẽ tự động trừ vào Giáp Ảo trước khi chạm tới Máu gốc.
/// Khi hết thời gian hiệu lực, lượng giáp ảo tương ứng chưa dùng sẽ tiêu biến.
/// </para>
/// </summary>
public class ShieldStatusEffect : BaseStatusEffect
{
    private readonly float _shieldAmount;
    private float _appliedShield;

    public float ShieldAmount => _shieldAmount;

    public ShieldStatusEffect(string effectId, string effectName, int durationTurns, float shieldAmount, Sprite icon = null)
    {
        EffectId = effectId;
        EffectName = effectName;
        DurationTurns = durationTurns;
        _shieldAmount = Mathf.Max(1f, shieldAmount);
        MaxStacks = 1;
        CurrentStacks = 1;
        IsDebuff = false;
        Icon = icon;
    }

    public override void OnApply()
    {
        if (Target == null || Target.RuntimeStats == null) return;

        _appliedShield = _shieldAmount;
        Target.RuntimeStats.AddShield(_appliedShield);
        Debug.Log($"🛡️ [{EffectName}] CỘNG THẲNG {_appliedShield} Giáp Ảo cho {Target.name}! Tổng Giáp Ảo hiện tại: {Target.RuntimeStats.Shield:F0}");
    }

    public override void OnRefresh(BaseStatusEffect newEffect)
    {
        base.OnRefresh(newEffect);
        if (newEffect is ShieldStatusEffect newShield && Target != null && Target.RuntimeStats != null)
        {
            // Làm mới: Bổ sung thêm lượng giáp ảo mới
            Target.RuntimeStats.AddShield(newShield._shieldAmount);
            _appliedShield += newShield._shieldAmount;
            Debug.Log($"🛡️ [{EffectName}] LÀM MỚI trên {Target.name}! Tổng Giáp Ảo hiện tại: {Target.RuntimeStats.Shield:F0}");
        }
    }

    public override void OnRemove()
    {
        // Khi hết số lượt (DurationTurns <= 0), nếu giáp ảo vẫn còn thì tiêu biến phần chưa dùng
        if (Target == null || Target.RuntimeStats == null) return;

        if (Target.RuntimeStats.Shield > 0f)
        {
            float remainingToDeduct = Mathf.Min(Target.RuntimeStats.Shield, _appliedShield);
            Target.RuntimeStats.SetShield(Target.RuntimeStats.Shield - remainingToDeduct);
            Debug.Log($"⌛ [{EffectName}] HẾT HẠN trên {Target.name}: Tiêu biến {remainingToDeduct:F0} Giáp Ảo còn lại. Giáp Ảo còn lại: {Target.RuntimeStats.Shield:F0}");
        }
    }
}
