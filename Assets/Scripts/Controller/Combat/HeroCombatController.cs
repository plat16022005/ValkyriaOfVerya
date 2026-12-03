using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối luồng chiến đấu của một Tướng trong trận đấu.
/// <para>
/// - Nắm giữ Model (<see cref="HeroStats"/>, <see cref="HeroRuntimeStats"/>).
/// - Nắm giữ và ủy thác logic kỹ năng cho <see cref="ISkillService"/>.
/// - Quản lý vị trí trận hình (<see cref="GridRow"/>, <see cref="GridColumn"/>).
/// - Bắn C# Events cho tầng View / UI / Animation đăng ký lắng nghe.
/// - Điều phối gây sát thương đúng Frame hoạt ảnh (<see cref="HeroCombatAnimationView"/>).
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

    [Tooltip("Phe của Tướng: Phe Ta (Ally) hoặc Phe Địch (Enemy)")]
    public TeamSide Team = TeamSide.Ally;

    [Header("── Sát Thương Theo Frame (Hit Frame Damage) ─────")]
    [Tooltip("Bật: Gây sát thương chuẩn xác tại frame có sự kiện OnAnimHit trên timeline hoạt ảnh.\nTắt: Trừ máu tức thì ngay khi bấm chiêu.")]
    [SerializeField] private bool useHitFrameDamage = true;

    // ── Runtime Model & Services ─────────────────────────────────────────────
    public HeroRuntimeStats RuntimeStats { get; private set; }
    public ISkillService SkillService { get; private set; }
    public ISkillPointService SkillPointService { get; private set; }
    public IStatusEffectService EffectService { get; private set; }

    public bool IsDead => RuntimeStats != null && RuntimeStats.IsDead;
    public bool IsInCombat { get; private set; }

    /// <summary>Kiểm tra Tướng còn sống và không bị dính bất kỳ hiệu ứng khống chế cứng nào (Choáng, Đóng băng...).</summary>
    public bool CanAct => !IsDead && (EffectService == null || EffectService.CanAct());

    /// <summary>Tướng đang bị dính hiệu ứng Choáng hoặc khống chế cứng cấm hành động.</summary>
    public bool IsStunned => EffectService != null && !EffectService.CanAct();

    public bool CanUnleashUltimate => CanAct && (SkillService != null ? SkillService.CanCastUltimate() : (RuntimeStats != null && RageService.CanUnleashUltimate(RuntimeStats.CurrentRage, RuntimeStats.MaxRage)));
    public bool CanCastActiveSkill => CanAct && SkillService != null && SkillService.CanCastActiveSkill();

    public HeroStats BaseStats => baseStats;
    public string HeroId => baseStats != null ? baseStats.HeroId : name;
    public string HeroName => baseStats != null ? baseStats.HeroName : name;

    public bool UseHitFrameDamage
    {
        get => useHitFrameDamage;
        set => useHitFrameDamage = value;
    }

    public bool SupportsFrameBasedDamage => useHitFrameDamage && animationView != null && (CombatBattleController.Instance == null || !CombatBattleController.Instance.IsSkippingBattle);

    /// <summary>
    /// Tham chiếu đến Animation View của nhân vật.
    /// </summary>
    public HeroCombatAnimationView AnimationView
    {
        get
        {
            EnsureAnimationViewAttached();
            return animationView;
        }
    }

    /// <summary>
    /// Khoảng cách đứng cách mục tiêu sau khi MoveUp (đơn vị: mét).
    /// </summary>
    public float MoveUpDistanceOffset
    {
        get => AnimationView != null ? AnimationView.MoveUpDistanceOffset : 1.3f;
        set
        {
            if (AnimationView != null) AnimationView.MoveUpDistanceOffset = value;
        }
    }

    private HeroCombatAnimationView animationView;
    private PendingSkillContext currentPendingSkill;
    private Coroutine safetyPendingCoroutine;
    private int currentAttackTotalDamage = 0;

    /// <summary>Tổng sát thương đã tích lũy trong đòn tấn công hiện tại.</summary>
    public int CurrentAttackTotalDamage => currentAttackTotalDamage;

    /// <summary>Mục tiêu chính hiện tại đang được nhắm tới trong kỹ năng đang thi triển.</summary>
    public HeroCombatController CurrentTarget => currentPendingSkill != null ? currentPendingSkill.MainTarget : null;

    /// <summary>Loại kỹ năng đang được thi triển (NormalAttack, ActiveSkill, Ultimate).</summary>
    public SkillType CurrentSkillType => currentPendingSkill != null ? currentPendingSkill.SkillType : SkillType.NormalAttack;

    /// <summary>
    /// Lấy toàn bộ danh sách các mục tiêu chịu ảnh hưởng của thức đánh hiện tại (đơn thể, hàng ngang, cột, toàn đội).
    /// </summary>
    public List<HeroCombatController> GetCurrentTargets(int hitIndex = 0)
    {
        if (currentPendingSkill == null || currentPendingSkill.Hits == null || currentPendingSkill.Hits.Count == 0)
        {
            return CurrentTarget != null ? new List<HeroCombatController> { CurrentTarget } : new List<HeroCombatController>();
        }

        if (hitIndex < 0 || hitIndex >= currentPendingSkill.Hits.Count) hitIndex = 0;
        var hit = currentPendingSkill.Hits[hitIndex];

        List<HeroCombatController> targets = TargetScopeService.Instance.GetAffectedTargets(
            hit.targetScope, this, currentPendingSkill.MainTarget, currentPendingSkill.Allies, currentPendingSkill.Enemies);

        if (targets.Count == 0 && currentPendingSkill.MainTarget != null && !currentPendingSkill.MainTarget.IsDead)
        {
            targets.Add(currentPendingSkill.MainTarget);
        }

        return targets;
    }

    /// <summary>
    /// Lấy tất cả mục tiêu duy nhất chịu ảnh hưởng xuyên suốt mọi thức đánh của chiêu thức hiện tại.
    /// </summary>
    public List<HeroCombatController> GetAllCurrentTargets()
    {
        if (currentPendingSkill == null || currentPendingSkill.Hits == null || currentPendingSkill.Hits.Count == 0)
        {
            return CurrentTarget != null ? new List<HeroCombatController> { CurrentTarget } : new List<HeroCombatController>();
        }

        HashSet<HeroCombatController> allTargets = new HashSet<HeroCombatController>();
        for (int i = 0; i < currentPendingSkill.Hits.Count; i++)
        {
            var targets = GetCurrentTargets(i);
            if (targets != null)
            {
                for (int j = 0; j < targets.Count; j++)
                {
                    if (targets[j] != null) allTargets.Add(targets[j]);
                }
            }
        }
        return new List<HeroCombatController>(allTargets);
    }

    // ── C# Events (Dành cho View / UI / Animation) ───────────────────────────
    /// <summary>Bắn ra khi Máu thay đổi: (CurrentHp, MaxHp).</summary>
    public event Action<float, float> OnHpChanged;

    /// <summary>Bắn ra khi Giáp Ảo (Shield) thay đổi: (CurrentShield).</summary>
    public event Action<float> OnShieldChanged;

    /// <summary>Bắn ra khi Nộ Khí thay đổi: (CurrentRage, MaxRage).</summary>
    public event Action<float, float> OnRageChanged;

    /// <summary>Bắn ra khi nhận đòn từ kẻ địch: (DamageResult, Attacker).</summary>
    public event Action<DamageResult, HeroCombatController> OnTakeHit;

    /// <summary>Bắn ra khi được cấp hồi máu: (HealAmount: Lượng máu được cấp dù có dư hay không, Healer: Người hồi máu).</summary>
    public event Action<int, HeroCombatController> OnHealed;

    /// <summary>Bắn ra thông tin hồi máu chi tiết: (ProvidedHeal: Lượng máu cấp, ActualHealed: Lượng máu thực hồi, Healer: Người hồi máu).</summary>
    public event Action<int, int, HeroCombatController> OnHealedDetailed;

    /// <summary>Bắn ra khi thực hiện đòn tấn công thông thường: (Target, DamageResult).</summary>
    public event Action<HeroCombatController, DamageResult> OnAttackPerformed;

    /// <summary>Bắn ra khi thi triển bất kỳ kỹ năng nào: (SkillResult).</summary>
    public event Action<SkillResult> OnSkillExecuted;

    /// <summary>Bắn ra khi Nộ Khí đạt >= 100 (Sẵn sàng xả Tuyệt Kỹ).</summary>
    public event Action OnUltimateReady;

    /// <summary>Bắn ra khi xả Tuyệt Kỹ: (Target).</summary>
    public event Action<HeroCombatController> OnUltimateUnleashed;

    /// <summary>Bắn ra tại đúng frame chạm mục tiêu của một thức đánh: (hitIndex, target, damageResult).</summary>
    public event Action<int, HeroCombatController, DamageResult> OnHitLanded;

    /// <summary>Bắn ra khi hoàn tất chuỗi tấn công và tổng kết toàn bộ sát thương gây ra: (Attacker, TotalDamage).</summary>
    public event Action<HeroCombatController, int> OnAttackFinished;

    /// <summary>Bắn ra khi Tướng bị tiêu diệt.</summary>
    public event Action<HeroCombatController> OnDied;

    /// <summary>Bắn ra khi Hero được nhận thêm một lượt đi bổ sung (Extra Turn).</summary>
    public event Action OnExtraTurnGranted;

    /// <summary>Bắn ra ngay trước khi bắt đầu trận đấu để kích hoạt nội tại/hiệu ứng đầu trận: (allAllies, allEnemies).</summary>
    public event Action<List<HeroCombatController>, List<HeroCombatController>> OnCombatStarted;

    /// <summary>Bắn ra khi Hero nhận một hiệu ứng trạng thái mới: (Effect, Caster).</summary>
    public event Action<BaseStatusEffect, HeroCombatController> OnEffectApplied;

    /// <summary>Bắn ra khi một hiệu ứng trạng thái bị gỡ bỏ hoặc hết hạn khỏi Hero.</summary>
    public event Action<BaseStatusEffect> OnEffectRemoved;

    // ─────────────────────────────────────────────────────────────────────────
    private void Awake()
    {
        EnsureAnimationViewAttached();
        EnsureCollider();

        if (GetComponent<HeroDamageTextView>() == null)
        {
            gameObject.AddComponent<HeroDamageTextView>();
        }

        if (GetComponent<HeroHealReactionView>() == null)
        {
            gameObject.AddComponent<HeroHealReactionView>();
        }

        if (GetComponent<HeroStatusEffectReactionView>() == null)
        {
            gameObject.AddComponent<HeroStatusEffectReactionView>();
        }

        if (baseStats != null && RuntimeStats == null)
        {
            Initialize(baseStats);
        }
    }

    private void OnEnable()
    {
        EnsureAnimationViewAttached();

        if (animationView != null)
        {
            animationView.OnAnimationHit += HandleAnimationHitFrame;
            animationView.OnAnimationComplete += HandleAnimationComplete;
        }
    }

    private void OnDisable()
    {
        if (animationView != null)
        {
            animationView.OnAnimationHit -= HandleAnimationHitFrame;
            animationView.OnAnimationComplete -= HandleAnimationComplete;
        }

        FlushPendingSkill();
        IsInCombat = false;
    }

    private void EnsureAnimationViewAttached()
    {
        if (animationView == null)
        {
            animationView = GetComponent<HeroCombatAnimationView>() ?? GetComponentInChildren<HeroCombatAnimationView>();
            if (animationView != null && isActiveAndEnabled)
            {
                animationView.OnAnimationHit -= HandleAnimationHitFrame;
                animationView.OnAnimationHit += HandleAnimationHitFrame;
                animationView.OnAnimationComplete -= HandleAnimationComplete;
                animationView.OnAnimationComplete += HandleAnimationComplete;
            }
        }
    }

    private void EnsureCollider()
    {
        var col = GetComponent<Collider>() ?? GetComponentInChildren<Collider>();
        if (col == null)
        {
            var cap = gameObject.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0, 0.9f, 0);
            cap.height = 1.8f;
            cap.radius = 0.45f;
        }
    }

    /// <summary>
    /// Khởi tạo chỉ số thời gian thực và nạp Service kỹ năng cho Tướng.
    /// </summary>
    public void Initialize(
        HeroStats stats,
        UserHeroData userData = null,
        ISkillPointService pointService = null,
        PlayerEquipmentsDocument equipmentsOverride = null)
    {
        EnsureAnimationViewAttached();
        EnsureCollider();
        baseStats = stats;
        RuntimeStats = HeroStatService.CreateRuntimeStats(baseStats, userData, equipmentsOverride);
        SkillPointService = pointService ?? new SkillPointService();
        SetupEffectService();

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
        IsInCombat = true;

        // Vô hiệu hóa tính năng kéo thả DraggableHero khi bước vào trận chiến
        var draggables = GetComponentsInChildren<DraggableHero>(true);
        foreach (var draggable in draggables)
        {
            if (draggable != null)
            {
                draggable.CancelDrag();
                draggable.CanDrag = false;
                draggable.enabled = false;
            }
        }

        SkillService?.OnCombatStart(allAllies, allEnemies);
        OnCombatStarted?.Invoke(allAllies, allEnemies);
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

        // 4. Báo cho Service kỹ năng của Hero biết lượt bắt đầu
        SkillService?.OnTurnStart();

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
        SkillService?.OnTurnEnd();
    }

    /// <summary>
    /// Gán một hiệu ứng trạng thái lên Hero này.
    /// </summary>
    public void ApplyEffect(BaseStatusEffect effect, HeroCombatController caster = null)
    {
        if (EffectService == null)
        {
            SetupEffectService();
        }
        HeroCombatController actualCaster = caster ?? this;
        EffectService?.ApplyEffect(effect, actualCaster);
        if (effect is ShieldStatusEffect)
        {
            NotifyShieldChanged();
        }
        OnEffectApplied?.Invoke(effect, actualCaster);
    }

    /// <summary>
    /// Gỡ bỏ một hiệu ứng trạng thái khỏi Hero này theo EffectId.
    /// </summary>
    public bool RemoveEffect(string effectId)
    {
        return EffectService != null && EffectService.RemoveEffect(effectId);
    }

    private void SetupEffectService()
    {
        if (EffectService != null)
        {
            EffectService.OnEffectRemoved -= HandleInternalEffectRemoved;
        }
        EffectService = new StatusEffectService(this);
        EffectService.OnEffectRemoved += HandleInternalEffectRemoved;
    }

    private void HandleInternalEffectRemoved(BaseStatusEffect effect)
    {
        OnEffectRemoved?.Invoke(effect);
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
            if (result.MainTarget == null) result.MainTarget = target;
            if (result.SkillConfig == null && SkillService.Config != null) result.SkillConfig = SkillService.Config.NormalAttack;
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
            if (result.MainTarget == null) result.MainTarget = target;
            if (result.SkillConfig == null && SkillService.Config != null) result.SkillConfig = SkillService.Config.ActiveSkill;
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
        if (!CanAct || IsStunned)
        {
            return SkillResult.Failed($"{HeroName} đang bị Choáng/Khống chế cứng, không thể tung Tuyệt Kỹ!");
        }

        if (SkillService == null) return SkillResult.Failed("SkillService chưa được khởi tạo!");

        SkillResult result = SkillService.ExecuteUltimateSkill(target, allAllies, allEnemies);
        if (result.IsSuccess)
        {
            if (result.MainTarget == null) result.MainTarget = target;
            if (result.SkillConfig == null && SkillService.Config != null) result.SkillConfig = SkillService.Config.UltimateSkill;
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
    /// Nhận sát thương từ kẻ địch.
    /// <para>
    /// Hỗ trợ kiểm soát nạp Nộ (<paramref name="gainRage"/> và <paramref name="customRageGain"/>),
    /// đảm bảo trong đòn đánh liên hoàn (multi-hit combo) mỗi mục tiêu chỉ nhận nộ 1 lần duy nhất,
    /// tránh biến chuỗi combo thành máy sạc nộ cho đối phương.
    /// </summary>
    public DamageResult ReceiveDamage(
        DamageResult damageResult,
        HeroCombatController attacker,
        bool gainRage = true,
        float customRageGain = -1f)
    {
        if (IsDead) return damageResult;

        // 1. Cho phép các hiệu ứng phòng thủ (Khiên chắn...) can thiệp và hấp thụ sát thương
        EffectService?.ModifyIncomingDamage(ref damageResult, attacker);

        // 2. Trừ máu & giáp ảo thời gian thực (TakeDamage tự động trừ vào Giáp ảo trước)
        RuntimeStats.TakeDamage(damageResult.FinalDamage);
        OnHpChanged?.Invoke(RuntimeStats.CurrentHp, RuntimeStats.MaxHp);
        OnShieldChanged?.Invoke(RuntimeStats.Shield);
        OnTakeHit?.Invoke(damageResult, attacker);
        // 3. Tích lũy Nộ Khí & phản ứng trúng đòn (nếu còn sống) hoặc kích hoạt Tử Trận
        if (!RuntimeStats.IsDead)
        {
            if (gainRage && !damageResult.IsMiss)
            {
                float oldRage = RuntimeStats.CurrentRage;
                float actualGain = customRageGain >= 0f ? customRageGain : RageService.RAGE_PER_HIT_TAKEN;
                RuntimeStats.SetRage(RageService.CalculateRageOnHitTaken(oldRage, RuntimeStats.MaxRage, actualGain));

                NotifyRageChanged();
            }

            // Tự động kiểm tra kích hoạt nội tại khi tụt máu
            SkillService?.ApplyPassiveSkill();

            // 4. Kích hoạt phản kích khi Đỡ Đòn (Parry) thành công
            if (damageResult.IsParry && attacker != null && !attacker.IsDead && CanAct)
            {
                TriggerPendingCounterAttack(attacker);
            }
        }
        else
        {
            damageResult.IsDead = true;
            CancelPendingCounterAttack();
            EffectService?.ClearAllEffects();
            OnDied?.Invoke(this);
        }

        return damageResult;
    }

    // ── CƠ CHẾ ĐỠ ĐÒN & PHẢN KÍCH (PARRY & COUNTER-ATTACK) ─────────────────────
    private Coroutine counterAttackCoroutine;
    private bool hasPendingCounter;
    private HeroCombatController pendingCounterTarget;

    /// <summary>
    /// Cho biết Hero đang trong trạng thái chờ đối phương đánh xong để tung đòn phản kích.
    /// Giúp CombatBattleController không kết thúc lượt quá sớm.
    /// </summary>
    public bool HasPendingCounter => hasPendingCounter;

    /// <summary>
    /// Đăng ký đòn phản kích sau khi đỡ đòn thành công.
    /// </summary>
    public void TriggerPendingCounterAttack(HeroCombatController attacker)
    {
        if (IsDead || attacker == null || attacker.IsDead || !CanAct) return;

        hasPendingCounter = true;
        pendingCounterTarget = attacker;

        // Nếu trận đấu đang chạy chế độ Skip, thi triển phản kích tức thì
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.IsSkippingBattle)
        {
            float counterMultiplier = RuntimeStats != null ? RuntimeStats.CounterDamageMultiplier : 0.5f;
            ExecuteCounterAttack(attacker, counterMultiplier);
            hasPendingCounter = false;
            pendingCounterTarget = null;
            return;
        }

        if (counterAttackCoroutine != null)
        {
            StopCoroutine(counterAttackCoroutine);
        }
        counterAttackCoroutine = StartCoroutine(WaitForAttackerFinishAndCounterRoutine(attacker));
    }

    /// <summary>
    /// Hủy bỏ phản kích (khi chết hoặc bị hiệu ứng khống chế).
    /// </summary>
    public void CancelPendingCounterAttack()
    {
        hasPendingCounter = false;
        pendingCounterTarget = null;
        if (counterAttackCoroutine != null)
        {
            StopCoroutine(counterAttackCoroutine);
            counterAttackCoroutine = null;
        }
    }

    private IEnumerator WaitForAttackerFinishAndCounterRoutine(HeroCombatController attacker)
    {
        var attackerAnimView = attacker != null ? (attacker.GetComponent<HeroCombatAnimationView>() ?? attacker.GetComponentInChildren<HeroCombatAnimationView>()) : null;

        float maxWait = 10.0f;
        float timer = 0f;

        // Chờ 1 frame tối thiểu để chuỗi đòn đánh của attacker bắt đầu
        yield return null;

        // Chờ attacker kết thúc toàn bộ chuỗi hành động (MoveDown xong về lại vị trí cũ)
        while (timer < maxWait)
        {
            if (IsDead || attacker == null || attacker.IsDead || !CanAct)
            {
                hasPendingCounter = false;
                pendingCounterTarget = null;
                counterAttackCoroutine = null;
                yield break;
            }

            bool attackerActing = attackerAnimView != null && attackerAnimView.IsActing;
            if (!attackerActing)
            {
                break;
            }

            timer += Time.deltaTime;
            yield return null;
        }

        // Nhịp nghỉ ngắn 0.12s để hoạt ảnh chuyển tiếp tự nhiên, không giật cục
        yield return new WaitForSeconds(0.12f);

        if (!IsDead && attacker != null && !attacker.IsDead && CanAct)
        {
            float counterMultiplier = RuntimeStats != null ? RuntimeStats.CounterDamageMultiplier : 0.5f;
            ExecuteCounterAttack(attacker, counterMultiplier);
        }

        yield return null;
        hasPendingCounter = false;
        pendingCounterTarget = null;
        counterAttackCoroutine = null;
    }

    /// <summary>
    /// Thực hiện đòn đánh phản kích bằng đòn đánh thường nhưng chỉ bằng 50% sát thương.
    /// Không cho phép đối phương parry lại để tránh đòn phản kích lặp vô tận.
    /// </summary>
    public void ExecuteCounterAttack(HeroCombatController target, float damageMultiplier = 0.5f)
    {
        if (IsDead || target == null || target.IsDead || !CanAct) return;

        // Hiển thị Floating Text "COUNTER!" màu cam lửa trên đầu nhân vật phản kích để thông báo ngay cho người chơi
        Vector3 spawnPos = transform.position + Vector3.up * 1.6f;
        var sockets = GetComponent<CharacterSockets>();
        if (sockets != null) spawnPos = sockets.ChestPosition + Vector3.up * 0.45f;
        DamageTextManager.Instance.ShowCustom(spawnPos, "COUNTER!", DamageTextType.Counter);

        SkillConfigEntry normalConfig = SkillService?.Config?.NormalAttack;
        SkillResult result = SkillResult.Create(this, SkillType.NormalAttack, target, normalConfig);

        List<SkillHitEntry> counterHits = new List<SkillHitEntry>();
        if (normalConfig != null && normalConfig.hits != null && normalConfig.hits.Count > 0)
        {
            foreach (var h in normalConfig.hits)
            {
                counterHits.Add(new SkillHitEntry(
                    (string.IsNullOrEmpty(h.hitName) ? "Đòn Thường" : h.hitName) + " (Phản Kích)",
                    TargetScope.SingleEnemy,
                    Mathf.Max(0.01f, h.damageMultiplier * damageMultiplier),
                    h.bonusCritRate
                ));
            }
        }
        else
        {
            counterHits.Add(new SkillHitEntry("Phản Kích", TargetScope.SingleEnemy, damageMultiplier));
        }

        QueueSkillHits(counterHits, target, null, null, result, SkillType.NormalAttack, "Phản Kích", normalConfig, isCounterAttack: true);
        OnSkillExecuted?.Invoke(result);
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
    /// <para>
    /// Luôn bắn sự kiện <see cref="OnHealed"/> với lượng máu được cấp (healAmount),
    /// kể cả khi tướng đã đầy máu (actualHealed = 0) hoặc hồi dư để UI/VFX/FloatingText luôn hiển thị chuẩn xác.
    /// </para>
    /// </summary>
    public int ReceiveHeal(int healAmount, HeroCombatController healer)
    {
        if (IsDead || healAmount <= 0) return 0;

        int actualHealed = RuntimeStats.Heal(healAmount);
        OnHpChanged?.Invoke(RuntimeStats.CurrentHp, RuntimeStats.MaxHp);

        // Luôn phát sự kiện với lượng máu được cấp để hiện số hồi máu bay lên
        OnHealed?.Invoke(healAmount, healer);
        OnHealedDetailed?.Invoke(healAmount, actualHealed, healer);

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
    /// Thông báo cập nhật Giáp Ảo tới UI ngay lập tức khi nhận Khiên Chắn hoặc Giáp biến động.
    /// </summary>
    public void NotifyShieldChanged()
    {
        if (RuntimeStats == null) return;
        OnShieldChanged?.Invoke(RuntimeStats.Shield);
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

        bool targetCanDodge = target.CanAct;
        bool targetCanParry = target.CanAct;
        DamageResult result = DamageCalculator.Instance.CalculateDamage(RuntimeStats, target.RuntimeStats, skillMultiplier, enableVariance: true, canDodge: targetCanDodge, canParry: targetCanParry);
        SkillService?.ModifyOutgoingDamage(ref result, target);
        DamageResult finalDmg = target.ReceiveDamage(result, this);

        float oldRage = RuntimeStats.CurrentRage;
        RuntimeStats.SetRage(RageService.CalculateRageOnAttack(oldRage, RuntimeStats.MaxRage));
        NotifyRageChanged();

        currentAttackTotalDamage += finalDmg.EffectiveDamage;
        FinalizeAttackDamage();

        OnAttackPerformed?.Invoke(target, finalDmg);
        return finalDmg;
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

        bool targetCanDodge = target.CanAct;
        bool targetCanParry = target.CanAct;
        DamageResult result = DamageCalculator.Instance.CalculateDamage(RuntimeStats, target.RuntimeStats, ultimateMultiplier, enableVariance: true, canDodge: targetCanDodge, canParry: targetCanParry);
        SkillService?.ModifyOutgoingDamage(ref result, target);
        DamageResult finalDmg = target.ReceiveDamage(result, this);

        currentAttackTotalDamage += finalDmg.EffectiveDamage;
        FinalizeAttackDamage();

        OnAttackPerformed?.Invoke(target, finalDmg);
        return true;
    }

    /// <summary>
    /// Thưởng thêm 1 lượt hành động tức thì cho Hero (Extra Turn).
    /// </summary>
    public void GrantExtraTurn()
    {
        if (IsDead) return;

        if (GridBattleManager.Instance != null)
        {
            GridBattleManager.Instance.GrantExtraTurn(this);
        }
        else if (CombatBattleController.Instance != null && CombatBattleController.Instance.BattleManager != null)
        {
            CombatBattleController.Instance.BattleManager.GrantExtraTurn(this);
        }

        OnExtraTurnGranted?.Invoke();
    }

    // ── HỆ THỐNG SÁT THƯƠNG THEO ANIMATION HIT FRAME ─────────────────────────

    /// <summary>
    /// Đưa danh sách thức đánh vào hàng chờ để trừ máu đúng theo Animation Hit Frame trên timeline,
    /// hoặc thực thi tức thì nếu không gắn Animation View hoặc tắt chế độ Hit Frame.
    /// </summary>
    public void QueueSkillHits(
        List<SkillHitEntry> hits,
        HeroCombatController mainTarget,
        List<HeroCombatController> allAllies,
        List<HeroCombatController> allEnemies,
        SkillResult result,
        SkillType skillType = SkillType.NormalAttack,
        string skillName = "",
        SkillConfigEntry skillConfig = null,
        bool isCounterAttack = false)
    {
        if (hits == null || hits.Count == 0) return;

        EnsureAnimationViewAttached();

        if (SupportsFrameBasedDamage)
        {
            // Xả sạch kỹ năng cũ nếu còn tồn đọng trước khi nhận đòn mới
            FlushPendingSkill();

            currentPendingSkill = new PendingSkillContext
            {
                SkillType = skillType,
                SkillName = skillName,
                SkillConfig = skillConfig,
                Hits = new List<SkillHitEntry>(hits),
                MainTarget = mainTarget,
                Allies = allAllies,
                Enemies = allEnemies,
                Result = result,
                IsCounterAttack = isCounterAttack
            };

            if (gameObject.activeInHierarchy)
            {
                if (safetyPendingCoroutine != null) StopCoroutine(safetyPendingCoroutine);
                safetyPendingCoroutine = StartCoroutine(SafetyFlushPendingRoutine(15.0f));
            }
        }
        else
        {
            // Fallback tức thì (chạy headless/demo không có animator)
            currentPendingSkill = new PendingSkillContext
            {
                SkillType = skillType,
                SkillName = skillName,
                SkillConfig = skillConfig,
                Hits = new List<SkillHitEntry>(hits),
                MainTarget = mainTarget,
                Allies = allAllies,
                Enemies = allEnemies,
                Result = result,
                IsCounterAttack = isCounterAttack
            };
            for (int i = 0; i < hits.Count; i++)
            {
                ExecuteHitDirectly(hits[i], i, mainTarget, allAllies, allEnemies, result, skillConfig);
            }
            FinalizeAttackDamage();
            currentPendingSkill = null;
        }
    }

    private void HandleAnimationHitFrame(int hitIndex)
    {
        if (currentPendingSkill == null || currentPendingSkill.Hits == null || currentPendingSkill.IsCompleted) return;

        // Nếu hitIndex hợp lệ trong danh sách hits
        if (hitIndex >= 0 && hitIndex < currentPendingSkill.Hits.Count)
        {
            if (!currentPendingSkill.ExecutedHitIndices.Contains(hitIndex))
            {
                currentPendingSkill.ExecutedHitIndices.Add(hitIndex);
                ExecuteHitDirectly(
                    currentPendingSkill.Hits[hitIndex],
                    hitIndex,
                    currentPendingSkill.MainTarget,
                    currentPendingSkill.Allies,
                    currentPendingSkill.Enemies,
                    currentPendingSkill.Result,
                    currentPendingSkill.SkillConfig);
            }
        }
        else
        {
            // Trường hợp animator gắn OnAnimHit(0) cho mọi đòn hoặc hitIndex ngoài dải:
            // Tự động tìm thức tiếp theo chưa thi triển
            for (int i = 0; i < currentPendingSkill.Hits.Count; i++)
            {
                if (!currentPendingSkill.ExecutedHitIndices.Contains(i))
                {
                    currentPendingSkill.ExecutedHitIndices.Add(i);
                    ExecuteHitDirectly(
                        currentPendingSkill.Hits[i],
                        i,
                        currentPendingSkill.MainTarget,
                        currentPendingSkill.Allies,
                        currentPendingSkill.Enemies,
                        currentPendingSkill.Result,
                        currentPendingSkill.SkillConfig);
                    break;
                }
            }
        }

        if (currentPendingSkill.ExecutedHitIndices.Count >= currentPendingSkill.Hits.Count)
        {
            currentPendingSkill.IsCompleted = true;
        }
    }

    private void HandleAnimationComplete()
    {
        FlushPendingSkill();
        FinalizeAttackDamage();
    }

    /// <summary>
    /// Xả toàn bộ các thức còn sót lại trong Pending Skill (phòng hờ clip thiếu animation event).
    /// </summary>
    public void FlushPendingSkill()
    {
        if (safetyPendingCoroutine != null)
        {
            StopCoroutine(safetyPendingCoroutine);
            safetyPendingCoroutine = null;
        }

        if (currentPendingSkill != null && !currentPendingSkill.IsCompleted)
        {
            for (int i = 0; i < currentPendingSkill.Hits.Count; i++)
            {
                if (!currentPendingSkill.ExecutedHitIndices.Contains(i))
                {
                    currentPendingSkill.ExecutedHitIndices.Add(i);
                    ExecuteHitDirectly(
                        currentPendingSkill.Hits[i],
                        i,
                        currentPendingSkill.MainTarget,
                        currentPendingSkill.Allies,
                        currentPendingSkill.Enemies,
                        currentPendingSkill.Result,
                        currentPendingSkill.SkillConfig);
                }
            }
            currentPendingSkill.IsCompleted = true;
        }

        currentPendingSkill = null;
    }

    private IEnumerator SafetyFlushPendingRoutine(float timeout)
    {
        yield return new WaitForSeconds(timeout);
        FlushPendingSkill();
        FinalizeAttackDamage();
    }

    /// <summary>
    /// Kết toán tổng sát thương sau khi kết thúc đòn đánh và kích hoạt hiển thị PanelTotalDame.
    /// </summary>
    public void FinalizeAttackDamage()
    {
        int total = currentAttackTotalDamage;
        currentAttackTotalDamage = 0;

        if (total > 0)
        {
            OnAttackFinished?.Invoke(this, total);
            PanelTotalDameUI.ShowTotalDamage(total);
        }
    }

    private void ExecuteHitDirectly(
        SkillHitEntry hit,
        int hitIndex,
        HeroCombatController mainTarget,
        List<HeroCombatController> allAllies,
        List<HeroCombatController> allEnemies,
        SkillResult result,
        SkillConfigEntry skillConfig = null)
    {
        if (hit == null || IsDead) return;

        List<HeroCombatController> targets = TargetScopeService.Instance.GetAffectedTargets(
            hit.targetScope, this, mainTarget, allAllies, allEnemies);

        if (targets.Count == 0 && mainTarget != null && !mainTarget.IsDead)
        {
            targets.Add(mainTarget);
        }

        // 0. Tự động kích hoạt Hiệu Ứng Vùng / Ô Lưới (Area VFX) nếu chưa được phát trước qua Animation Event
        SpawnAreaVfx(hitIndex);

        // 1. Xử lý HỒI MÁU theo Hit Frame nếu chiêu có cấu hình hồi máu (IsHealSkill)
        if (skillConfig != null && skillConfig.IsHealSkill)
        {
            int totalHits = (currentPendingSkill?.Hits?.Count).GetValueOrDefault(1);
            float hitRatio = totalHits > 0 ? (1f / totalHits) : 1f;

            foreach (var target in targets)
            {
                if (target == null || target.IsDead) continue;
                int reqHeal = Mathf.RoundToInt(RuntimeStats.Atk * skillConfig.healMultiplier * hitRatio);
                if (reqHeal > 0)
                {
                    int actualHealed = target.ReceiveHeal(reqHeal, this);
                    result.AddHealInfo(target, actualHealed, reqHeal);
                }
            }
        }

        // 2. Xử lý SÁT THƯƠNG theo Hit Frame (CHỈ KHI có hệ số sát thương > 0)
        if (hit.damageMultiplier > 0f)
        {
            float originalCrit = RuntimeStats.CritRate;
            if (hit.bonusCritRate > 0f)
            {
                RuntimeStats.CritRate = Mathf.Clamp(originalCrit + hit.bonusCritRate, 0f, 100f);
            }

            // Lượng nộ chuẩn đối thủ nhận được từ chiêu này (mặc định 15)
            float baseRageForTarget = skillConfig != null && skillConfig.rageGivenToTarget >= 0f
                ? skillConfig.rageGivenToTarget
                : RageService.RAGE_PER_HIT_TAKEN;

            foreach (var target in targets)
            {
                if (target == null || target.IsDead) continue;

                // Đồng bộ phản ứng phòng thủ (Né đòn / Đỡ đòn) xuyên suốt toàn bộ combo của chiêu (Per-Skill)
                SkillDefenseReaction reaction = SkillDefenseReaction.Undetermined;
                if (currentPendingSkill != null)
                {
                    if (!currentPendingSkill.TargetDefenseReactions.TryGetValue(target, out reaction))
                    {
                        // Thức đầu tiên chạm mục tiêu này: Gieo xúc xắc quyết định số phận cho cả chiêu thức!
                        bool canDodge = target.CanAct;
                        bool canParry = target.CanAct && !currentPendingSkill.IsCounterAttack;

                        if (canDodge && target.RuntimeStats != null && target.RuntimeStats.DodgeRate > 0f && UnityEngine.Random.Range(0f, 100f) < target.RuntimeStats.DodgeRate)
                        {
                            reaction = SkillDefenseReaction.Miss;
                        }
                        else if (canParry && target.RuntimeStats != null && target.RuntimeStats.ParryRate > 0f && UnityEngine.Random.Range(0f, 100f) < target.RuntimeStats.ParryRate)
                        {
                            reaction = SkillDefenseReaction.Parry;
                        }
                        else
                        {
                            reaction = SkillDefenseReaction.Normal;
                        }

                        currentPendingSkill.TargetDefenseReactions[target] = reaction;
                    }
                }

                DamageResult dmg;
                if (reaction == SkillDefenseReaction.Miss)
                {
                    int rawDamage = Mathf.RoundToInt(Mathf.Max(0f, RuntimeStats.Atk * hit.damageMultiplier));
                    dmg = DamageResult.CreateMiss(rawDamage);
                }
                else if (reaction == SkillDefenseReaction.Parry)
                {
                    dmg = DamageCalculator.Instance.CalculateDamage(RuntimeStats, target.RuntimeStats, hit.damageMultiplier, enableVariance: true, canDodge: false, canParry: false);
                    int parriedDamage = Mathf.Max(1, Mathf.RoundToInt(dmg.FinalDamage * 0.5f));
                    dmg.FinalDamage = parriedDamage;
                    dmg.MitigatedDamage = Mathf.Max(0, dmg.RawDamage - parriedDamage);
                    dmg.IsParry = true;
                }
                else if (reaction == SkillDefenseReaction.Normal)
                {
                    dmg = DamageCalculator.Instance.CalculateDamage(RuntimeStats, target.RuntimeStats, hit.damageMultiplier, enableVariance: true, canDodge: false, canParry: false);
                }
                else
                {
                    bool targetCanDodge = target.CanAct;
                    bool targetCanParry = target.CanAct && (currentPendingSkill == null || !currentPendingSkill.IsCounterAttack);
                    dmg = DamageCalculator.Instance.CalculateDamage(RuntimeStats, target.RuntimeStats, hit.damageMultiplier, enableVariance: true, canDodge: targetCanDodge, canParry: targetCanParry);
                }

                if (currentPendingSkill != null && currentPendingSkill.IsCounterAttack)
                {
                    dmg.IsCounter = true;
                }

                SkillService?.ModifyOutgoingDamage(ref dmg, target);

                // KIỂM SOÁT TÍCH NỘ ĐỐI PHƯƠNG (RAGE MITIGATION):
                // Trong 1 chuỗi combo của chiêu thức (VD: Hitomi 3-hit), mỗi mục tiêu chỉ nhận nộ 1 LẦN DUY NHẤT
                // tại thức đánh đầu tiên trúng mục tiêu đó. Các thức đánh tiếp theo vẫn gây sát thương
                // nhưng KHÔNG sạc thêm nộ, triệt tiêu hoàn toàn hiện tượng "máy tích nộ cho đối thủ"!
                bool shouldGrantRage = false;
                if (currentPendingSkill != null)
                {
                    if (!currentPendingSkill.TargetsGivenRage.Contains(target) && baseRageForTarget > 0f)
                    {
                        shouldGrantRage = true;
                        currentPendingSkill.TargetsGivenRage.Add(target);
                    }
                }
                else
                {
                    shouldGrantRage = baseRageForTarget > 0f;
                }

                DamageResult finalDmg = target.ReceiveDamage(dmg, this, shouldGrantRage, baseRageForTarget);
                result.AddDamageInfo(target, finalDmg);
                currentAttackTotalDamage += finalDmg.EffectiveDamage;
                OnHitLanded?.Invoke(hitIndex, target, finalDmg);
            }

            RuntimeStats.CritRate = originalCrit;
        }
        else
        {
            // 3. Đòn Buff / Hỗ trợ không gây sát thương (damageMultiplier <= 0)
            // Tuyệt đối KHÔNG gọi ReceiveDamage để tránh tự mất máu!
            foreach (var target in targets)
            {
                if (target == null || target.IsDead) continue;
                OnHitLanded?.Invoke(hitIndex, target, default);
            }
        }
    }

    /// <summary>
    /// Kích hoạt Hiệu Ứng Vùng / Ô Lưới (Area VFX) cho thức đánh (Hàng, Cột, Chéo, Toàn Sân).
    /// Hỗ trợ cả 2 chế độ:
    /// <list type="bullet">
    ///   <item><b>spawnPerTile = true</b>: Sinh VFX tại từng ô bị tác động.</item>
    ///   <item><b>spawnPerTile = false</b>: Sinh 1 VFX chung tại tâm giữa các ô tác động.</item>
    /// </list>
    /// </summary>
    public void SpawnAreaVfx(int hitIndex = 0, GameObject overridePrefab = null)
    {
        if (currentPendingSkill == null || IsDead) return;

        if (overridePrefab == null && currentPendingSkill.ExecutedAreaVfxIndices.Contains(hitIndex))
        {
            return; // Đã phát cho thức này rồi, tránh phát trùng
        }

        currentPendingSkill.ExecutedAreaVfxIndices.Add(hitIndex);

        SkillConfigEntry skillConfig = currentPendingSkill.SkillConfig;
        SkillHitEntry hit = (currentPendingSkill.Hits != null && hitIndex >= 0 && hitIndex < currentPendingSkill.Hits.Count)
            ? currentPendingSkill.Hits[hitIndex]
            : null;

        bool hasHitVfx = (hit != null && hit.areaVfxPrefab != null);
        GameObject prefab = overridePrefab != null
            ? overridePrefab
            : (hasHitVfx ? hit.areaVfxPrefab : skillConfig?.defaultAreaVfxPrefab);

        if (prefab == null) return; // Chiêu này không dùng Area VFX

        // BẮT BUỘC: Nếu thức đánh không có Prefab riêng (đang dùng mặc định từ mục 2c)
        // thì phải lấy cấu hình defaultSpawnPerTile từ mục 2c!
        bool perTile = hasHitVfx
            ? hit.spawnPerTile
            : (skillConfig != null && skillConfig.defaultSpawnPerTile);

        float yOffset = hasHitVfx && hit.vfxHeightOffset != 0f
            ? hit.vfxHeightOffset
            : (skillConfig != null ? skillConfig.defaultVfxHeightOffset : 0.05f);

        Vector3 rotOffset = hasHitVfx && hit.vfxRotationOffset != Vector3.zero
            ? hit.vfxRotationOffset
            : (skillConfig != null ? skillConfig.defaultVfxRotationOffset : Vector3.zero);

        float autoDestroyDuration = (hit != null && hit.vfxAutoDestroyDuration > 0f)
            ? hit.vfxAutoDestroyDuration
            : 2.5f;

        TargetScope scope = hit != null ? hit.targetScope : TargetScope.SingleEnemy;
        HeroCombatController mainTarget = currentPendingSkill.MainTarget;
        bool isSupportSkill = TargetScopeService.Instance.IsSupport(scope);

        if (mainTarget == null)
        {
            if (isSupportSkill && currentPendingSkill.Allies != null && currentPendingSkill.Allies.Count > 0)
            {
                mainTarget = currentPendingSkill.Allies.Find(a => a != null && !a.IsDead) ?? this;
            }
            else if (currentPendingSkill.Enemies != null && currentPendingSkill.Enemies.Count > 0)
            {
                mainTarget = currentPendingSkill.Enemies.Find(e => e != null && !e.IsDead);
            }
        }

        int targetRow = mainTarget != null ? mainTarget.GridRow : 0;
        int targetCol = mainTarget != null ? mainTarget.GridColumn : 1;

        // Xác định phe của mục tiêu:
        // - Chiêu Hỗ trợ / Hồi máu: mục tiêu là Phe Ta (Team)
        // - Chiêu Tấn công: mục tiêu là Phe Địch
        TeamSide targetTeam = mainTarget != null
            ? mainTarget.Team
            : (isSupportSkill ? Team : (Team == TeamSide.Ally ? TeamSide.Enemy : TeamSide.Ally));

        CombatBattlefieldLayout layout = GetComponentInParent<CombatBattlefieldLayout>()
            ?? FindFirstObjectByType<CombatBattlefieldLayout>();

        if (layout == null)
        {
            Debug.LogWarning("[HeroCombatController] Không tìm thấy CombatBattlefieldLayout để tính tọa độ Area VFX!");
            return;
        }

        Quaternion offsetRot = Quaternion.Euler(rotOffset);

        if (perTile)
        {
            // ── CHẾ ĐỘ 1: SINH VFX TẠI TỪNG Ô / TỪNG NHÂN VẬT ─────────────────
            List<Vector3> spawnPositions = new List<Vector3>();

            if (scope == TargetScope.AllAllies)
            {
                // Đối với chiêu buff / hồi máu toàn đội: sinh trực tiếp dưới chân từng đồng minh đang còn sống
                var allies = currentPendingSkill.Allies ?? new List<HeroCombatController> { this };
                foreach (var ally in allies)
                {
                    if (ally != null && !ally.IsDead)
                    {
                        Vector3 pos = ally.transform.position;
                        pos.y += yOffset;
                        spawnPositions.Add(pos);
                    }
                }
            }
            else
            {
                // Các chiêu thức theo ô lưới (Hàng, Cột, Chéo, Toàn Sân, Ô đơn):
                spawnPositions = layout.GetAffectedSlotWorldPositions(scope, targetRow, targetCol, targetTeam, yOffset);
            }

            Quaternion facingRot = layout.GetFacingRotation(Team) * offsetRot * prefab.transform.rotation;

            foreach (var pos in spawnPositions)
            {
                GameObject instance = Instantiate(prefab, pos, facingRot);
                if (autoDestroyDuration > 0f)
                {
                    Destroy(instance, autoDestroyDuration);
                }
            }
        }
        else
        {
            // ── CHẾ ĐỘ 2: SINH 1 VFX CHUNG TẠI TÂM GIỮA CÁC Ô ────────────────
            var (centerPos, rotation) = layout.GetAreaVfxTransform(scope, targetRow, targetCol, Team, targetTeam, yOffset);
            Quaternion spawnRot = rotation * offsetRot * prefab.transform.rotation;
            GameObject instance = Instantiate(prefab, centerPos, spawnRot);
            if (autoDestroyDuration > 0f)
            {
                Destroy(instance, autoDestroyDuration);
            }
        }
    }
}

/// <summary>
/// [Context] Ngữ cảnh lưu trữ các thức đánh đang chờ kích hoạt sát thương theo Animation Event timeline.
/// </summary>
public class PendingSkillContext
{
    public SkillType SkillType;
    public string SkillName;
    public SkillConfigEntry SkillConfig;
    public List<SkillHitEntry> Hits;
    public HeroCombatController MainTarget;
    public List<HeroCombatController> Allies;
    public List<HeroCombatController> Enemies;
    public SkillResult Result;
    public HashSet<int> ExecutedHitIndices = new HashSet<int>();
    public HashSet<HeroCombatController> TargetsGivenRage = new HashSet<HeroCombatController>();
    public HashSet<int> ExecutedAreaVfxIndices = new HashSet<int>();
    public Dictionary<HeroCombatController, SkillDefenseReaction> TargetDefenseReactions = new Dictionary<HeroCombatController, SkillDefenseReaction>();
    public bool IsCounterAttack;
    public bool IsCompleted;
}

/// <summary>
/// Trạng thái phòng thủ được đồng bộ xuyên suốt toàn bộ chuỗi combo của một chiêu thức (Per-Skill).
/// </summary>
public enum SkillDefenseReaction
{
    Undetermined,
    Normal,
    Miss,
    Parry
}
