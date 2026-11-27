using System;
using System.Collections.Generic;
using System.Globalization;
using Firebase.Firestore;
using UnityEngine;

/// <summary>
/// [Model] Helper nội bộ parse an toàn dữ liệu Firestore Map (chống lệch kiểu int64/double/Timestamp/null).
/// </summary>
internal static class GachaFirestoreParseUtil
{
    public static string GetString(IDictionary<string, object> dict, string key, string fallback = "")
    {
        if (dict == null || !dict.TryGetValue(key, out object val) || val == null) return fallback;
        if (val is Timestamp ts) return ts.ToDateTime().ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);
        return val.ToString();
    }

    public static int GetInt(IDictionary<string, object> dict, string key, int fallback = 0)
    {
        if (dict == null || !dict.TryGetValue(key, out object val) || val == null) return fallback;
        try { return Convert.ToInt32(val, CultureInfo.InvariantCulture); }
        catch { return int.TryParse(val.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out int parsed) ? parsed : fallback; }
    }

    public static double GetDouble(IDictionary<string, object> dict, string key, double fallback = 0.0)
    {
        if (dict == null || !dict.TryGetValue(key, out object val) || val == null) return fallback;
        try { return Convert.ToDouble(val, CultureInfo.InvariantCulture); }
        catch { return double.TryParse(val.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out double parsed) ? parsed : fallback; }
    }

    public static bool GetBool(IDictionary<string, object> dict, string key, bool fallback = false)
    {
        if (dict == null || !dict.TryGetValue(key, out object val) || val == null) return fallback;
        if (val is bool b) return b;
        return bool.TryParse(val.ToString(), out bool parsed) ? parsed : fallback;
    }

    public static IDictionary<string, object> GetDict(IDictionary<string, object> dict, string key)
    {
        if (dict != null && dict.TryGetValue(key, out object val) && val is IDictionary<string, object> sub)
        {
            return sub;
        }
        return null;
    }

    public static bool TryParseUtc(string isoOrDateStr, out DateTime utcTime)
    {
        utcTime = default;
        if (string.IsNullOrWhiteSpace(isoOrDateStr)) return false;

        return DateTime.TryParse(
            isoOrDateStr.Trim(),
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
            out utcTime);
    }

    public static bool IsWithinUtcRange(string startTimeStr, string endTimeStr, DateTime utcNow)
    {
        if (TryParseUtc(startTimeStr, out DateTime startUtc) && utcNow < startUtc) return false;
        if (TryParseUtc(endTimeStr, out DateTime endUtc) && utcNow > endUtc) return false;
        return true;
    }
}

/// <summary>
/// [Model] Cấu hình chi phí quay của một Banner Gacha.
/// </summary>
[Serializable]
[FirestoreData]
public class GachaCostConfig
{
    [SerializeField] private string ticketItemId = "";
    [SerializeField] private int ticketPerRoll = 1;
    [SerializeField] private bool allowGemFallback = false;
    [SerializeField] private int gemCostPerRoll = 0;
    [SerializeField] private int multiRollCount = 10;

    [FirestoreProperty] public string TicketItemId { get => ticketItemId; set => ticketItemId = value ?? ""; }
    [FirestoreProperty] public int TicketPerRoll { get => ticketPerRoll; set => ticketPerRoll = value; }
    [FirestoreProperty] public bool AllowGemFallback { get => allowGemFallback; set => allowGemFallback = value; }
    [FirestoreProperty] public int GemCostPerRoll { get => gemCostPerRoll; set => gemCostPerRoll = value; }
    [FirestoreProperty] public int MultiRollCount { get => multiRollCount; set => multiRollCount = value; }

    public GachaCostConfig() { }

    public static GachaCostConfig FromDictionary(IDictionary<string, object> dict)
    {
        var cfg = new GachaCostConfig();
        if (dict == null) return cfg;

        cfg.TicketItemId = GachaFirestoreParseUtil.GetString(dict, "TicketItemId");
        cfg.TicketPerRoll = Math.Max(1, GachaFirestoreParseUtil.GetInt(dict, "TicketPerRoll", 1));
        cfg.AllowGemFallback = GachaFirestoreParseUtil.GetBool(dict, "AllowGemFallback", false);
        cfg.GemCostPerRoll = Math.Max(0, GachaFirestoreParseUtil.GetInt(dict, "GemCostPerRoll", 0));
        cfg.MultiRollCount = Math.Max(1, GachaFirestoreParseUtil.GetInt(dict, "MultiRollCount", 10));
        return cfg;
    }
}

/// <summary>
/// [Model] Cấu hình bảo hiểm (Pity / Rate-Up) của một Banner Gacha.
/// </summary>
[Serializable]
[FirestoreData]
public class GachaPityConfig
{
    [SerializeField] private string sharedPityGroup = "";
    [SerializeField] private int softPityStart = 70;
    [SerializeField] private double softPityStepRate = 0.05;
    [SerializeField] private int hardPityCount = 90;
    [SerializeField] private int guaranteedSrEvery = 10;
    [SerializeField] private bool enableRateUpGuarantee = false;
    [SerializeField] private double rateUpWinChance = 0.5;

    [FirestoreProperty] public string SharedPityGroup { get => sharedPityGroup; set => sharedPityGroup = value ?? ""; }
    [FirestoreProperty] public int SoftPityStart { get => softPityStart; set => softPityStart = value; }
    [FirestoreProperty] public double SoftPityStepRate { get => softPityStepRate; set => softPityStepRate = value; }
    [FirestoreProperty] public int HardPityCount { get => hardPityCount; set => hardPityCount = value; }
    [FirestoreProperty] public int GuaranteedSrEvery { get => guaranteedSrEvery; set => guaranteedSrEvery = value; }
    [FirestoreProperty] public bool EnableRateUpGuarantee { get => enableRateUpGuarantee; set => enableRateUpGuarantee = value; }
    [FirestoreProperty] public double RateUpWinChance { get => rateUpWinChance; set => rateUpWinChance = value; }

    public GachaPityConfig() { }

    public static GachaPityConfig FromDictionary(IDictionary<string, object> dict)
    {
        var cfg = new GachaPityConfig();
        if (dict == null) return cfg;

        cfg.SharedPityGroup = GachaFirestoreParseUtil.GetString(dict, "SharedPityGroup");
        cfg.SoftPityStart = GachaFirestoreParseUtil.GetInt(dict, "SoftPityStart", 70);
        cfg.SoftPityStepRate = GachaFirestoreParseUtil.GetDouble(dict, "SoftPityStepRate", 0.05);
        cfg.HardPityCount = GachaFirestoreParseUtil.GetInt(dict, "HardPityCount", 90);
        cfg.GuaranteedSrEvery = GachaFirestoreParseUtil.GetInt(dict, "GuaranteedSrEvery", 10);
        cfg.EnableRateUpGuarantee = GachaFirestoreParseUtil.GetBool(dict, "EnableRateUpGuarantee", false);
        cfg.RateUpWinChance = GachaFirestoreParseUtil.GetDouble(dict, "RateUpWinChance", 0.0);
        return cfg;
    }
}

/// <summary>
/// [Model] Một Tướng nằm trong Pool quay kèm trọng số.
/// </summary>
[Serializable]
[FirestoreData]
public class GachaPoolEntry
{
    [SerializeField] private string heroId = "";
    [SerializeField] private int weight = 100;

    [FirestoreProperty] public string HeroId { get => heroId; set => heroId = value ?? ""; }
    [FirestoreProperty] public int Weight { get => weight; set => weight = value; }

    public GachaPoolEntry() { }

    public static GachaPoolEntry FromDictionary(IDictionary<string, object> dict)
    {
        if (dict == null) return null;
        string hid = GachaFirestoreParseUtil.GetString(dict, "HeroId");
        if (string.IsNullOrEmpty(hid)) return null;

        return new GachaPoolEntry
        {
            HeroId = hid,
            Weight = Math.Max(0, GachaFirestoreParseUtil.GetInt(dict, "Weight", 100))
        };
    }
}

/// <summary>
/// Dữ liệu hiển thị chi phí và icon tiêu hao cho một nút quay Gacha (x1 / x10).
/// </summary>
public struct GachaRollCostDisplay
{
    public int RollCount;
    public bool UseGems;
    public string CostItemId;
    public int CostAmount;
    public Sprite CostIcon;
    public bool HasEnoughCost;

    public bool IsValid => RollCount > 0;
}

/// <summary>
/// [Model] Quy tắc quy đổi phần thưởng khi quay ra Tướng trùng.
/// </summary>
[Serializable]
[FirestoreData]
public class GachaDuplicateRule
{
    [SerializeField] private int shardAmount = 0;
    [SerializeField] private string bonusItemId = "";
    [SerializeField] private int bonusQty = 0;

    [FirestoreProperty] public int ShardAmount { get => shardAmount; set => shardAmount = value; }
    [FirestoreProperty] public string BonusItemId { get => bonusItemId; set => bonusItemId = value ?? ""; }
    [FirestoreProperty] public int BonusQty { get => bonusQty; set => bonusQty = value; }

    public GachaDuplicateRule() { }

    public static GachaDuplicateRule FromDictionary(IDictionary<string, object> dict)
    {
        var rule = new GachaDuplicateRule();
        if (dict == null) return rule;

        rule.ShardAmount = Math.Max(0, GachaFirestoreParseUtil.GetInt(dict, "ShardAmount", 0));
        rule.BonusItemId = GachaFirestoreParseUtil.GetString(dict, "BonusItemId");
        rule.BonusQty = Math.Max(0, GachaFirestoreParseUtil.GetInt(dict, "BonusQty", 0));
        return rule;
    }
}

/// <summary>
/// [Model] Cấu hình đầy đủ của một Banner Gacha (dùng chung cho cả Firestore DTO và RAM Singleton).
/// Chứa sẵn <see cref="BannerSprite"/> và <see cref="BannerTabSprite"/> tải từ Cloudflare R2 để UI gắn trực tiếp.
/// </summary>
[Serializable]
[FirestoreData]
public class GachaBannerConfig
{
    [SerializeField] private string bannerId = "";
    [SerializeField] private string title = "";
    [SerializeField] private string subtitle = "";
    [SerializeField] private string description = "";
    [SerializeField] private string bannerType = "standard";
    [SerializeField] private int sortOrder = 0;
    [SerializeField] private string themeColor = "";

    [Header("── Hình ảnh Cloudflare R2 & Sprite Runtime ──")]
    [SerializeField] private string bannerImageUrl = "";
    [SerializeField] private string bannerImageKey = "";
    [SerializeField] private string bannerTabImageUrl = "";
    [SerializeField] private string bannerTabImageKey = "";
    [SerializeField] private string bannerArtKey = "";
    [SerializeField] private Sprite bannerSprite;
    [SerializeField] private Sprite bannerTabSprite;

    [Header("── Lịch & Chi phí / Pity ──")]
    [SerializeField] private bool isActive = true;
    [SerializeField] private string startTime = "";
    [SerializeField] private string endTime = "";
    [SerializeField] private int maxTotalRolls = 0;
    [SerializeField] private GachaCostConfig cost = new GachaCostConfig();
    [SerializeField] private GachaPityConfig pity = new GachaPityConfig();
    [SerializeField] private List<string> rateUpHeroIds = new List<string>();

    [FirestoreProperty] public string BannerId { get => bannerId; set => bannerId = value ?? ""; }
    [FirestoreProperty] public string Title { get => title; set => title = value ?? ""; }
    [FirestoreProperty] public string Subtitle { get => subtitle; set => subtitle = value ?? ""; }
    [FirestoreProperty] public string Description { get => description; set => description = value ?? ""; }
    [FirestoreProperty] public string BannerType { get => bannerType; set => bannerType = value ?? "standard"; }
    [FirestoreProperty] public int SortOrder { get => sortOrder; set => sortOrder = value; }
    [FirestoreProperty] public string ThemeColor { get => themeColor; set => themeColor = value ?? ""; }

    [FirestoreProperty] public string BannerImageUrl { get => bannerImageUrl; set => bannerImageUrl = value ?? ""; }
    [FirestoreProperty] public string BannerImageKey { get => bannerImageKey; set => bannerImageKey = value ?? ""; }
    [FirestoreProperty] public string BannerTabImageUrl { get => bannerTabImageUrl; set => bannerTabImageUrl = value ?? ""; }
    [FirestoreProperty] public string BannerTabImageKey { get => bannerTabImageKey; set => bannerTabImageKey = value ?? ""; }
    [FirestoreProperty] public string BannerArtKey { get => bannerArtKey; set => bannerArtKey = value ?? ""; }

    [FirestoreProperty] public bool IsActive { get => isActive; set => isActive = value; }
    [FirestoreProperty] public string StartTime { get => startTime; set => startTime = value ?? ""; }
    [FirestoreProperty] public string EndTime { get => endTime; set => endTime = value ?? ""; }
    [FirestoreProperty] public int MaxTotalRolls { get => maxTotalRolls; set => maxTotalRolls = value; }
    [FirestoreProperty] public GachaCostConfig Cost { get => cost; set => cost = value ?? new GachaCostConfig(); }
    [FirestoreProperty] public GachaPityConfig Pity { get => pity; set => pity = value ?? new GachaPityConfig(); }
    [FirestoreProperty] public List<string> RateUpHeroIds { get => rateUpHeroIds; set => rateUpHeroIds = value ?? new List<string>(); }

    [FirestoreProperty] public Dictionary<string, double> RarityRates { get; set; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    [FirestoreProperty] public Dictionary<string, List<GachaPoolEntry>> Pool { get; set; } = new Dictionary<string, List<GachaPoolEntry>>(StringComparer.OrdinalIgnoreCase);
    [FirestoreProperty] public Dictionary<string, GachaDuplicateRule> DuplicateConversion { get; set; } = new Dictionary<string, GachaDuplicateRule>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Sprite nền chính tải từ <see cref="BannerImageUrl"/> (dùng gắn trực tiếp lên UI Image).</summary>
    public Sprite BannerSprite { get => bannerSprite; set => bannerSprite = value; }

    /// <summary>Sprite nút Tab tải từ <see cref="BannerTabImageUrl"/> (nếu null có thể fallback sang <see cref="BannerSprite"/>).</summary>
    public Sprite BannerTabSprite { get => bannerTabSprite; set => bannerTabSprite = value; }

    /// <summary>Trả về Tab Sprite nếu có, nếu không dùng Sprite chính làm dự phòng.</summary>
    public Sprite ResolvedTabSprite => bannerTabSprite != null ? bannerTabSprite : bannerSprite;

    public GachaBannerConfig() { }

    public bool IsWithinSchedule(DateTime utcNow) =>
        GachaFirestoreParseUtil.IsWithinUtcRange(StartTime, EndTime, utcNow);

    public double GetRarityRate(string rarityKey)
    {
        if (string.IsNullOrEmpty(rarityKey) || RarityRates == null) return 0.0;
        return RarityRates.TryGetValue(rarityKey, out double rate) ? rate : 0.0;
    }

    public List<GachaPoolEntry> GetPoolByRarity(string rarityKey)
    {
        if (!string.IsNullOrEmpty(rarityKey) && Pool != null && Pool.TryGetValue(rarityKey, out var entries) && entries != null)
        {
            return entries;
        }
        return new List<GachaPoolEntry>();
    }

    public static GachaBannerConfig FromDictionary(string bannerKey, IDictionary<string, object> dict)
    {
        if (dict == null) return null;

        var cfg = new GachaBannerConfig
        {
            BannerId = GachaFirestoreParseUtil.GetString(dict, "BannerId", bannerKey ?? ""),
            Title = GachaFirestoreParseUtil.GetString(dict, "Title"),
            Subtitle = GachaFirestoreParseUtil.GetString(dict, "Subtitle"),
            Description = GachaFirestoreParseUtil.GetString(dict, "Description"),
            BannerType = GachaFirestoreParseUtil.GetString(dict, "BannerType", "standard"),
            SortOrder = GachaFirestoreParseUtil.GetInt(dict, "SortOrder", 0),
            ThemeColor = GachaFirestoreParseUtil.GetString(dict, "ThemeColor"),

            BannerImageUrl = GachaFirestoreParseUtil.GetString(dict, "BannerImageUrl"),
            BannerImageKey = GachaFirestoreParseUtil.GetString(dict, "BannerImageKey"),
            BannerTabImageUrl = GachaFirestoreParseUtil.GetString(dict, "BannerTabImageUrl"),
            BannerTabImageKey = GachaFirestoreParseUtil.GetString(dict, "BannerTabImageKey"),
            BannerArtKey = GachaFirestoreParseUtil.GetString(dict, "BannerArtKey"),

            IsActive = GachaFirestoreParseUtil.GetBool(dict, "IsActive", true),
            StartTime = GachaFirestoreParseUtil.GetString(dict, "StartTime"),
            EndTime = GachaFirestoreParseUtil.GetString(dict, "EndTime"),
            MaxTotalRolls = Math.Max(0, GachaFirestoreParseUtil.GetInt(dict, "MaxTotalRolls", 0)),
            Cost = GachaCostConfig.FromDictionary(GachaFirestoreParseUtil.GetDict(dict, "Cost")),
            Pity = GachaPityConfig.FromDictionary(GachaFirestoreParseUtil.GetDict(dict, "Pity"))
        };

        // RarityRates
        var ratesDict = GachaFirestoreParseUtil.GetDict(dict, "RarityRates");
        if (ratesDict != null)
        {
            foreach (var kvp in ratesDict)
            {
                cfg.RarityRates[kvp.Key] = GachaFirestoreParseUtil.GetDouble(ratesDict, kvp.Key, 0.0);
            }
        }

        // RateUpHeroIds
        if (dict.TryGetValue("RateUpHeroIds", out object ruObj) && ruObj is IEnumerable<object> ruList)
        {
            foreach (var item in ruList)
            {
                if (item != null)
                {
                    string id = item.ToString();
                    if (!string.IsNullOrEmpty(id)) cfg.RateUpHeroIds.Add(id);
                }
            }
        }

        // Pool
        var poolDict = GachaFirestoreParseUtil.GetDict(dict, "Pool");
        if (poolDict != null)
        {
            foreach (var kvp in poolDict)
            {
                var list = new List<GachaPoolEntry>();
                if (kvp.Value is IEnumerable<object> rawEntries)
                {
                    foreach (var rawEntry in rawEntries)
                    {
                        if (rawEntry is IDictionary<string, object> entryDict)
                        {
                            var parsed = GachaPoolEntry.FromDictionary(entryDict);
                            if (parsed != null) list.Add(parsed);
                        }
                    }
                }
                cfg.Pool[kvp.Key] = list;
            }
        }

        // DuplicateConversion
        var dupDict = GachaFirestoreParseUtil.GetDict(dict, "DuplicateConversion");
        if (dupDict != null)
        {
            foreach (var kvp in dupDict)
            {
                if (kvp.Value is IDictionary<string, object> ruleDict)
                {
                    cfg.DuplicateConversion[kvp.Key] = GachaDuplicateRule.FromDictionary(ruleDict);
                }
            }
        }

        return cfg;
    }
}

/// <summary>
/// [Model / Document] Tài liệu Mùa Banner Gacha lấy từ Master Database "(default)" (Collection: "GachaBanners").
/// </summary>
[Serializable]
[FirestoreData]
public class GachaSeasonDocument
{
    [SerializeField] private string seasonId = "";
    [SerializeField] private string seasonName = "";
    [SerializeField] private int version = 1;
    [SerializeField] private bool isActive = false;
    [SerializeField] private string startTime = "";
    [SerializeField] private string endTime = "";
    [SerializeField] private string lastUpdated = "";
    [SerializeField] private string updatedBy = "";

    [FirestoreProperty] public string SeasonId { get => seasonId; set => seasonId = value ?? ""; }
    [FirestoreProperty] public string SeasonName { get => seasonName; set => seasonName = value ?? ""; }
    [FirestoreProperty] public int Version { get => version; set => version = value; }
    [FirestoreProperty] public bool IsActive { get => isActive; set => isActive = value; }
    [FirestoreProperty] public string StartTime { get => startTime; set => startTime = value ?? ""; }
    [FirestoreProperty] public string EndTime { get => endTime; set => endTime = value ?? ""; }
    [FirestoreProperty] public string LastUpdated { get => lastUpdated; set => lastUpdated = value ?? ""; }
    [FirestoreProperty] public string UpdatedBy { get => updatedBy; set => updatedBy = value ?? ""; }

    [FirestoreProperty] public Dictionary<string, GachaBannerConfig> Banners { get; set; } = new Dictionary<string, GachaBannerConfig>(StringComparer.OrdinalIgnoreCase);

    public GachaSeasonDocument() { }

    public bool IsWithinSchedule(DateTime utcNow) =>
        GachaFirestoreParseUtil.IsWithinUtcRange(StartTime, EndTime, utcNow);

    /// <summary>
    /// Lấy danh sách các Banner đang hoạt động thuộc mùa này, sắp xếp theo SortOrder tăng dần.
    /// </summary>
    public List<GachaBannerConfig> GetSortedActiveBanners(DateTime? utcNow = null, bool checkSchedule = true)
    {
        var result = new List<GachaBannerConfig>();
        if (Banners == null) return result;

        DateTime now = utcNow ?? DateTime.UtcNow;
        foreach (var kvp in Banners)
        {
            var banner = kvp.Value;
            if (banner == null || !banner.IsActive) continue;

            if (checkSchedule && !banner.IsWithinSchedule(now))
            {
                Debug.LogWarning($"[GachaSeasonDocument] Banner '{banner.BannerId}' đang IsActive=true nhưng ngoài khung giờ ({banner.StartTime} -> {banner.EndTime}), bỏ qua.");
                continue;
            }

            result.Add(banner);
        }

        result.Sort((a, b) =>
        {
            int cmp = a.SortOrder.CompareTo(b.SortOrder);
            return cmp != 0 ? cmp : string.Compare(a.BannerId, b.BannerId, StringComparison.OrdinalIgnoreCase);
        });
        return result;
    }

    public static GachaSeasonDocument FromSnapshot(DocumentSnapshot snap)
    {
        if (snap == null || !snap.Exists) return null;
        return FromDictionary(snap.Id, snap.ToDictionary());
    }

    public static GachaSeasonDocument FromDictionary(string docId, IDictionary<string, object> dict)
    {
        if (dict == null) return null;

        var season = new GachaSeasonDocument
        {
            SeasonId = GachaFirestoreParseUtil.GetString(dict, "SeasonId", docId ?? ""),
            SeasonName = GachaFirestoreParseUtil.GetString(dict, "SeasonName"),
            Version = GachaFirestoreParseUtil.GetInt(dict, "Version", 1),
            IsActive = GachaFirestoreParseUtil.GetBool(dict, "IsActive", false),
            StartTime = GachaFirestoreParseUtil.GetString(dict, "StartTime"),
            EndTime = GachaFirestoreParseUtil.GetString(dict, "EndTime"),
            LastUpdated = GachaFirestoreParseUtil.GetString(dict, "LastUpdated"),
            UpdatedBy = GachaFirestoreParseUtil.GetString(dict, "UpdatedBy")
        };

        var bannersDict = GachaFirestoreParseUtil.GetDict(dict, "Banners");
        if (bannersDict != null)
        {
            foreach (var kvp in bannersDict)
            {
                if (kvp.Value is IDictionary<string, object> bannerMap)
                {
                    var banner = GachaBannerConfig.FromDictionary(kvp.Key, bannerMap);
                    if (banner != null && !string.IsNullOrEmpty(banner.BannerId))
                    {
                        season.Banners[banner.BannerId] = banner;
                    }
                }
            }
        }

        return season;
    }
}

/// <summary>
/// [Model] Trạng thái Pity của một nhóm Banner (VD: "limited_hero", "standard_hero") lưu tại UserData/GachaState.
/// </summary>
[Serializable]
public class GachaPityGroupState
{
    public int SsrPityCounter { get; set; }
    public int SrPityCounter { get; set; }
    public bool GuaranteedRateUp { get; set; }
    public int TotalRolls { get; set; }
    public string LastRollAt { get; set; } = "";

    public static GachaPityGroupState FromDictionary(IDictionary<string, object> dict)
    {
        var state = new GachaPityGroupState();
        if (dict == null) return state;

        state.SsrPityCounter = Math.Max(0, GetIntMulti(dict, "SsrPityCounter", "ssrPityCounter"));
        state.SrPityCounter = Math.Max(0, GetIntMulti(dict, "SrPityCounter", "srPityCounter"));
        state.GuaranteedRateUp = GetBoolMulti(dict, "GuaranteedRateUp", "guaranteedRateUp");
        state.TotalRolls = Math.Max(0, GetIntMulti(dict, "TotalRolls", "totalRolls"));
        state.LastRollAt = GetStringMulti(dict, "LastRollAt", "lastRollAt");
        return state;
    }

    private static int GetIntMulti(IDictionary<string, object> dict, string keyA, string keyB) =>
        dict.ContainsKey(keyA) ? GachaFirestoreParseUtil.GetInt(dict, keyA, 0) : GachaFirestoreParseUtil.GetInt(dict, keyB, 0);

    private static bool GetBoolMulti(IDictionary<string, object> dict, string keyA, string keyB) =>
        dict.ContainsKey(keyA) ? GachaFirestoreParseUtil.GetBool(dict, keyA, false) : GachaFirestoreParseUtil.GetBool(dict, keyB, false);

    private static string GetStringMulti(IDictionary<string, object> dict, string keyA, string keyB) =>
        dict.ContainsKey(keyA) ? GachaFirestoreParseUtil.GetString(dict, keyA) : GachaFirestoreParseUtil.GetString(dict, keyB);
}

/// <summary>
/// [Model / Document] Tài liệu trạng thái Pity & lượt quay của người chơi tại Shard Server (Users/{userId}/UserData/GachaState).
/// </summary>
[Serializable]
public class PlayerGachaStateDocument
{
    public Dictionary<string, GachaPityGroupState> PityByGroup { get; set; } =
        new Dictionary<string, GachaPityGroupState>(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, int> TotalRollsByBanner { get; set; } =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    public string LastUpdated { get; set; } = "";

    public GachaPityGroupState GetPityGroupState(string pityGroup)
    {
        if (string.IsNullOrEmpty(pityGroup) || PityByGroup == null) return new GachaPityGroupState();
        return PityByGroup.TryGetValue(pityGroup, out var state) && state != null
            ? state
            : new GachaPityGroupState();
    }

    public int GetBannerTotalRolls(string bannerId)
    {
        if (string.IsNullOrEmpty(bannerId) || TotalRollsByBanner == null) return 0;
        return TotalRollsByBanner.TryGetValue(bannerId, out int count) ? count : 0;
    }

    public void ApplyRollOutcome(
        string pityGroup,
        string bannerId,
        GachaPityGroupState nextGroupState,
        int nextBannerTotalRolls,
        string timestamp)
    {
        if (!string.IsNullOrEmpty(pityGroup) && nextGroupState != null)
        {
            if (PityByGroup == null)
            {
                PityByGroup = new Dictionary<string, GachaPityGroupState>(StringComparer.OrdinalIgnoreCase);
            }
            PityByGroup[pityGroup] = nextGroupState;
        }

        if (!string.IsNullOrEmpty(bannerId))
        {
            if (TotalRollsByBanner == null)
            {
                TotalRollsByBanner = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            }
            TotalRollsByBanner[bannerId] = Math.Max(0, nextBannerTotalRolls);
        }

        if (!string.IsNullOrEmpty(timestamp))
        {
            LastUpdated = timestamp;
        }
    }

    public static PlayerGachaStateDocument FromSnapshot(DocumentSnapshot snap)
    {
        if (snap == null || !snap.Exists) return new PlayerGachaStateDocument();
        return FromDictionary(snap.ToDictionary());
    }

    public static PlayerGachaStateDocument FromDictionary(IDictionary<string, object> dict)
    {
        var doc = new PlayerGachaStateDocument();
        if (dict == null) return doc;

        doc.LastUpdated = GachaFirestoreParseUtil.GetString(dict, "LastUpdated");

        var pityMap = GachaFirestoreParseUtil.GetDict(dict, "PityByGroup");
        if (pityMap != null)
        {
            foreach (var kvp in pityMap)
            {
                if (kvp.Value is IDictionary<string, object> subDict)
                {
                    doc.PityByGroup[kvp.Key] = GachaPityGroupState.FromDictionary(subDict);
                }
            }
        }

        var bannerTotalsMap = GachaFirestoreParseUtil.GetDict(dict, "TotalRollsByBanner");
        if (bannerTotalsMap != null)
        {
            foreach (var kvp in bannerTotalsMap)
            {
                doc.TotalRollsByBanner[kvp.Key] = Math.Max(0, GachaFirestoreParseUtil.GetInt(bannerTotalsMap, kvp.Key, 0));
            }
        }

        return doc;
    }
}

/// <summary>
/// [Model] Thông tin một lần nổ Tướng hoặc Mảnh Tướng trong lượt quay Gacha nhận từ Cloud Function.
/// </summary>
[Serializable]
public class GachaPullResultItem
{
    public string RewardType { get; set; } = "hero";
    public bool IsShardDrop { get; set; }
    public string HeroId { get; set; } = "";
    public string RarityKey { get; set; } = "R";
    public HeroRarity Rarity { get; set; } = HeroRarity.R;
    public bool IsRateUp { get; set; }
    public bool IsNewHero { get; set; }
    public string ConvertedShardItemId { get; set; } = "";
    public int ConvertedShardAmount { get; set; }
    public string ConvertedBonusItemId { get; set; } = "";
    public int ConvertedBonusQty { get; set; }
    public int PityCountAtRoll { get; set; }
    public HeroDisplayData HeroDisplay { get; set; }

    public static GachaPullResultItem FromDictionary(IDictionary<string, object> dict)
    {
        if (dict == null) return null;

        string rarityKey = GachaFirestoreParseUtil.GetString(dict, "Rarity", "R").ToUpperInvariant();
        string rewardType = GachaFirestoreParseUtil.GetString(dict, "RewardType", "hero");
        bool isShardDrop = GachaFirestoreParseUtil.GetBool(dict, "IsShardDrop", false)
                        || string.Equals(rewardType, "shard", StringComparison.OrdinalIgnoreCase);

        return new GachaPullResultItem
        {
            RewardType = isShardDrop ? "shard" : "hero",
            IsShardDrop = isShardDrop,
            HeroId = GachaFirestoreParseUtil.GetString(dict, "HeroId"),
            RarityKey = rarityKey,
            Rarity = ParseRarity(rarityKey),
            IsRateUp = GachaFirestoreParseUtil.GetBool(dict, "IsRateUp", false),
            IsNewHero = GachaFirestoreParseUtil.GetBool(dict, "IsNewHero", false),
            ConvertedShardItemId = GachaFirestoreParseUtil.GetString(dict, "ConvertedShardItemId"),
            ConvertedShardAmount = Math.Max(0, GachaFirestoreParseUtil.GetInt(dict, "ConvertedShardAmount", 0)),
            ConvertedBonusItemId = GachaFirestoreParseUtil.GetString(dict, "ConvertedBonusItemId"),
            ConvertedBonusQty = Math.Max(0, GachaFirestoreParseUtil.GetInt(dict, "ConvertedBonusQty", 0)),
            PityCountAtRoll = Math.Max(0, GachaFirestoreParseUtil.GetInt(dict, "PityCountAtRoll", 0))
        };
    }

    private static HeroRarity ParseRarity(string key)
    {
        switch (key)
        {
            case "UR": return HeroRarity.UR;
            case "SSR": return HeroRarity.SSR;
            case "SR": return HeroRarity.SR;
            default: return HeroRarity.R;
        }
    }
}

/// <summary>
/// [Model] Kết quả toàn bộ một lần bấm Quay Gacha (x1 / x10) trả về từ Server.
/// </summary>
[Serializable]
public class GachaRollOutcome
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public string ServerId { get; set; } = "";
    public string SeasonId { get; set; } = "";
    public string BannerId { get; set; } = "";
    public string BannerTitle { get; set; } = "";
    public string SharedPityGroup { get; set; } = "";
    public int RollCount { get; set; }
    public string CostType { get; set; } = "";
    public string CostItemId { get; set; } = "";
    public int CostAmount { get; set; }
    public List<GachaPullResultItem> Results { get; set; } = new List<GachaPullResultItem>();
    public GachaPityGroupState UpdatedPityState { get; set; } = new GachaPityGroupState();
    public int BannerTotalRolls { get; set; }
    public int UpdatedGems { get; set; }
    public Dictionary<string, int> UpdatedInventory { get; set; }
    public Dictionary<string, UserHeroData> NewHeroes { get; set; } = new Dictionary<string, UserHeroData>(StringComparer.OrdinalIgnoreCase);
    public string HistoryId { get; set; } = "";
    public string CreatedAt { get; set; } = "";

    public static GachaRollOutcome FromCallableResponse(IDictionary<string, object> dict)
    {
        if (dict == null) return null;

        string createdAt = GachaFirestoreParseUtil.GetString(dict, "createdAt");
        var gachaStateDict = GachaFirestoreParseUtil.GetDict(dict, "gachaState");
        GachaPityGroupState pityState = GachaPityGroupState.FromDictionary(gachaStateDict);
        if (string.IsNullOrEmpty(pityState.LastRollAt))
        {
            pityState.LastRollAt = createdAt;
        }

        var walletDict = GachaFirestoreParseUtil.GetDict(dict, "updatedWallet");
        int parsedGems = GachaFirestoreParseUtil.GetInt(walletDict, "Gems", -1);

        var outcome = new GachaRollOutcome
        {
            Success = GachaFirestoreParseUtil.GetBool(dict, "success", true),
            Message = GachaFirestoreParseUtil.GetString(dict, "message"),
            ServerId = GachaFirestoreParseUtil.GetString(dict, "serverId"),
            SeasonId = GachaFirestoreParseUtil.GetString(dict, "seasonId"),
            BannerId = GachaFirestoreParseUtil.GetString(dict, "bannerId"),
            BannerTitle = GachaFirestoreParseUtil.GetString(dict, "bannerTitle"),
            SharedPityGroup = GachaFirestoreParseUtil.GetString(dict, "sharedPityGroup"),
            RollCount = Math.Max(0, GachaFirestoreParseUtil.GetInt(dict, "rollCount", 0)),
            CostType = GachaFirestoreParseUtil.GetString(dict, "costType"),
            CostItemId = GachaFirestoreParseUtil.GetString(dict, "costItemId"),
            CostAmount = Math.Max(0, GachaFirestoreParseUtil.GetInt(dict, "costAmount", 0)),
            UpdatedPityState = pityState,
            BannerTotalRolls = Math.Max(0, GachaFirestoreParseUtil.GetInt(gachaStateDict, "bannerTotalRolls", 0)),
            UpdatedGems = parsedGems,
            HistoryId = GachaFirestoreParseUtil.GetString(dict, "historyId"),
            CreatedAt = createdAt
        };

        if (dict.TryGetValue("results", out object resultsObj) && resultsObj is IEnumerable<object> rawList)
        {
            foreach (object entry in rawList)
            {
                if (entry is IDictionary<string, object> itemDict)
                {
                    GachaPullResultItem parsed = GachaPullResultItem.FromDictionary(itemDict);
                    if (parsed != null) outcome.Results.Add(parsed);
                }
            }
        }

        var invDict = GachaFirestoreParseUtil.GetDict(dict, "updatedInventory");
        if (invDict != null)
        {
            outcome.UpdatedInventory = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in invDict)
            {
                int qty = Math.Max(0, GachaFirestoreParseUtil.GetInt(invDict, kvp.Key, 0));
                if (qty > 0) outcome.UpdatedInventory[kvp.Key] = qty;
            }
        }

        var newHeroesDict = GachaFirestoreParseUtil.GetDict(dict, "newHeroes");
        if (newHeroesDict != null)
        {
            foreach (var kvp in newHeroesDict)
            {
                if (kvp.Value is IDictionary<string, object> heroMap)
                {
                    outcome.NewHeroes[kvp.Key] = UserHeroData.FromDictionary(kvp.Key, heroMap);
                }
            }
        }

        return outcome;
    }
}

