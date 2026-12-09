using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// [View / UI Component] Quản lý hiển thị chi tiết một Tướng trên thanh HUD (Card HeroDetail).
/// <para>
/// - Hiển thị ảnh đại diện (Avatar Image), tên tướng (Hero Name).
/// - Hiển thị biểu tượng (Icon) và tên chiêu thức (Skill Name).
/// - Hiển thị thanh máu (HP Bar Fill) và thanh nộ khí (Rage Bar Fill).
/// - Tự động cập nhật máu và nộ khí thời gian thực khi liên kết với <see cref="HeroCombatController"/>.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class HeroDetailUI : MonoBehaviour, IPointerClickHandler, IPointerDownHandler
{
    [Header("── Avatar & Thông Tin Cơ Bản ──────────────")]
    [Tooltip("Ảnh đại diện Tướng (AvatarHero)")]
    [SerializeField] private Image avatarImage;

    [Tooltip("Nút bấm Avatar (DetailHero)")]
    [SerializeField] private Button avatarButton;

    [Tooltip("Khung viền bao quanh (Border)")]
    [SerializeField] private Image borderImage;

    [Tooltip("Tên hiển thị của Tướng (NameHero)")]
    [SerializeField] private TextMeshProUGUI nameText;

    [Header("── Kỹ Năng (Skill) ─────────────────────────")]
    [Tooltip("Nút bấm kỹ năng (Skill)")]
    [SerializeField] private Button skillButton;

    [Tooltip("Icon hiển thị kỹ năng (ImageSkill)")]
    [SerializeField] private Image skillIconImage;

    [Tooltip("Tên kỹ năng (Text (TMP))")]
    [SerializeField] private TextMeshProUGUI skillNameText;

    [Tooltip("Lớp phủ hiển thị chưa tung chiêu được / Cooldown overlay (Skill/Image)")]
    [SerializeField] private Image skillLockOverlay;

    [Tooltip("Viền tròn nút kỹ năng điều khiển hiệu ứng (ActionButtonBorderUI)")]
    [SerializeField] private ActionButtonBorderUI skillBorderUI;

    [Header("── Thanh Chỉ Số (HP, Shield & Rage Bars) ───────────")]
    [Tooltip("Fill thanh máu (Image đỏ trong Panel/Image)")]
    [SerializeField] private Image hpBarFill;

    [Tooltip("Fill thanh giáp/khiên ảo (Image xanh lam/trắng trong Panel/Image (2))")]
    [SerializeField] private Image shieldBarFill;

    [Tooltip("Fill thanh nộ (Image cam trong Panel/Image (1))")]
    [SerializeField] private Image rageBarFill;

    [Header("── Diễn Hoạt Mượt Mà (Lerp Settings) ────────")]
    [Tooltip("Tốc độ trượt mượt mà cho thanh máu và nộ")]
    [SerializeField] private float barLerpSpeed = 10f;

    [Header("── Báo Hiệu Tuyệt Kỹ Sẵn Sàng (Ultimate Ready Signaling) ──")]
    [Tooltip("Bật/tắt hiệu ứng đổi màu viền và nhấp nháy phát sáng khi Tuyệt Kỹ sẵn sàng")]
    [SerializeField] private bool enableUltimateReadyEffects = true;

    [Tooltip("Tùy chọn: GameObject / Glow Halo hiển thị khi Ultimate sẵn sàng")]
    [SerializeField] private GameObject ultimateReadyIndicator;

    [Tooltip("Tốc độ đổi màu liên tục của Khung Viền theo quang phổ (chu kỳ/giây)")]
    [SerializeField] private float borderColorCycleSpeed = 0.75f;

    [Tooltip("Tốc độ nháy sáng của Thanh Nộ Khí khi đầy (Hz)")]
    [SerializeField] private float rageFlashSpeed = 5.0f;

    [Tooltip("Màu nháy sáng của Thanh Nộ (Mặc định: Trắng Vàng chớp sáng rực rỡ)")]
    [SerializeField] private Color rageFlashColor = new Color(1f, 1f, 0.75f, 1f);



    // Events
    public event Action<HeroDetailUI, HeroStats, HeroCombatController> OnAvatarClicked;
    public event Action<HeroDetailUI, HeroStats, HeroCombatController> OnSkillClicked;

    public Button SkillButton => skillButton;
    public Button AvatarButton => avatarButton;

    // Runtime state
    public HeroStats Stats { get; private set; }
    public HeroCombatController CombatController { get; private set; }
    public Image SkillLockOverlay => skillLockOverlay;
    public ActionButtonBorderUI SkillBorderUI => skillBorderUI;
    public Image ShieldBarFill => shieldBarFill;
    public bool IsUltimateReady => isUltimateReady;

    private CanvasGroup canvasGroup;
    private float targetHpFill = 1f;
    private float targetShieldFill = 0f;
    private float targetRageFill = 0f;
    private float targetLockFill = 1f;
    private Coroutine barUpdateCoroutine;

    // Visual state tracking
    private bool isUltimateReady = false;
    private bool isQueuedState = false;
    private Color originalBorderColor = Color.white;
    private Color originalRageBarColor = Color.yellow;
    private Color originalSkillTextColor = Color.white;
    private Color originalSkillButtonColor = Color.white;
    private Color originalAvatarFrameColor = Color.white;
    private Color originalSkillLockColor = new Color(0f, 0f, 0f, 0.75f);
    private string cachedOriginalSkillName = "Ultimate";
    private int lastClickFrame = -1;
    private float lastClickTime = -1f;
    private const float CLICK_DEBOUNCE_TIME = 0.25f;
    private float clickFlashTimer = 0f;
    private const float CLICK_FLASH_DURATION = 0.15f;
    private float queuedVisualTimer = 0f;
    private const float MIN_QUEUED_VISUAL_DURATION = 1.2f;

    [Header("── Avatar Frame & Shader ─────────────────────────")]
    [Tooltip("Khung tròn bao quanh Avatar Tướng (DetailHero)")]
    [SerializeField] private Image avatarFrameImage;

    [Header("── Shader Năng Lượng Tuyệt Kỹ (Ultimate Shader) ──")]
    [Tooltip("Shader hiệu ứng viền Tuyệt Kỹ (Mặc định tự tìm 'UI/UltimateEnergyBorder')")]
    [SerializeField] private Shader ultimateBorderShader;
    private Material borderMaterialInstance;
    private static readonly int ShaderProp_EffectMode = Shader.PropertyToID("_EffectMode");
    private static readonly int ShaderProp_FlashIntensity = Shader.PropertyToID("_FlashIntensity");

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;

        AutoFindBindings();
        EnsureBorderMaterial();
        DisableBlockingRaycasts();
        CacheOriginalVisuals();
        SetupButtonListeners();
    }

    private void OnDisable()
    {
        UnsubscribeCombatEvents();
        ResetVisuals();
    }

    private void OnDestroy()
    {
        UnsubscribeCombatEvents();
        if (borderMaterialInstance != null)
        {
            Destroy(borderMaterialInstance);
            borderMaterialInstance = null;
        }
    }

    private void Update()
    {
        // Debug: Phân tích tia Raycast khi người chơi click chuột trái
        if (Input.GetMouseButtonDown(0))
        {
            LogRaycastUnderMouse();
        }

        if (clickFlashTimer > 0f)
        {
            clickFlashTimer -= Time.deltaTime;
            if (clickFlashTimer < 0f) clickFlashTimer = 0f;
        }

        if (queuedVisualTimer > 0f)
        {
            queuedVisualTimer -= Time.deltaTime;
            if (queuedVisualTimer < 0f) queuedVisualTimer = 0f;
        }

        // Tự động giải phóng trạng thái chờ xả chiêu (Queued) khi không còn trong hàng đợi chiến trường
        bool isQueuedInBattle = CombatBattleController.Instance != null && CombatBattleController.Instance.IsUltimateQueued(CombatController);
        bool isCastingThisHero = CombatBattleController.Instance != null && CombatBattleController.Instance.IsExecutingUltimate && CombatBattleController.Instance.CurrentUltimateCaster == CombatController;

        if (!isQueuedInBattle && !isCastingThisHero && queuedVisualTimer <= 0f)
        {
            if (isQueuedState)
            {
                isQueuedState = false;
                ResetVisuals();
                UpdateSkillAvailability();
            }
        }

        // Lerp mượt mà fill amount của HP bar
        if (hpBarFill != null && Mathf.Abs(hpBarFill.fillAmount - targetHpFill) > 0.001f)
        {
            hpBarFill.fillAmount = Mathf.Lerp(hpBarFill.fillAmount, targetHpFill, Time.deltaTime * barLerpSpeed);
        }

        // Lerp mượt mà fill amount của Shield bar
        if (shieldBarFill != null && Mathf.Abs(shieldBarFill.fillAmount - targetShieldFill) > 0.001f)
        {
            shieldBarFill.fillAmount = Mathf.Lerp(shieldBarFill.fillAmount, targetShieldFill, Time.deltaTime * barLerpSpeed);
        }

        // Lerp mượt mà fill amount của Rage bar
        if (rageBarFill != null && Mathf.Abs(rageBarFill.fillAmount - targetRageFill) > 0.001f)
        {
            rageBarFill.fillAmount = Mathf.Lerp(rageBarFill.fillAmount, targetRageFill, Time.deltaTime * barLerpSpeed);
        }

        // Lerp mượt mà fill amount của lớp phủ chưa tung skill được (Skill/Image)
        if (skillLockOverlay != null && skillLockOverlay.type == Image.Type.Filled && Mathf.Abs(skillLockOverlay.fillAmount - targetLockFill) > 0.001f)
        {
            skillLockOverlay.fillAmount = Mathf.Lerp(skillLockOverlay.fillAmount, targetLockFill, Time.deltaTime * barLerpSpeed);
            skillLockOverlay.enabled = skillLockOverlay.fillAmount > 0.005f;
        }

        // Diễn hoạt nhấp nháy phát sáng báo hiệu Tuyệt Kỹ sẵn sàng (Glow & Breathing Pulse)
        UpdateUltimateReadyVisuals();
    }

    /// <summary>
    /// Tự động tìm kiếm các thành phần con theo cấu trúc phân cấp chuẩn của Prefab HeroDetail nếu chưa gán Inspector.
    /// </summary>
    public void AutoFindBindings()
    {
        Transform oldBadge = transform.Find("QueuedBadge");
        if (oldBadge != null)
        {
            Destroy(oldBadge.gameObject);
        }

        // 1. Avatar Image & Button
        if (avatarImage == null)
        {
            Transform t = transform.Find("DetailHero/AvatarHero");
            if (t != null) avatarImage = t.GetComponent<Image>();
        }

        if (avatarFrameImage == null)
        {
            Transform t = transform.Find("DetailHero");
            if (t != null) avatarFrameImage = t.GetComponent<Image>();
        }

        if (avatarButton == null)
        {
            Transform t = transform.Find("DetailHero");
            if (t != null) avatarButton = t.GetComponent<Button>();
        }

        // 2. Border
        if (borderImage == null)
        {
            Transform t = transform.Find("Border");
            if (t != null) borderImage = t.GetComponent<Image>();
        }
        if (borderImage != null)
        {
            borderImage.raycastTarget = false;
        }

        // 3. Name Hero
        if (nameText == null)
        {
            Transform t = transform.Find("Image/NameHero");
            if (t != null) nameText = t.GetComponent<TextMeshProUGUI>();
            if (nameText == null)
            {
                // Fallback nếu NameHero nằm trực tiếp dưới root
                t = transform.Find("NameHero");
                if (t != null) nameText = t.GetComponent<TextMeshProUGUI>();
            }
        }

        // 4. Skill Button, Icon, Name & Lock Overlay
        if (skillButton == null)
        {
            Transform t = transform.Find("Skill");
            if (t != null) skillButton = t.GetComponent<Button>();
        }

        if (skillIconImage == null)
        {
            Transform t = transform.Find("Skill/ImageSkill");
            if (t != null) skillIconImage = t.GetComponent<Image>();
        }

        if (skillNameText == null)
        {
            Transform t = transform.Find("Skill/Text (TMP)");
            if (t != null) skillNameText = t.GetComponent<TextMeshProUGUI>();
        }

        if (skillLockOverlay == null)
        {
            Transform t = transform.Find("Skill/Image");
            if (t != null) skillLockOverlay = t.GetComponent<Image>();
        }

        // Đảm bảo các thành phần con trên mặt nút Skill không chặn Raycast của chuột
        if (skillLockOverlay != null) skillLockOverlay.raycastTarget = false;
        if (skillIconImage != null) skillIconImage.raycastTarget = false;
        if (skillNameText != null) skillNameText.raycastTarget = false;

        // 5. HP Bar Fill (Panel -> Image -> Image)
        if (hpBarFill == null)
        {
            Transform t = transform.Find("Panel/Image/Image");
            if (t != null) hpBarFill = t.GetComponent<Image>();
        }

        // 6. Shield / Armor Bar Fill (Panel -> Image (2) -> Image hoặc Panel/ShieldBar/Image...)
        if (shieldBarFill == null)
        {
            Transform t = transform.Find("Panel/Image (2)/Image")
                       ?? transform.Find("Panel/Image (2)")
                       ?? transform.Find("Panel/Shield/Image")
                       ?? transform.Find("Panel/ShieldBar/Image")
                       ?? transform.Find("Panel/Shield")
                       ?? transform.Find("Panel/ShieldBar")
                       ?? transform.Find("Panel/Armor/Image")
                       ?? transform.Find("Panel/Armor");
            if (t != null) shieldBarFill = t.GetComponent<Image>();
        }

        // 7. Rage Bar Fill (Panel -> Image (1) -> Image)
        if (rageBarFill == null)
        {
            Transform t = transform.Find("Panel/Image (1)/Image");
            if (t != null) rageBarFill = t.GetComponent<Image>();
        }

        // 7. Ultimate Ready Indicator (nếu có trong phân cấp Prefab)
        if (ultimateReadyIndicator == null)
        {
            Transform t = transform.Find("Skill/ReadyGlow") ?? transform.Find("Skill/Glow") ?? transform.Find("ReadyGlow");
            if (t != null) ultimateReadyIndicator = t.gameObject;
        }

        // 8. Tự động tìm ActionButtonBorderUI trên nút Skill nếu có
        if (skillBorderUI == null && skillButton != null)
        {
            skillBorderUI = skillButton.GetComponentInChildren<ActionButtonBorderUI>();
        }

        EnsureBorderMaterial();
    }

    /// <summary>
    /// Khởi tạo Material riêng lẻ chạy UI Shader chuyên dụng cho viền Tuyệt Kỹ.
    /// </summary>
    private void EnsureBorderMaterial()
    {
        if (borderImage == null) return;

        if (ultimateBorderShader == null)
        {
            ultimateBorderShader = Shader.Find("UI/UltimateEnergyBorder");
        }

        if (ultimateBorderShader != null && borderMaterialInstance == null)
        {
            borderMaterialInstance = new Material(ultimateBorderShader);
            borderMaterialInstance.SetFloat("_RotationSpeed", borderColorCycleSpeed * 4f);
            borderMaterialInstance.SetFloat("_SweepSpeed", borderColorCycleSpeed * 8f);
            borderImage.material = borderMaterialInstance;
        }

        if (borderImage != null)
        {
            borderImage.raycastTarget = false;
        }
    }

    private void SetupButtonListeners()
    {
        void NeutralizeButton(Button btn)
        {
            if (btn == null) return;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            if (btn.transition == Selectable.Transition.ColorTint)
            {
                var cb = btn.colors;
                cb.selectedColor = cb.normalColor;
                btn.colors = cb;
            }
        }

        if (avatarButton != null)
        {
            NeutralizeButton(avatarButton);
            avatarButton.onClick.RemoveAllListeners();
            avatarButton.onClick.AddListener(() =>
            {
                Debug.Log($"🖱️ [HUD] Clicked DetailHero Button của Tướng 【{Stats?.HeroName ?? CombatController?.HeroName ?? "N/A"}】!");
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                OnAvatarClicked?.Invoke(this, Stats, CombatController);

                // Mở bảng chi tiết tướng (PanelDetailHero)
                PanelDetailHeroUI.OpenPanel(CombatController, Stats);
            });
        }

        if (skillButton != null)
        {
            NeutralizeButton(skillButton);
            skillButton.onClick.RemoveAllListeners();
            skillButton.onClick.AddListener(OnSkillButtonClicked);

            // Gắn Trigger bắt sự kiện chuột trực tiếp từ EventSystem (không phụ thuộc vào Button.Press)
            var trigger = skillButton.GetComponent<HeroSkillClickTrigger>();
            if (trigger == null) trigger = skillButton.gameObject.AddComponent<HeroSkillClickTrigger>();
            trigger.owner = this;

            Debug.Log($"🔧 [HeroDetailUI] Đã gán Listener & Trigger cho nút Skill của 【{Stats?.HeroName ?? gameObject.name}】 (interactable: {skillButton.interactable}, raycast: {skillButton.targetGraphic?.raycastTarget})");

        }
        else
        {
            Debug.LogError($"❌ [HeroDetailUI] skillButton trên thẻ 【{Stats?.HeroName ?? gameObject.name}】 là NULL! Không tìm thấy nút Skill!");
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        Debug.Log($"👇 [CARD POINTER DOWN] Nhấn chuột xuống thẻ 【{Stats?.HeroName ?? gameObject.name}】 (Hit: '{eventData.pointerCurrentRaycast.gameObject?.name}')");
        if (IsHitOnDetailHero(eventData))
        {
            return;
        }

        if (CombatController != null && CombatController.CanUnleashUltimate)
        {
            OnSkillButtonClicked();
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        Debug.Log($"👆 [CARD POINTER CLICK] Click vào thẻ 【{Stats?.HeroName ?? gameObject.name}】 (Hit: '{eventData.pointerCurrentRaycast.gameObject?.name}')");
        if (IsHitOnDetailHero(eventData))
        {
            PanelDetailHeroUI.OpenPanel(CombatController, Stats);
            return;
        }

        if (CombatController != null && CombatController.CanUnleashUltimate)
        {
            OnSkillButtonClicked();
        }
    }

    private bool IsHitOnDetailHero(PointerEventData eventData)
    {
        if (eventData.pointerCurrentRaycast.gameObject != null)
        {
            var hit = eventData.pointerCurrentRaycast.gameObject;
            if (hit.name == "DetailHero" || (avatarButton != null && hit.transform.IsChildOf(avatarButton.transform)))
            {
                return true;
            }
        }
        return false;
    }

    public void OnSkillButtonClicked()
    {
        // Chống spam click liên tục (tối thiểu CLICK_DEBOUNCE_TIME giây giữa các lần bấm)
        if (Time.unscaledTime - lastClickTime < CLICK_DEBOUNCE_TIME) return;
        if (Time.frameCount == lastClickFrame) return;

        lastClickTime = Time.unscaledTime;
        lastClickFrame = Time.frameCount;

        Debug.Log($"💥 [HUD] XỬ LÝ CLICK SKILL: Tướng 【{Stats?.HeroName ?? CombatController?.HeroName ?? "N/A"}】 (Frame: {Time.frameCount})");

        if (skillBorderUI != null)
        {
            skillBorderUI.TriggerClickFlash(0.18f);
        }

        // Cheat phím tắt trong Editor: Giữ Shift hoặc Ctrl khi click nút Skill -> Nạp đầy 100 nộ để test ngay!
#if UNITY_EDITOR
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ||
            Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
        {
            Debug.Log("⚡ [TEST CHEAT] Đã kích hoạt nạp đầy 100 Nộ khí bằng phím Shift/Ctrl!");
            CheatFullRage();
        }
#endif

        // Nếu CombatController chưa được liên kết, thử tìm lại từ danh sách phe ta
        if (CombatController == null)
        {
            if (CombatBattleController.Instance != null && CombatBattleController.Instance.Allies != null)
            {
                CombatController = CombatBattleController.Instance.Allies.Find(a => 
                    a != null && Stats != null && 
                    (a.HeroId.Equals(Stats.HeroId, StringComparison.OrdinalIgnoreCase) || 
                     (a.BaseStats != null && a.BaseStats.HeroId.Equals(Stats.HeroId, StringComparison.OrdinalIgnoreCase))));

                if (CombatController != null)
                {
                    SubscribeCombatEvents();
                    UpdateBarsDisplay();
                    UpdateSkillAvailability();
                }
            }
        }

        if (CombatController != null)
        {
            if (CombatController.IsStunned || !CombatController.CanAct)
            {
                Debug.LogWarning($"⚠️ [HUD] Không thể tung Tuyệt Kỹ: 【{CombatController.HeroName}】 đang bị Choáng/Khống chế cứng!");
                return;
            }

            bool isQueuedInBattle = CombatBattleController.Instance != null && CombatBattleController.Instance.IsUltimateQueued(CombatController);
            bool isCastingThisHero = CombatBattleController.Instance != null && CombatBattleController.Instance.IsExecutingUltimate && CombatBattleController.Instance.CurrentUltimateCaster == CombatController;
            bool isAlreadyQueued = isQueuedInBattle || isCastingThisHero || (isQueuedState && queuedVisualTimer > 0f);

            if (isAlreadyQueued)
            {
                Debug.Log($"⏳ [HUD] 【{CombatController.HeroName}】 ĐÃ ĐƯỢC XẾP LƯỢT ƯU TIÊN, đang chờ thời điểm xuất chiêu!");
                return;
            }

            if (CombatController.CanUnleashUltimate)
            {
                Debug.Log($"💥 [HUD] KÍCH HOẠT TUYỆT KỸ CẮT LƯỢT: 【{CombatController.HeroName}】 chuẩn bị xuất chiêu!");
                isQueuedState = true;
                queuedVisualTimer = MIN_QUEUED_VISUAL_DURATION;
                clickFlashTimer = CLICK_FLASH_DURATION;

                if (CombatBattleController.Instance != null)
                {
                    CombatBattleController.Instance.RequestUltimate(CombatController);
                    UpdateSkillAvailability();
                }
                else
                {
                    CombatController.CastUltimate(null);
                    isQueuedState = false;
                    queuedVisualTimer = 0f;
                    ResetVisuals();
                    UpdateSkillAvailability();
                }
            }
            else
            {
                var r = CombatController.RuntimeStats;
                float curRage = r != null ? r.CurrentRage : 0f;
                float maxRage = r != null ? r.MaxRage : 100f;
                Debug.LogWarning($"⏳ [HUD] 【{CombatController.HeroName}】 CHƯA ĐỦ NỘ KHÍ để tung Tuyệt Kỹ! Hiện tại: {curRage:F0}/{maxRage:F0} (Cần {maxRage:F0} Nộ).\n👉 Mẹo test: Giữ Shift + Click vào nút này, hoặc Chuột phải vào thẻ chọn '⚡ Nạp Đầy 100 Nộ'!");
            }
        }
        else
        {
            Debug.LogWarning($"⚠️ [HUD] Thẻ 【{Stats?.HeroName ?? "Chưa rõ"}】 chưa được kết nối với HeroCombatController trên sân đấu!");
        }

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        OnSkillClicked?.Invoke(this, Stats, CombatController);
    }

    [ContextMenu("⚡ Nạp Đầy 100 Nộ Để Test Ultimate")]
    public void CheatFullRage()
    {
        if (CombatController == null && CombatBattleController.Instance != null && CombatBattleController.Instance.Allies != null)
        {
            CombatController = CombatBattleController.Instance.Allies.Find(a => 
                a != null && Stats != null && 
                (a.HeroId.Equals(Stats.HeroId, StringComparison.OrdinalIgnoreCase) || 
                 (a.BaseStats != null && a.BaseStats.HeroId.Equals(Stats.HeroId, StringComparison.OrdinalIgnoreCase))));
        }

        if (CombatController != null && CombatController.RuntimeStats != null)
        {
            CombatController.RuntimeStats.CurrentRage = CombatController.RuntimeStats.MaxRage;
            Debug.Log($"⚡ [HUD] Đã nạp đầy {CombatController.RuntimeStats.MaxRage} Nộ khí cho 【{CombatController.HeroName}】!");
            UpdateBarsDisplay();
            UpdateSkillAvailability();
        }
        else
        {
            Debug.LogWarning("⚠️ Không thể nạp nộ vì thẻ này chưa liên kết với HeroCombatController!");
        }
    }

    /// <summary>
    /// Nạp dữ liệu Tướng và cập nhật toàn bộ hiển thị trên thẻ HeroDetail.
    /// </summary>
    /// <param name="stats">Cấu hình chỉ số gốc và avatar của Tướng (<see cref="HeroStats"/>).</param>
    /// <param name="combatController">Tùy chọn: Controller chiến đấu thực tế để đồng bộ máu và nộ thời gian thực.</param>
    public void Setup(HeroStats stats, HeroCombatController combatController = null)
    {
        AutoFindBindings();
        DisableBlockingRaycasts();

        Stats = stats;
        UnsubscribeCombatEvents();
        CombatController = combatController;

        if (stats == null && combatController != null)
        {
            Stats = combatController.BaseStats;
        }

        // 1. Hiển thị Avatar Image
        UpdateAvatarDisplay();

        // 2. Hiển thị Tên Tướng
        UpdateNameDisplay();

        // 3. Hiển thị Kỹ Năng (Icon & Tên)
        UpdateSkillDisplay();

        // 4. Hiển thị Thanh Máu & Nộ
        UpdateBarsDisplay();

        // 5. Cập nhật lớp phủ trạng thái có thể tung skill hay chưa
        UpdateSkillAvailability();

        // 6. Đăng ký sự kiện thời gian thực nếu có controller
        if (CombatController != null)
        {
            SubscribeCombatEvents();
        }

        SetupButtonListeners();
    }

    /// <summary>
    /// Tự động tắt raycastTarget trên tất cả các thành phần đồ họa phụ (Border, Panel, Overlay, Name, Text...)
    /// Chỉ cho phép nút Skill và Avatar nhận tia chuột.
    /// </summary>
    public void DisableBlockingRaycasts()
    {
        var allGraphics = GetComponentsInChildren<Graphic>(true);
        foreach (var g in allGraphics)
        {
            if (g == null) continue;

            bool isSkillTarget = (skillButton != null && g.gameObject == skillButton.gameObject);
            bool isAvatarTarget = (avatarButton != null && g.gameObject == avatarButton.gameObject);

            if (!isSkillTarget && !isAvatarTarget)
            {
                if (g.raycastTarget)
                {
                    g.raycastTarget = false;
                }
            }
            else
            {
                g.raycastTarget = true;
            }
        }

        if (borderImage != null)
        {
            borderImage.raycastTarget = false;
        }
    }

    private void LogRaycastUnderMouse()
    {
        if (EventSystem.current == null)
        {
            Debug.LogError("❌ [HUD Raycast Debug] EventSystem.current == null! Trong Scene không có EventSystem nào đang hoạt động!");
            return;
        }

        var pointerData = new PointerEventData(EventSystem.current)
        {
            position = Input.mousePosition
        };

        var results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointerData, results);

        if (results.Count > 0)
        {
            bool hitThisCard = false;
            for (int i = 0; i < results.Count; i++)
            {
                var go = results[i].gameObject;
                if (go != null && (go == gameObject || go.transform.IsChildOf(transform)))
                {
                    hitThisCard = true;
                    break;
                }
            }

            if (hitThisCard)
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"🔎 [HUD Raycast Debug] Chuột click vào thẻ 【{Stats?.HeroName ?? gameObject.name}】 (Toạ độ: {Input.mousePosition:F0}):");
                for (int i = 0; i < results.Count; i++)
                {
                    var r = results[i];
                    sb.AppendLine($"   #{i + 1}: GameObject: '{r.gameObject.name}' | Parent: '{r.gameObject.transform.parent?.name}' | Graphic: {r.gameObject.GetComponent<Graphic>()?.GetType().Name ?? "None"} | Raycaster: {r.module?.GetType().Name}");
                }
                Debug.Log(sb.ToString());
            }
        }
    }

    private void UpdateAvatarDisplay()
    {
        if (avatarImage == null) return;

        Sprite avatarSprite = Stats != null ? Stats.AvatarImage : null;

        if (avatarSprite != null)
        {
            avatarImage.sprite = avatarSprite;
            avatarImage.color = Color.white;
            avatarImage.enabled = true;
        }
        else
        {
            // Nếu chưa có sprite, giữ nguyên sprite mẫu hoặc ẩn tránh màu trắng tinh
            if (avatarImage.sprite == null)
            {
                avatarImage.color = new Color(0.2f, 0.2f, 0.2f, 0.5f);
            }
        }
    }

    private void UpdateNameDisplay()
    {
        if (nameText == null) return;

        if (Stats != null && !string.IsNullOrEmpty(Stats.HeroName))
        {
            nameText.text = Stats.HeroName;
        }
        else if (CombatController != null)
        {
            nameText.text = CombatController.HeroName;
        }
        else
        {
            nameText.text = "Hero";
        }
    }

    private void UpdateSkillDisplay()
    {
        HeroSkillConfig skillConfig = Stats != null ? Stats.HeroSkillConfig : null;

        if (skillConfig != null)
        {
            // Ưu tiên lấy Active Skill hoặc Normal Attack
            var active = skillConfig.UltimateSkill;
            var normal = skillConfig.NormalAttack;

            Sprite skillSprite = (active != null && active.icon != null) ? active.icon : (normal != null ? normal.icon : null);
            string skillName = (active != null && !string.IsNullOrEmpty(active.skillName)) 
                ? active.skillName 
                : (normal != null ? normal.skillName : "Skill");

            cachedOriginalSkillName = skillName;

            if (skillIconImage != null)
            {
                if (skillSprite != null)
                {
                    skillIconImage.sprite = skillSprite;
                    skillIconImage.color = Color.white;
                    skillIconImage.enabled = true;
                }
                else
                {
                    skillIconImage.color = new Color(1f, 1f, 1f, 0.6f);
                }
            }

            if (skillNameText != null)
            {
                skillNameText.text = cachedOriginalSkillName;
            }

            if (skillBorderUI != null)
            {
                bool isNormal = (active == null && normal != null);
                skillBorderUI.SetButtonType(isNormal ? CombatActionButtonType.NormalAttack : CombatActionButtonType.ActiveSkill);
            }
        }
        else
        {
            cachedOriginalSkillName = "Skill";
            if (skillNameText != null)
            {
                skillNameText.text = cachedOriginalSkillName;
            }
            if (skillBorderUI != null)
            {
                skillBorderUI.SetButtonType(CombatActionButtonType.ActiveSkill);
            }
        }
    }

    private void UpdateBarsDisplay()
    {
        if (CombatController != null && CombatController.RuntimeStats != null)
        {
            var r = CombatController.RuntimeStats;
            targetHpFill = r.MaxHp > 0f ? Mathf.Clamp01(r.CurrentHp / r.MaxHp) : 0f;
            targetShieldFill = r.MaxHp > 0f ? Mathf.Clamp01(r.Shield / r.MaxHp) : 0f;
            targetRageFill = r.MaxRage > 0f ? Mathf.Clamp01(r.CurrentRage / r.MaxRage) : 0f;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = r.IsDead ? 0.4f : 1f;
            }
        }
        else
        {
            // Mặc định đầy máu, 0 khiên giáp và 0 nộ
            targetHpFill = 1f;
            targetShieldFill = 0f;
            targetRageFill = 0f;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
            }
        }

        // Đặt ngay giá trị ban đầu để không bị nhảy giật
        if (hpBarFill != null) hpBarFill.fillAmount = targetHpFill;
        if (shieldBarFill != null) shieldBarFill.fillAmount = targetShieldFill;
        if (rageBarFill != null) rageBarFill.fillAmount = targetRageFill;
    }

    private void SubscribeCombatEvents()
    {
        if (CombatController == null) return;

        CombatController.OnHpChanged += HandleHpChanged;
        CombatController.OnShieldChanged += HandleShieldChanged;
        CombatController.OnRageChanged += HandleRageChanged;
        CombatController.OnUltimateReady += HandleUltimateReady;
        CombatController.OnUltimateUnleashed += HandleUltimateUnleashed;
        CombatController.OnDied += HandleDied;
        CombatController.OnEffectApplied += HandleEffectChanged;
        CombatController.OnEffectRemoved += HandleEffectRemoved;

        if (CombatBattleController.Instance != null)
        {
            CombatBattleController.Instance.OnUltimateRequested += HandleCombatBattleUltimateUpdated;
            CombatBattleController.Instance.OnUltimateExecuted += HandleCombatBattleUltimateUpdated;
            CombatBattleController.Instance.OnUltimateEnded += HandleCombatBattleUltimateUpdated;
        }
    }

    private void UnsubscribeCombatEvents()
    {
        if (CombatController == null) return;

        CombatController.OnHpChanged -= HandleHpChanged;
        CombatController.OnShieldChanged -= HandleShieldChanged;
        CombatController.OnRageChanged -= HandleRageChanged;
        CombatController.OnUltimateReady -= HandleUltimateReady;
        CombatController.OnUltimateUnleashed -= HandleUltimateUnleashed;
        CombatController.OnDied -= HandleDied;
        CombatController.OnEffectApplied -= HandleEffectChanged;
        CombatController.OnEffectRemoved -= HandleEffectRemoved;

        if (CombatBattleController.Instance != null)
        {
            CombatBattleController.Instance.OnUltimateRequested -= HandleCombatBattleUltimateUpdated;
            CombatBattleController.Instance.OnUltimateExecuted -= HandleCombatBattleUltimateUpdated;
            CombatBattleController.Instance.OnUltimateEnded -= HandleCombatBattleUltimateUpdated;
        }
    }

    private void HandleCombatBattleUltimateUpdated(HeroCombatController hero)
    {
        if (hero == CombatController)
        {
            bool isQueuedInBattle = CombatBattleController.Instance != null && CombatBattleController.Instance.IsUltimateQueued(CombatController);
            bool isCastingThisHero = CombatBattleController.Instance != null && CombatBattleController.Instance.IsExecutingUltimate && CombatBattleController.Instance.CurrentUltimateCaster == CombatController;
            if (!isQueuedInBattle && !isCastingThisHero)
            {
                isQueuedState = false;
                queuedVisualTimer = 0f;
                ResetVisuals();
            }
            UpdateSkillAvailability();
        }
    }

    private void HandleHpChanged(float currentHp, float maxHp)
    {
        targetHpFill = maxHp > 0f ? Mathf.Clamp01(currentHp / maxHp) : 0f;
    }

    private void HandleShieldChanged(float currentShield)
    {
        if (CombatController != null && CombatController.RuntimeStats != null && CombatController.RuntimeStats.MaxHp > 0f)
        {
            targetShieldFill = Mathf.Clamp01(currentShield / CombatController.RuntimeStats.MaxHp);
        }
        else
        {
            targetShieldFill = 0f;
        }
    }

    private void HandleRageChanged(float currentRage, float maxRage)
    {
        targetRageFill = maxRage > 0f ? Mathf.Clamp01(currentRage / maxRage) : 0f;
        UpdateSkillAvailability();
    }

    private void HandleUltimateReady()
    {
        UpdateSkillAvailability();
    }

    private void HandleUltimateUnleashed(HeroCombatController hero)
    {
        isQueuedState = false;
        queuedVisualTimer = 0f;
        clickFlashTimer = 0f;
        ResetVisuals();
        UpdateSkillAvailability();
    }

    private void HandleEffectChanged(BaseStatusEffect effect, HeroCombatController caster)
    {
        UpdateSkillAvailability();
    }

    private void HandleEffectRemoved(BaseStatusEffect effect)
    {
        UpdateSkillAvailability();
    }

    private void HandleDied(HeroCombatController hero)
    {
        isQueuedState = false;
        queuedVisualTimer = 0f;
        targetHpFill = 0f;
        targetShieldFill = 0f;
        if (shieldBarFill != null)
        {
            shieldBarFill.fillAmount = 0f;
        }
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0.4f;
        }
        ResetVisuals();
        UpdateSkillAvailability();
    }

    /// <summary>
    /// Cập nhật trạng thái có thể thi triển chiêu hay chưa lên lớp phủ (Skill/Image) và nút bấm.
    /// </summary>
    public void UpdateSkillAvailability()
    {
        bool wasReady = isUltimateReady;

        if (CombatController != null && CombatController.RuntimeStats != null)
        {
            var r = CombatController.RuntimeStats;
            bool isStunned = CombatController.IsStunned || !CombatController.CanAct;
            bool canCast = CombatController.CanUnleashUltimate && !r.IsDead && !isStunned;
            float rageRatio = r.MaxRage > 0f ? Mathf.Clamp01(r.CurrentRage / r.MaxRage) : 0f;

            // Khi bị Choáng: Khóa kín 100% nút kỹ năng (targetLockFill = 1)
            // Khi nộ đầy & không bị choáng: targetLockFill = 0 (mở khóa hoàn toàn)
            // Khi nộ chưa đầy: targetLockFill = phần còn thiếu (1 - rageRatio)
            if (isStunned)
            {
                targetLockFill = 1f;
            }
            else
            {
                targetLockFill = canCast ? 0f : (1f - rageRatio);
            }

            if (skillLockOverlay != null)
            {
                if (skillLockOverlay.type != Image.Type.Filled)
                {
                    skillLockOverlay.enabled = !canCast;
                }
                else
                {
                    skillLockOverlay.enabled = targetLockFill > 0.005f;
                }
            }

            if (skillButton != null)
            {
                // Luôn giữ interactable = true (miễn là Tướng chưa chết) để nhận sự kiện click và phản hồi
                skillButton.interactable = !r.IsDead;
            }

            isUltimateReady = canCast;
        }
        else
        {
            targetLockFill = 1f;
            if (skillLockOverlay != null)
            {
                if (skillLockOverlay.type == Image.Type.Filled)
                {
                    skillLockOverlay.fillAmount = 1f;
                }
                skillLockOverlay.enabled = true;
            }

            if (skillButton != null)
            {
                skillButton.interactable = true;
            }

            isUltimateReady = false;
        }

        bool isQueuedInBattle = CombatBattleController.Instance != null && CombatBattleController.Instance.IsUltimateQueued(CombatController);
        bool isCastingThisHero = CombatBattleController.Instance != null && CombatBattleController.Instance.IsExecutingUltimate && CombatBattleController.Instance.CurrentUltimateCaster == CombatController;
        bool isQueued = isQueuedState || isQueuedInBattle || isCastingThisHero || (queuedVisualTimer > 0f);

        if (ultimateReadyIndicator != null)
        {
            ultimateReadyIndicator.SetActive(isUltimateReady || isQueued);
        }

        if (skillNameText != null)
        {
            skillNameText.text = cachedOriginalSkillName;
        }

        if (skillBorderUI != null)
        {
            if (CombatController != null && (CombatController.IsStunned || !CombatController.CanAct || (CombatController.RuntimeStats != null && CombatController.RuntimeStats.IsDead)))
            {
                skillBorderUI.SetState(CombatActionButtonState.Disabled);
            }
            else if (isQueued)
            {
                skillBorderUI.SetState(CombatActionButtonState.Selected);
            }
            else if (isUltimateReady)
            {
                skillBorderUI.SetState(CombatActionButtonState.Ready);
            }
            else
            {
                skillBorderUI.SetState(CombatActionButtonState.Normal);
            }
        }

        if (!isUltimateReady && !isQueued)
        {
            ResetVisuals();
        }
    }

    /// <summary>
    /// Ghi nhớ các thông số màu sắc ban đầu để hoàn nguyên khi xả chiêu xong.
    /// </summary>
    private void CacheOriginalVisuals()
    {
        if (borderImage != null)
        {
            originalBorderColor = borderImage.color;
        }

        if (rageBarFill != null)
        {
            originalRageBarColor = rageBarFill.color;
        }

        if (skillNameText != null)
        {
            originalSkillTextColor = skillNameText.color;
        }

        if (skillButton != null && skillButton.image != null)
        {
            originalSkillButtonColor = skillButton.image.color;
        }

        if (avatarFrameImage != null)
        {
            originalAvatarFrameColor = avatarFrameImage.color;
        }

        if (skillLockOverlay != null)
        {
            originalSkillLockColor = skillLockOverlay.color;
        }
    }

    /// <summary>
    /// Hoàn nguyên lại toàn bộ màu sắc và hiệu ứng của các phần tử UI về trạng thái bình thường.
    /// </summary>
    private void ResetVisuals()
    {
        if (borderMaterialInstance != null)
        {
            borderMaterialInstance.SetFloat(ShaderProp_EffectMode, 0f);
            borderMaterialInstance.SetFloat(ShaderProp_FlashIntensity, 0f);
        }

        if (borderImage != null)
        {
            borderImage.color = originalBorderColor;
            borderImage.transform.localRotation = Quaternion.identity;
        }

        if (skillIconImage != null)
        {
            skillIconImage.color = Color.white;
        }

        if (skillButton != null && skillButton.image != null)
        {
            skillButton.image.color = originalSkillButtonColor;
        }

        if (skillLockOverlay != null)
        {
            skillLockOverlay.color = originalSkillLockColor;
        }

        if (avatarFrameImage != null)
        {
            avatarFrameImage.color = originalAvatarFrameColor;
        }

        if (avatarImage != null)
        {
            avatarImage.color = Color.white;
        }

        if (rageBarFill != null)
        {
            rageBarFill.color = originalRageBarColor;
        }

        if (skillNameText != null)
        {
            skillNameText.color = originalSkillTextColor;
            skillNameText.text = cachedOriginalSkillName;
        }

        if (ultimateReadyIndicator != null)
        {
            ultimateReadyIndicator.SetActive(false);
        }

        if (skillBorderUI != null)
        {
            skillBorderUI.SetState(CombatActionButtonState.Normal);
        }

        isQueuedState = false;
        queuedVisualTimer = 0f;
        clickFlashTimer = 0f;
    }

    /// <summary>
    /// Cập nhật hiệu ứng màu sắc cho Khung Viền và Thanh Nộ (hoàn toàn không co giãn scale hay đổi text):
    /// - Khi QUEUED (đã bấm chiêu, đang chờ xả): Khung viền nháy sáng màu Vàng Rực liên tục và thanh nộ chớp sáng cực nhanh.
    /// - Khi READY (đủ 100 nộ, chưa bấm): Khung viền đổi màu liên tục theo vòng tuần hoàn quang phổ êm dịu, thanh nộ nháy sáng.
    /// - Khi NORMAL: Khung viền và thanh nộ ở màu sắc gốc.
    /// </summary>
    private void UpdateUltimateReadyVisuals()
    {
        if (!enableUltimateReadyEffects) return;

        bool isQueuedInBattle = CombatBattleController.Instance != null && CombatBattleController.Instance.IsUltimateQueued(CombatController);
        bool isCastingThisHero = CombatBattleController.Instance != null && CombatBattleController.Instance.IsExecutingUltimate && CombatBattleController.Instance.CurrentUltimateCaster == CombatController;
        bool isQueued = isQueuedState || isQueuedInBattle || isCastingThisHero || (queuedVisualTimer > 0f);

        float flashRatio = clickFlashTimer > 0f ? Mathf.Clamp01(clickFlashTimer / CLICK_FLASH_DURATION) : 0f;

        if (borderMaterialInstance != null)
        {
            borderMaterialInstance.SetFloat(ShaderProp_FlashIntensity, flashRatio);
        }

        if (isQueued)
        {
            // ══════════════════════════════════════════════════════════════
            // ĐÃ BẤM TUYỆT KỸ, ĐANG CHỜ TỚI LƯỢT XẢ (QUEUED / ARMED)
            // 1. Chớp trắng tức thì (Click Flash) khi vừa nhấn chuột
            // 2. UI Shader (Mode 2): Vòng xoáy Lửa Vàng Kim cuộn trào & Tia quét sạc điện năng lượng
            // 3. Khung viền (Border) xoay tít tốc độ cao (-240°/s) tạo hiệu ứng động cơ ma pháp
            // 4. Icon Kỹ Năng và Nền nút phát sáng tâm Vàng Kim rực rỡ
            // 5. Lớp phủ phát quang năng lượng trực tiếp trên nút chiêu (Glow Aura Overlay)
            // 6. Khung Avatar Tướng hóa Vàng Kim chói lọi (chốt tướng xuất chiêu)
            // 7. Thanh Nộ nháy chớp liên tục cực nhanh (14Hz Strobe)
            // ══════════════════════════════════════════════════════════════

            float corePulse = (Mathf.Sin(Time.time * 9f) + 1f) * 0.5f;

            if (borderMaterialInstance != null)
            {
                borderMaterialInstance.SetFloat(ShaderProp_EffectMode, 2f);
            }

            if (borderImage != null)
            {
                borderImage.transform.Rotate(0f, 0f, -240f * Time.deltaTime);
                borderImage.color = Color.Lerp(new Color(1f, 0.98f, 0.2f, 1f), new Color(1f, 0.45f, 0.05f, 1f), corePulse);
            }

            if (skillIconImage != null)
            {
                Color iconGlow = Color.Lerp(Color.white, new Color(1f, 0.88f, 0.35f, 1f), corePulse);
                skillIconImage.color = flashRatio > 0f ? Color.white : iconGlow;
            }

            if (skillButton != null && skillButton.image != null)
            {
                Color coreColor = Color.Lerp(new Color(1f, 0.92f, 0.35f, 1f), new Color(1f, 0.65f, 0.1f, 1f), corePulse);
                skillButton.image.color = flashRatio > 0f ? Color.white : coreColor;
            }

            if (skillLockOverlay != null)
            {
                skillLockOverlay.enabled = true;
                float auraAlpha = Mathf.Lerp(0.2f, 0.45f, corePulse);
                skillLockOverlay.color = flashRatio > 0f ? new Color(1f, 1f, 1f, 0.85f) : new Color(1f, 0.85f, 0.2f, auraAlpha);
                if (skillLockOverlay.type == Image.Type.Filled) skillLockOverlay.fillAmount = 1f;
            }

            if (avatarFrameImage != null)
            {
                avatarFrameImage.color = Color.Lerp(new Color(1f, 0.85f, 0.2f, 1f), new Color(1f, 0.5f, 0.1f, 1f), corePulse);
            }

            if (avatarImage != null)
            {
                avatarImage.color = Color.Lerp(Color.white, new Color(1f, 0.95f, 0.75f, 1f), corePulse);
            }

            if (rageBarFill != null)
            {
                float rageFlash = (Mathf.Sin(Time.time * 14f * Mathf.PI * 2f) + 1f) * 0.5f;
                rageBarFill.color = Color.Lerp(originalRageBarColor, Color.white, rageFlash);
            }

            if (ultimateReadyIndicator != null && !ultimateReadyIndicator.activeSelf)
            {
                ultimateReadyIndicator.SetActive(true);
            }
        }
        else if (isUltimateReady)
        {
            // ══════════════════════════════════════════════════════════════
            // ĐỦ 100 NỘ, CHỜ NGƯỜI CHƠI BẤM (READY)
            // UI Shader (Mode 1): Hào quang quang phổ cầu vồng êm dịu, viền KHÔNG xoay
            // ══════════════════════════════════════════════════════════════

            if (borderMaterialInstance != null)
            {
                borderMaterialInstance.SetFloat(ShaderProp_EffectMode, 1f);
            }

            if (borderImage != null)
            {
                borderImage.transform.localRotation = Quaternion.identity;
                borderImage.color = Color.white;
            }

            if (skillIconImage != null)
            {
                skillIconImage.color = Color.white;
            }

            if (skillButton != null && skillButton.image != null)
            {
                skillButton.image.color = originalSkillButtonColor;
            }

            if (skillLockOverlay != null)
            {
                skillLockOverlay.color = originalSkillLockColor;
                if (skillLockOverlay.type != Image.Type.Filled) skillLockOverlay.enabled = false;
            }

            if (avatarFrameImage != null)
            {
                avatarFrameImage.color = originalAvatarFrameColor;
            }

            if (avatarImage != null)
            {
                avatarImage.color = Color.white;
            }

            if (rageBarFill != null)
            {
                float flash = (Mathf.Sin(Time.time * rageFlashSpeed * Mathf.PI * 2f) + 1f) * 0.5f;
                rageBarFill.color = Color.Lerp(originalRageBarColor, rageFlashColor, flash);
            }

            if (ultimateReadyIndicator != null && !ultimateReadyIndicator.activeSelf)
            {
                ultimateReadyIndicator.SetActive(true);
            }
        }
        else
        {
            ResetVisuals();
        }
    }
}

/// <summary>
/// Trigger phụ trợ gắn trực tiếp vào nút Kỹ Năng để bắt các sự kiện chuột từ EventSystem
/// (đảm bảo phản hồi hover, down và click 100% không phụ thuộc vào trạng thái Button nội bộ).
/// </summary>
public class HeroSkillClickTrigger : MonoBehaviour, IPointerClickHandler, IPointerDownHandler, IPointerEnterHandler
{
    [HideInInspector] public HeroDetailUI owner;

    public void OnPointerEnter(PointerEventData eventData)
    {
        Debug.Log($"👀 [MOUSE HOVER] Con trỏ chuột vừa rê vào nút Kỹ Năng của 【{owner?.Stats?.HeroName ?? gameObject.name}】");
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        Debug.Log($"👇 [MOUSE DOWN] Chuột vừa nhấn xuống nút Kỹ Năng của 【{owner?.Stats?.HeroName ?? gameObject.name}】!");
        if (owner != null)
        {
            owner.OnSkillButtonClicked();
        }
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        Debug.Log($"🎯 [POINTER CLICK] EventSystem kích hoạt Click trực tiếp trên nút Kỹ Năng của 【{owner?.Stats?.HeroName ?? gameObject.name}】!");
        if (owner != null)
        {
            owner.OnSkillButtonClicked();
        }
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
