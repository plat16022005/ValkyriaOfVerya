#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Editor Tool] Tự động khởi tạo trọn gói Prefab Hiệu Ứng Chỉ Định Lượt BẰNG PARTICLE SYSTEM (VFX_TurnIndicator_Particle.prefab):
/// 1. Vòng tròn ma pháp chân (1_GroundRing): Dùng ParticleSystem HorizontalBillboard (nằm song song mặt đất),
///    tự động xoay quanh tâm và fade alpha mượt mà.
/// 2. Hào quang bốc lên từ chân (2_GroundSparks): Các hạt bụi sáng li ti bay từ sàn lên thân nhân vật.
/// 3. Mũi tên tam giác trên đầu (3_HeadArrow): Dùng ParticleSystem Billboard (luôn hướng về Camera),
///    tự động nhấp nháy phát sáng và bám theo đỉnh đầu.
/// - Lưu sẵn vào Assets/Resources/VFX/TurnIndicator/ và Assets/Prefabs/VFX/TurnIndicator/ để dùng ngay.
/// </summary>
public static class TurnIndicatorPrefabGenerator
{
    private const string MENU_PATH = "Tools/Valkyria/VFX/🎯 Tạo Prefab Chỉ Định Lượt Bằng Particle (Turn Indicator)";
    private const string CONTEXT_MENU = "GameObject/VFX/Valkyria/🎯 Prefab Chỉ Định Lượt Particle (Turn Indicator)";

    private const string RESOURCES_DIR = "Assets/Resources/VFX/TurnIndicator";
    private const string PREFABS_DIR = "Assets/Prefabs/VFX/TurnIndicator";

    private const string PREFAB_RESOURCE_PATH = "Assets/Resources/VFX/TurnIndicator/VFX_TurnIndicator_Particle.prefab";
    private const string PREFAB_DIR_PATH = "Assets/Prefabs/VFX/TurnIndicator/VFX_TurnIndicator_Particle.prefab";

    private const string MAT_GROUND_RING_PATH = "Assets/Material/VFX/TurnIndicator/Mat_TurnIndicator_GroundRing_Particle.mat";
    private const string MAT_HEAD_ARROW_PATH = "Assets/Material/VFX/TurnIndicator/Mat_TurnIndicator_Arrow_Particle.mat";

    [MenuItem(MENU_PATH, false, 18)]
    [MenuItem(CONTEXT_MENU, false, 18)]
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

        // 1. Nạp Material Particle
        Material groundRingMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_GROUND_RING_PATH);
        Material headArrowMat = AssetDatabase.LoadAssetAtPath<Material>(MAT_HEAD_ARROW_PATH);

        if (groundRingMat == null)
        {
            Debug.LogWarning($"[TurnIndicatorPrefabGenerator] Không tìm thấy Material vòng tròn tại: {MAT_GROUND_RING_PATH}");
        }
        if (headArrowMat == null)
        {
            Debug.LogWarning($"[TurnIndicatorPrefabGenerator] Không tìm thấy Material mũi tên tại: {MAT_HEAD_ARROW_PATH}");
        }

        // 2. Tạo Root GameObject
        GameObject rootGo = new GameObject("VFX_TurnIndicator_Particle");
        TurnIndicatorParticleVfx controller = rootGo.AddComponent<TurnIndicatorParticleVfx>();

        // 3. Tạo Layer 1: Vòng tròn ma pháp chân (Ground Ring Horizontal Billboard)
        GameObject groundRingGo = new GameObject("1_GroundRing");
        groundRingGo.transform.SetParent(rootGo.transform, false);
        groundRingGo.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        ParticleSystem groundRingPs = SetupGroundRingParticle(groundRingGo, groundRingMat);

        // 4. Tạo Layer 2: Mũi tên tam giác trên đầu (Head Arrow Billboard)
        GameObject headArrowGo = new GameObject("2_HeadArrow");
        headArrowGo.transform.SetParent(rootGo.transform, false);
        headArrowGo.transform.localPosition = new Vector3(0f, 2.5f, 0f);
        ParticleSystem headArrowPs = SetupHeadArrowParticle(headArrowGo, headArrowMat);

        // 5. Tạo Layer 3: Các đốm sáng li ti bay lên từ chân (Ground Sparks / Motes)
        GameObject sparksGo = new GameObject("3_GroundSparks");
        sparksGo.transform.SetParent(rootGo.transform, false);
        sparksGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        ParticleSystem sparksPs = SetupGroundSparksParticle(sparksGo, groundRingMat);

        // Gán Serialized Fields vào component TurnIndicatorParticleVfx
        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("groundRingPs").objectReferenceValue = groundRingPs;
        so.FindProperty("headArrowPs").objectReferenceValue = headArrowPs;
        so.FindProperty("groundSparksPs").objectReferenceValue = sparksPs;
        so.ApplyModifiedPropertiesWithoutUndo();

        // 6. Lưu thành Prefab
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(rootGo, PREFAB_RESOURCE_PATH);
        if (Directory.Exists(PREFABS_DIR))
        {
            PrefabUtility.SaveAsPrefabAsset(rootGo, PREFAB_DIR_PATH);
        }

        Object.DestroyImmediate(rootGo);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"<color=#00E5FF><b>[TurnIndicatorPrefabGenerator]</b> Đã tạo thành công Prefab Chỉ Định Lượt BẰNG PARTICLE tại: {PREFAB_RESOURCE_PATH}</color>");
        return savedPrefab;
    }

    private static ParticleSystem SetupGroundRingParticle(GameObject go, Material mat)
    {
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();

        if (renderer != null && mat != null)
        {
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = 0;
            renderer.sortingFudge = 0f;
        }

        var main = ps.main;
        main.duration = 1.0f;
        main.loop = true;
        main.startLifetime = 1.0f;
        main.startSpeed = 0f;
        main.startSize = 1.6f;
        main.startColor = new Color(0.0f, 0.95f, 1.0f, 1.0f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.playOnAwake = false;

        var emission = ps.emission;
        emission.rateOverTime = 1f;

        var shape = ps.shape;
        shape.enabled = false;

        // Tự động xoay tròn quanh tâm ma pháp
        var rotation = ps.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = 50f * Mathf.Deg2Rad;

        // Fade in & Fade out alpha mượt mà
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = grad;

        return ps;
    }

    private static ParticleSystem SetupHeadArrowParticle(GameObject go, Material mat)
    {
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();

        if (renderer != null && mat != null)
        {
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = 105;
            renderer.sortingFudge = -100f;
        }

        var main = ps.main;
        main.duration = 1.0f;
        main.loop = true;
        main.startLifetime = 1.0f;
        main.startSpeed = 0f;
        main.startSize = 0.55f;
        main.startColor = new Color(0.0f, 0.95f, 1.0f, 1.0f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.playOnAwake = false;

        var emission = ps.emission;
        emission.rateOverTime = 1f;

        var shape = ps.shape;
        shape.enabled = false;

        // Nhấp nháy mượt mà
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = grad;

        // Size co giãn nhẹ (Pulsing)
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        AnimationCurve curve = new AnimationCurve();
        curve.AddKey(0f, 0.85f);
        curve.AddKey(0.5f, 1.05f);
        curve.AddKey(1f, 0.85f);
        size.size = new ParticleSystem.MinMaxCurve(1f, curve);

        return ps;
    }

    private static ParticleSystem SetupGroundSparksParticle(GameObject go, Material mat)
    {
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();

        if (renderer != null && mat != null)
        {
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = 102;
            renderer.sortingFudge = -60f;
        }

        var main = ps.main;
        main.duration = 1.0f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
        main.startColor = new Color(0.0f, 0.95f, 1.0f, 0.8f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.playOnAwake = false;

        var emission = ps.emission;
        emission.rateOverTime = 8f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.65f;
        shape.rotation = new Vector3(90f, 0f, 0f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = grad;

        return ps;
    }

    private static void EnsureDirectories()
    {
        if (!Directory.Exists(RESOURCES_DIR))
        {
            Directory.CreateDirectory(RESOURCES_DIR);
        }
        if (!Directory.Exists(PREFABS_DIR))
        {
            Directory.CreateDirectory(PREFABS_DIR);
        }
    }
}
#endif
