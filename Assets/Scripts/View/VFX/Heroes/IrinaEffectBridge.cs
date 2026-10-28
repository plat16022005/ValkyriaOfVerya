using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View / VFX / Hero] Cầu nối quản lý toàn bộ hiệu ứng kỹ năng của tướng Irina:
/// - Đánh Thường (Normal Attack): Bắn 1 viên đạn từ đầu nòng súng (WeaponSocket) bay thẳng tới ngực đối thủ (ChestSocket).
/// - Chiến Kỹ & Tuyệt Kỹ (ActiveSkill & UltimateSkill): Bắn loạt đạn pháo (Mortar) vút lên trời rồi rơi thẳng đứng
///   xuống từng người mục tiêu (đồng đội hồi máu hoặc đối thủ).
/// - Số lượng đạn tạo ra tự động thích ứng 1:1 theo số lượng mục tiêu thực tế nhận hiệu ứng (1 mục tiêu -> 1 viên, toàn đội 3-5 người -> 3-5 viên).
/// - Tuân thủ nghiêm ngặt Quy Chuẩn Animation & VFX (.agents/rules/character_animation_and_vfx_system.md):
///   + Toàn bộ Animation Event bắn đạn đặt trực tiếp trong EffectBridge này (OnAnimFire, OnAnimFireActiveSkill, OnAnimFireUltimateSkill...).
///   + Tuyệt đối không xâm lấn code VFX vào HeroCombatAnimationView.
/// </summary>
[RequireComponent(typeof(CharacterSockets))]
public class IrinaEffectBridge : MonoBehaviour
{
    [Header("── 1. Prefab Đánh Thường (Normal Attack) ────────")]
    [Tooltip("Prefab hiệu ứng đánh thường gắn component IrinaVFXNormalAttack (mặc định là IrinaBullet.prefab)")]
    [SerializeField] private IrinaVFXNormalAttack normalAttackVfxPrefab;

    [Tooltip("Prefab tia lửa lóe sáng ở đầu nòng súng khi bắn (Muzzle Flash)")]
    [SerializeField] private GameObject muzzleFlashPrefab;

    [Tooltip("Tốc độ bay của viên đạn đánh thường (m/s)")]
    [SerializeField] private float bulletSpeed = 35f;

    [Tooltip("Thời gian tồn tại của tia lửa nòng súng (giây)")]
    [SerializeField] private float muzzleFlashLifetime = 0.2f;

    [Header("── 2. Prefab Chiến Kỹ & Tuyệt Kỹ (Active & Ultimate) ─")]
    [Tooltip("Prefab đạn pháo cho Chiến Kỹ (để trống sẽ tự động dùng chung Prefab Đánh Thường)")]
    [SerializeField] private IrinaVFXNormalAttack activeSkillBulletPrefab;

    [Tooltip("Prefab đạn pháo cho Tuyệt Kỹ (để trống sẽ tự động dùng chung Prefab Chiến Kỹ hoặc Đánh Thường)")]
    [SerializeField] private IrinaVFXNormalAttack ultimateBulletPrefab;

    [Tooltip("Prefab hiệu ứng chạm nổ/hồi phục tại người mục tiêu khi đạn rơi trúng (để trống sẽ dùng hiệu ứng mặc định của đạn)")]
    [SerializeField] private GameObject skillHitImpactPrefab;

    [Header("── 3. Quỹ Đạo Đạn Pháo (Mortar Arc Settings) ────")]
    [Tooltip("Độ cao bắn vút lên không trung của đạn pháo trước khi chúc thẳng đứng xuống người mục tiêu (mét)")]
    [SerializeField] private float mortarApexHeight = 7.5f;

    [Tooltip("Độ xòe/tản ngang giữa các viên đạn khi bắn nhiều mục tiêu cùng lúc để không bị đè trùng lên nhau (mét)")]
    [SerializeField] private float multiBulletSpread = 0.6f;

    [Tooltip("Độ trễ phóng giữa các viên đạn khi bắn liên thanh nhiều mục tiêu (giây, 0 = bắn đồng loạt cùng lúc)")]
    [SerializeField] private float multiBulletStaggerDelay = 0.05f;

    [Header("── 4. Rung Màn Hình (Camera Shake) ──────────────")]
    [Tooltip("Bật rung camera nhẹ khi bóp cò bắn đạn")]
    [SerializeField] private bool enableMuzzleShake = true;

    [Tooltip("Độ mạnh rung camera khi bắn nòng súng")]
    [SerializeField] private float muzzleShakeIntensity = 0.05f;

    [Tooltip("Thời gian rung camera khi bắn nòng súng (giây)")]
    [SerializeField] private float muzzleShakeDuration = 0.1f;

    [Tooltip("Bật rung camera khi đạn pháo rơi trúng người mục tiêu")]
    [SerializeField] private bool enableMortarImpactShake = true;

    [Tooltip("Độ mạnh rung camera khi đạn pháo rơi trúng đích")]
    [SerializeField] private float mortarImpactShakeIntensity = 0.08f;

    [Tooltip("Thời gian rung camera khi đạn pháo rơi trúng đích (giây)")]
    [SerializeField] private float mortarImpactShakeDuration = 0.12f;

    [Header("── 5. Chế Độ Kích Hoạt Đạn (Animation Event & Timing) ─")]
    [Tooltip("BẬT (Khuyên dùng): Lắng nghe Animation Event (OnAnimFire, OnAnimFireActiveSkill, OnAnimFireUltimateSkill) cắm trực tiếp trên clip timeline.\nTẮT: Tự động đếm theo số Frame cài đặt bên dưới.")]
    [SerializeField] private bool useAnimationEvents = true;

    [Tooltip("Đồng bộ thời gian bay của đạn đúng bằng khoảng cách giữa lúc bắn (OnAnimFire) và lúc trúng (OnAnimHit)")]
    [SerializeField] private bool syncFlightWithHits = true;

    [Tooltip("Tốc độ khung hình chuẩn của Animation Clip (FPS: 30)")]
    [SerializeField] private float animationFps = 30f;

    [Header("   ↳ Frame Canh Giờ Dự Phòng (Fallback Timing)")]
    [Tooltip("Khung hình bóp cò bắn Đánh Thường (dùng khi tắt Event hoặc clip thiếu Event)")]
    [SerializeField] private int fireFrame = 10;

    [Tooltip("Khung hình đạn cắm vào mục tiêu Đánh Thường")]
    [SerializeField] private int hitFrame = 17;

    [Tooltip("Khung hình bắn đạn pháo Chiến Kỹ (ActiveSkill)")]
    [SerializeField] private int activeSkillFireFrame = 15;

    [Tooltip("Khung hình đạn pháo Chiến Kỹ rơi trúng mục tiêu")]
    [SerializeField] private int activeSkillHitFrame = 35;

    [Tooltip("Khung hình bắn đạn pháo Tuyệt Kỹ (UltimateSkill)")]
    [SerializeField] private int ultimateSkillFireFrame = 25;

    [Tooltip("Khung hình đạn pháo Tuyệt Kỹ rơi trúng mục tiêu")]
    [SerializeField] private int ultimateSkillHitFrame = 50;

    // ── C# Events trong Bridge (Dành cho View / UI / Audio bên ngoài lắng nghe) ──
    /// <summary>Bắn ra khi bất kỳ loạt đạn nào được phóng ra: (Loại kỹ năng, Danh sách mục tiêu).</summary>
    public event Action<SkillType, List<HeroCombatController>> OnBulletsFired;

    /// <summary>Bắn ra khi 1 viên đạn rơi trúng người 1 mục tiêu: (Loại kỹ năng, Mục tiêu, Vị trí chạm đích).</summary>
    public event Action<SkillType, HeroCombatController, Vector3> OnBulletHitTarget;

    /// <summary>Bắn ra khi đạn Đánh Thường được bắn.</summary>
    public event Action OnNormalAttackFired;

    /// <summary>Bắn ra khi loạt đạn Chiến Kỹ được bắn tới danh sách mục tiêu.</summary>
    public event Action<List<HeroCombatController>> OnActiveSkillFired;

    /// <summary>Bắn ra khi loạt đạn Tuyệt Kỹ được bắn tới danh sách đồng đội.</summary>
    public event Action<List<HeroCombatController>> OnUltimateSkillFired;

    private CharacterSockets sockets;
    private HeroCombatAnimationView animView;
    private HeroCombatController combatController;
    private Coroutine activeFrameCoroutine;
    private Coroutine activeShakeCoroutine;
    private Coroutine activeBarrageCoroutine;
    private bool hasFiredThisAttack = false;
    private SkillType currentExecutingSkillType = SkillType.NormalAttack;

    // Cache thời lượng bay tính trước (0 GC Alloc trên Mobile)
    private float cachedFlightDurationNormal = -1f;
    private float cachedFlightDurationActive = -1f;
    private float cachedFlightDurationUltimate = -1f;

    // Cache fallback prefab dùng chung nếu dev quên gán trong Inspector
    private static IrinaVFXNormalAttack s_sharedFallbackNormalAttackPrefab;

    private void Awake()
    {
        EnsureControllersBound();
    }

    private void Start()
    {
        EnsureControllersBound();
        PreloadAndCacheFlightDurations();
    }

    private void OnEnable()
    {
        SubscribeEvents();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
        StopAllActiveRoutines();
        hasFiredThisAttack = false;
        currentExecutingSkillType = SkillType.NormalAttack;
    }

    private void StopAllActiveRoutines()
    {
        if (activeFrameCoroutine != null)
        {
            StopCoroutine(activeFrameCoroutine);
            activeFrameCoroutine = null;
        }

        if (activeShakeCoroutine != null)
        {
            StopCoroutine(activeShakeCoroutine);
            activeShakeCoroutine = null;
        }

        if (activeBarrageCoroutine != null)
        {
            StopCoroutine(activeBarrageCoroutine);
            activeBarrageCoroutine = null;
        }
    }

    private void EnsureControllersBound()
    {
        if (combatController == null || combatController.RuntimeStats == null)
        {
            HeroCombatController[] controllers = GetComponentsInParent<HeroCombatController>(true);
            if (controllers != null && controllers.Length > 0)
            {
                combatController = null;
                for (int i = controllers.Length - 1; i >= 0; i--)
                {
                    if (controllers[i] != null && controllers[i].RuntimeStats != null)
                    {
                        combatController = controllers[i];
                        break;
                    }
                }
                if (combatController == null)
                {
                    combatController = controllers[controllers.Length - 1];
                }
            }
            else
            {
                combatController = GetComponent<HeroCombatController>() ?? GetComponentInChildren<HeroCombatController>(true);
            }
        }

        if (animView == null)
        {
            HeroCombatAnimationView[] views = GetComponentsInParent<HeroCombatAnimationView>(true);
            if (views != null && views.Length > 0)
            {
                animView = views[views.Length - 1];
            }
            else
            {
                animView = GetComponent<HeroCombatAnimationView>() ?? GetComponentInChildren<HeroCombatAnimationView>(true);
            }
        }

        if (sockets == null)
        {
            CharacterSockets[] allSockets = GetComponentsInParent<CharacterSockets>(true);
            if (allSockets != null && allSockets.Length > 0)
            {
                sockets = allSockets[allSockets.Length - 1];
            }
            else
            {
                sockets = GetComponent<CharacterSockets>() ?? GetComponentInChildren<CharacterSockets>(true);
            }
        }
    }

    private void SubscribeEvents()
    {
        EnsureControllersBound();

        if (animView != null)
        {
            animView.OnSkillAttackStarted -= HandleSkillAttackStarted;
            animView.OnSkillAttackStarted += HandleSkillAttackStarted;
            animView.OnAnimationHit -= HandleAnimationHit;
            animView.OnAnimationHit += HandleAnimationHit;
            animView.OnAnimationComplete -= HandleAnimationComplete;
            animView.OnAnimationComplete += HandleAnimationComplete;
        }

        if (combatController != null)
        {
            combatController.OnAttackPerformed -= HandleAttackStarted;
            combatController.OnAttackPerformed += HandleAttackStarted;
            combatController.OnSkillExecuted -= HandleSkillExecuted;
            combatController.OnSkillExecuted += HandleSkillExecuted;
            combatController.OnUltimateUnleashed -= HandleUltimateUnleashed;
            combatController.OnUltimateUnleashed += HandleUltimateUnleashed;
        }
    }

    private void UnsubscribeEvents()
    {
        if (animView != null)
        {
            animView.OnSkillAttackStarted -= HandleSkillAttackStarted;
            animView.OnAnimationHit -= HandleAnimationHit;
            animView.OnAnimationComplete -= HandleAnimationComplete;
        }

        if (combatController != null)
        {
            combatController.OnAttackPerformed -= HandleAttackStarted;
            combatController.OnSkillExecuted -= HandleSkillExecuted;
            combatController.OnUltimateUnleashed -= HandleUltimateUnleashed;
        }
    }

    private void HandleAnimationComplete()
    {
        hasFiredThisAttack = false;
        currentExecutingSkillType = SkillType.NormalAttack;
    }

    private void HandleAttackStarted(HeroCombatController target, DamageResult damage)
    {
        currentExecutingSkillType = SkillType.NormalAttack;
        hasFiredThisAttack = false;

        if (!useAnimationEvents && activeFrameCoroutine == null)
        {
            activeFrameCoroutine = StartCoroutine(SkillTimingRoutine(SkillType.NormalAttack, fireFrame));
        }
    }

    private void HandleSkillExecuted(SkillResult result)
    {
        if (!result.IsSuccess) return;
        currentExecutingSkillType = result.SkillType;
        hasFiredThisAttack = false;

        if (!useAnimationEvents && activeFrameCoroutine == null)
        {
            int targetFrame = result.SkillType == SkillType.NormalAttack ? fireFrame : activeSkillFireFrame;
            activeFrameCoroutine = StartCoroutine(SkillTimingRoutine(result.SkillType, targetFrame));
        }
    }

    private void HandleUltimateUnleashed(HeroCombatController target)
    {
        currentExecutingSkillType = SkillType.Ultimate;
        hasFiredThisAttack = false;

        if (!useAnimationEvents && activeFrameCoroutine == null)
        {
            activeFrameCoroutine = StartCoroutine(SkillTimingRoutine(SkillType.Ultimate, ultimateSkillFireFrame));
        }
    }

    private void HandleSkillAttackStarted(SkillType skillType)
    {
        currentExecutingSkillType = skillType;
        hasFiredThisAttack = false;

        if (!useAnimationEvents)
        {
            if (activeFrameCoroutine != null) StopCoroutine(activeFrameCoroutine);
            int targetFrame = skillType switch
            {
                SkillType.ActiveSkill => activeSkillFireFrame,
                SkillType.Ultimate => ultimateSkillFireFrame,
                _ => fireFrame
            };
            activeFrameCoroutine = StartCoroutine(SkillTimingRoutine(skillType, targetFrame));
        }
    }

    private IEnumerator SkillTimingRoutine(SkillType skillType, int targetFrame)
    {
        float fireDelay = Mathf.Max(0f, targetFrame / Mathf.Max(1f, animationFps));
        if (fireDelay > 0f)
        {
            yield return new WaitForSeconds(fireDelay);
        }

        if (!hasFiredThisAttack && currentExecutingSkillType == skillType)
        {
            ExecuteFireBySkillType(skillType);
        }

        activeFrameCoroutine = null;
    }

    private void HandleAnimationHit(int hitIndex)
    {
        // Dự phòng an toàn: Nếu clip chưa kịp cắm OnAnimFire và tắt Frame Timing,
        // bắn tức thì tại Hit để đảm bảo không bao giờ bị nuốt hiệu ứng
        if (!hasFiredThisAttack)
        {
            ExecuteFireBySkillType(currentExecutingSkillType);
        }
    }

    // ── ANIMATION EVENTS TRONG EFFECTBRIDGE (Tuân Thủ Quy Chuẩn Rule 2) ──────────

    /// <summary>
    /// Animation Event đa năng: Tự động phát hiện chiêu thức hiện tại (Đánh Thường, Chiến Kỹ hoặc Tuyệt Kỹ)
    /// để kích hoạt loại đạn tương ứng. Animator chỉ cần chọn hàm này trên bất kỳ clip nào!
    /// Tên Function trong Unity Animation Event: OnAnimFire
    /// </summary>
    public void OnAnimFire()
    {
        ExecuteFireBySkillType(currentExecutingSkillType);
    }

    /// <summary>
    /// Animation Event chỉ định rõ cho Đánh Thường.
    /// Tên Function trong Unity Animation Event: OnAnimFireNormalAttack
    /// </summary>
    public void OnAnimFireNormalAttack()
    {
        FireNormalAttackBullet();
    }

    /// <summary>
    /// Animation Event chỉ định rõ cho Chiến Kỹ (ActiveSkill).
    /// Tên Function trong Unity Animation Event: OnAnimFireActiveSkill
    /// </summary>
    public void OnAnimFireActiveSkill()
    {
        FireActiveSkillBullets();
    }

    /// <summary>
    /// Animation Event chỉ định rõ cho Tuyệt Kỹ (UltimateSkill).
    /// Tên Function trong Unity Animation Event: OnAnimFireUltimateSkill
    /// </summary>
    public void OnAnimFireUltimateSkill()
    {
        FireUltimateSkillBullets();
    }

    /// <summary>
    /// Animation Event tiện ích cho các kỹ năng pháo (Active / Ultimate).
    /// Tên Function trong Unity Animation Event: OnAnimFireSkill
    /// </summary>
    public void OnAnimFireSkill()
    {
        if (currentExecutingSkillType == SkillType.Ultimate)
        {
            FireUltimateSkillBullets();
        }
        else
        {
            FireActiveSkillBullets();
        }
    }

    private void ExecuteFireBySkillType(SkillType skillType)
    {
        switch (skillType)
        {
            case SkillType.ActiveSkill:
                FireActiveSkillBullets();
                break;
            case SkillType.Ultimate:
                FireUltimateSkillBullets();
                break;
            default:
                FireNormalAttackBullet();
                break;
        }
    }

    // ── XỬ LÝ BẮN ĐẠN CHI TIẾT CHO TỪNG LOẠI KỸ NĂNG ─────────────────────────

    /// <summary>
    /// Bắn 1 viên đạn Đánh Thường từ họng súng của Irina tới mục tiêu kẻ địch.
    /// </summary>
    [ContextMenu("⚡ Test Bắn Đạn (Normal Attack)")]
    public void FireNormalAttackBullet()
    {
        FireNormalAttackBullet(-1f);
    }

    /// <summary>
    /// Bắn viên đạn Đánh Thường với thời gian bay đồng bộ Frame (giây).
    /// </summary>
    public void FireNormalAttackBullet(float customFlightDuration)
    {
        EnsureControllersBound();

        if (hasFiredThisAttack && customFlightDuration > 0f) return;
        hasFiredThisAttack = true;

        if (activeFrameCoroutine != null)
        {
            StopCoroutine(activeFrameCoroutine);
            activeFrameCoroutine = null;
        }

        HeroCombatController target = combatController != null ? combatController.CurrentTarget : null;
        if (target == null && combatController != null)
        {
            var targets = combatController.GetCurrentTargets(0);
            if (targets != null && targets.Count > 0) target = targets[0];
        }

        Vector3 muzzlePos = GetMuzzlePosition();
        Transform rootTransform = GetCharacterRootTransform();
        Quaternion rootRot = rootTransform.rotation;

        // 1. Muzzle Flash
        SpawnMuzzleFlash(muzzlePos, rootRot);

        // 2. Camera Shake
        if (enableMuzzleShake)
        {
            TriggerCameraShake(muzzleShakeDuration, muzzleShakeIntensity);
        }

        // 3. Chuẩn bị Prefab
        IrinaVFXNormalAttack prefabToUse = normalAttackVfxPrefab != null ? normalAttackVfxPrefab : GetOrCreateFallbackNormalAttackPrefab();

        // 4. Thời lượng bay
        float flightDuration = customFlightDuration > 0f ? customFlightDuration : GetOrCalculateFlightDuration(SkillType.NormalAttack);

        // 5. Phóng đạn thẳng
        if (prefabToUse != null)
        {
            IrinaVFXNormalAttack bulletInstance = Instantiate(prefabToUse, muzzlePos, rootRot);
            bulletInstance.Launch(muzzlePos, target, flightDuration, () =>
            {
                Vector3 hitPos = target != null ? target.transform.position + Vector3.up * 1.1f : muzzlePos + rootTransform.forward * 8f;
                OnBulletHitTarget?.Invoke(SkillType.NormalAttack, target, hitPos);
            });
        }

        // 6. Phát C# Event
        List<HeroCombatController> firedTargets = new List<HeroCombatController>();
        if (target != null) firedTargets.Add(target);
        OnBulletsFired?.Invoke(SkillType.NormalAttack, firedTargets);
        OnNormalAttackFired?.Invoke();
    }

    /// <summary>
    /// Bắn loạt đạn pháo (Mortar) cho Chiến Kỹ (ActiveSkill) - vút lên trời rồi rơi thẳng đứng xuống người từng mục tiêu.
    /// Số lượng đạn tạo ra tự động thích ứng 1:1 theo số lượng mục tiêu thực tế nhận hiệu ứng.
    /// </summary>
    [ContextMenu("⚡ Test Bắn Đạn Pháo (Active Skill)")]
    public void FireActiveSkillBullets()
    {
        FireSkillMortarBarrage(SkillType.ActiveSkill);
    }

    /// <summary>
    /// Bắn loạt đạn pháo (Mortar) cho Tuyệt Kỹ (UltimateSkill) - vút lên trời rồi rơi thẳng đứng xuống người toàn bộ đồng đội.
    /// Số lượng đạn tạo ra tự động thích ứng 1:1 theo số lượng mục tiêu thực tế nhận hiệu ứng.
    /// </summary>
    [ContextMenu("⚡ Test Bắn Đạn Pháo (Ultimate Skill)")]
    public void FireUltimateSkillBullets()
    {
        FireSkillMortarBarrage(SkillType.Ultimate);
    }

    /// <summary>
    /// Logic bắn loạt đạn pháo chung cho cả ActiveSkill và UltimateSkill:
    /// Tìm toàn bộ mục tiêu -> Sinh đúng bấy nhiêu viên đạn -> Cho bay vút lên trời và rơi xuống người từng mục tiêu.
    /// </summary>
    private void FireSkillMortarBarrage(SkillType skillType)
    {
        EnsureControllersBound();

        if (hasFiredThisAttack) return;
        hasFiredThisAttack = true;

        if (activeFrameCoroutine != null)
        {
            StopCoroutine(activeFrameCoroutine);
            activeFrameCoroutine = null;
        }

        // 1. Lấy toàn bộ danh sách mục tiêu thực tế của kỹ năng
        List<HeroCombatController> targets = ResolveSkillTargets(skillType);
        if (targets == null || targets.Count == 0)
        {
            // Dự phòng an toàn nếu không tìm thấy ai (tự nhắm vào bản thân hoặc vị trí phía trước)
            targets = new List<HeroCombatController>();
            if (combatController != null) targets.Add(combatController);
        }

        Vector3 muzzlePos = GetMuzzlePosition();
        Transform rootTransform = GetCharacterRootTransform();
        Quaternion rootRot = rootTransform.rotation;

        // 2. Muzzle Flash & Camera Shake khi nổ súng phóng pháo
        SpawnMuzzleFlash(muzzlePos, rootRot);
        if (enableMuzzleShake)
        {
            TriggerCameraShake(muzzleShakeDuration, muzzleShakeIntensity);
        }

        // 3. Chọn Prefab đạn phù hợp
        IrinaVFXNormalAttack prefabToUse = null;
        if (skillType == SkillType.ActiveSkill)
        {
            prefabToUse = activeSkillBulletPrefab != null ? activeSkillBulletPrefab : (normalAttackVfxPrefab != null ? normalAttackVfxPrefab : GetOrCreateFallbackNormalAttackPrefab());
        }
        else // Ultimate
        {
            prefabToUse = ultimateBulletPrefab != null ? ultimateBulletPrefab : (activeSkillBulletPrefab != null ? activeSkillBulletPrefab : (normalAttackVfxPrefab != null ? normalAttackVfxPrefab : GetOrCreateFallbackNormalAttackPrefab()));
        }

        // 4. Lấy thời lượng bay đồng bộ Animation
        float flightDuration = GetOrCalculateFlightDuration(skillType);

        // 5. Phóng đạn pháo tới từng mục tiêu
        if (activeBarrageCoroutine != null) StopCoroutine(activeBarrageCoroutine);

        if (multiBulletStaggerDelay > 0.001f && targets.Count > 1)
        {
            activeBarrageCoroutine = StartCoroutine(MortarBarrageRoutine(prefabToUse, muzzlePos, targets, flightDuration, skillType));
        }
        else
        {
            for (int i = 0; i < targets.Count; i++)
            {
                Vector3 spread = CalculateSpreadOffset(i, targets.Count, rootTransform);
                LaunchSingleMortarBullet(prefabToUse, muzzlePos, targets[i], flightDuration, spread, skillType);
            }
        }

        // 6. Phát C# Event trong Bridge
        OnBulletsFired?.Invoke(skillType, targets);
        if (skillType == SkillType.ActiveSkill)
        {
            OnActiveSkillFired?.Invoke(targets);
        }
        else if (skillType == SkillType.Ultimate)
        {
            OnUltimateSkillFired?.Invoke(targets);
        }
    }

    private IEnumerator MortarBarrageRoutine(
        IrinaVFXNormalAttack prefab,
        Vector3 muzzlePos,
        List<HeroCombatController> targets,
        float flightDuration,
        SkillType skillType)
    {
        Transform rootTransform = GetCharacterRootTransform();
        for (int i = 0; i < targets.Count; i++)
        {
            Vector3 spread = CalculateSpreadOffset(i, targets.Count, rootTransform);
            LaunchSingleMortarBullet(prefab, muzzlePos, targets[i], flightDuration, spread, skillType);

            if (i < targets.Count - 1 && multiBulletStaggerDelay > 0f)
            {
                yield return new WaitForSeconds(multiBulletStaggerDelay);
            }
        }

        activeBarrageCoroutine = null;
    }

    private void LaunchSingleMortarBullet(
        IrinaVFXNormalAttack prefab,
        Vector3 muzzlePos,
        HeroCombatController target,
        float flightDuration,
        Vector3 spreadOffset,
        SkillType skillType)
    {
        if (prefab == null) return;

        // Khởi tạo đạn pháo với góc quay ngửa lên trời
        Vector3 initialUpDir = Vector3.up * mortarApexHeight + spreadOffset * 0.5f;
        Quaternion launchRot = Quaternion.LookRotation(initialUpDir != Vector3.zero ? initialUpDir : Vector3.up);

        IrinaVFXNormalAttack bulletInstance = Instantiate(prefab, muzzlePos, launchRot);

        bulletInstance.LaunchMortar(
            muzzlePos,
            target,
            flightDuration,
            () =>
            {
                // Khi viên đạn rơi trúng người mục tiêu
                Vector3 hitPos = target != null ? target.transform.position + Vector3.up * 1.1f : muzzlePos;
                if (enableMortarImpactShake)
                {
                    TriggerCameraShake(mortarImpactShakeDuration, mortarImpactShakeIntensity);
                }
                OnBulletHitTarget?.Invoke(skillType, target, hitPos);
            },
            mortarApexHeight,
            spreadOffset,
            skillHitImpactPrefab
        );
    }

    /// <summary>
    /// Tính độ lệch ngang hình rẽ quạt (Fan Spread) khi bắn nhiều viên đạn cùng lúc.
    /// Giúp các viên đạn xòe rộng lên bầu trời như đài phun pháo hoa rồi mới chúc xuống mục tiêu.
    /// </summary>
    private Vector3 CalculateSpreadOffset(int bulletIndex, int totalBullets, Transform rootTransform)
    {
        if (totalBullets <= 1) return Vector3.zero;

        float spreadFraction = ((float)bulletIndex / (totalBullets - 1)) - 0.5f; // [-0.5 đến 0.5]
        Vector3 rightOffset = rootTransform.right * (spreadFraction * multiBulletSpread * 2.2f);
        Vector3 forwardOffset = rootTransform.forward * (Mathf.Sin(bulletIndex * 1.7f) * multiBulletSpread * 0.4f);

        return rightOffset + forwardOffset;
    }

    /// <summary>
    /// Tìm danh sách toàn bộ mục tiêu chịu tác động của kỹ năng hiện tại (đơn thể hoặc toàn đội).
    /// </summary>
    public List<HeroCombatController> ResolveSkillTargets(SkillType skillType)
    {
        EnsureControllersBound();
        List<HeroCombatController> result = new List<HeroCombatController>();

        if (combatController != null)
        {
            // 1. Đọc danh sách mục tiêu từ thức hiện tại của CombatController
            var targets = combatController.GetCurrentTargets(0);
            if (targets != null && targets.Count > 0)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    var t = targets[i];
                    if (t != null && !t.IsDead && !result.Contains(t))
                    {
                        result.Add(t);
                    }
                }
            }

            // 2. Nếu rỗng, quét toàn bộ các thức của kỹ năng
            if (result.Count == 0)
            {
                var allTargets = combatController.GetAllCurrentTargets();
                if (allTargets != null && allTargets.Count > 0)
                {
                    for (int i = 0; i < allTargets.Count; i++)
                    {
                        var t = allTargets[i];
                        if (t != null && !t.IsDead && !result.Contains(t))
                        {
                            result.Add(t);
                        }
                    }
                }
            }

            // 3. Nếu vẫn rỗng, kiểm tra mục tiêu chính
            if (result.Count == 0 && combatController.CurrentTarget != null && !combatController.CurrentTarget.IsDead)
            {
                result.Add(combatController.CurrentTarget);
            }
        }

        // 4. Nếu là chiêu hồi máu (Active / Ultimate) mà chưa có mục tiêu (ví dụ test ngoài trận),
        // fallback về chính Irina
        if (result.Count == 0)
        {
            if (combatController != null && !combatController.IsDead)
            {
                result.Add(combatController);
            }
            else
            {
                HeroCombatController myHero = GetComponent<HeroCombatController>() ?? GetComponentInParent<HeroCombatController>();
                if (myHero != null) result.Add(myHero);
            }
        }

        return result;
    }

    // ── TÍNH TOÁN VÀ CACHE THỜI GIAN BAY ĐỒNG BỘ ANIMATION ─────────────────────

    private void PreloadAndCacheFlightDurations()
    {
        cachedFlightDurationNormal = CalculateFlightDurationFromClip(SkillType.NormalAttack);
        cachedFlightDurationActive = CalculateFlightDurationFromClip(SkillType.ActiveSkill);
        cachedFlightDurationUltimate = CalculateFlightDurationFromClip(SkillType.Ultimate);
    }

    private float GetOrCalculateFlightDuration(SkillType skillType)
    {
        switch (skillType)
        {
            case SkillType.ActiveSkill:
                if (cachedFlightDurationActive > 0f) return cachedFlightDurationActive;
                cachedFlightDurationActive = CalculateFlightDurationFromClip(SkillType.ActiveSkill);
                return cachedFlightDurationActive;

            case SkillType.Ultimate:
                if (cachedFlightDurationUltimate > 0f) return cachedFlightDurationUltimate;
                cachedFlightDurationUltimate = CalculateFlightDurationFromClip(SkillType.Ultimate);
                return cachedFlightDurationUltimate;

            default:
                if (cachedFlightDurationNormal > 0f) return cachedFlightDurationNormal;
                cachedFlightDurationNormal = CalculateFlightDurationFromClip(SkillType.NormalAttack);
                return cachedFlightDurationNormal;
        }
    }

    private float CalculateFlightDurationFromClip(SkillType skillType)
    {
        if (syncFlightWithHits && animView != null)
        {
            AnimationClip clip = animView.GetSkillAnimationClip(skillType);
            if (clip != null && clip.events != null && clip.events.Length > 0)
            {
                float fireTime = -1f;
                float hitTime = -1f;

                foreach (var ev in clip.events)
                {
                    bool isFireEvent = ev.functionName == "OnAnimFire" || ev.functionName == nameof(OnAnimFire);
                    if (skillType == SkillType.ActiveSkill)
                    {
                        isFireEvent |= ev.functionName == "OnAnimFireActiveSkill" || ev.functionName == nameof(OnAnimFireActiveSkill);
                    }
                    else if (skillType == SkillType.Ultimate)
                    {
                        isFireEvent |= ev.functionName == "OnAnimFireUltimateSkill" || ev.functionName == nameof(OnAnimFireUltimateSkill);
                    }

                    if (isFireEvent && fireTime < 0f)
                    {
                        fireTime = ev.time;
                    }
                    else if (ev.functionName == "OnAnimHit" && hitTime < 0f)
                    {
                        hitTime = ev.time;
                    }
                }

                if (fireTime >= 0f && hitTime > fireTime)
                {
                    return hitTime - fireTime;
                }
            }
        }

        // Fallback: Tính theo cấu hình frame trên Inspector
        if (syncFlightWithHits)
        {
            int fFrame = skillType switch
            {
                SkillType.ActiveSkill => activeSkillFireFrame,
                SkillType.Ultimate => ultimateSkillFireFrame,
                _ => fireFrame
            };
            int hFrame = skillType switch
            {
                SkillType.ActiveSkill => activeSkillHitFrame,
                SkillType.Ultimate => ultimateSkillHitFrame,
                _ => hitFrame
            };

            int flightFrames = Mathf.Max(1, hFrame - fFrame);
            return flightFrames / Mathf.Max(1f, animationFps);
        }

        return -1f;
    }

    // ── TIỆN ÍCH HELPER & VISUAL ──────────────────────────────────────────────

    private Vector3 GetMuzzlePosition()
    {
        EnsureControllersBound();

        Transform rootTransform = GetCharacterRootTransform();
        Vector3 rootPos = rootTransform.position;

        if (sockets != null && sockets.WeaponSocket != null && sockets.WeaponSocket != transform && sockets.WeaponSocket != sockets.transform)
        {
            Vector3 pos = sockets.WeaponPosition;
            if (pos.y > rootPos.y + 0.3f && pos.y < rootPos.y + 2.5f)
            {
                return pos;
            }
        }

        Vector3 forward = rootTransform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        forward.Normalize();

        Vector3 right = Vector3.Cross(Vector3.up, forward);
        return rootPos + Vector3.up * 1.15f + forward * 0.45f + right * 0.15f;
    }

    private Transform GetCharacterRootTransform()
    {
        return (combatController != null) ? combatController.transform : (transform.root != null ? transform.root : transform);
    }

    private void SpawnMuzzleFlash(Vector3 muzzlePos, Quaternion rootRot)
    {
        if (muzzleFlashPrefab != null)
        {
            GameObject flash = Instantiate(muzzleFlashPrefab, muzzlePos, rootRot);
            Destroy(flash, muzzleFlashLifetime);
        }
    }

    private void TriggerCameraShake(float duration, float magnitude)
    {
        Camera mainCam = Camera.main;
        if (mainCam == null) return;

        if (activeShakeCoroutine != null) StopCoroutine(activeShakeCoroutine);
        activeShakeCoroutine = StartCoroutine(CameraShakeRoutine(mainCam, duration, magnitude));
    }

    private IEnumerator CameraShakeRoutine(Camera cam, float duration, float magnitude)
    {
        Vector3 originalPos = cam.transform.position;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float damper = 1f - Mathf.Clamp01(elapsed / duration);
            Vector3 randomOffset = UnityEngine.Random.insideUnitSphere * (magnitude * damper);
            cam.transform.position = originalPos + randomOffset;
            yield return null;
        }

        cam.transform.position = originalPos;
        activeShakeCoroutine = null;
    }

    private static IrinaVFXNormalAttack GetOrCreateFallbackNormalAttackPrefab()
    {
        if (s_sharedFallbackNormalAttackPrefab != null) return s_sharedFallbackNormalAttackPrefab;

        GameObject bulletGo = new GameObject("[Fallback_Irina_VFX_Bullet]");
        bulletGo.hideFlags = HideFlags.HideAndDontSave;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        visual.transform.SetParent(bulletGo.transform, false);
        visual.transform.localScale = new Vector3(0.15f, 0.15f, 0.4f);

        Collider col = visual.GetComponent<Collider>();
        if (col != null) Destroy(col);

        s_sharedFallbackNormalAttackPrefab = bulletGo.AddComponent<IrinaVFXNormalAttack>();
        bulletGo.SetActive(false);

        return s_sharedFallbackNormalAttackPrefab;
    }
}
