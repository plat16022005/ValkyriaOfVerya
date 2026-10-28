#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Editor Tool] Tự động khởi tạo trọn gói Prefab Laser Xuyên Cột (PF_ColumnLaserBeam.prefab):
/// - Tự tạo Material Additive URP phát sáng chuẩn HDR.
/// - Tự tạo 2 LineRenderer (Lõi Core trắng sáng + Hào quang Aura màu Neon).
/// - Tự cấu hình Muzzle Flare, End Impact, và Target Impact Sparks.
/// - Lưu sẵn vào Assets/Resources/VFX/ để kéo thả hoặc load code tức thì.
/// </summary>
public static class ColumnLaserPrefabGenerator
{
    private const string MENU_PATH = "Tools/Valkyria/VFX/⚡ Tạo Prefab Laser Xuyên Cột (PF_ColumnLaserBeam)";
    private const string CONTEXT_MENU = "GameObject/VFX/Valkyria/⚡ Prefab Laser Xuyên Cột (PF_ColumnLaserBeam)";
    private const string VFX_DIR = "Assets/Resources/VFX";
    private const string MAT_DIR = "Assets/Material/VFX";
    private const string PREFAB_PATH = "Assets/Resources/VFX/PF_ColumnLaserBeam.prefab";
    private const string TARGET_IMPACT_PATH = "Assets/Resources/VFX/PF_LaserTargetImpact.prefab";
    private const string MATERIAL_PATH = "Assets/Material/VFX/Mat_LaserBeam_Additive.mat";

    [MenuItem(MENU_PATH, false, 16)]
    [MenuItem(CONTEXT_MENU, false, 16)]
    public static GameObject GenerateLaserPrefabMenu()
    {
        return GeneratePrefab();
    }

    public static GameObject GeneratePrefab()
    {
        EnsureDirectories();

        // 1. Tạo Material Additive URP
        Material laserMat = CreateOrGetLaserMaterial();

        // 2. Tạo Prefab Target Impact (Tia lửa bám ngực từng quái)
        GameObject targetImpactPrefab = CreateOrGetTargetImpactPrefab(laserMat);

        // 3. Tạo Root GameObject của Laser
        GameObject rootGo = new GameObject("PF_ColumnLaserBeam");
        HeroColumnLaserBeam laserComponent = rootGo.AddComponent<HeroColumnLaserBeam>();

        // 4. Tạo LineRenderer Lõi trong (Core Line)
        GameObject coreGo = new GameObject("CoreLine");
        coreGo.transform.SetParent(rootGo.transform, false);
        LineRenderer coreLine = coreGo.AddComponent<LineRenderer>();
        SetupLine(coreLine, laserMat, 0.16f, Color.white, 2);

        // 5. Tạo LineRenderer Hào quang ngoài (Aura Line)
        GameObject auraGo = new GameObject("AuraLine");
        auraGo.transform.SetParent(rootGo.transform, false);
        LineRenderer auraLine = auraGo.AddComponent<LineRenderer>();
        Color cyanAura = new Color(0.15f, 0.85f, 1f, 0.85f);
        SetupLine(auraLine, laserMat, 0.5f, cyanAura, 1);

        // 6. Tạo Muzzle Flare (Tụ sáng đầu nòng)
        GameObject muzzleGo = new GameObject("MuzzleFlare");
        muzzleGo.transform.SetParent(rootGo.transform, false);
        ParticleSystem muzzlePs = CreateSimpleSparksParticle(muzzleGo, laserMat, cyanAura, 20f);
        muzzleGo.SetActive(false);

        // 7. Tạo End Impact (Nổ cuối sàn đấu)
        GameObject endGo = new GameObject("EndImpact");
        endGo.transform.SetParent(rootGo.transform, false);
        ParticleSystem endPs = CreateSimpleSparksParticle(endGo, laserMat, Color.white, 35f);
        endGo.SetActive(false);

        // 8. Gán các trường Serialized vào HeroColumnLaserBeam
        SerializedObject so = new SerializedObject(laserComponent);
        so.FindProperty("coreLine").objectReferenceValue = coreLine;
        so.FindProperty("auraLine").objectReferenceValue = auraLine;
        so.FindProperty("coreWidth").floatValue = 0.16f;
        so.FindProperty("auraWidth").floatValue = 0.5f;
        so.FindProperty("coreColor").colorValue = Color.white;
        so.FindProperty("auraColor").colorValue = cyanAura;
        so.FindProperty("textureScrollSpeed").floatValue = 14f;
        so.FindProperty("muzzleFlarePrefab").objectReferenceValue = muzzleGo;
        so.FindProperty("endImpactPrefab").objectReferenceValue = endGo;
        so.FindProperty("targetImpactPrefab").objectReferenceValue = targetImpactPrefab;
        so.ApplyModifiedProperties();

        // 9. Lưu thành Prefab Asset hoàn chỉnh
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(rootGo, PREFAB_PATH);
        Object.DestroyImmediate(rootGo);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"<color=#00E5FF><b>[ColumnLaserPrefabGenerator]</b> Đã tạo thành công Prefab Laser tại: {PREFAB_PATH}</color>");
        EditorGUIUtility.PingObject(savedPrefab);
        Selection.activeObject = savedPrefab;

        return savedPrefab;
    }

    private static void SetupLine(LineRenderer line, Material mat, float width, Color color, int order)
    {
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.startWidth = width;
        line.endWidth = width;
        line.startColor = color;
        line.endColor = color;
        line.sharedMaterial = mat;
        line.textureMode = LineTextureMode.Tile;
        line.alignment = LineAlignment.View;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sortingOrder = order;
        line.enabled = false;
    }

    private static ParticleSystem CreateSimpleSparksParticle(GameObject go, Material mat, Color color, float rate)
    {
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 0.25f;
        main.startSpeed = 3.5f;
        main.startSize = 0.12f;
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = false;
        main.loop = true;

        var emission = ps.emission;
        emission.rateOverTime = rate;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.15f;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        return ps;
    }

    private static GameObject CreateOrGetTargetImpactPrefab(Material laserMat)
    {
        if (File.Exists(TARGET_IMPACT_PATH))
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(TARGET_IMPACT_PATH);
        }

        GameObject impactGo = new GameObject("PF_LaserTargetImpact");
        CreateSimpleSparksParticle(impactGo, laserMat, new Color(1f, 0.9f, 0.4f), 30f);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(impactGo, TARGET_IMPACT_PATH);
        Object.DestroyImmediate(impactGo);
        return saved;
    }

    private static Material CreateOrGetLaserMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        if (mat != null) return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Mobile/Particles/Additive")
            ?? Shader.Find("Sprites/Default");

        mat = new Material(shader);
        mat.name = "Mat_LaserBeam_Additive";

        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 1f);     // Additive
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);

        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 100;
        AssetDatabase.CreateAsset(mat, MATERIAL_PATH);
        return mat;
    }

    private static void EnsureDirectories()
    {
        if (!Directory.Exists(VFX_DIR)) Directory.CreateDirectory(VFX_DIR);
        if (!Directory.Exists(MAT_DIR)) Directory.CreateDirectory(MAT_DIR);
    }
}
#endif
