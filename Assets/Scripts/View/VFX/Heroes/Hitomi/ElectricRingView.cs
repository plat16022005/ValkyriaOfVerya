using System.Collections;
using UnityEngine;

/// <summary>
/// [View / VFX] Hiệu ứng Vòng Điện (Electric Ring / Lightning Shockwave Ring).
/// - Xuất hiện tại vị trí chân (RootSocket) của Hitomi khi thi triển Chiến Kỹ (Active Skill).
/// - Nở bung mạnh mẽ từ tâm ra ngoài (Shockwave Expansion) bao quanh mặt đất dưới chân nhân vật.
/// - Xoay tròn tốc độ cao và nhấp nháy lôi điện cao thế (High-Voltage Voltage Jitter).
/// - Mờ dần và tan biến mượt mà khi kết thúc đòn tung chiêu.
/// </summary>
public class ElectricRingView : MonoBehaviour
{
    [Header("── 1. Kích Thước & Tốc Độ ───────────────────────────")]
    [Tooltip("Kích thước tối đa của vòng điện (đường kính mét)")]
    [SerializeField] private float targetScale = 2.4f;

    [Tooltip("Thời gian bùng nổ từ tâm ra kích thước tối đa (giây)")]
    [SerializeField] private float expandDuration = 0.2f;

    [Tooltip("Thời gian mờ dần và tan biến vào không khí khi kết thúc clip (giây)")]
    [SerializeField] private float fadeOutDuration = 0.25f;

    [Tooltip("Tốc độ xoay tròn quanh trục thẳng đứng (độ / giây)")]
    [SerializeField] private float rotationSpeed = 120f;

    [Header("── 2. Chất Liệu & Hiệu Ứng Lôi Điện ─────────────────")]
    [Tooltip("Material phát sáng của vòng điện (sử dụng SG_LightningBeam hoặc Mat_ElectricRing_Blue)")]
    [SerializeField] private Material electricRingMaterial;

    [Tooltip("Màu phát sáng lõi sấm sét (Cyan Blue HDR)")]
    [ColorUsage(true, true)]
    [SerializeField] private Color coreColor = new Color(0f, 3.5f, 6.0f, 1f);

    [Tooltip("Màu hào quang điện trường phụ (Electric Aura)")]
    [ColorUsage(true, true)]
    [SerializeField] private Color glowColor = new Color(0f, 1.0f, 3.0f, 1f);

    [Tooltip("Biên độ nhấp nháy điện thế cao áp (Voltage Flicker)")]
    [Range(0f, 0.4f)]
    [SerializeField] private float flickerIntensity = 0.15f;

    [Header("── 3. Quản Lý Vòng Đời ─────────────────────────────")]
    [Tooltip("Thời gian tồn tại tối đa trước khi tự hủy an toàn (giây)")]
    [SerializeField] private float autoDestroyLifetime = 10.0f;

    private Renderer ringRenderer;
    private MaterialPropertyBlock propBlock;
    private Transform followCaster;
    private float groundY;
    private bool isDismissing = false;

    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        propBlock = new MaterialPropertyBlock();
        ringRenderer = GetComponent<Renderer>();

        if (ringRenderer == null)
        {
            SetupProceduralQuad();
        }

        // Đảm bảo mặt phẳng vòng điện luôn nằm ngang trên mặt sàn (XZ plane)
        if (transform.rotation == Quaternion.identity)
        {
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        groundY = transform.position.y;
        transform.localScale = Vector3.zero;
    }

    private void Start()
    {
        StartCoroutine(ElectricRingLifecycleRoutine());
        Destroy(gameObject, autoDestroyLifetime);
    }

    private void Update()
    {
        // 1. Bám sát vị trí chân nhân vật nếu đang di chuyển nhẹ
        if (followCaster != null)
        {
            Vector3 casterPos = followCaster.position;
            transform.position = new Vector3(casterPos.x, groundY, casterPos.z);
        }

        // 2. Xoay tròn đều đặn quanh trục thẳng đứng (Y trong World Space)
        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);
    }

    /// <summary>
    /// Khởi tạo và liên kết vòng điện với nhân vật tung chiêu (Caster).
    /// </summary>
    public void Initialize(Transform casterTransform, float scale = -1f)
    {
        followCaster = casterTransform;
        groundY = transform.position.y;

        if (scale > 0f) targetScale = scale;
    }

    public void SetTargetScale(float scale)
    {
        targetScale = scale;
    }

    /// <summary>
    /// Coroutine điều phối vòng đời của vòng điện:
    /// Nở bung (Expand) -> Duy trì sáng và xoay liên tục xuyên suốt clip cho đến khi nhận lệnh Dismiss.
    /// </summary>
    private IEnumerator ElectricRingLifecycleRoutine()
    {
        // ── GIAI ĐOẠN 1: BÙNG NỔ TỪ TÂM (Shockwave Expansion) ─────────────
        float elapsed = 0f;
        while (elapsed < expandDuration)
        {
            if (isDismissing) yield break;

            float t = elapsed / expandDuration;
            // Đường cong nở nhanh ban đầu rồi hãm nhẹ (Ease Out Quad)
            float scaleMultiplier = Mathf.Sin(t * Mathf.PI * 0.5f);
            float curScale = targetScale * scaleMultiplier;
            transform.localScale = new Vector3(curScale, curScale, curScale);

            // Bừng sáng cực đại khi vừa bung nở
            ApplyBrightness(1f + (1f - t) * 0.3f);

            elapsed += Time.deltaTime;
            yield return null;
        }

        transform.localScale = Vector3.one * targetScale;

        // ── GIAI ĐOẠN 2: DUY TRÌ LIÊN TỤC CHO ĐẾN KHI KẾT THÚC CLIP ──────
        while (!isDismissing)
        {
            // Nhấp nháy tần số cao mô phỏng điện thế cao áp dao động
            float flicker = 1f + Random.Range(-flickerIntensity, flickerIntensity);
            ApplyBrightness(flicker);

            yield return null;
        }
    }

    private IEnumerator FadeOutRoutine()
    {
        float elapsed = 0f;
        Vector3 startScale = transform.localScale;
        Vector3 endScale = startScale * 1.25f; // Nở bung nhẹ khi năng lượng tan biến

        while (elapsed < fadeOutDuration)
        {
            float t = elapsed / fadeOutDuration;

            // Nở nhẹ ra ngoài
            float scaleT = Mathf.Sin(t * Mathf.PI * 0.5f);
            transform.localScale = Vector3.Lerp(startScale, endScale, scaleT);

            // Giảm độ sáng mượt mà về 0
            float alpha = 1f - t;
            ApplyBrightness(alpha);

            elapsed += Time.deltaTime;
            yield return null;
        }

        ApplyBrightness(0f);
        Destroy(gameObject);
    }

    /// <summary>
    /// Kết thúc vòng điện khi hết clip: Mờ dần và tự hủy (hoặc hủy ngay lập tức nếu bị ngắt).
    /// </summary>
    public void Dismiss(bool immediate = false)
    {
        if (isDismissing) return;
        isDismissing = true;

        if (immediate)
        {
            Destroy(gameObject);
            return;
        }

        StopAllCoroutines();
        StartCoroutine(FadeOutRoutine());
    }

    private void ApplyBrightness(float multiplier)
    {
        if (ringRenderer == null) return;

        ringRenderer.GetPropertyBlock(propBlock);

        Color adjustedCore = coreColor * multiplier;
        Color adjustedGlow = glowColor * multiplier;

        propBlock.SetColor(CoreColorId, adjustedCore);
        propBlock.SetColor(GlowColorId, adjustedGlow);
        propBlock.SetColor(BaseColorId, adjustedCore);
        propBlock.SetColor(ColorId, adjustedCore);

        ringRenderer.SetPropertyBlock(propBlock);
    }

    private void SetupProceduralQuad()
    {
        MeshFilter mf = gameObject.AddComponent<MeshFilter>();
        MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();

        Mesh mesh = new Mesh { name = "ElectricRing_Quad" };
        mesh.vertices = new Vector3[]
        {
            new Vector3(-0.5f, 0f, -0.5f),
            new Vector3( 0.5f, 0f, -0.5f),
            new Vector3( 0.5f, 0f,  0.5f),
            new Vector3(-0.5f, 0f,  0.5f)
        };
        mesh.uv = new Vector2[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f)
        };
        mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals();

        mf.mesh = mesh;

        if (electricRingMaterial != null)
        {
            mr.material = electricRingMaterial;
        }

        ringRenderer = mr;
    }

    [ContextMenu("⚡ Test: Kích Hoạt Vòng Điện")]
    public void TestTrigger()
    {
        StopAllCoroutines();
        isDismissing = false;
        transform.localScale = Vector3.zero;
        StartCoroutine(ElectricRingLifecycleRoutine());
    }
}
