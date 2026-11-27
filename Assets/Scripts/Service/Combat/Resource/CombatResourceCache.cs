using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Service / RAM Cache] Bộ nhớ đệm trung tâm lưu trữ toàn bộ Prefab VFX, Material, Texture,
/// HeroStats, HeroSkillConfig, AnimationClip và UI chiến đấu trong RAM.
/// <para>
/// Mục tiêu:
/// 1. Nạp sẵn toàn bộ tài nguyên trong <c>Resources</c> (VFX, Hero, Skill, UI...) ngay tại <c>LoadingScene</c>.
/// 2. Giữ tham chiếu mạnh (Strong Reference) trong RAM cho toàn bộ VFX của các Hero tham chiến,
///    AnimationClip và Material/Shader để phát hoạt ảnh &amp; kỹ năng tức thì (0ms, không bao giờ phải <c>Resources.Load</c> lại khi đang đánh nhau).
/// </para>
/// </summary>
public static class CombatResourceCache
{
    private static readonly Dictionary<string, GameObject> vfxPrefabByPath =
        new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, Material> materialByPath =
        new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, Texture2D> textureByPath =
        new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, HeroStats> heroStatsByKey =
        new Dictionary<string, HeroStats>(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, HeroSkillConfig> heroSkillByKey =
        new Dictionary<string, HeroSkillConfig>(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, GameObject> uiPrefabByPath =
        new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

    // Giữ tham chiếu mạnh trong RAM cho các Prefab, AnimationClip và Material của trận đấu hiện tại
    private static readonly HashSet<GameObject> pinnedCombatPrefabs = new HashSet<GameObject>();
    private static readonly HashSet<AnimationClip> pinnedAnimationClips = new HashSet<AnimationClip>();
    private static readonly HashSet<Material> pinnedMaterials = new HashSet<Material>();
    private static readonly HashSet<Texture> pinnedTextures = new HashSet<Texture>();

    private static bool isCoreResourcesPreloaded = false;

    /// <summary>Đã nạp xong toàn bộ tài nguyên cốt lõi từ thư mục Resources vào RAM hay chưa.</summary>
    public static bool IsCoreResourcesPreloaded => isCoreResourcesPreloaded;

    /// <summary>Tổng số Prefab VFX đang được lưu sẵn trong RAM.</summary>
    public static int CachedVfxCount => pinnedCombatPrefabs.Count;

    /// <summary>Tổng số AnimationClip của các Hero đang được ghim trong RAM.</summary>
    public static int CachedAnimationClipCount => pinnedAnimationClips.Count;

    // Danh sách các đường dẫn VFX cốt lõi trong Resources luôn cần dùng trong chiến đấu
    private static readonly string[] KnownCoreVfxResourcePaths =
    {
        "VFX/HealVFXIrina",
        "VFX/Heal_VFX_Irina",
        "VFX/PF_LaserTargetImpact",
        "VFX/PF_ColumnLaserBeam",
        "VFX/ShieldRing",
        "VFX/Smoke",
        "VFX/VFX_Dash_Tunnel_Default",
        "VFX/VFX_ElectricShock_Body",
        "VFX/VFX_Heal_Aura",
        "VFX/VFX_HitSpark_Default",
        "VFX/VFX_ShieldMika",
        "VFX/VFX_Shock_Body",
        "VFX/VFX_Stun_Stars",
        "VFX/VFX_Ultimate_Neve",
        "VFX/VFX_UniversalThrust_Pierce",
        "VFX/VFX_Yuuha_BurstExplosion",
        "VFX/Yuuha_FlowerMark_Overhead",
        "VFX/TurnIndicator/VFX_TurnIndicator_Particle",
        "Prefabs/VFX/TargetReticleVfx"
    };

    private static readonly string[] KnownCoreMaterialResourcePaths =
    {
        "VFX/TurnIndicator/Mat_TurnIndicator_GroundRing_Particle",
        "VFX/TurnIndicator/Mat_TurnIndicator_Arrow_Particle"
    };

    private static readonly string[] KnownCoreTextureResourcePaths =
    {
        "Tex_SpotlightFloorRing"
    };

    private static readonly string[] KnownCoreUiResourcePaths =
    {
        "UI/HeroDameDetail",
        "UI/CharacterSelect"
    };

    // ══════════════════════════════════════════════════════════════════════════
    // 1. NẠP TOÀN BỘ RESOURCES VÀO RAM (DÙNG TRONG LOADING SCENE HOẶC KHỞI ĐỘNG)
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Nạp bất đồng bộ theo từng bước toàn bộ VFX, HeroStats, HeroSkillConfig, Material, Texture trong Resources vào RAM.
    /// </summary>
    public static IEnumerator PreloadAllCoreCombatResourcesRoutine(Action<float, string> onProgress = null)
    {
        onProgress?.Invoke(0.05f, "Đang tải...");
        yield return null;

        // Bước 1: Quét toàn bộ Prefab VFX trong Resources/VFX
        GameObject[] allVfxPrefabs = Resources.LoadAll<GameObject>("VFX");
        if (allVfxPrefabs != null)
        {
            for (int i = 0; i < allVfxPrefabs.Length; i++)
            {
                GameObject prefab = allVfxPrefabs[i];
                if (prefab != null)
                {
                    RegisterVfxPrefab($"VFX/{prefab.name}", prefab);
                }
            }
        }

        // Nạp bổ sung theo danh sách đường dẫn chuẩn (bao gồm các thư mục con như TurnIndicator)
        for (int i = 0; i < KnownCoreVfxResourcePaths.Length; i++)
        {
            string path = KnownCoreVfxResourcePaths[i];
            if (!vfxPrefabByPath.ContainsKey(NormalizeResourcePath(path)))
            {
                GameObject loaded = Resources.Load<GameObject>(path);
                if (loaded != null)
                {
                    RegisterVfxPrefab(path, loaded);
                }
            }
        }

        onProgress?.Invoke(0.40f, "Đang tải...");
        yield return null;

        // Bước 2: Quét Material & Texture trong Resources
        Material[] allVfxMaterials = Resources.LoadAll<Material>("VFX");
        if (allVfxMaterials != null)
        {
            for (int i = 0; i < allVfxMaterials.Length; i++)
            {
                Material mat = allVfxMaterials[i];
                if (mat != null)
                {
                    RegisterMaterial($"VFX/{mat.name}", mat);
                }
            }
        }

        for (int i = 0; i < KnownCoreMaterialResourcePaths.Length; i++)
        {
            string path = KnownCoreMaterialResourcePaths[i];
            Material mat = Resources.Load<Material>(path);
            if (mat != null)
            {
                RegisterMaterial(path, mat);
            }
        }

        for (int i = 0; i < KnownCoreTextureResourcePaths.Length; i++)
        {
            string path = KnownCoreTextureResourcePaths[i];
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex != null)
            {
                RegisterTexture(path, tex);
            }
        }

        onProgress?.Invoke(0.70f, "Đang tải...");
        yield return null;

        // Bước 3: Quét toàn bộ HeroStats & HeroSkillConfig trong Resources
        HeroStats[] allHeroStats = Resources.LoadAll<HeroStats>("Hero");
        if (allHeroStats != null)
        {
            for (int i = 0; i < allHeroStats.Length; i++)
            {
                RegisterHeroStats(allHeroStats[i]);
            }
        }

        HeroSkillConfig[] allSkillConfigs = Resources.LoadAll<HeroSkillConfig>("Skill");
        if (allSkillConfigs != null)
        {
            for (int i = 0; i < allSkillConfigs.Length; i++)
            {
                RegisterHeroSkillConfig(allSkillConfigs[i]);
            }
        }

        // Bước 4: Nạp các UI Prefab chiến đấu trong Resources
        for (int i = 0; i < KnownCoreUiResourcePaths.Length; i++)
        {
            string path = KnownCoreUiResourcePaths[i];
            GameObject uiPrefab = Resources.Load<GameObject>(path);
            if (uiPrefab != null)
            {
                RegisterUiPrefab(path, uiPrefab);
            }
        }

        isCoreResourcesPreloaded = true;
        onProgress?.Invoke(1.0f, "Đang tải...");
    }

    /// <summary>
    /// Đảm bảo toàn bộ tài nguyên cốt lõi đã được nạp vào RAM ngay lập tức (dùng khi bấm Play trực tiếp tại BattleScene).
    /// </summary>
    public static void EnsurePreloadedImmediate()
    {
        if (isCoreResourcesPreloaded) return;

        GameObject[] allVfxPrefabs = Resources.LoadAll<GameObject>("VFX");
        if (allVfxPrefabs != null)
        {
            for (int i = 0; i < allVfxPrefabs.Length; i++)
            {
                if (allVfxPrefabs[i] != null)
                {
                    RegisterVfxPrefab($"VFX/{allVfxPrefabs[i].name}", allVfxPrefabs[i]);
                }
            }
        }

        for (int i = 0; i < KnownCoreVfxResourcePaths.Length; i++)
        {
            string path = KnownCoreVfxResourcePaths[i];
            GameObject loaded = Resources.Load<GameObject>(path);
            if (loaded != null) RegisterVfxPrefab(path, loaded);
        }

        for (int i = 0; i < KnownCoreMaterialResourcePaths.Length; i++)
        {
            string path = KnownCoreMaterialResourcePaths[i];
            Material mat = Resources.Load<Material>(path);
            if (mat != null) RegisterMaterial(path, mat);
        }

        for (int i = 0; i < KnownCoreTextureResourcePaths.Length; i++)
        {
            string path = KnownCoreTextureResourcePaths[i];
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex != null) RegisterTexture(path, tex);
        }

        HeroStats[] allHeroStats = Resources.LoadAll<HeroStats>("Hero");
        if (allHeroStats != null)
        {
            for (int i = 0; i < allHeroStats.Length; i++) RegisterHeroStats(allHeroStats[i]);
        }

        HeroSkillConfig[] allSkillConfigs = Resources.LoadAll<HeroSkillConfig>("Skill");
        if (allSkillConfigs != null)
        {
            for (int i = 0; i < allSkillConfigs.Length; i++) RegisterHeroSkillConfig(allSkillConfigs[i]);
        }

        for (int i = 0; i < KnownCoreUiResourcePaths.Length; i++)
        {
            string path = KnownCoreUiResourcePaths[i];
            GameObject uiPrefab = Resources.Load<GameObject>(path);
            if (uiPrefab != null) RegisterUiPrefab(path, uiPrefab);
        }

        isCoreResourcesPreloaded = true;
    }

    // ══════════════════════════════════════════════════════════════════════════
    // 2. ĐĂNG KÝ & GHIM TÀI NGUYÊN HERO / VFX / ANIMATION VÀO RAM
    // ══════════════════════════════════════════════════════════════════════════

    public static void RegisterVfxPrefab(string path, GameObject prefab)
    {
        if (prefab == null) return;

        pinnedCombatPrefabs.Add(prefab);
        PinRenderersAndMaterialsFromPrefab(prefab);

        string normalized = NormalizeResourcePath(path);
        if (!string.IsNullOrEmpty(normalized))
        {
            vfxPrefabByPath[normalized] = prefab;
            vfxPrefabByPath[$"VFX/{normalized}"] = prefab;
            vfxPrefabByPath[$"Prefabs/VFX/{normalized}"] = prefab;
        }

        string cleanName = prefab.name.Trim();
        if (!string.IsNullOrEmpty(cleanName))
        {
            vfxPrefabByPath[cleanName] = prefab;
            vfxPrefabByPath[$"VFX/{cleanName}"] = prefab;
            vfxPrefabByPath[$"Prefabs/VFX/{cleanName}"] = prefab;
        }
    }

    public static void PinCombatPrefab(GameObject prefab)
    {
        if (prefab == null) return;
        RegisterVfxPrefab(prefab.name, prefab);
    }

    public static void PinAnimationClip(AnimationClip clip)
    {
        if (clip == null) return;
        pinnedAnimationClips.Add(clip);
    }

    public static void PinRenderersAndMaterialsFromPrefab(GameObject targetObj)
    {
        if (targetObj == null) return;

        Renderer[] renderers = targetObj.GetComponentsInChildren<Renderer>(true);
        if (renderers == null) return;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            Material[] sharedMats = r.sharedMaterials;
            if (sharedMats == null) continue;

            for (int m = 0; m < sharedMats.Length; m++)
            {
                Material mat = sharedMats[m];
                if (mat == null) continue;

                pinnedMaterials.Add(mat);
                PinMaterialTexturesSafe(mat);
            }
        }
    }

    public static void RegisterMaterial(string path, Material mat)
    {
        if (mat == null) return;
        pinnedMaterials.Add(mat);
        PinMaterialTexturesSafe(mat);

        string normalized = NormalizeResourcePath(path);
        if (!string.IsNullOrEmpty(normalized))
        {
            materialByPath[normalized] = mat;
        }
        if (!string.IsNullOrEmpty(mat.name))
        {
            materialByPath[mat.name] = mat;
            materialByPath[$"VFX/{mat.name}"] = mat;
        }
    }

    private static void PinMaterialTexturesSafe(Material mat)
    {
        if (mat == null || mat.shader == null) return;

        if (mat.HasProperty("_MainTex"))
        {
            Texture mainTex = mat.GetTexture("_MainTex");
            if (mainTex != null) pinnedTextures.Add(mainTex);
        }

        if (mat.HasProperty("_BaseMap"))
        {
            Texture baseMap = mat.GetTexture("_BaseMap");
            if (baseMap != null) pinnedTextures.Add(baseMap);
        }
    }

    public static void RegisterTexture(string path, Texture2D tex)
    {
        if (tex == null) return;
        pinnedTextures.Add(tex);

        string normalized = NormalizeResourcePath(path);
        if (!string.IsNullOrEmpty(normalized))
        {
            textureByPath[normalized] = tex;
        }
        if (!string.IsNullOrEmpty(tex.name))
        {
            textureByPath[tex.name] = tex;
        }
    }

    public static void RegisterUiPrefab(string path, GameObject prefab)
    {
        if (prefab == null) return;
        pinnedCombatPrefabs.Add(prefab);

        string normalized = NormalizeResourcePath(path);
        if (!string.IsNullOrEmpty(normalized))
        {
            uiPrefabByPath[normalized] = prefab;
        }
        if (!string.IsNullOrEmpty(prefab.name))
        {
            uiPrefabByPath[prefab.name] = prefab;
            uiPrefabByPath[$"UI/{prefab.name}"] = prefab;
        }
    }

    public static void RegisterHeroStats(HeroStats stats)
    {
        if (stats == null) return;

        if (!string.IsNullOrEmpty(stats.HeroId))
        {
            string id = stats.HeroId.Trim();
            heroStatsByKey[id] = stats;
            heroStatsByKey[$"Hero/{id}"] = stats;

            string stripped = id.StartsWith("hero_", StringComparison.OrdinalIgnoreCase) ? id.Substring(5) : id;
            heroStatsByKey[stripped] = stats;
            heroStatsByKey[$"Hero/{stripped}"] = stats;
        }

        if (!string.IsNullOrEmpty(stats.name))
        {
            heroStatsByKey[stats.name] = stats;
            heroStatsByKey[$"Hero/{stats.name}"] = stats;
        }

        if (stats.HeroSkillConfig != null)
        {
            RegisterHeroSkillConfig(stats.HeroSkillConfig);
        }
    }

    public static void RegisterHeroSkillConfig(HeroSkillConfig skillConfig)
    {
        if (skillConfig == null) return;

        if (!string.IsNullOrEmpty(skillConfig.HeroId))
        {
            string id = skillConfig.HeroId.Trim();
            heroSkillByKey[id] = skillConfig;
            string stripped = id.StartsWith("hero_", StringComparison.OrdinalIgnoreCase) ? id.Substring(5) : id;
            heroSkillByKey[stripped] = skillConfig;
            heroSkillByKey[$"{stripped}Skill"] = skillConfig;
            heroSkillByKey[$"Skill/{stripped}Skill"] = skillConfig;
        }

        if (!string.IsNullOrEmpty(skillConfig.name))
        {
            heroSkillByKey[skillConfig.name] = skillConfig;
            heroSkillByKey[$"Skill/{skillConfig.name}"] = skillConfig;
        }

        // Tự động ghim toàn bộ Area VFX của các thức đánh trong SkillConfig vào RAM
        CollectAndPinSkillConfigVfx(skillConfig, null);
    }

    public static void CollectAndPinSkillConfigVfx(HeroSkillConfig skillConfig, ICollection<GameObject> collector)
    {
        if (skillConfig == null) return;

        CollectEntryVfx(skillConfig.NormalAttack, collector);
        CollectEntryVfx(skillConfig.ActiveSkill, collector);
        CollectEntryVfx(skillConfig.UltimateSkill, collector);
    }

    private static void CollectEntryVfx(SkillConfigEntry entry, ICollection<GameObject> collector)
    {
        if (entry == null) return;

        if (entry.defaultAreaVfxPrefab != null)
        {
            PinCombatPrefab(entry.defaultAreaVfxPrefab);
            collector?.Add(entry.defaultAreaVfxPrefab);
        }

        if (entry.hits != null)
        {
            for (int i = 0; i < entry.hits.Count; i++)
            {
                var hit = entry.hits[i];
                if (hit != null && hit.areaVfxPrefab != null)
                {
                    PinCombatPrefab(hit.areaVfxPrefab);
                    collector?.Add(hit.areaVfxPrefab);
                }
            }
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // 3. TRUY XUẤT TỨC THÌ TỪ RAM (O(1) LOOKUP - KHÔNG LOAD LẠI TỪ DISK)
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Lấy Prefab VFX đã nạp sẵn trong RAM theo đường dẫn hoặc tên.
    /// Chỉ khi chưa có trong bộ nhớ đệm mới fallback sang Resources.Load và lưu vĩnh viễn vào RAM.
    /// </summary>
    public static GameObject GetVfxPrefab(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        string normalized = NormalizeResourcePath(path);
        if (vfxPrefabByPath.TryGetValue(normalized, out GameObject cached) && cached != null)
        {
            return cached;
        }

        // Thử tìm theo tên file ngắn
        string shortName = GetShortAssetName(normalized);
        if (!string.IsNullOrEmpty(shortName) && vfxPrefabByPath.TryGetValue(shortName, out cached) && cached != null)
        {
            vfxPrefabByPath[normalized] = cached;
            return cached;
        }

        // Fallback nạp 1 lần duy nhất từ Resources và ghim vào RAM
        GameObject loaded = Resources.Load<GameObject>(normalized)
                         ?? Resources.Load<GameObject>("VFX/" + normalized)
                         ?? Resources.Load<GameObject>("Prefabs/VFX/" + normalized);

        if (loaded == null && !string.IsNullOrEmpty(shortName))
        {
            loaded = Resources.Load<GameObject>("VFX/" + shortName)
                  ?? Resources.Load<GameObject>(shortName);
        }

        if (loaded != null)
        {
            RegisterVfxPrefab(normalized, loaded);
        }

        return loaded;
    }

    public static T GetVfxComponent<T>(string path) where T : Component
    {
        GameObject prefab = GetVfxPrefab(path);
        if (prefab != null)
        {
            T comp = prefab.GetComponent<T>();
            if (comp != null) return comp;
        }

        string normalized = NormalizeResourcePath(path);
        T loadedComp = Resources.Load<T>(normalized) ?? Resources.Load<T>("VFX/" + normalized);
        if (loadedComp != null)
        {
            RegisterVfxPrefab(normalized, loadedComp.gameObject);
        }
        return loadedComp;
    }

    public static Material GetMaterial(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        string normalized = NormalizeResourcePath(path);
        if (materialByPath.TryGetValue(normalized, out Material cached) && cached != null)
        {
            return cached;
        }

        Material loaded = Resources.Load<Material>(normalized);
        if (loaded != null)
        {
            RegisterMaterial(normalized, loaded);
        }
        return loaded;
    }

    public static Texture2D GetTexture(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        string normalized = NormalizeResourcePath(path);
        if (textureByPath.TryGetValue(normalized, out Texture2D cached) && cached != null)
        {
            return cached;
        }

        Texture2D loaded = Resources.Load<Texture2D>(normalized);
        if (loaded != null)
        {
            RegisterTexture(normalized, loaded);
        }
        return loaded;
    }

    public static GameObject GetUiPrefab(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        string normalized = NormalizeResourcePath(path);
        if (uiPrefabByPath.TryGetValue(normalized, out GameObject cached) && cached != null)
        {
            return cached;
        }

        GameObject loaded = Resources.Load<GameObject>(normalized);
        if (loaded != null)
        {
            RegisterUiPrefab(normalized, loaded);
        }
        return loaded;
    }

    public static HeroStats GetHeroStats(string keyOrPath)
    {
        if (string.IsNullOrWhiteSpace(keyOrPath)) return null;

        string normalized = NormalizeResourcePath(keyOrPath);
        if (heroStatsByKey.TryGetValue(normalized, out HeroStats cached) && cached != null)
        {
            return cached;
        }

        HeroStats loaded = Resources.Load<HeroStats>(normalized)
                        ?? Resources.Load<HeroStats>($"Hero/{normalized}");
        if (loaded != null)
        {
            RegisterHeroStats(loaded);
        }
        return loaded;
    }

    public static HeroSkillConfig GetHeroSkillConfig(string keyOrPath)
    {
        if (string.IsNullOrWhiteSpace(keyOrPath)) return null;

        string normalized = NormalizeResourcePath(keyOrPath);
        if (heroSkillByKey.TryGetValue(normalized, out HeroSkillConfig cached) && cached != null)
        {
            return cached;
        }

        HeroSkillConfig loaded = Resources.Load<HeroSkillConfig>(normalized)
                              ?? Resources.Load<HeroSkillConfig>($"Skill/{normalized}");
        if (loaded != null)
        {
            RegisterHeroSkillConfig(loaded);
        }
        return loaded;
    }

    // ══════════════════════════════════════════════════════════════════════════
    // 4. TIỆN ÍCH CHUẨN HÓA ĐƯỜNG DẪN
    // ══════════════════════════════════════════════════════════════════════════

    public static string NormalizeResourcePath(string rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath)) return string.Empty;

        string path = rawPath.Trim().Replace("\\", "/");
        int resIdx = path.IndexOf("Resources/", StringComparison.OrdinalIgnoreCase);
        if (resIdx >= 0)
        {
            path = path.Substring(resIdx + "Resources/".Length);
        }

        if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
        {
            path = path.Substring(0, path.Length - ".prefab".Length);
        }
        else if (path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
        {
            path = path.Substring(0, path.Length - ".mat".Length);
        }
        else if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            path = path.Substring(0, path.Length - ".png".Length);
        }
        else if (path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
        {
            path = path.Substring(0, path.Length - ".asset".Length);
        }

        return path.Trim('/');
    }

    private static string GetShortAssetName(string normalizedPath)
    {
        if (string.IsNullOrEmpty(normalizedPath)) return string.Empty;
        int lastSlash = normalizedPath.LastIndexOf('/');
        return lastSlash >= 0 && lastSlash + 1 < normalizedPath.Length
            ? normalizedPath.Substring(lastSlash + 1)
            : normalizedPath;
    }
}
