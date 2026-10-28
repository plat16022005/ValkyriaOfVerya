#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Editor Tool] Tự động khởi tạo trọn gói Prefab Hiệu Ứng Điện Giật (VFX_ElectricShock_Body.prefab):
/// - Tự tạo Material Additive URP từ Texture Flipbook 2x2 tia sét và tia lửa Sparks.
/// - Tự cấu hình 3 Lớp Particle:
///     1. ElectricArcs: Tia sét giật bám quanh người (Flipbook 2x2, Noise méo mó, Lifetime siêu ngắn 0.08s).
///     2. ElectricSparks: Tia lửa hồ quang bắn văng ra ngoài (Stretched Billboard).
///     3. BodyFlashGlow: Quầng sáng chớp tắt toàn thân.
/// - Lưu sẵn vào Assets/Resources/VFX/ và Assets/Prefabs/VFX/Partical/ để dùng ngay.
/// </summary>
public static class ElectricShockVfxPrefabGenerator
{
    private const string MENU_PATH = "Tools/Valkyria/VFX/⚡ Tạo Prefab Điện Giật (VFX_ElectricShock_Body)";
    private const string CONTEXT_MENU = "GameObject/VFX/Valkyria/⚡ Prefab Điện Giật (VFX_ElectricShock_Body)";
    private const string RESOURCES_VFX_DIR = "Assets/Resources/VFX";
    private const string PREFABS_VFX_DIR = "Assets/Prefabs/VFX/Partical";
    private const string MAT_DIR = "Assets/Material/VFX";

    private const string PREFAB_RESOURCE_PATH = "Assets/Resources/VFX/VFX_ElectricShock_Body.prefab";
    private const string PREFAB_PARTICAL_PATH = "Assets/Prefabs/VFX/Partical/VFX_ElectricShock_Body.prefab";

    private const string TEX_FLIPBOOK_PATH = "Assets/Image/VFX/Electric/Tex_Electric_Flipbook_2x2.jpg";
    private const string TEX_SPARKS_PATH = "Assets/Image/VFX/Electric/Tex_Electric_Sparks.jpg";

    private const string MAT_ARCS_PATH = "Assets/Material/VFX/Mat_Electric_Arcs_Additive.mat";
    private const string MAT_SPARKS_PATH = "Assets/Material/VFX/Mat_Electric_Sparks_Additive.mat";

    [MenuItem(MENU_PATH, false, 17)]
    [MenuItem(CONTEXT_MENU, false, 17)]
    public static GameObject GeneratePrefabMenu()
    {
        return GeneratePrefab();
    }

    [InitializeOnLoadMethod]
    private static void AutoEnsurePrefabExists()
    {
        EditorApplication.delayCall += () =>
        {
            if (!File.Exists(PREFAB_RESOURCE_PATH))
            {
                GeneratePrefab();
            }
        };
    }

    public static GameObject GeneratePrefab()
    {
        EnsureDirectories();

        // 1. Khởi tạo / Nạp các Material Additive URP
        Material arcsMat = CreateOrGetMaterial(MAT_ARCS_PATH, TEX_FLIPBOOK_PATH, new Color(0.1f, 0.9f, 1f, 1f));
        Material sparksMat = CreateOrGetMaterial(MAT_SPARKS_PATH, TEX_SPARKS_PATH, new Color(0.2f, 0.95f, 1f, 1f));

        // 2. Tạo Root GameObject
        GameObject rootGo = new GameObject("VFX_ElectricShock_Body");
        ElectricShockVfx controller = rootGo.AddComponent<ElectricShockVfx>();

        // 3. Tạo Layer 1: Tia điện chính ôm quanh cơ thể (Electric Arcs)
        GameObject arcsGo = new GameObject("1_ElectricArcs");
        arcsGo.transform.SetParent(rootGo.transform, false);
        arcsGo.transform.localPosition = new Vector3(0f, 0.85f, 0f); // Tâm ở ngực nhân vật
        ParticleSystem arcsPs = SetupElectricArcsParticle(arcsGo, arcsMat);

        // 4. Tạo Layer 2: Tia lửa hồ quang bắn li ti ra ngoài (Sparks)
        GameObject sparksGo = new GameObject("2_ElectricSparks");
        sparksGo.transform.SetParent(rootGo.transform, false);
        sparksGo.transform.localPosition = new Vector3(0f, 0.85f, 0f);
        ParticleSystem sparksPs = SetupElectricSparksParticle(sparksGo, sparksMat);

        // 5. Tạo Layer 3: Quầng chớp sáng toàn thân (Flash / Pulse)
        GameObject flashGo = new GameObject("3_BodyFlashGlow");
        flashGo.transform.SetParent(rootGo.transform, false);
        flashGo.transform.localPosition = new Vector3(0f, 0.85f, 0f);
        ParticleSystem flashPs = SetupFlashGlowParticle(flashGo, sparksMat);

        // Gán tham chiếu vào ElectricShockVfx
        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("electricArcsPs").objectReferenceValue = arcsPs;
        so.FindProperty("electricSparksPs").objectReferenceValue = sparksPs;
        so.FindProperty("flashGlowPs").objectReferenceValue = flashPs;
        so.ApplyModifiedPropertiesWithoutUndo();

        // 6. Lưu Prefab vào Resources và Prefabs/VFX/Partical
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(rootGo, PREFAB_RESOURCE_PATH);
        if (Directory.Exists(PREFABS_VFX_DIR))
        {
            PrefabUtility.SaveAsPrefabAsset(rootGo, PREFAB_PARTICAL_PATH);
        }

        Object.DestroyImmediate(rootGo);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"<color=#00E5FF><b>[ElectricShockVfxPrefabGenerator]</b> Đã tạo thành công Prefab Điện Giật tại: {PREFAB_RESOURCE_PATH}</color>");
        return savedPrefab;
    }

    private static ParticleSystem SetupElectricArcsParticle(GameObject go, Material mat)
    {
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();

        if (renderer != null && mat != null)
        {
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        var main = ps.main;
        main.duration = 1.0f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.06f, 0.12f); // Chớp tắt siêu nhanh
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
        main.startColor = new Color(0.85f, 0.95f, 1f, 1f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.playOnAwake = true;

        var emission = ps.emission;
        emission.rateOverTime = 22f;
        // Giật gián đoạn tạo nhịp điệu co cơ
        emission.SetBursts(new ParticleSystem.Burst[]
        {
            new ParticleSystem.Burst(0.12f, 4, 6),
            new ParticleSystem.Burst(0.55f, 5, 8)
        });

        // Bao quanh thân người (Box chiều cao 1.6m, rộng 0.6m)
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.55f, 1.5f, 0.55f);

        // Texture Sheet Flipbook 2x2 (4 thế sét khác nhau)
        var tsa = ps.textureSheetAnimation;
        tsa.enabled = true;
        tsa.numTilesX = 2;
        tsa.numTilesY = 2;
        tsa.animation = ParticleSystemAnimationType.WholeSheet;
        tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 3f);
        tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 4f);

        // Noise Module: Rung lắc, méo mó tia sét
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 1.8f;
        noise.frequency = 4.0f;
        noise.scrollSpeed = 6.0f;

        // Color Over Lifetime
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = grad;

        return ps;
    }

    private static ParticleSystem SetupElectricSparksParticle(GameObject go, Material mat)
    {
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();

        if (renderer != null && mat != null)
        {
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = -0.05f;
            renderer.lengthScale = 2.0f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        var main = ps.main;
        main.duration = 1.0f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 4.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
        main.startColor = new Color(0.9f, 1f, 1f, 1f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.playOnAwake = true;

        var emission = ps.emission;
        emission.rateOverTime = 14f;
        emission.SetBursts(new ParticleSystem.Burst[]
        {
            new ParticleSystem.Burst(0.12f, 3, 5),
            new ParticleSystem.Burst(0.55f, 4, 7)
        });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.45f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0f, 0.7f, 1f), 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = grad;

        return ps;
    }

    private static ParticleSystem SetupFlashGlowParticle(GameObject go, Material mat)
    {
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();

        if (renderer != null && mat != null)
        {
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        var main = ps.main;
        main.duration = 1.0f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(1.8f, 2.4f);
        main.startColor = new Color(0.2f, 0.85f, 1f, 0.35f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.playOnAwake = true;

        var emission = ps.emission;
        emission.rateOverTime = 3f;
        emission.SetBursts(new ParticleSystem.Burst[]
        {
            new ParticleSystem.Burst(0.12f, 1, 1),
            new ParticleSystem.Burst(0.55f, 1, 1)
        });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.2f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.4f, 0.3f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = grad;

        return ps;
    }

    private static Material CreateOrGetMaterial(string matPath, string texPath, Color tintColor)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat != null) return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Mobile/Particles/Additive")
            ?? Shader.Find("Sprites/Default");

        mat = new Material(shader);
        mat.name = Path.GetFileNameWithoutExtension(matPath);

        Texture tex = AssetDatabase.LoadAssetAtPath<Texture>(texPath);
        if (tex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tintColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tintColor);

        // Thiết lập Blend Mode Additive & Transparent cho URP
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 1f);     // Additive
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);

        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 100;

        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }

    private static void EnsureDirectories()
    {
        if (!Directory.Exists(RESOURCES_VFX_DIR)) Directory.CreateDirectory(RESOURCES_VFX_DIR);
        if (!Directory.Exists(PREFABS_VFX_DIR)) Directory.CreateDirectory(PREFABS_VFX_DIR);
        if (!Directory.Exists(MAT_DIR)) Directory.CreateDirectory(MAT_DIR);
    }
}
#endif
