using System;
using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// [View / UI / 3D] Đại diện cho một con số sát thương / hồi máu lơ lửng trong không gian 3D.
/// <para>
/// Tính năng:
/// - Tự động Billboarding xoay mặt về Main Camera (chuẩn xác ở mọi góc nhìn chiến trường).
/// - Hiệu ứng nảy bung to (Punch Scale / Pop) tạo cảm giác uy lực như game Anime.
/// - Chuyển động bay lên (Float Up) kết hợp độ lệch ngang ngẫu nhiên (Lateral Drift) để tránh đè chữ khi đánh combo.
/// - Mờ dần mềm mại (Fade Out) và tự động thu hồi về Object Pool (0 rác bộ nhớ GC).
/// </para>
/// </summary>
public class FloatingDamageTextItem : MonoBehaviour
{
    [Header("── Tham Chiếu Component ───────────────────────────")]
    [Tooltip("Component TextMeshPro hiển thị nội dung số trong không gian 3D")]
    [SerializeField] private TextMeshPro textMesh;

    [Header("── Cấu Hình Diễn Hoạt (Motion & Timing) ───────────")]
    [Tooltip("Thời gian nảy to lúc ban đầu (giây)")]
    [SerializeField] private float popDuration = 0.12f;

    [Tooltip("Thời gian bay lên và mờ dần (giây)")]
    [SerializeField] private float floatDuration = 0.68f;

    [Tooltip("Khoảng cách bay lên theo chiều thẳng đứng (mét)")]
    [SerializeField] private float floatDistance = 1.15f;

    [Tooltip("Độ dạt ngang ngẫu nhiên tối đa sang hai bên (mét)")]
    [SerializeField] private float maxDriftSpread = 0.35f;

    [Header("── Tỉ Lệ Kích Thước (Scale Punch) ─────────────────")]
    [Tooltip("Kích thước cơ bản của chữ số")]
    [SerializeField] private float baseScale = 1.0f;

    [Tooltip("Độ nảy cực đại của đòn đánh thường (bội số)")]
    [SerializeField] private float normalPopMultiplier = 1.35f;

    [Tooltip("Độ nảy cực đại của đòn đánh chí mạng (bội số cực lớn tạo ấn tượng mạnh)")]
    [SerializeField] private float critPopMultiplier = 1.85f;

    [Header("── Bảng Màu Theo Loại Sát Thương ──────────────────")]
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 1f); // Trắng tinh khôi
    [SerializeField] private Color critColor = new Color(1f, 0.28f, 0.15f, 1f); // Đỏ cam bạo kích
    [SerializeField] private Color healColor = new Color(0.2f, 0.95f, 0.45f, 1f); // Xanh lá ngọc hồi máu
    [SerializeField] private Color shieldColor = new Color(0.3f, 0.8f, 1f, 1f); // Xanh băng giáp ảo
    [SerializeField] private Color missColor = new Color(0.75f, 0.75f, 0.75f, 1f); // Xám bạc né đòn
    [SerializeField] private Color parryColor = new Color(0.2f, 0.85f, 1f, 1f); // Xanh cyan đỡ đòn
    [SerializeField] private Color counterColor = new Color(1f, 0.45f, 0.15f, 1f); // Cam lửa phản đòn (Counter)
    [SerializeField] private Color extraTurnColor = new Color(1f, 0.88f, 0.2f, 1f); // Vàng ánh kim lượt bổ sung

    private Camera mainCamera;
    private Coroutine activeMotionCoroutine;
    private Action<FloatingDamageTextItem> onCompleteCallback;
    private Color currentColor;

    private void Awake()
    {
        EnsureTextMeshAttached();
        ResolveCamera();
    }

    private void LateUpdate()
    {
        // Luôn xoay mặt phẳng chữ số đối diện trực tiếp Camera người chơi
        if (mainCamera != null)
        {
            transform.rotation = mainCamera.transform.rotation;
        }
        else
        {
            ResolveCamera();
        }
    }

    private void ResolveCamera()
    {
        if (Camera.main != null)
        {
            mainCamera = Camera.main;
        }
    }

    /// <summary>
    /// Đảm bảo GameObject luôn có TextMeshPro sẵn sàng hoạt động.
    /// </summary>
    public void EnsureTextMeshAttached()
    {
        if (textMesh == null)
        {
            textMesh = GetComponent<TextMeshPro>();
            if (textMesh == null)
            {
                textMesh = gameObject.AddComponent<TextMeshPro>();
            }
        }

        // Tối ưu các thiết lập mặc định của 3D TMP
        textMesh.alignment = TextAlignmentOptions.Center;
        textMesh.fontSize = 5.5f;
        textMesh.enableWordWrapping = false;
        textMesh.sortingOrder = 500; // Nổi lên trên các đối tượng 3D thông thường
    }

    /// <summary>
    /// Khởi động hiển thị số sát thương / hồi máu.
    /// </summary>
    /// <param name="content">Chuỗi ký tự cần hiển thị (ví dụ: "1520", "CRIT! 3200", "+500")</param>
    /// <param name="type">Phân loại số (Thường, Chí Mạng, Hồi Máu...)</param>
    /// <param name="spawnPosition">Tọa độ gốc trong thế giới 3D</param>
    /// <param name="onComplete">Hàm thu hồi về Pool khi chạy xong</param>
    public void Play(string content, DamageTextType type, Vector3 spawnPosition, Action<FloatingDamageTextItem> onComplete, Color? overrideColor = null)
    {
        EnsureTextMeshAttached();
        ResolveCamera();

        onCompleteCallback = onComplete;
        gameObject.SetActive(true);

        // 1. Cấu hình màu sắc, kích thước và nội dung chữ
        ConfigureStyle(content, type);
        if (overrideColor.HasValue)
        {
            currentColor = overrideColor.Value;
            textMesh.color = currentColor;
        }

        // 2. Định vị trí ban đầu (kèm chút lệch nhẹ tránh trùng khít khi multi-hit)
        Vector3 initialPos = spawnPosition + new Vector3(
            UnityEngine.Random.Range(-0.15f, 0.15f),
            UnityEngine.Random.Range(-0.05f, 0.1f),
            UnityEngine.Random.Range(-0.1f, 0.1f)
        );
        transform.position = initialPos;

        // Billboarding ngay lập tức
        if (mainCamera != null)
        {
            transform.rotation = mainCamera.transform.rotation;
        }

        // 3. Khởi chạy Coroutine chuyển động nảy và bay lên
        if (activeMotionCoroutine != null) StopCoroutine(activeMotionCoroutine);
        bool isPunchy = type == DamageTextType.Critical || type == DamageTextType.ExtraTurn || type == DamageTextType.Parry || type == DamageTextType.Counter;
        activeMotionCoroutine = StartCoroutine(MotionRoutine(initialPos, isPunchy));
    }

    private void ConfigureStyle(string content, DamageTextType type)
    {
        switch (type)
        {
            case DamageTextType.Critical:
                currentColor = critColor;
                // Dùng thẻ <size=50%> để thu nhỏ riêng chữ CRIT!, con số {content} bên dưới vẫn giữ nguyên 100% size
                textMesh.text = $"<size=50%>CRIT!</size>\n{content}";
                textMesh.fontStyle = FontStyles.Bold;
                break;

            case DamageTextType.Parry:
                currentColor = parryColor;
                textMesh.text = $"<size=50%>PARRY!</size>\n{content}";
                textMesh.fontStyle = FontStyles.Bold;
                break;

            case DamageTextType.Counter:
                currentColor = counterColor;
                if (string.IsNullOrEmpty(content) || content.Equals("COUNTER!", StringComparison.OrdinalIgnoreCase))
                {
                    textMesh.text = "COUNTER!";
                }
                else
                {
                    textMesh.text = $"<size=50%>COUNTER!</size>\n{content}";
                }
                textMesh.fontStyle = FontStyles.Bold;
                break;

            case DamageTextType.Heal:
                currentColor = healColor;
                textMesh.text = $"+{content}";
                textMesh.fontStyle = FontStyles.Bold;
                break;

            case DamageTextType.Shield:
                currentColor = shieldColor;
                textMesh.text = $"[{content}]";
                textMesh.fontStyle = FontStyles.Normal;
                break;

            case DamageTextType.Miss:
                currentColor = missColor;
                textMesh.text = "MISS";
                textMesh.fontStyle = FontStyles.Italic;
                break;

            case DamageTextType.ExtraTurn:
                currentColor = extraTurnColor;
                textMesh.text = $"{content}";
                textMesh.fontStyle = FontStyles.Bold;
                break;

            case DamageTextType.Normal:
            default:
                currentColor = normalColor;
                textMesh.text = content;
                textMesh.fontStyle = FontStyles.Normal;
                break;
        }

        textMesh.color = currentColor;
    }

    /// <summary>
    /// Diễn hoạt 2 giai đoạn:
    /// - Giai đoạn 1: Nảy to (Pop Scale) từ nhỏ lên cực đại rồi thu về kích thước chuẩn.
    /// - Giai đoạn 2: Bay bổng lên trên (Float Up) kết hợp mờ dần (Alpha Fade Out) về 0.
    /// </summary>
    private IEnumerator MotionRoutine(Vector3 startPos, bool isCrit)
    {
        float popPeak = isCrit ? critPopMultiplier : normalPopMultiplier;
        float horizontalDrift = UnityEngine.Random.Range(-maxDriftSpread, maxDriftSpread);
        Vector3 driftVector = new Vector3(horizontalDrift, 0f, 0f);

        // ── GIAI ĐOẠN 1: NẢY TO (POP SCALE) ──────────────────────────────────
        float elapsed = 0f;
        while (elapsed < popDuration)
        {
            float t = elapsed / popDuration;

            // Sử dụng hàm Sine để tạo độ nảy mượt (Overshoot Pop)
            float scaleMultiplier = Mathf.Lerp(0.35f, popPeak, Mathf.Sin(t * Mathf.PI * 0.5f));
            transform.localScale = Vector3.one * (baseScale * scaleMultiplier);

            // Nhích nhẹ lên trong lúc nảy
            transform.position = startPos + Vector3.up * (floatDistance * 0.15f * t);

            elapsed += Time.deltaTime;
            yield return null;
        }

        // ── GIAI ĐOẠN 2: BAY LÊN & MỜ DẦN (FLOAT & FADE OUT) ─────────────────
        elapsed = 0f;
        Vector3 floatStartPos = transform.position;
        Vector3 targetPos = floatStartPos + (Vector3.up * (floatDistance * 0.85f)) + driftVector;

        // Kích thước co về kích thước ổn định (Crit vẫn giữ to hơn thường một chút)
        float targetScale = isCrit ? baseScale * 1.25f : baseScale;

        while (elapsed < floatDuration)
        {
            float t = elapsed / floatDuration;

            // Bay lên mượt mà theo đường cong giảm tốc (Ease-Out)
            float easeOutT = 1f - Mathf.Pow(1f - t, 2f);
            transform.position = Vector3.Lerp(floatStartPos, targetPos, easeOutT);

            // Thu scale từ đỉnh nảy về targetScale
            transform.localScale = Vector3.one * Mathf.Lerp(baseScale * popPeak, targetScale, Mathf.Clamp01(t * 3f));

            // Fade Out: 40% thời gian đầu giữ nguyên độ rõ, 60% thời gian sau mờ dần về 0
            float alpha = 1f;
            if (t > 0.4f)
            {
                alpha = Mathf.Lerp(1f, 0f, (t - 0.4f) / 0.6f);
            }

            Color c = currentColor;
            c.a = alpha;
            textMesh.color = c;

            elapsed += Time.deltaTime;
            yield return null;
        }

        // Hoàn tất: reset scale & thông báo trả về Pool
        transform.localScale = Vector3.one * baseScale;
        activeMotionCoroutine = null;

        onCompleteCallback?.Invoke(this);
    }
}
