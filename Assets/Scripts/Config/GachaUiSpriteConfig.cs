using System;
using UnityEngine;
using TMPro;

/// <summary>
/// [Config / ScriptableObject] Kho Sprite chuẩn cho giao diện GachaScene (khung Tab Banner, Badge loại Banner,
/// biểu tượng Vai trò và biểu tượng Phẩm chất R/SR/SSR/UR) để hoạt động đồng nhất cả trong Editor và bản Release.
/// </summary>
[CreateAssetMenu(fileName = "GachaUiSpriteConfig", menuName = "Valkyria/Config/Gacha UI Sprite Config")]
public class GachaUiSpriteConfig : ScriptableObject
{
    private const string RESOURCE_PATH = "Configs/GachaUiSpriteConfig";
    private static GachaUiSpriteConfig cachedInstance;

    [Header("── Font Hỗ Trợ Tiếng Việt (Fallback) ────────────")]
    [SerializeField] private TMP_FontAsset vietnameseFontAsset;

    [Header("── Khung & Nền Tab Banner (Neon) ───────────────")]
    [SerializeField] private Sprite bannerFillLimited;
    [SerializeField] private Sprite bannerFrameLimited;
    [SerializeField] private Sprite bannerFillNovice;
    [SerializeField] private Sprite bannerFrameNovice;
    [SerializeField] private Sprite bannerFillStandard;
    [SerializeField] private Sprite bannerFrameStandard;

    [Header("── Biểu Tượng Chức Nghiệp (Role Sprites) ───────")]
    [SerializeField] private Sprite roleSpriteWarrior;
    [SerializeField] private Sprite roleSpriteTank;
    [SerializeField] private Sprite roleSpriteAssassin;
    [SerializeField] private Sprite roleSpriteMage;
    [SerializeField] private Sprite roleSpriteArcher;
    [SerializeField] private Sprite roleSpriteSupport;
    [SerializeField] private Sprite roleSpriteHealer;

    [Header("── Biểu Tượng Phẩm Chất (Rarity Sprites) ───────")]
    [SerializeField] private Sprite raritySpriteR;
    [SerializeField] private Sprite raritySpriteSR;
    [SerializeField] private Sprite raritySpriteSSR;
    [SerializeField] private Sprite raritySpriteUR;

    [Header("── Màu Viền Thẻ Theo Phẩm Chất ─────────────────")]
    [SerializeField] private Color borderColorR = new Color(0.35f, 0.78f, 1f, 1f);
    [SerializeField] private Color borderColorSR = new Color(0.82f, 0.45f, 1f, 1f);
    [SerializeField] private Color borderColorSSR = new Color(1f, 0.85f, 0.25f, 1f);
    [SerializeField] private Color borderColorUR = new Color(1f, 0.35f, 0.55f, 1f);

    public TMP_FontAsset VietnameseFontAsset => vietnameseFontAsset;

    /// <summary>
    /// Tự động chuyển sang Font động có hỗ trợ dấu tiếng Việt nếu Font hiện tại trên TMP (VD: LiberationSans Static) thiếu ký tự.
    /// </summary>
    public void EnsureFontSupportsText(TextMeshProUGUI tmp, string plainText)
    {
        if (tmp == null || vietnameseFontAsset == null || string.IsNullOrEmpty(plainText)) return;
        if (tmp.font != null && tmp.font == vietnameseFontAsset) return;

        if (tmp.font == null || !tmp.font.HasCharacters(plainText))
        {
            tmp.font = vietnameseFontAsset;
        }
    }

    public static GachaUiSpriteConfig LoadOrCached()
    {
        if (cachedInstance == null)
        {
            cachedInstance = Resources.Load<GachaUiSpriteConfig>(RESOURCE_PATH);
        }
        return cachedInstance;
    }

    public static string GetBannerTypeDisplayLabel(string bannerType)
    {
        if (string.IsNullOrWhiteSpace(bannerType)) return "Standard";

        string clean = bannerType.Trim().ToLowerInvariant();
        switch (clean)
        {
            case "limited": return "Limited";
            case "novice": return "Novice";
            case "event": return "Event";
            case "standard": return "Standard";
            default:
                return char.ToUpper(clean[0]) + clean.Substring(1);
        }
    }

    public void GetBannerTabSprites(string bannerType, out Sprite fillSprite, out Sprite frameSprite)
    {
        string clean = bannerType != null ? bannerType.Trim().ToLowerInvariant() : "standard";
        switch (clean)
        {
            case "limited":
                fillSprite = bannerFillLimited;
                frameSprite = bannerFrameLimited;
                break;

            case "novice":
            case "event":
                fillSprite = bannerFillNovice != null ? bannerFillNovice : bannerFillLimited;
                frameSprite = bannerFrameNovice != null ? bannerFrameNovice : bannerFrameLimited;
                break;

            default:
                fillSprite = bannerFillStandard != null ? bannerFillStandard : bannerFillLimited;
                frameSprite = bannerFrameStandard != null ? bannerFrameStandard : bannerFrameLimited;
                break;
        }
    }

    public Sprite GetRoleSprite(HeroRole role)
    {
        switch (role)
        {
            case HeroRole.Warrior: return roleSpriteWarrior;
            case HeroRole.Tank: return roleSpriteTank;
            case HeroRole.Assassin: return roleSpriteAssassin;
            case HeroRole.Mage: return roleSpriteMage;
            case HeroRole.Archer: return roleSpriteArcher;
            case HeroRole.Support: return roleSpriteSupport;
            case HeroRole.Healer: return roleSpriteHealer;
            default: return roleSpriteWarrior;
        }
    }

    public Sprite GetRaritySprite(HeroRarity rarity)
    {
        switch (rarity)
        {
            case HeroRarity.UR: return raritySpriteUR != null ? raritySpriteUR : raritySpriteSSR;
            case HeroRarity.SSR: return raritySpriteSSR;
            case HeroRarity.SR: return raritySpriteSR;
            default: return raritySpriteR;
        }
    }

    public Color GetRarityBorderColor(HeroRarity rarity)
    {
        switch (rarity)
        {
            case HeroRarity.UR: return borderColorUR;
            case HeroRarity.SSR: return borderColorSSR;
            case HeroRarity.SR: return borderColorSR;
            default: return borderColorR;
        }
    }

#if UNITY_EDITOR
    private void Reset()
    {
        AutoPopulateSprites();
    }

    private void OnValidate()
    {
        AutoPopulateSprites();
    }

    [ContextMenu("Auto Populate Default Sprites")]
    public void AutoPopulateSprites()
    {
        UnityEngine.Object[] neonSprites = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Image/UI/Bộ thành phần UI banner gacha neon.png");
        if (neonSprites != null)
        {
            foreach (var obj in neonSprites)
            {
                if (obj is not Sprite sp) continue;
                if (sp.name.EndsWith("_0") && bannerFillLimited == null) bannerFillLimited = sp;
                else if (sp.name.EndsWith("_1") && bannerFrameLimited == null) bannerFrameLimited = sp;
                else if (sp.name.EndsWith("_2") && bannerFillNovice == null) bannerFillNovice = sp;
                else if (sp.name.EndsWith("_3") && bannerFrameNovice == null) bannerFrameNovice = sp;
                else if (sp.name.EndsWith("_4") && bannerFillStandard == null) bannerFillStandard = sp;
                else if (sp.name.EndsWith("_5") && bannerFrameStandard == null) bannerFrameStandard = sp;
            }
        }

        UnityEngine.Object[] roleSprites = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Image/Bộ biểu tượng phiêu lưu trắng tối giản.png");
        if (roleSprites != null)
        {
            foreach (var obj in roleSprites)
            {
                if (obj is not Sprite sp) continue;
                if (sp.name.EndsWith("_0") && roleSpriteArcher == null) roleSpriteArcher = sp;
                else if (sp.name.EndsWith("_1") && roleSpriteTank == null) roleSpriteTank = sp;
                else if (sp.name.EndsWith("_2") && roleSpriteAssassin == null) roleSpriteAssassin = sp;
                else if (sp.name.EndsWith("_3") && roleSpriteMage == null) roleSpriteMage = sp;
                else if (sp.name.EndsWith("_4") && roleSpriteWarrior == null) roleSpriteWarrior = sp;
                else if (sp.name.EndsWith("_5") && roleSpriteSupport == null) roleSpriteSupport = sp;
                else if (sp.name.EndsWith("_6") && roleSpriteHealer == null) roleSpriteHealer = sp;
            }
        }

        if (raritySpriteR == null)
            raritySpriteR = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/Biểu tượng chữ R băng tinh thể huyền ảo.png");
        if (raritySpriteSR == null)
            raritySpriteSR = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/Biểu tượng vàng huyền ảo SR.png");
        if (raritySpriteSSR == null)
            raritySpriteSSR = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/Biểu tượng SSR lửa vàng huyền ảo.png");
        if (raritySpriteUR == null)
            raritySpriteUR = raritySpriteSSR;
        if (vietnameseFontAsset == null)
            vietnameseFontAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Font/Playfair/Playfair_Display/static/PlayfairDisplay-Bold SDF.asset");
    }
#endif
}
