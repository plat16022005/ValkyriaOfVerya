using UnityEngine;

/// <summary>
/// [View / VFX / Particle] Quản lý hiệu ứng chỉ định lượt bằng Particle System chuẩn URP.
/// <para>
/// 1. Vòng tròn ma pháp dưới chân (Ground Ring): Dùng ParticleSystem HorizontalBillboard (nằm phẳng trên mặt đất),
///    tự động xoay vòng và phát sáng.
/// 2. Hạt hào quang bốc lên (Ground Rising Motes): Các hạt bụi sáng li ti bay từ sàn lên thân nhân vật.
/// 3. Mũi tên chỉ xuống trên đầu (Head Arrow): Dùng ParticleSystem Billboard (luôn hướng về Camera),
///    nhấp nhô chỉ định rõ ràng nhân vật đang trong lượt.
/// 4. Đổi màu linh hoạt theo Phe: Phe Ta (Cyan/Gold HDR) và Phe Địch (Đỏ/Cam HDR) trực tiếp qua MainModule.startColor.
/// </para>
/// </summary>
public class TurnIndicatorParticleVfx : MonoBehaviour
{
    [Header("── Particle Systems ─────────────────────────────")]
    [Tooltip("Particle vòng tròn xoay dưới sàn")]
    [SerializeField] private ParticleSystem groundRingPs;

    [Tooltip("Particle mũi tên chỉ xuống trên đầu")]
    [SerializeField] private ParticleSystem headArrowPs;

    [Tooltip("Particle hào quang/tia sáng li ti bay từ chân lên (tùy chọn)")]
    [SerializeField] private ParticleSystem groundSparksPs;

    [Header("── Màu Sắc Theo Phe (Team HDR Colors) ───────────")]
    [Tooltip("Màu phát sáng HDR của Tướng Phe Ta (Mặc định: Cyan sáng)")]
    [ColorUsage(true, true)]
    [SerializeField] private Color allyColor = new Color(0.0f, 0.95f, 1.0f, 1.0f) * 1.5f;

    [Tooltip("Màu phát sáng HDR của Tướng Phe Địch (Mặc định: Đỏ cam rực lửa)")]
    [ColorUsage(true, true)]
    [SerializeField] private Color enemyColor = new Color(1.0f, 0.25f, 0.15f, 1.0f) * 1.5f;

    [Header("── Độ Cao & Vị Trí (Offsets) ──────────────────────")]
    [Tooltip("Khoảng cách nâng nhẹ vòng chân khỏi mặt sàn (tránh Z-fighting)")]
    [SerializeField] private float groundHeightOffset = 0.02f;

    [Tooltip("Khoảng cách mũi tên lơ lửng phía trên đỉnh đầu nhân vật (đơn vị: mét)")]
    [Range(0.2f, 1.5f)]
    [SerializeField] private float headHeightOffset = 0.7f;

    public float HeadHeightOffset
    {
        get => headHeightOffset;
        set => headHeightOffset = value;
    }

    [Header("── Ưu Tiên Hiển Thị (Always On Top) ───────────")]
    [Tooltip("Bật: Luôn hiển thị trên cùng (ZTest Always + SortingOrder cao), không bao giờ bị bất kỳ model 3D (vũ khí, tóc, quái vật, tướng đứng trước) che khuất.")]
    [SerializeField] private bool alwaysOnTop = true;

    [Tooltip("Thứ tự ưu tiên vẽ (Sorting Order) của Particle (mặc định: 100)")]
    [SerializeField] private int sortingOrder = 100;

    private HeroCombatController currentHero;
    private CharacterSockets currentSockets;
    private bool isEmitting = false;

    private void Awake()
    {
        AutoFindParticles();
        ApplyAlwaysOnTop();
    }

    /// <summary>
    /// Thiết lập cấu hình hiển thị:
    /// - Vòng chân (Ground Ring): Render theo độ sâu tiêu chuẩn (ZTest LEqual) dưới mặt sàn để nhân vật đứng tự nhiên LÊN TRÊN vòng, không bị đè lên chân/giày.
    /// - Mũi tên đỉnh đầu (Head Arrow): Ưu tiên hiển thị trên cùng (ZTest Always + SortingOrder cao) để không bị tướng khác đứng trước che khuất.
    /// </summary>
    [ContextMenu("🌟 Cập Nhật Thứ Tự Hiển Thị Render")]
    public void ApplyAlwaysOnTop()
    {
        // 1. Vòng chân & bụi sáng: Render bình thường dưới đất
        ConfigureRenderer(groundRingPs, 0, 0f);
        ConfigureRenderer(groundSparksPs, 1, -10f);

        // 2. Mũi tên đỉnh đầu: Ưu tiên trên cùng nếu bật alwaysOnTop
        if (alwaysOnTop)
        {
            ConfigureRenderer(headArrowPs, sortingOrder, -100f);
        }
        else
        {
            ConfigureRenderer(headArrowPs, 0, 0f);
        }
    }

    private void ConfigureRenderer(ParticleSystem ps, int order, float fudge)
    {
        if (ps == null) return;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        if (renderer == null) return;

        renderer.sortingOrder = order;
        renderer.sortingFudge = fudge;
    }

    private void LateUpdate()
    {
        if (!isEmitting || currentHero == null) return;

        // Bám sát theo nhân vật nếu nhân vật di chuyển / lướt
        UpdateTransformPositions();
    }

    [ContextMenu("⚡ Tự Động Tìm Particle Trong Hierarchy")]
    public void AutoFindParticles()
    {
        if (groundRingPs == null && transform.Find("1_GroundRing") != null)
        {
            groundRingPs = transform.Find("1_GroundRing").GetComponent<ParticleSystem>();
        }
        if (headArrowPs == null && transform.Find("2_HeadArrow") != null)
        {
            headArrowPs = transform.Find("2_HeadArrow").GetComponent<ParticleSystem>();
        }
        if (groundSparksPs == null && transform.Find("3_GroundSparks") != null)
        {
            groundSparksPs = transform.Find("3_GroundSparks").GetComponent<ParticleSystem>();
        }
    }

    /// <summary>
    /// Gắn và phát hiệu ứng chỉ định lượt vào Tướng đang hành động.
    /// </summary>
    public void AttachToHero(HeroCombatController hero)
    {
        if (hero == null)
        {
            Hide();
            return;
        }

        currentHero = hero;
        currentSockets = hero.GetComponent<CharacterSockets>();

        // 1. Cập nhật vị trí
        UpdateTransformPositions();

        // 2. Đổi màu Particle theo Phe
        Color teamColor = (hero.Team == TeamSide.Ally) ? allyColor : enemyColor;
        ApplyParticleColor(groundRingPs, teamColor);
        ApplyParticleColor(headArrowPs, teamColor);
        ApplyParticleColor(groundSparksPs, teamColor);

        // 3. Kích hoạt phát hạt
        gameObject.SetActive(true);
        isEmitting = true;

        PlayParticle(groundRingPs);
        PlayParticle(headArrowPs);
        PlayParticle(groundSparksPs);
    }

    /// <summary>
    /// Tắt hiệu ứng khi kết thúc lượt hoặc Tướng tử trận.
    /// </summary>
    public void Hide(bool immediate = false)
    {
        isEmitting = false;
        currentHero = null;
        currentSockets = null;

        var stopBehavior = immediate
            ? ParticleSystemStopBehavior.StopEmittingAndClear
            : ParticleSystemStopBehavior.StopEmitting;

        StopParticle(groundRingPs, stopBehavior);
        StopParticle(headArrowPs, stopBehavior);
        StopParticle(groundSparksPs, stopBehavior);

        if (immediate)
        {
            gameObject.SetActive(false);
        }
    }

    private void UpdateTransformPositions()
    {
        if (currentHero == null) return;

        // Vị trí gốc chân
        Vector3 rootPos = currentSockets != null ? currentSockets.RootPosition : currentHero.transform.position;
        rootPos.y += groundHeightOffset;

        if (groundRingPs != null) groundRingPs.transform.position = rootPos;
        if (groundSparksPs != null) groundSparksPs.transform.position = rootPos;

        // Vị trí đỉnh đầu
        Vector3 headPos = currentSockets != null ? currentSockets.HeadPosition : (rootPos + Vector3.up * 2.0f);
        headPos.y += headHeightOffset;

        if (headArrowPs != null) headArrowPs.transform.position = headPos;
    }

    private void ApplyParticleColor(ParticleSystem ps, Color color)
    {
        if (ps == null) return;
        var main = ps.main;
        main.startColor = color;
    }

    private void PlayParticle(ParticleSystem ps)
    {
        if (ps == null) return;
        ps.Clear();
        ps.Play(true);
    }

    private void StopParticle(ParticleSystem ps, ParticleSystemStopBehavior stopBehavior)
    {
        if (ps == null) return;
        ps.Stop(true, stopBehavior);
    }
}
