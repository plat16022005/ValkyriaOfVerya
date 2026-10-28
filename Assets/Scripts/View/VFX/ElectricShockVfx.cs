using UnityEngine;

/// <summary>
/// Script bổ trợ gắn trên Prefab [VFX_ElectricShock_Body]:
/// - Quản lý tự hủy khi hết thời gian (nếu cần).
/// - Hỗ trợ tự động gắn Particle Shape vào SkinnedMeshRenderer của nhân vật để tia điện bám sát da thịt/áo quần.
/// </summary>
public class ElectricShockVfx : MonoBehaviour
{
    [Header("Cấu hình Tự Hủy")]
    [Tooltip("Nếu > 0, VFX sẽ tự hủy sau số giây này. Nếu = 0, VFX sẽ chạy lặp vô hạn cho tới khi bị gỡ bởi Status Effect.")]
    [SerializeField] private float autoDestroyDuration = 0f;

    [Header("Particle Components")]
    [SerializeField] private ParticleSystem electricArcsPs;
    [SerializeField] private ParticleSystem electricSparksPs;
    [SerializeField] private ParticleSystem flashGlowPs;

    private float timer = 0f;

    private void Awake()
    {
        if (electricArcsPs == null)
        {
            Transform t = transform.Find("1_ElectricArcs");
            if (t != null) electricArcsPs = t.GetComponent<ParticleSystem>();
        }
        if (electricSparksPs == null)
        {
            Transform t = transform.Find("2_ElectricSparks");
            if (t != null) electricSparksPs = t.GetComponent<ParticleSystem>();
        }
        if (flashGlowPs == null)
        {
            Transform t = transform.Find("3_BodyFlashGlow");
            if (t != null) flashGlowPs = t.GetComponent<ParticleSystem>();
        }
    }

    private void Update()
    {
        if (autoDestroyDuration > 0f)
        {
            timer += Time.deltaTime;
            if (timer >= autoDestroyDuration)
            {
                Destroy(gameObject);
            }
        }
    }

    /// <summary>
    /// Gán trực tiếp SkinnedMeshRenderer của nhân vật để tia điện phóng ra từ chính bề mặt da/quần áo.
    /// </summary>
    public void BindToSkinnedMesh(SkinnedMeshRenderer smr)
    {
        if (smr == null) return;

        if (electricArcsPs != null)
        {
            var shape = electricArcsPs.shape;
            shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
            shape.skinnedMeshRenderer = smr;
            shape.meshShapeType = ParticleSystemMeshShapeType.Vertex;
        }

        if (electricSparksPs != null)
        {
            var shape = electricSparksPs.shape;
            shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
            shape.skinnedMeshRenderer = smr;
            shape.meshShapeType = ParticleSystemMeshShapeType.Vertex;
        }
    }

    /// <summary>
    /// Tìm SkinnedMeshRenderer trên Transform cha hoặc con của mục tiêu để tự động liên kết.
    /// </summary>
    public void AutoBindTarget(Transform targetTransform)
    {
        if (targetTransform == null) return;
        SkinnedMeshRenderer smr = targetTransform.GetComponentInChildren<SkinnedMeshRenderer>();
        if (smr != null)
        {
            BindToSkinnedMesh(smr);
        }
    }
}
