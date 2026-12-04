using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View / VFX / Hero] Cầu nối quản lý Prefab VFX cho tướng Hitomi:
/// 1. Tự động đánh trúng cả mục tiêu ĐÃ CHẾT trong combo (đảm bảo không bị mất hiệu ứng giáng sét khi quái chết ở đòn 1).
/// 2. Hỗ trợ kích hoạt chuẩn xác THEO FRAME (Frame-based):
///    - Chế độ 1 (Khuyên dùng): Tự động lắng nghe Animation Event (OnAnimHit) trên Timeline của clip.
///      (Khi bạn đổi animation, chỉ cần kéo cờ OnAnimHit sang frame mới là VFX tự động khớp theo frame đó).
///    - Chế độ 2 (Inspector): Nhập trực tiếp số Frame trên Inspector để tự động kích hoạt mà không cần cắm Event trong FBX.
/// 3. Định tuyến Tuyệt Kỹ 3 Thức:
///    - Thức 1: Bắn sét từ đầu trượng (Normal Attack).
///    - Thức 2: Cột sét giáng từ trời (Active Skill).
///    - Thức 3: Đòn kết liễu tối thượng riêng biệt (Finisher).
/// </summary>
[RequireComponent(typeof(CharacterSockets))]
public class HitomiLightningVfxBridge : MonoBehaviour
{
    [Header("── 1. Prefab Đánh Thường (Normal Attack) ─────────")]
    [Tooltip("Prefab tia sét bắn từ đầu trượng (LineRenderer + LightningArcView)")]
    [SerializeField] private LightningArcView normalAttackVfxPrefab;

    [Tooltip("Thời gian tồn tại của tia sét đánh thường (giây)")]
    [SerializeField] private float normalAttackDuration = 0.22f;

    [Tooltip("Số tia sét tạo sẵn trong Pool để tách tia bắn đồng thời nhiều quái")]
    [Range(2, 6)]
    [SerializeField] private int maxNormalAttackArcs = 4;

    [Tooltip("Bật rung camera khi bắn tia sét đánh thường")]
    [SerializeField] private bool enableNormalAttackCameraShake = true;

    [Tooltip("Độ mạnh rung màn hình của đòn đánh thường")]
    [SerializeField] private float normalAttackShakeIntensity = 0.12f;

    [Tooltip("Thời gian rung màn hình của đòn đánh thường (giây)")]
    [SerializeField] private float normalAttackShakeDuration = 0.12f;

    [Header("── 2. Prefab Chiến Kỹ (Active Skill) ─────────────")]
    [Tooltip("Prefab sét giáng từ trên trời cho Chiến Kỹ")]
    [SerializeField] private SkyLightningStrikeView activeSkillVfxPrefab;

    [Tooltip("Prefab vòng điện xuất hiện tại chân (Root) của Hitomi khi thi triển Chiến Kỹ")]
    [SerializeField] private GameObject activeSkillElectricRingPrefab;

    [Tooltip("Kích thước vòng điện dưới chân Hitomi (mét)")]
    [SerializeField] private float activeSkillElectricRingScale = 2.4f;

    [Header("── 3. Prefab Tuyệt Kỹ Thức 3 (Ultimate Finisher) ──")]
    [Tooltip("Prefab VFX riêng biệt chỉ dành cho Thức 3 (Đòn kết liễu tối thượng) của Tuyệt Kỹ.\n(Thức 1 sẽ tự dùng NormalAttack, Thức 2 tự dùng ActiveSkill)")]
    [SerializeField] private SkyLightningStrikeView ultimateHit3VfxPrefab;

    [Header("── 3b. Vòng Tròn Ma Pháp Tuyệt Kỹ (Ultimate Magic Circle) ──")]
    [Tooltip("Prefab vòng tròn ma pháp màu xanh xuất hiện dưới chân mục tiêu từ đầu đến cuối clip Tuyệt Kỹ")]
    [SerializeField] private GameObject ultimateMagicCirclePrefab;

    [Tooltip("Kích thước vòng tròn ma pháp dưới chân mục tiêu (mét)")]
    [SerializeField] private float ultimateMagicCircleScale = 1.8f;

    [Header("── 4. Tùy Chọn Kích Hoạt Theo Số Frame (Frame Index) ──")]
    [Tooltip("Nếu BẬT: Canh thời điểm phát theo số Frame nhập bên dưới (tiện lợi khi clip chưa cắm Animation Event).\nNếu TẮT (Mặc định): Chờ Animation Event (OnAnimHit) trên Timeline clip.")]
    [SerializeField] private bool useInspectorFrameTiming = false;

    [Tooltip("Tốc độ khung hình của Animation Clip (FPS thông thường là 30 hoặc 60)")]
    [SerializeField] private float animationFps = 30f;

    [Tooltip("Số Frame kích hoạt Đòn 1 (Thức 1)")]
    [SerializeField] private int hit1Frame = 14;

    [Tooltip("Số Frame kích hoạt Đòn 2 (Thức 2)")]
    [SerializeField] private int hit2Frame = 28;

    [Tooltip("Số Frame kích hoạt Đòn 3 (Thức 3)")]
    [SerializeField] private int hit3Frame = 50;

    private CharacterSockets sockets;
    private HeroCombatAnimationView animView;
    private HeroCombatController combatController;

    private List<LightningArcView> normalAttackPool = new List<LightningArcView>();
    private int normalPoolIndex = 0;
    private Coroutine activeShakeCoroutine;
    private SkyLightningStrikeView activeSkillInstance;
    private SkyLightningStrikeView ultimateHit3Instance;
    private List<GameObject> activeUltimateCircles = new List<GameObject>();
    private GameObject activeElectricRingInstance;

    // Bộ nhớ đệm lưu tọa độ cuối cùng của kẻ địch để khi quái chết/bị ẩn, sét vẫn giáng trúng xác
    private readonly Dictionary<HeroCombatController, Vector3> lastKnownTargetPositions = new Dictionary<HeroCombatController, Vector3>();
    private readonly Dictionary<HeroCombatController, Vector3> lastKnownGroundPositions = new Dictionary<HeroCombatController, Vector3>();
    private readonly Dictionary<int, List<HeroCombatController>> cachedTargetsByHitIndex = new Dictionary<int, List<HeroCombatController>>();
    private readonly List<HeroCombatController> cachedAllTargets = new List<HeroCombatController>();
    private const int MaxSnapshotHitPhases = 3;
    private Coroutine activeFrameTrackingCoroutine;

    private void Awake()
    {
        sockets = GetComponent<CharacterSockets>();
        animView = GetComponent<HeroCombatAnimationView>() ?? GetComponentInChildren<HeroCombatAnimationView>();
        combatController = GetComponent<HeroCombatController>();

        InitializeVfxInstances();
    }

    private void InitializeVfxInstances()
    {
        // 1. Tạo Pool cho chiêu Đánh Thường
        if (normalAttackVfxPrefab != null)
        {
            for (int i = 0; i < maxNormalAttackArcs; i++)
            {
                LightningArcView arc = Instantiate(normalAttackVfxPrefab, transform);
                arc.gameObject.name = $"NormalAttack_Pooled_{i}";
                arc.gameObject.SetActive(true);
                normalAttackPool.Add(arc);
            }
        }

        // 2. Tạo Instance cho Chiến Kỹ
        if (activeSkillVfxPrefab != null)
        {
            activeSkillInstance = Instantiate(activeSkillVfxPrefab, transform);
            activeSkillInstance.gameObject.name = "ActiveSkill_SkyStrike_Instance";
            activeSkillInstance.gameObject.SetActive(true);
        }

        // 3. Tạo Instance riêng cho Thức 3 của Tuyệt Kỹ
        if (ultimateHit3VfxPrefab != null)
        {
            ultimateHit3Instance = Instantiate(ultimateHit3VfxPrefab, transform);
            ultimateHit3Instance.gameObject.name = "Ultimate_Hit3_SkyStrike_Instance";
            ultimateHit3Instance.gameObject.SetActive(true);
        }
    }

    private LightningArcView GetAvailableNormalArc()
    {
        if (normalAttackPool.Count == 0) return null;
        LightningArcView arc = normalAttackPool[normalPoolIndex];
        normalPoolIndex = (normalPoolIndex + 1) % normalAttackPool.Count;
        return arc;
    }

    private void OnEnable()
    {
        if (animView != null)
        {
            animView.OnSkillAttackStarted += HandleSkillAttackStarted;
            animView.OnAnimationHit += HandleAnimationHit;
            animView.OnAnimationComplete += HandleAnimationComplete;
        }

        if (combatController != null)
        {
            combatController.OnHitLanded += HandleCombatHitLanded;
            combatController.OnAttackPerformed += HandleAttackStarted;
            combatController.OnSkillExecuted += HandleSkillStarted;
            combatController.OnUltimateUnleashed += HandleUltimateStarted;
        }
    }

    private void OnDisable()
    {
        if (animView != null)
        {
            animView.OnSkillAttackStarted -= HandleSkillAttackStarted;
            animView.OnAnimationHit -= HandleAnimationHit;
            animView.OnAnimationComplete -= HandleAnimationComplete;
        }

        if (combatController != null)
        {
            combatController.OnHitLanded -= HandleCombatHitLanded;
            combatController.OnAttackPerformed -= HandleAttackStarted;
            combatController.OnSkillExecuted -= HandleSkillStarted;
            combatController.OnUltimateUnleashed -= HandleUltimateStarted;
        }

        if (activeFrameTrackingCoroutine != null)
        {
            StopCoroutine(activeFrameTrackingCoroutine);
            activeFrameTrackingCoroutine = null;
        }

        if (activeShakeCoroutine != null)
        {
            StopCoroutine(activeShakeCoroutine);
            activeShakeCoroutine = null;
        }

        if (activeElectricRingInstance != null)
        {
            Destroy(activeElectricRingInstance);
            activeElectricRingInstance = null;
        }

        DismissUltimateMagicCircles(true);
        ClearTargetSnapshot();
        lastKnownTargetPositions.Clear();
        lastKnownGroundPositions.Clear();
    }

    private void HandleSkillAttackStarted(SkillType skillType)
    {
        if (cachedAllTargets.Count == 0)
        {
            CaptureCurrentSkillTargetSnapshot(combatController != null ? combatController.CurrentTarget : null);
        }

        if (skillType == SkillType.ActiveSkill)
        {
            DismissUltimateMagicCircles(true);
            SpawnActiveSkillElectricRing();
        }
        else if (skillType == SkillType.Ultimate)
        {
            DismissActiveSkillElectricRing(true);
            SpawnUltimateMagicCircles(combatController != null ? combatController.CurrentTarget : null);
        }
        else
        {
            // NormalAttack hoặc các đòn khác: Dọn sạch cả vòng điện lẫn vòng ma pháp!
            DismissUltimateMagicCircles(true);
            DismissActiveSkillElectricRing(true);
        }
    }

    private void HandleAttackStarted(HeroCombatController target, DamageResult damage)
    {
        CaptureCurrentSkillTargetSnapshot(target);
        // Tuyệt đối không để vòng điện sót lại khi Đánh Thường!
        DismissActiveSkillElectricRing(true);
        DismissUltimateMagicCircles(true);
        if (useInspectorFrameTiming) StartFrameTimingWatcher(SkillType.NormalAttack);
    }

    private void HandleSkillStarted(SkillResult result)
    {
        // Lưu snapshot toàn bộ mục tiêu & vị trí ngay lúc bắt đầu tung chiêu (trước khi sát thương hit 1 giết quái)
        CaptureCurrentSkillTargetSnapshot(result.MainTarget);

        // QUAN TRỌNG: Chỉ xử lý vòng điện khi đúng là chiêu ActiveSkill!
        // CastNormalAttack cũng bắn event OnSkillExecuted nên phải lọc chặt chẽ:
        if (result.SkillType != SkillType.ActiveSkill)
        {
            DismissActiveSkillElectricRing(true);
            return;
        }

        SpawnActiveSkillElectricRing();
        if (useInspectorFrameTiming) StartFrameTimingWatcher(SkillType.ActiveSkill);
    }

    private void HandleUltimateStarted(HeroCombatController target)
    {
        CaptureCurrentSkillTargetSnapshot(target);
        DismissActiveSkillElectricRing(true);
        SpawnUltimateMagicCircles(target);
        if (useInspectorFrameTiming) StartFrameTimingWatcher(SkillType.Ultimate);
    }

    private void HandleAnimationComplete()
    {
        // Kết thúc clip: Giải phóng cả vòng ma pháp (Ultimate) và vòng điện (ActiveSkill)
        DismissUltimateMagicCircles();
        DismissActiveSkillElectricRing();
        ClearTargetSnapshot();
    }

    private void StartFrameTimingWatcher(SkillType skillType)
    {
        if (activeFrameTrackingCoroutine != null) StopCoroutine(activeFrameTrackingCoroutine);
        activeFrameTrackingCoroutine = StartCoroutine(FrameTimingWatcherRoutine(skillType));
    }

    private IEnumerator FrameTimingWatcherRoutine(SkillType skillType)
    {
        float timer = 0f;
        float t1 = hit1Frame / Mathf.Max(1f, animationFps);
        float t2 = hit2Frame / Mathf.Max(1f, animationFps);
        float t3 = hit3Frame / Mathf.Max(1f, animationFps);

        bool h1Fired = false;
        bool h2Fired = false;
        bool h3Fired = false;

        float maxDuration = Mathf.Max(t1, Mathf.Max(t2, t3)) + 0.5f;

        while (timer < maxDuration)
        {
            timer += Time.deltaTime;

            if (!h1Fired && timer >= t1)
            {
                h1Fired = true;
                HandleAnimationHit(0);
            }

            if (skillType == SkillType.Ultimate)
            {
                if (!h2Fired && timer >= t2)
                {
                    h2Fired = true;
                    HandleAnimationHit(1);
                }

                if (!h3Fired && timer >= t3)
                {
                    h3Fired = true;
                    HandleAnimationHit(2);
                }
            }

            yield return null;
        }

        if (skillType == SkillType.Ultimate)
        {
            DismissUltimateMagicCircles();
        }
        else if (skillType == SkillType.ActiveSkill)
        {
            DismissActiveSkillElectricRing();
        }

        activeFrameTrackingCoroutine = null;
    }

    private void HandleAnimationHit(int hitIndex)
    {
        List<HeroCombatController> targets = ResolveTargetsForHit(hitIndex);
        if (targets == null || targets.Count == 0) return;

        SkillType skillType = combatController != null ? combatController.CurrentSkillType : SkillType.NormalAttack;

        // KÍCH HOẠT ĐÚNG PREFAB THEO TỪNG CHIÊU THỨC:
        switch (skillType)
        {
            case SkillType.NormalAttack:
                PlayNormalAttackVfx(targets);
                break;

            case SkillType.ActiveSkill:
                PlayActiveSkillVfx(targets);
                break;

            case SkillType.Ultimate:
                PlayUltimateHitByPhase(hitIndex, targets);
                break;
        }
    }

    private void HandleCombatHitLanded(int hitIndex, HeroCombatController target, DamageResult damage)
    {
        // Khi chạy Animation Event timeline thì đã có HandleAnimationHit xử lý
        // Chỉ kích hoạt dự phòng nếu nhân vật không có Animation View
        if (animView != null || target == null || target == combatController) return;

        SkillType skillType = combatController != null ? combatController.CurrentSkillType : SkillType.NormalAttack;
        List<HeroCombatController> singleList = new List<HeroCombatController> { target };

        switch (skillType)
        {
            case SkillType.NormalAttack:
                PlayNormalAttackVfx(singleList);
                break;
            case SkillType.ActiveSkill:
                PlayActiveSkillVfx(singleList);
                break;
            case SkillType.Ultimate:
                PlayUltimateHitByPhase(hitIndex, singleList);
                break;
        }
    }

    /// <summary>
    /// Kích hoạt VFX Đánh Thường: Phóng từ đầu trượng sang ngực đối thủ (kể cả khi đối thủ đã chết).
    /// </summary>
    public void PlayNormalAttackVfx(List<HeroCombatController> targets)
    {
        if (targets == null || targets.Count == 0 || normalAttackPool.Count == 0) return;

        Vector3 startPos = sockets.WeaponPosition;
        bool hasFiredAny = false;

        for (int i = 0; i < targets.Count; i++)
        {
            HeroCombatController target = targets[i];
            if (target == null) continue; // KHÔNG bỏ qua target.IsDead!

            LightningArcView arc = GetAvailableNormalArc();
            if (arc == null) break;

            Vector3 endPos = ResolveTargetChestPosition(target);
            arc.FireLightning(startPos, endPos, normalAttackDuration);
            hasFiredAny = true;
        }

        if (hasFiredAny && enableNormalAttackCameraShake)
        {
            TriggerCameraShake(normalAttackShakeDuration, normalAttackShakeIntensity);
        }
    }

    /// <summary>
    /// Kích hoạt VFX Chiến Kỹ: Sét giáng từ trên trời xuống tất cả mục tiêu (kể cả khi đã chết).
    /// Đồng thời kích hoạt Vòng Điện tại chân (Root) của Hitomi.
    /// </summary>
    public void PlayActiveSkillVfx(List<HeroCombatController> targets)
    {
        if (activeSkillInstance == null) return;
        List<Vector3> groundPositions = ResolveTargetGroundPositions(targets);
        if (groundPositions.Count > 0)
        {
            activeSkillInstance.StrikePositions(groundPositions);
        }
    }

    /// <summary>
    /// Kích hoạt VFX Tuyệt Kỹ theo từng thức đánh:
    /// - Thức 1 (hitIndex == 0): Dùng đòn đánh thường.
    /// - Thức 2 (hitIndex == 1): Dùng sét giáng của chiến kỹ.
    /// - Thức 3 (hitIndex == 2): Dùng hiệu ứng riêng biệt của Thức 3.
    /// </summary>
    public void PlayUltimateHitByPhase(int hitIndex, List<HeroCombatController> targets)
    {
        switch (hitIndex)
        {
            case 0:
                PlayNormalAttackVfx(targets);
                break;

            case 1:
                PlayActiveSkillVfx(targets);
                break;

            case 2:
            default:
                PlayUltimateHit3Vfx(targets);
                break;
        }
    }

    /// <summary>
    /// Kích hoạt VFX riêng biệt của Thức 3 Tuyệt Kỹ.
    /// </summary>
    public void PlayUltimateHit3Vfx(List<HeroCombatController> targets)
    {
        List<Vector3> groundPositions = ResolveTargetGroundPositions(targets);
        if (groundPositions.Count == 0) return;

        if (ultimateHit3Instance != null)
        {
            ultimateHit3Instance.StrikePositions(groundPositions);
        }
        else if (activeSkillInstance != null)
        {
            // Dự phòng tạm thời nếu chưa gán Prefab Thức 3
            activeSkillInstance.StrikePositions(groundPositions);
        }
    }

    private void CaptureCurrentSkillTargetSnapshot(HeroCombatController fallbackMainTarget = null)
    {
        ClearTargetSnapshot();

        if (combatController != null)
        {
            List<HeroCombatController> all = combatController.GetAllCurrentTargets();
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    HeroCombatController t = all[i];
                    if (t != null && !cachedAllTargets.Contains(t))
                    {
                        cachedAllTargets.Add(t);
                    }
                }
            }

            for (int h = 0; h < MaxSnapshotHitPhases; h++)
            {
                List<HeroCombatController> phaseTargets = combatController.GetCurrentTargets(h);
                if (phaseTargets == null || phaseTargets.Count == 0) continue;

                var phaseCopy = new List<HeroCombatController>(phaseTargets.Count);
                for (int j = 0; j < phaseTargets.Count; j++)
                {
                    HeroCombatController t = phaseTargets[j];
                    if (t == null) continue;
                    if (!phaseCopy.Contains(t)) phaseCopy.Add(t);
                    if (!cachedAllTargets.Contains(t)) cachedAllTargets.Add(t);
                }

                if (phaseCopy.Count > 0)
                {
                    cachedTargetsByHitIndex[h] = phaseCopy;
                }
            }
        }

        HeroCombatController mainFallback = fallbackMainTarget != null
            ? fallbackMainTarget
            : (combatController != null ? combatController.CurrentTarget : null);

        if (cachedAllTargets.Count == 0 && mainFallback != null)
        {
            cachedAllTargets.Add(mainFallback);
        }

        for (int i = 0; i < cachedAllTargets.Count; i++)
        {
            CacheTargetPositions(cachedAllTargets[i]);
        }
    }

    private void ClearTargetSnapshot()
    {
        cachedTargetsByHitIndex.Clear();
        cachedAllTargets.Clear();
    }

    private List<HeroCombatController> ResolveTargetsForHit(int hitIndex)
    {
        var merged = new List<HeroCombatController>();

        if (cachedTargetsByHitIndex.TryGetValue(hitIndex, out List<HeroCombatController> snap) && snap != null)
        {
            for (int i = 0; i < snap.Count; i++)
            {
                HeroCombatController t = snap[i];
                if (t != null && !merged.Contains(t))
                {
                    merged.Add(t);
                }
            }
        }

        if (combatController != null)
        {
            List<HeroCombatController> live = combatController.GetCurrentTargets(hitIndex);
            if (live != null)
            {
                for (int i = 0; i < live.Count; i++)
                {
                    HeroCombatController t = live[i];
                    if (t != null && !merged.Contains(t))
                    {
                        merged.Add(t);
                    }
                }
            }
        }

        if (merged.Count == 0 && cachedAllTargets.Count > 0)
        {
            for (int i = 0; i < cachedAllTargets.Count; i++)
            {
                HeroCombatController t = cachedAllTargets[i];
                if (t != null && !merged.Contains(t))
                {
                    merged.Add(t);
                }
            }
        }

        if (merged.Count == 0 && combatController != null && combatController.CurrentTarget != null)
        {
            merged.Add(combatController.CurrentTarget);
        }

        return merged;
    }

    private void CacheTargetPositions(HeroCombatController target)
    {
        if (target == null) return;
        CharacterSockets targetSockets = target.GetComponent<CharacterSockets>();
        Vector3 groundPos = targetSockets != null ? targetSockets.RootPosition : target.transform.position;
        Vector3 chestPos = targetSockets != null ? targetSockets.ChestPosition : target.transform.position + Vector3.up * 1.0f;
        lastKnownGroundPositions[target] = groundPos;
        lastKnownTargetPositions[target] = chestPos;
    }

    private Vector3 ResolveTargetGroundPosition(HeroCombatController target)
    {
        if (target != null)
        {
            if (!target.IsDead && target.gameObject.activeInHierarchy)
            {
                CacheTargetPositions(target);
                return lastKnownGroundPositions[target];
            }

            if (lastKnownGroundPositions.TryGetValue(target, out Vector3 cachedGround))
            {
                return cachedGround;
            }

            CharacterSockets targetSockets = target.GetComponent<CharacterSockets>();
            return targetSockets != null ? targetSockets.RootPosition : target.transform.position;
        }

        return transform.position + transform.forward * 3.0f;
    }

    private List<Vector3> ResolveTargetGroundPositions(List<HeroCombatController> targets)
    {
        var positions = new List<Vector3>();
        if (targets == null) return positions;

        for (int i = 0; i < targets.Count; i++)
        {
            HeroCombatController target = targets[i];
            if (target == null) continue;
            positions.Add(ResolveTargetGroundPosition(target));
        }

        return positions;
    }

    private Vector3 ResolveTargetChestPosition(HeroCombatController target)
    {
        if (target != null)
        {
            if (!target.IsDead && target.gameObject.activeInHierarchy)
            {
                CacheTargetPositions(target);
                return lastKnownTargetPositions[target];
            }

            if (lastKnownTargetPositions.TryGetValue(target, out Vector3 cachedPos))
            {
                return cachedPos;
            }

            CharacterSockets targetSockets = target.GetComponent<CharacterSockets>();
            return targetSockets != null ? targetSockets.ChestPosition : target.transform.position + Vector3.up * 1.0f;
        }

        return transform.position + transform.forward * 3.0f;
    }

    [ContextMenu("⚡ Test Chiêu 1: Đánh Thường (Normal Attack)")]
    public void TestNormalAttack()
    {
        DismissActiveSkillElectricRing(true);
        DismissUltimateMagicCircles(true);

        FireNormalAttackTestArcs();
    }

    private void FireNormalAttackTestArcs(Vector3? customTargetPos = null)
    {
        Vector3 startPos = sockets != null ? sockets.WeaponPosition : transform.position + Vector3.up;
        float[] angles = new float[] { -20f, 0f, 20f };

        for (int i = 0; i < angles.Length; i++)
        {
            LightningArcView arc = GetAvailableNormalArc();
            if (arc == null) break;

            Vector3 endPos;
            if (customTargetPos.HasValue)
            {
                endPos = customTargetPos.Value;
            }
            else
            {
                Quaternion rot = Quaternion.Euler(0f, angles[i], 0f);
                endPos = startPos + (rot * transform.forward) * 3.5f;
            }

            arc.FireLightning(startPos, endPos, 0.35f);
        }

        if (enableNormalAttackCameraShake)
        {
            TriggerCameraShake(normalAttackShakeDuration, normalAttackShakeIntensity);
        }
    }

    [ContextMenu("⚡ Test Chiêu 2: Chiến Kỹ (Active Skill)")]
    public void TestActiveSkill()
    {
        StartCoroutine(TestActiveSkillRoutine());
    }

    private IEnumerator TestActiveSkillRoutine()
    {
        // 1. Sinh vòng điện tại chân Hitomi ngay từ đầu clip
        DismissUltimateMagicCircles(true);
        SpawnActiveSkillElectricRing();

        // 2. Sét giáng xuống mục tiêu
        Vector3 groundTarget = transform.position + transform.forward * 3.0f;
        if (activeSkillInstance != null)
        {
            activeSkillInstance.StrikePosition(groundTarget);
        }
        else
        {
            Debug.LogWarning("[HitomiLightningVfxBridge] Chưa gán Prefab vào ô 'Active Skill Vfx Prefab'!");
        }

        // 3. Vòng điện duy trì xuyên suốt clip (0.8s) rồi tan biến ở cuối clip
        yield return new WaitForSeconds(0.8f);
        DismissActiveSkillElectricRing();
    }

    [ContextMenu("⚡ Test Chiêu 3: Tuyệt Kỹ (Trọn Bộ 3 Thức Liên Hoàn)")]
    public void TestUltimateCombo()
    {
        StartCoroutine(TestUltimateComboRoutine());
    }

    private IEnumerator TestUltimateComboRoutine()
    {
        float fps = Mathf.Max(1f, animationFps);
        float delay1To2 = Mathf.Max(0.1f, (hit2Frame - hit1Frame) / fps);
        float delay2To3 = Mathf.Max(0.1f, (hit3Frame - hit2Frame) / fps);

        Vector3 groundTarget = transform.position + transform.forward * 3.0f;

        // Đảm bảo không còn vòng điện Chiến Kỹ sót lại khi vào Tuyệt Kỹ
        DismissActiveSkillElectricRing(true);

        // 1. Hiện vòng tròn ma pháp dưới chân mục tiêu ngay từ đầu clip Tuyệt Kỹ
        DismissUltimateMagicCircles(true);
        if (ultimateMagicCirclePrefab != null)
        {
            Quaternion testRot = ultimateMagicCirclePrefab.transform.rotation;
            if (testRot == Quaternion.identity) testRot = Quaternion.Euler(90f, 0f, 0f);

            GameObject testCircle = Instantiate(ultimateMagicCirclePrefab, groundTarget + Vector3.up * 0.02f, testRot);
            MagicCircleView view = testCircle.GetComponent<MagicCircleView>();
            if (view != null) view.SetTargetScale(ultimateMagicCircleScale);
            else testCircle.transform.localScale = Vector3.one * ultimateMagicCircleScale;

            activeUltimateCircles.Add(testCircle);
        }

        Debug.Log($"⚡ [Ultimate Combo] Bắt đầu: Hiện vòng tròn ma pháp dưới chân mục tiêu!");
        Debug.Log($"⚡ [Ultimate Combo] Thức 1 (Frame {hit1Frame}): Bắn sét từ đầu trượng!");
        FireNormalAttackTestArcs(groundTarget);
        yield return new WaitForSeconds(delay1To2);

        Debug.Log($"⚡ [Ultimate Combo] Thức 2 (Frame {hit2Frame}): Cột sét giáng từ trời!");
        if (activeSkillInstance != null)
        {
            activeSkillInstance.StrikePosition(groundTarget);
        }
        yield return new WaitForSeconds(delay2To3);

        Debug.Log($"⚡ [Ultimate Combo] Thức 3 (Frame {hit3Frame}): Đòn kết liễu tối thượng!");
        if (ultimateHit3Instance != null)
        {
            ultimateHit3Instance.StrikePosition(groundTarget);
        }
        else if (activeSkillInstance != null)
        {
            activeSkillInstance.StrikePosition(groundTarget);
        }

        yield return new WaitForSeconds(0.4f);

        Debug.Log($"⚡ [Ultimate Combo] Kết thúc clip: Vòng tròn ma pháp bừng sáng rồi tan biến!");
        DismissUltimateMagicCircles();
    }

    /// <summary>
    /// Sinh hiệu ứng vòng điện tại vị trí chân (RootSocket) của Hitomi khi thi triển Chiến Kỹ.
    /// </summary>
    private void SpawnActiveSkillElectricRing()
    {
        if (activeSkillElectricRingPrefab == null) return;

        // Tránh sinh trùng lặp nếu đang có vòng điện hoạt động
        if (activeElectricRingInstance != null) return;

        Vector3 rootPos = sockets != null ? sockets.RootPosition : transform.position;
        Vector3 spawnPos = rootPos + Vector3.up * 0.02f;

        Quaternion ringRot = activeSkillElectricRingPrefab.transform.rotation;
        if (ringRot == Quaternion.identity) ringRot = Quaternion.Euler(90f, 0f, 0f);

        activeElectricRingInstance = Instantiate(activeSkillElectricRingPrefab, spawnPos, ringRot);
        ElectricRingView ringView = activeElectricRingInstance.GetComponent<ElectricRingView>();
        if (ringView != null)
        {
            ringView.Initialize(transform, activeSkillElectricRingScale);
        }
        else
        {
            activeElectricRingInstance.transform.localScale = Vector3.one * activeSkillElectricRingScale;
        }
    }

    /// <summary>
    /// Giải phóng / làm tan biến vòng điện tại chân Hitomi khi kết thúc clip Chiến Kỹ.
    /// </summary>
    private void DismissActiveSkillElectricRing(bool immediate = false)
    {
        if (activeElectricRingInstance == null) return;

        if (immediate)
        {
            Destroy(activeElectricRingInstance);
        }
        else
        {
            ElectricRingView view = activeElectricRingInstance.GetComponent<ElectricRingView>();
            if (view != null)
            {
                view.Dismiss();
            }
            else
            {
                Destroy(activeElectricRingInstance, 0.25f);
            }
        }
        activeElectricRingInstance = null;
    }

    /// <summary>
    /// Sinh vòng tròn ma pháp màu xanh dưới chân tất cả mục tiêu khi bắt đầu clip Tuyệt Kỹ.
    /// Vòng tròn sẽ tồn tại xuyên suốt từ đầu clip (Hit 1, 2, 3) cho tới cuối clip mới tan biến.
    /// </summary>
    private void SpawnUltimateMagicCircles(HeroCombatController mainTarget)
    {
        activeUltimateCircles.RemoveAll(c => c == null);
        if (activeUltimateCircles.Count > 0)
        {
            // Đã có vòng tròn hoạt động cho chuỗi Tuyệt Kỹ hiện tại, tiếp tục duy trì
            return;
        }

        if (ultimateMagicCirclePrefab == null) return;

        List<HeroCombatController> targets = null;
        if (combatController != null)
        {
            targets = combatController.GetAllCurrentTargets();
        }

        if (targets == null || targets.Count == 0)
        {
            if (cachedAllTargets.Count > 0) targets = new List<HeroCombatController>(cachedAllTargets);
            else if (mainTarget != null) targets = new List<HeroCombatController> { mainTarget };
            else if (combatController != null && combatController.CurrentTarget != null)
                targets = new List<HeroCombatController> { combatController.CurrentTarget };
        }

        if (targets == null || targets.Count == 0) return;

        for (int i = 0; i < targets.Count; i++)
        {
            HeroCombatController t = targets[i];
            if (t == null) continue;

            CharacterSockets targetSockets = t.GetComponent<CharacterSockets>();
            Vector3 groundPos = targetSockets != null ? targetSockets.RootPosition : t.transform.position;
            Vector3 circlePos = groundPos + Vector3.up * 0.02f;

            Quaternion circleRot = ultimateMagicCirclePrefab.transform.rotation;
            if (circleRot == Quaternion.identity) circleRot = Quaternion.Euler(90f, 0f, 0f);

            GameObject circle = Instantiate(ultimateMagicCirclePrefab, circlePos, circleRot);
            MagicCircleView circleView = circle.GetComponent<MagicCircleView>();
            if (circleView != null)
            {
                circleView.SetTargetScale(ultimateMagicCircleScale);
                circleView.SetTarget(t.transform);
            }
            else
            {
                circle.transform.localScale = Vector3.one * ultimateMagicCircleScale;
            }

            activeUltimateCircles.Add(circle);
        }
    }

    /// <summary>
    /// Giải phóng / làm tan biến các vòng tròn ma pháp khi hết clip Tuyệt Kỹ.
    /// </summary>
    private void DismissUltimateMagicCircles(bool immediate = false)
    {
        if (activeUltimateCircles == null || activeUltimateCircles.Count == 0) return;

        for (int i = 0; i < activeUltimateCircles.Count; i++)
        {
            GameObject circle = activeUltimateCircles[i];
            if (circle == null) continue;

            if (immediate)
            {
                Destroy(circle);
            }
            else
            {
                MagicCircleView view = circle.GetComponent<MagicCircleView>();
                if (view != null)
                {
                    view.Dismiss();
                }
                else
                {
                    Destroy(circle, 0.35f);
                }
            }
        }
        activeUltimateCircles.Clear();
    }

    private void TriggerCameraShake(float duration, float magnitude)
    {
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            if (activeShakeCoroutine != null) StopCoroutine(activeShakeCoroutine);
            activeShakeCoroutine = StartCoroutine(CameraShakeRoutine(mainCam.transform, duration, magnitude));
        }
    }

    private IEnumerator CameraShakeRoutine(Transform camTransform, float duration, float magnitude)
    {
        Vector3 originalPos = camTransform.localPosition;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float x = Random.Range(-1f, 1f) * magnitude;
            float y = Random.Range(-1f, 1f) * magnitude;

            camTransform.localPosition = originalPos + new Vector3(x, y, 0f);

            elapsed += Time.deltaTime;
            yield return null;
        }

        camTransform.localPosition = originalPos;
        activeShakeCoroutine = null;
    }
}
