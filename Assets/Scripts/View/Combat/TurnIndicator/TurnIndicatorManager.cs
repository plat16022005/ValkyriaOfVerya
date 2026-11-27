using UnityEngine;

/// <summary>
/// [Manager / VFX] Bộ điều phối toàn cục hiệu ứng hiển thị lượt của Tướng BẰNG PARTICLE SYSTEM.
/// <para>
/// 1. Tự động lắng nghe các sự kiện từ <see cref="CombatBattleController"/>:
///    - OnTurnStarted: Tự động di chuyển và bật Particle Turn Indicator tại Tướng đến lượt.
///    - OnTurnFinished: Tự động tắt phát hạt khi hoàn tất lượt.
///    - OnUltimateStarted: Chuyển hiệu ứng sang Tướng đang chen lượt thi triển Tuyệt Kỹ.
///    - OnUltimateEnded: Trả lại hiệu ứng cho Tướng của lượt hiện tại (nếu còn).
///    - OnBattleEnded: Tắt toàn bộ hiệu ứng khi kết thúc trận.
/// 2. Hỗ trợ Singleton Auto-Instantiate & Procedural Particle Fallback:
///    - Tự động nạp Prefab từ Resources/VFX/TurnIndicator/VFX_TurnIndicator_Particle.
///    - Nếu chưa có Prefab, script tự động cấu hình các ParticleSystem (HorizontalBillboard + Billboard) tại runtime.
/// </para>
/// </summary>
public class TurnIndicatorManager : MonoBehaviour
{
    private static TurnIndicatorManager instance;

    public static TurnIndicatorManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<TurnIndicatorManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[TurnIndicatorManager]");
                    instance = go.AddComponent<TurnIndicatorManager>();
                    if (Application.isPlaying)
                    {
                        DontDestroyOnLoad(go);
                    }
                }
            }
            return instance;
        }
    }

    [Header("── Prefab Hiệu Ứng Particle (Khuyên Dùng) ─────────")]
    [Tooltip("Prefab Particle TurnIndicator do bạn tự thiết kế trong Editor (Nếu để trống, sẽ nạp từ Resources/VFX/TurnIndicator/VFX_TurnIndicator_Particle)")]
    [SerializeField] private TurnIndicatorParticleVfx customParticlePrefab;

    [Header("── Cài Đặt Hiển Thị (Display Settings) ────────────")]
    [Tooltip("Tự động kết nối với CombatBattleController trong Scene")]
    [SerializeField] private bool autoConnectBattle = true;

    [Tooltip("Hiển thị hiệu ứng cho cả Tướng địch khi đến lượt")]
    [SerializeField] private bool showForEnemies = true;

    private TurnIndicatorParticleVfx particleInstance;
    private CombatBattleController connectedBattleController;
    private HeroCombatController currentHero;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        EnsureParticleInstance();
    }

    private void Start()
    {
        if (autoConnectBattle)
        {
            ConnectToBattleController(CombatBattleController.Instance);
        }
    }

    private void OnEnable()
    {
        if (connectedBattleController == null && autoConnectBattle)
        {
            ConnectToBattleController(CombatBattleController.Instance);
        }
    }

    private void OnDisable()
    {
        DisconnectFromBattleController();
    }

    private void Update()
    {
        // Tự động tìm CombatBattleController nếu vừa đổi scene hoặc controller được sinh sau
        if (connectedBattleController == null && autoConnectBattle && CombatBattleController.Instance != null)
        {
            ConnectToBattleController(CombatBattleController.Instance);
        }
    }

    /// <summary>
    /// Kết nối và lắng nghe sự kiện từ CombatBattleController.
    /// </summary>
    public void ConnectToBattleController(CombatBattleController battleController)
    {
        if (battleController == null) return;
        if (connectedBattleController == battleController) return;

        DisconnectFromBattleController();

        connectedBattleController = battleController;
        connectedBattleController.OnTurnStarted += HandleTurnStarted;
        connectedBattleController.OnTurnFinished += HandleTurnFinished;
        connectedBattleController.OnUltimateStarted += HandleUltimateStarted;
        connectedBattleController.OnUltimateEnded += HandleUltimateEnded;
        connectedBattleController.OnBattleEnded += HandleBattleEnded;

        Debug.Log("🎯 [TurnIndicatorManager] Đã kết nối thành công với CombatBattleController!");
    }

    public void DisconnectFromBattleController()
    {
        if (connectedBattleController != null)
        {
            connectedBattleController.OnTurnStarted -= HandleTurnStarted;
            connectedBattleController.OnTurnFinished -= HandleTurnFinished;
            connectedBattleController.OnUltimateStarted -= HandleUltimateStarted;
            connectedBattleController.OnUltimateEnded -= HandleUltimateEnded;
            connectedBattleController.OnBattleEnded -= HandleBattleEnded;
            connectedBattleController = null;
        }
    }

    // ── XỬ LÝ SỰ KIỆN ────────────────────────────────────────────────────────

    private void HandleTurnStarted(HeroCombatController hero)
    {
        if (hero == null) return;
        if (!showForEnemies && hero.Team == TeamSide.Enemy)
        {
            Hide();
            return;
        }

        currentHero = hero;
        ShowForHero(hero);
    }

    private void HandleTurnFinished(HeroCombatController hero)
    {
        if (currentHero == hero)
        {
            currentHero = null;
            Hide();
        }
    }

    private void HandleUltimateStarted(HeroCombatController caster)
    {
        if (caster != null)
        {
            ShowForHero(caster);
        }
    }

    private void HandleUltimateEnded(HeroCombatController caster)
    {
        // Trả lại cho hero của lượt bình thường nếu có
        if (currentHero != null && !currentHero.IsDead)
        {
            ShowForHero(currentHero);
        }
        else
        {
            Hide();
        }
    }

    private void HandleBattleEnded(BattleState state)
    {
        currentHero = null;
        Hide(immediate: true);
    }

    // ── PUBLIC API ───────────────────────────────────────────────────────────

    /// <summary>
    /// Kích hoạt hiển thị Particle Turn Indicator cho một Tướng cụ thể.
    /// </summary>
    public void ShowForHero(HeroCombatController hero)
    {
        EnsureParticleInstance();
        if (particleInstance != null)
        {
            particleInstance.AttachToHero(hero);
        }
    }

    /// <summary>
    /// Ẩn hiệu ứng Particle Turn Indicator.
    /// </summary>
    public void Hide(bool immediate = false)
    {
        if (particleInstance != null)
        {
            particleInstance.Hide(immediate);
        }
    }

    // ── KHỞI TẠO INSTANCE / PROCEDURAL PARTICLE FALLBACK ─────────────────────

    private void EnsureParticleInstance()
    {
        if (particleInstance != null) return;

        // 1. Thử dùng Prefab được kéo thả vào Inspector
        if (customParticlePrefab != null)
        {
            particleInstance = Instantiate(customParticlePrefab, transform);
            particleInstance.name = "VFX_TurnIndicator_Particle_Instance";
            particleInstance.Hide(immediate: true);
            return;
        }

        // 2. Truy xuất từ bộ nhớ đệm RAM (CombatResourceCache)
        var loadedPrefab = CombatResourceCache.GetVfxPrefab("VFX/TurnIndicator/VFX_TurnIndicator_Particle");
        if (loadedPrefab != null)
        {
            GameObject go = Instantiate(loadedPrefab, transform);
            go.name = "VFX_TurnIndicator_Particle_Instance";
            particleInstance = go.GetComponent<TurnIndicatorParticleVfx>() ?? go.AddComponent<TurnIndicatorParticleVfx>();
            particleInstance.Hide(immediate: true);
            return;
        }

        // 3. Cơ chế tự tạo Procedural Particle Fallback
        particleInstance = CreateProceduralParticleFallback();
    }

    private TurnIndicatorParticleVfx CreateProceduralParticleFallback()
    {
        GameObject root = new GameObject("VFX_TurnIndicator_Particle_Procedural");
        root.transform.SetParent(transform, false);

        Material groundRingMat = CombatResourceCache.GetMaterial("VFX/TurnIndicator/Mat_TurnIndicator_GroundRing_Particle");
        Material headArrowMat = CombatResourceCache.GetMaterial("VFX/TurnIndicator/Mat_TurnIndicator_Arrow_Particle");

#if UNITY_EDITOR
        if (groundRingMat == null)
            groundRingMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/VFX/TurnIndicator/Mat_TurnIndicator_GroundRing_Particle.mat");
        if (headArrowMat == null)
            headArrowMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/VFX/TurnIndicator/Mat_TurnIndicator_Arrow_Particle.mat");
#endif

        // Layer 1: Ground Ring Particle (HorizontalBillboard)
        GameObject groundObj = new GameObject("1_GroundRing");
        groundObj.transform.SetParent(root.transform, false);
        ParticleSystem groundPs = groundObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer groundRenderer = groundObj.GetComponent<ParticleSystemRenderer>();
        if (groundRenderer != null && groundRingMat != null)
        {
            groundRenderer.sharedMaterial = groundRingMat;
            groundRenderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            groundRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            groundRenderer.receiveShadows = false;
            groundRenderer.sortingOrder = 0;
            groundRenderer.sortingFudge = 0f;
        }
        var gMain = groundPs.main;
        gMain.duration = 1.0f;
        gMain.loop = true;
        gMain.startLifetime = 1.0f;
        gMain.startSpeed = 0f;
        gMain.startSize = 1.6f;
        gMain.startColor = new Color(0f, 0.95f, 1f, 1f);
        gMain.playOnAwake = false;
        var gRot = groundPs.rotationOverLifetime;
        gRot.enabled = true;
        gRot.z = 50f * Mathf.Deg2Rad;

        // Layer 2: Head Arrow Particle (Billboard)
        GameObject arrowObj = new GameObject("2_HeadArrow");
        arrowObj.transform.SetParent(root.transform, false);
        arrowObj.transform.localPosition = new Vector3(0f, 2.5f, 0f);
        ParticleSystem arrowPs = arrowObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer arrowRenderer = arrowObj.GetComponent<ParticleSystemRenderer>();
        if (arrowRenderer != null && headArrowMat != null)
        {
            arrowRenderer.sharedMaterial = headArrowMat;
            arrowRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            arrowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arrowRenderer.receiveShadows = false;
            arrowRenderer.sortingOrder = 105;
            arrowRenderer.sortingFudge = -100f;
        }
        var aMain = arrowPs.main;
        aMain.duration = 1.0f;
        aMain.loop = true;
        aMain.startLifetime = 1.0f;
        aMain.startSpeed = 0f;
        aMain.startSize = 0.55f;
        aMain.startColor = new Color(0f, 0.95f, 1f, 1f);
        aMain.playOnAwake = false;

        TurnIndicatorParticleVfx vfx = root.AddComponent<TurnIndicatorParticleVfx>();
        vfx.AutoFindParticles();
        vfx.Hide(immediate: true);

        Debug.Log("✨ [TurnIndicatorManager] Đã tự động tạo Procedural Particle TurnIndicator!");
        return vfx;
    }
}
