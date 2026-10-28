#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Công cụ Editor: tự sinh Material + Prefab cho TargetReticleParticleVfx từ 5 texture lớp reticle.
/// Menu: Tools/Valkyria/VFX/Build Target Reticle Prefab
/// </summary>
public static class TargetReticlePrefabBuilder
{
    private const string TexDir = "Assets/Image/VFX/TargetReticle";
    private const string MatDir = "Assets/Material/VFX/TargetReticle";
    private const string PrefabDir = "Assets/Prefabs/VFX";
    private const string PrefabPath = PrefabDir + "/TargetReticleVfx.prefab";

    private enum Anim { SpinCW, SpinCCW, Pulse }

    private struct LayerDef 
    {
        public string name, texture;
        public float size;
        public Anim anim;
        public float speed;   // độ/giây cho Spin, chu kỳ (giây) cho Pulse
        public float pulse;   // biên độ co giãn cho Pulse
        public int order;
    }

    private static readonly LayerDef[] Layers =
    {
        new LayerDef { name = "1_OuterTicks", texture = "Tex_Reticle_OuterTicks", size = 0.75f, anim = Anim.SpinCW,  speed = 25f,  order = 0 },
        new LayerDef { name = "2_DashedRing", texture = "Tex_Reticle_DashedRing", size = 0.58f, anim = Anim.SpinCCW, speed = 40f,  order = 1 },
        new LayerDef { name = "3_Brackets",   texture = "Tex_Reticle_Brackets",   size = 0.44f, anim = Anim.Pulse,   speed = 1.2f, pulse = 0.10f, order = 2 },
        new LayerDef { name = "4_CoreRing",   texture = "Tex_Reticle_CoreRing",   size = 0.28f, anim = Anim.Pulse,   speed = 0.9f, pulse = 0.12f, order = 3 },
        new LayerDef { name = "5_Pointers",   texture = "Tex_Reticle_Pointers",   size = 0.50f, anim = Anim.Pulse,   speed = 1.2f, pulse = 0.12f, order = 4 },
    };

    [MenuItem("Tools/Valkyria/VFX/🎯 Tạo Prefab Reticle Chọn Mục Tiêu (Target Reticle)", false, 12)]
    public static void Build()
    {
        EnsureFolder(MatDir);
        EnsureFolder(PrefabDir);

        Shader shader = Shader.Find("Valkyria/VFX/ParticleAlwaysOnTop");
        if (shader == null)
        {
            Debug.LogError("[TargetReticle] Không tìm thấy shader Valkyria/VFX/ParticleAlwaysOnTop");
            return;
        }

        var root = new GameObject("TargetReticleVfx");
        var vfx = root.AddComponent<TargetReticleParticleVfx>();
        var psList = new ParticleSystem[Layers.Length];

        for (int i = 0; i < Layers.Length; i++)
        {
            var def = Layers[i];
            Material mat = CreateMaterial(def, shader);

            var go = new GameObject(def.name);
            go.transform.SetParent(root.transform, false);
            go.transform.localRotation = Quaternion.identity; // đứng dọc, luôn hướng về Camera

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ConfigureParticle(ps, def, mat);
            psList[i] = ps;
        }

        var so = new SerializedObject(vfx);
        var prop = so.FindProperty("layers");
        prop.arraySize = psList.Length;
        for (int i = 0; i < psList.Length; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = psList[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Selection.activeObject = asset;
        EditorGUIUtility.PingObject(asset);
        Debug.Log("[TargetReticle] Đã tạo prefab: " + PrefabPath);
    }

    private static Material CreateMaterial(LayerDef def, Shader shader)
    {
        string path = $"{MatDir}/Mat_{def.texture.Replace("Tex_", "")}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;

        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{def.texture}.jpg");
        if (tex == null) Debug.LogWarning("[TargetReticle] Thiếu texture: " + def.texture);
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_EmissionMultiplier", 1.5f);
        mat.SetFloat("_ZTest", 8f);      // Always: reticle đứng dọc ở thân, không bị model che
        mat.SetFloat("_SrcBlend", 1f);   // One
        mat.SetFloat("_DstBlend", 1f);   // One => Additive, nền đen tự biến mất
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void ConfigureParticle(ParticleSystem ps, LayerDef def, Material mat)
    {
        bool spin = def.anim != Anim.Pulse;
        float lifetime = spin ? 3600f : def.speed;

        var main = ps.main;
        main.playOnAwake = true;
        main.loop = !spin;
        main.duration = spin ? 1f : def.speed;
        main.startLifetime = lifetime;
        main.startSpeed = 0f;
        main.startSize = def.size;
        main.startRotation = 0f;
        main.startColor = Color.white;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 4;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

        var shape = ps.shape;
        shape.enabled = false;

        if (spin)
        {
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            float dir = def.anim == Anim.SpinCW ? -1f : 1f;
            rot.z = new ParticleSystem.MinMaxCurve(dir * def.speed * Mathf.Deg2Rad);
        }
        else
        {
            // Nhịp thở lặp mượt: 1 → (1 - biên độ) → 1
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            var curve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.5f, 1f - def.pulse),
                new Keyframe(1f, 1f));
            for (int k = 0; k < curve.length; k++) curve.SmoothTangents(k, 0f);
            sol.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.alignment = ParticleSystemRenderSpace.View; // Billboard hướng về Camera
        r.sharedMaterial = mat;
        r.sortingOrder = def.order;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string[] parts = path.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
#endif
