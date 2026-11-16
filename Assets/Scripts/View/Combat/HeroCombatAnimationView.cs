using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View] Káº¿t ná»‘i táº§ng Controller (<see cref="HeroCombatController"/>) vá»›i táº§ng diá»…n hoáº¡t (<see cref="Animator"/>) cá»§a TÆ°á»›ng.
/// <para>
/// TuÃ¢n thá»§ quy chuáº©n DefaultCharacter.controller vÃ  .agents/rules/character_animation_and_vfx_system.md:
/// - 2 Triggers: TakeHit, Die.
/// - 6 Bools: NormalAttack, ActiveSkill, UltimateSkill, MoveUp, Started, MoveDown.
/// - Animation Events Timeline: OnAnimCharge, OnAnimLeaveShadow, OnAnimHit, OnAnimDismissShadow, OnAnimComplete.
/// </para>
/// <para>
/// Luá»“ng hÃ nh vi di chuyá»ƒn ká»¹ nÄƒng:
/// 1. Náº¿u ká»¹ nÄƒng yÃªu cáº§u di chuyá»ƒn (Target, Row, Column, Formation):
///    - PhÃ¡t animation MoveUp vÃ  lÆ°á»›t Ä‘áº¿n vá»‹ trÃ­ xuáº¥t chiÃªu.
///    - Äáº¿n nÆ¡i: Táº¯t MoveUp Ä‘á»ƒ chuyá»ƒn vá» Idle.
///    - PhÃ¡t animation Attack (NormalAttack / ActiveSkill / UltimateSkill).
///    - ÄÃ²n Ä‘Ã¡nh xong (OnAnimComplete): Táº¯t bool Attack chuyá»ƒn vá» Idle.
///    - PhÃ¡t animation MoveDown vÃ  lÆ°á»›t vá» láº¡i vá»‹ trÃ­ ban Ä‘áº§u ("chá»— cÅ©").
///    - Äáº¿n nÆ¡i: Táº¯t MoveDown Ä‘á»ƒ chuyá»ƒn vá» Idle.
/// 2. Náº¿u ká»¹ nÄƒng Ä‘á»©ng táº¡i chá»— (StayInPlace):
///    - PhÃ¡t animation Attack trá»±c tiáº¿p táº¡i chá»—, khÃ´ng di chuyá»ƒn.
/// </para>
/// </summary>
[RequireComponent(typeof(HeroCombatController))]
public class HeroCombatAnimationView : MonoBehaviour
{
    [Header("â”€â”€ Tham Chiáº¿u Animator â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€")]
    [Tooltip("Animator cá»§a nhÃ¢n váº­t 3D (náº¿u Ä‘á»ƒ trá»‘ng script sáº½ tá»± tÃ¬m trong object nÃ y hoáº·c con)")]
    [SerializeField] private Animator animator;

    [Header("â”€â”€ 2 Triggers (Chá»‰ TakeHit & Die) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€")]
    [SerializeField] private string takeHitTrigger = "TakeHit";
    [SerializeField] private string dieTrigger = "Die";
    [SerializeField] private string parryTrigger = "Parry";
    [SerializeField] private string missTrigger = "Miss";

    [Header("â”€â”€ 6 Bools (ÄÃ²n ÄÃ¡nh & Di Chuyá»ƒn) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€")]
    [SerializeField] private string normalAttackBool = "NormalAttack";
    [SerializeField] private string activeSkillBool = "ActiveSkill";
    [SerializeField] private string ultimateSkillBool = "UltimateSkill";
    [SerializeField] private string startedBool = "Started";
    [SerializeField] private string moveUpBool = "MoveUp";
    [SerializeField] private string moveDownBool = "MoveDown";

    [Header("â”€â”€ Hoáº¡t áº¢nh Khá»Ÿi Äáº§u Tráº­n (Combat Start / Intro) â”€â”€â”€â”€â”€â”€â”€")]
    [Tooltip("Tá»± Ä‘á»™ng phÃ¡t hoáº¡t áº£nh Started khi báº¯t Ä‘áº§u tráº­n Ä‘áº¥u (náº¿u cÃ³ clip Started hoáº·c cÃ³ ná»™i táº¡i)")]
    [SerializeField] private bool playStartedAnimOnCombatStart = true;

    [Tooltip("Chá»‰ phÃ¡t hoáº¡t áº£nh khi tÆ°á»›ng cÃ³ ná»™i táº¡i (Combat Start Passive). Náº¿u false: má»i tÆ°á»›ng cÃ³ clip Started Ä‘á»u phÃ¡t.")]
    [SerializeField] private bool onlyIfHasCombatStartPassive = false;

    [Tooltip("Thá»i lÆ°á»£ng máº·c Ä‘á»‹nh cá»§a hoáº¡t áº£nh Started náº¿u khÃ´ng Ä‘á»c Ä‘Æ°á»£c Ä‘á»™ dÃ i tá»« AnimationClip (giÃ¢y)")]
    [SerializeField] private float defaultStartedDuration = 1.5f;

    private Coroutine combatStartAnimCoroutine;

    [Header("â”€â”€ Cáº¥u HÃ¬nh Di Chuyá»ƒn Khi Ra ÄÃ²n (Skill Movement) â”€â”€")]
    [Tooltip("Tá»‘c Ä‘á»™ lÆ°á»›t di chuyá»ƒn lÃªn vÃ  vá» láº¡i chá»— cÅ© (m/s)")]
    [SerializeField] private float moveSpeed = 14f;

    [Tooltip("Thá»i gian di chuyá»ƒn tá»‘i thiá»ƒu khi khoáº£ng cÃ¡ch ráº¥t gáº§n (giÃ¢y)")]
    [SerializeField] private float minMoveDuration = 0.3f;

    [Header("â”€â”€ Cáº¥u HÃ¬nh Khoáº£ng CÃ¡ch MoveUp (Target Offset) â”€â”€â”€â”€â”€â”€â”€â”€â”€")]
    [Tooltip("Khoáº£ng cÃ¡ch Ä‘á»©ng trÆ°á»›c máº·t má»¥c tiÃªu sau khi MoveUp táº¥n cÃ´ng cáº­n chiáº¿n (máº·c Ä‘á»‹nh 1.3m).\nCÃ³ thá»ƒ tÃ¹y chá»‰nh theo sáº£i tay/vÅ© khÃ­, hoáº·c ghi Ä‘Ã¨ riÃªng cho tá»«ng chiÃªu trong HeroSkillConfig.")]
    [SerializeField] private float meleeOffset = 1.3f;

    [Tooltip("Khoáº£ng cÃ¡ch Ä‘á»©ng trÆ°á»›c Ä‘á»™i hÃ¬nh khi tung Ä‘áº¡i chiÃªu quÃ©t toÃ n Ä‘á»™i sau khi MoveUp (máº·c Ä‘á»‹nh 1.6m).\nCÃ³ thá»ƒ ghi Ä‘Ã¨ riÃªng cho tá»«ng chiÃªu trong HeroSkillConfig.")]
    [SerializeField] private float formationOffset = 1.6f;

    [Tooltip("Khoáº£ng dá»«ng ngáº¯n (giÃ¢y) khi Ä‘áº¿n Ä‘Ã­ch trÆ°á»›c khi vung Ä‘Ã²n (Ä‘á»ƒ Animator á»•n Ä‘á»‹nh vá» Idle)")]
    [SerializeField] private float pauseBeforeAttack = 0.05f;

    [Tooltip("Khoáº£ng dá»«ng ngáº¯n (giÃ¢y) sau khi Ä‘Ã¡nh xong trÆ°á»›c khi lÆ°á»›t vá» láº¡i Ã´ cÅ©")]
    [SerializeField] private float pauseAfterAttack = 0.08f;

    [Header("â”€â”€ CÆ¡ Cháº¿ Káº¿t ThÃºc Animation Clip â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€")]
    [Tooltip("Náº¿u Báº¬T: Äá»£i Animation Event (OnAnimComplete) trÃªn timeline Ä‘á»ƒ táº¯t bool vá» Idle.\nNáº¿u Táº®T: Tá»± Ä‘á»™ng táº¯t bool sau fixedDuration.")]
    [SerializeField] private bool useAnimationEvents = true;

    [Tooltip("Thá»i gian an toÃ n tá»‘i Ä‘a (giÃ¢y) Ä‘á»ƒ trÃ¡nh káº¹t náº¿u clip quÃªn gáº¯n OnAnimComplete (0 = Táº®T, Ä‘á»ƒ animation cháº¡y theo timeline)")]
    [SerializeField] private float safetyTimeoutSeconds = 6.0f;

    [Header("â”€â”€ Rung & Dá»«ng MÃ n HÃ¬nh (Screen Shake & Hit Stop) â”€")]
    [Tooltip("Thá»i gian rung mÃ n hÃ¬nh máº·c Ä‘á»‹nh (giÃ¢y) náº¿u khÃ´ng Ä‘iá»n trÃªn Animation Event")]
    [SerializeField] private float defaultShakeDuration = 0.15f;

    [Tooltip("Äá»™ máº¡nh rung mÃ n hÃ¬nh máº·c Ä‘á»‹nh náº¿u khÃ´ng Ä‘iá»n trÃªn Animation Event")]
    [SerializeField] private float defaultShakeIntensity = 0.15f;

    [Tooltip("Thá»i gian dá»«ng mÃ n hÃ¬nh máº·c Ä‘á»‹nh (giÃ¢y) náº¿u khÃ´ng Ä‘iá»n trÃªn Animation Event")]
    [SerializeField] private float defaultHitStopDuration = 0.08f;

    [Header("â”€â”€ Hiá»‡u á»¨ng DÆ° áº¢nh (Afterimage / Ghost Trail) â”€â”€â”€â”€â”€â”€")]
    [Tooltip("Khoáº£ng cÃ¡ch frame máº·c Ä‘á»‹nh Ä‘á»ƒ sinh 1 dÆ° áº£nh (vÃ­ dá»¥: 2 = cá»© má»—i 2 frame sinh 1 áº£nh)")]
    [SerializeField] private int defaultAfterimageFrameInterval = 2;

    [Tooltip("Thá»i gian tá»“n táº¡i má» dáº§n cá»§a dÆ° áº£nh (giÃ¢y)")]
    [SerializeField] private float defaultAfterimageFadeDuration = 0.3f;

    [Tooltip("MÃ u sáº¯c cá»§a dÆ° áº£nh (Neon Cyan máº·c Ä‘á»‹nh #00E5FF)")]
    [SerializeField] private Color defaultAfterimageColor = new Color(0f, 0.9f, 1f, 0.5f);

    [Tooltip("Material tÃ¹y chá»‰nh cho dÆ° áº£nh (náº¿u Ä‘á»ƒ trá»‘ng script sáº½ tá»± táº¡o Material Unlit)")]
    [SerializeField] private Material customAfterimageMaterial;

    [Tooltip("Há»‡ sá»‘ tá»‰ lá»‡ kÃ­ch thÆ°á»›c dÆ° áº£nh so vá»›i nhÃ¢n váº­t (1.0 = chuáº©n tá»‰ lá»‡ 1:1)")]
    [Range(0.1f, 3.0f)]
    [SerializeField] private float afterimageScaleMultiplier = 1.0f;

    [Header("â”€â”€ Hiá»‡u á»¨ng Luá»“ng KhÃ­ Lao Tá»›i (Dash Wind Aura / Mach Tunnel) â”€â”€")]
    [Tooltip("Prefab luá»“ng khÃ­ bao quanh khi lÆ°á»›t (Mach Tunnel / Wind Aura)")]
    [SerializeField] private GameObject defaultDashAuraPrefab;

    [Tooltip("Äiá»ƒm neo gáº¯n luá»“ng khÃ­ (Chest = giá»¯a ngá»±c, Root = gá»‘c chÃ¢n)")]
    [SerializeField] private EffectVfxSocket dashAuraSocket = EffectVfxSocket.Chest;

    [Tooltip("Khoáº£ng cÃ¡ch bÃ¹ vá»‹ trÃ­ luá»“ng khÃ­ (Local Offset theo hÆ°á»›ng nhÃ¢n váº­t)")]
    [SerializeField] private Vector3 dashAuraOffset = Vector3.zero;

    [Tooltip("Há»‡ sá»‘ kÃ­ch thÆ°á»›c luá»“ng khÃ­ so vá»›i nhÃ¢n váº­t (1.0 = chuáº©n)")]
    [SerializeField] private float dashAuraScaleMultiplier = 1.0f;

    [Tooltip("Thá»i gian tá»“n táº¡i tá»‘i Ä‘a an toÃ n (giÃ¢y) Ä‘á» phÃ²ng animation khÃ´ng gá»i End")]
    [SerializeField] private float dashAuraMaxDuration = 1.5f;

    [Tooltip("MÃ u sáº¯c luá»“ng khÃ­ (tráº¯ng = giá»¯ mÃ u máº·c Ä‘á»‹nh cá»§a Prefab, hoáº·c Ä‘á»•i sang cam/cyan/vÃ ng...)")]
    [SerializeField] private Color defaultDashAuraColor = Color.white;

    // C# Events cho cÃ¡c há»‡ thá»‘ng VFX/Combat láº¯ng nghe Animation Events trÃªn Timeline
    public event Action<SkillType> OnSkillAttackStarted;
    public event Action<int> OnAnimationCharge;
    public event Action OnAnimationLeaveShadow;
    public event Action<int> OnAnimationHit;
    public event Action OnAnimationDismissShadow;
    public event Action OnAnimationComplete;
    public event Action<int> OnAnimationDashStart;
    public event Action<int> OnAnimationDashEnd;
    public event Action<float, float> OnAnimationScreenShakeRequested;
    public event Action<float> OnAnimationHitStopRequested;
    public event Action<int, float, Color> OnAnimationAfterimageStart;
    public event Action OnAnimationAfterimageEnd;
    public event Action<GameObject, float, Color> OnAnimationDashAuraStart;
    public event Action OnAnimationDashAuraEnd;
    public event Action<int> OnAnimationAreaVfx;

    /// <summary>
    /// Äang trong quÃ¡ trÃ¬nh diá»…n hoáº¡t chiÃªu thá»©c / Ä‘Ã²n Ä‘Ã¡nh hay khÃ´ng.
    /// Bao gá»“m toÃ n bá»™ chuá»—i: MoveUp -> Idle -> Attack -> Idle -> MoveDown -> Idle.
    /// </summary>
    public bool IsActing { get; private set; } = false;
    public SkillType CurrentExecutingSkillType { get; private set; } = SkillType.NormalAttack;

    /// <summary>
    /// Má»¥c tiÃªu mÃ  chiÃªu thá»©c Ä‘ang diá»…n hoáº¡t nháº¯m tá»›i.
    /// </summary>
    public HeroCombatController CurrentActionTarget { get; private set; }

    /// <summary>
    /// Khoáº£ng cÃ¡ch Ä‘á»©ng trÆ°á»›c máº·t má»¥c tiÃªu sau khi MoveUp (Ä‘Æ¡n vá»‹: mÃ©t).
    /// </summary>
    public float MoveUpDistanceOffset
    {
        get => meleeOffset;
        set => meleeOffset = Mathf.Max(0.1f, value);
    }

    /// <summary>
    /// Khoáº£ng cÃ¡ch Ä‘á»©ng trÆ°á»›c máº·t má»¥c tiÃªu cáº­n chiáº¿n (tÆ°Æ¡ng Ä‘Æ°Æ¡ng MoveUpDistanceOffset).
    /// </summary>
    public float MeleeOffset
    {
        get => meleeOffset;
        set => meleeOffset = Mathf.Max(0.1f, value);
    }

    /// <summary>
    /// Khoáº£ng cÃ¡ch Ä‘á»©ng trÆ°á»›c Ä‘á»™i hÃ¬nh Ä‘á»‹ch khi tung chiÃªu toÃ n Ä‘á»™i.
    /// </summary>
    public float FormationOffset
    {
        get => formationOffset;
        set => formationOffset = Mathf.Max(0.1f, value);
    }

    private HeroCombatController combatController;
    private CombatBattlefieldLayout battlefieldLayout;

    private int takeHitHash;
    private int dieHash;
    private int parryHash;
    private int missHash;
    private readonly HashSet<int> existingParamHashes = new();

    private int normalAttackHash;
    private int activeSkillHash;
    private int ultimateSkillHash;
    private int startedHash;
    private int moveUpHash;
    private int moveDownHash;

    private Coroutine skillActionCoroutine;
    private Vector3 originalPosition;
    private Quaternion originalRotation;
    private bool hasOriginalTransformSaved = false;

    // Quáº£n lÃ½ Camera Shake & Hit Stop
    private static bool s_isCameraShaking = false;
    private static Vector3 s_originalCameraPos;
    private static float s_hitStopEndTime = 0f;
    private Coroutine activeShakeCoroutine;
    private Coroutine activeHitStopCoroutine;

    // Quáº£n lÃ½ DÆ° áº£nh (Afterimage)
    private Coroutine activeAfterimageCoroutine;
    private Color currentActiveAfterimageColor;

    // Quáº£n lÃ½ Luá»“ng KhÃ­ Lao Tá»›i (Dash Wind Aura)
    private GameObject activeDashAuraInstance;
    private Coroutine activeDashAuraCoroutine;

    // Quáº£n lÃ½ cÃ¡c pha lÆ°á»›t Ä‘Ã¢m xuyÃªn trong chiÃªu thá»©c hiá»‡n táº¡i
    private List<SkillDashRuntimeTracker> activeDashTrackers;
    private float currentSkillTimer = 0f;

    private void OnValidate()
    {
        currentActiveAfterimageColor = defaultAfterimageColor;
    }

    /// <summary>
    /// Sao chÃ©p toÃ n bá»™ cáº¥u hÃ¬nh Inspector tá»« má»™t view khÃ¡c (cÃ¹ng nhÃ¢n váº­t) sang view nÃ y.
    /// </summary>
    private void CopyConfigurationFrom(HeroCombatAnimationView src)
    {
        if (src == null || src == this) return;

        if (src.animator != null) animator = src.animator;

        takeHitTrigger = src.takeHitTrigger;
        dieTrigger = src.dieTrigger;
        parryTrigger = src.parryTrigger;
        missTrigger = src.missTrigger;
        normalAttackBool = src.normalAttackBool;
        activeSkillBool = src.activeSkillBool;
        ultimateSkillBool = src.ultimateSkillBool;
        startedBool = src.startedBool;
        moveUpBool = src.moveUpBool;
        moveDownBool = src.moveDownBool;

        moveSpeed = src.moveSpeed;
        minMoveDuration = src.minMoveDuration;
        meleeOffset = src.meleeOffset;
        formationOffset = src.formationOffset;
        pauseBeforeAttack = src.pauseBeforeAttack;
        pauseAfterAttack = src.pauseAfterAttack;

        useAnimationEvents = src.useAnimationEvents;
        safetyTimeoutSeconds = src.safetyTimeoutSeconds;

        defaultShakeDuration = src.defaultShakeDuration;
        defaultShakeIntensity = src.defaultShakeIntensity;
        defaultHitStopDuration = src.defaultHitStopDuration;

        defaultAfterimageFrameInterval = src.defaultAfterimageFrameInterval;
        defaultAfterimageFadeDuration = src.defaultAfterimageFadeDuration;
        defaultAfterimageColor = src.defaultAfterimageColor;
        customAfterimageMaterial = src.customAfterimageMaterial;
        afterimageScaleMultiplier = src.afterimageScaleMultiplier;

        defaultDashAuraPrefab = src.defaultDashAuraPrefab;
        dashAuraSocket = src.dashAuraSocket;
        dashAuraOffset = src.dashAuraOffset;
        dashAuraScaleMultiplier = src.dashAuraScaleMultiplier;
        dashAuraMaxDuration = src.dashAuraMaxDuration;
        defaultDashAuraColor = src.defaultDashAuraColor;

        currentActiveAfterimageColor = defaultAfterimageColor;
    }

    private void Awake()
    {
        combatController = (transform.root != null ? transform.root.GetComponent<HeroCombatController>() : null)
            ?? GetComponentInParent<HeroCombatController>()
            ?? GetComponent<HeroCombatController>()
            ?? GetComponentInChildren<HeroCombatController>();

        battlefieldLayout = GetComponentInParent<CombatBattlefieldLayout>() 
            ?? FindFirstObjectByType<CombatBattlefieldLayout>();

        // Äá»“ng bá»™ toÃ n diá»‡n cáº¥u hÃ¬nh Afterimage giá»¯a cÃ¡c GameObject con vÃ  Root Ä‘á»ƒ mÃ u luÃ´n Ä‘á»“ng nháº¥t 100%
        Transform charRoot = GetCharacterRootTransform();
        if (charRoot != null)
        {
            var allViews = charRoot.GetComponentsInChildren<HeroCombatAnimationView>(true);

            // Náº¿u view nÃ y á»Ÿ Root (thÆ°á»ng do Spawner tá»± thÃªm vá»›i giÃ¡ trá»‹ máº·c Ä‘á»‹nh) vÃ  prefab Ä‘Ã£ cÃ³ view cáº¥u hÃ¬nh sáºµn
            // trÃªn object con (VD: Armature chá»©a Animator), káº¿ thá»«a toÃ n bá»™ cáº¥u hÃ¬nh Ä‘Ã³ trÆ°á»›c khi view con bá»‹ há»§y.
            if (charRoot == this.transform)
            {
                foreach (var v in allViews)
                {
                    if (v != null && v != this)
                    {
                        CopyConfigurationFrom(v);
                        break;
                    }
                }
            }
            Color effectiveColor = defaultAfterimageColor;

            // Náº¿u cÃ³ báº¥t ká»³ view nÃ o Ä‘Æ°á»£c chá»‰nh mÃ u tÃ¹y chá»‰nh (khÃ¡c mÃ u cyan máº·c Ä‘á»‹nh), Æ°u tiÃªn láº¥y mÃ u Ä‘Ã³
            foreach (var v in allViews)
            {
                if (v != null && IsCustomizedColor(v.defaultAfterimageColor))
                {
                    effectiveColor = v.defaultAfterimageColor;
                    break;
                }
            }

            defaultAfterimageColor = effectiveColor;
            currentActiveAfterimageColor = effectiveColor;

            if (charRoot != this.transform)
            {
                var rootView = charRoot.GetComponent<HeroCombatAnimationView>();
                if (rootView != null && rootView != this)
                {
                    rootView.defaultAfterimageColor = effectiveColor;
                    rootView.currentActiveAfterimageColor = effectiveColor;
                    enabled = false;
                    Destroy(this);
                    return;
                }
            }
            else
            {
                // Component nÃ y á»Ÿ Root: dá»n dáº¹p cÃ¡c view con vÃ  gÃ¡n forwarder
                foreach (var cv in allViews)
                {
                    if (cv != null && cv != this)
                    {
                        cv.defaultAfterimageColor = effectiveColor;
                        cv.currentActiveAfterimageColor = effectiveColor;
                        cv.enabled = false;
                        Destroy(cv);
                    }
                }
            }
        }
        else
        {
            currentActiveAfterimageColor = defaultAfterimageColor;
        }

        if (animator == null)
        {
            animator = GetComponent<Animator>();
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
        }

        // Gáº¯n Event Forwarder lÃªn GameObject chá»©a Animator náº¿u Animator náº±m á»Ÿ GameObject con
        if (animator != null && animator.gameObject != this.gameObject)
        {
            var forwarder = animator.GetComponent<HeroCombatAnimationEventForwarder>();
            if (forwarder == null)
            {
                forwarder = animator.gameObject.AddComponent<HeroCombatAnimationEventForwarder>();
            }
            forwarder.targetView = this;
        }

        // Cache Hashes cho hiá»‡u nÄƒng tá»‘i Æ°u
        takeHitHash = Animator.StringToHash(takeHitTrigger);
        dieHash = Animator.StringToHash(dieTrigger);
        parryHash = Animator.StringToHash(parryTrigger);
        missHash = Animator.StringToHash(missTrigger);

        normalAttackHash = Animator.StringToHash(normalAttackBool);
        activeSkillHash = Animator.StringToHash(activeSkillBool);
        ultimateSkillHash = Animator.StringToHash(ultimateSkillBool);
        startedHash = Animator.StringToHash(startedBool);
        moveUpHash = Animator.StringToHash(moveUpBool);
        moveDownHash = Animator.StringToHash(moveDownBool);

        CacheAnimatorParameters();
    }

    private void OnEnable()
    {
        if (combatController == null)
        {
            combatController = (transform.root != null ? transform.root.GetComponent<HeroCombatController>() : null)
                ?? GetComponentInParent<HeroCombatController>()
                ?? GetComponent<HeroCombatController>()
                ?? GetComponentInChildren<HeroCombatController>();
        }

        if (combatController == null) return;

        combatController.OnAttackPerformed -= HandleAttackPerformed;
        combatController.OnAttackPerformed += HandleAttackPerformed;
        combatController.OnSkillExecuted -= HandleSkillExecuted;
        combatController.OnSkillExecuted += HandleSkillExecuted;
        combatController.OnUltimateUnleashed -= HandleUltimateUnleashed;
        combatController.OnUltimateUnleashed += HandleUltimateUnleashed;
        combatController.OnTakeHit -= HandleTakeHit;
        combatController.OnTakeHit += HandleTakeHit;
        combatController.OnDied -= HandleDied;
        combatController.OnDied += HandleDied;
        combatController.OnCombatStarted -= HandleCombatStarted;
        combatController.OnCombatStarted += HandleCombatStarted;
    }

    private void OnDisable()
    {
        if (combatController != null)
        {
            combatController.OnAttackPerformed -= HandleAttackPerformed;
            combatController.OnSkillExecuted -= HandleSkillExecuted;
            combatController.OnUltimateUnleashed -= HandleUltimateUnleashed;
            combatController.OnTakeHit -= HandleTakeHit;
            combatController.OnDied -= HandleDied;
            combatController.OnCombatStarted -= HandleCombatStarted;
        }

        if (combatStartAnimCoroutine != null)
        {
            StopCoroutine(combatStartAnimCoroutine);
            combatStartAnimCoroutine = null;
            SetStarted(false);
        }

        if (activeShakeCoroutine != null)
        {
            StopCoroutine(activeShakeCoroutine);
            activeShakeCoroutine = null;
            if (s_isCameraShaking && Camera.main != null)
            {
                Camera.main.transform.localPosition = s_originalCameraPos;
                s_isCameraShaking = false;
            }
        }

        if (activeHitStopCoroutine != null)
        {
            StopCoroutine(activeHitStopCoroutine);
            activeHitStopCoroutine = null;
            Time.timeScale = 1f;
            s_hitStopEndTime = 0f;
        }

        StopAfterimage();
        StopDashAura();

        ResetAllActionBools();
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // Xá»­ LÃ½ TÃ­n Hiá»‡u Tá»« Controller
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    private void HandleAttackPerformed(HeroCombatController target, DamageResult damage)
    {
        if (IsActing) return;
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.IsSkippingBattle) return;
        SkillConfigEntry normalConfig = combatController?.SkillService?.Config?.NormalAttack;
        StartSkillActionSequence(SkillType.NormalAttack, target, normalConfig);
    }

    private void HandleSkillExecuted(SkillResult result)
    {
        if (!result.IsSuccess) return;
        // Tuyệt Kỹ đã được khởi động trực tiếp qua sự kiện HandleUltimateUnleashed, tránh kích hoạt lặp
        if (result.SkillType == SkillType.Ultimate) return;
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.IsSkippingBattle) return;
        StartSkillActionSequence(result.SkillType, result.MainTarget, result.SkillConfig);
    }

    private void HandleUltimateUnleashed(HeroCombatController target)
    {
        if (IsActing) return;
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.IsSkippingBattle) return;
        SkillConfigEntry ultConfig = combatController?.SkillService?.Config?.UltimateSkill;
        StartSkillActionSequence(SkillType.Ultimate, target, ultConfig);
    }

    private void HandleTakeHit(DamageResult damage, HeroCombatController attacker)
    {
        if (combatController != null && combatController.IsDead) return;
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.IsSkippingBattle) return;

        if (damage.IsMiss)
        {
            TriggerMiss();
            return;
        }

        if (damage.IsParry)
        {
            TriggerParry();
            return;
        }

        TriggerTakeHit();
    }

    private void HandleDied(HeroCombatController deadHero)
    {
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.IsSkippingBattle) return;
        TriggerDie();
    }

    private void HandleCombatStarted(List<HeroCombatController> allAllies, List<HeroCombatController> allEnemies)
    {
        if (!playStartedAnimOnCombatStart) return;

        // Náº¿u báº­t cháº¿ Ä‘á»™ chá»‰ phÃ¡t cho tÆ°á»›ng cÃ³ ná»™i táº¡i
        if (onlyIfHasCombatStartPassive)
        {
            bool hasPassive = combatController != null && combatController.SkillService != null 
                && combatController.SkillService.Config != null 
                && combatController.SkillService.Config.PassiveSkill != null 
                && !string.IsNullOrEmpty(combatController.SkillService.Config.PassiveSkill.passiveId);
            if (!hasPassive) return;
        }

        PlayCombatStartAnimation();
    }

    /// <summary>
    /// PhÃ¡t hoáº¡t áº£nh khá»Ÿi Ä‘áº§u tráº­n Ä‘áº¥u (Started / Intro / KÃ­ch hoáº¡t ná»™i táº¡i Ä‘áº§u tráº­n).
    /// Báº­t IsActing = true Ä‘á»ƒ chiáº¿n trÆ°á»ng chá» tÆ°á»›ng hoÃ n táº¥t hoáº¡t áº£nh trÆ°á»›c khi báº¯t Ä‘áº§u lÆ°á»£t Ä‘Ã¡nh.
    /// </summary>
    public void PlayCombatStartAnimation(float customDuration = -1f)
    {
        if (!gameObject.activeInHierarchy) return;

        if (combatStartAnimCoroutine != null)
        {
            StopCoroutine(combatStartAnimCoroutine);
        }

        combatStartAnimCoroutine = StartCoroutine(PerformCombatStartRoutine(customDuration));
    }

    private IEnumerator PerformCombatStartRoutine(float customDuration)
    {
        IsActing = true;
        SetStarted(true);

        AnimationClip clip = GetAnimationClipByName(startedBool);
        float duration = customDuration > 0f ? customDuration : (clip != null ? clip.length : defaultStartedDuration);

        // Cho 1 frame Ä‘á»ƒ Animator nháº­n bool Started = true vÃ  báº¯t Ä‘áº§u transition
        yield return null;

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            yield return null;
        }

        SetStarted(false);

        // Cho 1 frame Ä‘á»ƒ Animator chuyá»ƒn tá»« Started vá» Idle
        yield return null;

        IsActing = false;
        combatStartAnimCoroutine = null;
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // Chuá»—i HÃ nh Äá»™ng Di Chuyá»ƒn & Táº¥n CÃ´ng ToÃ n Diá»‡n (Skill Sequence)
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Khá»Ÿi Ä‘á»™ng chuá»—i diá»…n hoáº¡t di chuyá»ƒn vÃ  táº¥n cÃ´ng cá»§a ká»¹ nÄƒng:
    /// MoveUp -> Idle -> Attack Animation -> Idle -> MoveDown -> Idle vá» chá»— cÅ©.
    /// </summary>
    public void StartSkillActionSequence(
        SkillType skillType, 
        HeroCombatController target, 
        SkillConfigEntry skillConfig,
        float customDuration = -1f)
    {
        if (!gameObject.activeInHierarchy) return;

        CurrentActionTarget = target;

        if (skillActionCoroutine != null)
        {
            StopCoroutine(skillActionCoroutine);
            skillActionCoroutine = null;
        }

        skillActionCoroutine = StartCoroutine(PerformSkillActionRoutine(skillType, target, skillConfig, customDuration));
    }

    private IEnumerator PerformSkillActionRoutine(
        SkillType skillType, 
        HeroCombatController target, 
        SkillConfigEntry skillConfig,
        float customDuration)
    {
        IsActing = true;

        // 1. LÆ°u láº¡i vá»‹ trÃ­ vÃ  gÃ³c quay ban Ä‘áº§u náº¿u chÆ°a lÆ°u
        if (!hasOriginalTransformSaved)
        {
            originalPosition = transform.position;
            originalRotation = transform.rotation;
            hasOriginalTransformSaved = true;
        }

        // 2. XÃ¡c Ä‘á»‹nh kiá»ƒu di chuyá»ƒn cá»§a chiÃªu thá»©c
        SkillMovementType configuredType = skillConfig != null ? skillConfig.movementType : SkillMovementType.AutoByTargetScope;
        SkillMovementType resolvedType = ResolveMovementType(configuredType, skillConfig);

        // 3. TÃ­nh toÃ¡n vá»‹ trÃ­ xuáº¥t chiÃªu Ä‘Ã­ch Ä‘áº¿n trong khÃ´ng gian 3D
        Vector3 targetPos = originalPosition;
        bool needsMove = false;

        if (resolvedType != SkillMovementType.StayInPlace)
        {
            targetPos = CalculateTargetPosition(resolvedType, target, skillConfig);
            if (Vector3.Distance(originalPosition, targetPos) > 0.15f)
            {
                needsMove = true;
            }
        }

        // â”€â”€ BÆ¯á»šC 1: Náº¾U Cáº¦N DI CHUYá»‚N -> PHÃT MOVEUP & LÆ¯á»šT Äáº¾N ÄÃCH â”€â”€â”€â”€â”€â”€â”€â”€â”€
        if (needsMove)
        {
            SetMoveUp(true);

            // Báº¯n event OnAnimLeaveShadow náº¿u cÃ³ (há»— trá»£ tÃ n áº£nh giá»¯ Ã´ xuáº¥t phÃ¡t)
            OnAnimLeaveShadow();

            yield return MoveTowardsRoutine(targetPos, moveSpeed);

            // Äáº¿n nÆ¡i: Cá»‘ Ä‘á»‹nh vá»‹ trÃ­ vÃ  Táº®T MoveUp Ä‘á»ƒ chuyá»ƒn vá» Idle
            transform.position = targetPos;
            SetMoveUp(false);

            if (pauseBeforeAttack > 0f)
            {
                yield return new WaitForSeconds(pauseBeforeAttack);
            }
        }

        // â”€â”€ BÆ¯á»šC 2: PHÃT ANIMATION ATTACK (NormalAttack / Active / Ult) â”€â”€â”€â”€â”€â”€â”€â”€
        CurrentExecutingSkillType = skillType;
        int attackHash = skillType switch
        {
            SkillType.ActiveSkill => activeSkillHash,
            SkillType.Ultimate => ultimateSkillHash,
            _ => normalAttackHash
        };

        if (animator != null && animator.isActiveAndEnabled)
        {
            ResetAttackBoolsOnly();
            animator.SetBool(attackHash, true);
        }

        // Báº¯n event bÃ¡o hiá»‡u clip báº¯t Ä‘áº§u phÃ¡t (Frame 0 cá»§a chiÃªu)
        OnSkillAttackStarted?.Invoke(skillType);

        // Chá» animation hoÃ n thÃ nh (qua Animation Event OnAnimComplete hoáº·c Duration)
        bool attackDone = false;
        Action completeHandler = () => attackDone = true;
        OnAnimationComplete += completeHandler;

        // XÃ¡c Ä‘á»‹nh chÃ­nh xÃ¡c AnimationClip vÃ  thá»i lÆ°á»£ng thá»±c táº¿ cá»§a chiÃªu thá»©c
        AnimationClip skillClip = GetSkillAnimationClip(skillType);
        float clipDuration = skillClip != null ? skillClip.length : (customDuration > 0f ? customDuration : 1.2f);
        if (customDuration > 0f) clipDuration = customDuration;
        float expectedDuration = customDuration > 0f ? customDuration : clipDuration;

        // Cho 1 frame Ä‘á»ƒ Animator nháº­n bool vÃ  báº¯t Ä‘áº§u chuyá»ƒn sang State táº¥n cÃ´ng
        yield return null;

        // Fallback dá»± phÃ²ng: Náº¿u chÆ°a tÃ¬m Ä‘Æ°á»£c clip tá»« controller, Ä‘á»c runtime clips tá»« Animator
        if (skillClip == null && animator != null && animator.isActiveAndEnabled)
        {
            var clipInfos = animator.IsInTransition(0)
                ? animator.GetNextAnimatorClipInfo(0)
                : animator.GetCurrentAnimatorClipInfo(0);

            if (clipInfos != null && clipInfos.Length > 0 && clipInfos[0].clip != null)
            {
                clipDuration = Mathf.Max(clipDuration, clipInfos[0].clip.length);
                if (customDuration <= 0f) expectedDuration = clipDuration;
            }
        }

        // Timeout dá»± phÃ²ng an toÃ n:
        // Khi báº­t useAnimationEvents, timeout pháº£i cho phÃ©p clip cháº¡y háº¿t Ä‘á»™ dÃ i thá»±c táº¿ + Ä‘á»™ trá»… an toÃ n (0.8s)
        // Ä‘á»ƒ timeline cÃ³ Ä‘á»§ thá»i gian cháº¡m tá»›i event OnAnimComplete á»Ÿ frame cuá»‘i mÃ  khÃ´ng bá»‹ ngáº¯t sá»›m.
        float safetyBuffer = 0.8f;
        float maxTimeout = useAnimationEvents
            ? (safetyTimeoutSeconds > 0f ? Mathf.Max(clipDuration + safetyBuffer, safetyTimeoutSeconds) : (clipDuration + safetyBuffer))
            : expectedDuration;

        // Chuáº©n bá»‹ dá»¯ liá»‡u cÃ¡c pha lÆ°á»›t Ä‘Ã¢m xuyÃªn trong chiÃªu (In-Action Dash Phases)
        activeDashTrackers = (skillConfig != null && skillConfig.HasInActionDash)
            ? PrepareDashTrackers(skillConfig.dashPhases, target, skillClip, clipDuration)
            : null;

        float timer = 0f;
        currentSkillTimer = 0f;
        float ghostTrailTimer = 0f;

        while (!attackDone)
        {
            timer += Time.deltaTime;
            currentSkillTimer = timer;

            // Runtime fallback náº¿u ban Ä‘áº§u chÆ°a nháº­n diá»‡n Ä‘Æ°á»£c clip: liÃªn tá»¥c cáº­p nháº­t trong 0.5s Ä‘áº§u
            if (skillClip == null && animator != null && animator.isActiveAndEnabled && timer < 0.5f)
            {
                var activeClips = animator.GetCurrentAnimatorClipInfo(0);
                if (activeClips != null && activeClips.Length > 0 && activeClips[0].clip != null)
                {
                    float len = activeClips[0].clip.length;
                    if (len > clipDuration)
                    {
                        clipDuration = len;
                        if (!useAnimationEvents && customDuration <= 0f) expectedDuration = clipDuration;
                        if (useAnimationEvents)
                        {
                            maxTimeout = safetyTimeoutSeconds > 0f
                                ? Mathf.Max(clipDuration + safetyBuffer, safetyTimeoutSeconds)
                                : (clipDuration + safetyBuffer);
                        }
                    }
                }
            }

            // Cáº­p nháº­t dá»‹ch chuyá»ƒn theo cÃ¡c pha lÆ°á»›t Ä‘Ã¢m xuyÃªn trong chiÃªu
            if (activeDashTrackers != null)
            {
                UpdateActiveDashes(activeDashTrackers, timer, ref ghostTrailTimer, target);
            }

            if (!useAnimationEvents && timer >= expectedDuration) break;
            if (timer >= maxTimeout)
            {
                if (useAnimationEvents)
                {
                    Debug.LogWarning($"âš ï¸ [HeroCombatAnimationView] {name} ({skillType}): Clip cháº¡y xong sau {timer:F2}s (Ä‘á»™ dÃ i clip: {clipDuration:F2}s) nhÆ°ng chÆ°a nháº­n OnAnimComplete. Tá»± Ä‘á»™ng káº¿t thÃºc Ä‘Ã²n Ä‘Ã¡nh Ä‘á»ƒ nhÃ¢n váº­t lÆ°á»›t vá».");
                }
                break;
            }
            yield return null;
        }

        // Äáº£m báº£o hoÃ n táº¥t vá»‹ trÃ­ Ä‘Ã­ch cho má»i pha lÆ°á»›t chÆ°a káº¿t thÃºc
        if (activeDashTrackers != null)
        {
            foreach (var tracker in activeDashTrackers)
            {
                if (!tracker.IsFinished)
                {
                    transform.position = tracker.EndPos;
                    transform.rotation = tracker.EndRot;
                    tracker.IsFinished = true;
                }
            }
            activeDashTrackers = null;
        }

        OnAnimationComplete -= completeHandler;

        // Táº¯t animation attack Ä‘á»ƒ nhÃ¢n váº­t chuyá»ƒn vá» Idle
        ResetAttackBoolsOnly();

        // Chá» 1 frame Ä‘á»ƒ Animator nháº­n lá»‡nh táº¯t attack vÃ  hoÃ n táº¥t chuyá»ƒn vá» Idle
        yield return null;

        if (pauseAfterAttack > 0f)
        {
            yield return new WaitForSeconds(pauseAfterAttack);
        }

        // â”€â”€ BÆ¯á»šC 3: PHÃT MOVEDOWN & LÆ¯á»šT Vá»€ Láº I Vá»Š TRÃ BAN Äáº¦U ("CHá»– CÅ¨") â”€â”€â”€â”€â”€
        bool mustReturn = needsMove || Vector3.Distance(transform.position, originalPosition) > 0.15f;
        if (mustReturn)
        {
            SetMoveDown(true);

            // Cho 1 frame Ä‘á»ƒ Animator nháº­n bool MoveDown = true vÃ  báº¯t Ä‘áº§u transition
            yield return null;

            yield return MoveTowardsRoutine(originalPosition, moveSpeed, originalRotation);

            // Vá» Ä‘áº¿n nÆ¡i: Cá»‘ Ä‘á»‹nh vá»‹ trÃ­, gÃ³c quay ban Ä‘áº§u vÃ  Táº®T MoveDown Ä‘á»ƒ chuyá»ƒn vá» Idle
            transform.position = originalPosition;
            transform.rotation = originalRotation;
            SetMoveDown(false);

            // Cho 1 frame Ä‘á»ƒ Animator chuyá»ƒn tá»« MoveDown vá» Idle Ãªm Ã¡i
            yield return null;

            // Thu há»“i bÃ³ng tÃ n áº£nh
            OnAnimDismissShadow();
        }

        hasOriginalTransformSaved = false;
        ResetAllActionBools();
        IsActing = false;
        CurrentActionTarget = null;
        skillActionCoroutine = null;

        if (combatController != null)
        {
            combatController.FinalizeAttackDamage();
        }
    }

    private IEnumerator MoveTowardsRoutine(Vector3 destination, float speed, Quaternion? targetRotation = null)
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float distance = Vector3.Distance(startPos, destination);
        if (distance < 0.01f) yield break;

        float duration = Mathf.Max(minMoveDuration, distance / speed);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // SmoothStep cho chuyá»ƒn Ä‘á»™ng lÆ°á»›t Ãªm Ã¡i tá»± nhiÃªn (tÄƒng tá»‘c nháº¹ vÃ  giáº£m tá»‘c Ãªm khi tá»›i Ä‘Ã­ch)
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector3.Lerp(startPos, destination, smoothT);

            if (targetRotation.HasValue)
            {
                transform.rotation = Quaternion.Slerp(startRot, targetRotation.Value, smoothT);
            }

            yield return null;
        }

        transform.position = destination;
        if (targetRotation.HasValue)
        {
            transform.rotation = targetRotation.Value;
        }
    }

    /// <summary>
    /// TÃ­nh toÃ¡n vá»‹ trÃ­ xuáº¥t chiÃªu cá»§a nhÃ¢n váº­t dá»±a theo kiá»ƒu di chuyá»ƒn, má»¥c tiÃªu vÃ  cáº¥u hÃ¬nh chiÃªu thá»©c.
    /// Tá»± do Ä‘iá»u chá»‰nh khoáº£ng cÃ¡ch Ä‘á»©ng cÃ¡ch má»¥c tiÃªu sau MoveUp theo tá»«ng ká»¹ nÄƒng hoáº·c theo nhÃ¢n váº­t.
    /// </summary>
    public Vector3 CalculateTargetPosition(SkillMovementType movementType, HeroCombatController target, SkillConfigEntry skillConfig = null)
    {
        float effectiveMeleeOffset = (skillConfig != null && skillConfig.moveUpDistanceOffset > 0f) 
            ? skillConfig.moveUpDistanceOffset 
            : meleeOffset;

        float effectiveFormationOffset = (skillConfig != null && skillConfig.moveUpDistanceOffset > 0f) 
            ? skillConfig.moveUpDistanceOffset 
            : formationOffset;

        if (battlefieldLayout == null)
        {
            battlefieldLayout = GetComponentInParent<CombatBattlefieldLayout>() 
                ?? FindFirstObjectByType<CombatBattlefieldLayout>();
        }

        if (battlefieldLayout != null)
        {
            return battlefieldLayout.GetSkillAttackPosition(combatController, target, movementType, effectiveMeleeOffset, effectiveFormationOffset);
        }

        return CalculateFallbackAttackPosition(movementType, target, effectiveMeleeOffset, effectiveFormationOffset);
    }

    private Vector3 CalculateFallbackAttackPosition(SkillMovementType movementType, HeroCombatController target, float customMeleeOffset = -1f, float customFormationOffset = -1f)
    {
        if (movementType == SkillMovementType.StayInPlace || target == null)
        {
            return transform.position;
        }

        Vector3 forward = (target.transform.position - transform.position).normalized;
        forward.y = 0;
        if (forward == Vector3.zero) forward = transform.forward;

        float effectiveMelee = customMeleeOffset > 0f ? customMeleeOffset : meleeOffset;
        float effectiveFormation = customFormationOffset > 0f ? customFormationOffset : formationOffset;

        float offset = (movementType == SkillMovementType.InFrontOfEnemyFormation) ? effectiveFormation : effectiveMelee;
        Vector3 dest = target.transform.position - (forward * offset);
        dest.y = transform.position.y;
        return dest;
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // TÃ­nh ToÃ¡n & Äiá»u Phá»‘i LÆ°á»›t ÄÃ¢m XuyÃªn Trong ChiÃªu (In-Action Dash)
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// TÃ­nh toÃ¡n tá»a Ä‘á»™ Ä‘Ã­ch Ä‘áº¿n cá»§a má»™t pha lÆ°á»›t Ä‘Ã¢m xuyÃªn trong chiÃªu thá»©c.
    /// </summary>
    public Vector3 CalculateDashEndPosition(SkillDashPhase phase, HeroCombatController target)
    {
        if (phase == null) return transform.position;

        if (battlefieldLayout == null)
        {
            battlefieldLayout = GetComponentInParent<CombatBattlefieldLayout>() 
                ?? FindFirstObjectByType<CombatBattlefieldLayout>();
        }

        if (battlefieldLayout != null)
        {
            return battlefieldLayout.GetSkillDashEndPosition(combatController, target, phase);
        }

        return CalculateFallbackDashEndPosition(phase, target);
    }

    private Vector3 CalculateFallbackDashEndPosition(SkillDashPhase phase, HeroCombatController target)
    {
        Vector3 forward = transform.forward;
        if (target != null)
        {
            forward = (target.transform.position - transform.position).normalized;
            forward.y = 0;
            if (forward == Vector3.zero) forward = transform.forward;
        }

        switch (phase.trajectoryType)
        {
            case SkillDashTrajectoryType.PierceTarget:
            {
                if (target != null)
                {
                    Vector3 dest = target.transform.position + (forward * phase.passThroughOffset);
                    dest.y = transform.position.y;
                    return dest;
                }
                return transform.position + (forward * phase.passThroughOffset);
            }

            case SkillDashTrajectoryType.PierceColumn:
            {
                float colDistance = phase.passThroughOffset + 3.0f;
                Vector3 dest = (target != null ? target.transform.position : transform.position) + (forward * colDistance);
                dest.y = transform.position.y;
                return dest;
            }

            case SkillDashTrajectoryType.PierceRow:
            {
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                Vector3 dest = transform.position + (right * phase.passThroughOffset);
                dest.y = transform.position.y;
                return dest;
            }

            case SkillDashTrajectoryType.PierceFormation:
            {
                float formDistance = phase.passThroughOffset + 4.5f;
                Vector3 dest = (target != null ? target.transform.position : transform.position) + (forward * formDistance);
                dest.y = transform.position.y;
                return dest;
            }

            case SkillDashTrajectoryType.DashForwardDistance:
            {
                Vector3 dest = transform.position + (forward * phase.forwardDistance);
                dest.y = transform.position.y;
                return dest;
            }

            case SkillDashTrajectoryType.CustomOffset:
            {
                Vector3 dest = transform.position + phase.customOffset;
                dest.y = transform.position.y;
                return dest;
            }

            default:
                return transform.position;
        }
    }

    private List<SkillDashRuntimeTracker> PrepareDashTrackers(
        List<SkillDashPhase> phases, 
        HeroCombatController target, 
        AnimationClip clip, 
        float clipDuration)
    {
        if (phases == null || phases.Count == 0) return null;

        var trackers = new List<SkillDashRuntimeTracker>(phases.Count);
        Vector3 currentTrackPos = transform.position;

        for (int i = 0; i < phases.Count; i++)
        {
            var phase = phases[i];
            if (phase == null) continue;

            float fps = (clip != null && clip.frameRate > 0) 
                ? clip.frameRate 
                : (phase.frameRate > 0 ? phase.frameRate : 30f);

            float sTime = 0f;
            float eTime = 0.5f;

            switch (phase.timingMode)
            {
                case SkillDashTimingMode.FrameIndex:
                    sTime = phase.startFrame / fps;
                    eTime = phase.endFrame / fps;
                    break;
                case SkillDashTimingMode.NormalizedTime:
                    sTime = phase.startNormalized * clipDuration;
                    eTime = phase.endNormalized * clipDuration;
                    break;
                case SkillDashTimingMode.AnimationEvents:
                    sTime = -1f; // Chá» event OnAnimDashStart
                    eTime = -1f;
                    break;
            }

            if (eTime > 0f && eTime <= sTime)
            {
                eTime = sTime + 0.1f;
            }

            Vector3 endPos = CalculateDashEndPosition(phase, target);

            Quaternion startRot = transform.rotation;
            Quaternion endRot = startRot;

            if (phase.facingAfterDash == SkillDashFacing.TurnToFaceTarget && target != null)
            {
                Vector3 toTarget = (target.transform.position - endPos).normalized;
                toTarget.y = 0;
                if (toTarget != Vector3.zero)
                {
                    endRot = Quaternion.LookRotation(toTarget, Vector3.up);
                }
            }

            var tracker = new SkillDashRuntimeTracker
            {
                Phase = phase,
                StartPos = currentTrackPos,
                EndPos = endPos,
                StartTime = sTime,
                EndTime = eTime,
                IsStarted = false,
                IsFinished = false,
                StartRot = startRot,
                EndRot = endRot
            };

            trackers.Add(tracker);
            currentTrackPos = endPos;
        }

        return trackers;
    }

    private void UpdateActiveDashes(
        List<SkillDashRuntimeTracker> trackers, 
        float timer, 
        ref float ghostTrailTimer, 
        HeroCombatController target)
    {
        for (int i = 0; i < trackers.Count; i++)
        {
            var tracker = trackers[i];
            if (tracker.IsFinished) continue;

            // 1. Kiá»ƒm tra kÃ­ch hoáº¡t báº¯t Ä‘áº§u
            if (!tracker.IsStarted)
            {
                if (tracker.StartTime >= 0f && timer >= tracker.StartTime)
                {
                    tracker.IsStarted = true;
                    tracker.StartPos = transform.position;
                    OnAnimationDashStart?.Invoke(i);
                }
                else
                {
                    continue; // ChÆ°a tá»›i frame báº¯t Ä‘áº§u cá»§a pha nÃ y
                }
            }

            // 2. Ná»™i suy vá»‹ trÃ­ di chuyá»ƒn trong khoáº£ng Frame A -> Frame B
            float duration = tracker.EndTime - tracker.StartTime;
            if (duration > 0.0001f && timer < tracker.EndTime)
            {
                float progress = Mathf.Clamp01((timer - tracker.StartTime) / duration);
                float curveT = tracker.Phase.dashCurve != null 
                    ? tracker.Phase.dashCurve.Evaluate(progress) 
                    : Mathf.SmoothStep(0f, 1f, progress);

                transform.position = Vector3.Lerp(tracker.StartPos, tracker.EndPos, curveT);

                // Sinh chuá»—i bÃ³ng má» Ghost Trail (BakeMesh)
                if (tracker.Phase.enableGhostTrail)
                {
                    // ghostTrailTimer Ä‘Æ°á»£c dÃ¹ng lÃ m bá»™ Ä‘áº¿m frame, tuÃ¢n theo defaultAfterimageFrameInterval trÃªn Inspector
                    ghostTrailTimer += 1f;
                    if (ghostTrailTimer >= Mathf.Max(1, defaultAfterimageFrameInterval))
                    {
                        ghostTrailTimer = 0f;
                        Color dashGhostColor = (currentActiveAfterimageColor.a > 0.01f) 
                            ? currentActiveAfterimageColor 
                            : GetEffectiveAfterimageColor();
                        EmitGhostTrailSnapshot(defaultAfterimageFadeDuration, dashGhostColor);
                    }
                }
            }
            else if (timer >= tracker.EndTime)
            {
                // Äáº¿n Frame B: Cá»‘ Ä‘á»‹nh vá»‹ trÃ­ vÃ  xoay hÆ°á»›ng máº·t
                transform.position = tracker.EndPos;
                transform.rotation = tracker.EndRot;
                tracker.IsFinished = true;
                OnAnimationDashEnd?.Invoke(i);
            }
        }
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // Hiá»‡u á»¨ng Chuá»—i BÃ³ng Má» (Ghost Trail / Phantom Dash)
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Táº¡o 1 áº£nh chá»¥p tÃ n áº£nh (Ghost Trail snapshot) táº¡i tÆ° tháº¿ hiá»‡n táº¡i vÃ  lÃ m má» dáº§n.
    /// TuÃ¢n thá»§ quy chuáº©n ká»¹ thuáº­t .agents/rules/character_animation_and_vfx_system.md (Má»¥c 4.B & 4.C).
    /// </summary>
    public void EmitGhostTrailSnapshot(float fadeDuration = 0.3f, Color? customColor = null)
    {
        // Chá»‰ quÃ©t trong pháº¡m vi cá»§a CHÃNH NHÃ‚N Váº¬T NÃ€Y, khÃ´ng láº¥y lan sang nhÃ¢n váº­t khÃ¡c trÃªn sÃ n Ä‘áº¥u
        Transform charRoot = GetCharacterRootTransform();
        var renderers = charRoot != null ? charRoot.GetComponentsInChildren<SkinnedMeshRenderer>() : GetComponentsInChildren<SkinnedMeshRenderer>();
        if (renderers == null || renderers.Length == 0) return;

        // Æ¯u tiÃªn: customColor truyá»n vÃ o > currentActiveAfterimageColor Ä‘ang cháº¡y > GetEffectiveAfterimageColor()
        Color finalColor;
        if (customColor.HasValue && customColor.Value.a > 0.01f)
        {
            finalColor = customColor.Value;
        }
        else if (currentActiveAfterimageColor.a > 0.01f)
        {
            finalColor = currentActiveAfterimageColor;
        }
        else
        {
            finalColor = GetEffectiveAfterimageColor();
        }

        foreach (var smr in renderers)
        {
            if (smr == null || !smr.gameObject.activeInHierarchy || !smr.enabled) continue;

            Mesh snapshot = new Mesh();
            // Truyá»n useScale = true Ä‘á»ƒ BakeMesh KHÃ”NG nÆ°á»›ng tá»‰ lá»‡ Scale vÃ o Ä‘á»‰nh Mesh (chá»‘ng lá»—i nhÃ¢n Ä‘Ã´i Scale)
            smr.BakeMesh(snapshot, true);

            GameObject ghost = new GameObject("GhostTrailSnapshot");
            ghost.transform.position = smr.transform.position;
            ghost.transform.rotation = smr.transform.rotation;
            // Ãp dá»¥ng Ä‘Ãºng 1 láº§n tá»‰ lá»‡ thá»±c táº¿ cá»§a SkinnedMeshRenderer
            ghost.transform.localScale = smr.transform.lossyScale * afterimageScaleMultiplier;

            var mf = ghost.AddComponent<MeshFilter>();
            mf.sharedMesh = snapshot;

            var mr = ghost.AddComponent<MeshRenderer>();
            Material ghostMat = CreateGhostMaterial(finalColor);
            if (ghostMat != null)
            {
                mr.sharedMaterial = ghostMat;
            }

            StartCoroutine(FadeAndDestroyGhostRoutine(ghost, snapshot, ghostMat, fadeDuration, finalColor));
        }
    }

    /// <summary>
    /// XÃ¡c Ä‘á»‹nh gá»‘c GameObject cá»§a riÃªng nhÃ¢n váº­t nÃ y (Hero Root), ngÄƒn ngá»«a quÃ©t lan sang cÃ¡c nhÃ¢n váº­t khÃ¡c.
    /// </summary>
    private Transform GetCharacterRootTransform()
    {
        Transform curr = transform;
        Transform highestHeroRoot = transform;

        while (curr != null)
        {
            // Kiá»ƒm tra xem GameObject nÃ y cÃ³ pháº£i lÃ  thÃ nh pháº§n cá»§a chÃ­nh nhÃ¢n váº­t khÃ´ng
            bool isHeroNode = curr.GetComponent<HeroCombatController>() != null 
                           || curr.GetComponent<DraggableHero>() != null
                           || curr.GetComponent<HeroCombatAnimationView>() != null;

            if (isHeroNode)
            {
                highestHeroRoot = curr;
            }
            else
            {
                // Dá»«ng láº¡i ngay khi cháº¡m tá»›i container sÃ n Ä‘áº¥u / manager bÃªn ngoÃ i (Battlefield Layout, Grid, v.v.)
                break;
            }

            curr = curr.parent;
        }

        return highestHeroRoot;
    }

    private HeroCombatAnimationView GetRootAnimationView()
    {
        Transform root = GetCharacterRootTransform();
        if (root != null && root != this.transform)
        {
            return root.GetComponent<HeroCombatAnimationView>();
        }
        return null;
    }

    /// <summary>
    /// Láº¥y mÃ u dÆ° áº£nh hiá»‡u lá»±c. Náº¿u cÃ³ nhiá»u view trÃªn cÃ¹ng nhÃ¢n váº­t, Æ°u tiÃªn láº¥y mÃ u mÃ  ngÆ°á»i chÆ¡i Ä‘Ã£ tÃ¹y chá»‰nh (khÃ¡c mÃ u cyan máº·c Ä‘á»‹nh).
    /// </summary>
    public Color GetEffectiveAfterimageColor()
    {
        if (IsCustomizedColor(defaultAfterimageColor))
        {
            return defaultAfterimageColor;
        }

        Transform charRoot = GetCharacterRootTransform();
        if (charRoot != null)
        {
            var views = charRoot.GetComponentsInChildren<HeroCombatAnimationView>(true);
            foreach (var v in views)
            {
                if (v != null && IsCustomizedColor(v.defaultAfterimageColor))
                {
                    return v.defaultAfterimageColor;
                }
            }
        }

        return defaultAfterimageColor;
    }

    private static bool IsCustomizedColor(Color c)
    {
        Color defaultCyan = new Color(0f, 0.9f, 1f, 0.5f);
        return Mathf.Abs(c.r - defaultCyan.r) > 0.05f 
            || Mathf.Abs(c.g - defaultCyan.g) > 0.05f 
            || Mathf.Abs(c.b - defaultCyan.b) > 0.05f;
    }

    private Material CreateGhostMaterial(Color color)
    {
        if (customAfterimageMaterial != null)
        {
            var mat = new Material(customAfterimageMaterial);
            SetMaterialColor(mat, color);
            return mat;
        }

        Shader s = Shader.Find("Valkyria/FormationGhost")
                ?? Shader.Find("Universal Render Pipeline/Unlit") 
                ?? Shader.Find("Sprites/Default") 
                ?? Shader.Find("Unlit/Color");

        if (s != null)
        {
            var mat = new Material(s);
            if (s.name.Contains("Universal Render Pipeline/Unlit"))
            {
                mat.SetFloat("_Surface", 1); // 1 = Transparent
                mat.SetFloat("_Blend", 0);   // 0 = Alpha
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            SetMaterialColor(mat, color);
            return mat;
        }
        return null;
    }

    private static void SetMaterialColor(Material mat, Color color)
    {
        if (mat == null) return;

        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color"))
            {
                // Giá»¯ _Color lÃ  mÃ u tráº¯ng Ä‘á»ƒ trÃ¡nh nhÃ¢n Ä‘Ã´i (square) alpha vÃ  lÃ m sáº«m mÃ u
                mat.SetColor("_Color", Color.white);
            }
        }
        else if (mat.HasProperty("_Color"))
        {
            mat.SetColor("_Color", color);
        }

        if (mat.HasProperty("_RimColor"))
        {
            // Äá»“ng bá»™ cáº£ viá»n sÃ¡ng Rim Light theo cÃ¹ng tÃ´ng mÃ u
            mat.SetColor("_RimColor", new Color(color.r, color.g, color.b, Mathf.Clamp01(color.a * 1.5f)));
        }

        mat.color = color;
    }

    private static Color GetMaterialColor(Material mat, Color fallback)
    {
        if (mat == null) return fallback;
        if (mat.HasProperty("_BaseColor")) return mat.GetColor("_BaseColor");
        if (mat.HasProperty("_Color")) return mat.GetColor("_Color");
        return mat.color;
    }

    private IEnumerator FadeAndDestroyGhostRoutine(GameObject ghost, Mesh mesh, Material mat, float duration, Color initialColor)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (mat != null)
            {
                Color c = initialColor;
                c.a = Mathf.Lerp(initialColor.a, 0f, t);
                SetMaterialColor(mat, c);
            }
            yield return null;
        }

        if (ghost != null) Destroy(ghost);
        if (mesh != null) Destroy(mesh);
        if (mat != null) Destroy(mat);
    }

    /// <summary>
    /// Láº¥y AnimationClip chÃ­nh xÃ¡c tÆ°Æ¡ng á»©ng vá»›i ká»¹ nÄƒng/Ä‘Ã²n Ä‘Ã¡nh tá»« AnimatorController hoáº·c AnimatorOverrideController.
    /// GiÃºp láº¥y chuáº©n thá»i lÆ°á»£ng clip thá»±c táº¿ (vÃ­ dá»¥ Yuki Ultimate: 3.5s, Active: 2.0s), trÃ¡nh Ä‘á»c nháº§m
    /// clip Idle/MoveUp khi Animator Ä‘ang trong quÃ¡ trÃ¬nh chuyá»ƒn tráº¡ng thÃ¡i (Transition).
    /// </summary>
    public AnimationClip GetSkillAnimationClip(SkillType skillType)
    {
        string targetClipName = skillType switch
        {
            SkillType.ActiveSkill => activeSkillBool,       // "ActiveSkill"
            SkillType.Ultimate => ultimateSkillBool,         // "UltimateSkill"
            _ => normalAttackBool                           // "NormalAttack"
        };

        return GetAnimationClipByName(targetClipName);
    }

    /// <summary>
    /// TÃ¬m kiáº¿m vÃ  Ä‘á»c AnimationClip chuáº©n xÃ¡c theo tÃªn bool/trigger tá»« AnimatorOverrideController hoáº·c AnimatorController.
    /// DÃ¹ng cho Started, NormalAttack, ActiveSkill, UltimateSkill...
    /// </summary>
    public AnimationClip GetAnimationClipByName(string targetClipName)
    {
        if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(targetClipName)) return null;

        // 1. Kiá»ƒm tra náº¿u lÃ  AnimatorOverrideController (táº¥t cáº£ hero Ä‘á»u dÃ¹ng AOC káº¿ thá»«a DefaultCharacter)
        if (animator.runtimeAnimatorController is AnimatorOverrideController aoc)
        {
            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(aoc.overridesCount);
            aoc.GetOverrides(overrides);
            foreach (var pair in overrides)
            {
                if (pair.Key != null && pair.Key.name.Equals(targetClipName, StringComparison.OrdinalIgnoreCase))
                {
                    return pair.Value != null ? pair.Value : pair.Key;
                }
            }
        }

        // 2. Fallback duyá»‡t toÃ n bá»™ animationClips trong RuntimeAnimatorController
        var clips = animator.runtimeAnimatorController.animationClips;
        if (clips != null)
        {
            foreach (var clip in clips)
            {
                if (clip != null && clip.name.IndexOf(targetClipName, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return clip;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// PhÃ¢n giáº£i kiá»ƒu di chuyá»ƒn thá»±c táº¿ tá»« cáº¥u hÃ¬nh (há»— trá»£ tá»± Ä‘á»™ng theo TargetScope náº¿u Ä‘á»ƒ Auto).
    /// </summary>
    public static SkillMovementType ResolveMovementType(SkillMovementType configuredType, SkillConfigEntry skillConfig)
    {
        if (configuredType != SkillMovementType.AutoByTargetScope)
        {
            return configuredType;
        }

        if (skillConfig == null) return SkillMovementType.InFrontOfTarget;
        if (skillConfig.IsHealSkill) return SkillMovementType.StayInPlace;

        TargetScope scope = (skillConfig.hits != null && skillConfig.hits.Count > 0)
            ? skillConfig.hits[0].targetScope
            : TargetScope.SingleEnemy;

        return scope switch
        {
            TargetScope.Self => SkillMovementType.StayInPlace,
            TargetScope.SingleAlly => SkillMovementType.StayInPlace,
            TargetScope.LowestHpAlly => SkillMovementType.StayInPlace,
            TargetScope.AllAllies => SkillMovementType.StayInPlace,

            TargetScope.EnemyRow => SkillMovementType.InFrontOfEnemyRow,
            TargetScope.FrontRowEnemies => SkillMovementType.InFrontOfEnemyRow,
            TargetScope.MidRowEnemies => SkillMovementType.InFrontOfEnemyRow,
            TargetScope.BackRowEnemies => SkillMovementType.InFrontOfEnemyRow,

            TargetScope.EnemyColumn => SkillMovementType.InFrontOfEnemyColumn,

            TargetScope.AllEnemies => SkillMovementType.InFrontOfEnemyFormation,
            TargetScope.CrossEnemies => SkillMovementType.InFrontOfEnemyFormation,
            TargetScope.DiagonalEnemies => SkillMovementType.InFrontOfEnemyFormation,

            _ => SkillMovementType.InFrontOfTarget
        };
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // Äiá»u Khiá»ƒn Animation Bools & Triggers CÅ© (Backward Compatible)
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    public void PlayNormalAttack(float customDuration = -1f)
    {
        PlayNormalAttack(null, customDuration);
    }

    public void PlayNormalAttack(HeroCombatController target, float customDuration = -1f)
    {
        SkillConfigEntry config = combatController?.SkillService?.Config?.NormalAttack;
        StartSkillActionSequence(SkillType.NormalAttack, target, config, customDuration);
    }

    public void PlayActiveSkill(float customDuration = -1f)
    {
        PlayActiveSkill(null, customDuration);
    }

    public void PlayActiveSkill(HeroCombatController target, float customDuration = -1f)
    {
        SkillConfigEntry config = combatController?.SkillService?.Config?.ActiveSkill;
        StartSkillActionSequence(SkillType.ActiveSkill, target, config, customDuration);
    }

    public void PlayUltimateSkill(float customDuration = -1f)
    {
        PlayUltimateSkill(null, customDuration);
    }

    public void PlayUltimateSkill(HeroCombatController target, float customDuration = -1f)
    {
        SkillConfigEntry config = combatController?.SkillService?.Config?.UltimateSkill;
        StartSkillActionSequence(SkillType.Ultimate, target, config, customDuration);
    }

    public void TriggerTakeHit()
    {
        if (combatController != null && combatController.IsDead) return;

        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.ResetTrigger(takeHitHash);
            animator.SetTrigger(takeHitHash);
            animator.Play(takeHitHash, -1, 0f);
        }
    }

    public void TriggerParry()
    {
        if (combatController != null && combatController.IsDead) return;

        if (animator != null && animator.isActiveAndEnabled)
        {
            if (HasParameter(parryHash))
            {
                animator.ResetTrigger(parryHash);
                animator.SetTrigger(parryHash);
                if (animator.HasState(0, parryHash))
                {
                    animator.Play(parryHash, -1, 0f);
                }
            }
            else
            {
                TriggerTakeHit();
            }
        }
    }

    public void TriggerMiss()
    {
        if (combatController != null && combatController.IsDead) return;

        if (animator != null && animator.isActiveAndEnabled)
        {
            if (HasParameter(missHash))
            {
                animator.ResetTrigger(missHash);
                animator.SetTrigger(missHash);
                if (animator.HasState(0, missHash))
                {
                    animator.Play(missHash, -1, 0f);
                }
            }
        }
    }

    private void CacheAnimatorParameters()
    {
        existingParamHashes.Clear();
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (var p in animator.parameters)
        {
            existingParamHashes.Add(p.nameHash);
        }
    }

    private bool HasParameter(int hash)
    {
        if (existingParamHashes.Count == 0 && animator != null)
        {
            CacheAnimatorParameters();
        }
        return existingParamHashes.Contains(hash);
    }

    public void TriggerDie()
    {
        ResetAllActionBools();
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.ResetTrigger(takeHitHash);
            animator.ResetTrigger(dieHash);
            animator.SetTrigger(dieHash);
            animator.Play(dieHash, -1, 0f);
        }
    }

    public void SetMoveUp(bool isMoving)
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetBool(moveUpHash, isMoving);
        }
    }

    public void SetMoveDown(bool isMoving)
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetBool(moveDownHash, isMoving);
        }
    }

    public void SetStarted(bool started)
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetBool(startedHash, started);
        }
    }

    public void SetMoving(bool isMoving)
    {
        SetMoveUp(isMoving);
    }

    /// <summary>
    /// Chá»‰ táº¯t cÃ¡c bool táº¥n cÃ´ng (chuyá»ƒn vá» Idle), khÃ´ng táº¯t MoveUp/MoveDown.
    /// </summary>
    public void ResetAttackBoolsOnly()
    {
        StopAfterimage();
        StopDashAura();

        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetBool(normalAttackHash, false);
            animator.SetBool(activeSkillHash, false);
            animator.SetBool(ultimateSkillHash, false);
        }
    }

    /// <summary>
    /// Dá»«ng toÃ n bá»™ hÃ nh Ä‘á»™ng, tráº£ láº¡i tráº¡ng thÃ¡i Idle vÃ  tráº£ nhÃ¢n váº­t vá» vá»‹ trÃ­ cÅ© náº¿u Ä‘ang di chuyá»ƒn dá»Ÿ.
    /// </summary>
    public void ResetAllActionBools()
    {
        StopAfterimage();
        StopDashAura();
        IsActing = false;
        activeDashTrackers = null;
        currentSkillTimer = 0f;

        if (skillActionCoroutine != null)
        {
            StopCoroutine(skillActionCoroutine);
            skillActionCoroutine = null;
        }

        if (hasOriginalTransformSaved)
        {
            transform.position = originalPosition;
            transform.rotation = originalRotation;
            hasOriginalTransformSaved = false;
        }

        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetBool(normalAttackHash, false);
            animator.SetBool(activeSkillHash, false);
            animator.SetBool(ultimateSkillHash, false);
            animator.SetBool(startedHash, false);
            animator.SetBool(moveUpHash, false);
            animator.SetBool(moveDownHash, false);
        }
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // Quy Chuáº©n Animation Events (Timeline Callbacks)
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Frame báº¯t Ä‘áº§u tÃ­ch tá»¥ lá»±c - kÃ­ch hoáº¡t tá»¥ khÃ­/Ä‘iá»‡n trÃªn vÅ© khÃ­.
    /// </summary>
    public void OnAnimCharge(int hitIndex = 0)
    {
        OnAnimationCharge?.Invoke(hitIndex);
    }

    /// <summary>
    /// Frame báº¯t Ä‘áº§u lao Ä‘i - táº¡o bÃ³ng xanh giá»¯ chá»— táº¡i Ã´ cÅ© (Stationary Shadow Decoy).
    /// </summary>
    public void OnAnimLeaveShadow()
    {
        OnAnimationLeaveShadow?.Invoke();
    }

    /// <summary>
    /// Frame chÃ©m trÃºng/cháº¡m má»¥c tiÃªu - sinh VFX va cháº¡m, phÃ¡t SFX, trá»« HP.
    /// </summary>
    public void OnAnimHit(int hitIndex = 0)
    {
        OnAnimationHit?.Invoke(hitIndex);
    }

    /// <summary>
    /// [Animation Event] Frame phÃ¡t hiá»‡u á»©ng vÃ¹ng / Ã´ lÆ°á»›i (HÃ ng, Cá»™t, ChÃ©o, ToÃ n SÃ¢n).
    /// </summary>
    public void OnAnimSpawnAreaVfx(int hitIndex = 0)
    {
        OnAnimationAreaVfx?.Invoke(hitIndex);
        combatController?.SpawnAreaVfx(hitIndex);
    }

    public void OnAnimSpawnAreaVfx(GameObject customPrefab)
    {
        combatController?.SpawnAreaVfx(0, customPrefab);
    }

    public void OnAnimSpawnAreaVfx(string config)
    {
        if (int.TryParse(config, out int idx))
        {
            OnAnimSpawnAreaVfx(idx);
        }
        else
        {
            OnAnimSpawnAreaVfx(0);
        }
    }

    public void OnAnimSpawnAreaVfx()
    {
        OnAnimSpawnAreaVfx(0);
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // Hiá»‡u á»¨ng TrÃªn ChÃ­nh Báº£n ThÃ¢n (Self VFX Timeline Events)
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// [Animation Event] Tá»± Ä‘á»™ng phÃ¡t hiá»‡u á»©ng VFX trÃªn chÃ­nh báº£n thÃ¢n nhÃ¢n váº­t (Self VFX).
    /// <para>
    /// Nháº­n 2 tham sá»‘:
    /// - vfxPath: TÃªn prefab hoáº·c Ä‘Æ°á»ng dáº«n lÆ°u VFX (VD: "VFX_Ice_SpikeThrust_Cluster" hoáº·c "Prefabs/VFX/VFX_Ice_SpikeThrust_Cluster")
    /// - socket: Äiá»ƒm neo phÃ¡t VFX trÃªn nhÃ¢n váº­t (Root: chÃ¢n, Chest: ngá»±c/thÃ¢n, Weapon: vÅ© khÃ­/tay - máº·c Ä‘á»‹nh: Root)
    /// </para>
    /// </summary>
    public GameObject OnAnimSelfVfx(string vfxPath, EffectVfxSocket socket = EffectVfxSocket.Root)
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            return rootView.OnAnimSelfVfx(vfxPath, socket);
        }

        return SpawnSelfVfxInternal(vfxPath, null, socket, 2.5f);
    }

    /// <summary>
    /// [Animation Event] Nháº­n 1 chuá»—i string gá»™p cáº£ 2 tham sá»‘: "Ä‘Æ°á»ng dáº«n VFX, socket" 
    /// (VD: "VFX_Ice_SpikeThrust_Cluster, Root" hoáº·c "Prefabs/VFX/VFX_Ice_SpikeThrust_Cluster, Chest").
    /// </summary>
    public GameObject OnAnimSelfVfx(string config)
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            return rootView.OnAnimSelfVfx(config);
        }

        ParseSelfVfxConfig(config, out string vfxPath, out EffectVfxSocket socket, out float lifetime);
        return SpawnSelfVfxInternal(vfxPath, null, socket, lifetime);
    }

    /// <summary>
    /// [Animation Event] Nháº­n AnimationEvent Ä‘áº§y Ä‘á»§ tá»« timeline clip cá»§a Unity:
    /// - stringParameter: ÄÆ°á»ng dáº«n/tÃªn nÆ¡i lÆ°u VFX (VD: "VFX_Ice_SpikeThrust_Cluster")
    /// - intParameter: Socket index (0: Root, 1: Chest, 2: Weapon)
    /// - objectReferenceParameter: KÃ©o tháº£ trá»±c tiáº¿p Prefab vÃ o Ã´ Object
    /// - floatParameter: Thá»i gian tá»± há»§y (giÃ¢y)
    /// </summary>
    public GameObject OnAnimSelfVfx(AnimationEvent animEvent)
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            return rootView.OnAnimSelfVfx(animEvent);
        }

        if (animEvent == null) return OnAnimSelfVfx();

        string vfxPath = animEvent.stringParameter;
        GameObject overridePrefab = animEvent.objectReferenceParameter as GameObject;

        EffectVfxSocket socket = EffectVfxSocket.Root;
        if (animEvent.intParameter >= 0 && animEvent.intParameter <= 2)
        {
            socket = (EffectVfxSocket)animEvent.intParameter;
        }

        float lifetime = animEvent.floatParameter > 0f ? animEvent.floatParameter : 2.5f;

        if (!string.IsNullOrWhiteSpace(vfxPath) && (vfxPath.Contains(",") || vfxPath.Contains(";")))
        {
            ParseSelfVfxConfig(vfxPath, out string parsedPath, out EffectVfxSocket parsedSocket, out float parsedLife);
            vfxPath = parsedPath;
            socket = parsedSocket;
            if (parsedLife > 0f) lifetime = parsedLife;
        }

        return SpawnSelfVfxInternal(vfxPath, overridePrefab, socket, lifetime);
    }

    /// <summary>
    /// [Animation Event] KÃ©o tháº£ trá»±c tiáº¿p Prefab vÃ o Ã´ Object trong Animation Event cá»§a Unity.
    /// </summary>
    public GameObject OnAnimSelfVfx(GameObject vfxPrefab)
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            return rootView.OnAnimSelfVfx(vfxPrefab);
        }

        return SpawnSelfVfxInternal(null, vfxPrefab, EffectVfxSocket.Root, 2.5f);
    }

    public GameObject OnAnimSelfVfx()
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            return rootView.OnAnimSelfVfx();
        }

        return SpawnSelfVfxInternal(null, null, EffectVfxSocket.Root, 2.5f);
    }



    private GameObject SpawnSelfVfxInternal(string vfxPath, GameObject overridePrefab, EffectVfxSocket socket, float lifetime)
    {
        GameObject prefab = overridePrefab;

        if (prefab == null && !string.IsNullOrWhiteSpace(vfxPath))
        {
            prefab = ResolveSelfVfxPrefab(vfxPath);
        }

        if (prefab == null)
        {
            Debug.LogWarning($"âš ï¸ [HeroCombatAnimationView] KhÃ´ng tÃ¬m tháº¥y VFX Prefab: '{vfxPath}' trÃªn {name}!");
            return null;
        }

        Transform charRoot = GetCharacterRootTransform() ?? transform;
        CharacterSockets charSockets = charRoot.GetComponent<CharacterSockets>() 
                                    ?? charRoot.GetComponentInChildren<CharacterSockets>();

        Vector3 spawnPos = charRoot.position;
        Transform parent = charRoot;

        switch (socket)
        {
            case EffectVfxSocket.Root:
                spawnPos = charSockets != null ? charSockets.RootPosition : charRoot.position;
                parent = charRoot;
                break;

            case EffectVfxSocket.Chest:
                spawnPos = charSockets != null ? charSockets.ChestPosition : (charRoot.position + Vector3.up * 1.0f);
                parent = (charSockets != null && charSockets.ChestSocket != null) ? charSockets.ChestSocket : charRoot;
                break;

            case EffectVfxSocket.Weapon:
                spawnPos = charSockets != null ? charSockets.WeaponPosition : charRoot.position;
                parent = (charSockets != null && charSockets.WeaponSocket != null) ? charSockets.WeaponSocket : charRoot;
                break;
        }

        Quaternion spawnRot = (parent != null ? parent.rotation : charRoot.rotation) * prefab.transform.rotation;
        GameObject instance = Instantiate(prefab, spawnPos, spawnRot, parent);

        if (lifetime > 0f)
        {
            Destroy(instance, lifetime);
        }

        Debug.Log($"âœ¨ [HeroCombatAnimationView] OnAnimSelfVfx Ä‘Ã£ phÃ¡t '{prefab.name}' táº¡i Socket [{socket}] trÃªn {name} (tá»± há»§y sau {lifetime:F1}s)");
        return instance;
    }

    private static GameObject ResolveSelfVfxPrefab(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        path = path.Trim();

        int resIdx = path.IndexOf("Resources/", StringComparison.OrdinalIgnoreCase);
        if (resIdx >= 0) path = path.Substring(resIdx + "Resources/".Length);
        if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) path = path.Substring(0, path.Length - ".prefab".Length);

        // 1. TÃ¬m trong Resources
        GameObject loaded = Resources.Load<GameObject>(path)
                         ?? Resources.Load<GameObject>("VFX/" + path)
                         ?? Resources.Load<GameObject>("Prefabs/VFX/" + path);

#if UNITY_EDITOR
        // 2. TÃ¬m trong AssetDatabase náº¿u Ä‘ang cháº¡y trong Unity Editor
        if (loaded == null)
        {
            string fileName = System.IO.Path.GetFileNameWithoutExtension(path);
            string[] guids = UnityEditor.AssetDatabase.FindAssets($"{fileName} t:Prefab");
            if (guids != null && guids.Length > 0)
            {
                string assetPath = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            }
        }
#endif

        return loaded;
    }

    private void ParseSelfVfxConfig(string config, out string vfxPath, out EffectVfxSocket socket, out float lifetime)
    {
        vfxPath = string.Empty;
        socket = EffectVfxSocket.Root;
        lifetime = 2.5f;

        if (string.IsNullOrWhiteSpace(config)) return;

        config = config.Trim();
        char[] seps = config.Contains(";") ? new char[] { ';' } : new char[] { ',', '|' };
        string[] parts = config.Split(seps, StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length > 0)
        {
            vfxPath = parts[0].Trim();
        }

        if (parts.Length > 1)
        {
            string sockStr = parts[1].Trim().ToLowerInvariant();
            if (sockStr.Contains("chest") || sockStr == "1") socket = EffectVfxSocket.Chest;
            else if (sockStr.Contains("weapon") || sockStr.Contains("hand") || sockStr == "2") socket = EffectVfxSocket.Weapon;
            else socket = EffectVfxSocket.Root;
        }

        if (parts.Length > 2)
        {
            if (TryParseFloat(parts[2], out float life) && life > 0f)
            {
                lifetime = life;
            }
        }
    }

    /// <summary>
    /// Frame lÆ°á»›t vá» láº¡i Ã´ cÅ© - thu há»“i vÃ  lÃ m tan biáº¿n bÃ³ng cÅ©.
    /// </summary>
    public void OnAnimDismissShadow()
    {
        OnAnimationDismissShadow?.Invoke();
    }

    /// <summary>
    /// Frame báº¯t Ä‘áº§u lÆ°á»›t Ä‘Ã¢m xuyÃªn trÃªn Timeline (Animation Event OnAnimDashStart).
    /// </summary>
    public void OnAnimDashStart(int phaseIndex = 0)
    {
        OnAnimationDashStart?.Invoke(phaseIndex);
        if (activeDashTrackers != null && phaseIndex >= 0 && phaseIndex < activeDashTrackers.Count)
        {
            var tracker = activeDashTrackers[phaseIndex];
            if (!tracker.IsStarted && !tracker.IsFinished)
            {
                tracker.IsStarted = true;
                tracker.StartPos = transform.position;
                if (tracker.StartTime < 0f)
                {
                    tracker.StartTime = currentSkillTimer;
                    if (tracker.EndTime < 0f) tracker.EndTime = currentSkillTimer + 0.35f;
                }
            }
        }
    }

    /// <summary>
    /// Frame káº¿t thÃºc lÆ°á»›t Ä‘Ã¢m xuyÃªn trÃªn Timeline (Animation Event OnAnimDashEnd).
    /// </summary>
    public void OnAnimDashEnd(int phaseIndex = 0)
    {
        OnAnimationDashEnd?.Invoke(phaseIndex);
        if (activeDashTrackers != null && phaseIndex >= 0 && phaseIndex < activeDashTrackers.Count)
        {
            var tracker = activeDashTrackers[phaseIndex];
            if (!tracker.IsFinished)
            {
                tracker.EndTime = currentSkillTimer;
                transform.position = tracker.EndPos;
                transform.rotation = tracker.EndRot;
                tracker.IsFinished = true;
            }
        }
    }

    /// <summary>
    /// Frame káº¿t thÃºc clip trÃªn Timeline (Animation Event) - tá»± Ä‘á»™ng táº¯t bool vÃ  bÃ¡o káº¿t thÃºc Ä‘Ã²n Ä‘Ã¡nh.
    /// </summary>
    public void OnAnimComplete()
    {
        Debug.Log($"<color=#00FFAA>ðŸŽ¬ [HeroCombatAnimationView] Nháº­n sá»± kiá»‡n OnAnimComplete trÃªn timeline cá»§a {name}! ÄÃ£ táº¯t bool Ä‘Ã²n Ä‘Ã¡nh.</color>");
        StopAfterimage();
        StopDashAura();
        ResetAttackBoolsOnly();
        OnAnimationComplete?.Invoke();

        // Náº¿u khÃ´ng cÃ³ coroutine chuá»—i di chuyá»ƒn Ä‘iá»u phá»‘i thÃ¬ táº¯t IsActing
        if (skillActionCoroutine == null)
        {
            ResetAllActionBools();
        }
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // Hiá»‡u á»¨ng Rung MÃ n HÃ¬nh (Screen Shake)
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Rung mÃ n hÃ¬nh vá»›i cáº¥u hÃ¬nh chuá»—i: "duration, intensity" (VD: "0.15, 0.2") hoáº·c "intensity" (VD: "0.25").
    /// Náº¿u Ä‘á»ƒ trá»‘ng, dÃ¹ng thÃ´ng sá»‘ máº·c Ä‘á»‹nh tá»« Inspector.
    /// </summary>
    public void OnAnimScreenShake(string config)
    {
        ParseShakeParams(config, out float duration, out float intensity);
        TriggerScreenShake(duration, intensity);
    }

    /// <summary>
    /// Rung mÃ n hÃ¬nh vá»›i lá»±c rung tÃ¹y chá»‰nh (nháº­p vÃ o Ã´ Float trong Animation Event cá»§a Unity).
    /// </summary>
    public void OnAnimScreenShake(float intensity)
    {
        float finalIntensity = intensity > 0f ? intensity : defaultShakeIntensity;
        TriggerScreenShake(defaultShakeDuration, finalIntensity);
    }

    /// <summary>
    /// Rung mÃ n hÃ¬nh theo cáº¥u hÃ¬nh máº·c Ä‘á»‹nh Ä‘Ã£ cÃ i Ä‘áº·t trÃªn Inspector.
    /// </summary>
    public void OnAnimScreenShake()
    {
        TriggerScreenShake(defaultShakeDuration, defaultShakeIntensity);
    }

    // Alias ngáº¯n gá»n: OnAnimShake
    public void OnAnimShake(string config) => OnAnimScreenShake(config);
    public void OnAnimShake(float intensity) => OnAnimScreenShake(intensity);
    public void OnAnimShake() => OnAnimScreenShake();

    /// <summary>
    /// KÃ­ch hoáº¡t rung Camera (Screen Shake) mÆ°á»£t mÃ , sá»­ dá»¥ng unscaledDeltaTime Ä‘á»ƒ Ä‘á»™c láº­p vá»›i Hit Stop.
    /// Tá»± Ä‘á»™ng giá»¯ vá»‹ trÃ­ gá»‘c khÃ´ng bá»‹ trÃ´i lá»‡ch dÃ¹ nhiá»u Ä‘Ã²n Ä‘Ã¡nh rung chá»“ng lÃªn nhau.
    /// </summary>
    public void TriggerScreenShake(float duration, float intensity)
    {
        if (duration <= 0f) duration = defaultShakeDuration;
        if (intensity <= 0f) intensity = defaultShakeIntensity;

        OnAnimationScreenShakeRequested?.Invoke(duration, intensity);

        Camera mainCam = Camera.main;
        if (mainCam == null) return;

        if (activeShakeCoroutine != null)
        {
            StopCoroutine(activeShakeCoroutine);
        }
        activeShakeCoroutine = StartCoroutine(ScreenShakeRoutine(mainCam.transform, duration, intensity));
    }

    private IEnumerator ScreenShakeRoutine(Transform camTransform, float duration, float intensity)
    {
        if (!s_isCameraShaking)
        {
            s_originalCameraPos = camTransform.localPosition;
            s_isCameraShaking = true;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            float damper = 1f - Mathf.Clamp01(elapsed / duration);
            float x = UnityEngine.Random.Range(-1f, 1f) * (intensity * damper);
            float y = UnityEngine.Random.Range(-1f, 1f) * (intensity * damper);

            camTransform.localPosition = s_originalCameraPos + new Vector3(x, y, 0f);

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        camTransform.localPosition = s_originalCameraPos;
        s_isCameraShaking = false;
        activeShakeCoroutine = null;
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // Hiá»‡u á»¨ng Dá»«ng MÃ n HÃ¬nh (Hit Stop / Frame Freeze)
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Dá»«ng toÃ n bá»™ mÃ n hÃ¬nh (Hit Stop) vá»›i thá»i gian (giÃ¢y) nháº­p vÃ o Ã´ Float trong Animation Event (VD: 0.08).
    /// </summary>
    public void OnAnimHitStop(float duration)
    {
        float finalDuration = duration > 0f ? duration : defaultHitStopDuration;
        TriggerHitStop(finalDuration);
    }

    /// <summary>
    /// Dá»«ng toÃ n bá»™ mÃ n hÃ¬nh (Hit Stop) vá»›i thá»i gian (giÃ¢y) nháº­p dáº¡ng chuá»—i (VD: "0.08").
    /// </summary>
    public void OnAnimHitStop(string config)
    {
        ParseHitStopParams(config, out float duration);
        TriggerHitStop(duration);
    }

    /// <summary>
    /// Dá»«ng toÃ n bá»™ mÃ n hÃ¬nh (Hit Stop) theo thá»i gian máº·c Ä‘á»‹nh trÃªn Inspector.
    /// </summary>
    public void OnAnimHitStop()
    {
        TriggerHitStop(defaultHitStopDuration);
    }

    // Alias ngáº¯n gá»n: OnAnimFreezeScreen & OnAnimFreeze
    public void OnAnimFreezeScreen(float duration) => OnAnimHitStop(duration);
    public void OnAnimFreezeScreen(string config) => OnAnimHitStop(config);
    public void OnAnimFreezeScreen() => OnAnimHitStop();

    public void OnAnimFreeze(float duration) => OnAnimHitStop(duration);
    public void OnAnimFreeze(string config) => OnAnimHitStop(config);
    public void OnAnimFreeze() => OnAnimHitStop();

    /// <summary>
    /// KÃ­ch hoáº¡t táº¡m dá»«ng game (Time.timeScale = 0) táº¡o cáº£m giÃ¡c va cháº¡m náº£y lá»­a (Hit Stop / Frame Freeze).
    /// Tá»± Ä‘á»™ng xáº¿p chá»“ng thá»i gian an toÃ n náº¿u nhiá»u Ä‘Ã²n Ä‘Ã¡nh liÃªn tiáº¿p cÃ¹ng dá»«ng mÃ n hÃ¬nh.
    /// </summary>
    public void TriggerHitStop(float duration)
    {
        if (duration <= 0f) duration = defaultHitStopDuration;

        OnAnimationHitStopRequested?.Invoke(duration);

        float targetEndTime = Time.realtimeSinceStartup + duration;
        if (targetEndTime > s_hitStopEndTime)
        {
            s_hitStopEndTime = targetEndTime;
        }

        if (activeHitStopCoroutine != null)
        {
            StopCoroutine(activeHitStopCoroutine);
        }
        activeHitStopCoroutine = StartCoroutine(HitStopRoutine());
    }

    private IEnumerator HitStopRoutine()
    {
        Time.timeScale = 0f;

        while (Time.realtimeSinceStartup < s_hitStopEndTime)
        {
            yield return null;
        }

        Time.timeScale = SpeedUpController.ResumeTimeScale;
        s_hitStopEndTime = 0f;
        activeHitStopCoroutine = null;
    }

    private void ParseShakeParams(string config, out float duration, out float intensity)
    {
        duration = defaultShakeDuration;
        intensity = defaultShakeIntensity;

        if (string.IsNullOrWhiteSpace(config)) return;

        config = config.Trim();
        char[] separators = config.Contains(";") ? new char[] { ';' } : new char[] { ',', '|', ' ' };
        string[] parts = config.Split(separators, StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length >= 2)
        {
            if (TryParseFloat(parts[0], out float d)) duration = Mathf.Max(0.01f, d);
            if (TryParseFloat(parts[1], out float i)) intensity = Mathf.Max(0.01f, i);
        }
        else if (parts.Length == 1)
        {
            if (TryParseFloat(parts[0], out float val))
            {
                intensity = Mathf.Max(0.01f, val);
            }
        }
    }

    private void ParseHitStopParams(string config, out float duration)
    {
        duration = defaultHitStopDuration;
        if (string.IsNullOrWhiteSpace(config)) return;

        config = config.Trim();
        char[] separators = config.Contains(";") ? new char[] { ';' } : new char[] { ',', '|', ' ' };
        string[] parts = config.Split(separators, StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length > 0 && TryParseFloat(parts[0], out float d))
        {
            duration = Mathf.Max(0.01f, d);
        }
    }

    private static bool TryParseFloat(string s, out float result)
    {
        result = 0f;
        if (string.IsNullOrWhiteSpace(s)) return false;
        s = s.Trim().TrimEnd('f', 'F').Replace(',', '.');
        return float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out result);
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // Hiá»‡u á»¨ng DÆ° áº¢nh TrÃªn Timeline (Afterimage / Ghost Trail Events)
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Báº¯t Ä‘áº§u táº¡o dÆ° áº£nh vá»›i chu ká»³ cÃ¡ch frame (nháº­p vÃ o Ã´ Int cá»§a Animation Event, vÃ­ dá»¥: 2 = cá»© 2 frame sinh 1 áº£nh).
    /// </summary>
    public void OnAnimAfterimageStart(int frameInterval)
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            rootView.OnAnimAfterimageStart(frameInterval);
            return;
        }

        int interval = frameInterval > 0 ? frameInterval : defaultAfterimageFrameInterval;
        StartAfterimage(interval, defaultAfterimageFadeDuration, GetEffectiveAfterimageColor());
    }

    /// <summary>
    /// Báº¯t Ä‘áº§u táº¡o dÆ° áº£nh dáº¡ng chuá»—i: "frameInterval, fadeDuration, hexColor" (VD: "2, 0.3, #00E5FF").
    /// </summary>
    public void OnAnimAfterimageStart(string config)
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            rootView.OnAnimAfterimageStart(config);
            return;
        }

        ParseAfterimageParams(config, out int interval, out float duration, out Color color);
        StartAfterimage(interval, duration, color);
    }

    /// <summary>
    /// Báº¯t Ä‘áº§u táº¡o dÆ° áº£nh theo cáº¥u hÃ¬nh máº·c Ä‘á»‹nh trÃªn Inspector.
    /// </summary>
    public void OnAnimAfterimageStart()
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            rootView.OnAnimAfterimageStart();
            return;
        }

        StartAfterimage(defaultAfterimageFrameInterval, defaultAfterimageFadeDuration, GetEffectiveAfterimageColor());
    }

    /// <summary>
    /// Dá»«ng táº¡o dÆ° áº£nh (káº¿t thÃºc chuá»—i dÆ° áº£nh cá»§a hÃ nh Ä‘á»™ng).
    /// </summary>
    public void OnAnimAfterimageEnd()
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            rootView.OnAnimAfterimageEnd();
            return;
        }

        StopAfterimage();
        OnAnimationAfterimageEnd?.Invoke();
    }

    /// <summary>
    /// Báº¯t Ä‘áº§u chuá»—i sinh dÆ° áº£nh liÃªn tá»¥c theo chu ká»³ sá»‘ frame.
    /// </summary>
    public void StartAfterimage(int frameInterval, float fadeDuration, Color ghostColor)
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            rootView.StartAfterimage(frameInterval, fadeDuration, ghostColor);
            return;
        }

        if (frameInterval <= 0) frameInterval = defaultAfterimageFrameInterval;
        if (fadeDuration <= 0f) fadeDuration = defaultAfterimageFadeDuration;
        if (ghostColor.a <= 0.01f || !IsCustomizedColor(ghostColor))
        {
            ghostColor = GetEffectiveAfterimageColor();
        }

        // Dá»«ng coroutine cÅ© trÆ°á»›c khi gÃ¡n mÃ u má»›i
        StopAfterimage();

        // KhÃ³a mÃ u Ä‘ang kÃ­ch hoáº¡t Ä‘á»ƒ táº¥t cáº£ cÃ¡c frame snapshot sau Ä‘á»u giá»¯ vá»¯ng 100% mÃ u nÃ y
        currentActiveAfterimageColor = ghostColor;

        OnAnimationAfterimageStart?.Invoke(frameInterval, fadeDuration, ghostColor);
        activeAfterimageCoroutine = StartCoroutine(AfterimageRoutine(frameInterval, fadeDuration, ghostColor));
    }

    /// <summary>
    /// Dá»«ng viá»‡c sinh dÆ° áº£nh.
    /// </summary>
    public void StopAfterimage()
    {
        if (activeAfterimageCoroutine != null)
        {
            StopCoroutine(activeAfterimageCoroutine);
            activeAfterimageCoroutine = null;
        }
        currentActiveAfterimageColor = GetEffectiveAfterimageColor();
    }

    private IEnumerator AfterimageRoutine(int frameInterval, float fadeDuration, Color ghostColor)
    {
        int frameCounter = 0;

        // Sinh ngay 1 snapshot á»Ÿ frame báº¯t Ä‘áº§u
        EmitGhostTrailSnapshot(fadeDuration, ghostColor);

        while (true)
        {
            yield return null;

            // Chá»‰ Ä‘áº¿m frame vÃ  sinh dÆ° áº£nh khi game Ä‘ang cháº¡y (Time.timeScale > 0)
            if (Time.timeScale > 0f)
            {
                frameCounter++;
                if (frameCounter >= frameInterval)
                {
                    frameCounter = 0;
                    EmitGhostTrailSnapshot(fadeDuration, ghostColor);
                }
            }
        }
    }

    private void ParseAfterimageParams(string config, out int frameInterval, out float fadeDuration, out Color color)
    {
        frameInterval = defaultAfterimageFrameInterval;
        fadeDuration = defaultAfterimageFadeDuration;
        color = defaultAfterimageColor;

        if (string.IsNullOrWhiteSpace(config)) return;

        config = config.Trim();
        char[] separators = config.Contains(";") ? new char[] { ';' } : new char[] { ',', '|', ' ' };
        string[] parts = config.Split(separators, StringSplitOptions.RemoveEmptyEntries);

        bool frameSet = false;
        bool durationSet = false;
        bool colorSet = false;

        foreach (var rawPart in parts)
        {
            string part = rawPart.Trim();
            if (string.IsNullOrEmpty(part)) continue;

            // 1. Nháº­n diá»‡n mÃ£ mÃ u (Hex #FF0055, FF0055, hoáº·c tÃªn mÃ u nhÆ° red, yellow, purple...)
            if (!colorSet && TryParseColor(part, out Color parsedColor))
            {
                color = parsedColor;
                if (color.a >= 0.99f) color.a = defaultAfterimageColor.a;
                colorSet = true;
                continue;
            }

            // 2. Nháº­n diá»‡n sá»‘ (sá»‘ nguyÃªn lÃ  frameInterval, sá»‘ láº» lÃ  fadeDuration)
            if (TryParseFloat(part, out float num))
            {
                if (!frameSet && num >= 1f && Mathf.Approximately(num, Mathf.Round(num)))
                {
                    frameInterval = Mathf.Max(1, Mathf.RoundToInt(num));
                    frameSet = true;
                }
                else if (!durationSet)
                {
                    fadeDuration = Mathf.Max(0.05f, num);
                    durationSet = true;
                }
            }
        }
    }

    private static bool TryParseColor(string str, out Color color)
    {
        color = Color.white;
        if (string.IsNullOrWhiteSpace(str)) return false;

        str = str.Trim();
        if (ColorUtility.TryParseHtmlString(str, out color)) return true;
        if (!str.StartsWith("#") && ColorUtility.TryParseHtmlString("#" + str, out color)) return true;

        switch (str.ToLowerInvariant())
        {
            case "red": color = Color.red; return true;
            case "green": color = Color.green; return true;
            case "blue": color = Color.blue; return true;
            case "yellow": color = Color.yellow; return true;
            case "cyan": color = Color.cyan; return true;
            case "magenta": case "pink": color = Color.magenta; return true;
            case "orange": color = new Color(1f, 0.5f, 0f, 1f); return true;
            case "purple": color = new Color(0.6f, 0f, 1f, 1f); return true;
            case "white": color = Color.white; return true;
            case "black": color = Color.black; return true;
            case "gold": color = new Color(1f, 0.84f, 0f, 1f); return true;
        }

        return false;
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // Hiá»‡u á»¨ng Luá»“ng KhÃ­ Lao Tá»›i TrÃªn Timeline (Dash Wind Aura Events)
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// [Animation Event] Báº­t luá»“ng khÃ­ bao quanh hero theo cáº¥u hÃ¬nh máº·c Ä‘á»‹nh trÃªn Inspector.
    /// </summary>
    public void OnAnimDashAuraStart()
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            rootView.OnAnimDashAuraStart();
            return;
        }

        StartDashAura(dashAuraScaleMultiplier, defaultDashAuraColor);
    }

    /// <summary>
    /// [Animation Event] Báº­t luá»“ng khÃ­ vá»›i há»‡ sá»‘ scale tÃ¹y chá»‰nh (nháº­p vÃ o Ã´ Float cá»§a Animation Event).
    /// </summary>
    public void OnAnimDashAuraStart(float scaleMultiplier)
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            rootView.OnAnimDashAuraStart(scaleMultiplier);
            return;
        }

        float effectiveScale = scaleMultiplier > 0.05f ? scaleMultiplier : dashAuraScaleMultiplier;
        StartDashAura(effectiveScale, defaultDashAuraColor);
    }

    /// <summary>
    /// [Animation Event] Báº­t luá»“ng khÃ­ báº±ng chuá»—i config: "scale, color" (VD: "1.5, #FFA500" hoáº·c "1.2, cyan").
    /// </summary>
    public void OnAnimDashAuraStart(string config)
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            rootView.OnAnimDashAuraStart(config);
            return;
        }

        ParseDashAuraParams(config, out float scale, out Color color);
        StartDashAura(scale, color);
    }

    /// <summary>
    /// [Animation Event] Táº¯t luá»“ng khÃ­ bao quanh hero.
    /// </summary>
    public void OnAnimDashAuraEnd()
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            rootView.OnAnimDashAuraEnd();
            return;
        }

        StopDashAura();
        OnAnimationDashAuraEnd?.Invoke();
    }

    // CÃ¡c Alias tÆ°Æ¡ng Ä‘Æ°Æ¡ng Ä‘á»ƒ Animator khÃ´ng bao giá» gÃµ nháº§m tÃªn
    public void OnAnimWindAuraStart() => OnAnimDashAuraStart();
    public void OnAnimWindAuraStart(float scale) => OnAnimDashAuraStart(scale);
    public void OnAnimWindAuraStart(string config) => OnAnimDashAuraStart(config);
    public void OnAnimWindAuraEnd() => OnAnimDashAuraEnd();

    public void OnAnimWindConeStart() => OnAnimDashAuraStart();
    public void OnAnimWindConeStart(float scale) => OnAnimDashAuraStart(scale);
    public void OnAnimWindConeStart(string config) => OnAnimDashAuraStart(config);
    public void OnAnimWindConeEnd() => OnAnimDashAuraEnd();

    public void OnAnimRushAuraStart() => OnAnimDashAuraStart();
    public void OnAnimRushAuraStart(float scale) => OnAnimDashAuraStart(scale);
    public void OnAnimRushAuraStart(string config) => OnAnimDashAuraStart(config);
    public void OnAnimRushAuraEnd() => OnAnimDashAuraEnd();

    /// <summary>
    /// Báº­t luá»“ng khÃ­ bao quanh nhÃ¢n váº­t.
    /// </summary>
    public void StartDashAura(float scaleMultiplier, Color auraColor)
    {
        var rootView = GetRootAnimationView();
        if (rootView != null && rootView != this)
        {
            rootView.StartDashAura(scaleMultiplier, auraColor);
            return;
        }

        StopDashAura();

        GameObject prefab = defaultDashAuraPrefab;
        if (prefab == null)
        {
            prefab = Resources.Load<GameObject>("VFX/VFX_Dash_Tunnel_Default")
                  ?? Resources.Load<GameObject>("VFX/VFX_UniversalThrust_Pierce");
        }

        if (prefab == null)
        {
            Debug.LogWarning($"âš ï¸ [DashAura] ChÆ°a gÃ¡n defaultDashAuraPrefab trÃªn {name} vÃ  khÃ´ng tÃ¬m tháº¥y VFX máº·c Ä‘á»‹nh trong Resources/VFX.");
            return;
        }

        Transform charRoot = GetCharacterRootTransform() ?? transform;
        CharacterSockets charSockets = charRoot.GetComponent<CharacterSockets>() 
                                    ?? charRoot.GetComponentInChildren<CharacterSockets>();

        Vector3 spawnPos;
        if (dashAuraSocket == EffectVfxSocket.Chest)
        {
            spawnPos = charSockets != null ? charSockets.ChestPosition : (charRoot.position + Vector3.up * 1.0f);
        }
        else if (dashAuraSocket == EffectVfxSocket.Weapon)
        {
            spawnPos = charSockets != null ? charSockets.WeaponPosition : charRoot.position;
        }
        else
        {
            spawnPos = charSockets != null ? charSockets.RootPosition : charRoot.position;
        }

        spawnPos += charRoot.TransformDirection(dashAuraOffset);
        Quaternion spawnRot = charRoot.rotation * prefab.transform.rotation;

        // Báº®T BUá»˜C gÃ¡n parent vÃ o charRoot (Transform nhÃ¢n váº­t), KHÃ”NG gÃ¡n vÃ o xÆ°Æ¡ng FBX
        activeDashAuraInstance = Instantiate(prefab, spawnPos, spawnRot, charRoot);
        activeDashAuraInstance.transform.localScale = prefab.transform.localScale * (scaleMultiplier * dashAuraScaleMultiplier);

        // Ãp dá»¥ng mÃ u náº¿u cÃ³ chá»‰ Ä‘á»‹nh tÃ¹y chá»‰nh
        ApplyAuraColor(activeDashAuraInstance, auraColor);

        OnAnimationDashAuraStart?.Invoke(activeDashAuraInstance, scaleMultiplier, auraColor);

        // Coroutine an toÃ n tá»± há»§y sau dashAuraMaxDuration
        activeDashAuraCoroutine = StartCoroutine(DashAuraTimeoutRoutine(dashAuraMaxDuration));
    }

    /// <summary>
    /// Táº¯t luá»“ng khÃ­ bao quanh nhÃ¢n váº­t.
    /// </summary>
    public void StopDashAura()
    {
        if (activeDashAuraCoroutine != null)
        {
            StopCoroutine(activeDashAuraCoroutine);
            activeDashAuraCoroutine = null;
        }

        if (activeDashAuraInstance != null)
        {
            Destroy(activeDashAuraInstance);
            activeDashAuraInstance = null;
        }
    }

    private IEnumerator DashAuraTimeoutRoutine(float timeout)
    {
        yield return new WaitForSeconds(timeout);
        StopDashAura();
    }

    private void ApplyAuraColor(GameObject instance, Color color)
    {
        if (instance == null || color.a <= 0.01f || !IsCustomizedAuraColor(color)) return;

        var particleSystems = instance.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particleSystems.Length; i++)
        {
            var main = particleSystems[i].main;
            main.startColor = color;
        }

        var renderers = instance.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            Material mat = renderers[i].material;
            if (mat != null)
            {
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                else if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", color);
            }
        }
    }

    private static bool IsCustomizedAuraColor(Color c)
    {
        return Mathf.Abs(c.r - 1f) > 0.05f || Mathf.Abs(c.g - 1f) > 0.05f || Mathf.Abs(c.b - 1f) > 0.05f;
    }

    private void ParseDashAuraParams(string config, out float scale, out Color color)
    {
        scale = dashAuraScaleMultiplier;
        color = defaultDashAuraColor;

        if (string.IsNullOrWhiteSpace(config)) return;

        config = config.Trim();
        char[] separators = config.Contains(";") ? new char[] { ';' } : new char[] { ',', '|', ' ' };
        string[] parts = config.Split(separators, StringSplitOptions.RemoveEmptyEntries);

        foreach (var rawPart in parts)
        {
            string part = rawPart.Trim();
            if (string.IsNullOrEmpty(part)) continue;

            if (TryParseColor(part, out Color parsedColor))
            {
                color = parsedColor;
                continue;
            }

            if (TryParseFloat(part, out float num) && num > 0.01f)
            {
                scale = num;
            }
        }
    }

    /// <summary>
    /// Cáº¥u trÃºc ná»™i bá»™ theo dÃµi tiáº¿n Ä‘á»™ má»™t pha lÆ°á»›t Ä‘Ã¢m xuyÃªn táº¡i thá»i gian thá»±c (Runtime Tracker).
    /// </summary>
    private class SkillDashRuntimeTracker
    {
        public SkillDashPhase Phase;
        public Vector3 StartPos;
        public Vector3 EndPos;
        public float StartTime;
        public float EndTime;
        public bool IsStarted;
        public bool IsFinished;
        public Quaternion StartRot;
        public Quaternion EndRot;
    }

    private void OnDrawGizmosSelected()
    {
        // Hiá»ƒn thá»‹ trá»±c quan khoáº£ng cÃ¡ch Ä‘á»©ng cÃ¡ch má»¥c tiÃªu sau khi MoveUp trong Scene View
        Vector3 forwardDir = transform.forward;
        if (combatController != null)
        {
            forwardDir = (combatController.Team == TeamSide.Ally) ? Vector3.right : Vector3.left;
        }

        Vector3 attackPoint = transform.position + (forwardDir * meleeOffset);
        attackPoint.y = transform.position.y + 0.1f;

        Gizmos.color = new Color(0f, 0.9f, 1f, 0.7f); // Neon Cyan
        Gizmos.DrawWireSphere(attackPoint, 0.25f);
        Gizmos.DrawLine(transform.position + Vector3.up * 0.1f, attackPoint);

#if UNITY_EDITOR
        UnityEditor.Handles.Label(attackPoint + Vector3.up * 0.35f, $"MoveUp Offset: {meleeOffset:F2}m");
#endif
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    // Universal Column Laser Handlers on HeroCombatAnimationView
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public void OnAnimLaserStart() => (GetComponentInParent<UniversalColumnLaserBridge>() ?? GetComponent<UniversalColumnLaserBridge>() ?? GetComponentInChildren<UniversalColumnLaserBridge>())?.OnAnimLaserStart();
    public void OnAnimLaserEnd() => (GetComponentInParent<UniversalColumnLaserBridge>() ?? GetComponent<UniversalColumnLaserBridge>() ?? GetComponentInChildren<UniversalColumnLaserBridge>())?.OnAnimLaserEnd();
    public void OnAnimLaserFire() => (GetComponentInParent<UniversalColumnLaserBridge>() ?? GetComponent<UniversalColumnLaserBridge>() ?? GetComponentInChildren<UniversalColumnLaserBridge>())?.OnAnimLaserFire();
    public void OnAnimLaserFire(float duration) => (GetComponentInParent<UniversalColumnLaserBridge>() ?? GetComponent<UniversalColumnLaserBridge>() ?? GetComponentInChildren<UniversalColumnLaserBridge>())?.OnAnimLaserFire(duration);
}

/// <summary>
/// Component trung gian tá»± Ä‘á»™ng gáº¯n lÃªn GameObject chá»©a Animator (vÃ­ dá»¥ Armature)
/// Ä‘á»ƒ nháº­n Animation Events tá»« timeline clip vÃ  chuyá»ƒn tiáº¿p vá» HeroCombatAnimationView cha á»Ÿ Root.
/// </summary>
public class HeroCombatAnimationEventForwarder : MonoBehaviour
{
    public HeroCombatAnimationView targetView;

    private HeroCombatAnimationView GetTarget()
    {
        if (targetView != null) return targetView;
        targetView = GetComponentInParent<HeroCombatAnimationView>() 
                  ?? GetComponent<HeroCombatAnimationView>()
                  ?? GetComponentInChildren<HeroCombatAnimationView>();
        return targetView;
    }

    public void OnAnimCharge(int hitIndex = 0) => GetTarget()?.OnAnimCharge(hitIndex);
    public void OnAnimLeaveShadow() => GetTarget()?.OnAnimLeaveShadow();
    public void OnAnimHit(int hitIndex = 0) => GetTarget()?.OnAnimHit(hitIndex);
    public void OnAnimDismissShadow() => GetTarget()?.OnAnimDismissShadow();
    public void OnAnimComplete() => GetTarget()?.OnAnimComplete();
    public void OnAnimDashStart(int phaseIndex = 0) => GetTarget()?.OnAnimDashStart(phaseIndex);
    public void OnAnimDashEnd(int phaseIndex = 0) => GetTarget()?.OnAnimDashEnd(phaseIndex);

    // Screen Shake Forwarders
    public void OnAnimScreenShake(string config) => GetTarget()?.OnAnimScreenShake(config);
    public void OnAnimScreenShake(float intensity) => GetTarget()?.OnAnimScreenShake(intensity);
    public void OnAnimScreenShake() => GetTarget()?.OnAnimScreenShake();

    public void OnAnimShake(string config) => GetTarget()?.OnAnimShake(config);
    public void OnAnimShake(float intensity) => GetTarget()?.OnAnimShake(intensity);
    public void OnAnimShake() => GetTarget()?.OnAnimShake();

    // Hit Stop / Screen Freeze Forwarders
    public void OnAnimHitStop(float duration) => GetTarget()?.OnAnimHitStop(duration);
    public void OnAnimHitStop(string config) => GetTarget()?.OnAnimHitStop(config);
    public void OnAnimHitStop() => GetTarget()?.OnAnimHitStop();

    public void OnAnimFreezeScreen(float duration) => GetTarget()?.OnAnimFreezeScreen(duration);
    public void OnAnimFreezeScreen(string config) => GetTarget()?.OnAnimFreezeScreen(config);
    public void OnAnimFreezeScreen() => GetTarget()?.OnAnimFreezeScreen();

    public void OnAnimFreeze(float duration) => GetTarget()?.OnAnimFreeze(duration);
    public void OnAnimFreeze(string config) => GetTarget()?.OnAnimFreeze(config);
    public void OnAnimFreeze() => GetTarget()?.OnAnimFreeze();

    // Afterimage / DÆ° áº¢nh Forwarders
    public void OnAnimAfterimageStart(int frameInterval) => GetTarget()?.OnAnimAfterimageStart(frameInterval);
    public void OnAnimAfterimageStart(string config) => GetTarget()?.OnAnimAfterimageStart(config);
    public void OnAnimAfterimageStart() => GetTarget()?.OnAnimAfterimageStart();
    public void OnAnimAfterimageEnd() => GetTarget()?.OnAnimAfterimageEnd();

    // Dash Aura / Luá»“ng KhÃ­ Forwarders
    public void OnAnimDashAuraStart() => GetTarget()?.OnAnimDashAuraStart();
    public void OnAnimDashAuraStart(float scale) => GetTarget()?.OnAnimDashAuraStart(scale);
    public void OnAnimDashAuraStart(string config) => GetTarget()?.OnAnimDashAuraStart(config);
    public void OnAnimDashAuraEnd() => GetTarget()?.OnAnimDashAuraEnd();

    public void OnAnimWindAuraStart() => GetTarget()?.OnAnimWindAuraStart();
    public void OnAnimWindAuraStart(float scale) => GetTarget()?.OnAnimWindAuraStart(scale);
    public void OnAnimWindAuraStart(string config) => GetTarget()?.OnAnimWindAuraStart(config);
    public void OnAnimWindAuraEnd() => GetTarget()?.OnAnimWindAuraEnd();

    public void OnAnimWindConeStart() => GetTarget()?.OnAnimWindConeStart();
    public void OnAnimWindConeStart(float scale) => GetTarget()?.OnAnimWindConeStart(scale);
    public void OnAnimWindConeStart(string config) => GetTarget()?.OnAnimWindConeStart(config);
    public void OnAnimWindConeEnd() => GetTarget()?.OnAnimWindConeEnd();

    public void OnAnimRushAuraStart() => GetTarget()?.OnAnimRushAuraStart();
    public void OnAnimRushAuraStart(float scale) => GetTarget()?.OnAnimRushAuraStart(scale);
    public void OnAnimRushAuraStart(string config) => GetTarget()?.OnAnimRushAuraStart(config);
    public void OnAnimRushAuraEnd() => GetTarget()?.OnAnimRushAuraEnd();

    // Area VFX Forwarders
    public void OnAnimSpawnAreaVfx(int hitIndex = 0) => GetTarget()?.OnAnimSpawnAreaVfx(hitIndex);
    public void OnAnimSpawnAreaVfx(GameObject customPrefab) => GetTarget()?.OnAnimSpawnAreaVfx(customPrefab);
    public void OnAnimSpawnAreaVfx(string config) => GetTarget()?.OnAnimSpawnAreaVfx(config);
    public void OnAnimSpawnAreaVfx() => GetTarget()?.OnAnimSpawnAreaVfx();

    // Self VFX Forwarders
    public void OnAnimSelfVfx(string vfxPath, EffectVfxSocket socket = EffectVfxSocket.Root) => GetTarget()?.OnAnimSelfVfx(vfxPath, socket);
    public void OnAnimSelfVfx(string config) => GetTarget()?.OnAnimSelfVfx(config);
    public void OnAnimSelfVfx(AnimationEvent animEvent) => GetTarget()?.OnAnimSelfVfx(animEvent);
    public void OnAnimSelfVfx(GameObject customPrefab) => GetTarget()?.OnAnimSelfVfx(customPrefab);
    public void OnAnimSelfVfx() => GetTarget()?.OnAnimSelfVfx();

    // Universal Projectile & Laser Forwarders
    public void OnAnimFire()
    {
        var target = GetTarget();
        SkillType skillType = target != null ? target.CurrentExecutingSkillType : SkillType.NormalAttack;

        var proj = GetComponentInParent<UniversalProjectileBridge>() ?? GetComponent<UniversalProjectileBridge>();
        var laser = GetComponentInParent<UniversalColumnLaserBridge>() ?? GetComponent<UniversalColumnLaserBridge>();

        if (laser != null && laser.IsSkillLaserEnabled(skillType))
        {
            laser.OnAnimFire();
            return;
        }

        if (proj != null)
        {
            proj.OnAnimFire();
            return;
        }

        laser?.OnAnimFire();
    }
    public void OnAnimFireRight() => (GetComponentInParent<UniversalProjectileBridge>() ?? GetComponent<UniversalProjectileBridge>())?.OnAnimFireRight();
    public void OnAnimFireLeft() => (GetComponentInParent<UniversalProjectileBridge>() ?? GetComponent<UniversalProjectileBridge>())?.OnAnimFireLeft();
    public void OnAnimFireDual() => (GetComponentInParent<UniversalProjectileBridge>() ?? GetComponent<UniversalProjectileBridge>())?.OnAnimFireDual();
    public void OnAnimFireNormalAttack() => (GetComponentInParent<UniversalProjectileBridge>() ?? GetComponent<UniversalProjectileBridge>())?.OnAnimFireNormalAttack();
    public void OnAnimFireActiveSkill() => (GetComponentInParent<UniversalProjectileBridge>() ?? GetComponent<UniversalProjectileBridge>())?.OnAnimFireActiveSkill();
    public void OnAnimFireUltimateSkill() => (GetComponentInParent<UniversalProjectileBridge>() ?? GetComponent<UniversalProjectileBridge>())?.OnAnimFireUltimateSkill();
    public void OnAnimFireSkill() => (GetComponentInParent<UniversalProjectileBridge>() ?? GetComponent<UniversalProjectileBridge>())?.OnAnimFireSkill();
    public void OnAnimFireProjectile(string config) => (GetComponentInParent<UniversalProjectileBridge>() ?? GetComponent<UniversalProjectileBridge>())?.OnAnimFireProjectile(config);

    // Universal Column Laser Forwarders
    public void OnAnimLaserFire() => (GetComponentInParent<UniversalColumnLaserBridge>() ?? GetComponent<UniversalColumnLaserBridge>() ?? GetComponentInChildren<UniversalColumnLaserBridge>())?.OnAnimLaserFire();
    public void OnAnimLaserFire(float duration) => (GetComponentInParent<UniversalColumnLaserBridge>() ?? GetComponent<UniversalColumnLaserBridge>() ?? GetComponentInChildren<UniversalColumnLaserBridge>())?.OnAnimLaserFire(duration);
    public void OnAnimLaserStart() => (GetComponentInParent<UniversalColumnLaserBridge>() ?? GetComponent<UniversalColumnLaserBridge>() ?? GetComponentInChildren<UniversalColumnLaserBridge>())?.OnAnimLaserStart();
    public void OnAnimLaserEnd() => (GetComponentInParent<UniversalColumnLaserBridge>() ?? GetComponent<UniversalColumnLaserBridge>() ?? GetComponentInChildren<UniversalColumnLaserBridge>())?.OnAnimLaserEnd();
}


