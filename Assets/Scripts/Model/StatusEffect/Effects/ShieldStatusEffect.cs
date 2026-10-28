using UnityEngine;

/// <summary>
/// [Effect/Defense] Hiệu ứng Khiên Chắn (Shield / Giáp Ảo) hỗ trợ Đa Khiên Độc Lập (Multi-Shield Architecture).
/// <para>
/// - Mỗi khiên tự quản lý lượng giáp riêng của mình (<see cref="RemainingShield"/>).
/// - Khi nhận sát thương, hệ thống sẽ ưu tiên trừ vào khiên sắp hết hạn trước (Earliest Expiry First).
/// - Khi một khiên hết hạn hoặc bị đánh vỡ, chỉ tiêu biến đúng phần giáp còn lại của chính khiên đó,
///   hoàn toàn không làm ảnh hưởng đến các nguồn khiên khác đang cùng tồn tại trên nhân vật.
/// </para>
/// </summary>
public class ShieldStatusEffect : BaseStatusEffect
{
    private float _initialShield;
    public float InitialShield => _initialShield;
    public float RemainingShield { get; private set; }

    public float ShieldAmount => RemainingShield;

    public ShieldStatusEffect(string effectId, string effectName, int durationTurns, float shieldAmount, Sprite icon = null, string vfxPath = null, EffectVfxSocket socket = EffectVfxSocket.Root)
    {
        EffectId = effectId;
        EffectName = effectName;
        DurationTurns = durationTurns;
        _initialShield = Mathf.Max(1f, shieldAmount);
        RemainingShield = _initialShield;
        MaxStacks = 1;
        CurrentStacks = 1;
        IsDebuff = false;
        Icon = icon;
        VfxPath = vfxPath;
        VfxSocket = socket;
    }

    public override void OnApply()
    {
        if (Target == null || Target.RuntimeStats == null) return;

        RemainingShield = _initialShield;
        Target.RuntimeStats.AddShield(RemainingShield);
        Target.NotifyShieldChanged();
        Debug.Log($"🛡️ [{EffectName}] CỘNG THẲNG {RemainingShield:F0} Giáp Ảo cho {Target.name}! Tổng Giáp Ảo hiện tại: {Target.RuntimeStats.Shield:F0}");
    }

    public override void OnRefresh(BaseStatusEffect newEffect)
    {
        base.OnRefresh(newEffect);
        if (newEffect is ShieldStatusEffect newShield && Target != null && Target.RuntimeStats != null)
        {
            // Làm mới: Bổ sung thêm lượng giáp ảo mới và tăng tổng giáp
            RemainingShield += newShield._initialShield;
            _initialShield += newShield._initialShield;
            Target.RuntimeStats.AddShield(newShield._initialShield);
            Target.NotifyShieldChanged();
            Debug.Log($"🛡️ [{EffectName}] LÀM MỚI trên {Target.name}! Lượng giáp của khiên này: {RemainingShield:F0} | Tổng Giáp Ảo hiện tại: {Target.RuntimeStats.Shield:F0}");
        }
    }

    /// <summary>
    /// Hấp thụ một lượng sát thương vào khiên này.
    /// Trả về lượng sát thương thực tế đã hấp thụ.
    /// </summary>
    public int AbsorbDamage(int damageAmount)
    {
        if (damageAmount <= 0 || RemainingShield <= 0f) return 0;

        int absorbed = Mathf.Min(damageAmount, Mathf.RoundToInt(RemainingShield));
        RemainingShield = Mathf.Max(0f, RemainingShield - absorbed);

        Debug.Log($"🛡️ [{EffectName}] trên {Target.name} hấp thụ {absorbed} sát thương (Giáp của khiên này còn lại: {RemainingShield:F0})");

        return absorbed;
    }

    public override void OnRemove()
    {
        if (Target == null || Target.RuntimeStats == null) return;

        // Chỉ tiêu biến đúng lượng giáp còn lại của chính khiên này
        if (RemainingShield > 0f)
        {
            float remainingToDeduct = Mathf.Min(Target.RuntimeStats.Shield, RemainingShield);
            Target.RuntimeStats.SetShield(Target.RuntimeStats.Shield - remainingToDeduct);
            RemainingShield = 0f;
            Target.NotifyShieldChanged();
            Debug.Log($"⌛ [{EffectName}] HẾT HẠN trên {Target.name}: Tiêu biến {remainingToDeduct:F0} Giáp Ảo của khiên này. Tổng Giáp Ảo còn lại của Tướng: {Target.RuntimeStats.Shield:F0}");
        }
    }

    public override string GetDescription()
    {
        if (!string.IsNullOrEmpty(Description)) return Description;
        string fromStr = (Caster != null && Target != null && Target != Caster) ? $" (từ {Caster.HeroName})" : "";
        return $"Tạo khiên chắn hấp thụ tối đa {RemainingShield:0.#} sát thương{fromStr} (Gốc: {_initialShield:0.#}).";
    }
}
