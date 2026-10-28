using System.Collections;
using UnityEngine;

/// <summary>
/// [View / VFX] Vòng tròn ma pháp triệu hồi sấm sét (Arcane Summoning Circle).
/// - Xuất hiện dưới chân mục tiêu trước khi sét đánh xuống (Telegraph).
/// - Nở to mượt mà (Scale-in), xoay tròn huyền bí (Continuous Rotation).
/// - Khi sét đánh trúng: Bừng sáng rực rỡ rồi tan biến (Strike Burst & Fade Out).
/// </summary>
public class MagicCircleView : MonoBehaviour
{
    [Header("── 1. Kích Thước & Tốc Độ Xoay ────────────────────")]
    [Tooltip("Kích thước tối đa của vòng tròn ma pháp (đường kính mét)")]
    [SerializeField] private float targetScale = 1.8f;

    [Tooltip("Thời gian nở to từ 0 lên kích thước chuẩn (giây)")]
    [SerializeField] private float scaleInDuration = 0.2f;

    [Tooltip("Tốc độ xoay quanh trục thẳng đứng (độ / giây)")]
    [SerializeField] private float rotationSpeed = 45f;

    [Header("── 2. Chất Liệu & Hiển Thị (Material) ───────────────")]
    [Tooltip("Material phát sáng của vòng tròn ma pháp")]
    [SerializeField] private Material magicCircleMaterial;

    [Tooltip("Màu phát sáng chính (Cyan Blue)")]
    [ColorUsage(true, true)]
    [SerializeField] private Color circleColor = new Color(0f, 2.5f, 5.0f, 1f);

    [Tooltip("Màu viền phát sáng phụ")]
    [ColorUsage(true, true)]
    [SerializeField] private Color glowColor = new Color(0f, 0.5f, 1.5f, 1f);

    [Header("── 3. Vòng Đời & Tự Hủy ───────────────────────────")]
    [Tooltip("Thời gian tồn tại tối đa trước khi tự hủy an toàn (giây)")]
    [SerializeField] private float autoDestroyLifetime = 10.0f;

    [Tooltip("Thời gian mờ dần sau khi kết thúc clip (giây)")]
    [SerializeField] private float fadeOutDuration = 0.35f;

    private Renderer circleRenderer;
    private MaterialPropertyBlock propBlock;
    private bool isDismissing = false;
    private float currentScale = 0f;
    private Transform followTarget;
    private float groundY;

    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        propBlock = new MaterialPropertyBlock();
        circleRenderer = GetComponent<Renderer>();

        // Nếu chưa có Renderer trên GameObject, tự tạo Quad mesh phẳng nằm ngang
        if (circleRenderer == null)
        {
            SetupProceduralQuad();
        }

        // Đảm bảo Quad luôn nằm phẳng song song mặt sàn (XZ plane)
        if (transform.rotation == Quaternion.identity)
        {
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        groundY = transform.position.y;
        transform.localScale = Vector3.zero;
    }

    private void Start()
    {
        StartCoroutine(ScaleInRoutine());
        Destroy(gameObject, autoDestroyLifetime);
    }

    private void Update()
    {
        // 1. Luôn theo sát vị trí mặt sàn dưới chân mục tiêu nếu mục tiêu còn tồn tại
        if (followTarget != null)
        {
            Vector3 targetPos = followTarget.position;
            transform.position = new Vector3(targetPos.x, groundY, targetPos.z);
        }

        // 2. Xoay tròn đều đặn quanh trục thẳng đứng (Y trong World Space)
        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);
    }

    /// <summary>
    /// Gán kích thước tối đa cho vòng tròn ma pháp.
    /// </summary>
    public void SetTargetScale(float scale)
    {
        targetScale = scale;
    }

    /// <summary>
    /// Gán mục tiêu để vòng tròn ma pháp bám sát dưới chân mục tiêu.
    /// </summary>
    public void SetTarget(Transform targetTransform)
    {
        followTarget = targetTransform;
        if (followTarget != null)
        {
            groundY = transform.position.y;
        }
    }

    /// <summary>
    /// Hiệu ứng vòng tròn nở bung to từ tâm ra ngoài (Scale In).
    /// </summary>
    private IEnumerator ScaleInRoutine()
    {
        float elapsed = 0f;
        while (elapsed < scaleInDuration)
        {
            float t = elapsed / scaleInDuration;
            // Đường cong nở nhanh rồi hãm nhẹ (Ease Out Back / Quad)
            float scaleMultiplier = Mathf.Sin(t * Mathf.PI * 0.5f);
            currentScale = targetScale * scaleMultiplier;
            transform.localScale = new Vector3(currentScale, currentScale, currentScale);

            elapsed += Time.deltaTime;
            yield return null;
        }

        currentScale = targetScale;
        transform.localScale = Vector3.one * targetScale;
    }

    /// <summary>
    /// Kết thúc vòng đời khi hết clip: Bừng sáng rực rỡ, nở bung nhẹ rồi mờ dần và tự hủy.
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
        StartCoroutine(DismissRoutine());
    }

    /// <summary>
    /// Tương thích ngược: Cho phép gọi OnLightningStruck để kích hoạt hiệu ứng tan biến.
    /// </summary>
    public void OnLightningStruck()
    {
        Dismiss(false);
    }

    private IEnumerator DismissRoutine()
    {
        float elapsed = 0f;
        Vector3 initialScale = transform.localScale;
        Vector3 burstScale = initialScale * 1.2f; // Nở bung nhẹ khi kết thúc clip

        while (elapsed < fadeOutDuration)
        {
            float t = elapsed / fadeOutDuration;

            // Nở bung nhẹ
            float scaleT = Mathf.Sin(t * Mathf.PI * 0.5f);
            transform.localScale = Vector3.Lerp(initialScale, burstScale, scaleT);

            // Giảm độ sáng về 0
            float alpha = 1f - t;
            ApplyBrightness(alpha);

            elapsed += Time.deltaTime;
            yield return null;
        }

        ApplyBrightness(0f);
        Destroy(gameObject);
    }

    private void ApplyBrightness(float multiplier)
    {
        if (circleRenderer == null) return;

        circleRenderer.GetPropertyBlock(propBlock);

        Color adjustedCore = circleColor * multiplier;
        Color adjustedGlow = glowColor * multiplier;

        propBlock.SetColor(CoreColorId, adjustedCore);
        propBlock.SetColor(GlowColorId, adjustedGlow);
        propBlock.SetColor(BaseColorId, adjustedCore);
        propBlock.SetColor(ColorId, adjustedCore);

        circleRenderer.SetPropertyBlock(propBlock);
    }

    /// <summary>
    /// Tự động tạo 1 Quad mesh nằm ngang song song mặt sàn nếu GameObject trống.
    /// </summary>
    private void SetupProceduralQuad()
    {
        MeshFilter mf = gameObject.AddComponent<MeshFilter>();
        MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();

        // Tạo Mesh Quad nằm ngang trên mặt phẳng XZ
        Mesh mesh = new Mesh { name = "MagicCircle_Quad" };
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

        if (magicCircleMaterial != null)
        {
            mr.material = magicCircleMaterial;
        }

        circleRenderer = mr;
    }

    [ContextMenu("⚡ Test: Kích Hoạt Kết Thúc Vòng Tròn (Dismiss)")]
    public void TestStrike()
    {
        Dismiss(false);
    }
}
