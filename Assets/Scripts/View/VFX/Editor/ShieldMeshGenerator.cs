#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Editor Utility] Công cụ tạo Mesh hình khiên 3D, Material và Prefab cho hệ thống VFX & Chiến đấu:
/// 1. Sinh các Mesh khiên 3D hoàn chỉnh (.asset và .obj):
///    - Mesh_Shield_Heater (Khiên hiệp sĩ / huy hiệu tiêu chuẩn).
///    - Mesh_Shield_EnergyHex (Khiên năng lượng lục giác).
///    - Mesh_Shield_Kite (Khiên hiệp sĩ nhọn dài).
///    - Mesh_Shield_Round (Khiên tròn Valkyrie).
/// 2. Khởi tạo Material URP Translucent Blue phát sáng năng lượng (Mat_EnergyShield_TranslucentBlue.mat).
/// 3. Khởi tạo Prefab khiên chắn năng lượng (VFX_EnergyShield.prefab).
/// 4. Hỗ trợ tạo nhanh đối tượng khiên trong Hierarchy (GameObject -> 3D Object -> Valkyria -> Shield).
/// </summary>
public static class ShieldMeshGenerator
{
    private const string ModelDirPath = "Assets/Model/VFX";
    private const string MaterialDirPath = "Assets/Material/VFX";
    private const string PrefabDirPath = "Assets/Prefabs/VFX";

    private const string HeaterMeshAssetPath = "Assets/Model/VFX/Mesh_Shield_Heater.asset";
    private const string HeaterMeshObjPath = "Assets/Model/VFX/Mesh_Shield_Heater.obj";

    private const string HexMeshAssetPath = "Assets/Model/VFX/Mesh_Shield_EnergyHex.asset";
    private const string HexMeshObjPath = "Assets/Model/VFX/Mesh_Shield_EnergyHex.obj";

    private const string KiteMeshAssetPath = "Assets/Model/VFX/Mesh_Shield_Kite.asset";
    private const string KiteMeshObjPath = "Assets/Model/VFX/Mesh_Shield_Kite.obj";

    private const string RoundMeshAssetPath = "Assets/Model/VFX/Mesh_Shield_Round.asset";
    private const string RoundMeshObjPath = "Assets/Model/VFX/Mesh_Shield_Round.obj";

    private const string ShieldMaterialPath = "Assets/Material/VFX/Mat_EnergyShield_TranslucentBlue.mat";
    private const string ShieldPrefabPath = "Assets/Prefabs/VFX/VFX_EnergyShield.prefab";

    [MenuItem("Tools/Valkyria/VFX/🛡️ Generate Shield Meshes & Assets", false, 12)]
    public static void GenerateAllShieldAssets()
    {
        EnsureDirectories();

        // 1. Tạo Mesh Heater (Khiên hiệp sĩ chính)
        Mesh heaterMesh = ProceduralShieldMesh.BuildShieldMesh(
            ShieldShapeType.Heater,
            w: 1.25f,
            h: 1.55f,
            depth: 0.22f,
            thick: 0.08f,
            rim: 0.09f,
            segs: 40,
            makeSolid: true,
            forward: true
        );
        heaterMesh.name = "Mesh_Shield_Heater";
        SaveOrUpdateMesh(heaterMesh, HeaterMeshAssetPath);
        ExportObjFile(heaterMesh, HeaterMeshObjPath, "Shield_Heater");

        // 2. Tạo Mesh Energy Hex (Khiên lục giác năng lượng)
        Mesh hexMesh = ProceduralShieldMesh.BuildShieldMesh(
            ShieldShapeType.HexagonalBarrier,
            w: 1.4f,
            h: 1.6f,
            depth: 0.25f,
            thick: 0.06f,
            rim: 0.10f,
            segs: 36,
            makeSolid: true,
            forward: true
        );
        hexMesh.name = "Mesh_Shield_EnergyHex";
        SaveOrUpdateMesh(hexMesh, HexMeshAssetPath);
        ExportObjFile(hexMesh, HexMeshObjPath, "Shield_EnergyHex");

        // 3. Tạo Mesh Kite (Khiên nhọn dài)
        Mesh kiteMesh = ProceduralShieldMesh.BuildShieldMesh(
            ShieldShapeType.Kite,
            w: 1.1f,
            h: 1.8f,
            depth: 0.20f,
            thick: 0.08f,
            rim: 0.08f,
            segs: 36,
            makeSolid: true,
            forward: true
        );
        kiteMesh.name = "Mesh_Shield_Kite";
        SaveOrUpdateMesh(kiteMesh, KiteMeshAssetPath);
        ExportObjFile(kiteMesh, KiteMeshObjPath, "Shield_Kite");

        // 4. Tạo Mesh Round (Khiên tròn)
        Mesh roundMesh = ProceduralShieldMesh.BuildShieldMesh(
            ShieldShapeType.Round,
            w: 1.35f,
            h: 1.35f,
            depth: 0.16f,
            thick: 0.07f,
            rim: 0.08f,
            segs: 40,
            makeSolid: true,
            forward: true
        );
        roundMesh.name = "Mesh_Shield_Round";
        SaveOrUpdateMesh(roundMesh, RoundMeshAssetPath);
        ExportObjFile(roundMesh, RoundMeshObjPath, "Shield_Round");

        // 5. Tạo Material Translucent Blue phát sáng năng lượng
        Material shieldMat = GenerateEnergyShieldMaterial();

        // 6. Tạo Prefab mẫu
        GenerateShieldPrefab(ShieldPrefabPath, heaterMesh, shieldMat, "VFX_EnergyShield");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("✅ [Valkyria VFX] Đã tạo thành công bộ Mesh hình khiên 3D (.asset + .obj), Material Translucent Blue và Prefab VFX!");
    }

    [MenuItem("GameObject/3D Object/Valkyria/🛡️ Shield (Procedural)", false, 10)]
    public static GameObject CreateShieldInHierarchy(MenuCommand menuCommand)
    {
        GameObject shieldGo = new GameObject("Procedural_Shield");
        ProceduralShieldMesh procedural = shieldGo.AddComponent<ProceduralShieldMesh>();

        // Gán Material mẫu nếu có
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ShieldMaterialPath);
        if (mat == null) mat = GenerateEnergyShieldMaterial();

        MeshRenderer mr = shieldGo.GetComponent<MeshRenderer>();
        if (mr != null && mat != null)
        {
            mr.sharedMaterial = mat;
        }

        GameObjectUtility.SetParentAndAlign(shieldGo, menuCommand.context as GameObject);
        Undo.RegisterCreatedObjectUndo(shieldGo, "Create Procedural Shield");
        Selection.activeObject = shieldGo;

        return shieldGo;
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

    private static void ExportObjFile(Mesh mesh, string path, string objName)
    {
        string objString = ProceduralShieldMesh.ExportMeshToObjString(mesh, objName);
        File.WriteAllText(path, objString, System.Text.Encoding.UTF8);
    }

    public static Material GenerateEnergyShieldMaterial()
    {
        EnsureDirectories();

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ShieldMaterialPath);
        Shader urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLitShader == null) urpLitShader = Shader.Find("Standard");

        if (mat == null)
        {
            mat = new Material(urpLitShader);
            AssetDatabase.CreateAsset(mat, ShieldMaterialPath);
        }
        else
        {
            mat.shader = urpLitShader;
        }

        mat.name = "Mat_EnergyShield_TranslucentBlue";

        // Thiết lập chế độ Transparent (Trong suốt) cho URP Lit
        if (mat.HasProperty("_Surface"))
        {
            mat.SetFloat("_Surface", 1f); // 1 = Transparent
        }
        if (mat.HasProperty("_Blend"))
        {
            mat.SetFloat("_Blend", 0f); // 0 = Alpha Blend
        }
        if (mat.HasProperty("_Cull"))
        {
            mat.SetFloat("_Cull", 0f); // 0 = Double Sided (Off)
        }

        // Màu xanh ngọc / lam phát quang trong suốt (Luminous Translucent Blue)
        Color baseColor = new Color(0.20f, 0.68f, 1.0f, 0.50f);
        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", baseColor);
        }
        if (mat.HasProperty("_Color"))
        {
            mat.SetColor("_Color", baseColor);
        }

        // Độ bóng bẩy kim loại & thủy tinh năng lượng
        if (mat.HasProperty("_Smoothness"))
        {
            mat.SetFloat("_Smoothness", 0.92f);
        }
        if (mat.HasProperty("_Metallic"))
        {
            mat.SetFloat("_Metallic", 0.15f);
        }

        // Phát sáng HDR (Emission Cyan / Electric Blue Glow)
        mat.EnableKeyword("_EMISSION");
        Color emissionColor = new Color(0.25f, 0.85f, 2.0f, 1.0f); // HDR Intensity > 1
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.SetColor("_EmissionColor", emissionColor);
        }

        // Cập nhật Render Queue cho vật liệu trong suốt
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        mat.SetOverrideTag("RenderType", "Transparent");

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void GenerateShieldPrefab(string prefabPath, Mesh mesh, Material mat, string goName)
    {
        GameObject go = new GameObject(goName);

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        // Gắn component ProceduralShieldMesh để người dùng có thể tùy chỉnh kích thước bất kỳ lúc nào
        ProceduralShieldMesh procedural = go.AddComponent<ProceduralShieldMesh>();

        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
    }
}
#endif
