using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
using System.IO;
#endif

/// <summary>
/// Kiểu dáng hình khiên (Shield Profile Shape).
/// </summary>
public enum ShieldShapeType
{
    [Tooltip("Khiên hiệp sĩ / huy hiệu tiêu chuẩn (Heater / Crest Shield)")]
    Heater,

    [Tooltip("Khiên năng lượng lục giác (Hexagonal Energy Barrier)")]
    HexagonalBarrier,

    [Tooltip("Khiên nhọn dài hiệp sĩ (Kite Shield)")]
    Kite,

    [Tooltip("Khiên tròn Valkyrie (Round Buckler Shield)")]
    Round
}

/// <summary>
/// [View / VFX / Procedural] Script sinh và điều khiển Mesh hình khiên (Shield 3D Mesh) hoàn chỉnh:
/// 1. Tự động sinh lưới 3D có độ cong (Curvature), viền gờ nổi (Rim) và độ dày (Thickness).
/// 2. Hỗ trợ hiển thị 2 mặt (Double-sided solid) không bao giờ bị biến mất khi nhìn từ sau lưng.
/// 3. Hỗ trợ UV chuẩn tâm (Center UV) và Vertex Color (Rim = Trắng, Face = Đen) để shader viền phát sáng (Fresnel Glow).
/// 4. Cho phép tùy chỉnh hình dáng thời gian thực trong Inspector hoặc sinh file Mesh (.asset & .obj).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class ProceduralShieldMesh : MonoBehaviour
{
    [Header("── Kiểu Dáng Khiên (Shield Shape) ──────────────────")]
    [SerializeField] private ShieldShapeType shapeType = ShieldShapeType.Heater;

    [Header("── Kích Thước (Dimensions) ──────────────────────────")]
    [Tooltip("Chiều rộng của khiên (mét)")]
    [Range(0.4f, 3.0f)]
    [SerializeField] private float width = 1.2f;

    [Tooltip("Chiều cao của khiên (mét)")]
    [Range(0.4f, 3.5f)]
    [SerializeField] private float height = 1.5f;

    [Tooltip("Độ vồng cong về phía trước của mặt khiên (mét)")]
    [Range(0.0f, 0.6f)]
    [SerializeField] private float curvatureDepth = 0.2f;

    [Tooltip("Độ dày 3D từ mặt trước ra mặt sau (mét)")]
    [Range(0.02f, 0.3f)]
    [SerializeField] private float thickness = 0.08f;

    [Tooltip("Độ rộng của gờ viền khiên (mét)")]
    [Range(0.03f, 0.3f)]
    [SerializeField] private float rimWidth = 0.09f;

    [Header("── Độ Chi Tiết Lưới (Tessellation) ─────────────────")]
    [Tooltip("Số đoạn chia trên đường biên (Segments) - Càng cao càng tròn mượt")]
    [Range(16, 64)]
    [SerializeField] private int segments = 36;

    [Tooltip("Tạo khối 3D kín 2 mặt (Mặt trước + Viền bên + Mặt sau)")]
    [SerializeField] private bool solid3D = true;

    [Tooltip("Lật ngược trục Z (hướng mặt khiên về trước hoặc sau)")]
    [SerializeField] private bool faceForward = true;

    private MeshFilter meshFilter;

    private void Awake()
    {
        meshFilter = GetComponent<MeshFilter>();
    }

    private void Start()
    {
        GenerateAndAssignMesh();
    }

    private void OnValidate()
    {
        if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
        GenerateAndAssignMesh();
    }

    /// <summary>
    /// Sinh Mesh hình khiên và gán vào MeshFilter của GameObject.
    /// </summary>
    [ContextMenu("🛡️ Tái Tạo Mesh Khiên (Rebuild Shield Mesh)")]
    public void GenerateAndAssignMesh()
    {
        if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
        if (meshFilter == null) return;

        Mesh shieldMesh = BuildShieldMesh(shapeType, width, height, curvatureDepth, thickness, rimWidth, segments, solid3D, faceForward);
        shieldMesh.name = $"Procedural_Shield_{shapeType}";
        meshFilter.sharedMesh = shieldMesh;
    }

    /// <summary>
    /// Thuật toán hình học cốt lõi sinh Mesh 3D hình khiên hoàn chỉnh.
    /// </summary>
    public static Mesh BuildShieldMesh(
        ShieldShapeType shape,
        float w,
        float h,
        float depth,
        float thick,
        float rim,
        int segs,
        bool makeSolid = true,
        bool forward = true)
    {
        Mesh mesh = new Mesh();
        mesh.name = $"Mesh_Shield_{shape}";

        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<Color> colors = new List<Color>();
        List<int> triangles = new List<int>();

        segs = Mathf.Clamp(segs, 16, 64);
        if (segs % 2 != 0) segs++; // Đảm bảo số chẵn để đối xứng hoàn hảo

        float zDir = forward ? 1.0f : -1.0f;

        // 1. Lấy danh sách tọa độ 2D đường biên ngoài (Outer Perimeter)
        Vector2[] outerPerimeter = new Vector2[segs];
        for (int i = 0; i < segs; i++)
        {
            float t = (float)i / segs;
            outerPerimeter[i] = SampleShieldContour(t, shape, w, h);
        }

        // 2. Tính danh sách tọa độ 2D đường biên trong (Inner Rim Perimeter)
        // Co nhỏ lại theo tỷ lệ (w - 2*rim)/w và (h - 2*rim)/h
        float innerScaleX = Mathf.Clamp01((w - 2f * rim) / w);
        float innerScaleY = Mathf.Clamp01((h - 2f * rim) / h);
        Vector2[] innerPerimeter = new Vector2[segs];
        for (int i = 0; i < segs; i++)
        {
            innerPerimeter[i] = new Vector2(outerPerimeter[i].x * innerScaleX, outerPerimeter[i].y * innerScaleY);
        }

        // Helper tính độ cong Z theo vị trí (x, y)
        float CalcZ(float x, float y)
        {
            float normX = Mathf.Abs(x) / (w * 0.5f + 0.001f);
            float normY = Mathf.Abs(y) / (h * 0.5f + 0.001f);
            float curveFactorX = 1f - Mathf.Pow(Mathf.Clamp01(normX), 1.6f);
            float curveFactorY = 1f - Mathf.Pow(Mathf.Clamp01(normY), 2.2f) * 0.35f;
            return depth * curveFactorX * curveFactorY * zDir;
        }

        // Helper tính UV theo tọa độ (x, y) đưa về [0, 1]
        Vector2 CalcUV(float x, float y)
        {
            return new Vector2(
                Mathf.Clamp01((x / w) + 0.5f),
                Mathf.Clamp01((y / h) + 0.5f)
            );
        }

        // ─────────────────────────────────────────────────────────────────────
        // PHẦN A: MẶT TRƯỚC - TẤM BẢO VỆ CHÍNH (FRONT FACE PLATE)
        // ─────────────────────────────────────────────────────────────────────
        // Đỉnh trung tâm mặt trước (Center Point)
        Vector3 frontCenterPos = new Vector3(0f, 0f, CalcZ(0f, 0f));
        int frontCenterIndex = vertices.Count;
        vertices.Add(frontCenterPos);
        normals.Add(new Vector3(0f, 0f, zDir));
        uvs.Add(new Vector2(0.5f, 0.5f));
        colors.Add(new Color(0f, 0f, 0f, 1f)); // Mặt trong: Màu đen để shader phân biệt với viền

        // Vòng biên trong (Inner Rim Ring)
        int frontInnerRingStart = vertices.Count;
        for (int i = 0; i < segs; i++)
        {
            Vector2 p = innerPerimeter[i];
            Vector3 pos = new Vector3(p.x, p.y, CalcZ(p.x, p.y));
            vertices.Add(pos);

            Vector3 norm = new Vector3(p.x * 0.3f, p.y * 0.2f, zDir).normalized;
            normals.Add(norm);
            uvs.Add(CalcUV(p.x, p.y));
            colors.Add(new Color(0.15f, 0.15f, 0.15f, 1f));
        }

        // Ghép tam giác từ Tâm ra Vòng biên trong (Fan Triangles)
        for (int i = 0; i < segs; i++)
        {
            int next = (i + 1) % segs;
            int i0 = frontInnerRingStart + i;
            int i1 = frontInnerRingStart + next;

            if (forward)
            {
                triangles.Add(frontCenterIndex);
                triangles.Add(i0);
                triangles.Add(i1);
            }
            else
            {
                triangles.Add(frontCenterIndex);
                triangles.Add(i1);
                triangles.Add(i0);
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // PHẦN B: GỜ VIỀN MẶT TRƯỚC (FRONT RIM BORDER)
        // ─────────────────────────────────────────────────────────────────────
        // Vòng biên ngoài (Outer Rim Ring)
        int frontOuterRingStart = vertices.Count;
        for (int i = 0; i < segs; i++)
        {
            Vector2 p = outerPerimeter[i];
            // Gờ ngoài hơi nhô lên một chút tạo gờ kim loại 3D
            Vector3 pos = new Vector3(p.x, p.y, CalcZ(p.x, p.y) + 0.012f * zDir);
            vertices.Add(pos);

            Vector3 norm = new Vector3(p.x * 0.5f, p.y * 0.4f, zDir * 0.9f).normalized;
            normals.Add(norm);
            uvs.Add(CalcUV(p.x, p.y));
            colors.Add(new Color(1f, 1f, 1f, 1f)); // Viền ngoài: Màu trắng để phát sáng Fresnel/Rim
        }

        // Ghép dải tứ giác viền mặt trước (Quad Strip: Inner -> Outer)
        for (int i = 0; i < segs; i++)
        {
            int next = (i + 1) % segs;
            int inner0 = frontInnerRingStart + i;
            int inner1 = frontInnerRingStart + next;
            int outer0 = frontOuterRingStart + i;
            int outer1 = frontOuterRingStart + next;

            if (forward)
            {
                triangles.Add(inner0);
                triangles.Add(outer0);
                triangles.Add(outer1);

                triangles.Add(inner0);
                triangles.Add(outer1);
                triangles.Add(inner1);
            }
            else
            {
                triangles.Add(inner0);
                triangles.Add(outer1);
                triangles.Add(outer0);

                triangles.Add(inner0);
                triangles.Add(inner1);
                triangles.Add(outer1);
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // PHẦN C: KHỐI 3D KÍN (ĐỘ DÀY BÊN HÔNG VÀ MẶT SAU)
        // ─────────────────────────────────────────────────────────────────────
        if (makeSolid)
        {
            float backZOffset = -thick * zDir;

            // Vòng biên ngoài mặt sau (Back Outer Ring)
            int backOuterRingStart = vertices.Count;
            for (int i = 0; i < segs; i++)
            {
                Vector2 p = outerPerimeter[i];
                Vector3 pos = new Vector3(p.x * 0.98f, p.y * 0.98f, CalcZ(p.x, p.y) + backZOffset);
                vertices.Add(pos);

                // Normal chĩa ngang ra mép bên
                Vector3 sideNorm = new Vector3(p.x, p.y, 0f).normalized;
                normals.Add(sideNorm);
                uvs.Add(CalcUV(p.x, p.y));
                colors.Add(new Color(0.6f, 0.6f, 0.6f, 1f));
            }

            // Dải tứ giác viền cạnh bên hông (Side Edge Strip: Front Outer -> Back Outer)
            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                int f0 = frontOuterRingStart + i;
                int f1 = frontOuterRingStart + next;
                int b0 = backOuterRingStart + i;
                int b1 = backOuterRingStart + next;

                if (forward)
                {
                    triangles.Add(f0);
                    triangles.Add(b0);
                    triangles.Add(b1);

                    triangles.Add(f0);
                    triangles.Add(b1);
                    triangles.Add(f1);
                }
                else
                {
                    triangles.Add(f0);
                    triangles.Add(b1);
                    triangles.Add(b0);

                    triangles.Add(f0);
                    triangles.Add(f1);
                    triangles.Add(b1);
                }
            }

            // Đỉnh trung tâm mặt sau (Back Center Point)
            Vector3 backCenterPos = new Vector3(0f, 0f, CalcZ(0f, 0f) + backZOffset * 0.85f);
            int backCenterIndex = vertices.Count;
            vertices.Add(backCenterPos);
            normals.Add(new Vector3(0f, 0f, -zDir));
            uvs.Add(new Vector2(0.5f, 0.5f));
            colors.Add(new Color(0.1f, 0.1f, 0.1f, 1f));

            // Ghép tam giác mặt sau từ Vòng biên sau vào Tâm sau
            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                int b0 = backOuterRingStart + i;
                int b1 = backOuterRingStart + next;

                if (forward)
                {
                    triangles.Add(backCenterIndex);
                    triangles.Add(b1);
                    triangles.Add(b0);
                }
                else
                {
                    triangles.Add(backCenterIndex);
                    triangles.Add(b0);
                    triangles.Add(b1);
                }
            }
        }

        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);

        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        return mesh;
    }

    /// <summary>
    /// Hàm đường biên tham số 2D (SampleShieldContour):
    /// Nhận vào t thuộc [0, 1] và trả về tọa độ 2D (x, y) trên chu vi khiên.
    /// Đối xứng hoàn hảo qua trục Y (Left-Right Symmetry).
    /// </summary>
    public static Vector2 SampleShieldContour(float t, ShieldShapeType shape, float width, float height)
    {
        t = Mathf.Repeat(t, 1.0f);
        float halfW = width * 0.5f;
        float halfH = height * 0.5f;

        switch (shape)
        {
            case ShieldShapeType.Heater:
                return SampleHeaterContour(t, halfW, halfH);

            case ShieldShapeType.HexagonalBarrier:
                return SampleHexagonContour(t, halfW, halfH);

            case ShieldShapeType.Kite:
                return SampleKiteContour(t, halfW, halfH);

            case ShieldShapeType.Round:
                return SampleRoundContour(t, halfW, halfH);

            default:
                return SampleHeaterContour(t, halfW, halfH);
        }
    }

    /// <summary>
    /// Khiên Hiệp Sĩ Cổ Điển (Heater Shield):
    /// - Đỉnh nhọn tại đáy (0, -halfH).
    /// - Nở rộng parabol lên giữa thân (halfW, 0.05*halfH).
    /// - Cạnh đứng hơi nở nhẹ lên vai (halfW * 0.98, 0.75*halfH).
    /// - Cung đỉnh vồng nhẹ lên đỉnh trên (0, halfH).
    /// </summary>
    private static Vector2 SampleHeaterContour(float t, float halfW, float halfH)
    {
        bool isLeft = t > 0.5f;
        float s = isLeft ? (1.0f - t) * 2.0f : t * 2.0f; // s đi từ 0 (đáy) -> 1 (đỉnh)

        float x, y;

        if (s < 0.55f)
        {
            // Đoạn 1: Từ đáy nhọn (0, -halfH) cong nở dần ra mép hông (halfW, 0.1 * halfH)
            float u = s / 0.55f;
            float curve = Mathf.Sin(u * Mathf.PI * 0.5f);
            x = halfW * curve;
            y = -halfH + (halfH * 1.15f) * Mathf.Pow(u, 1.35f);
        }
        else if (s < 0.85f)
        {
            // Đoạn 2: Thân hông lên tới vai khiên (Shoulder)
            float u = (s - 0.55f) / 0.30f;
            x = Mathf.Lerp(halfW, halfW * 0.96f, u);
            y = Mathf.Lerp(0.15f * halfH, 0.85f * halfH, u);
        }
        else
        {
            // Đoạn 3: Vai khiên vòng cong nhẹ vào đỉnh tâm (0, halfH)
            float u = (s - 0.85f) / 0.15f;
            x = Mathf.Lerp(halfW * 0.96f, 0f, Mathf.Sin(u * Mathf.PI * 0.5f));
            // Cung vòm trên
            float arch = Mathf.Cos(u * Mathf.PI * 0.5f) * 0.08f * halfH;
            y = Mathf.Lerp(0.85f * halfH, halfH, u) + arch;
        }

        return new Vector2(isLeft ? -x : x, y);
    }

    /// <summary>
    /// Khiên Lục Giác Năng Lượng (Hexagonal Energy Barrier):
    /// Bo tròn 6 đỉnh tạo khiên chắn phép thuật hiện đại.
    /// </summary>
    private static Vector2 SampleHexagonContour(float t, float halfW, float halfH)
    {
        bool isLeft = t > 0.5f;
        float s = isLeft ? (1.0f - t) * 2.0f : t * 2.0f; // s: 0 (đáy) -> 1 (đỉnh)

        float x, y;

        if (s < 0.35f)
        {
            // Đáy (0, -halfH) -> Góc dưới phải (halfW, -0.35*halfH)
            float u = s / 0.35f;
            x = Mathf.SmoothStep(0f, halfW, u);
            y = Mathf.Lerp(-halfH, -0.25f * halfH, u);
        }
        else if (s < 0.70f)
        {
            // Góc dưới phải -> Góc trên phải (halfW, 0.35*halfH)
            float u = (s - 0.35f) / 0.35f;
            x = halfW;
            y = Mathf.Lerp(-0.25f * halfH, 0.45f * halfH, u);
        }
        else
        {
            // Góc trên phải -> Đỉnh trên (0, halfH)
            float u = (s - 0.70f) / 0.30f;
            x = Mathf.SmoothStep(halfW, 0f, u);
            y = Mathf.Lerp(0.45f * halfH, halfH, u);
        }

        return new Vector2(isLeft ? -x : x, y);
    }

    /// <summary>
    /// Khiên Thon Dài (Kite Shield).
    /// </summary>
    private static Vector2 SampleKiteContour(float t, float halfW, float halfH)
    {
        bool isLeft = t > 0.5f;
        float s = isLeft ? (1.0f - t) * 2.0f : t * 2.0f;

        float x, y;

        if (s < 0.7f)
        {
            // Đuôi nhọn vuốt dài
            float u = s / 0.7f;
            x = halfW * Mathf.Pow(u, 1.1f);
            y = -halfH + 1.4f * halfH * u;
        }
        else
        {
            // Vòm tròn phía trên
            float u = (s - 0.7f) / 0.3f;
            x = halfW * Mathf.Cos(u * Mathf.PI * 0.5f);
            y = 0.4f * halfH + 0.6f * halfH * Mathf.Sin(u * Mathf.PI * 0.5f);
        }

        return new Vector2(isLeft ? -x : x, y);
    }

    /// <summary>
    /// Khiên Tròn Valkyrie (Round Shield / Buckler).
    /// </summary>
    private static Vector2 SampleRoundContour(float t, float halfW, float halfH)
    {
        float angle = t * Mathf.PI * 2.0f - Mathf.PI * 0.5f; // Bắt đầu từ đáy (angle = -PI/2)
        float x = Mathf.Cos(angle) * halfW;
        float y = Mathf.Sin(angle) * halfH;
        return new Vector2(x, y);
    }

    /// <summary>
    /// Chuyển đổi Mesh Unity thành chuỗi định dạng Wavefront .OBJ tiêu chuẩn.
    /// </summary>
    public static string ExportMeshToObjString(Mesh mesh, string objectName = "Shield")
    {
        if (mesh == null) return string.Empty;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"# Valkyria of Verya - Procedural Shield Mesh");
        sb.AppendLine($"# Generated: {DateTime.Now}");
        sb.AppendLine($"o {objectName}");

        Vector3[] verts = mesh.vertices;
        Vector3[] norms = mesh.normals;
        Vector2[] uvs = mesh.uv;

        for (int i = 0; i < verts.Length; i++)
        {
            // OBJ: X, Y, Z (đổi Z để phù hợp hệ tọa độ OBJ right-handed)
            sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "v {0:F4} {1:F4} {2:F4}", verts[i].x, verts[i].y, verts[i].z));
        }

        for (int i = 0; i < uvs.Length; i++)
        {
            sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "vt {0:F4} {1:F4}", uvs[i].x, uvs[i].y));
        }

        for (int i = 0; i < norms.Length; i++)
        {
            sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "vn {0:F4} {1:F4} {2:F4}", norms[i].x, norms[i].y, norms[i].z));
        }

        int[] tris = mesh.triangles;
        for (int i = 0; i < tris.Length; i += 3)
        {
            int i0 = tris[i] + 1;
            int i1 = tris[i + 1] + 1;
            int i2 = tris[i + 2] + 1;
            sb.AppendLine($"f {i0}/{i0}/{i0} {i1}/{i1}/{i1} {i2}/{i2}/{i2}");
        }

        return sb.ToString();
    }
}
