using System;
using UnityEngine;

/// <summary>
/// [Model/Base] Lớp cha trừu tượng cho tất cả các Hiệu Ứng Trạng Thái (Status Effect / Buff / Debuff / DoT).
/// <para>
/// Cung cấp toàn bộ Vòng Đời (Lifecycle Hooks) để các lớp con kế thừa tự do ghi đè (Override)
/// các logic đặc biệt như: Trừ máu theo lượt, Khống chế mất lượt, Khiên chắn, Tăng/Giảm chỉ số...
/// </para>
/// </summary>
public abstract class BaseStatusEffect
{
    // ── Thuộc Tính Định Danh & Cấu Hình ──────────────────────────────────────
    [Tooltip("Mã định danh duy nhất của hiệu ứng (VD: effect_burn_hitomi, effect_stun)")]
    public string EffectId { get; protected set; }

    [Tooltip("Tên hiển thị của hiệu ứng trên UI")]
    public string EffectName { get; protected set; }

    [Tooltip("Số lượt còn hiệu lực (Đếm theo lượt của Target)")]
    public int DurationTurns { get; set; }

    [Tooltip("Số tầng cộng dồn tối đa")]
    public int MaxStacks { get; protected set; } = 1;

    [Tooltip("Số tầng cộng dồn hiện tại")]
    public int CurrentStacks { get; set; } = 1;

    [Tooltip("Hiệu ứng bất lợi (Debuff) hay có lợi (Buff)")]
    public bool IsDebuff { get; protected set; } = true;

    [Tooltip("Icon hiển thị trên thanh máu / UI")]
    public Sprite Icon { get; protected set; }

    // ── Đối Tượng Liên Quan ──────────────────────────────────────────────────
    /// <summary>Tướng đang chịu/sở hữu hiệu ứng này.</summary>
    public HeroCombatController Target { get; private set; }

    /// <summary>Tướng đã thi triển/gán hiệu ứng này lên Target.</summary>
    public HeroCombatController Caster { get; private set; }

    /// <summary>Hiệu ứng đã hết hạn (hết số lượt) hay chưa.</summary>
    public bool IsExpired => DurationTurns <= 0;

    /// <summary>
    /// Gắn kết Target và Caster với hiệu ứng này khi được thêm vào Service.
    /// </summary>
    public void Bind(HeroCombatController target, HeroCombatController caster)
    {
        Target = target;
        Caster = caster;
    }

    // ── CÁC VÒNG ĐỜI (LIFECYCLE HOOKS) CHO LỚP CON GHI ĐÈ ────────────────────

    /// <summary>
    /// Kích hoạt NGAY KHI hiệu ứng được áp dụng lần đầu lên Target.
    /// Thích hợp để: Buff/Debuff chỉ số, khởi tạo khiên, kích hoạt hiệu ứng hình ảnh.
    /// </summary>
    public virtual void OnApply() { }

    /// <summary>
    /// Kích hoạt khi Target BỊ DÍNH LẠI hiệu ứng có cùng EffectId.
    /// Mặc định: Làm mới lại số lượt (Refresh Duration) và tăng tầng cộng dồn nếu chưa max.
    /// </summary>
    public virtual void OnRefresh(BaseStatusEffect newEffect)
    {
        DurationTurns = Mathf.Max(DurationTurns, newEffect.DurationTurns);
        if (CurrentStacks < MaxStacks)
        {
            CurrentStacks++;
        }
    }

    /// <summary>
    /// Kích hoạt khi BẮT ĐẦU lượt của Target (OnTurnStart).
    /// Thích hợp cho: Sát thương theo lượt DoT (Burn, Poison, Bleed) hoặc Hồi máu theo lượt HoT.
    /// </summary>
    public virtual void OnTurnStart() { }

    /// <summary>
    /// Kích hoạt khi KẾT THÚC lượt của Target (OnTurnEnd).
    /// Mặc định: Giảm 1 lượt thời gian hiệu lực.
    /// </summary>
    public virtual void OnTurnEnd()
    {
        DurationTurns--;
    }

    /// <summary>
    /// Kiểm tra xem Target có được phép thực hiện hành động trong lượt này hay không.
    /// Mặc định trả về true (Cho phép). Các hiệu ứng khống chế (Choáng, Đóng băng, Hóa đá) sẽ ghi đè trả về false.
    /// </summary>
    public virtual bool CanAct() => true;

    /// <summary>
    /// Kích hoạt trước khi Target nhận sát thương từ một đòn đánh.
    /// Cho phép sửa đổi kết quả sát thương (VD: Khiên chắn giảm dame, Giáp gai phản đòn, Bất tử...).
    /// </summary>
    public virtual void OnTakeDamage(ref DamageResult damage, HeroCombatController attacker) { }

    /// <summary>
    /// Kích hoạt khi Target thực hiện một đòn tấn công vào kẻ địch.
    /// Thích hợp cho: Hút máu (Lifesteal), Đòn đánh kèm hiệu ứng phụ...
    /// </summary>
    public virtual void OnAttack(HeroCombatController target, DamageResult damage) { }

    /// <summary>
    /// Kích hoạt khi hiệu ứng HẾT HẠN hoặc BỊ THANH TẨY (Xóa bỏ).
    /// Thích hợp để: Hoàn trả lại chỉ số đã buff/debuff trước đó, nổ sát thương kết thúc...
    /// </summary>
    public virtual void OnRemove() { }
}
