using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View / VFX / Hero] Cầu nối Laser Xuyên Cột (Universal Column Laser Bridge) cho BẤT KỲ TƯỚNG NÀO:
/// - Bắn chùm tia laser năng lượng duy trì (Channeling Beam) từ nòng súng xuyên suốt toàn bộ Cột (Column) đến cuối sàn đấu.
/// - Tự động nhận diện Cột mục tiêu (Target Column) và quét TẤT CẢ kẻ địch đứng trên cột đó.
/// - Sinh hiệu ứng nổ tóe tia lửa (Impact Sparks) trên ngực của từng quái trên đường chiếu laser.
/// - Tia laser vươn thẳng tắp, ngang tầm ngực, đâm xuyên qua hàng hậu phương (Row 2) ra ngoài biên chiến trường.
/// - Tích hợp rung màn hình liên tục (Continuous Screen Rumble) tạo cảm giác uy lực khủng khiếp của pháo năng lượng.
/// - Đầy đủ các Animation Event chuẩn:
///   + [OnAnimLaserFire]: Bắn laser duy trì theo thời lượng cài đặt (duration).
///   + [OnAnimLaserStart]: Bắt đầu xả tia laser liên tục.
///   + [OnAnimLaserEnd]: Ngắt tia laser.
///   + [OnAnimFire]: Tự động tương thích với clip dùng event OnAnimFire thông thường.
/// - Tự động tạo Prefab Laser dự phòng nếu Inspector chưa gán (Zero Missing Reference).
/// </summary>
[RequireComponent(typeof(CharacterSockets))]
public class UniversalColumnLaserBridge : MonoBehaviour
{
    [Serializable]
    public class SkillLaserSettings
    {
        [Tooltip("Bật bắn tia laser cho chiêu thức này (Nếu TẮT hoặc không gán Prefab, chiêu này sẽ KHÔNG bắn laser)")]
        public bool enableLaser = true;

        [Tooltip("Prefab hiệu ứng laser gắn component HeroColumnLaserBeam")]
        public HeroColumnLaserBeam laserBeamPrefab;

        [Tooltip("Thời gian duy trì tia laser (giây)")]
        [Range(0.3f, 4f)]
        public float beamDuration = 1.2f;

        [Tooltip("Điểm neo phát tia laser trên cơ thể Hero")]
        public EffectVfxSocket launchSocket = EffectVfxSocket.Weapon;

        [Tooltip("Điểm neo tùy chỉnh riêng cho nòng súng (nếu gán sẽ ưu tiên dùng thay cho Socket chuẩn)")]
        public Transform customLaunchTransform;

        [Tooltip("Khoảng cách phóng xuyên qua hàng cuối cùng ra ngoài biên sàn đấu (mét)")]
        [Range(5f, 35f)]
        public float penetrationDistance = 18f;

        [Header("── Rung Màn Hình Liên Tục (Screen Rumble) ────────")]
        [Tooltip("Bật rung camera liên tục trong suốt thời gian xả laser")]
        public bool enableContinuousRumble = true;

        [Tooltip("Độ mạnh rung camera khi xả laser")]
        [Range(0.01f, 0.3f)]
        public float rumbleIntensity = 0.08f;
    }

    [Header("── 1. Cấu Hình Đánh Thường (Normal Attack Laser) ────")]
    [SerializeField] private SkillLaserSettings normalAttackSettings = new SkillLaserSettings
    {
        enableLaser = false, // Mặc định Đánh Thường TẮT laser
        beamDuration = 0.8f,
        launchSocket = EffectVfxSocket.Weapon,
        penetrationDistance = 18f,
        enableContinuousRumble = true,
        rumbleIntensity = 0.06f
    };

    [Header("── 2. Cấu Hình Chiến Kỹ (Active Skill Laser) ────────")]
    [SerializeField] private SkillLaserSettings activeSkillSettings = new SkillLaserSettings
    {
        enableLaser = false, // Mặc định Chiến Kỹ TẮT laser
        beamDuration = 1.4f,
        launchSocket = EffectVfxSocket.Weapon,
        penetrationDistance = 22f,
        enableContinuousRumble = true,
        rumbleIntensity = 0.1f
    };

    [Header("── 3. Cấu Hình Tuyệt Kỹ (Ultimate Skill Laser) ──────")]
    [SerializeField] private SkillLaserSettings ultimateSkillSettings = new SkillLaserSettings
    {
        enableLaser = true,  // Mặc định Tuyệt Kỹ BẬT laser
        beamDuration = 2.0f,
        launchSocket = EffectVfxSocket.Weapon,
        penetrationDistance = 26f,
        enableContinuousRumble = true,
        rumbleIntensity = 0.14f
    };

    // ── C# Events ra ngoài (UI / Audio / View) ─────────────────
    public event Action<SkillType, int, List<HeroCombatController>> OnLaserFired;
    public event Action<SkillType> OnLaserStopped;

    private CharacterSockets sockets;
    private HeroCombatAnimationView animView;
    private HeroCombatController combatController;
    private CombatBattlefieldLayout battlefieldLayout;

    private HeroColumnLaserBeam activeLaserInstance;
    private Coroutine activeRumbleCoroutine;
    private SkillType currentExecutingSkillType = SkillType.NormalAttack;

    private static HeroColumnLaserBeam s_sharedFallbackLaserPrefab;

    private void Awake()
    {
        EnsureControllersBound();
    }

    private void OnEnable()
    {
        EnsureControllersBound();
        if (animView != null)
        {
            animView.OnSkillAttackStarted -= HandleSkillAttackStarted;
            animView.OnSkillAttackStarted += HandleSkillAttackStarted;
            animView.OnAnimationComplete -= HandleAnimationComplete;
            animView.OnAnimationComplete += HandleAnimationComplete;
        }
    }

    private void OnDisable()
    {
        if (animView != null)
        {
            animView.OnSkillAttackStarted -= HandleSkillAttackStarted;
            animView.OnAnimationComplete -= HandleAnimationComplete;
        }

        StopLaserImmediate();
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

        combatController = GetCharacterRootController();

        if (animView == null)
        {
            animView = GetComponent<HeroCombatAnimationView>() ?? GetComponentInChildren<HeroCombatAnimationView>(true);
            if (animView == null)
            {
                HeroCombatAnimationView[] views = GetComponentsInParent<HeroCombatAnimationView>(true);
                if (views != null && views.Length > 0) animView = views[views.Length - 1];
            }
        }

        if (battlefieldLayout == null)
        {
            battlefieldLayout = GetComponentInParent<CombatBattlefieldLayout>() ?? FindFirstObjectByType<CombatBattlefieldLayout>();
        }
    }

    private void HandleSkillAttackStarted(SkillType skillType)
    {
        currentExecutingSkillType = skillType;
    }

    private void HandleAnimationComplete()
    {
        // Khi clip kết thúc hoặc chuyển về Idle, tự động ngắt laser an toàn
        StopLaserImmediate();
    }

    // ─────────────────────────────────────────────────────────────────
    // CÁC ANIMATION EVENTS ĐẶT TRÊN TIMELINE (ANIMATION WINDOW)
    // ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// [Animation Event]: Bắn chùm laser xuyên cột với thời lượng mặc định của chiêu thức.
    /// Tên Function trong Animation Event: OnAnimLaserFire
    /// </summary>
    public void OnAnimLaserFire()
    {
        FireLaserForCurrentSkill(-1f);
    }

    /// <summary>
    /// [Animation Event]: Bắn chùm laser xuyên cột với thời lượng float tùy chỉnh truyền từ Timeline.
    /// </summary>
    public void OnAnimLaserFire(float customDuration)
    {
        FireLaserForCurrentSkill(customDuration);
    }

    /// <summary>
    /// [Animation Event]: Bắt đầu xả tia laser duy trì liên tục (chờ OnAnimLaserEnd để tắt).
    /// Tên Function trong Animation Event: OnAnimLaserStart
    /// </summary>
    public void OnAnimLaserStart()
    {
        Debug.Log($"<color=#00E5FF>🎬 [UniversalColumnLaserBridge] Nhận Animation Event: OnAnimLaserStart() trên {name}!</color>");
        StartContinuousLaser();
    }

    /// <summary>
    /// [Animation Event]: Ngắt tia laser duy trì với hiệu ứng co mờ dần.
    /// Tên Function trong Animation Event: OnAnimLaserEnd
    /// </summary>
    public void OnAnimLaserEnd()
    {
        Debug.Log($"<color=#00E5FF>🎬 [UniversalColumnLaserBridge] Nhận Animation Event: OnAnimLaserEnd() trên {name}!</color>");
        StopLaserSmooth();
    }

    /// <summary>
    /// [Animation Event Tương Thích]: Nhận event OnAnimFire thông thường để bắn laser.
    /// </summary>
    public void OnAnimFire()
    {
        SkillType effectiveSkill = ResolveEffectiveSkillType();
        if (IsSkillLaserEnabled(effectiveSkill))
        {
            FireLaserForSkill(effectiveSkill, GetSettingsForSkill(effectiveSkill), -1f);
        }
    }

    public void OnAnimFireNormalAttack()
    {
        FireLaserForSkill(SkillType.NormalAttack, normalAttackSettings, -1f);
    }

    public void OnAnimFireActiveSkill()
    {
        FireLaserForSkill(SkillType.ActiveSkill, activeSkillSettings, -1f);
    }

    public void OnAnimFireUltimateSkill()
    {
        FireLaserForSkill(SkillType.Ultimate, ultimateSkillSettings, -1f);
    }

    // ─────────────────────────────────────────────────────────────────
    // LOGIC TÍNH TOÁN CỘT (COLUMN) VÀ ĐIỂM BẮN
    // ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Tự động nhận diện chiêu thức hiệu quả nhất đang thi triển:
    /// 1. Nếu currentExecutingSkillType đã có cấu hình laser -> dùng luôn.
    /// 2. Nếu animView đang ở trạng thái chiêu khác -> ưu tiên chiêu đó.
    /// 3. Nếu Animator đang bật bool UltimateSkill -> chọn Ultimate.
    /// 4. Nếu người dùng chỉ gán Prefab cho đúng 1 chiêu duy nhất (VD: Ultimate), 
    ///    thì khi gọi OnAnimLaserStart chắc chắn là dành cho chiêu đó!
    /// </summary>
    public SkillType ResolveEffectiveSkillType()
    {
        if (IsSkillLaserEnabled(currentExecutingSkillType))
        {
            return currentExecutingSkillType;
        }

        if (animView != null && animView.CurrentExecutingSkillType != currentExecutingSkillType)
        {
            if (IsSkillLaserEnabled(animView.CurrentExecutingSkillType))
            {
                return animView.CurrentExecutingSkillType;
            }
        }

        Animator anim = GetComponent<Animator>() ?? GetComponentInChildren<Animator>();
        if (anim != null)
        {
            if (anim.GetBool("UltimateSkill")) return SkillType.Ultimate;
            if (anim.GetBool("ActiveSkill")) return SkillType.ActiveSkill;
            if (anim.GetBool("NormalAttack")) return SkillType.NormalAttack;
        }

        // Tự động suy luận: Nếu chỉ có 1 chiêu được gán Prefab riêng
        if (ultimateSkillSettings != null && ultimateSkillSettings.laserBeamPrefab != null) return SkillType.Ultimate;
        if (activeSkillSettings != null && activeSkillSettings.laserBeamPrefab != null) return SkillType.ActiveSkill;
        if (normalAttackSettings != null && normalAttackSettings.laserBeamPrefab != null) return SkillType.NormalAttack;

        return currentExecutingSkillType;
    }

    /// <summary>
    /// Kiểm tra chiêu thức có được phép bắn Laser hay không:
    /// - Nếu chiêu này có gán Prefab riêng -> Cho phép bắn luôn.
    /// - Nếu chiêu này để TRỐNG Prefab, nhưng chiêu khác ĐÃ ĐƯỢC gán Prefab (VD: Ultimate có Prefab, Normal để trống)
    ///   -> Coi như chiêu để trống KHÔNG MUỐN bắn laser.
    /// </summary>
    public bool IsSkillLaserEnabled(SkillType skillType)
    {
        SkillLaserSettings settings = GetSettingsForSkill(skillType);
        if (settings == null) return false;

        // Nếu chiêu này có Prefab riêng -> Bật luôn!
        if (settings.laserBeamPrefab != null) return true;

        // Nếu chiêu này để trống Prefab:
        // Nếu một trong các chiêu khác đã có Prefab riêng -> Chiêu này KHÔNG bắn laser
        if (HasAnyOtherSkillAssignedPrefab(skillType))
        {
            return false;
        }

        return settings.enableLaser;
    }

    private bool HasAnyOtherSkillAssignedPrefab(SkillType currentSkill)
    {
        if (currentSkill != SkillType.NormalAttack && normalAttackSettings != null && normalAttackSettings.laserBeamPrefab != null) return true;
        if (currentSkill != SkillType.ActiveSkill && activeSkillSettings != null && activeSkillSettings.laserBeamPrefab != null) return true;
        if (currentSkill != SkillType.Ultimate && ultimateSkillSettings != null && ultimateSkillSettings.laserBeamPrefab != null) return true;
        return false;
    }

    private void FireLaserForCurrentSkill(float customDuration)
    {
        SkillType effectiveSkill = ResolveEffectiveSkillType();
        if (!IsSkillLaserEnabled(effectiveSkill)) return;
        SkillLaserSettings settings = GetSettingsForSkill(effectiveSkill);
        FireLaserForSkill(effectiveSkill, settings, customDuration);
    }

    private SkillLaserSettings GetSettingsForSkill(SkillType skillType)
    {
        return skillType switch
        {
            SkillType.ActiveSkill => (activeSkillSettings != null ? activeSkillSettings : new SkillLaserSettings { enableLaser = false }),
            SkillType.Ultimate => (ultimateSkillSettings != null ? ultimateSkillSettings : new SkillLaserSettings { enableLaser = true }),
            _ => (normalAttackSettings != null ? normalAttackSettings : new SkillLaserSettings { enableLaser = false })
        };
    }

    private void FireLaserForSkill(SkillType skillType, SkillLaserSettings settings, float customDuration)
    {
        if (!IsSkillLaserEnabled(skillType)) return;
        EnsureControllersBound();

        // 1. Xác định Cột mục tiêu và danh sách quái trên Cột đó
        int targetColumn = ResolveTargetColumn();
        List<HeroCombatController> targetsOnColumn = CollectEnemiesOnColumn(targetColumn);

        // 2. Xác định nòng súng (Transform)
        Transform launchTransform = GetLaunchTransform(settings);
        Vector3 muzzlePos = launchTransform != null ? launchTransform.position : transform.position;

        // 3. Tính điểm cuối cột (End Point) đâm xuyên qua hàng cuối cùng ra ngoài biên sàn đấu
        Vector3 endPoint = CalculateColumnEndPoint(targetColumn, muzzlePos, settings.penetrationDistance);

        // 4. Khởi tạo / Lấy thể hiện Prefab Laser
        HeroColumnLaserBeam laserInstance = GetOrCreateLaserInstance(settings);
        if (laserInstance == null) return;

        float duration = customDuration > 0f ? customDuration : settings.beamDuration;

        // 5. Bắn laser
        laserInstance.FireBeam(
            launchTransform != null ? launchTransform : transform,
            endPoint,
            targetsOnColumn,
            duration,
            () =>
            {
                StopContinuousRumble();
                OnLaserStopped?.Invoke(skillType);
            }
        );

        // 6. Rung màn hình liên tục trong suốt thời gian xả laser
        if (settings.enableContinuousRumble)
        {
            StartContinuousRumble(duration, settings.rumbleIntensity);
        }

        OnLaserFired?.Invoke(skillType, targetColumn, targetsOnColumn);
    }

    private void StartContinuousLaser()
    {
        EnsureControllersBound();
        SkillType skillType = ResolveEffectiveSkillType();
        SkillLaserSettings settings = GetSettingsForSkill(skillType);

        if (!IsSkillLaserEnabled(skillType))
        {
            Debug.LogWarning($"⚠️ [UniversalColumnLaserBridge] Bỏ qua StartContinuousLaser: Chiêu {skillType} chưa bật laser hoặc chưa gán Prefab!");
            return;
        }

        int targetColumn = ResolveTargetColumn();
        List<HeroCombatController> targetsOnColumn = CollectEnemiesOnColumn(targetColumn);
        Transform launchTransform = GetLaunchTransform(settings);
        Vector3 muzzlePos = launchTransform != null ? launchTransform.position : transform.position;
        Vector3 endPoint = CalculateColumnEndPoint(targetColumn, muzzlePos, settings.penetrationDistance);

        HeroColumnLaserBeam laserInstance = GetOrCreateLaserInstance(settings);
        if (laserInstance == null) return;

        Debug.Log($"<color=#00FFAA>🚀 [UniversalColumnLaserBridge] BẮT ĐẦU XẢ LASER CỘT #{targetColumn} (Mục tiêu: {targetsOnColumn.Count} kẻ địch) cho {name}!</color>");
        laserInstance.StartContinuousBeam(launchTransform != null ? launchTransform : transform, endPoint, targetsOnColumn);

        if (settings.enableContinuousRumble)
        {
            StartContinuousRumble(99f, settings.rumbleIntensity);
        }

        OnLaserFired?.Invoke(skillType, targetColumn, targetsOnColumn);
    }

    public void StopLaserSmooth(float fadeDuration = 0.12f)
    {
        if (activeLaserInstance != null)
        {
            activeLaserInstance.StopBeam(fadeDuration);
        }
        StopContinuousRumble();
        OnLaserStopped?.Invoke(currentExecutingSkillType);
    }

    public void StopLaserImmediate()
    {
        if (activeLaserInstance != null)
        {
            activeLaserInstance.StopBeam(0f);
        }
        StopContinuousRumble();
    }

    // ─────────────────────────────────────────────────────────────────
    // TÍNH TOÁN CỘT (COLUMN) & ĐIỂM CUỐI SÀN ĐẤU (END POINT)
    // ─────────────────────────────────────────────────────────────────

    private int ResolveTargetColumn()
    {
        EnsureControllersBound();

        // 1. Quét từ combatController mục tiêu chính
        if (combatController != null)
        {
            var targets = combatController.GetCurrentTargets(0);
            if (targets != null && targets.Count > 0 && targets[0] != null)
            {
                return targets[0].GridColumn;
            }

            if (combatController.CurrentTarget != null)
            {
                return combatController.CurrentTarget.GridColumn;
            }
        }

        // 2. Quét từ Animation View
        if (animView != null && animView.CurrentActionTarget != null)
        {
            return animView.CurrentActionTarget.GridColumn;
        }

        // 3. Fallback: Dùng chính Cột của Hero xuất chiêu
        if (combatController != null)
        {
            return combatController.GridColumn;
        }

        return 1; // Mặc định: Cột giữa (Center Column)
    }

    /// <summary>
    /// Tìm HeroCombatController thực sự ở Root của nhân vật (loại bỏ hoàn toàn controller rỗng ở model con).
    /// </summary>
    private HeroCombatController GetCharacterRootController()
    {
        Transform curr = transform;
        Transform highestHeroRoot = transform;

        while (curr != null)
        {
            bool isHeroNode = curr.GetComponent<HeroCombatController>() != null 
                           || curr.GetComponent<HeroCombatAnimationView>() != null;

            if (isHeroNode)
            {
                highestHeroRoot = curr;
            }
            else
            {
                // Dừng lại khi chạm tới CombatBattleController hoặc scene root
                break;
            }

            curr = curr.parent;
        }

        return highestHeroRoot.GetComponent<HeroCombatController>();
    }

    private TeamSide GetCharacterTeam()
    {
        EnsureControllersBound();

        if (combatController != null)
        {
            return combatController.Team;
        }

        HeroCombatController rootCtrl = GetCharacterRootController();
        if (rootCtrl != null)
        {
            return rootCtrl.Team;
        }

        return TeamSide.Ally;
    }

    private List<HeroCombatController> CollectEnemiesOnColumn(int column)
    {
        List<HeroCombatController> result = new List<HeroCombatController>();
        HeroCombatController[] allHeroes = FindObjectsByType<HeroCombatController>(FindObjectsInactive.Exclude);

        TeamSide myTeam = GetCharacterTeam();
        TeamSide enemyTeam = (myTeam == TeamSide.Ally) ? TeamSide.Enemy : TeamSide.Ally;

        for (int i = 0; i < allHeroes.Length; i++)
        {
            var h = allHeroes[i];
            if (h == null || h.IsDead || h.GridColumn != column) continue;

            // Bỏ qua chính bản thân nhân vật đang bắn
            if (combatController != null && h.transform.root == combatController.transform.root) continue;

            // Chỉ thu thập đối phương (enemyTeam)
            if (h.Team == enemyTeam)
            {
                result.Add(h);
            }
        }

        return result;
    }

    private Vector3 CalculateColumnEndPoint(int column, Vector3 muzzlePos, float penetrationDist)
    {
        TeamSide myTeam = GetCharacterTeam();
        TeamSide enemyTeam = (myTeam == TeamSide.Ally) ? TeamSide.Enemy : TeamSide.Ally;

        // Quy chuẩn bất biến của chiến trường:
        // - Phe Ta (Ally) luôn luôn bắn sang Phải (+X)
        // - Phe Địch (Enemy) luôn luôn bắn sang Trái (-X)
        Vector3 forwardDir = (myTeam == TeamSide.Ally) ? Vector3.right : Vector3.left;

        Vector3 endPoint;
        if (battlefieldLayout != null)
        {
            // Lấy vị trí ô hàng sau cùng (Row 2 - Backline) của phe đối phương trên Cột đó
            int backlineRow = Mathf.Max(0, battlefieldLayout.GridRows - 1);
            Vector3 backlineSlot = battlefieldLayout.GetSlotWorldPosition(backlineRow, column, enemyTeam);

            // Bắn đâm xuyên qua hàng cuối cùng thêm 6.0m ra ngoài biên sàn đấu
            endPoint = backlineSlot + (forwardDir * 6.0f);
            endPoint.z = backlineSlot.z;
        }
        else
        {
            // Fallback khi không có BattlefieldLayout trong cảnh: Bắn theo hướng forwardDir ra xa 25 mét
            endPoint = muzzlePos + (forwardDir * Mathf.Max(25f, penetrationDist));
            endPoint.z = muzzlePos.z;
        }

        // Cố định cao độ Y bằng đúng cao độ nòng súng để tia laser bắn thẳng tắp, ngang ngực!
        endPoint.y = muzzlePos.y;

        Debug.Log($"<color=#00E5FF>⚡ [UniversalColumnLaserBridge] BẮN LASER CỘT #{column}: {name} (Phe: {myTeam}) | Muzzle: {muzzlePos} -> End: {endPoint} | Hướng: {forwardDir}</color>");

        return endPoint;
    }

    private Transform GetLaunchTransform(SkillLaserSettings settings)
    {
        if (settings.customLaunchTransform != null) return settings.customLaunchTransform;

        if (sockets != null)
        {
            if (settings.launchSocket == EffectVfxSocket.Chest && sockets.ChestSocket != null)
                return sockets.ChestSocket;

            if (settings.launchSocket == EffectVfxSocket.LeftWeapon && sockets.LeftWeaponSocket != null)
                return sockets.LeftWeaponSocket;

            if (sockets.WeaponSocket != null)
                return sockets.WeaponSocket;
        }

        return transform;
    }

    private HeroColumnLaserBeam GetOrCreateLaserInstance(SkillLaserSettings settings)
    {
        if (activeLaserInstance != null)
        {
            if (!activeLaserInstance.gameObject.activeSelf)
            {
                activeLaserInstance.gameObject.SetActive(true);
            }
            return activeLaserInstance;
        }

        HeroColumnLaserBeam prefab = settings.laserBeamPrefab;
        if (prefab == null)
        {
            prefab = CombatResourceCache.GetVfxComponent<HeroColumnLaserBeam>("VFX/PF_ColumnLaserBeam");
        }
        if (prefab == null)
        {
            prefab = GetOrCreateFallbackLaserPrefab();
        }

        activeLaserInstance = Instantiate(prefab, transform.position, Quaternion.identity);
        if (activeLaserInstance != null && !activeLaserInstance.gameObject.activeSelf)
        {
            activeLaserInstance.gameObject.SetActive(true);
        }
        return activeLaserInstance;
    }

    private static HeroColumnLaserBeam GetOrCreateFallbackLaserPrefab()
    {
        if (s_sharedFallbackLaserPrefab != null) return s_sharedFallbackLaserPrefab;

        GameObject laserGo = new GameObject("[Fallback_Column_Laser_Beam]");
        s_sharedFallbackLaserPrefab = laserGo.AddComponent<HeroColumnLaserBeam>();
        DontDestroyOnLoad(laserGo);
        laserGo.SetActive(false);

        return s_sharedFallbackLaserPrefab;
    }

    // ─────────────────────────────────────────────────────────────────
    // RUNG MÀN HÌNH LIÊN TỤC (SCREEN RUMBLE ROUTINE)
    // ─────────────────────────────────────────────────────────────────

    private void StartContinuousRumble(float duration, float intensity)
    {
        StopContinuousRumble();
        Camera cam = Camera.main;
        if (cam == null) return;

        activeRumbleCoroutine = StartCoroutine(ContinuousRumbleRoutine(cam, duration, intensity));
    }

    private void StopContinuousRumble()
    {
        if (activeRumbleCoroutine != null)
        {
            StopCoroutine(activeRumbleCoroutine);
            activeRumbleCoroutine = null;
        }
    }

    private IEnumerator ContinuousRumbleRoutine(Camera cam, float duration, float intensity)
    {
        Vector3 originalPos = cam.transform.position;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float currentIntensity = intensity * UnityEngine.Random.Range(0.7f, 1.3f);
            Vector3 randomOffset = UnityEngine.Random.insideUnitSphere * currentIntensity;
            randomOffset.z = 0; // Không rung giật trục sâu camera
            cam.transform.position = originalPos + randomOffset;

            yield return null;
        }

        cam.transform.position = originalPos;
        activeRumbleCoroutine = null;
    }
}
