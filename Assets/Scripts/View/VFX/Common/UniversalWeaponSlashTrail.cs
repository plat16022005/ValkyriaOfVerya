using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Universal VFX] Quản lý sinh vệt chém kiếm quang (Slash Ribbon Mesh) từ 2 điểm neo Sockets:
/// - Socket Base: Gốc kiếm / Chuôi kiếm.
/// - Socket Tip: Mũi kiếm / Ngọn kiếm.
/// - Sử dụng Procedural Dynamic Mesh nối giữa 2 điểm theo thời gian thực.
/// - Tự động nội suy đường cong (Spline Interpolation) để vệt chém luôn mượt mà kể cả khi vung kiếm cực nhanh.
/// - Nhận sự kiện bắt đầu/kết thúc từ Animation Event (OnAnimSlashStart, OnAnimSlashEnd).
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class UniversalWeaponSlashTrail : MonoBehaviour
{
    [Header("── 1. Hai Điểm Neo Socket ─────────────────────────")]
    [Tooltip("Điểm neo tại gốc/chuôi kiếm (Base Socket)")]
    [SerializeField] private Transform baseSocket;

    [Tooltip("Điểm neo tại mũi kiếm (Tip Socket)")]
    [SerializeField] private Transform tipSocket;

    [Tooltip("Tự động tìm kiếm socket trên nhân vật nếu để trống")]
    [SerializeField] private bool autoFindSocketsIfEmpty = true;

    [Header("── 2. Cấu Hình Thời Gian & Vệt Chém ───────────────")]
    [Tooltip("Thời gian tồn tại của vệt chém trước khi tan biến (giây, chuẩn anime: 0.18s - 0.28s)")]
    [SerializeField] private float trailLifetime = 0.22f;

    [Tooltip("Khoảng cách di chuyển tối thiểu của mũi kiếm để sinh phân đoạn mới (mét)")]
    [SerializeField] private float minVertexDistance = 0.025f;

    [Tooltip("Số điểm nội suy đường cong giữa 2 frame (giúp vệt chém tròn cong mượt, không bị gãy góc)")]
    [Range(1, 6)]
    [SerializeField] private int subdivisionsPerFrame = 3;

    [Tooltip("Đường cong độ mờ dần từ đầu mũi kiếm về đuôi vệt chém (0 = đuôi cũ, 1 = đầu mới)")]
    [SerializeField] private AnimationCurve alphaOverLifetime = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("── 3. Tùy Chỉnh Màu Sắc Động (Runtime Tint) ────────")]
    [Tooltip("Bật cho phép ghi đè màu sắc qua MaterialPropertyBlock (không cần tạo nhiều Material)")]
    [SerializeField] private bool enableDynamicColorOverride = false;

    [ColorUsage(true, true)]
    [SerializeField] private Color overrideBaseColor = new Color(0.2f, 0.8f, 1.0f, 1.0f);

    [ColorUsage(true, true)]
    [SerializeField] private Color overrideCoreColor = new Color(1.5f, 1.5f, 1.5f, 1.0f);

    private struct TrailPoint
    {
        public Vector3 basePos;
        public Vector3 tipPos;
        public float timeCreated;
    }

    private readonly List<TrailPoint> points = new List<TrailPoint>(128);
    private Mesh trailMesh;
    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;
    private MaterialPropertyBlock propBlock;

    private bool isSlashing = false;

    // Bộ đệm tái sử dụng chống rác bộ nhớ (Zero GC Alloc khi chạy)
    private readonly List<Vector3> cachedVertices = new List<Vector3>(256);
    private readonly List<Vector2> cachedUvs = new List<Vector2>(256);
    private readonly List<Color> cachedColors = new List<Color>(256);
    private readonly List<int> cachedTriangles = new List<int>(512);

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");

    public bool IsSlashing => isSlashing;
    public Transform BaseSocket => baseSocket;
    public Transform TipSocket => tipSocket;

    private void Awake()
    {
        meshFilter = GetComponent<MeshFilter>();
        meshRenderer = GetComponent<MeshRenderer>();

        trailMesh = new Mesh
        {
            name = "Procedural_Slash_Ribbon"
        };
        trailMesh.MarkDynamic();
        meshFilter.mesh = trailMesh;

        propBlock = new MaterialPropertyBlock();

        if (autoFindSocketsIfEmpty && (baseSocket == null || tipSocket == null))
        {
            AutoFindSockets();
        }

        if (enableDynamicColorOverride)
        {
            ApplyColorOverride(overrideBaseColor, overrideCoreColor);
        }
    }

    /// <summary>
    /// Kích hoạt vệt chém khi bắt đầu vung kiếm.
    /// Có thể gọi trực tiếp từ Animation Event [OnAnimSlashStart].
    /// </summary>
    public void StartSlash()
    {
        points.Clear();
        isSlashing = true;

        if (baseSocket != null && tipSocket != null)
        {
            RecordPoint(baseSocket.position, tipSocket.position);
        }
    }

    /// <summary>
    /// Kết thúc pha vung kiếm. Vệt kiếm đã vẽ sẽ tiếp tục mờ dần theo thời gian trailLifetime.
    /// Có thể gọi trực tiếp từ Animation Event [OnAnimSlashEnd].
    /// </summary>
    public void EndSlash()
    {
        isSlashing = false;
    }

    /// <summary>
    /// Xóa tức thì toàn bộ vệt chém (khi nhân vật bị ngắt chiêu, trúng đòn choáng hoặc tử trận).
    /// </summary>
    public void ClearTrail()
    {
        isSlashing = false;
        points.Clear();
        if (trailMesh != null)
        {
            trailMesh.Clear();
        }
    }

    /// <summary>
    /// Đổi màu sắc vệt chém thời gian thực theo từng kỹ năng hoặc trạng thái của nhân vật (Hỏa, Lôi, Băng, Cuồng bạo...).
    /// </summary>
    public void ApplyColorOverride(Color baseColor, Color coreColor)
    {
        overrideBaseColor = baseColor;
        overrideCoreColor = coreColor;
        enableDynamicColorOverride = true;

        if (meshRenderer != null)
        {
            meshRenderer.GetPropertyBlock(propBlock);
            propBlock.SetColor(BaseColorId, baseColor);
            propBlock.SetColor(CoreColorId, coreColor);
            meshRenderer.SetPropertyBlock(propBlock);
        }
    }

    /// <summary>
    /// Thiết lập 2 socket từ bên ngoài bằng code nếu sinh vũ khí động.
    /// </summary>
    public void SetSockets(Transform newBaseSocket, Transform newTipSocket)
    {
        baseSocket = newBaseSocket;
        tipSocket = newTipSocket;
    }

    private void LateUpdate()
    {
        float currentTime = Time.time;

        // 1. Thu thập điểm mới khi đang trong pha chém
        if (isSlashing && baseSocket != null && tipSocket != null)
        {
            Vector3 curBase = baseSocket.position;
            Vector3 curTip = tipSocket.position;

            if (points.Count == 0)
            {
                RecordPoint(curBase, curTip);
            }
            else
            {
                TrailPoint lastPoint = points[points.Count - 1];
                float dist = Vector3.Distance(curTip, lastPoint.tipPos);

                if (dist >= minVertexDistance)
                {
                    // Nội suy đường cong mượt mà giữa 2 frame
                    if (subdivisionsPerFrame > 1)
                    {
                        for (int i = 1; i < subdivisionsPerFrame; i++)
                        {
                            float t = (float)i / subdivisionsPerFrame;
                            Vector3 lerpBase = Vector3.Lerp(lastPoint.basePos, curBase, t);
                            Vector3 lerpTip = Vector3.Lerp(lastPoint.tipPos, curTip, t);
                            RecordPoint(lerpBase, lerpTip);
                        }
                    }
                    RecordPoint(curBase, curTip);
                }
            }
        }

        // 2. Xóa các điểm đã quá hạn tồn tại
        int removeCount = 0;
        for (int i = 0; i < points.Count; i++)
        {
            if (currentTime - points[i].timeCreated > trailLifetime)
            {
                removeCount++;
            }
            else
            {
                break;
            }
        }

        if (removeCount > 0)
        {
            points.RemoveRange(0, removeCount);
        }

        // 3. Dựng lại dải tam giác Mesh
        GenerateMesh();
    }

    private void RecordPoint(Vector3 bPos, Vector3 tPos)
    {
        points.Add(new TrailPoint
        {
            basePos = bPos,
            tipPos = tPos,
            timeCreated = Time.time
        });
    }

    private void GenerateMesh()
    {
        trailMesh.Clear();

        int pointCount = points.Count;
        if (pointCount < 2) return;

        cachedVertices.Clear();
        cachedUvs.Clear();
        cachedColors.Clear();
        cachedTriangles.Clear();

        float currentTime = Time.time;

        // Dựng 2 đỉnh (Top và Bottom) cho mỗi điểm neo
        for (int i = 0; i < pointCount; i++)
        {
            TrailPoint p = points[i];
            float age = currentTime - p.timeCreated;
            float lifeRatio = Mathf.Clamp01(1f - (age / trailLifetime)); // 1.0 = mới nhất, 0.0 = sắp biến mất

            // U chạy từ 0 (đuôi vệt chém cũ nhất) đến 1 (đầu mũi kiếm mới nhất)
            float u = (float)i / (pointCount - 1);
            float alpha = alphaOverLifetime.Evaluate(lifeRatio);

            // Chuyển đổi tọa độ World Space sang Local Space của GameObject chứa MeshFilter
            Vector3 localBase = transform.InverseTransformPoint(p.basePos);
            Vector3 localTip = transform.InverseTransformPoint(p.tipPos);

            cachedVertices.Add(localBase); // V = 0: Gốc kiếm
            cachedVertices.Add(localTip);  // V = 1: Mũi kiếm

            cachedUvs.Add(new Vector2(u, 0f));
            cachedUvs.Add(new Vector2(u, 1f));

            Color vertCol = new Color(1f, 1f, 1f, alpha);
            cachedColors.Add(vertCol);
            cachedColors.Add(vertCol);

            // Kết nối các Quad
            if (i < pointCount - 1)
            {
                int baseIdx = i * 2;

                // Tam giác 1
                cachedTriangles.Add(baseIdx);
                cachedTriangles.Add(baseIdx + 1);
                cachedTriangles.Add(baseIdx + 2);

                // Tam giác 2
                cachedTriangles.Add(baseIdx + 2);
                cachedTriangles.Add(baseIdx + 1);
                cachedTriangles.Add(baseIdx + 3);
            }
        }

        trailMesh.SetVertices(cachedVertices);
        trailMesh.SetUVs(0, cachedUvs);
        trailMesh.SetColors(cachedColors);
        trailMesh.SetTriangles(cachedTriangles, 0);
    }

    [ContextMenu("⚡ Tự Động Tìm Socket Base & Tip")]
    public void AutoFindSockets()
    {
        Transform[] allTransforms = transform.root.GetComponentsInChildren<Transform>(true);
        foreach (var t in allTransforms)
        {
            string lowerName = t.name.ToLower();
            if (baseSocket == null && (lowerName.Contains("base") || lowerName.Contains("hilt") || lowerName.Contains("handle") || lowerName.Contains("weapon_root")))
            {
                baseSocket = t;
            }
            else if (tipSocket == null && (lowerName.Contains("tip") || lowerName.Contains("blade_tip") || lowerName.Contains("point") || lowerName.Contains("weapon_tip")))
            {
                tipSocket = t;
            }
        }

        // Nếu vẫn chưa tìm thấy, thử tìm qua CharacterSockets
        if (tipSocket == null)
        {
            var charSockets = transform.root.GetComponentInChildren<CharacterSockets>();
            if (charSockets != null && charSockets.WeaponSocket != null)
            {
                tipSocket = charSockets.WeaponSocket;
            }
        }
    }

    private void OnDisable()
    {
        ClearTrail();
    }

    private void OnDrawGizmosSelected()
    {
        if (baseSocket != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(baseSocket.position, 0.04f);
        }

        if (tipSocket != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(tipSocket.position, 0.04f);
        }

        if (baseSocket != null && tipSocket != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(baseSocket.position, tipSocket.position);
        }
    }
}
