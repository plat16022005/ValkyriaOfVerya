using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// [Service] Điều phối việc tải thông tin Mùa Banner Gacha hiện tại từ Repository,
/// tải các hình ảnh từ Cloudflare R2 (có Disk Cache + RAM Cache), chuyển thành <see cref="Sprite"/>
/// và lưu vào <see cref="SystemConfigManager.Instance"/> để mọi UI Gacha gắn trực tiếp.
/// </summary>
public class GachaBannerService
{
    private const int REQUEST_TIMEOUT_SECONDS = 15;
    private const string CACHE_FOLDER_NAME = "GachaBannerCache";

    private static GachaBannerService instance;
    public static GachaBannerService Instance => instance ??= new GachaBannerService();

    private readonly List<Action> pendingSuccessCallbacks = new List<Action>();
    private readonly List<Action<string>> pendingFailureCallbacks = new List<Action<string>>();
    private bool isLoading = false;
    private string persistentCacheDir;

    public event Action OnGachaStateUpdated;

    public PlayerGachaStateDocument CurrentGachaState { get; private set; }
    public bool IsRolling { get; private set; }

    private string gachaStateUserId = "";
    private string gachaStateServerId = "";
    private bool isLoadingGachaState = false;
    private readonly List<Action<PlayerGachaStateDocument>> pendingGachaStateSuccess = new List<Action<PlayerGachaStateDocument>>();
    private readonly List<Action<string>> pendingGachaStateFailure = new List<Action<string>>();

    /// <summary>
    /// Đảm bảo thông tin Banner hiện tại và Sprite R2 đã được nạp vào <see cref="SystemConfigManager.Instance"/>.
    /// Nếu đã nạp trước đó và không ép tải lại (<paramref name="forceRefresh"/> = false) sẽ trả kết quả ngay lập tức.
    /// </summary>
    public void EnsureActiveBannersLoaded(
        bool forceRefresh = false,
        Action<float, string> onProgress = null,
        Action onComplete = null,
        Action<string> onFailure = null)
    {
        var configMgr = SystemConfigManager.Instance;
        if (!forceRefresh && configMgr != null && configMgr.IsGachaBannersLoaded)
        {
            onProgress?.Invoke(1f, "Đang tải tài nguyên...");
            onComplete?.Invoke();
            return;
        }

        if (onComplete != null) pendingSuccessCallbacks.Add(onComplete);
        if (onFailure != null) pendingFailureCallbacks.Add(onFailure);

        if (isLoading) return;
        isLoading = true;

        // Đọc Application.persistentDataPath trên Main Thread trước khi vào callback bất đồng bộ
        persistentCacheDir = Path.Combine(Application.persistentDataPath, CACHE_FOLDER_NAME);
        onProgress?.Invoke(0.1f, "Đang tải dữ liệu...");

        GachaBannerRepository.Instance.GetActiveSeason(
            onSuccess: season => HandleSeasonFetched(season, onProgress),
            onFailure: err =>
            {
                Debug.LogWarning($"[GachaBannerService] Không thể tải GachaBanners: {err}");
                FinishLoad(isSuccess: false, errorMsg: err);
            }
        );
    }

    private void HandleSeasonFetched(GachaSeasonDocument season, Action<float, string> onProgress)
    {
        var configMgr = SystemConfigManager.Instance;
        configMgr.SetGachaSeason(season);

        var activeBanners = configMgr.ActiveGachaBanners;
        if (activeBanners == null || activeBanners.Count == 0)
        {
            configMgr.MarkGachaBannersLoaded(invokeEvent: true);
            onProgress?.Invoke(1f, "Đang tải tài nguyên...");
            FinishLoad(isSuccess: true, errorMsg: null);
            return;
        }

        // Gom các URL ảnh R2 duy nhất cần tải cho BannerSprite và BannerTabSprite
        var urlToTargets = new Dictionary<string, List<Action<Sprite>>>(StringComparer.Ordinal);

        void RegisterTarget(string rawUrl, Action<Sprite> assignSprite, Func<Sprite> resolveFallback)
        {
            string url = rawUrl != null ? rawUrl.Trim() : "";
            if (string.IsNullOrEmpty(url))
            {
                Sprite fallback = resolveFallback?.Invoke();
                if (fallback != null) assignSprite(fallback);
                return;
            }

            if (!urlToTargets.TryGetValue(url, out var list))
            {
                list = new List<Action<Sprite>>();
                urlToTargets[url] = list;
            }
            list.Add(assignSprite);
        }

        for (int i = 0; i < activeBanners.Count; i++)
        {
            GachaBannerConfig banner = activeBanners[i];
            if (banner == null) continue;

            RegisterTarget(
                banner.BannerImageUrl,
                sprite => banner.BannerSprite = sprite ?? LoadLocalFallbackSprite(banner.BannerArtKey),
                () => LoadLocalFallbackSprite(banner.BannerArtKey)
            );

            RegisterTarget(
                banner.BannerTabImageUrl,
                sprite => banner.BannerTabSprite = sprite,
                null
            );
        }

        if (urlToTargets.Count == 0)
        {
            configMgr.MarkGachaBannersLoaded(invokeEvent: true);
            onProgress?.Invoke(1f, "Đang tải tài nguyên...");
            FinishLoad(isSuccess: true, errorMsg: null);
            return;
        }

        onProgress?.Invoke(0.45f, "Đang tải tài nguyên...");

        int totalUrls = urlToTargets.Count;
        int completedUrls = 0;

        foreach (var kvp in urlToTargets)
        {
            string targetUrl = kvp.Key;
            List<Action<Sprite>> assigners = kvp.Value;

            ResolveSpriteFromUrl(targetUrl, sprite =>
            {
                for (int i = 0; i < assigners.Count; i++)
                {
                    assigners[i]?.Invoke(sprite);
                }

                completedUrls++;
                float progress = 0.45f + (0.55f * completedUrls / totalUrls);
                onProgress?.Invoke(progress, "Đang tải tài nguyên...");

                if (completedUrls >= totalUrls)
                {
                    configMgr.MarkGachaBannersLoaded(invokeEvent: true);
                    Debug.Log($"[GachaBannerService] Hoàn tất nạp {activeBanners.Count} banner & tải {totalUrls} ảnh R2.");
                    FinishLoad(isSuccess: true, errorMsg: null);
                }
            });
        }
    }

    private void ResolveSpriteFromUrl(string url, Action<Sprite> onResolved)
    {
        // 1. Kiểm tra RAM Cache trên SystemConfigManager
        if (SystemConfigManager.Instance.TryGetCachedBannerSprite(url, out Sprite memSprite))
        {
            onResolved?.Invoke(memSprite);
            return;
        }

        // 2. Kiểm tra Disk Cache cục bộ theo Hash URL
        string cacheFilePath = GetDiskCachePath(url);
        if (!string.IsNullOrEmpty(cacheFilePath) && File.Exists(cacheFilePath))
        {
            try
            {
                byte[] cachedBytes = File.ReadAllBytes(cacheFilePath);
                Sprite diskSprite = CreateSpriteFromBytes(cachedBytes, url);
                if (diskSprite != null)
                {
                    SystemConfigManager.Instance.CacheBannerSprite(url, diskSprite);
                    onResolved?.Invoke(diskSprite);
                    return;
                }

                // File cache bị hỏng -> xóa để tải lại từ R2
                File.Delete(cacheFilePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GachaBannerService] Lỗi đọc Disk Cache '{cacheFilePath}': {ex.Message}");
            }
        }

        // 3. Tải ảnh từ Cloudflare R2 bằng UnityWebRequest
        UnityWebRequest request = UnityWebRequest.Get(url);
        request.timeout = REQUEST_TIMEOUT_SECONDS;

        var asyncOp = request.SendWebRequest();
        asyncOp.completed += _ =>
        {
            Sprite downloadedSprite = null;
            try
            {
                if (request.result == UnityWebRequest.Result.Success)
                {
                    byte[] data = request.downloadHandler != null ? request.downloadHandler.data : null;
                    downloadedSprite = CreateSpriteFromBytes(data, url);

                    if (downloadedSprite != null)
                    {
                        SystemConfigManager.Instance.CacheBannerSprite(url, downloadedSprite);
                        TrySaveDiskCache(cacheFilePath, data);
                    }
                    else
                    {
                        Debug.LogWarning($"[GachaBannerService] Không thể giải mã ảnh (chỉ hỗ trợ PNG/JPG) từ R2 URL: {url}");
                    }
                }
                else
                {
                    Debug.LogWarning($"[GachaBannerService] Tải ảnh banner từ R2 thất bại ({request.responseCode}): {request.error} | URL: {url}");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GachaBannerService] Lỗi xử lý ảnh banner '{url}': {ex.Message}");
            }
            finally
            {
                request.Dispose();
            }

            onResolved?.Invoke(downloadedSprite);
        };
    }

    private static Sprite CreateSpriteFromBytes(byte[] bytes, string label)
    {
        if (bytes == null || bytes.Length == 0) return null;

        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp
        };

        // markNonReadable: true giúp giải phóng bản sao RAM hệ thống sau khi đẩy lên GPU
        if (!tex.LoadImage(bytes, markNonReadable: true))
        {
            UnityEngine.Object.Destroy(tex);
            return null;
        }

        Sprite sprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            100f
        );
        sprite.name = ExtractFileNameFromUrl(label);
        return sprite;
    }

    private string GetDiskCachePath(string url)
    {
        if (string.IsNullOrEmpty(persistentCacheDir) || string.IsNullOrEmpty(url)) return null;

        try
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(url));
                var sb = new StringBuilder(32);
                for (int i = 0; i < 16; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }

                string ext = ".img";
                if (Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
                {
                    string pathExt = Path.GetExtension(uri.AbsolutePath);
                    if (!string.IsNullOrEmpty(pathExt) && pathExt.Length <= 5)
                    {
                        ext = pathExt.ToLowerInvariant();
                    }
                }

                return Path.Combine(persistentCacheDir, sb.ToString() + ext);
            }
        }
        catch
        {
            return null;
        }
    }

    private void TrySaveDiskCache(string cacheFilePath, byte[] bytes)
    {
        if (string.IsNullOrEmpty(cacheFilePath) || bytes == null || bytes.Length == 0) return;

        try
        {
            if (!Directory.Exists(persistentCacheDir))
            {
                Directory.CreateDirectory(persistentCacheDir);
            }
            File.WriteAllBytes(cacheFilePath, bytes);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[GachaBannerService] Không thể lưu Disk Cache ảnh banner: {ex.Message}");
        }
    }

    private static string ExtractFileNameFromUrl(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
        {
            string fileName = Path.GetFileNameWithoutExtension(uri.AbsolutePath);
            if (!string.IsNullOrEmpty(fileName)) return fileName;
        }
        return "BannerSprite";
    }

    private static Sprite LoadLocalFallbackSprite(string bannerArtKey)
    {
        if (string.IsNullOrEmpty(bannerArtKey)) return null;
        return Resources.Load<Sprite>($"Gacha/{bannerArtKey}") ?? Resources.Load<Sprite>(bannerArtKey);
    }

    private void FinishLoad(bool isSuccess, string errorMsg)
    {
        isLoading = false;

        if (isSuccess)
        {
            var callbacks = new List<Action>(pendingSuccessCallbacks);
            pendingSuccessCallbacks.Clear();
            pendingFailureCallbacks.Clear();

            for (int i = 0; i < callbacks.Count; i++)
            {
                callbacks[i]?.Invoke();
            }
        }
        else
        {
            var callbacks = new List<Action<string>>(pendingFailureCallbacks);
            pendingSuccessCallbacks.Clear();
            pendingFailureCallbacks.Clear();

            for (int i = 0; i < callbacks.Count; i++)
            {
                callbacks[i]?.Invoke(errorMsg);
            }
        }
    }

    // =========================================================================
    // CUNG CẤP DỮ LIỆU ĐỌC TỪ SINGLETON CHO GACHA SCENE UI (ZERO-TRUST READONLY)
    // =========================================================================

    public const string ITEM_ID_STANDARD_TICKET = "item_04";
    public const string ITEM_ID_PREMIUM_TICKET = "item_05";

    private static readonly string[] RarityTierOrder = { "UR", "SSR", "SR", "R" };

    /// <summary>
    /// Lấy mùa Gacha hiện tại đang lưu trong RAM Singleton (<see cref="SystemConfigManager"/>).
    /// </summary>
    public GachaSeasonDocument GetCurrentSeason()
    {
        return SystemConfigManager.Instance != null ? SystemConfigManager.Instance.CurrentGachaSeason : null;
    }

    /// <summary>
    /// Lấy danh sách Banner Gacha đang hoạt động từ RAM Singleton (<see cref="SystemConfigManager"/>).
    /// </summary>
    public IReadOnlyList<GachaBannerConfig> GetActiveBanners()
    {
        if (SystemConfigManager.Instance == null || SystemConfigManager.Instance.ActiveGachaBanners == null)
        {
            return Array.Empty<GachaBannerConfig>();
        }
        return SystemConfigManager.Instance.ActiveGachaBanners;
    }

    /// <summary>
    /// Đọc số lượng Vé Gacha (item_05 cao cấp, item_04 sơ cấp) và Gems hiện có từ Singleton để hiển thị UI.
    /// </summary>
    public (int premiumTickets, int standardTickets, int gems) GetPlayerGachaCurrencies()
    {
        int premium = InventoryService.Instance != null ? InventoryService.Instance.GetItemCount(ITEM_ID_PREMIUM_TICKET) : 0;
        int standard = InventoryService.Instance != null ? InventoryService.Instance.GetItemCount(ITEM_ID_STANDARD_TICKET) : 0;
        int gems = PlayerDataManager.Instance != null && PlayerDataManager.Instance.Wallet != null
            ? PlayerDataManager.Instance.Wallet.Gems
            : 0;
        return (premium, standard, gems);
    }

    /// <summary>
    /// Tính toán vật phẩm tiêu hao, số lượng và icon cho nút quay (x1 / x10) theo Banner đang chọn và dữ liệu trong Singleton.
    /// </summary>
    public GachaRollCostDisplay GetRollCostDisplay(GachaBannerConfig banner, bool isMultiRoll)
    {
        if (banner == null) return default;

        GachaCostConfig cost = banner.Cost;
        int multiCount = cost != null && cost.MultiRollCount > 1 ? cost.MultiRollCount : 10;
        int rollCount = isMultiRoll ? multiCount : 1;

        string ticketItemId = ResolveBannerTicketItemId(banner, cost);
        int ticketPerRoll = cost != null ? Math.Max(0, cost.TicketPerRoll) : 1;
        if (cost == null || (ticketPerRoll == 0 && cost.GemCostPerRoll <= 0))
        {
            ticketPerRoll = 1;
        }

        int totalTicketsNeeded = ticketPerRoll * rollCount;
        int ownedTickets = !string.IsNullOrEmpty(ticketItemId) && InventoryService.Instance != null
            ? InventoryService.Instance.GetItemCount(ticketItemId)
            : 0;

        int gemCostPerRoll = cost != null ? Math.Max(0, cost.GemCostPerRoll) : 0;
        int totalGemsNeeded = gemCostPerRoll * rollCount;
        int ownedGems = PlayerDataManager.Instance != null && PlayerDataManager.Instance.Wallet != null
            ? PlayerDataManager.Instance.Wallet.Gems
            : 0;

        bool canUseTickets = !string.IsNullOrEmpty(ticketItemId) && totalTicketsNeeded > 0;
        bool useGemFallback = canUseTickets
            && cost != null
            && cost.AllowGemFallback
            && totalGemsNeeded > 0
            && ownedTickets < totalTicketsNeeded
            && ownedGems >= totalGemsNeeded;

        if (!canUseTickets || useGemFallback)
        {
            return new GachaRollCostDisplay
            {
                RollCount = rollCount,
                UseGems = true,
                CostItemId = "gems",
                CostAmount = totalGemsNeeded,
                CostIcon = null,
                HasEnoughCost = totalGemsNeeded > 0 && ownedGems >= totalGemsNeeded
            };
        }

        return new GachaRollCostDisplay
        {
            RollCount = rollCount,
            UseGems = false,
            CostItemId = ticketItemId,
            CostAmount = totalTicketsNeeded,
            CostIcon = ResolveItemIconSprite(ticketItemId),
            HasEnoughCost = ownedTickets >= totalTicketsNeeded
        };
    }

    /// <summary>
    /// Lấy icon <see cref="Sprite"/> của vật phẩm từ <see cref="ItemDatabaseSO"/> theo <paramref name="itemId"/>.
    /// </summary>
    public Sprite ResolveItemIconSprite(string itemId)
    {
        if (string.IsNullOrEmpty(itemId) || ItemDatabaseSO.Instance == null) return null;

        ItemConfigSO itemConfig = ItemDatabaseSO.Instance.GetItem(itemId);
        return itemConfig != null ? itemConfig.Icon : null;
    }

    private static string ResolveBannerTicketItemId(GachaBannerConfig banner, GachaCostConfig cost)
    {
        if (cost != null && !string.IsNullOrWhiteSpace(cost.TicketItemId))
        {
            return cost.TicketItemId.Trim();
        }

        if (banner != null && !string.IsNullOrEmpty(banner.BannerType)
            && banner.BannerType.IndexOf("standard", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ITEM_ID_STANDARD_TICKET;
        }

        return ITEM_ID_PREMIUM_TICKET;
    }

    /// <summary>
    /// Kiểm tra người chơi đã sở hữu Tướng có <paramref name="heroId"/> trong RAM Singleton hay chưa.
    /// </summary>
    public bool IsHeroOwned(string heroId)
    {
        return FindOwnedHeroEntry(heroId) != null;
    }

    /// <summary>
    /// Kiểm tra Tướng có nằm trong danh sách Rate-Up của Banner hay không.
    /// </summary>
    public bool IsRateUpHero(GachaBannerConfig banner, string heroId)
    {
        if (banner == null || banner.RateUpHeroIds == null || string.IsNullOrEmpty(heroId)) return false;

        string targetCanonical = NormalizeHeroKey(heroId);
        for (int i = 0; i < banner.RateUpHeroIds.Count; i++)
        {
            if (NormalizeHeroKey(banner.RateUpHeroIds[i]) == targetCanonical)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Chọn Tướng tiêu điểm hiển thị ở khung Spotlight (ưu tiên Rate-Up[0], sau đó đến Tướng phẩm chất cao nhất trong Pool).
    /// </summary>
    public HeroDisplayData GetSpotlightHero(GachaBannerConfig banner)
    {
        if (banner == null) return null;

        if (banner.RateUpHeroIds != null && banner.RateUpHeroIds.Count > 0)
        {
            for (int i = 0; i < banner.RateUpHeroIds.Count; i++)
            {
                string id = banner.RateUpHeroIds[i];
                if (string.IsNullOrWhiteSpace(id)) continue;

                HeroRarity? poolRarity = FindHeroRarityInPool(banner, id);
                return ResolveHeroDisplayData(id, poolRarity);
            }
        }

        List<HeroDisplayData> obtainable = GetObtainableHeroes(banner);
        if (obtainable.Count == 0) return null;

        HeroRarity highestRarity = obtainable[0].Rarity;
        for (int i = 0; i < obtainable.Count; i++)
        {
            if (obtainable[i].Rarity != highestRarity) break;
            if (obtainable[i].HeroData != null)
            {
                return obtainable[i];
            }
        }

        return obtainable[0];
    }

    /// <summary>
    /// Lấy danh sách toàn bộ Tướng có thể quay ra trong <paramref name="banner"/>,
    /// sắp xếp theo Phẩm chất giảm dần (UR -> SSR -> SR -> R), ưu tiên Rate-Up và trọng số cao.
    /// </summary>
    public List<HeroDisplayData> GetObtainableHeroes(GachaBannerConfig banner)
    {
        var result = new List<HeroDisplayData>();
        if (banner == null || banner.Pool == null || banner.Pool.Count == 0) return result;

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < RarityTierOrder.Length; i++)
        {
            string tier = RarityTierOrder[i];
            if (banner.Pool.TryGetValue(tier, out var tierEntries))
            {
                AppendPoolTierEntries(banner, tier, tierEntries, seenIds, result);
            }
        }

        // Bổ sung an toàn nếu có key phẩm chất ngoài UR/SSR/SR/R
        foreach (var kvp in banner.Pool)
        {
            bool known = false;
            for (int i = 0; i < RarityTierOrder.Length; i++)
            {
                if (string.Equals(kvp.Key, RarityTierOrder[i], StringComparison.OrdinalIgnoreCase))
                {
                    known = true;
                    break;
                }
            }
            if (!known)
            {
                AppendPoolTierEntries(banner, kvp.Key, kvp.Value, seenIds, result);
            }
        }

        return result;
    }

    /// <summary>
    /// Chỉ lấy danh sách Tướng thuộc một bậc phẩm chất cụ thể (VD: "SR") từ Pool đã lưu trong Singleton.
    /// </summary>
    public List<HeroDisplayData> GetObtainableHeroesByRarity(GachaBannerConfig banner, string rarityTier)
    {
        var result = new List<HeroDisplayData>();
        if (banner == null || banner.Pool == null || banner.Pool.Count == 0 || string.IsNullOrWhiteSpace(rarityTier))
        {
            return result;
        }

        string targetTier = rarityTier.Trim();
        List<GachaPoolEntry> matchedEntries = FindPoolEntriesByTier(banner, targetTier);
        if (matchedEntries == null || matchedEntries.Count == 0)
        {
            return result;
        }

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AppendPoolTierEntries(banner, targetTier, matchedEntries, seenIds, result);
        return result;
    }

    private List<GachaPoolEntry> FindPoolEntriesByTier(GachaBannerConfig banner, string targetTier)
    {
        if (banner.Pool.TryGetValue(targetTier, out var exactEntries))
        {
            return exactEntries;
        }

        foreach (var kvp in banner.Pool)
        {
            if (string.Equals(kvp.Key, targetTier, StringComparison.OrdinalIgnoreCase))
            {
                return kvp.Value;
            }
        }

        return null;
    }

    private void AppendPoolTierEntries(
        GachaBannerConfig banner,
        string tierKey,
        List<GachaPoolEntry> entries,
        HashSet<string> seenIds,
        List<HeroDisplayData> destination)
    {
        if (entries == null || entries.Count == 0) return;

        var sorted = new List<GachaPoolEntry>(entries);
        sorted.Sort((a, b) =>
        {
            bool aRateUp = IsRateUpHero(banner, a?.HeroId);
            bool bRateUp = IsRateUpHero(banner, b?.HeroId);
            if (aRateUp != bRateUp) return bRateUp.CompareTo(aRateUp);

            int weightCmp = (b?.Weight ?? 0).CompareTo(a?.Weight ?? 0);
            if (weightCmp != 0) return weightCmp;

            return string.Compare(a?.HeroId, b?.HeroId, StringComparison.OrdinalIgnoreCase);
        });

        HeroRarity parsedRarity = ParseRarityKey(tierKey);
        for (int i = 0; i < sorted.Count; i++)
        {
            GachaPoolEntry entry = sorted[i];
            if (entry == null || string.IsNullOrWhiteSpace(entry.HeroId)) continue;

            string canonical = NormalizeHeroKey(entry.HeroId);
            if (!seenIds.Add(canonical)) continue;

            HeroDisplayData data = ResolveHeroDisplayData(entry.HeroId, parsedRarity);
            if (data != null)
            {
                destination.Add(data);
            }
        }
    }

    /// <summary>
    /// Chuẩn hóa dữ liệu hiển thị cho một Hero từ RAM Singleton (<see cref="SystemConfigManager"/> & <see cref="PlayerDataManager"/>).
    /// </summary>
    public HeroDisplayData ResolveHeroDisplayData(string heroId, HeroRarity? rarityOverride = null)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return null;

        HeroStats stats = SystemConfigManager.Instance != null
            ? SystemConfigManager.Instance.GetHeroStats(heroId)
            : null;

        if (stats == null && PlayerDataManager.Instance != null)
        {
            stats = PlayerDataManager.Instance.ResolveHeroStats(heroId);
        }

        UserHeroData ownedEntry = FindOwnedHeroEntry(heroId);
        string displayName = stats != null && !string.IsNullOrWhiteSpace(stats.HeroName)
            ? stats.HeroName
            : FormatHeroDisplayName(heroId);

        HeroRole roleType = stats != null
            ? stats.Role
            : HeroRosterService.DetermineHeroRoleEnum(heroId);

        HeroRarity rarity = rarityOverride ?? (stats != null ? stats.Rarity : HeroRarity.R);
        Sprite avatar = stats != null ? (stats.AvatarImage != null ? stats.AvatarImage : stats.Avatar) : null;
        Sprite fullBody = stats != null ? stats.FullBodyImage : null;

        return new HeroDisplayData
        {
            HeroId = heroId,
            HeroName = displayName,
            Level = ownedEntry != null ? Mathf.Max(1, ownedEntry.Level) : 1,
            Star = ownedEntry != null ? Mathf.Max(1, ownedEntry.Star) : 1,
            Rarity = rarity,
            RoleType = roleType,
            Role = roleType.ToDisplayName(),
            Avatar = avatar,
            FullBodyImage = fullBody,
            HeroData = ownedEntry,
            ConfigStats = stats
        };
    }

    private UserHeroData FindOwnedHeroEntry(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return null;
        var heroesDoc = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.Heroes : null;
        if (heroesDoc == null || heroesDoc.Heroes == null || heroesDoc.Heroes.Count == 0) return null;

        UserHeroData exact = heroesDoc.GetHero(heroId);
        if (exact != null) return exact;

        string targetCanonical = NormalizeHeroKey(heroId);
        foreach (var kvp in heroesDoc.Heroes)
        {
            if (NormalizeHeroKey(kvp.Key) == targetCanonical)
            {
                return kvp.Value;
            }
        }
        return null;
    }

    private HeroRarity? FindHeroRarityInPool(GachaBannerConfig banner, string heroId)
    {
        if (banner == null || banner.Pool == null || string.IsNullOrWhiteSpace(heroId)) return null;

        string targetCanonical = NormalizeHeroKey(heroId);
        for (int i = 0; i < RarityTierOrder.Length; i++)
        {
            string tier = RarityTierOrder[i];
            if (!banner.Pool.TryGetValue(tier, out var entries) || entries == null) continue;

            for (int j = 0; j < entries.Count; j++)
            {
                if (entries[j] != null && NormalizeHeroKey(entries[j].HeroId) == targetCanonical)
                {
                    return ParseRarityKey(tier);
                }
            }
        }
        return null;
    }

    private static HeroRarity ParseRarityKey(string tierKey)
    {
        if (string.IsNullOrWhiteSpace(tierKey)) return HeroRarity.R;
        switch (tierKey.Trim().ToUpperInvariant())
        {
            case "UR": return HeroRarity.UR;
            case "SSR": return HeroRarity.SSR;
            case "SR": return HeroRarity.SR;
            default: return HeroRarity.R;
        }
    }

    private static string NormalizeHeroKey(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return "";
        string clean = heroId.Trim().ToLowerInvariant();
        return clean.StartsWith("hero_") ? clean.Substring(5) : clean;
    }

    private static string FormatHeroDisplayName(string heroId)
    {
        string canonical = NormalizeHeroKey(heroId);
        if (string.IsNullOrEmpty(canonical)) return "Valkyrie";
        return char.ToUpper(canonical[0]) + canonical.Substring(1);
    }

    // =========================================================================
    // TRẠNG THÁI PITY & LUỒNG QUAY GACHA (SERVER-AUTHORITATIVE)
    // =========================================================================

    /// <summary>
    /// Xóa cache Pity/Lượt quay khi đăng xuất hoặc đổi server.
    /// </summary>
    public void ClearGachaStateCache()
    {
        CurrentGachaState = null;
        gachaStateUserId = "";
        gachaStateServerId = "";
        isLoadingGachaState = false;
        pendingGachaStateSuccess.Clear();
        pendingGachaStateFailure.Clear();
        IsRolling = false;
    }

    /// <summary>
    /// Nạp trước trạng thái GachaState từ kết quả Cloud Function getInitialUserData
    /// để tránh trễ hoặc lỗi quyền khi GachaScene mở lần đầu.
    /// </summary>
    public void ApplyInitialGachaState(PlayerGachaStateDocument doc, string userId = null, string serverId = null)
    {
        if (doc == null) return;

        string resolvedUserId = !string.IsNullOrEmpty(userId) ? userId : ResolveCurrentUserId();
        string resolvedServerId = !string.IsNullOrEmpty(serverId) ? serverId : ResolveCurrentServerId();
        if (string.IsNullOrEmpty(resolvedUserId)) return;

        gachaStateUserId = resolvedUserId;
        gachaStateServerId = resolvedServerId;
        CurrentGachaState = doc;

        if (isLoadingGachaState)
        {
            FinishGachaStateLoad(true, CurrentGachaState, null);
        }

        OnGachaStateUpdated?.Invoke();
    }

    /// <summary>
    /// Nạp trạng thái Pity & tổng lượt quay Gacha của người chơi tại Shard Server hiện tại.
    /// </summary>
    public void EnsureGachaStateLoaded(
        bool forceRefresh = false,
        Action<PlayerGachaStateDocument> onComplete = null,
        Action<string> onFailure = null)
    {
        string userId = ResolveCurrentUserId();
        string serverId = ResolveCurrentServerId();

        if (string.IsNullOrEmpty(userId))
        {
            onFailure?.Invoke("Người chơi chưa đăng nhập.");
            return;
        }

        bool sameContext = string.Equals(gachaStateUserId, userId, StringComparison.Ordinal)
                        && string.Equals(gachaStateServerId, serverId, StringComparison.OrdinalIgnoreCase);

        if (!sameContext)
        {
            CurrentGachaState = null;
        }

        if (!forceRefresh && sameContext && CurrentGachaState != null)
        {
            onComplete?.Invoke(CurrentGachaState);
            return;
        }

        if (onComplete != null) pendingGachaStateSuccess.Add(onComplete);
        if (onFailure != null) pendingGachaStateFailure.Add(onFailure);

        if (isLoadingGachaState && sameContext) return;

        gachaStateUserId = userId;
        gachaStateServerId = serverId;
        isLoadingGachaState = true;

        string requestedUserId = userId;
        string requestedServerId = serverId;

        GachaBannerRepository.Instance.FetchPlayerGachaState(
            requestedUserId,
            requestedServerId,
            doc =>
            {
                if (!string.Equals(gachaStateUserId, requestedUserId, StringComparison.Ordinal)
                    || !string.Equals(gachaStateServerId, requestedServerId, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                CurrentGachaState = doc ?? new PlayerGachaStateDocument();
                FinishGachaStateLoad(true, CurrentGachaState, null);
                OnGachaStateUpdated?.Invoke();
            },
            err =>
            {
                if (!string.Equals(gachaStateUserId, requestedUserId, StringComparison.Ordinal)
                    || !string.Equals(gachaStateServerId, requestedServerId, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                Debug.LogWarning($"[GachaBannerService] Không thể tải UserData/GachaState: {err}");
                FinishGachaStateLoad(false, null, err);
            }
        );
    }

    public static string ResolvePityGroupKey(GachaBannerConfig banner)
    {
        if (banner == null) return "";
        string group = banner.Pity != null ? banner.Pity.SharedPityGroup : "";
        return string.IsNullOrWhiteSpace(group) ? (banner.BannerId ?? "") : group.Trim();
    }

    public GachaPityGroupState GetPityStateForBanner(GachaBannerConfig banner)
    {
        if (banner == null || CurrentGachaState == null) return new GachaPityGroupState();
        return CurrentGachaState.GetPityGroupState(ResolvePityGroupKey(banner));
    }

    public int GetBannerTotalRolls(GachaBannerConfig banner)
    {
        if (banner == null || CurrentGachaState == null) return 0;
        return CurrentGachaState.GetBannerTotalRolls(banner.BannerId);
    }

    public int GetRemainingRollsForBanner(GachaBannerConfig banner)
    {
        if (banner == null || banner.MaxTotalRolls <= 0) return int.MaxValue;
        return Math.Max(0, banner.MaxTotalRolls - GetBannerTotalRolls(banner));
    }

    /// <summary>
    /// Kiểm tra điều kiện sơ bộ trước khi gọi Cloud Function rollHeroGacha (lịch, giới hạn lượt, tài nguyên).
    /// Logic quyết định cuối cùng vẫn nằm trên Server (Zero-Trust).
    /// </summary>
    public bool CanRollCount(GachaBannerConfig banner, int rollCount, out string reason)
    {
        if (IsRolling)
        {
            reason = "Đang xử lý triệu hồi, vui lòng chờ...";
            return false;
        }

        if (banner == null)
        {
            reason = "Chưa chọn Banner Gacha.";
            return false;
        }

        GachaSeasonDocument season = GetCurrentSeason();
        DateTime nowUtc = DateTime.UtcNow;

        if (season == null || !season.IsActive || !season.IsWithinSchedule(nowUtc))
        {
            reason = "Mùa Banner Gacha hiện không hoạt động.";
            return false;
        }

        if (!banner.IsActive || !banner.IsWithinSchedule(nowUtc))
        {
            reason = $"Banner '{banner.Title}' hiện ngoài thời gian mở quay.";
            return false;
        }

        int allowedMultiCount = Math.Max(1, banner.Cost != null ? banner.Cost.MultiRollCount : 10);
        if (rollCount != 1 && rollCount != allowedMultiCount)
        {
            reason = $"Banner chỉ hỗ trợ quay x1 hoặc x{allowedMultiCount}.";
            return false;
        }

        if (banner.MaxTotalRolls > 0)
        {
            int usedRolls = GetBannerTotalRolls(banner);
            if (usedRolls + rollCount > banner.MaxTotalRolls)
            {
                reason = $"Banner đã đạt giới hạn tối đa {banner.MaxTotalRolls} lượt (đã quay {usedRolls}).";
                return false;
            }
        }

        GachaRollCostDisplay cost = GetRollCostDisplay(banner, rollCount > 1);
        if (!cost.IsValid)
        {
            reason = "Cấu hình chi phí Banner không hợp lệ.";
            return false;
        }

        if (!cost.HasEnoughCost)
        {
            reason = cost.UseGems
                ? $"Không đủ Đá Quý để quay x{rollCount} (Cần {cost.CostAmount})."
                : $"Không đủ vật phẩm triệu hồi để quay x{rollCount} (Cần {cost.CostAmount}).";
            return false;
        }

        reason = "";
        return true;
    }

    /// <summary>
    /// Thực thi lượt quay Gacha chuẩn Zero-Trust qua Cloud Function <c>rollHeroGacha</c>,
    /// đồng bộ kết quả về Singleton (<see cref="PlayerDataManager"/>, <see cref="InventoryService"/>, <see cref="CurrentGachaState"/>).
    /// </summary>
    public void ExecuteRoll(
        GachaBannerConfig banner,
        int rollCount,
        Action<GachaRollOutcome> onSuccess,
        Action<string> onFailure,
        bool isTutorialRoll = false)
    {
        if (!CanRollCount(banner, rollCount, out string invalidReason))
        {
            onFailure?.Invoke(invalidReason);
            return;
        }

        string userId = ResolveCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            onFailure?.Invoke("Bạn cần đăng nhập trước khi quay Gacha.");
            return;
        }

        string serverId = ResolveCurrentServerId();
        GachaSeasonDocument season = GetCurrentSeason();
        string seasonId = season != null ? season.SeasonId : "";

        IsRolling = true;

        GachaBannerRepository.Instance.RollHeroGacha(
            serverId,
            seasonId,
            banner.BannerId,
            rollCount,
            outcome =>
            {
                IsRolling = false;

                if (outcome == null || !outcome.Success)
                {
                    string serverMsg = outcome != null && !string.IsNullOrEmpty(outcome.Message)
                        ? outcome.Message
                        : "Máy chủ trả về kết quả quay không hợp lệ.";
                    onFailure?.Invoke(serverMsg);
                    return;
                }

                ApplyRollOutcomeToSingletons(outcome, banner, userId, serverId);
                EnrichOutcomeDisplayData(outcome);
                OnGachaStateUpdated?.Invoke();
                onSuccess?.Invoke(outcome);
            },
            err =>
            {
                IsRolling = false;
                string message = string.IsNullOrEmpty(err) ? "Lỗi kết nối máy chủ Gacha." : err;
                Debug.LogWarning($"[GachaBannerService] ExecuteRoll thất bại: {message}");
                onFailure?.Invoke(message);
            },
            isTutorialRoll
        );
    }

    private void EnrichOutcomeDisplayData(GachaRollOutcome outcome)
    {
        if (outcome == null || outcome.Results == null) return;

        for (int i = 0; i < outcome.Results.Count; i++)
        {
            GachaPullResultItem item = outcome.Results[i];
            if (item == null || string.IsNullOrEmpty(item.HeroId)) continue;
            item.HeroDisplay = ResolveHeroDisplayData(item.HeroId, item.Rarity);
        }
    }

    private void ApplyRollOutcomeToSingletons(
        GachaRollOutcome outcome,
        GachaBannerConfig banner,
        string userId,
        string serverId)
    {
        if (outcome == null) return;

        if (CurrentGachaState == null)
        {
            CurrentGachaState = new PlayerGachaStateDocument();
        }

        string pityGroup = !string.IsNullOrEmpty(outcome.SharedPityGroup)
            ? outcome.SharedPityGroup
            : ResolvePityGroupKey(banner);

        string bannerId = !string.IsNullOrEmpty(outcome.BannerId)
            ? outcome.BannerId
            : (banner != null ? banner.BannerId : "");

        CurrentGachaState.ApplyRollOutcome(
            pityGroup,
            bannerId,
            outcome.UpdatedPityState,
            outcome.BannerTotalRolls,
            outcome.CreatedAt);

        gachaStateUserId = userId;
        gachaStateServerId = serverId;

        PlayerDataManager pdm = PlayerDataManager.Instance;
        if (pdm == null) return;

        if (outcome.UpdatedGems >= 0 && pdm.Wallet != null)
        {
            pdm.Wallet.Gems = outcome.UpdatedGems;
            pdm.ApplyWallet(pdm.Wallet);
        }

        if (outcome.UpdatedInventory != null)
        {
            var nextInventory = new PlayerInventoryDocument
            {
                Items = new Dictionary<string, int>(outcome.UpdatedInventory, StringComparer.OrdinalIgnoreCase)
            };
            pdm.ApplyInventory(nextInventory);
            InventoryService.Instance.NotifyInventoryChanged();
        }

        if (outcome.NewHeroes != null && outcome.NewHeroes.Count > 0)
        {
            PlayerHeroesDocument heroesDoc = pdm.Heroes ?? new PlayerHeroesDocument();
            if (heroesDoc.Heroes == null)
            {
                heroesDoc.Heroes = new Dictionary<string, UserHeroData>();
            }

            foreach (var kvp in outcome.NewHeroes)
            {
                if (string.IsNullOrEmpty(kvp.Key) || kvp.Value == null) continue;
                if (!ContainsNormalizedHeroKey(heroesDoc.Heroes, kvp.Key))
                {
                    heroesDoc.Heroes[kvp.Key] = kvp.Value;
                }
            }

            pdm.ApplyHeroes(heroesDoc);
        }
    }

    private static bool ContainsNormalizedHeroKey(Dictionary<string, UserHeroData> heroes, string targetHeroId)
    {
        if (heroes == null || string.IsNullOrEmpty(targetHeroId)) return false;
        if (heroes.ContainsKey(targetHeroId)) return true;

        string targetNormalized = NormalizeHeroKey(targetHeroId);
        foreach (string key in heroes.Keys)
        {
            if (string.Equals(NormalizeHeroKey(key), targetNormalized, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private void FinishGachaStateLoad(bool isSuccess, PlayerGachaStateDocument doc, string errorMsg)
    {
        isLoadingGachaState = false;

        if (isSuccess)
        {
            var callbacks = new List<Action<PlayerGachaStateDocument>>(pendingGachaStateSuccess);
            pendingGachaStateSuccess.Clear();
            pendingGachaStateFailure.Clear();

            for (int i = 0; i < callbacks.Count; i++)
            {
                callbacks[i]?.Invoke(doc);
            }
        }
        else
        {
            var callbacks = new List<Action<string>>(pendingGachaStateFailure);
            pendingGachaStateSuccess.Clear();
            pendingGachaStateFailure.Clear();

            for (int i = 0; i < callbacks.Count; i++)
            {
                callbacks[i]?.Invoke(errorMsg);
            }
        }
    }

    private static string ResolveCurrentUserId()
    {
        if (FirebaseAuthService.Instance != null && FirebaseAuthService.Instance.CurrentUser != null)
        {
            return FirebaseAuthService.Instance.CurrentUser.UserId ?? "";
        }

        return PlayerDataManager.Instance != null ? (PlayerDataManager.Instance.CurrentUserId ?? "") : "";
    }

    private static string ResolveCurrentServerId()
    {
        if (PlayerSessionManager.Instance != null && !string.IsNullOrEmpty(PlayerSessionManager.Instance.CurrentServerId))
        {
            return PlayerSessionManager.Instance.CurrentServerId;
        }
        return "server-1";
    }
}

