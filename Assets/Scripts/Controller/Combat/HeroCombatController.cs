using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối luồng chiến đấu của một Tướng trong trận đấu.
/// <para>
/// - Nắm giữ Model (<see cref="HeroStats"/>, <see cref="HeroRuntimeStats"/>).
/// - Nắm giữ và ủy thác logic kỹ năng cho <see cref="ISkillService"/>.
/// - Quản lý vị trí trận hình (<see cref="GridRow"/>, <see cref="GridColumn"/>).
/// - Bắn C# Events cho tầng View / UI / Animation đăng ký lắng nghe.
/// </para>
/// </summary>
public class HeroCombatController : MonoBehaviour
{
    [Header("── Base Configuration ───────────────────")]
    [Tooltip("Dữ liệu cấu hình chỉ số cơ bản của Tướng")]
    [SerializeField] private HeroStats baseStats;

    [Header("── Vị Trí Trận Hình (Formation) ───────────")]
    [Tooltip("Hàng ngang: 0 = Hàng Trước, 1 = Hàng Sau")]
    public int GridRow = 0;

    [Tooltip("Cột dọc: 0 = Cột Trái, 1 = Cột Giữa, 2 = Cột Phải")]
    public int GridColumn = 0;

    // ── Runtime Model & Services ─────────────────────────────────────────────
    public HeroRuntimeStats RuntimeStats { get; private set; }
    public ISkillService SkillService { get; private set; }
    public ISkillPointService SkillPointService { get; private set; }
    public IStatusEffectService EffectService { get; private set; }

    public bool IsDead => RuntimeStats != null && RuntimeStats.IsDead;
    public bool CanUnleashUltimate => SkillService != null ? SkillService.CanCastUltimate() : (RuntimeStats != null && RageService.CanUnleashUltimate(RuntimeStats.CurrentRage, RuntimeStats.MaxRage));
    public bool CanCastActiveSkill => SkillService != null && SkillService.CanCastActiveSkill();

    // ── C# Events (Dành cho View / UI / Animation) ───────────────────────────
    /// <summary>Bắn ra khi Máu thay đổi: (CurrentHp, MaxHp).</summary>
    public event Action<float, float> OnHpChanged;

    /// <summary>Bắn ra khi Giáp Ảo (Shield) thay đổi: (CurrentShield).</summary>
    public event Action<float> OnShieldChanged;

    /// <summary>Bắn ra khi Nộ Khí thay đổi: (CurrentRage, MaxRage).</summary>
    public event Action<float, float> OnRageChanged;

    /// <summary>Bắn ra khi nhận đòn từ kẻ địch: (DamageResult, Attacker).</summary>
    public event Action<DamageResult, HeroCombatController> OnTakeHit;

    /// <summary>Bắn ra khi được hồi máu: (ActualHealed, Healer).</summary>
    public event Action<int, HeroCombatController> OnHealed;

    /// <summary>Bắn ra khi thực hiện đòn tấn công thông thường: (Target, DamageResult).</summary>
    public event Action<HeroCombatController, DamageResult> OnAttackPerformed;

    /// <summary>Bắn ra khi thi triển bất kỳ kỹ năng nào: (SkillResult).</summary>
    public event Action<SkillResult> OnSkillExecuted;

    /// <summary>Bắn ra khi Nộ Khí đạt >= 100 (Sẵn sàng xả Tuyệt Kỹ).</summary>
    public event Action OnUltimateReady;

    /// <summary>Bắn ra khi xả Tuyệt Kỹ: (Target).</summary>
    public event Action<HeroCombatController> OnUltimateUnleashed;

    /// <summary>Bắn ra khi Tướng bị tiêu diệt.</summary>
    public event Action<HeroCombatController> OnDied;

    // ─────────────────────────────────────────────────────────────────────────
    private void Awake()
    {
        if (baseStats != null && RuntimeStats == null)
        {
            Initialize(baseStats);
        }
    }

    /// <summary>
    /// Khởi tạo chỉ số thời gian thực và nạp Service kỹ năng cho Tướng.
    /// </summary>
    public void Initialize(HeroStats stats, UserHeroData userData = null, ISkillPointService pointService = null)
    {
        baseStats = stats;
        RuntimeStats = HeroStatService.CreateRuntimeStats(baseStats, userData);
        SkillPointService = pointService ?? new SkillPointService();
        EffectService = new StatusEffectService(this);

        // Khởi tạo Service Kỹ năng thông qua Factory
        SkillService = SkillServiceFactory.Create(stats);
        SkillService.Initialize(this, stats != null ? stats.HeroSkillConfig : null, SkillPointService);

        OnHpChanged?.Invoke(RuntimeStats.CurrentHp, RuntimeStats.MaxHp);
        OnShieldChanged?.Invoke(RuntimeStats.Shield);
        OnRageChanged?.Invoke(RuntimeStats.CurrentRage, RuntimeStats.MaxRage);
    }

    // ── VÒNG ĐỜI TRẬN ĐẤU & HIỆU ỨNG (COMBAT LIFECYCLE & STATUS EFFECTS) ─────

    /// <summary>
    /// Gọi bởi Turn Manager ngay khi VÀO TRẬN ĐẤU (trước khi tính toán thứ tự lượt).
    /// Kích hoạt các nội tại đầu trận: Tăng tốc độ, tạo khiên khởi đầu, hào quang (Aura)...
    /// </summary>
    public void OnCombatStart(List<HeroCombatController> allAllies = null, List<HeroCombatController> allEnemies = null)
    {
        if (IsDead) return;
        SkillService?.OnCombatStart(allAllies, allEnemies);
    }

    /// <summary>
    /// Gọi bởi Turn Manager khi tới lượt của Hero này.
    /// Kích hoạt DoT/HoT đầu lượt, kiểm tra nếu chết hoặc bị khống chế (Choáng) thì trả về false (Mất lượt).
    /// </summary>
    public bool OnTurnStart()
    {
        if (IsDead) return false;

        // 1. Kích hoạt hiệu ứng đầu lượt (DoT trừ máu, HoT hồi phục)
        EffectService?.TriggerTurnStart();

        // 2. Nếu tử trận do DoT đầu lượt -> Kết thúc lượt
        if (IsDead) return false;

        // 3. Kiểm tra quyền hành động (Stun, Freeze...)
        bool canAct = EffectService == null || EffectService.CanAct();
        return canAct;
    }

    /// <summary>
    /// Gọi bởi Turn Manager sau khi Hero hoàn thành hành động.
    /// Giảm số lượt hiệu lực và dọn dẹp các hiệu ứng đã hết hạn.
    /// </summary>
    public void OnTurnEnd()
    {
        if (IsDead) return;
        EffectService?.TriggerTurnEnd();
    }

    /// <summary>
    /// Gán một hiệu ứng trạng thái lên Hero này.
    /// </summary>
    public void ApplyEffect(BaseStatusEffect effect, HeroCombatController caster = null)
    {
        EffectService?.ApplyEffect(effect, caster ?? this);
    }

    // ── KỸ NĂNG THEO KIẾN TRÚC SKILL SERVICE ──────────────────────────────────

    /// <summary>
    /// Thi triển Đánh Thường (+1 PointSkill, +25 Nộ cá nhân).
    /// </summary>
    public SkillResult CastNormalAttack(
        HeroCombatController target, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (SkillService == null) return SkillResult.Failed("SkillService chưa được khởi tạo!");

        SkillResult result = SkillService.ExecuteNormalAttack(target, allAllies, allEnemies);
        if (result.IsSuccess)
        {
            GainRageOnAttack(); // ← tập trung tại đây, SkillService không cần gọi AddRage nữa
            OnSkillExecuted?.Invoke(result);
        }
        return result;
    }

    /// <summary>
    /// Thi triển Kỹ Năng Đặc Biệt / Chiến Kỹ (-1 PointSkill, +25 Nộ cá nhân).
    /// </summary>
    public SkillResult CastActiveSkill(
        HeroCombatController target, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (SkillService == null) return SkillResult.Failed("SkillService chưa được khởi tạo!");

        SkillResult result = SkillService.ExecuteActiveSkill(target, allAllies, allEnemies);
        if (result.IsSuccess)
        {
            GainRageOnAttack(); // ← tập trung tại đây, SkillService không cần gọi AddRage nữa
            OnSkillExecuted?.Invoke(result);
        }
        return result;
    }

    /// <summary>
    /// Thi triển Tuyệt Kỹ khi Nộ Khí >= 100 (-100 Nộ cá nhân).
    /// </summary>
    public SkillResult CastUltimate(
        HeroCombatController target, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (SkillService == null) return SkillResult.Failed("SkillService chưa được khởi tạo!");

        SkillResult result = SkillService.ExecuteUltimateSkill(target, allAllies, allEnemies);
        if (result.IsSuccess)
        {
            OnUltimateUnleashed?.Invoke(target);
            OnSkillExecuted?.Invoke(result);
        }
        return result;
    }

    /// <summary>
    /// Kích hoạt kiểm tra Nội Tại của Tướng.
    /// </summary>
    public void TriggerPassive(
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        SkillService?.ApplyPassiveSkill(allAllies, allEnemies);
    }

    // ── NHẬN SÁT THƯƠNG & HỒI MÁU ───────────────────────────────────────────

    /// <summary>
    /// Nhận sát thương từ kẻ địch và tự động nạp +15 Nộ khi bị trúng đòn.
    /// </summary>
    public void ReceiveDamage(DamageResult damageResult, HeroCombatController attacker)
    {
        if (IsDead) return;

        // 1. Cho phép các hiệu ứng phòng thủ (Khiên chắn...) can thiệp và hấp thụ sát thương
        EffectService?.ModifyIncomingDamage(ref damageResult, attacker);

        // 2. Trừ máu & giáp ảo thời gian thực (TakeDamage tự động trừ vào Giáp ảo trước)
        RuntimeStats.TakeDamage(damageResult.FinalDamage);
        OnHpChanged?.Invoke(RuntimeStats.CurrentHp, RuntimeStats.MaxHp);
        OnShieldChanged?.Invoke(RuntimeStats.Shield);
        OnTakeHit?.Invoke(damageResult, attacker);

        // 3. Tích lũy +15 Nộ Khí khi bị đánh
        if (!RuntimeStats.IsDead)
        {
            float oldRage = RuntimeStats.CurrentRage;
            RuntimeStats.SetRage(RageService.CalculateRageOnHitTaken(oldRage, RuntimeStats.MaxRage));

            NotifyRageChanged();

            // Tự động kiểm tra kích hoạt nội tại khi tụt máu
            SkillService?.ApplyPassiveSkill();
        }
        else
        {
            EffectService?.ClearAllEffects();
            OnDied?.Invoke(this);
        }
    }

    /// <summary>
    /// Cộng thêm Giáp Ảo (Khiên Chắn) cho Tướng và thông báo tới UI.
    /// </summary>
    public void AddShield(float amount)
    {
        if (IsDead || amount <= 0f) return;

        RuntimeStats.AddShield(amount);
        OnShieldChanged?.Invoke(RuntimeStats.Shield);
    }

    /// <summary>
    /// Nhận hồi máu từ bản thân hoặc đồng đội.
    /// </summary>
    public int ReceiveHeal(int healAmount, HeroCombatController healer)
    {
        if (IsDead || healAmount <= 0) return 0;

        int actualHealed = RuntimeStats.Heal(healAmount);
        OnHpChanged?.Invoke(RuntimeStats.CurrentHp, RuntimeStats.MaxHp);
        OnHealed?.Invoke(actualHealed, healer);

        return actualHealed;
    }

    /// <summary>
    /// Nhận nạp Nộ Khí từ đồng đội hoặc kỹ năng hỗ trợ (VD: Tingyun nạp nộ cho DPS).
    /// </summary>
    public float ReceiveRage(float amount, HeroCombatController source = null)
    {
        if (IsDead || RuntimeStats == null || amount <= 0f) return 0f;

        float oldRage = RuntimeStats.CurrentRage;
        float newRage = Mathf.Min(RuntimeStats.MaxRage, oldRage + amount);
        RuntimeStats.SetRage(newRage);
        NotifyRageChanged();

        float actualGained = newRage - oldRage;
        return actualGained;
    }

    /// <summary>
    /// Thông báo cập nhật Máu tới UI khi MaxHp thay đổi từ Buff/Debuff.
    /// </summary>
    public void NotifyHpChanged()
    {
        if (RuntimeStats == null) return;
        OnHpChanged?.Invoke(RuntimeStats.CurrentHp, RuntimeStats.MaxHp);
    }

    /// <summary>
    /// Trừ Nộ Khí trực tiếp khi bị đòn đánh cắt nộ hoặc hút nộ.
    /// </summary>
    public float ReduceRage(float amount)
    {
        if (IsDead || RuntimeStats == null || amount <= 0f) return 0f;

        float oldRage = RuntimeStats.CurrentRage;
        float newRage = Mathf.Max(0f, oldRage - amount);
        RuntimeStats.SetRage(newRage);
        NotifyRageChanged();

        return oldRage - newRage;
    }

    /// <summary>
    /// Thông báo cập nhật Nộ Khí và kiểm tra sẵn sàng Tuyệt Kỹ.
    /// </summary>
    public void NotifyRageChanged()
    {
        if (RuntimeStats == null) return;

        OnRageChanged?.Invoke(RuntimeStats.CurrentRage, RuntimeStats.MaxRage);
        if (CanUnleashUltimate)
        {
            OnUltimateReady?.Invoke();
        }
    }

    /// <summary>
    /// Cộng +<see cref="RageService.RAGE_PER_ATTACK"/> Nộ Khí sau khi thực hiện một đòn tấn công thành công.
    /// Được gọi tập trung bởi <see cref="CastNormalAttack"/> và <see cref="CastActiveSkill"/> —
    /// SkillService không cần tự gọi AddRage nữa.
    /// </summary>
    private void GainRageOnAttack()
    {
        if (RuntimeStats == null || IsDead) return;
        RuntimeStats.SetRage(
            RageService.CalculateRageOnAttack(RuntimeStats.CurrentRage, RuntimeStats.MaxRage));
        NotifyRageChanged();
    }

    // ── TƯƠNG THÍCH NGƯỢC (LEGACY METHODS) ──────────────────────────────────

    /// <summary>
    /// Thực hiện đòn tấn công thông thường trực tiếp (tương thích ngược).
    /// </summary>
    public DamageResult PerformAttack(HeroCombatController target, float skillMultiplier = 1.0f)
    {
        if (IsDead || target == null || target.IsDead) return default;

        DamageResult result = DamageCalculator.Instance.CalculateDamage(RuntimeStats, target.RuntimeStats, skillMultiplier);
        target.ReceiveDamage(result, this);

        float oldRage = RuntimeStats.CurrentRage;
        RuntimeStats.SetRage(RageService.CalculateRageOnAttack(oldRage, RuntimeStats.MaxRage));
        NotifyRageChanged();

        OnAttackPerformed?.Invoke(target, result);
        return result;
    }

    /// <summary>
    /// Xả chiêu thức Tuyệt Kỹ trực tiếp (tương thích ngược).
    /// </summary>
    public bool UnleashUltimate(HeroCombatController target, float ultimateMultiplier = 2.5f)
    {
        if (!CanUnleashUltimate || target == null || target.IsDead) return false;

        RuntimeStats.SetRage(RageService.ConsumeRageForUltimate(RuntimeStats.CurrentRage, RageService.RAGE_ULTIMATE_THRESHOLD));
        NotifyRageChanged();
        OnUltimateUnleashed?.Invoke(target);

        DamageResult result = DamageCalculator.Instance.CalculateDamage(RuntimeStats, target.RuntimeStats, ultimateMultiplier);
        target.ReceiveDamage(result, this);

        OnAttackPerformed?.Invoke(target, result);
        return true;
    }
}
