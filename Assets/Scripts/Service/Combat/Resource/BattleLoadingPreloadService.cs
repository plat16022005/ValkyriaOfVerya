using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// [Service] Điều phối luồng chuyển cảnh vào <c>BattleScene</c> thông qua <c>LoadingScene</c>:
/// <para>
/// 1. Nạp và lưu toàn bộ tài nguyên chiến đấu trong <c>Resources</c> (VFX, Material, Texture, HeroStats, SkillConfig, UI) vào RAM (<see cref="CombatResourceCache"/>).
/// 2. Tải ngầm <c>BattleScene</c> dưới nền <c>LoadingScene</c> (giữ <c>LoadingScene</c> che phủ màn hình với Canvas SortingOrder = 999).
/// 3. Khởi tạo toàn bộ Tướng Đồng Minh và Quái Địch lên sân đấu, nạp trước <see cref="Animator"/>, ràng buộc xương (<c>Rebind</c>),
///    ghim toàn bộ <see cref="AnimationClip"/> vào RAM và quét các <see cref="AnimationEvent"/> để nạp sẵn các VFX gọi theo tên chuỗi.
/// 4. Thu thập toàn bộ Prefab VFX kỹ năng của từng Hero tham chiến (Đánh thường, Chiến kỹ, Tuyệt kỹ, Đạn, Laser, Sét, Hồi máu, Trúng đòn...)
///    và tiến hành Pre-warm (khởi chạy thử 1 frame ở tọa độ khuất ngoài camera) để nạp sẵn Mesh, ParticleSystem, Trail, LineRenderer và Shader lên RAM/GPU.
/// 5. Khi đạt 100%, gỡ <c>LoadingScene</c> và bắt đầu trận đấu ngay lập tức (0ms giật lag khi phát animation/VFX trong trận).
/// </para>
/// </summary>
public class BattleLoadingPreloadService
{
    public static BattleLoadingPreloadService Instance { get; } = new BattleLoadingPreloadService();

    public const string LOADING_SCENE_NAME = "LoadingScene";
    public const string DEFAULT_BATTLE_SCENE_NAME = "BattleScene";

    // Tọa độ khuất dưới đáy sân đấu để Pre-warm các ParticleSystem / Mesh / Shader của VFX mà không lọt vào Camera
    private static readonly Vector3 OffscreenWarmupPosition = new Vector3(0f, -500f, 0f);

    /// <summary>Cờ báo cho LoadingSceneController biết lần mở LoadingScene này là để nạp trận đấu (thay vì Login -> Lobby).</summary>
    public bool IsPendingBattleLoad { get; private set; } = false;

    /// <summary>Cờ báo cho CombatBattleController biết BattleScene đang được LoadingScene nạp và làm nóng tài nguyên.</summary>
    public bool IsBattlePreloadInProgress { get; private set; } = false;

    /// <summary>Tên Scene chiến đấu đích (mặc định là "BattleScene").</summary>
    public string TargetBattleSceneName { get; private set; } = DEFAULT_BATTLE_SCENE_NAME;

    private readonly List<AudioListener> suppressedBattleAudioListeners = new List<AudioListener>();
    private readonly List<EventSystem> suppressedBattleEventSystems = new List<EventSystem>();

    public void ResetPreloadState()
    {
        IsPendingBattleLoad = false;
        IsBattlePreloadInProgress = false;
    }

    /// <summary>
    /// Gọi hàm này khi người chơi bấm "VÀO ẢI" hoặc bắt đầu vào màn chơi chiến đấu.
    /// Chuyển sang <c>LoadingScene</c> để nạp toàn bộ VFX, Animation, Tài nguyên Hero vào RAM trước khi vào <c>BattleScene</c>.
    /// </summary>
    public void EnterBattleWithLoading(string battleSceneName = DEFAULT_BATTLE_SCENE_NAME)
    {
        TargetBattleSceneName = string.IsNullOrWhiteSpace(battleSceneName)
            ? DEFAULT_BATTLE_SCENE_NAME
            : battleSceneName.Trim();

        IsPendingBattleLoad = true;
        IsBattlePreloadInProgress = true;

        if (Application.CanStreamedLevelBeLoaded(LOADING_SCENE_NAME))
        {
            Debug.Log($"[BattleLoadingPreloadService] Chuyển sang '{LOADING_SCENE_NAME}' để nạp sẵn VFX, Animation và Hero vào RAM cho '{TargetBattleSceneName}'...");
            SceneManager.LoadScene(LOADING_SCENE_NAME, LoadSceneMode.Single);
        }
        else
        {
            Debug.LogWarning($"[BattleLoadingPreloadService] Không tìm thấy '{LOADING_SCENE_NAME}' trong Build Settings, nạp trực tiếp '{TargetBattleSceneName}'.");
            IsPendingBattleLoad = false;
            IsBattlePreloadInProgress = false;
            CombatResourceCache.EnsurePreloadedImmediate();
            SceneManager.LoadScene(TargetBattleSceneName, LoadSceneMode.Single);
        }
    }

    /// <summary>
    /// Thực thi toàn bộ quy trình nạp VFX, Hero, AnimationClip, Resources vào RAM trong lúc <c>LoadingScene</c> hiển thị.
    /// </summary>
    public IEnumerator ExecuteBattlePreloadRoutine(
        Scene loadingScene,
        Action<float, string> onProgress,
        Action onComplete)
    {
        IsBattlePreloadInProgress = true;
        string battleSceneName = string.IsNullOrWhiteSpace(TargetBattleSceneName)
            ? DEFAULT_BATTLE_SCENE_NAME
            : TargetBattleSceneName;

        // ── BƯỚC 1 (0% -> 28%): Nạp toàn bộ tài nguyên chiến đấu trong Resources vào RAM ──
        yield return CombatResourceCache.PreloadAllCoreCombatResourcesRoutine((resProg, _) =>
        {
            onProgress?.Invoke(Mathf.Clamp01(resProg) * 0.28f, "Đang tải...");
        });

        // ── BƯỚC 2 (28% -> 58%): Tải BattleScene theo chế độ Additive dưới nền LoadingScene ──
        onProgress?.Invoke(0.30f, "Đang tải...");
        yield return null;

        Scene battleScene = SceneManager.GetSceneByName(battleSceneName);
        if (!battleScene.isLoaded)
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(battleSceneName, LoadSceneMode.Additive);
            if (loadOp == null)
            {
                Debug.LogError($"[BattleLoadingPreloadService] Không thể tải Scene '{battleSceneName}'!");
                IsPendingBattleLoad = false;
                IsBattlePreloadInProgress = false;
                yield break;
            }

            loadOp.allowSceneActivation = false;
            while (loadOp.progress < 0.9f)
            {
                float sceneProg = Mathf.Clamp01(loadOp.progress / 0.9f);
                onProgress?.Invoke(0.30f + sceneProg * 0.22f, "Đang tải...");
                yield return null;
            }

            onProgress?.Invoke(0.54f, "Đang tải...");
            loadOp.allowSceneActivation = true;

            while (!loadOp.isDone)
            {
                yield return null;
            }
        }

        battleScene = SceneManager.GetSceneByName(battleSceneName);
        SuppressDuplicateAudioAndEventSystems(loadingScene, battleScene);

        // Chờ 1 frame để Awake/Start của các Manager trong BattleScene hoàn tất liên kết
        yield return null;
        SuppressDuplicateAudioAndEventSystems(loadingScene, battleScene);

        // ── BƯỚC 3 (58% -> 78%): Sinh Tướng Đồng Minh & Quái Địch, nạp Animator & AnimationClips vào RAM ──
        onProgress?.Invoke(0.60f, "Đang tải...");
        yield return null;

        HashSet<GameObject> vfxPrefabsToWarmup = new HashSet<GameObject>();
        CombatBattleController battleController = CombatBattleController.Instance
            ?? UnityEngine.Object.FindFirstObjectByType<CombatBattleController>();

        if (battleController != null)
        {
            // Khởi tạo đội hình Phe Ta & Phe Địch ngay dưới nền LoadingScene
            battleController.SetupBattlefieldFromSavedFormation();
            yield return null;

            List<HeroCombatController> allUnits = new List<HeroCombatController>();
            if (battleController.Allies != null) allUnits.AddRange(battleController.Allies);
            if (battleController.Enemies != null) allUnits.AddRange(battleController.Enemies);

            int totalUnits = Mathf.Max(1, allUnits.Count);
            for (int i = 0; i < allUnits.Count; i++)
            {
                HeroCombatController unit = allUnits[i];
                if (unit == null) continue;

                float unitProg = (float)(i + 1) / totalUnits;
                onProgress?.Invoke(0.60f + unitProg * 0.18f, "Đang tải...");

                WarmupHeroUnitAndCollectVfx(unit, vfxPrefabsToWarmup);
                yield return null;
            }
        }

        // Thu thập thêm toàn bộ VFX cốt lõi đã nạp từ Resources để Pre-warm đồng bộ
        CollectCoreCachedVfxPrefabs(vfxPrefabsToWarmup);

        // ── BƯỚC 4 (78% -> 98%): Pre-warm toàn bộ Prefab VFX (Particle, Trail, LineRenderer, Shader) vào RAM/GPU ──
        onProgress?.Invoke(0.80f, "Đang tải...");
        yield return WarmupVfxPrefabsInMemoryRoutine(vfxPrefabsToWarmup, battleScene, (vfxProg) =>
        {
            onProgress?.Invoke(0.80f + Mathf.Clamp01(vfxProg) * 0.18f, "Đang tải...");
        });

        // ── BƯỚC 5 (100%): Hoàn tất nạp RAM ──
        onProgress?.Invoke(1.0f, "Hoàn tất!");
        Debug.Log($"[BattleLoadingPreloadService] Hoàn tất nạp RAM: {CombatResourceCache.CachedVfxCount} Prefab/VFX, {CombatResourceCache.CachedAnimationClipCount} AnimationClips đã sẵn sàng!");
        onComplete?.Invoke();
    }

    /// <summary>
    /// Sau khi thanh tiến trình trên <c>LoadingSceneView</c> đạt 100%, kích hoạt trận đấu trên <c>BattleScene</c>
    /// và gỡ <c>LoadingScene</c> khỏi bộ nhớ.
    /// (QUAN TRỌNG: Phải gọi <c>battleController.StartBattle()</c> TRƯỚC khi <c>UnloadSceneAsync(loadingScene)</c>,
    /// vì khi <c>LoadingScene</c> bị gỡ thì <c>LoadingSceneController</c> đang chạy Coroutine này cũng bị hủy theo!)
    /// </summary>
    public IEnumerator FinalizeLoadingAndStartBattleRoutine(Scene loadingScene)
    {
        string battleSceneName = string.IsNullOrWhiteSpace(TargetBattleSceneName)
            ? DEFAULT_BATTLE_SCENE_NAME
            : TargetBattleSceneName;

        Scene battleScene = SceneManager.GetSceneByName(battleSceneName);

        IsPendingBattleLoad = false;
        IsBattlePreloadInProgress = false;

        // 1. Ẩn toàn bộ UI của LoadingScene ngay lập tức để lộ ra BattleScene bên dưới
        if (loadingScene.IsValid() && loadingScene.isLoaded)
        {
            GameObject[] loadingRoots = loadingScene.GetRootGameObjects();
            for (int i = 0; i < loadingRoots.Length; i++)
            {
                if (loadingRoots[i] != null && loadingRoots[i].GetComponent<LoadingSceneController>() == null)
                {
                    loadingRoots[i].SetActive(false);
                }
            }
        }

        // 2. Khôi phục AudioListener & EventSystem của BattleScene và đặt làm ActiveScene
        RestoreBattleAudioAndEventSystems();
        if (battleScene.IsValid() && battleScene.isLoaded)
        {
            SceneManager.SetActiveScene(battleScene);
        }

        // 3. Bắt đầu trận đấu NGAY LẬP TỨC trên CombatBattleController (thuộc BattleScene)
        // trước khi gỡ LoadingScene để Coroutine không bị ngắt!
        CombatBattleController battleController = CombatBattleController.Instance
            ?? UnityEngine.Object.FindFirstObjectByType<CombatBattleController>();

        if (battleController != null)
        {
            battleController.EnsureSkillPanelAttached();
            battleController.EnsureAutoBattleToggleControllerAttached();
            battleController.EnsureBattleSkipControllerAttached();
            battleController.EnsureBattleResultControllerAttached();
            battleController.StartBattle();
        }

        // 4. Giải phóng LoadingScene khỏi bộ nhớ ở bước cuối cùng
        if (loadingScene.IsValid() && loadingScene.isLoaded &&
            !loadingScene.name.Equals(battleSceneName, StringComparison.OrdinalIgnoreCase))
        {
            yield return SceneManager.UnloadSceneAsync(loadingScene);
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // CHI TIẾT NẠP & LÀM NÓNG (WARM-UP) ANIMATION + VFX CỦA TỪNG HERO
    // ══════════════════════════════════════════════════════════════════════════

    private void WarmupHeroUnitAndCollectVfx(HeroCombatController unit, HashSet<GameObject> vfxCollector)
    {
        if (unit == null) return;

        // 1. Ghim Material & Texture của Mesh nhân vật 3D vào RAM
        CombatResourceCache.PinRenderersAndMaterialsFromPrefab(unit.gameObject);

        // 2. Ghim HeroStats & HeroSkillConfig cùng toàn bộ Area VFX của các thức đánh
        if (unit.BaseStats != null)
        {
            CombatResourceCache.RegisterHeroStats(unit.BaseStats);
            if (unit.BaseStats.HeroSkillConfig != null)
            {
                CombatResourceCache.CollectAndPinSkillConfigVfx(unit.BaseStats.HeroSkillConfig, vfxCollector);
            }
        }

        if (SystemConfigManager.Instance != null && !string.IsNullOrEmpty(unit.HeroId))
        {
            HeroSkillConfig sysSkill = SystemConfigManager.Instance.GetHeroSkillConfig(unit.HeroId);
            if (sysSkill != null)
            {
                CombatResourceCache.CollectAndPinSkillConfigVfx(sysSkill, vfxCollector);
            }
        }

        // 3. Làm nóng Animator, buộc Unity nạp toàn bộ AnimationClip và quét AnimationEvent
        Animator[] animators = unit.GetComponentsInChildren<Animator>(true);
        if (animators != null)
        {
            for (int a = 0; a < animators.Length; a++)
            {
                Animator anim = animators[a];
                if (anim == null) continue;

                anim.keepAnimatorStateOnDisable = true;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                if (anim.gameObject.activeInHierarchy)
                {
                    anim.Rebind();
                    anim.Update(0f);
                }

                RuntimeAnimatorController rac = anim.runtimeAnimatorController;
                if (rac != null && rac.animationClips != null)
                {
                    AnimationClip[] clips = rac.animationClips;
                    for (int c = 0; c < clips.Length; c++)
                    {
                        AnimationClip clip = clips[c];
                        if (clip == null) continue;

                        // Ghim AnimationClip vào RAM để phát tức thì khi ra đòn
                        CombatResourceCache.PinAnimationClip(clip);

                        // Quét toàn bộ AnimationEvent trên clip để nạp trước các VFX gọi động qua stringParameter / objectReferenceParameter
                        AnimationEvent[] events = clip.events;
                        if (events != null)
                        {
                            for (int e = 0; e < events.Length; e++)
                            {
                                AnimationEvent ev = events[e];
                                if (ev == null) continue;

                                if (ev.objectReferenceParameter is GameObject eventPrefab)
                                {
                                    CombatResourceCache.PinCombatPrefab(eventPrefab);
                                    vfxCollector.Add(eventPrefab);
                                }

                                if (!string.IsNullOrWhiteSpace(ev.stringParameter))
                                {
                                    TryCollectVfxFromAnimationEventString(ev.functionName, ev.stringParameter, vfxCollector);
                                }
                            }
                        }
                    }
                }
            }
        }

        // 4. Làm nóng các Cầu nối VFX (Effect Bridges) & Reaction Views trên Hero
        // Tính trước thời gian bay của đạn theo AnimationClip để trong trận không phải quét lại
        IrinaEffectBridge irinaBridge = unit.GetComponentInChildren<IrinaEffectBridge>(true);
        if (irinaBridge != null)
        {
            irinaBridge.GetOrCalculateFlightDuration(SkillType.NormalAttack);
            irinaBridge.GetOrCalculateFlightDuration(SkillType.ActiveSkill);
            irinaBridge.GetOrCalculateFlightDuration(SkillType.Ultimate);
        }

        UniversalProjectileBridge projBridge = unit.GetComponentInChildren<UniversalProjectileBridge>(true);
        if (projBridge != null)
        {
            projBridge.GetOrCalculateFlightDuration(SkillType.NormalAttack);
            projBridge.GetOrCalculateFlightDuration(SkillType.ActiveSkill);
            projBridge.GetOrCalculateFlightDuration(SkillType.Ultimate);
        }

        // Quét tất cả MonoBehaviour trên Hero để thu thập mọi Prefab VFX được gán trên Inspector
        MonoBehaviour[] scripts = unit.GetComponentsInChildren<MonoBehaviour>(true);
        if (scripts != null)
        {
            for (int i = 0; i < scripts.Length; i++)
            {
                if (scripts[i] != null)
                {
                    CollectReferencedVfxFromComponent(scripts[i], vfxCollector, depth: 0);
                }
            }
        }
    }

    private void TryCollectVfxFromAnimationEventString(string functionName, string rawParam, HashSet<GameObject> vfxCollector)
    {
        if (string.IsNullOrWhiteSpace(rawParam)) return;
        if (string.IsNullOrEmpty(functionName)) return;

        // Các Animation Event có thể truyền đường dẫn VFX trong stringParameter
        bool isVfxEvent = functionName.IndexOf("Vfx", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          functionName.IndexOf("Aura", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          functionName.IndexOf("Fire", StringComparison.OrdinalIgnoreCase) >= 0;

        if (!isVfxEvent) return;

        char[] seps = rawParam.Contains(";") ? new char[] { ';' } : new char[] { ',', '|' };
        string[] parts = rawParam.Split(seps, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return;

        string candidatePath = parts[0].Trim();
        if (string.IsNullOrEmpty(candidatePath)) return;

        GameObject resolved = CombatResourceCache.GetVfxPrefab(candidatePath);
        if (resolved != null)
        {
            vfxCollector.Add(resolved);
        }
    }

    /// <summary>
    /// Quét tự động toàn bộ các trường <see cref="GameObject"/> hoặc Component VFX trên các Bridge/View của Hero
    /// để ghim vào RAM và đưa vào danh sách Pre-warm.
    /// </summary>
    private void CollectReferencedVfxFromComponent(object target, HashSet<GameObject> vfxCollector, int depth)
    {
        if (target == null || depth > 2) return;

        Type type = target.GetType();
        if (type.Namespace != null && (type.Namespace.StartsWith("UnityEngine") || type.Namespace.StartsWith("System") || type.Namespace.StartsWith("TMPro")))
        {
            return;
        }

        FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        for (int i = 0; i < fields.Length; i++)
        {
            FieldInfo field = fields[i];
            string fieldName = field.Name;

            // Chỉ thu thập các trường Prefab VFX, tránh thu thập nhầm các node xương hoặc UI
            bool looksLikePrefabField = fieldName.IndexOf("Prefab", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        fieldName.IndexOf("Vfx", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        fieldName.IndexOf("Settings", StringComparison.OrdinalIgnoreCase) >= 0;

            if (!looksLikePrefabField) continue;

            object val = field.GetValue(target);
            if (val == null) continue;

            // Quan trọng: Kiểm tra toán tử == null của UnityEngine.Object để bỏ qua các biến chưa gán trong Inspector (tránh UnassignedReferenceException)
            if (val is UnityEngine.Object unityObj && unityObj == null)
            {
                continue;
            }

            if (val is GameObject go && go != null)
            {
                // Chỉ lấy Prefab asset (không nằm trực tiếp trên scene hoặc là prefab mẫu)
                if (!go.scene.IsValid())
                {
                    CombatResourceCache.PinCombatPrefab(go);
                    vfxCollector.Add(go);
                }
            }
            else if (val is Component comp && comp != null && comp.gameObject != null)
            {
                if (!comp.gameObject.scene.IsValid())
                {
                    CombatResourceCache.PinCombatPrefab(comp.gameObject);
                    vfxCollector.Add(comp.gameObject);
                    CollectReferencedVfxFromComponent(comp, vfxCollector, depth + 1);
                }
            }
            else if (!(val is UnityEngine.Object) && !field.FieldType.IsPrimitive && !field.FieldType.IsEnum && field.FieldType != typeof(string))
            {
                CollectReferencedVfxFromComponent(val, vfxCollector, depth + 1);
            }
        }
    }

    private void CollectCoreCachedVfxPrefabs(HashSet<GameObject> vfxCollector)
    {
        string[] corePaths =
        {
            "VFX/VFX_Heal_Aura",
            "VFX/HealVFXIrina",
            "VFX/PF_LaserTargetImpact",
            "VFX/ShieldRing",
            "VFX/Smoke",
            "VFX/VFX_Dash_Tunnel_Default",
            "VFX/VFX_ElectricShock_Body",
            "VFX/VFX_HitSpark_Default",
            "VFX/VFX_ShieldMika",
            "VFX/VFX_Shock_Body",
            "VFX/VFX_Stun_Stars",
            "VFX/VFX_Ultimate_Neve",
            "VFX/VFX_UniversalThrust_Pierce",
            "VFX/VFX_Yuuha_BurstExplosion",
            "VFX/Yuuha_FlowerMark_Overhead",
            "VFX/TurnIndicator/VFX_TurnIndicator_Particle"
        };

        for (int i = 0; i < corePaths.Length; i++)
        {
            GameObject prefab = CombatResourceCache.GetVfxPrefab(corePaths[i]);
            if (prefab != null)
            {
                vfxCollector.Add(prefab);
            }
        }
    }

    /// <summary>
    /// Khởi tạo tạm (Pre-warm) từng Prefab VFX ở tọa độ khuất ngoài camera trong 1 frame,
    /// kích hoạt <c>ParticleSystem.Simulate</c> để Unity biên dịch Shader, nạp Mesh/Texture của VFX lên RAM/GPU,
    /// sau đó dọn dẹp bản sao tạm mà vẫn giữ nguyên Prefab gốc trong <see cref="CombatResourceCache"/>.
    /// </summary>
    private IEnumerator WarmupVfxPrefabsInMemoryRoutine(
        HashSet<GameObject> vfxPrefabs,
        Scene battleScene,
        Action<float> onProgress)
    {
        if (vfxPrefabs == null || vfxPrefabs.Count == 0)
        {
            onProgress?.Invoke(1f);
            yield break;
        }

        GameObject warmupContainer = new GameObject("[VFX_RAM_Warmup_Pool]");
        if (battleScene.IsValid() && battleScene.isLoaded)
        {
            SceneManager.MoveGameObjectToScene(warmupContainer, battleScene);
        }
        warmupContainer.transform.position = OffscreenWarmupPosition;

        List<GameObject> spawnedWarmupInstances = new List<GameObject>(vfxPrefabs.Count);
        int index = 0;
        int total = vfxPrefabs.Count;
        const int batchSize = 5;

        foreach (GameObject prefab in vfxPrefabs)
        {
            index++;
            if (prefab == null) continue;

            CombatResourceCache.PinCombatPrefab(prefab);

            GameObject instance = UnityEngine.Object.Instantiate(
                prefab,
                OffscreenWarmupPosition,
                Quaternion.identity,
                warmupContainer.transform);

            instance.SetActive(true);

            // Tắt các MonoBehaviour điều khiển bay/camera shake trên bản sao warmup để không gây tác dụng phụ
            MonoBehaviour[] behaviours = instance.GetComponentsInChildren<MonoBehaviour>(true);
            for (int b = 0; b < behaviours.Length; b++)
            {
                if (behaviours[b] != null)
                {
                    behaviours[b].enabled = false;
                }
            }

            // Buộc ParticleSystem nạp dữ liệu hạt và Material vào RAM/GPU
            ParticleSystem[] particles = instance.GetComponentsInChildren<ParticleSystem>(true);
            for (int p = 0; p < particles.Length; p++)
            {
                if (particles[p] != null)
                {
                    particles[p].Simulate(0.05f, withChildren: true, restart: true);
                }
            }

            spawnedWarmupInstances.Add(instance);

            if (index % batchSize == 0)
            {
                onProgress?.Invoke((float)index / total);
                yield return null;
            }
        }

        // Chờ 1 frame để Render Pipeline ghi nhận toàn bộ Material & Shader của VFX
        yield return null;

        // Dọn dẹp các instance warmup tạm thời (Prefab gốc và Material đã được ghim chặt trong CombatResourceCache)
        for (int i = 0; i < spawnedWarmupInstances.Count; i++)
        {
            if (spawnedWarmupInstances[i] != null)
            {
                UnityEngine.Object.Destroy(spawnedWarmupInstances[i]);
            }
        }

        if (warmupContainer != null)
        {
            UnityEngine.Object.Destroy(warmupContainer);
        }

        onProgress?.Invoke(1f);
    }

    // ══════════════════════════════════════════════════════════════════════════
    // CHỐNG XUNG ĐỘT AUDIO LISTENER & EVENT SYSTEM KHI NẠP NGẦM BATTLE SCENE
    // ══════════════════════════════════════════════════════════════════════════

    private void SuppressDuplicateAudioAndEventSystems(Scene loadingScene, Scene battleScene)
    {
        if (!battleScene.IsValid() || !battleScene.isLoaded) return;

        GameObject[] roots = battleScene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];
            if (root == null) continue;

            AudioListener[] listeners = root.GetComponentsInChildren<AudioListener>(true);
            for (int l = 0; l < listeners.Length; l++)
            {
                AudioListener listener = listeners[l];
                if (listener != null && listener.enabled)
                {
                    listener.enabled = false;
                    if (!suppressedBattleAudioListeners.Contains(listener))
                    {
                        suppressedBattleAudioListeners.Add(listener);
                    }
                }
            }

            EventSystem[] eventSystems = root.GetComponentsInChildren<EventSystem>(true);
            for (int e = 0; e < eventSystems.Length; e++)
            {
                EventSystem es = eventSystems[e];
                if (es != null && es.enabled)
                {
                    es.enabled = false;
                    if (!suppressedBattleEventSystems.Contains(es))
                    {
                        suppressedBattleEventSystems.Add(es);
                    }
                }
            }
        }
    }

    private void RestoreBattleAudioAndEventSystems()
    {
        for (int i = 0; i < suppressedBattleAudioListeners.Count; i++)
        {
            if (suppressedBattleAudioListeners[i] != null)
            {
                suppressedBattleAudioListeners[i].enabled = true;
            }
        }
        suppressedBattleAudioListeners.Clear();

        for (int i = 0; i < suppressedBattleEventSystems.Count; i++)
        {
            if (suppressedBattleEventSystems[i] != null)
            {
                suppressedBattleEventSystems[i].enabled = true;
            }
        }
        suppressedBattleEventSystems.Clear();
    }
}
