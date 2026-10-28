using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Editor Utility] Công cụ khởi tạo Mesh và Asset cho hệ thống Băng Nhọn Đâm Lên (Ice Spike Thrust VFX):
/// 1. Sinh Mesh tinh thể băng đơn sắc nhọn (Mesh_Ice_Spike_Single.asset).
/// 2. Sinh Mesh cụm băng chông đâm đất ấn tượng (Mesh_Ice_Spike_Cluster.asset).
/// 3. Khởi tạo Material URP/VFX băng tuyết phát sáng HDR (Mat_Ice_SpikeThrust.mat).
/// 4. Tạo sẵn Prefab VFX đâm băng (VFX_Ice_SpikeThrust_Cluster.prefab & Single.prefab) tương thích hệ thống Area VFX.
/// </summary>
public static class CreateIceSpikeMeshUtility
{
    private const string ModelDirPath = "Assets/Model/VFX";
    private const string MaterialDirPath = "Assets/Material/VFX";
    private const string PrefabDirPath = "Assets/Prefabs/VFX";

    private const string SingleMeshPath = "Assets/Model/VFX/Mesh_Ice_Spike_Single.asset";
    private const string ClusterMeshPath = "Assets/Model/VFX/Mesh_Ice_Spike_Cluster.asset";
    private const string IceMaterialPath = "Assets/Material/VFX/Mat_Ice_SpikeThrust.mat";
    private const string ClusterPrefabPath = "Assets/Prefabs/VFX/VFX_Ice_SpikeThrust_Cluster.prefab";
    private const string SinglePrefabPath = "Assets/Prefabs/VFX/VFX_Ice_SpikeThrust_Single.prefab";

    private const string ShaderName = "Valkyria/VFX/IceCrystalSpike";

    [MenuItem("Tools/Valkyria/VFX/❄️ Generate Ice Spike Meshes & Assets", false, 11)]
    public static void GenerateAllIceAssets()
    {
        EnsureDirectories();

        // 1. Tạo Mesh Unity Native
        Mesh singleMesh = GenerateSingleSpikeMesh();
        SaveOrUpdateMesh(singleMesh, SingleMeshPath);

        Mesh clusterMesh = GenerateClusterSpikeMesh();
        SaveOrUpdateMesh(clusterMesh, ClusterMeshPath);

        // 2. Tạo Material Băng HDR
        Material iceMat = GenerateIceMaterial();

        // 3. Tạo Prefabs
        GeneratePrefab(ClusterPrefabPath, clusterMesh, iceMat, "VFX_Ice_SpikeThrust_Cluster");
        GeneratePrefab(SinglePrefabPath, singleMesh, iceMat, "VFX_Ice_SpikeThrust_Single");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("✅ [Valkyria VFX] Đã sinh thành công Mesh băng nhọn (Single & Cluster), Material HDR và Prefab sẵn sàng sử dụng!");
    }

    private static void EnsureDirectories()
    {
        if (!Directory.Exists(ModelDirPath)) Directory.CreateDirectory(ModelDirPath);
        if (!Directory.Exists(MaterialDirPath)) Directory.CreateDirectory(MaterialDirPath);
        if (!Directory.Exists(PrefabDirPath)) Directory.CreateDirectory(PrefabDirPath);
    }

    private static void SaveOrUpdateMesh(Mesh mesh, string path)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
        }
        else
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
        }
    }

    /// <summary>
    /// Sinh Mesh 1 cột chông băng đơn (Single Sharp Ice Spire):
    /// - Gốc tại Y=0, đỉnh nhọn tại Y=2.5m.
    /// - Cắt diện lăng trụ lục giác vát cạnh sắc nét (faceted hard normals).
    /// </summary>
    public static Mesh GenerateSingleSpikeMesh()
    {
        Mesh mesh = new Mesh();
        mesh.name = "Mesh_Ice_Spike_Single";

        var builder = new CrystalMeshBuilder(2.5f);
        builder.AddCrystal(
            origin: Vector3.zero,
            height: 2.5f,
            baseRadius: 0.36f,
            sides: 6,
            tiltAngleDeg: 1.5f,
            tiltDir: new Vector3(0.3f, 0f, 1f),
            seed: 42
        );

        builder.ApplyToMesh(mesh);
        return mesh;
    }

    /// <summary>
    /// Sinh Mesh cụm chông băng đâm đất (Ice Spike Cluster):
    /// - Gồm 1 cột băng chính cao vút ở giữa (2.65m) đâm thẳng.
    /// - 3 cột băng vệ tinh choãi ra các hướng (1.2m - 1.85m).
    /// - 2 mảnh băng nhọn vát thấp bọc chân đất (0.65m - 0.75m).
    /// - Hợp nhất thành 1 Draw Call duy nhất, tối ưu 100% hiệu năng!
    /// </summary>
    public static Mesh GenerateClusterSpikeMesh()
    {
        Mesh mesh = new Mesh();
        mesh.name = "Mesh_Ice_Spike_Cluster";

        float maxH = 2.65f;
        var builder = new CrystalMeshBuilder(maxH);

        // 1. Cột chính trung tâm (Dominant Center Spire)
        builder.AddCrystal(
            origin: Vector3.zero,
            height: 2.65f,
            baseRadius: 0.38f,
            sides: 6,
            tiltAngleDeg: 2.0f,
            tiltDir: new Vector3(0.2f, 0f, 0.9f),
            seed: 10
        );

        // 2. Cột phụ góc sau trái (Secondary Spire - Left-Back)
        builder.AddCrystal(
            origin: new Vector3(-0.32f, 0f, -0.22f),
            height: 1.85f,
            baseRadius: 0.25f,
            sides: 5,
            tiltAngleDeg: 16.0f,
            tiltDir: new Vector3(-0.75f, 0f, -0.65f),
            seed: 25
        );

        // 3. Cột phụ góc trước phải (Secondary Spire - Right-Forward)
        builder.AddCrystal(
            origin: new Vector3(0.36f, 0f, 0.12f),
            height: 1.55f,
            baseRadius: 0.23f,
            sides: 5,
            tiltAngleDeg: 20.0f,
            tiltDir: new Vector3(0.9f, 0f, 0.3f),
            seed: 37
        );

        // 4. Mảnh nhọn trước trái (Tertiary Shard - Front-Left)
        builder.AddCrystal(
            origin: new Vector3(-0.14f, 0f, 0.34f),
            height: 1.25f,
            baseRadius: 0.19f,
            sides: 5,
            tiltAngleDeg: 24.0f,
            tiltDir: new Vector3(-0.3f, 0f, 0.95f),
            seed: 48
        );

        // 5. Gai băng bọc chân sau phải (Ground Burst Wedge - Back-Right)
        builder.AddCrystal(
            origin: new Vector3(0.26f, 0f, -0.32f),
            height: 0.75f,
            baseRadius: 0.16f,
            sides: 4,
            tiltAngleDeg: 34.0f,
            tiltDir: new Vector3(0.65f, 0f, -0.75f),
            seed: 59
        );

        // 6. Gai băng bọc chân trước phải (Ground Burst Wedge - Front-Right)
        builder.AddCrystal(
            origin: new Vector3(0.18f, 0f, 0.38f),
            height: 0.65f,
            baseRadius: 0.15f,
            sides: 4,
            tiltAngleDeg: 38.0f,
            tiltDir: new Vector3(0.55f, 0f, 0.85f),
            seed: 73
        );

        builder.ApplyToMesh(mesh);
        return mesh;
    }

    /// <summary>
    /// Khởi tạo Material Băng Tinh Thể HDR với Additive Blending hoặc Translucent Shading.
    /// </summary>
    public static Material GenerateIceMaterial()
    {
        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            shader = Shader.Find("Universal Render Pipeline/Lit");
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(IceMaterialPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, IceMaterialPath);
        }
        else
        {
            mat.shader = shader;
        }

        // Cấu hình thông số màu băng HDR phát sáng (Ice Cyan & Cực quang trắng xanh)
        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", new Color(0.2f, 0.72f, 1.1f, 0.75f));
        }
        if (mat.HasProperty("_CoreColor"))
        {
            mat.SetColor("_CoreColor", new Color(0.05f, 0.35f, 0.7f, 0.95f));
        }
        if (mat.HasProperty("_RimColor"))
        {
            mat.SetColor("_RimColor", new Color(1.8f, 2.4f, 3.0f, 1.0f));
        }
        if (mat.HasProperty("_TipColor"))
        {
            mat.SetColor("_TipColor", new Color(2.2f, 2.7f, 3.2f, 1.0f));
        }
        if (mat.HasProperty("_EmissionBoost"))
        {
            mat.SetFloat("_EmissionBoost", 1.6f);
        }
        if (mat.HasProperty("_FresnelPower"))
        {
            mat.SetFloat("_FresnelPower", 2.6f);
        }
        if (mat.HasProperty("_TipGlowPower"))
        {
            mat.SetFloat("_TipGlowPower", 2.2f);
        }
        if (mat.HasProperty("_ThrustProgress"))
        {
            mat.SetFloat("_ThrustProgress", 1.0f);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>
    /// Tạo Prefab chuẩn chỉnh: Origin tại Y=0, Pivot chuẩn sàn, có MeshFilter + MeshRenderer.
    /// </summary>
    private static void GeneratePrefab(string prefabPath, Mesh mesh, Material mat, string goName)
    {
        GameObject go = new GameObject(goName);

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        // Lưu thành Prefab
        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
    }

    /// <summary>
    /// Lớp hỗ trợ dựng hình khối tinh thể góc cạnh (Faceted Crystal Geometry)
    /// </summary>
    private class CrystalMeshBuilder
    {
        private readonly float maxClusterHeight;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();

        public CrystalMeshBuilder(float maxHeight)
        {
            maxClusterHeight = Mathf.Max(0.1f, maxHeight);
        }

        public void AddCrystal(Vector3 origin, float height, float baseRadius, int sides, float tiltAngleDeg, Vector3 tiltDir, int seed)
        {
            Quaternion tiltRot = Quaternion.identity;
            if (tiltAngleDeg > 0.001f && tiltDir.sqrMagnitude > 0.001f)
            {
                Vector3 horizontalDir = new Vector3(tiltDir.x, 0f, tiltDir.z).normalized;
                Vector3 rotAxis = Vector3.Cross(Vector3.up, horizontalDir).normalized;
                tiltRot = Quaternion.AngleAxis(tiltAngleDeg, rotAxis);
            }

            float[] ringsY = { 0f, height * 0.42f, height * 0.76f };
            float[] radMul = { 1.0f, 0.82f, 0.48f };
            float[] twistDeg = { 0f, 12f, 22f };

            // Sinh các vành tiết diện
            Vector3[][] ringPts = new Vector3[3][];
            Vector2[][] ringUvs = new Vector2[3][];

            for (int r = 0; r < 3; r++)
            {
                ringPts[r] = new Vector3[sides];
                ringUvs[r] = new Vector2[sides];

                float y = ringsY[r];
                float rScale = radMul[r];
                float twist = (twistDeg[r] + seed * 17f) * Mathf.Deg2Rad;

                for (int i = 0; i < sides; i++)
                {
                    float angle = (i * 2f * Mathf.PI / sides) + twist;
                    float jitter = 1.0f + 0.14f * Mathf.Sin(i * 2.3f + r * 1.5f + seed);
                    float curRadius = baseRadius * rScale * jitter;

                    Vector3 localPos = new Vector3(Mathf.Cos(angle) * curRadius, y, Mathf.Sin(angle) * curRadius);
                    Vector3 worldPos = origin + tiltRot * localPos;

                    if (r == 0 && worldPos.y < 0f) worldPos.y = 0f;

                    ringPts[r][i] = worldPos;
                    ringUvs[r][i] = new Vector2((float)i / sides, Mathf.Clamp01(worldPos.y / maxClusterHeight));
                }
            }

            // Đỉnh nhọn Apex
            Vector3 localApex = new Vector3(0.02f * Mathf.Sin(seed * 3.1f), height, 0.02f * Mathf.Cos(seed * 2.7f));
            Vector3 apexPos = origin + tiltRot * localApex;
            Vector2 apexUv = new Vector2(0.5f, Mathf.Clamp01(apexPos.y / maxClusterHeight));

            // Tâm đáy
            Vector3 baseCenter = new Vector3(origin.x, 0f, origin.z);
            Vector2 baseCenterUv = new Vector2(0.5f, 0f);

            // Dựng các mặt phẳng đa giác (Flat Shaded Triangles - CW Winding for Unity)
            // Vành 0 -> 1
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Vector3 b0 = ringPts[0][i];
                Vector3 b1 = ringPts[0][next];
                Vector3 t0 = ringPts[1][i];
                Vector3 t1 = ringPts[1][next];

                Vector2 uvB0 = ringUvs[0][i];
                Vector2 uvB1 = next == 0 ? new Vector2(1f, ringUvs[0][next].y) : ringUvs[0][next];
                Vector2 uvT0 = ringUvs[1][i];
                Vector2 uvT1 = next == 0 ? new Vector2(1f, ringUvs[1][next].y) : ringUvs[1][next];

                AddQuad(b0, b1, t1, t0, uvB0, uvB1, uvT1, uvT0);
            }

            // Vành 1 -> 2
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Vector3 b0 = ringPts[1][i];
                Vector3 b1 = ringPts[1][next];
                Vector3 t0 = ringPts[2][i];
                Vector3 t1 = ringPts[2][next];

                Vector2 uvB0 = ringUvs[1][i];
                Vector2 uvB1 = next == 0 ? new Vector2(1f, ringUvs[1][next].y) : ringUvs[1][next];
                Vector2 uvT0 = ringUvs[2][i];
                Vector2 uvT1 = next == 0 ? new Vector2(1f, ringUvs[2][next].y) : ringUvs[2][next];

                AddQuad(b0, b1, t1, t0, uvB0, uvB1, uvT1, uvT0);
            }

            // Vành 2 -> Apex
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Vector3 b0 = ringPts[2][i];
                Vector3 b1 = ringPts[2][next];

                Vector2 uvB0 = ringUvs[2][i];
                Vector2 uvB1 = next == 0 ? new Vector2(1f, ringUvs[2][next].y) : ringUvs[2][next];
                Vector2 curApexUv = new Vector2((uvB0.x + uvB1.x) * 0.5f, apexUv.y);

                AddTriangle(b0, apexPos, b1, uvB0, curApexUv, uvB1);
            }

            // Nắp đáy (Base Cap)
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Vector3 b0 = ringPts[0][i];
                Vector3 b1 = ringPts[0][next];

                Vector2 uvB0 = ringUvs[0][i];
                Vector2 uvB1 = ringUvs[0][next];

                AddTriangle(baseCenter, b1, b0, baseCenterUv, uvB1, uvB0);
            }
        }

        private void AddQuad(Vector3 b0, Vector3 b1, Vector3 t1, Vector3 t0, Vector2 uvB0, Vector2 uvB1, Vector2 uvT1, Vector2 uvT0)
        {
            // Tam giác 1: b0 -> t0 -> t1 (Clockwise nhìn từ ngoài vào)
            AddTriangle(b0, t0, t1, uvB0, uvT0, uvT1);
            // Tam giác 2: b0 -> t1 -> b1 (Clockwise nhìn từ ngoài vào)
            AddTriangle(b0, t1, b1, uvB0, uvT1, uvB1);
        }

        private void AddTriangle(Vector3 p0, Vector3 p1, Vector3 p2, Vector2 uv0, Vector2 uv1, Vector2 uv2)
        {
            // Tính Flat Normal theo chuẩn mặt phẳng
            Vector3 normal = Vector3.Cross(p1 - p0, p2 - p0).normalized;

            int startIndex = vertices.Count;

            vertices.Add(p0);
            vertices.Add(p1);
            vertices.Add(p2);

            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);

            uvs.Add(uv0);
            uvs.Add(uv1);
            uvs.Add(uv2);

            // Vertex Color: Alpha chuyển dần từ 0.2f ở chân đến 1.0f ở đỉnh
            colors.Add(new Color(1f, 1f, 1f, Mathf.Lerp(0.2f, 1f, uv0.y)));
            colors.Add(new Color(1f, 1f, 1f, Mathf.Lerp(0.2f, 1f, uv1.y)));
            colors.Add(new Color(1f, 1f, 1f, Mathf.Lerp(0.2f, 1f, uv2.y)));

            triangles.Add(startIndex);
            triangles.Add(startIndex + 1);
            triangles.Add(startIndex + 2);
        }

        public void ApplyToMesh(Mesh mesh)
        {
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }
    }
}
