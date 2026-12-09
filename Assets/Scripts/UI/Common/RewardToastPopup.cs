using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [UI / Global Popup] Popup thông báo nhỏ (icon, tên sản phẩm / tướng, số lượng nhận) hiển thị dạng stack.
/// Hỗ trợ nhận 1 hoặc nhiều phần thưởng cùng lúc, xếp chồng theo chiều dọc rồi mờ dần &amp; thu gọn mượt mà.
/// Có thể gọi tĩnh từ mọi Scene (<see cref="ShowItem"/>, <see cref="ShowHero"/>, <see cref="ShowCurrency"/>, <see cref="ShowBatch"/>, <see cref="ShowRewardsBundle"/>).
/// </summary>
public class RewardToastPopup : MonoBehaviour
{
    private const int DefaultMaxVisible = 6;
    private const float DefaultHoldSeconds = 2.6f;
    private const float BatchStaggerSeconds = 0.055f;

    private static RewardToastPopup instance;

    private RectTransform stackContainer;
    private readonly Queue<RewardToastItemView> pool = new Queue<RewardToastItemView>();
    private readonly List<RewardToastItemView> activeCards = new List<RewardToastItemView>();
    private readonly HashSet<RewardToastItemView> fastFadingCards = new HashSet<RewardToastItemView>();
    private TMP_FontAsset cachedFont;

    /// <summary>
    /// Đảm bảo Singleton đã được khởi tạo cùng Canvas overlay độc lập.
    /// </summary>
    public static RewardToastPopup EnsureInstance()
    {
        if (!Application.isPlaying) return null;
        if (instance != null) return instance;

        instance = FindFirstObjectByType<RewardToastPopup>();
        if (instance != null)
        {
            instance.EnsureCanvasAndContainer();
            return instance;
        }

        var rootGo = new GameObject("RewardToastPopupCanvas");
        DontDestroyOnLoad(rootGo);
        instance = rootGo.AddComponent<RewardToastPopup>();
        instance.EnsureCanvasAndContainer();
        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        EnsureCanvasAndContainer();
    }

    private void EnsureCanvasAndContainer()
    {
        if (stackContainer != null) return;

        var canvas = GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;

        var scaler = GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(2960f, 1440f);
        scaler.matchWidthOrHeight = 0.5f;

        var stackGo = new GameObject("StackContainer", typeof(RectTransform));
        stackGo.transform.SetParent(transform, false);
        stackContainer = stackGo.GetComponent<RectTransform>();
        stackContainer.anchorMin = new Vector2(0.5f, 1f);
        stackContainer.anchorMax = new Vector2(0.5f, 1f);
        stackContainer.pivot = new Vector2(0.5f, 1f);
        stackContainer.anchoredPosition = new Vector2(0f, -140f);
        stackContainer.sizeDelta = new Vector2(700f, 0f);

        var vlg = stackGo.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.spacing = 14f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;

        var fitter = stackGo.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    // ── Public Static API ────────────────────────────────────────────────────

    /// <summary>Hiển thị 1 thông báo phần thưởng.</summary>
    public static void Show(RewardToastEntry entry, float holdDuration = -1f)
    {
        if (entry == null) return;
        var mgr = EnsureInstance();
        if (mgr == null) return;
        mgr.EnqueueInternal(entry, 0f, holdDuration);
    }

    /// <summary>Hiển thị cùng lúc nhiều phần thưởng xếp chồng theo dạng stack.</summary>
    public static void ShowBatch(IList<RewardToastEntry> entries, float holdDuration = -1f)
    {
        if (entries == null || entries.Count == 0) return;
        var mgr = EnsureInstance();
        if (mgr == null) return;

        int spawnedIndex = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry == null) continue;
            float delay = Mathf.Min(spawnedIndex * BatchStaggerSeconds, 0.45f);
            mgr.EnqueueInternal(entry, delay, holdDuration);
            spawnedIndex++;
        }
    }

    /// <summary>Thông báo nhận vật phẩm (tự tra Icon, Tên, Màu độ hiếm từ ItemDatabaseSO).</summary>
    public static void ShowItem(string itemId, long quantity, string fallbackName = null, Sprite fallbackIcon = null)
    {
        if (quantity <= 0) return;
        Show(BuildItemEntry(itemId, quantity, fallbackName, fallbackIcon));
    }

    /// <summary>Thông báo nhận Tướng theo HeroId (tự tra Avatar/Tên/Độ hiếm từ HeroStats).</summary>
    public static void ShowHero(string heroId, int count = 1, bool isNew = true, string fallbackName = null)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return;
        HeroStats stats = PlayerDataManager.Instance != null
            ? PlayerDataManager.Instance.ResolveHeroStats(heroId.Trim())
            : null;

        if (stats != null)
        {
            ShowHero(stats, count, isNew);
            return;
        }

        string displayTitle = !string.IsNullOrWhiteSpace(fallbackName) ? fallbackName.Trim() : heroId.Trim();
        Show(new RewardToastEntry
        {
            Kind = RewardToastKind.Hero,
            Icon = null,
            Title = displayTitle,
            Subtitle = isNew ? "TƯỚNG MỚI" : "NHẬN TƯỚNG",
            Quantity = Math.Max(1, count),
            AccentColor = new Color(1f, 0.78f, 0.25f, 1f)
        });
    }

    /// <summary>Thông báo nhận Tướng từ ScriptableObject <see cref="HeroStats"/>.</summary>
    public static void ShowHero(HeroStats heroStats, int count = 1, bool isNew = true)
    {
        if (heroStats == null) return;

        Sprite icon = heroStats.AvatarImage != null ? heroStats.AvatarImage : heroStats.FullBodyImage;
        string rarityLabel = heroStats.Rarity.ToString().ToUpperInvariant();
        string heroName = !string.IsNullOrWhiteSpace(heroStats.HeroName) ? heroStats.HeroName : heroStats.HeroId;

        Show(new RewardToastEntry
        {
            Kind = RewardToastKind.Hero,
            Icon = icon,
            Title = heroName,
            Subtitle = isNew ? $"TƯỚNG MỚI • {rarityLabel}" : $"NHẬN TƯỚNG • {rarityLabel}",
            Quantity = Math.Max(1, count),
            AccentColor = GetHeroRarityColor(heroStats.Rarity)
        });
    }

    /// <summary>Thông báo nhận Tiền tệ ("GOLD", "GEMS", "ENERGY").</summary>
    public static void ShowCurrency(string currencyType, long amount)
    {
        if (amount <= 0) return;
        Show(BuildCurrencyEntry(currencyType, amount));
    }

    /// <summary>Thông báo nhận 1 món Trang bị.</summary>
    public static void ShowEquipment(EquipmentDisplayData equip)
    {
        if (equip == null) return;
        Show(BuildEquipmentEntry(equip));
    }

    /// <summary>Thông báo nhận 1 món Trang bị từ <see cref="UserEquipmentData"/>.</summary>
    public static void ShowEquipment(UserEquipmentData equip)
    {
        if (equip == null) return;
        var disp = EquipmentService.Instance != null ? EquipmentService.Instance.BuildDisplayData(equip) : null;
        if (disp != null) Show(BuildEquipmentEntry(disp));
    }

    /// <summary>Thông báo gộp toàn bộ phần thưởng (Vàng, Ngọc, Thể lực, Vật phẩm) dưới dạng stack.</summary>
    public static void ShowRewardsBundle(SystemMailRewardsData rewards, IList<UserEquipmentData> equipments = null)
    {
        var entries = new List<RewardToastEntry>();
        if (rewards != null)
        {
            if (rewards.Gold > 0) entries.Add(BuildCurrencyEntry("GOLD", rewards.Gold));
            if (rewards.Gems > 0) entries.Add(BuildCurrencyEntry("GEMS", rewards.Gems));
            if (rewards.Energy > 0) entries.Add(BuildCurrencyEntry("ENERGY", rewards.Energy));

            if (rewards.Items != null)
            {
                for (int i = 0; i < rewards.Items.Count; i++)
                {
                    var item = rewards.Items[i];
                    if (item == null || item.Quantity <= 0) continue;
                    entries.Add(BuildItemEntry(item.ItemId, item.Quantity, item.ItemName, null));
                }
            }
        }

        if (equipments != null && EquipmentService.Instance != null)
        {
            for (int i = 0; i < equipments.Count; i++)
            {
                var eq = equipments[i];
                if (eq == null) continue;
                var disp = EquipmentService.Instance.BuildDisplayData(eq);
                if (disp != null) entries.Add(BuildEquipmentEntry(disp));
            }
        }

        if (entries.Count > 0)
        {
            ShowBatch(entries);
        }
    }

    // ── Builders & Internal Pooling ──────────────────────────────────────────

    private static RewardToastEntry BuildItemEntry(string itemId, long quantity, string fallbackName, Sprite fallbackIcon)
    {
        ItemConfigSO cfg = !string.IsNullOrWhiteSpace(itemId) && ItemDatabaseSO.Instance != null
            ? ItemDatabaseSO.Instance.GetItem(itemId.Trim())
            : null;

        string title = cfg != null && !string.IsNullOrWhiteSpace(cfg.ItemName)
            ? cfg.ItemName
            : (!string.IsNullOrWhiteSpace(fallbackName) ? fallbackName.Trim() : (itemId ?? "Vật phẩm"));

        Sprite icon = cfg != null && cfg.Icon != null ? cfg.Icon : fallbackIcon;
        Color accent = cfg != null ? GetItemRarityColor(cfg.Rarity) : new Color(0.55f, 0.78f, 1f, 1f);

        return new RewardToastEntry
        {
            Kind = RewardToastKind.Item,
            Icon = icon,
            Title = title,
            Subtitle = cfg != null && cfg.Type == ItemType.Shard ? "Mảnh Tướng" : string.Empty,
            Quantity = Math.Max(1L, quantity),
            AccentColor = accent
        };
    }

    private static RewardToastEntry BuildCurrencyEntry(string currencyType, long amount)
    {
        string key = (currencyType ?? string.Empty).Trim().ToUpperInvariant();
        string title;
        Color accent;

        switch (key)
        {
            case "GOLD":
                title = "Vàng";
                accent = new Color(1f, 0.82f, 0.28f, 1f);
                break;
            case "GEMS":
                title = "Ngọc";
                accent = new Color(0.45f, 0.85f, 1f, 1f);
                break;
            case "ENERGY":
                title = "Thể lực";
                accent = new Color(0.45f, 0.96f, 0.58f, 1f);
                break;
            default:
                title = string.IsNullOrEmpty(key) ? "Tiền tệ" : key;
                accent = new Color(1f, 0.82f, 0.28f, 1f);
                break;
        }

        Sprite icon = MailService.Instance != null
            ? MailService.Instance.ResolveCurrencySprite(key)
            : null;

        return new RewardToastEntry
        {
            Kind = RewardToastKind.Currency,
            Icon = icon,
            Title = title,
            Subtitle = string.Empty,
            Quantity = Math.Max(1L, amount),
            AccentColor = accent
        };
    }

    private static RewardToastEntry BuildEquipmentEntry(EquipmentDisplayData equip)
    {
        return new RewardToastEntry
        {
            Kind = RewardToastKind.Equipment,
            Icon = equip.Icon,
            Title = equip.Name,
            Subtitle = $"Trang bị • {equip.RarityName}",
            Quantity = 1L,
            AccentColor = equip.RarityColor
        };
    }

    private void EnqueueInternal(RewardToastEntry entry, float enterDelay, float holdDuration)
    {
        EnsureCanvasAndContainer();

        // Giới hạn tối đa số thẻ cùng lúc trên màn hình; thẻ cũ nhất ngoài hạn mức sẽ mờ nhanh
        int nonFastCount = activeCards.Count - fastFadingCards.Count;
        if (nonFastCount >= DefaultMaxVisible)
        {
            int toFade = nonFastCount - DefaultMaxVisible + 1;
            for (int i = 0; i < activeCards.Count && toFade > 0; i++)
            {
                var card = activeCards[i];
                if (card != null && !fastFadingCards.Contains(card))
                {
                    fastFadingCards.Add(card);
                    card.ForceFastFadeOut();
                    toFade--;
                }
            }
        }

        RewardToastItemView view = pool.Count > 0 ? pool.Dequeue() : CreateNewCardView();
        view.transform.SetParent(stackContainer, false);
        view.transform.SetAsLastSibling();

        activeCards.Add(view);
        float hold = holdDuration > 0f ? holdDuration : DefaultHoldSeconds;
        view.Play(entry, ResolveUiFont(), enterDelay, hold, HandleCardFinished);
    }

    private RewardToastItemView CreateNewCardView()
    {
        var go = new GameObject("RewardToastItem", typeof(RectTransform));
        go.transform.SetParent(stackContainer, false);
        var view = go.AddComponent<RewardToastItemView>();
        view.EnsureBuilt();
        return view;
    }

    private void HandleCardFinished(RewardToastItemView view)
    {
        if (view == null) return;
        activeCards.Remove(view);
        fastFadingCards.Remove(view);
        view.gameObject.SetActive(false);
        pool.Enqueue(view);
    }

    private TMP_FontAsset ResolveUiFont()
    {
        if (cachedFont != null) return cachedFont;

        var loadedFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
        if (loadedFonts != null)
        {
            for (int i = 0; i < loadedFonts.Length; i++)
            {
                var f = loadedFonts[i];
                if (f != null && f.name.IndexOf("DelaGothicOne", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    cachedFont = f;
                    return cachedFont;
                }
            }
        }

        var sceneTmp = FindFirstObjectByType<TextMeshProUGUI>();
        if (sceneTmp != null && sceneTmp.font != null)
        {
            cachedFont = sceneTmp.font;
            return cachedFont;
        }

        cachedFont = TMP_Settings.defaultFontAsset;
        return cachedFont;
    }

    private static Color GetItemRarityColor(ItemRarity rarity)
    {
        switch (rarity)
        {
            case ItemRarity.Rare: return new Color(0.28f, 0.68f, 1f, 1f);
            case ItemRarity.Epic: return new Color(0.76f, 0.36f, 1f, 1f);
            case ItemRarity.Legendary: return new Color(1f, 0.78f, 0.22f, 1f);
            case ItemRarity.Mythic: return new Color(1f, 0.32f, 0.32f, 1f);
            default: return new Color(0.75f, 0.80f, 0.88f, 1f);
        }
    }

    private static Color GetHeroRarityColor(HeroRarity rarity)
    {
        switch (rarity)
        {
            case HeroRarity.R: return new Color(0.28f, 0.68f, 1f, 1f);
            case HeroRarity.SR: return new Color(0.76f, 0.36f, 1f, 1f);
            case HeroRarity.SSR: return new Color(1f, 0.78f, 0.22f, 1f);
            case HeroRarity.UR: return new Color(1f, 0.32f, 0.32f, 1f);
            default: return new Color(1f, 0.78f, 0.22f, 1f);
        }
    }

    [ContextMenu("Test Stack Rewards")]
    private void ContextTestStackRewards()
    {
        if (!Application.isPlaying) return;
        ShowBatch(new List<RewardToastEntry>
        {
            BuildCurrencyEntry("GOLD", 5000),
            BuildCurrencyEntry("GEMS", 300),
            BuildItemEntry("item_01", 10, "Thẻ EXP Nhỏ", null),
            BuildItemEntry("shard_hero_mika", 15, "Mika Mảnh", null),
            new RewardToastEntry
            {
                Kind = RewardToastKind.Hero,
                Title = "Mika",
                Subtitle = "TƯỚNG MỚI • SSR",
                Quantity = 1,
                AccentColor = GetHeroRarityColor(HeroRarity.SSR)
            }
        });
    }

    [ContextMenu("Test Hero Reward")]
    private void ContextTestHeroReward()
    {
        if (!Application.isPlaying) return;
        ShowHero("hero_mika", 1, isNew: true, fallbackName: "Mika");
    }
}
