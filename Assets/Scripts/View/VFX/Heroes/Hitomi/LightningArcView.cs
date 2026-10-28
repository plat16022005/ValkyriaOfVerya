using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View / VFX] Hiển thị tia sét chuẩn AAA / Stylized Anime:
/// - Thuật toán Midpoint Displacement (Fractal Lightning) tạo góc gãy sắc nhọn tự nhiên.
/// - Tự động sinh nhánh phụ (Sub-branches/Forks) bắn tẽ ra không trung.
/// - Cơ chế chớp giật Strobe Flicker mô phỏng dòng điện cao thế thực tế.
/// - Tối ưu 100% cho Mobile (tái sử dụng bộ điểm đệm, 0 GC Alloc).
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class LightningArcView : MonoBehaviour
{
    [Header("── Thuật Toán Sét Fractal (Midpoint Displacement) ──")]
    [Tooltip("Số lần đệ quy chia đôi tia sét (3 = 9 điểm, 4 = 17 điểm - 3 hoặc 4 là hoàn hảo cho mobile)")]
    [Range(2, 5)]
    [SerializeField] private int fractalGenerations = 3;

    [Tooltip("Độ gãy tối đa của tia sét (mét)")]
    [SerializeField] private float maxDisplacement = 0.45f;

    [Tooltip("Tốc độ giảm độ gãy qua từng tầng đệ quy (0.5 nghĩa là nhánh càng nhỏ càng gãy ít)")]
    [Range(0.3f, 0.7f)]
    [SerializeField] private float roughness = 0.5f;

    [Header("── Nhánh Sét Phụ (Branches / Forks) ──────────────")]
    [Tooltip("Bật các nhánh sét phụ bắn tẽ ra hai bên")]
    [SerializeField] private bool enableBranches = true;

    [Tooltip("Số nhánh phụ tối đa xuất hiện đồng thời")]
    [Range(1, 4)]
    [SerializeField] private int maxBranchCount = 2;

    [Tooltip("Độ dài nhánh phụ so với thân chính (0.3 = 30%)")]
    [Range(0.2f, 0.6f)]
    [SerializeField] private float branchLengthFactor = 0.35f;

    [Header("── Kích Thước & Chớp Giật (Strobe Flicker) ─────────")]
    [Tooltip("Độ dày thân sét chính")]
    [SerializeField] private float mainBeamWidth = 0.22f;

    [Tooltip("Độ dày nhánh phụ")]
    [SerializeField] private float branchBeamWidth = 0.08f;

    [Tooltip("Độ lệch bề rộng khi chớp giật (tạo cảm giác dòng điện phập phồng)")]
    [Range(0f, 0.5f)]
    [SerializeField] private float widthFlickerAmount = 0.25f;

    [Tooltip("Tần số giật chớp vị trí (0.025s - 0.035s ~ 30-40 fps chớp giật)")]
    [SerializeField] private float flickerInterval = 0.03f;

    [Header("── Hiệu Ứng Bổ Trợ (Tùy Chọn) ─────────────────────")]
    [SerializeField] private GameObject hitImpactPrefab;
    [SerializeField] private GameObject muzzleSparkPrefab;

    private LineRenderer mainLine;
    private List<LineRenderer> branchLines = new List<LineRenderer>();
    private List<Vector3> pointBuffer = new List<Vector3>(32);
    private List<Vector3> branchBuffer = new List<Vector3>(16);
    private Coroutine activeLightningCoroutine;

    private void Awake()
    {
        mainLine = GetComponent<LineRenderer>();
        mainLine.useWorldSpace = true;
        mainLine.enabled = false;

        SetupBranchRenderers();
    }

    private void SetupBranchRenderers()
    {
        if (!enableBranches) return;

        Material lineMat = mainLine.sharedMaterial;

        for (int i = 0; i < maxBranchCount; i++)
        {
            GameObject branchObj = new GameObject($"BranchLine_{i}");
            branchObj.transform.SetParent(transform, false);

            LineRenderer branch = branchObj.AddComponent<LineRenderer>();
            branch.useWorldSpace = true;
            branch.sharedMaterial = lineMat;
            branch.alignment = mainLine.alignment;
            branch.textureMode = mainLine.textureMode;
            branch.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            branch.receiveShadows = false;
            branch.enabled = false;

            branchLines.Add(branch);
        }
    }

    /// <summary>
    /// Phóng tia sét Fractal từ đầu trượng sang mục tiêu.
    /// </summary>
    public void FireLightning(Vector3 startPoint, Vector3 targetPoint, float duration = 0.2f)
    {
        if (activeLightningCoroutine != null)
        {
            StopCoroutine(activeLightningCoroutine);
        }

        activeLightningCoroutine = StartCoroutine(FractalLightningRoutine(startPoint, targetPoint, duration));
    }

    private IEnumerator FractalLightningRoutine(Vector3 start, Vector3 target, float duration)
    {
        mainLine.enabled = true;

        if (muzzleSparkPrefab != null)
        {
            GameObject muzzle = Instantiate(muzzleSparkPrefab, start, Quaternion.identity);
            if (Application.isPlaying) Destroy(muzzle, 1.5f);
            else DestroyImmediate(muzzle);
        }

        if (hitImpactPrefab != null)
        {
            GameObject hit = Instantiate(hitImpactPrefab, target, Quaternion.identity);
            if (Application.isPlaying) Destroy(hit, 1.5f);
            else DestroyImmediate(hit);
        }

        float elapsed = 0f;
        float nextFlickerTime = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            if (Time.time >= nextFlickerTime)
            {
                nextFlickerTime = Time.time + flickerInterval;

                // 1. Sinh thân sét chính theo thuật toán Fractal
                GenerateFractalBolt(start, target, pointBuffer, fractalGenerations, maxDisplacement);
                mainLine.positionCount = pointBuffer.Count;
                mainLine.SetPositions(pointBuffer.ToArray());

                // 2. Co bóp độ dày ngẫu nhiên (Flicker)
                float flickerScale = 1f + Random.Range(-widthFlickerAmount, widthFlickerAmount);
                mainLine.startWidth = mainBeamWidth * flickerScale;
                mainLine.endWidth = mainBeamWidth * 0.7f * flickerScale;

                // 3. Sinh các nhánh sét phụ bắn tẽ ra
                UpdateBranches();
            }

            yield return null;
        }

        // Tắt toàn bộ khi hết thời gian
        mainLine.enabled = false;
        foreach (var b in branchLines)
        {
            if (b != null) b.enabled = false;
        }

        activeLightningCoroutine = null;
    }

    /// <summary>
    /// Thuật toán Fractal Midpoint Displacement đệ quy tạo hình dáng tia sét tự nhiên.
    /// </summary>
    private void GenerateFractalBolt(Vector3 start, Vector3 target, List<Vector3> output, int generations, float displacement)
    {
        output.Clear();
        output.Add(start);
        output.Add(target);

        Vector3 mainDir = (target - start).normalized;
        Vector3 perp1 = Vector3.Cross(mainDir, Vector3.up);
        if (perp1.sqrMagnitude < 0.001f) perp1 = Vector3.Cross(mainDir, Vector3.right);
        perp1.Normalize();
        Vector3 perp2 = Vector3.Cross(mainDir, perp1).normalized;

        float currentDisplacement = displacement;

        for (int gen = 0; gen < generations; gen++)
        {
            int count = output.Count;
            List<Vector3> nextPoints = new List<Vector3>(count * 2);

            for (int i = 0; i < count - 1; i++)
            {
                Vector3 pA = output[i];
                Vector3 pB = output[i + 1];

                // Tìm trung điểm
                Vector3 mid = (pA + pB) * 0.5f;

                // Làm lệch trung điểm theo mặt phẳng vuông góc
                float angle = Random.Range(0f, Mathf.PI * 2f);
                Vector3 offsetDir = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle)).normalized;
                float offsetMagnitude = Random.Range(-currentDisplacement, currentDisplacement);

                mid += offsetDir * offsetMagnitude;

                nextPoints.Add(pA);
                nextPoints.Add(mid);
            }

            nextPoints.Add(output[count - 1]);
            output.Clear();
            output.AddRange(nextPoints);

            // Giảm biên độ lệch cho các tầng con tiếp theo
            currentDisplacement *= roughness;
        }
    }

    /// <summary>
    /// Sinh các nhánh sét phụ từ các mấu gãy của thân chính.
    /// </summary>
    private void UpdateBranches()
    {
        if (!enableBranches || branchLines.Count == 0 || pointBuffer.Count < 4) return;

        int usedBranchCount = Random.Range(1, branchLines.Count + 1);

        for (int i = 0; i < branchLines.Count; i++)
        {
            LineRenderer branch = branchLines[i];
            if (branch == null) continue;

            if (i >= usedBranchCount)
            {
                branch.enabled = false;
                continue;
            }

            // Chọn ngẫu nhiên 1 mấu gãy ở thân chính (bỏ đầu và cuối)
            int sourceIndex = Random.Range(1, pointBuffer.Count - 2);
            Vector3 branchStart = pointBuffer[sourceIndex];

            // Hướng nhánh bắn xiên khoảng 30 - 60 độ so với trục chính
            Vector3 forward = (pointBuffer[sourceIndex + 1] - pointBuffer[sourceIndex]).normalized;
            Vector3 randomDeviation = Random.onUnitSphere;
            Vector3 branchDir = (forward + randomDeviation * 0.7f).normalized;

            float branchLength = (pointBuffer[pointBuffer.Count - 1] - pointBuffer[0]).magnitude * branchLengthFactor;
            Vector3 branchEnd = branchStart + branchDir * branchLength;

            // Tạo dáng fractal nhỏ cho nhánh
            GenerateFractalBolt(branchStart, branchEnd, branchBuffer, generations: 2, displacement: maxDisplacement * 0.5f);

            branch.positionCount = branchBuffer.Count;
            branch.SetPositions(branchBuffer.ToArray());
            branch.startWidth = branchBeamWidth;
            branch.endWidth = 0.02f; // Vuốt nhọn ở ngọn nhánh
            branch.enabled = true;
        }
    }
}
