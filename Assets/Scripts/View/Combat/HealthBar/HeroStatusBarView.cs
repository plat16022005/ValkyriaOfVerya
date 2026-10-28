using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View / Combat / UI] Quản lý thanh Máu (HP Bar) kết hợp thanh Nộ Khí (Rage Bar) nhỏ gọn ngay bên dưới.
/// <para>
/// Hỗ trợ cả 2 chế độ:
/// 1. Overhead World-Space Canvas: Gắn trên đầu nhân vật, tự động Billboard xoay mặt về Camera.
/// 2. HUD Screen-Space Canvas: Gắn trên giao diện màn hình chiến đấu (thông qua phương thức <see cref="Bind(HeroCombatController)"/>).
/// </para>
/// Các tính năng đồ họa cao cấp:
/// - Vệt đỏ/vàng tụt chậm (Ghost / Ease Bar) tạo cảm giác va đập đòn đánh lực.
/// - Thanh nộ khí trượt mượt mà kèm hiệu ứng nhấp nháy phát sáng (Ultimate Ready Glow) khi đạt >= 100 nộ.
/// - Hỗ trợ Giáp ảo (Shield) nếu nhân vật có khiên chắn.
/// - Tự động mờ dần (Fade Out) khi nhân vật tử trận.
/// </summary>
public class HeroStatusBarView : MonoBehaviour
{
    [Header("── Tham Chiếu Controller ───────────────────────────")]
    [Tooltip("Controller chiến đấu của Tướng. Nếu để trống, script sẽ tự động tìm trên nhân vật cha/cùng cấp")]
    [SerializeField] private HeroCombatController combatController;

    [Header("── Thanh Máu (HP Bar) ──────────────────────────────")]
    [Tooltip("Hình ảnh Fill màu của thanh máu (Image Type: Filled, Fill Method: Horizontal)")]
    [SerializeField] private Image hpFillImage;

    [Tooltip("Hình ảnh vệt trễ tụt chậm (Ghost Bar) màu đỏ gạch/cam/trắng khi bị mất máu")]
    [SerializeField] private Image hpGhostFillImage;

    [Tooltip("Hình ảnh hiển thị Giáp Ảo (Shield) xếp chồng lên thanh máu (Tùy chọn)")]
    [SerializeField] private Image shieldFillImage;

    [Header("── Thanh Nộ Khí Nhỏ (Rage Bar) ─────────────────────")]
    [Tooltip("Hình ảnh Fill của thanh nộ nhỏ bên dưới (Image Type: Filled, Fill Method: Horizontal)")]
    [SerializeField] private Image rageFillImage;

    [Tooltip("Vùng hiệu ứng hào quang phát sáng quanh thanh nộ khi đầy nộ (Rage >= 100)")]
    [SerializeField] private GameObject rageReadyGlow;

    [Header("── Cấu Hình Tự Động Xoay (Billboard) ──────────────")]
    [Tooltip("Tự động xoay mặt Canvas đối diện trực tiếp Camera (Bật khi là World Space Canvas trên đầu nhân vật)")]
    [SerializeField] private bool enableBillboard = true;

    [Tooltip("Độ cao nhích lên so với đầu/ngực nhân vật khi ở chế độ World Space")]
    [SerializeField] private float heightOffset = 0.25f;

    [Header("── Tốc Độ Diễn Hoạt (Easing & Animation) ───────────")]
    [Tooltip("Tốc độ vệt máu trễ tụt theo sau")]
    [SerializeField] private float ghostCatchupSpeed = 2.0f;

    [Tooltip("Thời gian nén trễ trước khi vệt máu phụ bắt đầu tụt (giây)")]
    [SerializeField] private float ghostDelaySeconds = 0.35f;

    [Tooltip("Tốc độ nạp mượt của thanh nộ")]
    [SerializeField] private float rageFillLerpSpeed = 10.0f;

    [Header("── Nhấp Nháy Hào Quang Nộ (Ultimate Glow Pulse) ─────")]
    [Tooltip("Tần số nhấp nháy khi đầy nộ")]
    [SerializeField] private float pulseFrequency = 6.0f;

    [Tooltip("Độ mờ thấp nhất và cao nhất của hiệu ứng nhấp nháy nộ")]
    [SerializeField] private Vector2 pulseAlphaRange = new Vector2(0.35f, 1.0f);

    [Header("── Ưu Tiên Hiển Thị (Always On Top) ──────────────────")]
    [Tooltip("Bật để thanh máu luôn nổi lên trên, không bao giờ bị tóc, vũ khí hoặc mesh nhân vật 3D che")]
    [SerializeField] private bool alwaysOnTop = true;

    [Tooltip("Thứ tự sắp xếp của Canvas (Order In Layer) để vẽ sau các đối tượng 3D")]
    [SerializeField] private int sortingOrder = 500;

    [Tooltip("Material tùy chỉnh bỏ qua Depth Test (Nếu để trống, script sẽ tự động tìm Shader UI/AlwaysOnTop)")]
    [SerializeField] private Material customAlwaysOnTopMaterial;

    private Camera mainCamera;
    private CanvasGroup canvasGroup;
    private Canvas parentCanvas;
    private Coroutine ghostHpCoroutine;
    private CanvasGroup rageGlowCanvasGroup;

    private float targetHpNormalized = 1.0f;
    private float targetRageNormalized = 0.0f;
    private float currentRageNormalized = 0.0f;
    private bool isUltimateReady = false;

    // Cache static dùng chung cho toàn bộ nhân vật nếu dev quên gán thủ công,
    // đảm bảo chỉ Shader.Find() đúng 1 lần và gộp Draw Call (Batching) chứ không tạo rác bộ nhớ.
    private static Material s_sharedFallbackMaterial;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        parentCanvas = GetComponentInParent<Canvas>();

        if (rageReadyGlow != null)
        {
            rageGlowCanvasGroup = rageReadyGlow.GetComponent<CanvasGroup>();
            if (rageGlowCanvasGroup == null)
            {
                rageGlowCanvasGroup = rageReadyGlow.AddComponent<CanvasGroup>();
            }
            rageReadyGlow.SetActive(false);
        }

        ResolveCamera();

        if (combatController == null)
        {
            combatController = GetComponentInParent<HeroCombatController>() ?? GetComponent<HeroCombatController>();
        }

        ApplyAlwaysOnTop();
    }

    private void OnEnable()
    {
        if (combatController != null)
        {
            SubscribeEvents(combatController);
            // Cập nhật giá trị khởi đầu
            RefreshCurrentState();
        }
    }

    private void OnDisable()
    {
        if (combatController != null)
        {
            UnsubscribeEvents(combatController);
        }
        StopAllCoroutines();
    }

    private void LateUpdate()
    {
        // 1. Billboarding: Luôn hướng về Camera góc nhìn chiến trường
        if (enableBillboard && parentCanvas != null && parentCanvas.renderMode == RenderMode.WorldSpace)
        {
            if (mainCamera == null) ResolveCamera();
            if (mainCamera != null)
            {
                transform.rotation = mainCamera.transform.rotation;
            }
        }

        // 2. Diễn hoạt chuyển động mượt mà cho thanh Nộ
        if (rageFillImage != null)
        {
            currentRageNormalized = Mathf.Lerp(currentRageNormalized, targetRageNormalized, Time.deltaTime * rageFillLerpSpeed);
            rageFillImage.fillAmount = currentRageNormalized;
        }

        // 3. Hiệu ứng nhấp nháy phát sáng khi đầy Tuyệt Kỹ (Rage >= 100)
        if (isUltimateReady && rageReadyGlow != null && rageReadyGlow.activeSelf && rageGlowCanvasGroup != null)
        {
            float sineWave = (Mathf.Sin(Time.time * pulseFrequency) + 1f) * 0.5f;
            rageGlowCanvasGroup.alpha = Mathf.Lerp(pulseAlphaRange.x, pulseAlphaRange.y, sineWave);
        }
    }

    /// <summary>
    /// Gán thủ công một HeroCombatController cho StatusBar này (Rất hữu ích khi tạo thanh máu HUD trên UI).
    /// </summary>
    public void Bind(HeroCombatController controller)
    {
        if (combatController != null)
        {
            UnsubscribeEvents(combatController);
        }

        combatController = controller;

        if (combatController != null && isActiveAndEnabled)
        {
            SubscribeEvents(combatController);
            RefreshCurrentState();
        }
    }

    private void SubscribeEvents(HeroCombatController controller)
    {
        controller.OnHpChanged += HandleHpChanged;
        controller.OnRageChanged += HandleRageChanged;
        controller.OnShieldChanged += HandleShieldChanged;
        controller.OnUltimateReady += HandleUltimateReady;
        controller.OnUltimateUnleashed += HandleUltimateUnleashed;
        controller.OnDied += HandleDied;
    }

    private void UnsubscribeEvents(HeroCombatController controller)
    {
        controller.OnHpChanged -= HandleHpChanged;
        controller.OnRageChanged -= HandleRageChanged;
        controller.OnShieldChanged -= HandleShieldChanged;
        controller.OnUltimateReady -= HandleUltimateReady;
        controller.OnUltimateUnleashed -= HandleUltimateUnleashed;
        controller.OnDied -= HandleDied;
    }

    /// <summary>
    /// Đồng bộ lại toàn bộ trạng thái hiện tại từ dữ liệu Tướng.
    /// </summary>
    public void RefreshCurrentState()
    {
        if (combatController == null || combatController.RuntimeStats == null) return;

        var stats = combatController.RuntimeStats;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = stats.IsDead ? 0f : 1f;
        }

        HandleHpChanged(stats.CurrentHp, stats.MaxHp);
        HandleRageChanged(stats.CurrentRage, stats.MaxRage);
        HandleShieldChanged(stats.Shield);
    }

    // ── XỬ LÝ SỰ KIỆN MÁU (HP) ────────────────────────────────────────────────
    private void HandleHpChanged(float currentHp, float maxHp)
    {
        float ratio = maxHp > 0f ? Mathf.Clamp01(currentHp / maxHp) : 0f;
        targetHpNormalized = ratio;

        // Nếu được hồi máu (tăng lên), fill chính và fill ghost đều tăng ngay
        if (hpFillImage != null)
        {
            if (ratio >= hpFillImage.fillAmount)
            {
                hpFillImage.fillAmount = ratio;
                if (hpGhostFillImage != null)
                {
                    hpGhostFillImage.fillAmount = ratio;
                }
            }
            else
            {
                // Bị tụt máu: Fill chính tụt tức thì, Ghost tụt sau đó với độ trễ va đập
                hpFillImage.fillAmount = ratio;

                if (hpGhostFillImage != null)
                {
                    if (ghostHpCoroutine != null) StopCoroutine(ghostHpCoroutine);
                    ghostHpCoroutine = StartCoroutine(AnimateGhostHpRoutine(ratio));
                }
            }
        }
    }

    private IEnumerator AnimateGhostHpRoutine(float targetFill)
    {
        // Chờ một nhịp nhỏ cho mắt người chơi thấy vệt va đập
        yield return new WaitForSeconds(ghostDelaySeconds);

        if (hpGhostFillImage != null)
        {
            while (hpGhostFillImage.fillAmount > targetFill)
            {
                hpGhostFillImage.fillAmount = Mathf.MoveTowards(
                    hpGhostFillImage.fillAmount, 
                    targetFill, 
                    Time.deltaTime * ghostCatchupSpeed);
                yield return null;
            }
            hpGhostFillImage.fillAmount = targetFill;
        }
    }

    // ── XỬ LÝ SỰ KIỆN NỘ KHÍ (RAGE) ───────────────────────────────────────────
    private void HandleRageChanged(float currentRage, float maxRage)
    {
        float ratio = maxRage > 0f ? Mathf.Clamp01(currentRage / maxRage) : 0f;
        targetRageNormalized = ratio;

        bool ready = currentRage >= maxRage;
        SetUltimateReadyVisual(ready);
    }

    private void HandleUltimateReady()
    {
        SetUltimateReadyVisual(true);
    }

    private void HandleUltimateUnleashed(HeroCombatController target)
    {
        SetUltimateReadyVisual(false);
    }

    private void SetUltimateReadyVisual(bool ready)
    {
        isUltimateReady = ready;
        if (rageReadyGlow != null)
        {
            rageReadyGlow.SetActive(ready);
        }
    }

    // ── XỬ LÝ GIÁP ẢO (SHIELD) ────────────────────────────────────────────────
    private void HandleShieldChanged(float currentShield)
    {
        if (shieldFillImage == null || combatController == null || combatController.RuntimeStats == null) return;

        float maxHp = combatController.RuntimeStats.MaxHp;
        if (maxHp <= 0f) return;

        // Giáp ảo hiển thị tỉ lệ theo Max HP
        float shieldRatio = Mathf.Clamp01(currentShield / maxHp);
        shieldFillImage.fillAmount = shieldRatio;
        shieldFillImage.gameObject.SetActive(currentShield > 0f);
    }

    // ── XỬ LÝ TỬ TRẬN ────────────────────────────────────────────────────────
    private void HandleDied(HeroCombatController deadHero)
    {
        StopAllCoroutines();
        StartCoroutine(FadeOutRoutine());
    }

    private IEnumerator FadeOutRoutine()
    {
        if (canvasGroup == null) yield break;

        float startAlpha = canvasGroup.alpha;
        float elapsed = 0f;
        float duration = 0.4f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, elapsed / duration);
            yield return null;
        }

        canvasGroup.alpha = 0f;
    }

    private void ResolveCamera()
    {
        if (Camera.main != null)
        {
            mainCamera = Camera.main;
        }
    }

    /// <summary>
    /// Áp dụng chế độ ưu tiên hiển thị trên cùng (ZTest Always và SortingOrder cao)
    /// để thanh máu không bao giờ bị bất kỳ mesh nhân vật 3D (tóc, vũ khí, hiệu ứng) che khuất.
    /// </summary>
    [ContextMenu("🌟 Kích Hoạt Always On Top (Ưu Tiên Hiển Thị)")]
    public void ApplyAlwaysOnTop()
    {
        if (!alwaysOnTop) return;

        if (parentCanvas == null) parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas != null)
        {
            parentCanvas.overrideSorting = true;
            parentCanvas.sortingOrder = sortingOrder;
        }

        Material mat = customAlwaysOnTopMaterial;
        if (mat == null)
        {
            // Cơ chế dự phòng thông minh: Chỉ tìm và tạo đúng 1 lần duy nhất dùng chung
            if (s_sharedFallbackMaterial == null)
            {
                Shader overlayShader = Shader.Find("UI/AlwaysOnTop");
                if (overlayShader != null)
                {
                    s_sharedFallbackMaterial = new Material(overlayShader) { hideFlags = HideFlags.DontSave };
                }
            }
            mat = s_sharedFallbackMaterial;

            #if UNITY_EDITOR
            if (mat != null)
            {
                Debug.LogWarning($"[HeroStatusBarView] '{name}' chưa được gán 'Custom Always On Top Material' trong Inspector! Hệ thống đã dùng Fallback tự động, bạn nên gán trực tiếp để tối ưu mobile tốt nhất.", this);
            }
            #endif
        }

        if (mat != null)
        {
            Graphic[] allGraphics = GetComponentsInChildren<Graphic>(true);
            foreach (var g in allGraphics)
            {
                g.material = mat;
            }
        }
    }

    // ── CÔNG CỤ TEST NHANH TRONG UNITY INSPECTOR ──────────────────────────────
    #if UNITY_EDITOR
    [ContextMenu("⚡ Test Mất Máu 30%")]
    private void TestDamage()
    {
        float current = hpFillImage != null ? hpFillImage.fillAmount : 1f;
        HandleHpChanged(Mathf.Max(0f, current - 0.3f) * 1000f, 1000f);
    }

    [ContextMenu("💚 Test Hồi Máu 25%")]
    private void TestHeal()
    {
        float current = hpFillImage != null ? hpFillImage.fillAmount : 0f;
        HandleHpChanged(Mathf.Min(1f, current + 0.25f) * 1000f, 1000f);
    }

    [ContextMenu("🔥 Test Tăng Nộ +25")]
    private void TestAddRage()
    {
        float current = targetRageNormalized * 100f;
        HandleRageChanged(Mathf.Min(100f, current + 25f), 100f);
    }

    [ContextMenu("⚡ Test Đầy Nộ (Tuyệt Kỹ Sẵn Sàng)")]
    private void TestFullRage()
    {
        HandleRageChanged(100f, 100f);
    }

    [ContextMenu("💥 Test Xả Tuyệt Kỹ (Hết Nộ)")]
    private void TestConsumeRage()
    {
        HandleRageChanged(0f, 100f);
        SetUltimateReadyVisual(false);
    }
    #endif
}
