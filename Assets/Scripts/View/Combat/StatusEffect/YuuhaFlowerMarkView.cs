using System.Collections;
using UnityEngine;

/// <summary>
/// [View / Combat / StatusEffect] Hiển thị đóa hoa 5 cánh lơ lửng trên đầu đối phương tương ứng với số tầng nội tại của Yuuha.
/// <para>
/// - Tầng 1 đến 4: Từng cánh hoa sáng bừng lên theo thứ tự kèm hiệu ứng nảy (Punch Scale).
/// - Tầng 5: Đóa hoa bung nở trọn vẹn (Full Bloom) nhấp nháy phát sáng trước khi kích nổ bộc phá.
/// - Tự động Billboard xoay mặt về phía Camera và bám theo vị trí trên đầu mục tiêu.
/// </para>
/// </summary>
public class YuuhaFlowerMarkView : MonoBehaviour
{
    [Header("── Tham Chiếu Cánh Hoa (5 Cánh) ─────────────────")]
    [Tooltip("Mảng chứa 5 cánh hoa (xếp theo thứ tự từ cánh 1 đến cánh 5)")]
    [SerializeField] private SpriteRenderer[] petalRenderers = new SpriteRenderer[5];

    [Header("── Màu Sắc Hiển Thị ───────────────────────────────")]
    [Tooltip("Màu sắc của cánh hoa đã được thắp sáng (Hồng Sakura / Cam Lửa HDR)")]
    [SerializeField] private Color activeColor = new Color(1f, 0.35f, 0.65f, 1f);

    [Tooltip("Màu sắc của cánh hoa chưa được thắp sáng (Màu mờ xám)")]
    [SerializeField] private Color inactiveColor = new Color(0.25f, 0.25f, 0.25f, 0.25f);

    [Tooltip("True: Ẩn hoàn toàn cánh chưa tích; False: Để cánh mờ xám để thấy trước hình bóng bông hoa")]
    [SerializeField] private bool hideInactivePetals = false;

    [Header("── Vị Trí & Billboard ───────────────────────────")]
    [Tooltip("Độ cao nổi trên đầu so với gốc chân (Root) của nhân vật (mặc định 3.2m)")]
    [SerializeField] private float heightOffset = 3.2f;

    [Tooltip("Khoảng lệch vị trí tùy biến cộng thêm (X, Y, Z) để tinh chỉnh theo ý muốn")]
    [SerializeField] private Vector3 positionOffset = Vector3.zero;

    [Tooltip("Tự động quay mặt về Camera chiến trường")]
    [SerializeField] private bool enableBillboard = true;

    public float HeightOffset
    {
        get => heightOffset;
        set => heightOffset = value;
    }

    public Vector3 PositionOffset
    {
        get => positionOffset;
        set => positionOffset = value;
    }

    private Transform _target;
    private CharacterSockets _sockets;
    private Camera _mainCamera;
    private Vector3 _baseScale;
    private Coroutine _bounceRoutine;

    private void Awake()
    {
        _baseScale = transform.localScale;
        // Phòng chống lỗi prefab bị lưu với Scale (0,0,0)
        if (_baseScale.sqrMagnitude < 0.001f)
        {
            _baseScale = Vector3.one;
            transform.localScale = Vector3.one;
        }

        // Đảm bảo các cánh hoa luôn được vẽ đè lên trên model 3D (Z-Order ưu tiên)
        if (petalRenderers != null)
        {
            for (int i = 0; i < petalRenderers.Length; i++)
            {
                if (petalRenderers[i] != null)
                {
                    petalRenderers[i].sortingOrder = 50;
                }
            }
        }

        ResolveCamera();
    }

    private void ResolveCamera()
    {
        if (_mainCamera == null)
        {
            _mainCamera = Camera.main;
        }
    }

    /// <summary>
    /// Gắn kết bông hoa theo Controller của nhân vật (Neo theo Root ổn định).
    /// </summary>
    public void Bind(HeroCombatController targetHero, float overheadOffset = -1f)
    {
        if (targetHero != null)
        {
            _target = targetHero.transform;
            _sockets = targetHero.GetComponent<CharacterSockets>();
        }

        if (overheadOffset >= 0f)
        {
            heightOffset = overheadOffset;
        }

        UpdatePositionAndRotation();
    }

    /// <summary>
    /// Gắn kết bông hoa theo Transform bất kỳ.
    /// </summary>
    public void Bind(Transform target, float customHeightOffset = -1f)
    {
        _target = target;
        if (_target != null)
        {
            _sockets = _target.GetComponent<CharacterSockets>();
        }

        if (customHeightOffset >= 0f)
        {
            heightOffset = customHeightOffset;
        }

        UpdatePositionAndRotation();
    }

    private void LateUpdate()
    {
        UpdatePositionAndRotation();
    }

    private void UpdatePositionAndRotation()
    {
        // Neo vị trí dựa theo Root (gốc chân phẳng) để tránh rung lắc, tưng theo animation xương đầu
        Vector3 rootPos;
        if (_sockets != null)
        {
            rootPos = _sockets.RootPosition;
        }
        else if (_target != null)
        {
            rootPos = _target.position;
        }
        else
        {
            return;
        }

        transform.position = rootPos + Vector3.up * heightOffset + positionOffset;

        if (enableBillboard)
        {
            if (_mainCamera == null) ResolveCamera();
            if (_mainCamera != null)
            {
                transform.rotation = _mainCamera.transform.rotation;
            }
        }
    }

    /// <summary>
    /// Cập nhật số cánh hoa tương ứng với số tầng nội tại (1 đến 5).
    /// </summary>
    public void SetStacks(int currentStacks)
    {
        if (petalRenderers == null || petalRenderers.Length == 0) return;

        int activeCount = Mathf.Clamp(currentStacks, 0, petalRenderers.Length);
        Debug.Log($"🌸 [YuuhaFlowerMarkView] Cập nhật: Thắp sáng {activeCount}/{petalRenderers.Length} cánh hoa trên đầu {(_target != null ? _target.name : "Target")} (Vị trí: {transform.position})");

        for (int i = 0; i < petalRenderers.Length; i++)
        {
            if (petalRenderers[i] == null) continue;

            bool isActive = i < activeCount;
            if (hideInactivePetals)
            {
                petalRenderers[i].gameObject.SetActive(isActive);
                if (isActive) petalRenderers[i].color = activeColor;
            }
            else
            {
                petalRenderers[i].gameObject.SetActive(true);
                petalRenderers[i].color = isActive ? activeColor : inactiveColor;
            }
        }

        // Hiệu ứng nảy (Pop/Bounce) mỗi khi nhận thêm cánh hoa mới
        if (_bounceRoutine != null) StopCoroutine(_bounceRoutine);
        _bounceRoutine = StartCoroutine(BounceRoutine(activeCount >= 5));
    }

    private IEnumerator BounceRoutine(bool isFullBloom)
    {
        float targetScaleMultiplier = isFullBloom ? 1.45f : 1.25f;
        float elapsed = 0f;
        float halfDuration = 0.08f;

        // Phóng to nhẹ
        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            transform.localScale = Vector3.Lerp(_baseScale, _baseScale * targetScaleMultiplier, elapsed / halfDuration);
            yield return null;
        }

        // Thu về kích thước ban đầu
        elapsed = 0f;
        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            transform.localScale = Vector3.Lerp(_baseScale * targetScaleMultiplier, _baseScale, elapsed / halfDuration);
            yield return null;
        }

        transform.localScale = _baseScale;
    }

    #if UNITY_EDITOR
    /// <summary>
    /// Công cụ hỗ trợ Editor: Tự động tạo 5 cánh hoa xếp hình ngũ giác 360 độ chỉ với 1 cú click.
    /// </summary>
    [ContextMenu("🌸 Tự Động Xếp 5 Cánh Hoa (Auto Generate 5 Petals)")]
    private void AutoGeneratePetals()
    {
        // Xóa các cánh cũ nếu có
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }

        petalRenderers = new SpriteRenderer[5];
        float radius = 0.28f; // Bán kính vòng hoa

        Sprite petalSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/VFX/Tex_Sakura_Petal.png");

        for (int i = 0; i < 5; i++)
        {
            float angleDeg = i * 72f; // 360 / 5 = 72 độ
            float angleRad = angleDeg * Mathf.Deg2Rad;

            GameObject petalObj = new GameObject($"Petal_{i + 1}");
            petalObj.transform.SetParent(transform, false);

            // Tọa độ lệch tâm theo hình tròn
            Vector3 pos = new Vector3(Mathf.Sin(angleRad) * radius, Mathf.Cos(angleRad) * radius, 0f);
            petalObj.transform.localPosition = pos;

            // Xoay đầu cánh hướng ra ngoài tâm
            petalObj.transform.localRotation = Quaternion.Euler(0f, 0f, -angleDeg);
            petalObj.transform.localScale = new Vector3(0.28f, 0.28f, 1f);

            SpriteRenderer sr = petalObj.AddComponent<SpriteRenderer>();
            if (petalSprite != null)
            {
                sr.sprite = petalSprite;
            }
            sr.color = inactiveColor;
            petalRenderers[i] = sr;
        }

        Debug.Log("🌸 [YuuhaFlowerMarkView] Đã tạo thành công 5 cánh hoa xoay đều 72 độ và tự gán Tex_Sakura_Petal.png!");
    }

    [ContextMenu("⚡ Test 1 Cánh")] private void TestStack1() => SetStacks(1);
    [ContextMenu("⚡ Test 3 Cánh")] private void TestStack3() => SetStacks(3);
    [ContextMenu("⚡ Test 5 Cánh (Full)")] private void TestStack5() => SetStacks(5);
    #endif
}
