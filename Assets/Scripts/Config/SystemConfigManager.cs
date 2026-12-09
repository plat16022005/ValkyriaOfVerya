using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [System / Manager] Instance chung quản lý toàn bộ Cấu hình Hệ thống (System Configuration) trong bộ nhớ đệm (Cache).
/// <para>
/// - Được nạp 1 lần lúc mở game từ Firebase (Cloud Firestore) và duy trì xuyên suốt game (DontDestroyOnLoad).
/// - Giúp truy xuất thông số nhân vật (Hero Stats), cấu hình game tức thì với độ phức tạp O(1), không tốn request mạng liên tục.
/// - Tự động liên kết (merge) giữa thông số từ Firebase và tài nguyên Asset cục bộ (Avatar, FullBody Sprite, SkillConfig).
/// - Có cơ chế Fallback thông minh: nếu mất mạng hoặc chưa tải xong, tự động sử dụng ScriptableObject có sẵn.
/// </para>
/// </summary>
public class SystemConfigManager : MonoBehaviour
{
    private static SystemConfigManager instance;
    public static bool HasInstance => instance != null;

    public static SystemConfigManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<SystemConfigManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[SystemConfigManager]");
                    instance = go.AddComponent<SystemConfigManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    [Header("── Danh Sách Mẫu Asset Cục Bộ (Templates / Fallbacks) ──")]
    [Tooltip("Danh sách ScriptableObject HeroStats cục bộ để làm template avatar/skill và fallback khi offline")]
    [SerializeField] private List<HeroStats> localHeroTemplates = new List<HeroStats>();

    [Tooltip("Danh sách ScriptableObject HeroSkillConfig cục bộ để làm template Icon/VFX/Dash và fallback khi offline")]
    [SerializeField] private List<HeroSkillConfig> localSkillTemplates = new List<HeroSkillConfig>();

    [Header("── Bộ Nhớ Đệm Đang Hoạt Động (Runtime Cache) ──")]
    [Tooltip("Danh sách các instance HeroStats runtime đã nạp từ Firebase và đang hoạt động trong RAM")]
    [SerializeField] private List<HeroStats> cachedHeroes = new List<HeroStats>();

    [Tooltip("Danh sách các instance HeroSkillConfig runtime đã nạp từ Firebase (HeroSkillConfigs) và đang hoạt động trong RAM")]
    [SerializeField] private List<HeroSkillConfig> cachedSkills = new List<HeroSkillConfig>();

    [Tooltip("Danh sách các instance ItemConfigSO runtime đã nạp từ Firebase (ItemConfigs) và đang hoạt động trong RAM")]
    [SerializeField] private List<ItemConfigSO> cachedItems = new List<ItemConfigSO>();

    [Header("── Bộ Nhớ Đệm Banner Gacha (Runtime Cache) ──")]
    [Tooltip("Mùa Banner Gacha đang hoạt động được nạp từ Firestore (default)/GachaBanners")]
    [SerializeField] private GachaSeasonDocument currentGachaSeason;
    [Tooltip("Danh sách Banner đang mở thuộc mùa hiện tại (kèm Sprite đã tải từ Cloudflare R2)")]
    [SerializeField] private List<GachaBannerConfig> activeGachaBanners = new List<GachaBannerConfig>();

    // ── Caches ───────────────────────────────────────────────────────────────
    private readonly Dictionary<string, HeroStats> heroStatsCache = new Dictionary<string, HeroStats>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HeroConfigData> rawHeroConfigs = new Dictionary<string, HeroConfigData>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HeroSkillConfig> heroSkillCache = new Dictionary<string, HeroSkillConfig>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HeroSkillConfigData> rawSkillConfigs = new Dictionary<string, HeroSkillConfigData>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ItemConfigSO> itemConfigCache = new Dictionary<string, ItemConfigSO>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ItemConfigData> rawItemConfigs = new Dictionary<string, ItemConfigData>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GachaBannerConfig> bannerByIdCache = new Dictionary<string, GachaBannerConfig>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Sprite> bannerSpriteUrlCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

    private bool isFetchingHeroConfigs = false;
    private bool isFetchingSkillConfigs = false;
    private bool isFetchingItemConfigs = false;
    private readonly List<Action> pendingHeroFetchSuccessCallbacks = new List<Action>();
    private readonly List<Action<string>> pendingHeroFetchFailureCallbacks = new List<Action<string>>();
    private readonly List<Action> pendingItemFetchSuccessCallbacks = new List<Action>();
    private readonly List<Action<string>> pendingItemFetchFailureCallbacks = new List<Action<string>>();
    private readonly List<Action> pendingSkillFetchSuccessCallbacks = new List<Action>();
    private readonly List<Action<string>> pendingSkillFetchFailureCallbacks = new List<Action<string>>();

    /// <summary>Cấu hình chung từ xa của Game (Version, Maintenance,...)</summary>
    public RemoteGameConfig CurrentGameConfig { get; private set; }

    /// <summary>Mùa Banner Gacha hiện tại đang kích hoạt.</summary>
    public GachaSeasonDocument CurrentGachaSeason => currentGachaSeason;

    /// <summary>Danh sách Banner đang mở thuộc mùa hiện tại (sắp xếp theo SortOrder tăng dần).</summary>
    public IReadOnlyList<GachaBannerConfig> ActiveGachaBanners => activeGachaBanners;

    /// <summary>Banner tiêu điểm đầu tiên (dùng làm banner mặc định khi mở GachaScene).</summary>
    public GachaBannerConfig PrimaryGachaBanner => activeGachaBanners != null && activeGachaBanners.Count > 0 ? activeGachaBanners[0] : null;

    /// <summary>Đã tải và nạp xong cấu hình tướng từ Firebase hay chưa.</summary>
    public bool IsLoaded { get; private set; } = false;

    /// <summary>Đã tải và nạp xong cấu hình bộ kỹ năng tướng (HeroSkillConfigs) từ Firebase hay chưa.</summary>
    public bool IsSkillConfigsLoaded { get; private set; } = false;

    /// <summary>Đã tải và nạp xong cấu hình vật phẩm (ItemConfigs) từ Firebase hay chưa.</summary>
    public bool IsItemConfigsLoaded { get; private set; } = false;

    /// <summary>Đã tải xong dữ liệu Banner Gacha hiện tại (kèm Sprite R2) hay chưa.</summary>
    public bool IsGachaBannersLoaded { get; private set; } = false;

    /// <summary>Sự kiện kích hoạt khi cấu hình tướng hoàn tất tải từ Firebase.</summary>
    public event Action OnConfigsLoaded;

    /// <summary>Sự kiện kích hoạt khi cấu hình bộ kỹ năng tướng (HeroSkillConfigs) hoàn tất tải từ Firebase.</summary>
    public event Action OnSkillConfigsLoaded;

    /// <summary>Sự kiện kích hoạt khi cấu hình vật phẩm (ItemConfigs) hoàn tất tải từ Firebase.</summary>
    public event Action OnItemConfigsLoaded;

    /// <summary>Sự kiện kích hoạt khi cấu hình Banner Gacha và Sprite R2 đã sẵn sàng.</summary>
    public event Action OnGachaBannersLoaded;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

#if UNITY_EDITOR
        if (localHeroTemplates == null || localHeroTemplates.Count == 0)
        {
            AutoPopulateLocalTemplates();
        }
        if (localSkillTemplates == null || localSkillTemplates.Count == 0)
        {
            AutoPopulateLocalSkillTemplates();
        }
#endif

        // Khởi tạo trước bộ nhớ cache từ các template cục bộ có sẵn
        PreloadLocalTemplates();
        PreloadLocalSkillTemplates();
        PreloadLocalItemTemplates();
    }

    private void Start()
    {
#if UNITY_EDITOR
        // Tự động nạp cấu hình từ Firestore CHỈ khi play-test thẳng vào scene khác trong Editor (tránh trùng với LoginScene)
        if (Application.isPlaying &&
            !string.Equals(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, "LoginScene", StringComparison.OrdinalIgnoreCase))
        {
            if (!IsLoaded && !isFetchingHeroConfigs)
            {
                LoadHeroConfigsFromRemote();
            }
            if (!IsSkillConfigsLoaded && !isFetchingSkillConfigs)
            {
                LoadHeroSkillConfigsFromRemote();
            }
            if (!IsItemConfigsLoaded && !isFetchingItemConfigs)
            {
                LoadItemConfigsFromRemote();
            }
        }
#endif
    }

    /// <summary>
    /// Nạp toàn bộ cấu hình tướng, vật phẩm và kỹ năng từ bộ nhớ đệm đĩa nếu khớp <paramref name="expectedConfigVersion"/>.
    /// </summary>
    public bool TryLoadAllConfigsFromDiskCache(int expectedConfigVersion)
    {
        if (!ConfigDiskCache.TryLoadValidBundle(expectedConfigVersion, out var heroes, out var items, out var skills))
        {
            return false;
        }

        // Apply HeroStats trước khi IsSkillConfigsLoaded = true để tránh kích hoạt truy vấn lẻ từng skill
        ApplyRemoteHeroConfigs(heroes);
        ApplyRemoteItemConfigs(items);
        ApplyRemoteHeroSkillConfigs(skills);

        IsLoaded = true;
        IsItemConfigsLoaded = true;
        IsSkillConfigsLoaded = true;

        OnConfigsLoaded?.Invoke();
        OnItemConfigsLoaded?.Invoke();
        OnSkillConfigsLoaded?.Invoke();
        InventoryService.Instance.NotifyInventoryChanged();

        Debug.Log($"[SystemConfigManager] Đã nạp cấu hình từ Disk Cache (ConfigVersion={expectedConfigVersion}, 0 read Firestore).");
        return true;
    }

    /// <summary>
    /// Lưu toàn bộ cấu hình đã tải từ Firestore xuống đĩa theo <see cref="RemoteGameConfig.ConfigVersion"/> hiện tại.
    /// </summary>
    public void SaveAllRemoteConfigsToDiskCache()
    {
        if (CurrentGameConfig == null ||
            rawHeroConfigs.Count == 0 ||
            rawItemConfigs.Count == 0 ||
            rawSkillConfigs.Count == 0)
        {
            return;
        }

        var distinctSkills = new Dictionary<string, HeroSkillConfigData>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in rawSkillConfigs)
        {
            if (kv.Value != null && !string.IsNullOrWhiteSpace(kv.Value.HeroId))
            {
                distinctSkills[kv.Value.HeroId.Trim()] = kv.Value;
            }
        }

        ConfigDiskCache.SaveBundle(
            CurrentGameConfig.ConfigVersion,
            rawHeroConfigs.Values,
            rawItemConfigs.Values,
            distinctSkills.Values);
    }

    /// <summary>
    /// Lưu cấu hình game chung (RemoteGameConfig) vào instance hệ thống.
    /// </summary>
    public void SetGameConfig(RemoteGameConfig config)
    {
        CurrentGameConfig = config;
    }

    /// <summary>
    /// Đăng ký thêm các ScriptableObject HeroStats cục bộ (dùng làm template Sprite / VFX / Skill).
    /// </summary>
    public void RegisterLocalTemplate(HeroStats template)
    {
        if (template == null || string.IsNullOrEmpty(template.HeroId)) return;
        if (!localHeroTemplates.Contains(template))
        {
            localHeroTemplates.Add(template);
        }

        // Nếu chưa có trong cache thì đưa template vào làm fallback
        string cleanId = NormalizeId(template.HeroId);
        if (!heroStatsCache.ContainsKey(cleanId))
        {
            heroStatsCache[cleanId] = template;
        }
    }

    /// <summary>
    /// Đăng ký hàng loạt template cục bộ.
    /// </summary>
    public void RegisterLocalTemplates(IEnumerable<HeroStats> templates)
    {
        if (templates == null) return;
        foreach (var t in templates)
        {
            RegisterLocalTemplate(t);
        }
    }

    /// <summary>
    /// Tải toàn bộ cấu hình nhân vật từ Firebase Firestore và nạp vào Cache của SystemConfigManager.
    /// </summary>
    public void LoadHeroConfigsFromRemote(Action onSuccess = null, Action<string> onFailure = null)
    {
        if (onSuccess != null) pendingHeroFetchSuccessCallbacks.Add(onSuccess);
        if (onFailure != null) pendingHeroFetchFailureCallbacks.Add(onFailure);

        if (isFetchingHeroConfigs)
        {
            return;
        }

        isFetchingHeroConfigs = true;
        Debug.Log("[SystemConfigManager] Bắt đầu tải cấu hình tướng từ Cloud Firestore...");

        HeroConfigRepository.Instance.GetAllHeroConfigs(
            onSuccess: remoteConfigs =>
            {
                isFetchingHeroConfigs = false;
                ApplyRemoteHeroConfigs(remoteConfigs);
                IsLoaded = true;
                Debug.Log($"[SystemConfigManager] Đã cập nhật thành công {remoteConfigs.Count} cấu hình tướng vào Cache.");
                OnConfigsLoaded?.Invoke();

                var callbacks = new List<Action>(pendingHeroFetchSuccessCallbacks);
                pendingHeroFetchSuccessCallbacks.Clear();
                pendingHeroFetchFailureCallbacks.Clear();
                for (int i = 0; i < callbacks.Count; i++) callbacks[i]?.Invoke();
            },
            onFailure: error =>
            {
                isFetchingHeroConfigs = false;
                Debug.LogWarning($"[SystemConfigManager] Lỗi tải từ Firebase: {error}. Đang sử dụng dữ liệu cục bộ dự phòng.");
                IsLoaded = true; // Vẫn cho phép game chạy tiếp với cache fallback

                var errCallbacks = new List<Action<string>>(pendingHeroFetchFailureCallbacks);
                pendingHeroFetchSuccessCallbacks.Clear();
                pendingHeroFetchFailureCallbacks.Clear();
                for (int i = 0; i < errCallbacks.Count; i++) errCallbacks[i]?.Invoke(error);
            });
    }

    /// <summary>
    /// Tải toàn bộ cấu hình bộ kỹ năng nhân vật (HeroConfigs/{heroId}/Profile/info) từ Firebase Firestore và nạp vào Cache của SystemConfigManager.
    /// Ưu tiên thông tin tên, mô tả, loại kỹ năng trên Firestore; tự động ghép Sprite Icon và VFX từ ScriptableObject cục bộ.
    /// Chống gọi trùng lặp nếu đang có request tải đang chạy.
    /// </summary>
    public void LoadHeroSkillConfigsFromRemote(Action onSuccess = null, Action<string> onFailure = null)
    {
        if (onSuccess != null) pendingSkillFetchSuccessCallbacks.Add(onSuccess);
        if (onFailure != null) pendingSkillFetchFailureCallbacks.Add(onFailure);

        if (isFetchingSkillConfigs)
        {
            return;
        }

        isFetchingSkillConfigs = true;
        Debug.Log("[SystemConfigManager] Bắt đầu tải cấu hình kỹ năng tướng (HeroConfigs/{heroId}/Profile/info) từ Cloud Firestore...");

        HeroSkillConfigRepository.Instance.GetAllHeroSkillConfigs(
            onSuccess: remoteConfigs =>
            {
                isFetchingSkillConfigs = false;
                ApplyRemoteHeroSkillConfigs(remoteConfigs);
                IsSkillConfigsLoaded = true;
                Debug.Log($"[SystemConfigManager] Đã cập nhật thành công {remoteConfigs.Count} cấu hình kỹ năng tướng vào Cache.");
                OnSkillConfigsLoaded?.Invoke();

                var callbacks = new List<Action>(pendingSkillFetchSuccessCallbacks);
                pendingSkillFetchSuccessCallbacks.Clear();
                pendingSkillFetchFailureCallbacks.Clear();
                for (int i = 0; i < callbacks.Count; i++) callbacks[i]?.Invoke();
            },
            onFailure: error =>
            {
                isFetchingSkillConfigs = false;
                Debug.LogWarning($"[SystemConfigManager] Lỗi tải HeroSkillConfigs từ Firebase: {error}. Đang sử dụng HeroSkillConfig cục bộ dự phòng.");
                IsSkillConfigsLoaded = true;

                var errCallbacks = new List<Action<string>>(pendingSkillFetchFailureCallbacks);
                pendingSkillFetchSuccessCallbacks.Clear();
                pendingSkillFetchFailureCallbacks.Clear();
                for (int i = 0; i < errCallbacks.Count; i++) errCallbacks[i]?.Invoke(error);
            });
    }

    /// <summary>
    /// Nạp danh sách HeroSkillConfigData từ Firestore vào bộ nhớ Cache, ghép Sprite Icon và VFX từ template cục bộ nếu có.
    /// Đồng thời gán trực tiếp HeroSkillConfig runtime đã cập nhật vào các instance HeroStats runtime (không ghi đè asset gốc).
    /// </summary>
    public void ApplyRemoteHeroSkillConfigs(List<HeroSkillConfigData> remoteConfigs)
    {
        if (remoteConfigs == null) return;

        PreloadLocalSkillTemplates();

        foreach (var remote in remoteConfigs)
        {
            if (remote == null || string.IsNullOrEmpty(remote.HeroId)) continue;

            string cleanId = NormalizeId(remote.HeroId);
            string stripped = StripHeroPrefix(cleanId);
            string withPrefix = "hero_" + stripped;

            rawSkillConfigs[cleanId] = remote;
            rawSkillConfigs[stripped] = remote;
            rawSkillConfigs[withPrefix] = remote;

            HeroSkillConfig localTemplate = FindLocalSkillTemplate(remote.HeroId);
            HeroSkillConfig finalSkill;

            if (localTemplate != null)
            {
                finalSkill = localTemplate.Clone();
                finalSkill.ApplyRemoteConfig(remote);
            }
            else
            {
                finalSkill = HeroSkillConfig.CreateFromRemote(remote);
            }

            heroSkillCache[cleanId] = finalSkill;
            heroSkillCache[stripped] = finalSkill;
            heroSkillCache[withPrefix] = finalSkill;

            // Chỉ đồng bộ vào HeroStats nếu đó là instance runtime (tránh ghi đè ScriptableObject asset gốc trong Editor)
            AssignSkillToRuntimeStatCache(cleanId, finalSkill);
            AssignSkillToRuntimeStatCache(stripped, finalSkill);
            AssignSkillToRuntimeStatCache(withPrefix, finalSkill);
        }

        cachedSkills = GetAllHeroSkillConfigs();
    }

    private void AssignSkillToRuntimeStatCache(string key, HeroSkillConfig skillConfig)
    {
        if (string.IsNullOrEmpty(key) || skillConfig == null) return;
        if (heroStatsCache.TryGetValue(key, out HeroStats cachedStat) && cachedStat != null)
        {
            if (localHeroTemplates == null || !localHeroTemplates.Contains(cachedStat))
            {
                cachedStat.SetSkillConfig(skillConfig);
            }
        }
    }

    /// <summary>
    /// [API Chính] Tra cứu cấu hình kỹ năng HeroSkillConfig O(1) ưu tiên từ Cache Firestore, fallback về ScriptableObject cục bộ.
    /// </summary>
    public HeroSkillConfig GetHeroSkillConfig(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return null;

        if (heroSkillCache.Count == 0)
        {
            PreloadLocalSkillTemplates();
        }

        string cleanId = NormalizeId(heroId);
        if (heroSkillCache.TryGetValue(cleanId, out HeroSkillConfig cached) && cached != null)
        {
            return cached;
        }

        string stripped = StripHeroPrefix(cleanId);
        if (heroSkillCache.TryGetValue(stripped, out HeroSkillConfig strippedCached) && strippedCached != null)
        {
            return strippedCached;
        }

        string withPrefix = "hero_" + stripped;
        if (heroSkillCache.TryGetValue(withPrefix, out HeroSkillConfig prefixCached) && prefixCached != null)
        {
            return prefixCached;
        }

        var local = FindLocalSkillTemplate(heroId);
        if (local != null)
        {
            heroSkillCache[cleanId] = local;
            return local;
        }

        return null;
    }

    /// <summary>
    /// Thử tra cứu cấu hình Bộ Kỹ Năng Tướng O(1).
    /// </summary>
    public bool TryGetHeroSkillConfig(string heroId, out HeroSkillConfig skillConfig)
    {
        skillConfig = GetHeroSkillConfig(heroId);
        return skillConfig != null;
    }

    /// <summary>
    /// Lấy dữ liệu DTO thô của Bộ Kỹ Năng &amp; Hồ Sơ Tướng từ Firebase nếu cần xem trực tiếp.
    /// </summary>
    public HeroSkillConfigData GetRawHeroSkillConfig(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return null;
        string cleanId = NormalizeId(heroId);
        if (rawSkillConfigs.TryGetValue(cleanId, out var raw)) return raw;

        string stripped = StripHeroPrefix(cleanId);
        if (rawSkillConfigs.TryGetValue(stripped, out var rawStripped)) return rawStripped;

        string withPrefix = "hero_" + stripped;
        return rawSkillConfigs.TryGetValue(withPrefix, out var rawPrefix) ? rawPrefix : null;
    }

    private readonly HashSet<string> requestedHeroProfileFallbacks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Đảm bảo dữ liệu "HeroConfigs/{heroId}/Profile/info" của một Tướng cụ thể đã được tải về nếu chưa có trong Cache.
    /// </summary>
    public void EnsureHeroProfileLoaded(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return;
        if (GetRawHeroSkillConfig(heroId) != null) return;

        if (!IsSkillConfigsLoaded)
        {
            LoadHeroSkillConfigsFromRemote();
            return;
        }

        string cleanId = NormalizeId(heroId);
        string stripped = StripHeroPrefix(cleanId);
        string targetId = cleanId.StartsWith("hero_", StringComparison.OrdinalIgnoreCase) ? cleanId : ("hero_" + stripped);

        if (!requestedHeroProfileFallbacks.Add(targetId)) return;

        HeroSkillConfigRepository.Instance.GetHeroSkillConfigById(targetId, skillData =>
        {
            if (skillData != null)
            {
                ApplyRemoteHeroSkillConfigs(new List<HeroSkillConfigData> { skillData });
                OnSkillConfigsLoaded?.Invoke();
            }
        });
    }

    /// <summary>
    /// Lấy toàn bộ danh sách HeroSkillConfig đang có trong hệ thống (đã ưu tiên dữ liệu Firestore + bổ sung fallback cục bộ).
    /// </summary>
    public List<HeroSkillConfig> GetAllHeroSkillConfigs()
    {
        if (heroSkillCache.Count == 0)
        {
            PreloadLocalSkillTemplates();
        }

        var result = new List<HeroSkillConfig>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var kvp in heroSkillCache)
        {
            if (kvp.Value == null || string.IsNullOrEmpty(kvp.Value.HeroId)) continue;
            if (seenIds.Add(kvp.Value.HeroId))
            {
                result.Add(kvp.Value);
            }
        }
        return result;
    }

    /// <summary>
    /// Tải toàn bộ cấu hình vật phẩm (ItemConfigs) từ Firebase Firestore và nạp vào Cache của SystemConfigManager.
    /// Ưu tiên thông số trên Firestore, tự động ghép Sprite Icon từ ScriptableObject cục bộ và fallback khi offline.
    /// </summary>
    public void LoadItemConfigsFromRemote(Action onSuccess = null, Action<string> onFailure = null)
    {
        if (onSuccess != null) pendingItemFetchSuccessCallbacks.Add(onSuccess);
        if (onFailure != null) pendingItemFetchFailureCallbacks.Add(onFailure);

        if (isFetchingItemConfigs)
        {
            return;
        }

        isFetchingItemConfigs = true;
        Debug.Log("[SystemConfigManager] Bắt đầu tải cấu hình vật phẩm (ItemConfigs) từ Cloud Firestore...");

        ItemConfigRepository.Instance.GetAllItemConfigs(
            onSuccess: remoteConfigs =>
            {
                isFetchingItemConfigs = false;
                ApplyRemoteItemConfigs(remoteConfigs);
                IsItemConfigsLoaded = true;
                Debug.Log($"[SystemConfigManager] Đã cập nhật thành công {remoteConfigs.Count} cấu hình vật phẩm (ItemConfigs) từ Firestore vào Cache.");
                OnItemConfigsLoaded?.Invoke();
                InventoryService.Instance.NotifyInventoryChanged();

                var callbacks = new List<Action>(pendingItemFetchSuccessCallbacks);
                pendingItemFetchSuccessCallbacks.Clear();
                pendingItemFetchFailureCallbacks.Clear();
                for (int i = 0; i < callbacks.Count; i++) callbacks[i]?.Invoke();
            },
            onFailure: error =>
            {
                isFetchingItemConfigs = false;
                Debug.LogWarning($"[SystemConfigManager] Lỗi tải ItemConfigs từ Firebase: {error}. Đang sử dụng ItemDatabaseSO cục bộ dự phòng.");
                IsItemConfigsLoaded = true;

                var errCallbacks = new List<Action<string>>(pendingItemFetchFailureCallbacks);
                pendingItemFetchSuccessCallbacks.Clear();
                pendingItemFetchFailureCallbacks.Clear();
                for (int i = 0; i < errCallbacks.Count; i++) errCallbacks[i]?.Invoke(error);
            });
    }

    /// <summary>
    /// Nạp danh sách ItemConfigData từ Firestore vào bộ nhớ Cache, ghép Sprite Icon từ template cục bộ nếu có.
    /// </summary>
    public void ApplyRemoteItemConfigs(List<ItemConfigData> remoteConfigs)
    {
        if (remoteConfigs == null) return;

        PreloadLocalItemTemplates();

        foreach (var remote in remoteConfigs)
        {
            if (remote == null || string.IsNullOrEmpty(remote.ItemId)) continue;

            string cleanId = NormalizeId(remote.ItemId);
            rawItemConfigs[cleanId] = remote;

            ItemConfigSO localTemplate = FindLocalItemTemplate(remote.ItemId);
            ItemConfigSO finalItem;

            if (localTemplate != null)
            {
                finalItem = localTemplate.Clone();
                finalItem.ApplyRemoteConfig(remote);
            }
            else
            {
                finalItem = ItemConfigSO.CreateFromRemote(remote);
            }

            itemConfigCache[cleanId] = finalItem;
        }

        cachedItems = GetAllItemConfigs();
    }

    /// <summary>
    /// [API Chính] Tra cứu cấu hình vật phẩm ItemConfigSO O(1) ưu tiên từ Cache Firestore, fallback về ScriptableObject cục bộ.
    /// </summary>
    public ItemConfigSO GetItemConfig(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return null;

        if (itemConfigCache.Count == 0)
        {
            PreloadLocalItemTemplates();
        }

        string cleanId = NormalizeId(itemId);
        if (itemConfigCache.TryGetValue(cleanId, out ItemConfigSO cached) && cached != null)
        {
            return cached;
        }

        var local = FindLocalItemTemplate(itemId);
        if (local != null)
        {
            itemConfigCache[cleanId] = local;
            return local;
        }

        return null;
    }

    /// <summary>
    /// Thử tra cứu cấu hình Vật phẩm O(1).
    /// </summary>
    public bool TryGetItemConfig(string itemId, out ItemConfigSO config)
    {
        config = GetItemConfig(itemId);
        return config != null;
    }

    /// <summary>
    /// Lấy dữ liệu DTO thô của Vật phẩm từ Firebase nếu cần xem trực tiếp.
    /// </summary>
    public ItemConfigData GetRawItemConfig(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return null;
        string cleanId = NormalizeId(itemId);
        return rawItemConfigs.TryGetValue(cleanId, out var raw) ? raw : null;
    }

    /// <summary>
    /// Lấy toàn bộ danh sách ItemConfigSO đang có trong hệ thống (đã ưu tiên dữ liệu Firestore + bổ sung fallback cục bộ).
    /// </summary>
    public List<ItemConfigSO> GetAllItemConfigs()
    {
        if (itemConfigCache.Count == 0)
        {
            PreloadLocalItemTemplates();
        }

        var result = new List<ItemConfigSO>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var kvp in itemConfigCache)
        {
            if (kvp.Value == null || string.IsNullOrEmpty(kvp.Value.ItemId)) continue;
            if (seenIds.Add(kvp.Value.ItemId))
            {
                result.Add(kvp.Value);
            }
        }
        return result;
    }

    /// <summary>
    /// Lấy danh sách ItemConfigSO theo phân loại ItemType (ưu tiên dữ liệu Firestore).
    /// </summary>
    public List<ItemConfigSO> GetItemConfigsByType(ItemType type)
    {
        var all = GetAllItemConfigs();
        var result = new List<ItemConfigSO>();
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] != null && all[i].Type == type)
            {
                result.Add(all[i]);
            }
        }
        return result;
    }

    /// <summary>
    /// Lấy danh sách Trang bị theo vị trí EquipSlot (ưu tiên dữ liệu Firestore).
    /// </summary>
    public List<ItemConfigSO> GetEquipmentConfigsBySlot(EquipSlot slot)
    {
        var all = GetAllItemConfigs();
        var result = new List<ItemConfigSO>();
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] != null && all[i].Type == ItemType.Equipment && all[i].Slot == slot)
            {
                result.Add(all[i]);
            }
        }
        return result;
    }

    /// <summary>
    /// Nạp dữ liệu từ danh sách Remote configs vào bộ nhớ Cache.
    /// </summary>
    public void ApplyRemoteHeroConfigs(List<HeroConfigData> remoteConfigs)
    {
        if (remoteConfigs == null) return;

        foreach (var remote in remoteConfigs)
        {
            if (remote == null || string.IsNullOrEmpty(remote.HeroId)) continue;

            string cleanId = NormalizeId(remote.HeroId);
            rawHeroConfigs[cleanId] = remote;

            // Tìm xem có ScriptableObject template nào khớp ID để lấy Sprite và SkillConfig không
            HeroStats localTemplate = FindLocalTemplate(remote.HeroId);
            HeroStats finalStats;

            if (localTemplate != null)
            {
                // Clone ra instance runtime độc lập để không ghi đè asset gốc
                finalStats = localTemplate.Clone();
                finalStats.ApplyRemoteStats(remote);
            }
            else
            {
                // Tạo mới instance runtime từ dữ liệu Firebase
                finalStats = HeroStats.Create(
                    id: remote.HeroId,
                    name: remote.HeroName,
                    hp: remote.BaseHp,
                    atk: remote.BaseAtk,
                    def: remote.BaseDef,
                    speed: remote.BaseSpeed,
                    critRate: remote.BaseCritRate,
                    critDamage: remote.BaseCritDamage,
                    maxRage: remote.MaxRage,
                    rarity: remote.Rarity,
                    role: remote.Role,
                    hpGrowth: remote.HpGrowthPerLevel,
                    atkGrowth: remote.AtkGrowthPerLevel,
                    defGrowth: remote.DefGrowthPerLevel
                );
            }

            heroStatsCache[cleanId] = finalStats;

            // Đăng ký thêm alias nếu có dạng "hero_hitomi" <-> "hitomi"
            string stripped = StripHeroPrefix(cleanId);
            if (!stripped.Equals(cleanId, StringComparison.OrdinalIgnoreCase))
            {
                heroStatsCache[stripped] = finalStats;
            }

            // Nếu HeroSkillConfigs từ Firestore đã được nạp, gán instance HeroSkillConfig runtime vào HeroStats này
            if (heroSkillCache.TryGetValue(cleanId, out HeroSkillConfig syncedSkill) && syncedSkill != null)
            {
                finalStats.SetSkillConfig(syncedSkill);
            }
            else if (heroSkillCache.TryGetValue(stripped, out HeroSkillConfig strippedSkill) && strippedSkill != null)
            {
                finalStats.SetSkillConfig(strippedSkill);
            }
            else if (IsSkillConfigsLoaded && !rawSkillConfigs.ContainsKey(cleanId))
            {
                string targetHeroId = remote.HeroId.Trim();
                HeroSkillConfigRepository.Instance.GetHeroSkillConfigById(targetHeroId, skillData =>
                {
                    if (skillData != null)
                    {
                        ApplyRemoteHeroSkillConfigs(new List<HeroSkillConfigData> { skillData });
                        OnSkillConfigsLoaded?.Invoke();
                    }
                });
            }
        }

        // Cập nhật danh sách hiển thị trên Inspector để Dev quan sát trực tiếp lúc Runtime
        cachedHeroes = GetAllHeroStats();
    }

    /// <summary>
    /// [API Chính] Tra cứu cấu hình chỉ số HeroStats O(1) từ bộ nhớ Cache.
    /// </summary>
    /// <param name="heroId">Mã định danh của tướng (VD: "hero_hitomi", "hitomi")</param>
    /// <returns>Đối tượng HeroStats runtime chứa chỉ số cập nhật từ Firebase.</returns>
    public HeroStats GetHeroStats(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return null;

        string cleanId = NormalizeId(heroId);

        // 1. Tìm trong Cache đã nạp từ Firebase
        if (heroStatsCache.TryGetValue(cleanId, out HeroStats cached))
        {
            return cached;
        }

        // 2. Thử tìm với tiền tố hoặc không tiền tố "hero_"
        string stripped = StripHeroPrefix(cleanId);
        if (heroStatsCache.TryGetValue(stripped, out HeroStats strippedCached))
        {
            return strippedCached;
        }

        string withPrefix = "hero_" + stripped;
        if (heroStatsCache.TryGetValue(withPrefix, out HeroStats withPrefixCached))
        {
            return withPrefixCached;
        }

        // 3. Fallback: tìm trong local templates
        var local = FindLocalTemplate(heroId);
        if (local != null)
        {
            Debug.LogWarning($"[SystemConfigManager] Hero '{heroId}' chưa có trong cache Firebase, sử dụng Local Template.");
            return local;
        }

        Debug.LogWarning($"[SystemConfigManager] Không tìm thấy dữ liệu cho HeroId: '{heroId}'!");
        return null;
    }

    /// <summary>
    /// Thử tra cứu cấu hình Tướng O(1).
    /// </summary>
    public bool TryGetHeroStats(string heroId, out HeroStats stats)
    {
        stats = GetHeroStats(heroId);
        return stats != null;
    }

    /// <summary>
    /// Lấy dữ liệu DTO thô từ Firebase nếu cần xem trực tiếp.
    /// </summary>
    public HeroConfigData GetRawHeroConfig(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return null;
        string cleanId = NormalizeId(heroId);
        if (rawHeroConfigs.TryGetValue(cleanId, out var raw)) return raw;

        string stripped = StripHeroPrefix(cleanId);
        if (rawHeroConfigs.TryGetValue(stripped, out var rawStripped)) return rawStripped;

        return null;
    }

    /// <summary>
    /// Lấy toàn bộ danh sách HeroStats đang có trong hệ thống.
    /// </summary>
    public List<HeroStats> GetAllHeroStats()
    {
        HashSet<HeroStats> distinct = new HashSet<HeroStats>(heroStatsCache.Values);
        return new List<HeroStats>(distinct);
    }

    /// <summary>
    /// Lấy toàn bộ danh sách cấu hình DTO thô từ Firebase.
    /// </summary>
    public List<HeroConfigData> GetAllRawConfigs()
    {
        HashSet<HeroConfigData> distinct = new HashSet<HeroConfigData>(rawHeroConfigs.Values);
        return new List<HeroConfigData>(distinct);
    }

    // ── Gacha Banner Cache API (Đọc từ Firestore + Sprite Cloudflare R2) ─────

    /// <summary>
    /// Lưu Mùa Banner hiện tại và lọc/sắp xếp danh sách Banner đang mở vào Cache.
    /// </summary>
    public void SetGachaSeason(GachaSeasonDocument season)
    {
        currentGachaSeason = season;
        activeGachaBanners.Clear();
        bannerByIdCache.Clear();

        if (season != null)
        {
            var sorted = season.GetSortedActiveBanners(DateTime.UtcNow, checkSchedule: true);
            activeGachaBanners.AddRange(sorted);

            if (season.Banners != null)
            {
                foreach (var kvp in season.Banners)
                {
                    if (kvp.Value != null && !string.IsNullOrEmpty(kvp.Key))
                    {
                        bannerByIdCache[kvp.Key] = kvp.Value;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Đánh dấu Banner & Sprite R2 đã nạp xong và thông báo cho các UI đang lắng nghe.
    /// </summary>
    public void MarkGachaBannersLoaded(bool invokeEvent = true)
    {
        IsGachaBannersLoaded = true;
        if (invokeEvent)
        {
            OnGachaBannersLoaded?.Invoke();
        }
    }

    /// <summary>
    /// Tra cứu O(1) cấu hình một Banner theo BannerId (VD: "banner_ss1_limited").
    /// </summary>
    public GachaBannerConfig GetGachaBanner(string bannerId)
    {
        if (string.IsNullOrEmpty(bannerId)) return null;
        return bannerByIdCache.TryGetValue(bannerId.Trim(), out var banner) ? banner : null;
    }

    /// <summary>
    /// Lấy trực tiếp Sprite nền chính của Banner (đã tải từ Cloudflare R2) để gắn vào UI Image.
    /// </summary>
    public Sprite GetGachaBannerSprite(string bannerId)
    {
        var banner = GetGachaBanner(bannerId);
        return banner != null ? banner.BannerSprite : null;
    }

    /// <summary>
    /// Lấy trực tiếp Sprite nút Tab của Banner (từ Cloudflare R2; fallback sang Sprite chính nếu không có).
    /// </summary>
    public Sprite GetGachaBannerTabSprite(string bannerId)
    {
        var banner = GetGachaBanner(bannerId);
        return banner != null ? banner.ResolvedTabSprite : null;
    }

    /// <summary>
    /// Kiểm tra xem URL ảnh R2 đã được tải thành Sprite trong RAM trước đó chưa.
    /// </summary>
    public bool TryGetCachedBannerSprite(string url, out Sprite sprite)
    {
        sprite = null;
        if (string.IsNullOrEmpty(url)) return false;
        return bannerSpriteUrlCache.TryGetValue(url, out sprite) && sprite != null;
    }

    /// <summary>
    /// Lưu Sprite đã tải theo URL Cloudflare R2 vào bộ nhớ đệm RAM.
    /// </summary>
    public void CacheBannerSprite(string url, Sprite sprite)
    {
        if (string.IsNullOrEmpty(url) || sprite == null) return;
        bannerSpriteUrlCache[url] = sprite;
    }

    // ── Private Helpers ──────────────────────────────────────────────────────
    private void PreloadLocalTemplates()
    {
        if (localHeroTemplates == null) return;
        foreach (var t in localHeroTemplates)
        {
            if (t == null || string.IsNullOrEmpty(t.HeroId)) continue;
            string cleanId = NormalizeId(t.HeroId);
            heroStatsCache[cleanId] = t;

            string stripped = StripHeroPrefix(cleanId);
            if (!stripped.Equals(cleanId, StringComparison.OrdinalIgnoreCase))
            {
                heroStatsCache[stripped] = t;
            }

            if (t.HeroSkillConfig != null)
            {
                RegisterLocalSkillTemplateInternal(t.HeroSkillConfig, cleanId);
            }
        }
    }

    private void PreloadLocalSkillTemplates()
    {
        if (localHeroTemplates != null)
        {
            foreach (var h in localHeroTemplates)
            {
                if (h != null && h.HeroSkillConfig != null)
                {
                    RegisterLocalSkillTemplateInternal(h.HeroSkillConfig, h.HeroId);
                }
            }
        }

        if (localSkillTemplates != null)
        {
            foreach (var s in localSkillTemplates)
            {
                if (s != null)
                {
                    RegisterLocalSkillTemplateInternal(s, s.HeroId);
                }
            }
        }
    }

    private void RegisterLocalSkillTemplateInternal(HeroSkillConfig skillTemplate, string fallbackHeroId = "")
    {
        if (skillTemplate == null) return;
        if (!localSkillTemplates.Contains(skillTemplate))
        {
            localSkillTemplates.Add(skillTemplate);
        }

        string rawId = !string.IsNullOrEmpty(skillTemplate.HeroId) ? skillTemplate.HeroId : fallbackHeroId;
        if (string.IsNullOrEmpty(rawId)) return;

        string cleanId = NormalizeId(rawId);
        string stripped = StripHeroPrefix(cleanId);
        string withPrefix = "hero_" + stripped;

        if (!heroSkillCache.ContainsKey(cleanId)) heroSkillCache[cleanId] = skillTemplate;
        if (!heroSkillCache.ContainsKey(stripped)) heroSkillCache[stripped] = skillTemplate;
        if (!heroSkillCache.ContainsKey(withPrefix)) heroSkillCache[withPrefix] = skillTemplate;
    }

    private HeroSkillConfig FindLocalSkillTemplate(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return null;

        string cleanId = NormalizeId(heroId);
        string stripped = StripHeroPrefix(cleanId);

        if (localSkillTemplates != null)
        {
            foreach (var s in localSkillTemplates)
            {
                if (s == null) continue;
                string sClean = NormalizeId(s.HeroId);
                string sStripped = StripHeroPrefix(sClean);
                if (sClean.Equals(cleanId, StringComparison.OrdinalIgnoreCase) ||
                    sStripped.Equals(stripped, StringComparison.OrdinalIgnoreCase))
                {
                    return s;
                }
            }
        }

        var heroTemplate = FindLocalTemplate(heroId);
        if (heroTemplate != null && heroTemplate.HeroSkillConfig != null)
        {
            return heroTemplate.HeroSkillConfig;
        }

        if (!string.IsNullOrEmpty(stripped))
        {
            string capName = char.ToUpper(stripped[0]) + stripped.Substring(1);
            var resSkill = CombatResourceCache.GetHeroSkillConfig($"Skill/{capName}Skill")
                        ?? CombatResourceCache.GetHeroSkillConfig($"Skill/{stripped}Skill");
            if (resSkill != null) return resSkill;

#if UNITY_EDITOR
            var editorSkill = UnityEditor.AssetDatabase.LoadAssetAtPath<HeroSkillConfig>($"Assets/DataObject/Skill/{capName}Skill.asset")
                           ?? UnityEditor.AssetDatabase.LoadAssetAtPath<HeroSkillConfig>($"Assets/DataObject/Skill/{stripped}Skill.asset");
            if (editorSkill != null) return editorSkill;
#endif
        }

        return null;
    }

    private void PreloadLocalItemTemplates()
    {
        var db = ItemDatabaseSO.Instance;
        if (db == null) return;

        var localItems = db.GetAllLocalItems();
        if (localItems == null) return;

        for (int i = 0; i < localItems.Count; i++)
        {
            var item = localItems[i];
            if (item == null || string.IsNullOrEmpty(item.ItemId)) continue;
            string cleanId = NormalizeId(item.ItemId);
            if (!itemConfigCache.ContainsKey(cleanId))
            {
                itemConfigCache[cleanId] = item;
            }
        }
    }

    private ItemConfigSO FindLocalItemTemplate(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return null;
        var db = ItemDatabaseSO.Instance;
        return db != null ? db.GetLocalItemTemplate(itemId) : null;
    }

    private HeroStats FindLocalTemplate(string heroId)
    {
        if (localHeroTemplates == null || localHeroTemplates.Count == 0) return null;

        string cleanId = NormalizeId(heroId);
        string stripped = StripHeroPrefix(cleanId);

        foreach (var t in localHeroTemplates)
        {
            if (t == null) continue;
            string tClean = NormalizeId(t.HeroId);
            string tStripped = StripHeroPrefix(tClean);

            if (tClean.Equals(cleanId, StringComparison.OrdinalIgnoreCase) ||
                tStripped.Equals(stripped, StringComparison.OrdinalIgnoreCase) ||
                t.HeroName.Equals(cleanId, StringComparison.OrdinalIgnoreCase))
            {
                return t;
            }
        }

        return null;
    }

    private static string NormalizeId(string id)
    {
        return id != null ? id.Trim().ToLower() : "";
    }

    private static string StripHeroPrefix(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        return id.StartsWith("hero_") ? id.Substring(5) : id;
    }

#if UNITY_EDITOR
    [ContextMenu("⚡ Quét & Nạp Local Templates (AssetDatabase)")]
    public void AutoPopulateLocalTemplates()
    {
        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:HeroStats", new[] { "Assets/DataObject/Hero" });
        if (guids == null || guids.Length == 0)
        {
            guids = UnityEditor.AssetDatabase.FindAssets("t:HeroStats");
        }

        if (guids != null)
        {
            localHeroTemplates.Clear();
            foreach (var guid in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                HeroStats stat = UnityEditor.AssetDatabase.LoadAssetAtPath<HeroStats>(path);
                if (stat != null && !localHeroTemplates.Contains(stat))
                {
                    localHeroTemplates.Add(stat);
                }
            }
            Debug.Log($"[SystemConfigManager] Đã tự động nạp {localHeroTemplates.Count} template ScriptableObject cục bộ.");
        }

        AutoPopulateLocalSkillTemplates();
    }

    [ContextMenu("⚡ Quét & Nạp Local Skill Templates (AssetDatabase)")]
    public void AutoPopulateLocalSkillTemplates()
    {
        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:HeroSkillConfig", new[] { "Assets/DataObject/Skill" });
        if (guids == null || guids.Length == 0)
        {
            guids = UnityEditor.AssetDatabase.FindAssets("t:HeroSkillConfig");
        }

        if (guids != null)
        {
            localSkillTemplates.Clear();
            foreach (var guid in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                HeroSkillConfig skill = UnityEditor.AssetDatabase.LoadAssetAtPath<HeroSkillConfig>(path);
                if (skill != null && !localSkillTemplates.Contains(skill))
                {
                    localSkillTemplates.Add(skill);
                }
            }
            Debug.Log($"[SystemConfigManager] Đã tự động nạp {localSkillTemplates.Count} template HeroSkillConfig cục bộ.");
        }
    }
#endif
}
