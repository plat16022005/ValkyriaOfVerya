using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View / VFX / Particle] Hiệu ứng chọn mục tiêu: reticle nhiều lớp đồng tâm đứng dọc, luôn hướng về Camera.
/// <para>
/// Hỗ trợ <b>nhiều mục tiêu cùng lúc</b> thông qua <see cref="AttachToTargetsWithStatus"/>: tự clone thêm instance theo pool.
/// Mỗi instance theo dõi một mục tiêu riêng trong <c>LateUpdate</c>.
/// </para>
/// <para>
/// - <b>Mục tiêu bị chọn (Affected/Selected):</b> Reticle phóng to thu nhỏ liên tục (pulsing).
/// - <b>Mục tiêu có thể chọn (Selectable):</b> Reticle giữ kích thước tĩnh bình thường.
/// </para>
/// <para>5 lớp ParticleSystem (child): 1_OuterTicks, 2_DashedRing, 3_Brackets, 4_CoreRing, 5_Pointers.</para>
/// </summary>
public class TargetReticleParticleVfx : MonoBehaviour
{
    [Header("── Particle Layers ──────────────────────────────")]
    [Tooltip("Các lớp reticle (tự tìm theo tên child nếu để trống)")]
    [SerializeField] private ParticleSystem[] layers;

    [Header("── Vị Trí & Kích Thước ──────────────────────────")]
    [Tooltip("Độ lệch so với vị trí thân (Chest) của mục tiêu.")]
    [SerializeField] private Vector3 bodyOffset = Vector3.zero;

    [Tooltip("Hệ số kích thước chuẩn của reticle")]
    [SerializeField] private float reticleScale = 1.0f;

    [Header("── Hiệu Ứng Phóng To Thu Nhỏ (Pulsing) ──────────")]
    [Tooltip("Tốc độ dao động phóng to thu nhỏ liên tục khi mục tiêu bị chọn")]
    [SerializeField] private float pulseSpeed = 6.0f;

    [Tooltip("Biên độ phóng to thu nhỏ (VD: 0.22 = dao động trong khoảng ±22%)")]
    [SerializeField] private float pulseAmplitude = 0.22f;

    // ── Pool cho multi-target ────────────────────────────────────────────────
    // Chỉ instance gốc (root) dùng pool; các bản clone không có pool riêng.
    private readonly List<TargetReticleParticleVfx> pool = new List<TargetReticleParticleVfx>();
    private bool isPoolRoot = true; // false nếu là bản clone

    private static readonly string[] LayerNames =
    {
        "1_OuterTicks", "2_DashedRing", "3_Brackets", "4_CoreRing", "5_Pointers"
    };

    private HeroCombatController currentHero;
    private CharacterSockets currentSockets;
    private bool isShowing;
    private bool isPulsing;

    public HeroCombatController CurrentHero => currentHero;
    public bool IsShowing => isShowing;
    public bool IsPulsing => isPulsing;

    private void Awake()
    {
        AutoFindLayers();
        transform.localScale = Vector3.one * reticleScale;
    }

    [ContextMenu("⚡ Tự Động Tìm Các Lớp Particle")]
    public void AutoFindLayers()
    {
        if (layers == null || layers.Length == 0)
        {
            layers = new ParticleSystem[LayerNames.Length];
            for (int i = 0; i < LayerNames.Length; i++)
            {
                var child = transform.Find(LayerNames[i]);
                if (child != null) layers[i] = child.GetComponent<ParticleSystem>();
            }
        }

        // Đảm bảo chế độ ScalingMode là Hierarchy để billboard co giãn mượt mà theo transform.localScale
        if (layers != null)
        {
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i] != null)
                {
                    var main = layers[i].main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
            }
        }
    }

    private void LateUpdate()
    {
        if (!isShowing || currentHero == null) return;
        UpdatePosition();
        UpdateScale();
    }

    // ── GẮN RETICLE CHO MỘT MỤC TIÊU ──────────────────────────────────────────

    /// <summary>Gắn và hiển thị reticle lên MỘT mục tiêu.</summary>
    public void AttachToHero(HeroCombatController hero, bool isPulsing = false)
    {
        if (hero == null) { Hide(true); return; }

        currentHero    = hero;
        currentSockets = hero.GetComponent<CharacterSockets>();
        this.isPulsing = isPulsing;

        UpdatePosition();
        UpdateScale();
        gameObject.SetActive(true);
        isShowing = true;

        foreach (var ps in layers)
        {
            if (ps == null) continue;
            ps.Clear();
            ps.Play(true);
        }
    }

    public void AttachToHero(HeroCombatController hero)
    {
        AttachToHero(hero, isPulsing: false);
    }

    // ── GẮN RETICLE CHO NHIỀU MỤC TIÊU VỚI TRẠNG THÁI KHÁC NHAU ───────────────

    /// <summary>
    /// Hiển thị reticle lên toàn bộ danh sách <paramref name="selectableTargets"/>.
    /// Những mục tiêu nằm trong <paramref name="affectedTargets"/> sẽ có hiệu ứng phóng to thu nhỏ liên tục (pulsing).
    /// Các mục tiêu còn lại chỉ gắn reticle ở kích thước tĩnh.
    /// </summary>
    public void AttachToTargetsWithStatus(
        List<HeroCombatController> selectableTargets,
        ICollection<HeroCombatController> affectedTargets)
    {
        if (!isPoolRoot) { Debug.LogWarning("[Reticle] Chỉ gọi AttachToTargetsWithStatus trên root instance!"); return; }

        // Ẩn hết pool trước khi cấp lại
        HideAllPool();

        if (selectableTargets == null || selectableTargets.Count == 0)
        {
            Hide(true);
            return;
        }

        // Đảm bảo pool đủ số lượng
        EnsurePoolSize(selectableTargets.Count);

        for (int i = 0; i < selectableTargets.Count; i++)
        {
            var target = selectableTargets[i];
            if (target == null || target.IsDead) continue;

            TargetReticleParticleVfx inst = (i == 0) ? this : pool[i - 1];
            bool affected = affectedTargets != null && affectedTargets.Contains(target);
            inst.AttachToHero(target, isPulsing: affected);
        }
    }

    /// <summary>
    /// Cập nhật nhanh trạng thái pulsing (phóng to thu nhỏ) cho các reticle đang hiển thị
    /// khi người chơi chuyển mục tiêu chính, không làm gián đoạn hay reset hạt.
    /// </summary>
    public void UpdateAffectedStatus(ICollection<HeroCombatController> affectedTargets)
    {
        if (!isPoolRoot) return;

        if (isShowing && currentHero != null)
        {
            SetPulsing(affectedTargets != null && affectedTargets.Contains(currentHero));
        }

        foreach (var clone in pool)
        {
            if (clone != null && clone.isShowing && clone.currentHero != null)
            {
                clone.SetPulsing(affectedTargets != null && affectedTargets.Contains(clone.currentHero));
            }
        }
    }

    /// <summary>Bật / tắt hiệu ứng phóng to thu nhỏ liên tục cho reticle này.</summary>
    public void SetPulsing(bool pulsing)
    {
        isPulsing = pulsing;
        if (!isPulsing)
        {
            transform.localScale = Vector3.one * reticleScale;
        }
    }

    /// <summary>
    /// Hiển thị reticle lên tất cả mục tiêu trong danh sách (tất cả đều pulsing).
    /// Giữ lại để tương thích ngược.
    /// </summary>
    public void AttachToTargets(List<HeroCombatController> targets)
    {
        AttachToTargetsWithStatus(targets, targets != null ? new HashSet<HeroCombatController>(targets) : null);
    }

    /// <summary>Ẩn tất cả (bao gồm root + pool).</summary>
    public void HideAll(bool immediate = true)
    {
        if (!isPoolRoot) { Hide(immediate); return; }

        Hide(immediate);
        HideAllPool(immediate);
    }

    // ── PRIVATE ──────────────────────────────────────────────────────────────

    /// <summary>Ẩn reticle đơn lẻ này.</summary>
    public void Hide(bool immediate = true)
    {
        isShowing      = false;
        isPulsing      = false;
        currentHero    = null;
        currentSockets = null;
        transform.localScale = Vector3.one * reticleScale;

        foreach (var ps in layers)
        {
            if (ps == null) continue;
            ps.Stop(true, immediate
                ? ParticleSystemStopBehavior.StopEmittingAndClear
                : ParticleSystemStopBehavior.StopEmitting);
        }

        if (immediate) gameObject.SetActive(false);
    }

    private void HideAllPool(bool immediate = true)
    {
        foreach (var clone in pool)
        {
            if (clone != null) clone.Hide(immediate);
        }
    }

    /// <summary>Đảm bảo pool có đủ (count - 1) bản clone (root cover target[0]).</summary>
    private void EnsurePoolSize(int totalCount)
    {
        int needed = totalCount - 1; // root dùng cho target[0]
        while (pool.Count < needed)
        {
            var clone = Instantiate(this, transform.parent);
            clone.isPoolRoot = false;
            clone.isPulsing = false;
            clone.AutoFindLayers();
            clone.transform.localScale = Vector3.one * reticleScale;
            clone.gameObject.SetActive(false);
            pool.Add(clone);
        }
    }

    private void UpdatePosition()
    {
        Vector3 pos = currentSockets != null
            ? currentSockets.ChestPosition
            : currentHero.transform.position + Vector3.up * 1.0f;
        transform.position = pos + bodyOffset;
    }

    private void UpdateScale()
    {
        if (isPulsing)
        {
            float factor = 1.0f + pulseAmplitude * Mathf.Sin(Time.unscaledTime * pulseSpeed);
            transform.localScale = Vector3.one * (reticleScale * factor);
        }
        else
        {
            transform.localScale = Vector3.one * reticleScale;
        }
    }

    private void OnDestroy()
    {
        // Dọn pool khi root bị destroy
        if (isPoolRoot)
        {
            foreach (var clone in pool)
            {
                if (clone != null) Destroy(clone.gameObject);
            }
            pool.Clear();
        }
    }
}
