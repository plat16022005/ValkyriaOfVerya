using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Hiển thị một thẻ Tướng nhận được từ quay Gacha dựa trên Prefab <c>HeroReward</c>.
/// Thuần túy nhận dữ liệu kết quả quay đã chuẩn hóa để gán Avatar, màu viền theo Phẩm chất và tên Tướng.
/// </summary>
public class GachaHeroRewardCardView : MonoBehaviour
{
    private static readonly Color FallbackColorR = new Color(0.35f, 0.78f, 1f, 1f);
    private static readonly Color FallbackColorSR = new Color(0.82f, 0.45f, 1f, 1f);
    private static readonly Color FallbackColorSSR = new Color(1f, 0.85f, 0.25f, 1f);
    private static readonly Color FallbackColorUR = new Color(1f, 0.35f, 0.55f, 1f);

    [Header("── Tham Chiếu UI Thẻ HeroReward ─────────────────")]
    [SerializeField] private Image avatarImage;
    [SerializeField] private Image borderImage;
    [SerializeField] private TextMeshProUGUI heroNameText;

    public GachaPullResultItem PullData { get; private set; }
    public HeroDisplayData HeroDisplay { get; private set; }

    private float cachedMaxFontSize = -1f;

    private void Awake()
    {
        AutoFindReferences();
    }

    public void AutoFindReferences()
    {
        Transform maskTr = transform.Find("Mask");
        if (avatarImage == null)
        {
            Transform avatarTr = (maskTr != null ? (maskTr.Find("HeroAvatar") ?? maskTr.Find("Avatar")) : null)
                              ?? transform.Find("HeroAvatar")
                              ?? FindDeepChild(transform, "HeroAvatar");
            if (avatarTr != null) avatarImage = avatarTr.GetComponent<Image>();
        }

        if (borderImage == null)
        {
            Transform borderTr = transform.Find("Image") ?? transform.Find("Border");
            if (borderTr != null)
            {
                borderImage = borderTr.GetComponent<Image>();
            }
            else
            {
                for (int i = 0; i < transform.childCount; i++)
                {
                    Transform child = transform.GetChild(i);
                    if (child == null || child == maskTr) continue;
                    if (child.TryGetComponent(out Image candidate))
                    {
                        borderImage = candidate;
                        break;
                    }
                }
            }
        }

        if (heroNameText == null)
        {
            Transform nameTr = transform.Find("Text (TMP)");
            heroNameText = nameTr != null
                ? nameTr.GetComponent<TextMeshProUGUI>()
                : GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (borderImage != null) borderImage.raycastTarget = false;
        if (heroNameText != null) heroNameText.raycastTarget = false;
    }

    public void Bind(GachaPullResultItem pullItem, GachaUiSpriteConfig spriteConfig)
    {
        PullData = pullItem;
        HeroDisplayData display = pullItem != null ? pullItem.HeroDisplay : null;
        HeroRarity rarity = pullItem != null
            ? pullItem.Rarity
            : (display != null ? display.Rarity : HeroRarity.R);

        string fallbackHeroId = pullItem != null ? pullItem.HeroId : null;
        ApplyVisuals(display, rarity, fallbackHeroId, spriteConfig);
    }

    public void Bind(HeroDisplayData hero, GachaUiSpriteConfig spriteConfig)
    {
        PullData = null;
        HeroRarity rarity = hero != null ? hero.Rarity : HeroRarity.R;
        ApplyVisuals(hero, rarity, hero != null ? hero.HeroId : null, spriteConfig);
    }

    private void ApplyVisuals(
        HeroDisplayData display,
        HeroRarity rarity,
        string fallbackHeroId,
        GachaUiSpriteConfig spriteConfig)
    {
        AutoFindReferences();
        HeroDisplay = display;

        bool isShardDrop = PullData != null && PullData.IsShardDrop;
        int shardQty = PullData != null ? PullData.ConvertedShardAmount : 0;
        ItemConfigSO shardConfig = null;
        if (isShardDrop)
        {
            string targetHeroId = display != null && !string.IsNullOrEmpty(display.HeroId)
                ? display.HeroId
                : fallbackHeroId;
            shardConfig = HeroStarConfig.FindShardConfigForHero(targetHeroId);
            if (shardConfig == null && PullData != null && !string.IsNullOrEmpty(PullData.ConvertedShardItemId) && ItemDatabaseSO.Instance != null)
            {
                shardConfig = ItemDatabaseSO.Instance.GetItem(PullData.ConvertedShardItemId);
            }
        }

        if (avatarImage != null)
        {
            Sprite portrait = null;
            if (isShardDrop && shardConfig != null && shardConfig.Icon != null)
            {
                portrait = shardConfig.Icon;
            }
            else if (display != null)
            {
                portrait = display.Avatar != null ? display.Avatar : display.FullBodyImage;
            }

            avatarImage.sprite = portrait;
            avatarImage.color = Color.white;
            avatarImage.enabled = portrait != null;
        }

        if (borderImage != null)
        {
            borderImage.color = spriteConfig != null
                ? spriteConfig.GetRarityBorderColor(rarity)
                : GetFallbackRarityBorderColor(rarity);
            borderImage.enabled = true;
        }

        if (heroNameText != null)
        {
            if (!heroNameText.gameObject.activeSelf) heroNameText.gameObject.SetActive(true);
            heroNameText.enabled = true;

            RectTransform nameRt = heroNameText.rectTransform;
            if (nameRt != null && Mathf.Approximately(nameRt.anchorMin.y, nameRt.anchorMax.y) && nameRt.sizeDelta.y < 38f)
            {
                nameRt.sizeDelta = new Vector2(Mathf.Max(nameRt.sizeDelta.x, 220f), 38f);
            }

            string baseHeroName = display != null && !string.IsNullOrWhiteSpace(display.HeroName)
                ? display.HeroName
                : FormatFallbackHeroName(fallbackHeroId);

            string displayName;
            if (isShardDrop)
            {
                string shardName = (shardConfig != null && !string.IsNullOrWhiteSpace(shardConfig.ItemName))
                    ? shardConfig.ItemName.Trim()
                    : $"Mảnh {baseHeroName}";
                displayName = shardQty > 1 ? $"{shardName} x{shardQty}" : shardName;
            }
            else
            {
                displayName = baseHeroName;
            }

            spriteConfig?.EnsureFontSupportsText(heroNameText, displayName);
            if (cachedMaxFontSize <= 0f)
            {
                cachedMaxFontSize = heroNameText.enableAutoSizing && heroNameText.fontSizeMax > 0f
                    ? heroNameText.fontSizeMax
                    : (heroNameText.fontSize > 0f ? heroNameText.fontSize : 28f);
            }
            heroNameText.textWrappingMode = TextWrappingModes.NoWrap;
            heroNameText.enableAutoSizing = true;
            heroNameText.fontSizeMin = 16f;
            heroNameText.fontSizeMax = cachedMaxFontSize;
            heroNameText.overflowMode = TextOverflowModes.Ellipsis;
            heroNameText.text = displayName;
        }
    }

    private static Color GetFallbackRarityBorderColor(HeroRarity rarity)
    {
        switch (rarity)
        {
            case HeroRarity.UR: return FallbackColorUR;
            case HeroRarity.SSR: return FallbackColorSSR;
            case HeroRarity.SR: return FallbackColorSR;
            default: return FallbackColorR;
        }
    }

    private static string FormatFallbackHeroName(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return "Valkyrie";

        string clean = heroId.Trim();
        if (clean.StartsWith("hero_", StringComparison.OrdinalIgnoreCase))
        {
            clean = clean.Substring(5);
        }

        if (string.IsNullOrEmpty(clean)) return "Valkyrie";
        return char.ToUpper(clean[0]) + clean.Substring(1);
    }

    private static Transform FindDeepChild(Transform parent, string exactName)
    {
        if (parent == null || string.IsNullOrEmpty(exactName)) return null;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name.Equals(exactName, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }

            Transform nested = FindDeepChild(child, exactName);
            if (nested != null) return nested;
        }
        return null;
    }
}
