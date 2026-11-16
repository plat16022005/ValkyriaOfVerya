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

    [Header("── Bộ Nhớ Đệm Đang Hoạt Động (Runtime Cache) ──")]
    [Tooltip("Danh sách các instance HeroStats runtime đã nạp từ Firebase và đang hoạt động trong RAM")]
    [SerializeField] private List<HeroStats> cachedHeroes = new List<HeroStats>();

    [Header("── Bộ Nhớ Đệm Banner Gacha (Runtime Cache) ──")]
    [Tooltip("Mùa Banner Gacha đang hoạt động được nạp từ Firestore (default)/GachaBanners")]
    [SerializeField] private GachaSeasonDocument currentGachaSeason;
    [Tooltip("Danh sách Banner đang mở thuộc mùa hiện tại (kèm Sprite đã tải từ Cloudflare R2)")]
    [SerializeField] private List<GachaBannerConfig> activeGachaBanners = new List<GachaBannerConfig>();

    // ── Caches ───────────────────────────────────────────────────────────────
    private readonly Dictionary<string, HeroStats> heroStatsCache = new Dictionary<string, HeroStats>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HeroConfigData> rawHeroConfigs = new Dictionary<string, HeroConfigData>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GachaBannerConfig> bannerByIdCache = new Dictionary<string, GachaBannerConfig>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Sprite> bannerSpriteUrlCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

    /// <summary>Cấu hình chung từ xa của Game (Version, Maintenance,...)</summary>
    public RemoteGameConfig CurrentGameConfig { get; private set; }

    /// <summary>Mùa Banner Gacha hiện tại đang kích hoạt.</summary>
    public GachaSeasonDocument CurrentGachaSeason => currentGachaSeason;

    /// <summary>Danh sách Banner đang mở thuộc mùa hiện tại (sắp xếp theo SortOrder tăng dần).</summary>
    public IReadOnlyList<GachaBannerConfig> ActiveGachaBanners => activeGachaBanners;

    /// <summary>Banner tiêu điểm đầu tiên (dùng làm banner mặc định khi mở GachaScene).</summary>
    public GachaBannerConfig PrimaryGachaBanner => activeGachaBanners != null && activeGachaBanners.Count > 0 ? activeGachaBanners[0] : null;

    /// <summary>Đã tải và nạp xong cấu hình từ Firebase hay chưa.</summary>
    public bool IsLoaded { get; private set; } = false;

    /// <summary>Đã tải xong dữ liệu Banner Gacha hiện tại (kèm Sprite R2) hay chưa.</summary>
    public bool IsGachaBannersLoaded { get; private set; } = false;

    /// <summary>Sự kiện kích hoạt khi cấu hình tướng hoàn tất tải từ Firebase.</summary>
    public event Action OnConfigsLoaded;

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
#endif

        // Khởi tạo trước bộ nhớ cache từ các template cục bộ có sẵn
        PreloadLocalTemplates();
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
        Debug.Log("[SystemConfigManager] Bắt đầu tải cấu hình tướng từ Cloud Firestore...");

        HeroConfigRepository.Instance.GetAllHeroConfigs(
            onSuccess: remoteConfigs =>
            {
                ApplyRemoteHeroConfigs(remoteConfigs);
                IsLoaded = true;
                Debug.Log($"[SystemConfigManager] Đã cập nhật thành công {remoteConfigs.Count} cấu hình tướng vào Cache.");
                OnConfigsLoaded?.Invoke();
                onSuccess?.Invoke();
            },
            onFailure: error =>
            {
                Debug.LogWarning($"[SystemConfigManager] Lỗi tải từ Firebase: {error}. Đang sử dụng dữ liệu cục bộ dự phòng.");
                IsLoaded = true; // Vẫn cho phép game chạy tiếp với cache fallback
                onFailure?.Invoke(error);
            });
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
        }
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
    }
#endif
}
