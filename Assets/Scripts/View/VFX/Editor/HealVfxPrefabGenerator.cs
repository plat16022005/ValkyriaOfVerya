#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Editor Tool] Tự động khởi tạo Prefab VFX Hồi Máu (VFX_Heal_Aura.prefab)
/// Chuẩn 3 lớp: Viền Hào Quang Dưới Chân (Ground Ring) + Dấu Thập Bay Lên (Rising Crosses) + Tự Hủy Sau 2 Giây.
/// </summary>
public static class HealVfxPrefabGenerator
{
    private const string MENU_PATH = "GameObject/VFX/Valkyria/✨ Tạo Prefab VFX Hồi Máu (VFX_Heal_Aura)";
    private const string PREFAB_DIR = "Assets/Resources/VFX";
    private const string PREFAB_PATH = "Assets/Resources/VFX/VFX_Heal_Aura.prefab";

    [MenuItem(MENU_PATH, false, 15)]
    public static GameObject GeneratePrefabMenu()
    {
        return GeneratePrefab();
    }

    [InitializeOnLoadMethod]
    private static void AutoEnsurePrefabExists()
    {
        // Tự động kiểm tra nếu Prefab chưa có trong Resources thì tự động tạo một lần
        EditorApplication.delayCall += () =>
        {
            if (!File.Exists(PREFAB_PATH))
            {
                GeneratePrefab();
            }
        };
    }

    public static GameObject GeneratePrefab()
    {
        if (!Directory.Exists(PREFAB_DIR))
        {
            Directory.CreateDirectory(PREFAB_DIR);
            AssetDatabase.Refresh();
        }

        Material ringMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/VFX/Mat_HealRing_Green.mat");
        Material crossMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/VFX/Mat_HealCross_Green.mat");

        // 1. Tạo Root GameObject
        GameObject rootGo = new GameObject("VFX_Heal_Aura");

        // 2. Tạo Layer 1: Vòng tròn dưới chân (Ground Ring Quad)
        GameObject ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        ringGo.name = "1_GroundRing";
        ringGo.transform.SetParent(rootGo.transform, false);
        ringGo.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ringGo.transform.localScale = new Vector3(1.8f, 1.8f, 1.8f);

        // Xóa Collider của Quad để tránh va chạm vật lý
        Collider col = ringGo.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);

        MeshRenderer ringRenderer = ringGo.GetComponent<MeshRenderer>();
        if (ringRenderer != null && ringMat != null)
        {
            ringRenderer.sharedMaterial = ringMat;
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;
        }

        // Gắn script xoay và mờ dần cho vòng tròn
        MagicCircleView circleView = ringGo.AddComponent<MagicCircleView>();
        SerializedObject circleSo = new SerializedObject(circleView);
        circleSo.FindProperty("targetScale").floatValue = 1.8f;
        circleSo.FindProperty("scaleInDuration").floatValue = 0.2f;
        circleSo.FindProperty("rotationSpeed").floatValue = 35f;
        circleSo.FindProperty("autoDestroyLifetime").floatValue = 2.0f;
        circleSo.FindProperty("fadeOutDuration").floatValue = 0.35f;
        if (ringMat != null)
        {
            circleSo.FindProperty("magicCircleMaterial").objectReferenceValue = ringMat;
        }
        circleSo.ApplyModifiedPropertiesWithoutUndo();

        // 3. Tạo Layer 2: Hạt Dấu Thập Tự Bay Lên (Rising Crosses Particle System)
        GameObject crossGo = new GameObject("2_RisingCrosses");
        crossGo.transform.SetParent(rootGo.transform, false);
        crossGo.transform.localPosition = Vector3.zero;
        crossGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        ParticleSystem ps = crossGo.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psRenderer = crossGo.GetComponent<ParticleSystemRenderer>();

        if (psRenderer != null && crossMat != null)
        {
            psRenderer.sharedMaterial = crossMat;
            psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            psRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psRenderer.receiveShadows = false;
        }

        // Cấu hình Particle System Modules
        var main = ps.main;
        main.duration = 1.5f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.32f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 0f); // Giữ dấu + đứng thẳng đẹp mắt
        main.startColor = new Color(0.3f, 1f, 0.6f, 1f);
        main.playOnAwake = true;
        main.stopAction = ParticleSystemStopAction.None;

        var emission = ps.emission;
        emission.rateOverTime = 25f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.65f;
        shape.radiusThickness = 1f;

        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.y = new ParticleSystem.MinMaxCurve(0.3f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.3f;
        noise.frequency = 0.5f;
        noise.scrollSpeed = 0.5f;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) }
        );
        colorOverLifetime.color = grad;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve();
        sizeCurve.AddKey(0f, 0.4f);
        sizeCurve.AddKey(0.3f, 1f);
        sizeCurve.AddKey(1f, 0.1f);
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        // 4. Lưu Prefab vào Assets/Resources/VFX/
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(rootGo, PREFAB_PATH);
        Object.DestroyImmediate(rootGo);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"<color=#50FF70>[HealVfxPrefabGenerator] Đã tạo thành công Prefab VFX hồi máu tại: {PREFAB_PATH}</color>");
        return savedPrefab;
    }
}
#endif
