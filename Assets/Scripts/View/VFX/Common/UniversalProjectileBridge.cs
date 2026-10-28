using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Chế độ bắn của nhân vật khi cầm 2 súng (Dual Wield / Akimbo):
/// - Single: Chỉ bắn 1 súng chính (Tay phải / WeaponSocket).
/// - Alternating: Tự động luân phiên đổi tay (Phải -> Trái -> Phải -> Trái...) mỗi lần gọi OnAnimFire.
/// - BothSimultaneous: Bắn cả 2 khẩu cùng lúc tại mỗi frame OnAnimFire (2 nòng cùng khạc lửa & phóng 2 viên đạn).
/// </summary>
public enum DualWieldFireMode
{
    Single,             // Chỉ bắn 1 súng chính (Right / Main)
    Alternating,        // Tự động luân phiên đổi tay (Phải -> Trái -> Phải -> Trái...) mỗi khi OnAnimFire được gọi
    BothSimultaneous    // Bắn cả 2 khẩu cùng lúc tại mỗi frame OnAnimFire
}

/// <summary>
/// [View / VFX / Hero] Cầu nối đa năng quản lý bắn đạn (Universal Projectile Bridge) cho BẤT KỲ TƯỚNG ĐÁNH XA NÀO:
/// - Hỗ trợ cả nhân vật cầm 1 súng / 1 cung lẫn 2 súng (Dual Wield / Song Súng).
/// - Hỗ trợ toàn bộ các hình thái tấn công từ xa:
///   + Đạn súng / tia sáng bắn thẳng tắp tới ngực đối thủ (Straight).
///   + Cung tên / phi tiêu / ném dao / cầu lửa bay vồng (Parabola).
///   + Pháo kích / thiên thạch / mưa tên vút lên trời rồi chúc thẳng đứng xuống người mục tiêu (MortarSkyDrop).
/// - Tự động đồng bộ thời gian bay (Flight Duration) = đúng bằng khoảng cách từ frame bắn (OnAnimFire)
///   tới frame gây sát thương (OnAnimHit) trên timeline của Animation Clip.
/// - Hỗ trợ bắn 2 súng: Luân phiên (Phải/Trái) hoặc Bắn đồng loạt cả 2 súng (Dual Fire).
/// - Tích hợp đầy đủ Animation Events chuẩn: [OnAnimFire], [OnAnimFireRight], [OnAnimFireLeft], [OnAnimFireDual], [OnAnimFireNormalAttack]...
/// - Tuân thủ nghiêm ngặt Quy Chuẩn Animation & VFX (.agents/rules/character_animation_and_vfx_system.md).
/// </summary>
[RequireComponent(typeof(CharacterSockets))]
public class UniversalProjectileBridge : MonoBehaviour
{
    [Serializable]
    public class SkillProjectileSettings
    {
        [Tooltip("Prefab viên đạn gắn component HeroProjectileBullet")]
        public HeroProjectileBullet projectilePrefab;

        [Tooltip("Prefab tia lóe / khói / ánh sáng tại điểm bắn khi phóng đạn (Muzzle Flash)")]
        public GameObject muzzleFlashPrefab;

        [Tooltip("Prefab hiệu ứng nổ / tóe tia lửa khi đạn chạm đích (nếu để trống sẽ dùng hiệu ứng mặc định của Prefab đạn)")]
        public GameObject hitImpactPrefab;

        [Tooltip("Chế độ quỹ đạo bay của đạn")]
        public ProjectileTrajectory trajectory = ProjectileTrajectory.Straight;

        [Tooltip("Tốc độ bay của viên đạn (m/s) (dùng khi không đồng bộ theo Hit Frame)")]
        [Range(5f, 60f)]
        public float speed = 32f;

        [Tooltip("Độ cao vồng lên (mét) khi bay theo quỹ đạo Parabola")]
        [Range(0f, 5f)]
        public float arcHeight = 1.0f;

        [Tooltip("Độ cao vút lên bầu trời (mét) khi bay theo quỹ đạo MortarSkyDrop")]
        [Range(3f, 15f)]
        public float mortarApexHeight = 7.5f;

        [Tooltip("Điểm neo phát đạn trên cơ thể Hero")]
        public EffectVfxSocket launchSocket = EffectVfxSocket.Weapon;

        [Tooltip("Điểm neo tùy chỉnh riêng cho súng phải/chính (nếu gán sẽ ưu tiên dùng thay cho Socket chuẩn)")]
        public Transform customLaunchTransform;

        [Header("── Thiết Lập 2 Khẩu Súng (Dual Guns / Dual Wield) ──")]
        [Tooltip("Chế độ bắn khi cầm 2 súng: Đơn nòng, Luân phiên đổi tay (Phải/Trái), hoặc Cả 2 súng cùng lúc")]
        public DualWieldFireMode dualWieldMode = DualWieldFireMode.Single;

        [Tooltip("Điểm neo nòng súng tay trái (nếu để trống sẽ tự động đọc từ CharacterSockets.LeftWeaponSocket)")]
        public Transform customLeftLaunchTransform;

        [Tooltip("Prefab tia lóe đầu nòng súng tay trái (nếu để trống sẽ dùng chung Muzzle Flash với tay phải)")]
        public GameObject leftMuzzleFlashPrefab;

        [Header("── Đa Mục Tiêu & Rung Màn Hình ──────────────────")]
        [Tooltip("Độ xòe / tản ngang khi bắn nhiều mục tiêu cùng lúc để đạn không bị đè trùng nhau (mét)")]
        [Range(0f, 2f)]
        public float multiBulletSpread = 0.5f;

        [Tooltip("Độ trễ phóng giữa các viên đạn khi bắn nhiều mục tiêu (giây, 0 = bắn đồng loạt)")]
        [Range(0f, 0.2f)]
        public float multiBulletStaggerDelay = 0.05f;

        [Tooltip("Bật rung nhẹ camera khi phát đạn")]
        public bool enableMuzzleShake = true;

        [Tooltip("Thời gian rung nòng (giây)")]
        public float muzzleShakeDuration = 0.1f;

        [Tooltip("Độ mạnh rung nòng")]
        public float muzzleShakeIntensity = 0.05f;

        [Tooltip("Bật rung camera khi đạn rơi trúng đích")]
        public bool enableImpactShake = false;

        [Tooltip("Thời gian rung khi trúng đích (giây)")]
        public float impactShakeDuration = 0.12f;

        [Tooltip("Độ mạnh rung khi trúng đích")]
        public float impactShakeIntensity = 0.08f;
    }

    [Header("── 1. Cấu Hình Đánh Thường (Normal Attack) ──────────")]
    [SerializeField] private SkillProjectileSettings normalAttackSettings = new SkillProjectileSettings
    {
        trajectory = ProjectileTrajectory.Straight,
        speed = 32f,
        launchSocket = EffectVfxSocket.Weapon,
        enableMuzzleShake = true
    };

    [Header("── 2. Cấu Hình Chiến Kỹ (Active Skill) ──────────────")]
    [SerializeField] private SkillProjectileSettings activeSkillSettings = new SkillProjectileSettings
    {
        trajectory = ProjectileTrajectory.Straight,
        speed = 32f,
        launchSocket = EffectVfxSocket.Weapon,
        enableMuzzleShake = true
    };

    [Header("── 3. Cấu Hình Tuyệt Kỹ (Ultimate Skill) ────────────")]
    [SerializeField] private SkillProjectileSettings ultimateSkillSettings = new SkillProjectileSettings
    {
        trajectory = ProjectileTrajectory.MortarSkyDrop,
        speed = 35f,
        mortarApexHeight = 7.5f,
        launchSocket = EffectVfxSocket.Weapon,
        enableMuzzleShake = true,
        enableImpactShake = true
    };

    [Header("── 4. Chế Độ Kích Hoạt Đạn (Animation Event & Timing) ─")]
    [Tooltip("BẬT (Khuyên dùng): Lắng nghe Animation Event (OnAnimFire) trên timeline clip.\nTẮT: Tự động đếm theo Frame cài đặt dự phòng bên dưới.")]
    [SerializeField] private bool useAnimationEvents = true;

    [Tooltip("Đồng bộ thời gian bay của đạn đúng bằng khoảng cách giữa lúc bắn (OnAnimFire) và lúc chạm đòn (OnAnimHit)")]
    [SerializeField] private bool syncFlightWithHits = true;

    [Tooltip("Tốc độ khung hình Animation chuẩn (FPS: 30)")]
    [SerializeField] private float animationFps = 30f;

    [Header("   ↳ Frame Canh Giờ Dự Phòng (Fallback Timing)")]
    [SerializeField] private int normalFireFrame = 10;
    [SerializeField] private int normalHitFrame = 17;

    [SerializeField] private int activeSkillFireFrame = 15;
    [SerializeField] private int activeSkillHitFrame = 35;

    [SerializeField] private int ultimateSkillFireFrame = 25;
    [SerializeField] private int ultimateSkillHitFrame = 50;

    // ── C# Events ra ngoài (UI / Audio / View) ─────────────────
    public event Action<SkillType, List<HeroCombatController>> OnBulletsFired;
    public event Action<SkillType, HeroCombatController, Vector3> OnBulletHitTarget;

    private CharacterSockets sockets;
    private HeroCombatAnimationView animView;
    private HeroCombatController combatController;
    private HeroCombatController lastKnownTarget;

    private Coroutine activeFrameCoroutine;
    private Coroutine activeShakeCoroutine;
    private Coroutine activeBarrageCoroutine;

    private SkillType currentExecutingSkillType = SkillType.NormalAttack;
    private bool hasFiredThisAttack = false;
    private bool isNextShotLeftHand = false; // Phục vụ cơ chế bắn luân phiên 2 tay (Alternating)

    // Cache thời gian bay của đạn
    private float cachedFlightDurationNormal = -1f;
    private float cachedFlightDurationActive = -1f;
    private float cachedFlightDurationUltimate = -1f;

    private static HeroProjectileBullet s_sharedFallbackBulletPrefab;

    private void Awake()
    {
        EnsureControllersBound();
    }

    private void Start()
    {
        PreloadAndCacheFlightDurations();
    }

    private void OnEnable()
    {
        SubscribeEvents();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
        if (activeFrameCoroutine != null)
        {
            StopCoroutine(activeFrameCoroutine);
            activeFrameCoroutine = null;
        }
        if (activeBarrageCoroutine != null)
        {
            StopCoroutine(activeBarrageCoroutine);
            activeBarrageCoroutine = null;
        }
    }

    private void EnsureControllersBound()
    {
        if (sockets == null)
        {
            sockets = GetComponent<CharacterSockets>() ?? GetComponentInChildren<CharacterSockets>(true);
            if (sockets == null)
            {
                CharacterSockets[] allSockets = GetComponentsInParent<CharacterSockets>(true);
                if (allSockets != null && allSockets.Length > 0) sockets = allSockets[allSockets.Length - 1];
            }
        }

        if (combatController == null)
        {
            combatController = GetComponent<HeroCombatController>() ?? GetComponentInChildren<HeroCombatController>(true);
            if (combatController == null)
            {
                HeroCombatController[] controllers = GetComponentsInParent<HeroCombatController>(true);
                if (controllers != null && controllers.Length > 0) combatController = controllers[controllers.Length - 1];
            }
        }

        if (animView == null)
        {
            animView = GetComponent<HeroCombatAnimationView>() ?? GetComponentInChildren<HeroCombatAnimationView>(true);
            if (animView == null)
            {
                HeroCombatAnimationView[] views = GetComponentsInParent<HeroCombatAnimationView>(true);
                if (views != null && views.Length > 0) animView = views[views.Length - 1];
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
        isNextShotLeftHand = false;
        currentExecutingSkillType = SkillType.NormalAttack;
    }

    private void HandleAttackStarted(HeroCombatController target, DamageResult damage)
    {
        currentExecutingSkillType = SkillType.NormalAttack;
        hasFiredThisAttack = false;
        isNextShotLeftHand = false;
        if (target != null) lastKnownTarget = target;

        if (!useAnimationEvents && activeFrameCoroutine == null)
        {
            activeFrameCoroutine = StartCoroutine(SkillTimingRoutine(SkillType.NormalAttack, normalFireFrame));
        }
    }

    private void HandleSkillExecuted(SkillResult result)
    {
        if (!result.IsSuccess) return;
        currentExecutingSkillType = result.SkillType;
        hasFiredThisAttack = false;
        isNextShotLeftHand = false;
        if (result.MainTarget != null) lastKnownTarget = result.MainTarget;

        if (!useAnimationEvents && activeFrameCoroutine == null)
        {
            int targetFrame = result.SkillType == SkillType.NormalAttack ? normalFireFrame : activeSkillFireFrame;
            activeFrameCoroutine = StartCoroutine(SkillTimingRoutine(result.SkillType, targetFrame));
        }
    }

    private void HandleUltimateUnleashed(HeroCombatController target)
    {
        currentExecutingSkillType = SkillType.Ultimate;
        hasFiredThisAttack = false;
        isNextShotLeftHand = false;
        if (target != null) lastKnownTarget = target;

        if (!useAnimationEvents && activeFrameCoroutine == null)
        {
            activeFrameCoroutine = StartCoroutine(SkillTimingRoutine(SkillType.Ultimate, ultimateSkillFireFrame));
        }
    }

    private void HandleSkillAttackStarted(SkillType skillType)
    {
        currentExecutingSkillType = skillType;
        hasFiredThisAttack = false;
        isNextShotLeftHand = false;
        if (animView != null && animView.CurrentActionTarget != null)
        {
            lastKnownTarget = animView.CurrentActionTarget;
        }

        if (!useAnimationEvents)
        {
            if (activeFrameCoroutine != null) StopCoroutine(activeFrameCoroutine);
            int targetFrame = skillType switch
            {
                SkillType.ActiveSkill => activeSkillFireFrame,
                SkillType.Ultimate => ultimateSkillFireFrame,
                _ => normalFireFrame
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
            ExecuteFireBySkillType(skillType, 0);
        }

        activeFrameCoroutine = null;
    }

    private void HandleAnimationHit(int hitIndex)
    {
        // Dự phòng an toàn nếu animation chưa kịp kích hoạt OnAnimFire
        if (!hasFiredThisAttack)
        {
            ExecuteFireBySkillType(currentExecutingSkillType, 0);
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // CÁC ANIMATION EVENTS ĐẶT TRÊN TIMELINE (ANIMATION WINDOW)
    // ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// [Animation Event Đa Năng]: Tự động bắn theo chế độ cài đặt (Đơn, Luân phiên 2 tay, hoặc Cả 2 súng).
    /// Tên Function trong Animation Event: OnAnimFire
    /// </summary>
    public void OnAnimFire()
    {
        ExecuteFireBySkillType(currentExecutingSkillType, 0);
    }

    /// <summary>
    /// [Animation Event 2 Súng]: Bắt buộc chỉ bắn từ nòng súng TAY PHẢI (Right Gun).
    /// Tên Function trong Animation Event: OnAnimFireRight
    /// </summary>
    public void OnAnimFireRight()
    {
        ExecuteFireBySkillType(currentExecutingSkillType, 1);
    }

    /// <summary>
    /// [Animation Event 2 Súng]: Bắt buộc chỉ bắn từ nòng súng TAY TRÁI (Left Gun).
    /// Tên Function trong Animation Event: OnAnimFireLeft
    /// </summary>
    public void OnAnimFireLeft()
    {
        ExecuteFireBySkillType(currentExecutingSkillType, 2);
    }

    /// <summary>
    /// [Animation Event 2 Súng]: Bắt buộc bắn ĐỒNG LOẠT CẢ 2 NÒNG SÚNG cùng lúc (Dual Simultaneous Fire).
    /// Tên Function trong Animation Event: OnAnimFireDual
    /// </summary>
    public void OnAnimFireDual()
    {
        ExecuteFireBySkillType(currentExecutingSkillType, 3);
    }

    /// <summary>
    /// [Animation Event] Chỉ định rõ bắn đạn Đánh Thường.
    /// </summary>
    public void OnAnimFireNormalAttack()
    {
        FireProjectilesForSkill(SkillType.NormalAttack, normalAttackSettings, 0);
    }

    /// <summary>
    /// [Animation Event] Chỉ định rõ bắn đạn Chiến Kỹ.
    /// </summary>
    public void OnAnimFireActiveSkill()
    {
        FireProjectilesForSkill(SkillType.ActiveSkill, activeSkillSettings, 0);
    }

    /// <summary>
    /// [Animation Event] Chỉ định rõ bắn đạn Tuyệt Kỹ.
    /// </summary>
    public void OnAnimFireUltimateSkill()
    {
        FireProjectilesForSkill(SkillType.Ultimate, ultimateSkillSettings, 0);
    }

    /// <summary>
    /// [Animation Event] Tiện ích bắn chiêu kỹ năng (Active hoặc Ultimate).
    /// </summary>
    public void OnAnimFireSkill()
    {
        if (currentExecutingSkillType == SkillType.Ultimate)
        {
            OnAnimFireUltimateSkill();
        }
        else
        {
            OnAnimFireActiveSkill();
        }
    }

    /// <summary>
    /// [Animation Event] Bắn đạn với tham số chuỗi string (VD: "Left", "Right", "Dual", "Weapon, Straight").
    /// </summary>
    public void OnAnimFireProjectile(string config)
    {
        SkillProjectileSettings settings = GetSettingsForSkill(currentExecutingSkillType);
        int forcedHand = 0;

        if (!string.IsNullOrEmpty(config))
        {
            string lower = config.ToLower();
            if (lower.Contains("right") || lower.Contains("r")) forcedHand = 1;
            else if (lower.Contains("left") || lower.Contains("l")) forcedHand = 2;
            else if (lower.Contains("dual") || lower.Contains("both")) forcedHand = 3;

            string[] parts = config.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0 && Enum.TryParse(parts[0], true, out EffectVfxSocket parsedSocket))
            {
                settings.launchSocket = parsedSocket;
            }
            if (parts.Length > 1 && Enum.TryParse(parts[1], true, out ProjectileTrajectory parsedTrajectory))
            {
                settings.trajectory = parsedTrajectory;
            }
        }

        FireProjectilesForSkill(currentExecutingSkillType, settings, forcedHand);
    }

    private void ExecuteFireBySkillType(SkillType skillType, int forcedHand)
    {
        SkillProjectileSettings settings = GetSettingsForSkill(skillType);
        FireProjectilesForSkill(skillType, settings, forcedHand);
    }

    private SkillProjectileSettings GetSettingsForSkill(SkillType skillType)
    {
        return skillType switch
        {
            SkillType.ActiveSkill => (activeSkillSettings != null ? activeSkillSettings : normalAttackSettings),
            SkillType.Ultimate => (ultimateSkillSettings != null ? ultimateSkillSettings : (activeSkillSettings != null ? activeSkillSettings : normalAttackSettings)),
            _ => (normalAttackSettings != null ? normalAttackSettings : new SkillProjectileSettings())
        };
    }

    // ─────────────────────────────────────────────────────────────────
    // LOGIC PHÓNG ĐẠN & TÍNH TOÁN MỤC TIÊU (HỖ TRỢ 2 SÚNG)
    // ─────────────────────────────────────────────────────────────────

    /// <param name="forcedHand">0: Tự động theo dualWieldMode, 1: Chỉ súng Phải, 2: Chỉ súng Trái, 3: Cả 2 súng cùng lúc</param>
    private void FireProjectilesForSkill(SkillType skillType, SkillProjectileSettings settings, int forcedHand = 0)
    {
        EnsureControllersBound();
        hasFiredThisAttack = true;

        if (activeFrameCoroutine != null)
        {
            StopCoroutine(activeFrameCoroutine);
            activeFrameCoroutine = null;
        }

        // 1. Thu thập danh sách mục tiêu
        List<HeroCombatController> targets = ResolveSkillTargets(skillType);

        // 2. Xác định nòng súng bắn (Phải, Trái, hoặc Cả 2)
        bool fireRight = true;
        bool fireLeft = false;

        if (forcedHand == 1)
        {
            fireRight = true;
            fireLeft = false;
        }
        else if (forcedHand == 2)
        {
            fireRight = false;
            fireLeft = true;
        }
        else if (forcedHand == 3 || settings.dualWieldMode == DualWieldFireMode.BothSimultaneous)
        {
            fireRight = true;
            fireLeft = true;
        }
        else if (settings.dualWieldMode == DualWieldFireMode.Alternating)
        {
            if (isNextShotLeftHand)
            {
                fireRight = false;
                fireLeft = true;
            }
            else
            {
                fireRight = true;
                fireLeft = false;
            }
            isNextShotLeftHand = !isNextShotLeftHand;
        }

        // 3. Chuẩn bị Prefab đạn
        HeroProjectileBullet bulletPrefab = settings.projectilePrefab != null ? settings.projectilePrefab : GetOrCreateFallbackBulletPrefab();

        // 4. Tính thời gian bay đồng bộ chuẩn xác từ OnAnimFire đến OnAnimHit
        float flightDuration = GetOrCalculateFlightDuration(skillType);

        // 5. Camera Shake khi bắn
        if (settings.enableMuzzleShake)
        {
            TriggerCameraShake(settings.muzzleShakeDuration, settings.muzzleShakeIntensity);
        }

        // 6. Phóng đạn từ súng Phải
        if (fireRight)
        {
            FireFromMuzzle(bulletPrefab, settings, targets, flightDuration, skillType, isLeftHand: false);
        }

        // 7. Phóng đạn từ súng Trái
        if (fireLeft)
        {
            FireFromMuzzle(bulletPrefab, settings, targets, flightDuration, skillType, isLeftHand: true);
        }

        // 8. Bắn Event C#
        OnBulletsFired?.Invoke(skillType, targets);
    }

    private void FireFromMuzzle(
        HeroProjectileBullet bulletPrefab,
        SkillProjectileSettings settings,
        List<HeroCombatController> targets,
        float flightDuration,
        SkillType skillType,
        bool isLeftHand)
    {
        Vector3 spawnPos = GetLaunchPosition(settings, isLeftHand);
        Transform rootTransform = GetCharacterRootTransform();
        Quaternion spawnRot = rootTransform.rotation;

        // Muzzle Flash
        GameObject flashPrefab = isLeftHand && settings.leftMuzzleFlashPrefab != null ? settings.leftMuzzleFlashPrefab : settings.muzzleFlashPrefab;
        if (flashPrefab != null)
        {
            Transform customT = isLeftHand ? settings.customLeftLaunchTransform : settings.customLaunchTransform;
            Quaternion muzzleRot = (customT != null ? customT.rotation : spawnRot) * flashPrefab.transform.rotation;
            GameObject flash = Instantiate(flashPrefab, spawnPos, muzzleRot);
            Destroy(flash, 0.3f);
        }

        // Phóng đạn tới các mục tiêu
        int total = Mathf.Max(1, targets.Count);
        for (int i = 0; i < targets.Count; i++)
        {
            Vector3 spread = CalculateSpreadOffset(i, total, settings.multiBulletSpread, rootTransform);
            LaunchSingleBullet(bulletPrefab, spawnPos, targets[i], flightDuration, spread, settings, skillType, isLeftHand);
        }

        // Nếu không có mục tiêu nào trong trận, vẫn bắn viên tượng trưng về phía trước
        if (targets.Count == 0)
        {
            LaunchSingleBullet(bulletPrefab, spawnPos, null, flightDuration, Vector3.zero, settings, skillType, isLeftHand);
        }
    }

    private void LaunchSingleBullet(
        HeroProjectileBullet prefab,
        Vector3 spawnPos,
        HeroCombatController target,
        float flightDuration,
        Vector3 spreadOffset,
        SkillProjectileSettings settings,
        SkillType skillType,
        bool isLeftHand)
    {
        if (prefab == null) return;

        Quaternion launchRot = transform.rotation;
        Transform customT = isLeftHand ? settings.customLeftLaunchTransform : settings.customLaunchTransform;
        if (customT != null)
        {
            launchRot = customT.rotation;
        }

        HeroProjectileBullet bulletInstance = Instantiate(prefab, spawnPos, launchRot);

        float arcOrApex = settings.trajectory == ProjectileTrajectory.MortarSkyDrop ? settings.mortarApexHeight : settings.arcHeight;

        bulletInstance.Launch(
            spawnPos,
            target,
            flightDuration,
            () =>
            {
                Vector3 hitPos = target != null ? target.transform.position + Vector3.up * 1.1f : spawnPos + transform.forward * 8f;
                if (settings.enableImpactShake)
                {
                    TriggerCameraShake(settings.impactShakeDuration, settings.impactShakeIntensity);
                }
                OnBulletHitTarget?.Invoke(skillType, target, hitPos);
            },
            settings.trajectory,
            arcOrApex,
            spreadOffset,
            settings.hitImpactPrefab
        );
    }

    private Vector3 CalculateSpreadOffset(int index, int total, float spreadAmount, Transform root)
    {
        if (total <= 1 || spreadAmount <= 0.001f) return Vector3.zero;

        float spreadFraction = ((float)index / (total - 1)) - 0.5f; // [-0.5 -> 0.5]
        Vector3 rightOffset = root.right * (spreadFraction * spreadAmount * 2.2f);
        Vector3 forwardOffset = root.forward * (Mathf.Sin(index * 1.7f) * spreadAmount * 0.4f);

        return rightOffset + forwardOffset;
    }

    private Vector3 GetLaunchPosition(SkillProjectileSettings settings, bool isLeftHand = false)
    {
        Transform rootTransform = GetCharacterRootTransform();
        Vector3 rootPos = rootTransform.position;

        if (isLeftHand)
        {
            if (settings.customLeftLaunchTransform != null) return settings.customLeftLaunchTransform.position;

            if (sockets != null && sockets.LeftWeaponSocket != null && sockets.LeftWeaponSocket != transform && sockets.LeftWeaponSocket != sockets.transform)
            {
                Vector3 pos = sockets.LeftWeaponPosition;
                if (pos.y > rootPos.y + 0.3f && pos.y < rootPos.y + 2.5f) return pos;
            }

            // Fallback vị trí nòng súng tay trái tự nhiên
            Vector3 forward = rootTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 left = -Vector3.Cross(Vector3.up, forward);
            return rootPos + Vector3.up * 1.15f + forward * 0.45f + left * 0.25f;
        }
        else
        {
            if (settings.customLaunchTransform != null) return settings.customLaunchTransform.position;

            if (sockets != null)
            {
                if (settings.launchSocket == EffectVfxSocket.Chest)
                {
                    if (sockets.ChestSocket != null && sockets.ChestSocket != transform && sockets.ChestSocket != sockets.transform)
                    {
                        Vector3 pos = sockets.ChestPosition;
                        if (pos.y > rootPos.y + 0.3f && pos.y < rootPos.y + 2.5f) return pos;
                    }
                    return rootPos + Vector3.up * 1.1f + rootTransform.forward * 0.2f;
                }

                if (settings.launchSocket == EffectVfxSocket.Root)
                {
                    return sockets.RootPosition;
                }

                // Mặc định: Weapon Socket tay phải
                if (sockets.WeaponSocket != null && sockets.WeaponSocket != transform && sockets.WeaponSocket != sockets.transform)
                {
                    Vector3 pos = sockets.WeaponPosition;
                    if (pos.y > rootPos.y + 0.3f && pos.y < rootPos.y + 2.5f) return pos;
                }
            }

            // Fallback vị trí nòng súng tay phải tự nhiên
            Vector3 forward = rootTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, forward);
            return rootPos + Vector3.up * 1.15f + forward * 0.45f + right * 0.25f;
        }
    }

    private Transform GetCharacterRootTransform()
    {
        return (combatController != null) ? combatController.transform : (transform.root != null ? transform.root : transform);
    }

    private List<HeroCombatController> ResolveSkillTargets(SkillType skillType)
    {
        EnsureControllersBound();
        List<HeroCombatController> result = new List<HeroCombatController>();

        // 1. Quét từ combatController (nếu trong chuỗi Execute Skill của trận)
        if (combatController != null)
        {
            var targets = combatController.GetCurrentTargets(0);
            if (targets != null && targets.Count > 0)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    var t = targets[i];
                    if (t != null && !t.IsDead && !result.Contains(t)) result.Add(t);
                }
            }

            if (result.Count == 0)
            {
                var allTargets = combatController.GetAllCurrentTargets();
                if (allTargets != null && allTargets.Count > 0)
                {
                    for (int i = 0; i < allTargets.Count; i++)
                    {
                        var t = allTargets[i];
                        if (t != null && !t.IsDead && !result.Contains(t)) result.Add(t);
                    }
                }
            }

            if (result.Count == 0 && combatController.CurrentTarget != null && !combatController.CurrentTarget.IsDead)
            {
                result.Add(combatController.CurrentTarget);
            }
        }

        // 2. Quét từ Animation View (đối tượng đang bị nhắm đòn trong chuỗi Skill Sequence)
        if (result.Count == 0 && animView != null && animView.CurrentActionTarget != null && !animView.CurrentActionTarget.IsDead)
        {
            result.Add(animView.CurrentActionTarget);
        }

        // 3. Quét từ mục tiêu gần nhất nhận diện được trong lượt
        if (result.Count == 0 && lastKnownTarget != null && !lastKnownTarget.IsDead)
        {
            result.Add(lastKnownTarget);
        }

        // 4. Fallback: Tự động tìm kiếm đối thủ đang đứng đối diện trên chiến trường
        if (result.Count == 0)
        {
            HeroCombatController[] allHeroes = FindObjectsByType<HeroCombatController>(FindObjectsInactive.Exclude);
            HeroCombatController bestTarget = null;
            float closestDist = float.MaxValue;
            Transform rootT = GetCharacterRootTransform();

            foreach (var h in allHeroes)
            {
                if (h != null && h != combatController && !h.IsDead)
                {
                    Vector3 toTarget = (h.transform.position - rootT.position);
                    float dot = Vector3.Dot(rootT.forward, toTarget.normalized);
                    float dist = toTarget.magnitude;

                    // Ưu tiên đối thủ ở phía trước mặt
                    if (dot > 0.1f && dist < closestDist)
                    {
                        closestDist = dist;
                        bestTarget = h;
                    }
                }
            }

            if (bestTarget != null)
            {
                result.Add(bestTarget);
            }
        }

        return result;
    }

    // ── TÍNH TOÁN VÀ CACHE THỜI GIAN BAY ĐỒNG BỘ ANIMATION (HIT FRAME) ────────
    private void PreloadAndCacheFlightDurations()
    {
        cachedFlightDurationNormal = CalculateFlightDurationFromClip(SkillType.NormalAttack);
        cachedFlightDurationActive = CalculateFlightDurationFromClip(SkillType.ActiveSkill);
        cachedFlightDurationUltimate = CalculateFlightDurationFromClip(SkillType.Ultimate);
    }

    /// <summary>
    /// Tính thời gian bay chính xác từ OnAnimFire tới OnAnimHit trên timeline animation clip.
    /// </summary>
    public float GetOrCalculateFlightDuration(SkillType skillType)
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
                    bool isFireEvent = ev.functionName == "OnAnimFire" || ev.functionName == nameof(OnAnimFire) ||
                                       ev.functionName == "OnAnimFireRight" || ev.functionName == "OnAnimFireLeft" || ev.functionName == "OnAnimFireDual";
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

                // Nếu có cả 2 event trên timeline: thời gian bay = hitTime - fireTime!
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
                _ => normalFireFrame
            };
            int hFrame = skillType switch
            {
                SkillType.ActiveSkill => activeSkillHitFrame,
                SkillType.Ultimate => ultimateSkillHitFrame,
                _ => normalHitFrame
            };

            if (hFrame > fFrame)
            {
                int flightFrames = hFrame - fFrame;
                return flightFrames / Mathf.Max(1f, animationFps);
            }
        }

        // Trả về -1f để HeroProjectileBullet tự tính theo distance / speed
        return -1f;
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

    private static HeroProjectileBullet GetOrCreateFallbackBulletPrefab()
    {
        if (s_sharedFallbackBulletPrefab != null) return s_sharedFallbackBulletPrefab;

        GameObject bulletGo = new GameObject("[Fallback_Universal_Projectile]");
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        visual.transform.SetParent(bulletGo.transform);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localScale = new Vector3(0.18f, 0.18f, 0.5f);

        Collider col = visual.GetComponent<Collider>();
        if (col != null) Destroy(col);

        s_sharedFallbackBulletPrefab = bulletGo.AddComponent<HeroProjectileBullet>();
        DontDestroyOnLoad(bulletGo);
        bulletGo.SetActive(false);

        return s_sharedFallbackBulletPrefab;
    }
}
