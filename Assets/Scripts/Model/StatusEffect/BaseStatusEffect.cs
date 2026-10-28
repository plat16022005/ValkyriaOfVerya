using System;
using UnityEngine;

/// <summary>
/// Điểm neo phát VFX trên nhân vật: Root (Gốc chân), Chest (Ngực/Thân), Weapon (Vũ khí/Tay).
/// </summary>
public enum EffectVfxSocket
{
    Root,       // Gốc chân nhân vật (Hào quang Aura, Hồi máu, Vòng ma pháp dưới đất)
    Chest,      // Ngực / thân nhân vật (DoT, Thiêu đốt, Sốc điện, Choáng, Trúng đòn)
    Weapon,     // Vũ khí / bàn tay phải nhân vật (Right Weapon / Main Weapon)
    LeftWeapon, // Vũ khí / bàn tay trái nhân vật (Left Weapon / Dual Wield)
    Head        // Đỉnh đầu nhân vật (Dấu ấn nội tại, Choáng Stun, Biểu cảm, Icon tích tầng)
}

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

    [Tooltip("Mô tả chi tiết tác dụng của hiệu ứng")]
    public string Description { get; set; }

    /// <summary>
    /// Trả về mô tả chi tiết của hiệu ứng để hiển thị trên UI. Các lớp con có thể ghi đè để mô tả động theo chỉ số.
    /// </summary>
    public virtual string GetDescription()
    {
        if (!string.IsNullOrEmpty(Description)) return Description;
        return $"{EffectName} (Còn {DurationTurns} lượt)";
    }

    // ── Đường dẫn VFX phát khi nhận hiệu ứng ────────────────────────────────
    [Tooltip("Đường dẫn Prefab VFX trong Resources phát khi nhận hiệu ứng (VD: 'VFX/Smoke' hoặc 'VFX/VFX_HitSpark_Default')")]
    public string VfxPath { get; set; }

    [Tooltip("Điểm neo phát VFX trên nhân vật: Root (gốc chân), Chest (ngực), Weapon (vũ khí)")]
    public EffectVfxSocket VfxSocket { get; set; } = EffectVfxSocket.Root;

    [Tooltip("Thời gian tồn tại của VFX trước khi tự hủy (mặc định 2 giây). Nếu <= 0 hoặc gắn IsPersistentVfx = true thì VFX sẽ tồn tại vĩnh viễn cho đến khi Effect hết hạn/bị xóa.")]
    public float VfxLifetime { get; set; } = 2.0f;

    [Tooltip("True: VFX bám theo nhân vật suốt thời gian Effect còn hiệu lực, chỉ biến mất khi Effect bị gỡ bỏ.")]
    public bool IsPersistentVfx { get; set; } = false;

    /// <summary>Gán đường dẫn Prefab trong Resources để phát VFX khi nhận hiệu ứng (tự hủy sau lifetime giây nếu > 0, hoặc vĩnh viễn nếu <= 0).</summary>
    public BaseStatusEffect SetVfx(string path, EffectVfxSocket socket = EffectVfxSocket.Root, float lifetime = 2.0f)
    {
        VfxPath = path;
        VfxSocket = socket;
        VfxLifetime = lifetime;
        IsPersistentVfx = lifetime <= 0f;
        return this;
    }

    /// <summary>Gán VFX tồn tại vĩnh viễn cho đến khi Effect bị gỡ bỏ khỏi Hero (Persistent/Loop VFX).</summary>
    public BaseStatusEffect SetPersistentVfx(string path, EffectVfxSocket socket = EffectVfxSocket.Root)
    {
        VfxPath = path;
        VfxSocket = socket;
        VfxLifetime = 0f;
        IsPersistentVfx = true;
        return this;
    }

    // ── Đối Tượng Liên Quan ──────────────────────────────────────────────────
    /// <summary>Tướng đang chịu/sở hữu hiệu ứng này.</summary>
    public HeroCombatController Target { get; private set; }

    /// <summary>Tướng đã thi triển/gán hiệu ứng này lên Target.</summary>
    public HeroCombatController Caster { get; private set; }

    /// <summary>
    /// Tên hiển thị của Caster (người thi triển).
    /// </summary>
    public string CasterName
    {
        get
        {
            if (Caster == null) return "người thi triển";
            if (Target != null && Target == Caster) return "bản thân";
            return !string.IsNullOrEmpty(Caster.HeroName) ? Caster.HeroName : "người thi triển";
        }
    }

    /// <summary>Hiệu ứng đã hết hạn (hết số lượt) hay chưa.</summary>
    public bool IsExpired => DurationTurns <= 0;

    /// <summary>
    /// Nếu true, hiệu ứng sẽ bỏ qua một lần trừ lượt đầu tiên tại OnTurnEnd.
    /// Tự động bật khi Target tự buff cho chính mình (Self-Buff) trong lượt,
    /// tránh việc vừa nhận buff xong đã bị trừ mất 1 lượt ngay khi kết thúc hành động thi triển.
    /// </summary>
    public bool SkipFirstTurnEnd { get; set; } = false;

    /// <summary>
    /// Gắn kết Target và Caster với hiệu ứng này khi được thêm vào Service.
    /// </summary>
    public void Bind(HeroCombatController target, HeroCombatController caster)
    {
        Target = target;
        Caster = caster;

        // Nếu là Buff có lợi và Target tự buff cho chính mình, bỏ qua lần trừ lượt ngay cuối lượt thi triển
        if (!IsDebuff && target != null && target == caster)
        {
            SkipFirstTurnEnd = true;
        }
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
        if (SkipFirstTurnEnd)
        {
            SkipFirstTurnEnd = false;
            return;
        }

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
