using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Quản lý toàn bộ hiển thị giao diện Danh Sách & Chi Tiết Tướng (PanelHero / PaneHeroHUD).
/// Tuân thủ nguyên tắc View thuần túy: Chỉ nhận dữ liệu đã định dạng và cập nhật lên màn hình.
/// </summary>
public class HeroRosterView : MonoBehaviour
{
    [Header("── Chi Tiết Nhân Vật (Detail Display) ──────────")]
    [Tooltip("Ảnh toàn thân lớn của Tướng (PanelHero/ImageHero)")]
    [SerializeField] private Image imageHero;

    [Tooltip("Nhãn tên Tướng (HeroName)")]
    [SerializeField] private TextMeshProUGUI heroNameText;

    [Tooltip("Nhãn vai trò / chức nghiệp (Role)")]
    [SerializeField] private TextMeshProUGUI roleText;

    [Tooltip("Ảnh biểu tượng vai trò / chức nghiệp (Role/Image)")]
    [SerializeField] private Image roleIconImage;

    [Tooltip("Nhãn Lực chiến (CombatStrength)")]
    [SerializeField] private TextMeshProUGUI combatStrengthText;

    [Tooltip("Nhãn Cấp độ (Level)")]
    [SerializeField] private TextMeshProUGUI levelText;

    [Tooltip("Ảnh hiển thị Phẩm chất / Độ hiếm của Tướng (Quality Image)")]
    [SerializeField] private Image qualityImage;

    [Tooltip("Khung nền chi tiết Tướng trong PaneHeroHUD (đổi màu theo phẩm chất)")]
    [SerializeField] private Image heroDetailFrameImage;

    [Header("── Bảng Chỉ Số (StatsInfo) ─────────────────────")]
    [Tooltip("Nút bấm mở/đóng bảng chi tiết chỉ số (Detail trong PaneHeroHUD)")]
    [SerializeField] private Button statsDetailToggleButton;
    [Tooltip("Icon mũi tên trên nút Detail (Detail/Image) để xoay 180 độ khi mở/đóng")]
    [SerializeField] private RectTransform statsDetailArrowIcon;
    [Tooltip("GameObject bảng StatsInfo (PaneHeroHUD/StatsInfo)")]
    [SerializeField] private GameObject statsInfoPanelRoot;
    [Tooltip("Text tổng hợp chi tiết sức mạnh bên trong StatsInfo (StatsInfo/Text (TMP))")]
    [SerializeField] private TextMeshProUGUI statsInfoDetailText;

    [Header("── Ảnh Biểu Tượng Chức Nghiệp (Role / Class Sprites) ───")]
    [Tooltip("Icon Đấu Sĩ (Warrior - Song kiếm)")]
    [SerializeField] private Sprite roleSpriteWarrior;

    [Tooltip("Icon Đỡ Đòn (Tank - Khiên chắn)")]
    [SerializeField] private Sprite roleSpriteTank;

    [Tooltip("Icon Sát Thủ (Assassin - Song dao)")]
    [SerializeField] private Sprite roleSpriteAssassin;

    [Tooltip("Icon Pháp Sư (Mage - Trượng phép)")]
    [SerializeField] private Sprite roleSpriteMage;

    [Tooltip("Icon Xạ Thủ (Archer - Tâm ngắm)")]
    [SerializeField] private Sprite roleSpriteArcher;

    [Tooltip("Icon Hỗ Trợ (Support - Cờ hiệu)")]
    [SerializeField] private Sprite roleSpriteSupport;

    [Tooltip("Icon Trị Liệu (Healer - Trái tim chữ thập)")]
    [SerializeField] private Sprite roleSpriteHealer;

    [Header("── Ảnh Biểu Tượng Phẩm Chất (Rarity Sprites) ───")]
    [Tooltip("Ảnh biểu tượng phẩm chất R")]
    [SerializeField] private Sprite raritySpriteR;

    [Tooltip("Ảnh biểu tượng phẩm chất SR")]
    [SerializeField] private Sprite raritySpriteSR;

    [Tooltip("Ảnh biểu tượng phẩm chất SSR")]
    [SerializeField] private Sprite raritySpriteSSR;

    [Tooltip("Ảnh biểu tượng phẩm chất UR")]
    [SerializeField] private Sprite raritySpriteUR;

    [Header("── Hiển Thị Sao (Star) ─────────────────────────")]
    [Tooltip("Container chứa các icon sao (Panel chứa Star)")]
    [SerializeField] private RectTransform starContainer;

    [Tooltip("Icon sao mẫu (Star)")]
    [SerializeField] private GameObject starTemplate;

    [Tooltip("Số lượng sao cố định hiển thị (mặc định 5 sao)")]
    [SerializeField] private int maxStars = 5;

    [Tooltip("Màu của sao đã mở khóa (vàng)")]
    [SerializeField] private Color unlockedStarColor = new Color(1f, 0.902f, 0f, 1f);

    [Tooltip("Màu của sao chưa mở khóa (xám)")]
    [SerializeField] private Color lockedStarColor = new Color(0.35f, 0.35f, 0.35f, 0.7f);

    [Header("── Danh Sách Thẻ Tướng (Scroll List) ───────────")]
    [Tooltip("Container chứa các thẻ Tướng (Scroll View/Viewport/Content)")]
    [SerializeField] private RectTransform contentContainer;

    [Tooltip("Prefab hoặc Thẻ mẫu (CardHero)")]
    [SerializeField] private GameObject cardTemplate;

    [Header("── Nút Điều Khiển Panel ────────────────────────")]
    [Tooltip("Nút đóng bảng tướng (OffPanel)")]
    [SerializeField] private Button offPanelButton;

    [Tooltip("Đối tượng cha PanelHero để ẩn/hiện")]
    [SerializeField] private GameObject panelRoot;

    [Header("── Điều Hướng & Panel Phụ ─────────────────────")]
    [Tooltip("Khung giao diện chính của Tướng (PaneHeroHUD)")]
    [SerializeField] private GameObject paneHeroHudRoot;

    [Tooltip("Panel Nâng Cấp Tướng (PanelLevelUpHero)")]
    [SerializeField] private HeroLevelUpView levelUpView;

    [Tooltip("Nút nhấn vào Khung Chi Tiết Tướng để mở PanelLevelUpHero")]
    [SerializeField] private Button heroDetailButton;

    private readonly List<CardHeroView> spawnedCards = new List<CardHeroView>();
    private float detailFrameBaseAlpha = 1f;
    private bool hasCachedDetailFrameAlpha = false;
    private Quaternion statsArrowClosedRotation = Quaternion.identity;
    private bool hasCachedStatsArrowRotation = false;
    private bool hasInitializedStatsInfoState = false;

    public Button OffPanelButton => offPanelButton;
    public Button HeroDetailButton => heroDetailButton;
    public GameObject PanelRoot => panelRoot != null ? panelRoot : gameObject;
    public HeroLevelUpView LevelUpView => levelUpView;
    public GameObject PaneHeroHudRoot => paneHeroHudRoot;
    public bool IsStatsInfoVisible => statsInfoPanelRoot != null && statsInfoPanelRoot.activeSelf;

    public event Action OnOpenLevelUpRequested;
    public event Action OnStatsInfoToggleRequested;
    public event Action OnCardsPopulated;

    public Button GetHeroCardButton(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return null;
        string clean = heroId.Trim();
        for (int i = 0; i < spawnedCards.Count; i++)
        {
            var card = spawnedCards[i];
            if (card != null &&
                card.Data != null &&
                string.Equals(card.Data.HeroId, clean, StringComparison.OrdinalIgnoreCase))
            {
                return card.ClickButton != null ? card.ClickButton : card.GetComponentInChildren<Button>(true);
            }
        }
        return null;
    }

    private void Awake()
    {
        AutoFindReferences();
    }

    /// <summary>
    /// Tự động tìm kiếm các thành phần UI theo đúng cấu trúc Hierarchy của PanelHero.
    /// Giúp người dùng không phải kéo thả thủ công từng field trong Inspector.
    /// </summary>
    public void AutoFindReferences()
    {
        if (panelRoot == null)
        {
            // Nếu gắn script trên PaneHeroHUD, panelRoot là PanelHero cha
            if (transform.parent != null && transform.parent.name.Contains("PanelHero"))
            {
                panelRoot = transform.parent.gameObject;
            }
            else
            {
                panelRoot = gameObject;
            }
        }

        // Tìm ImageHero
        if (imageHero == null)
        {
            Transform t = transform.Find("ImageHero");
            if (t == null && transform.parent != null) t = transform.parent.Find("ImageHero");
            if (t != null) imageHero = t.GetComponent<Image>();
        }

        // Tìm Content của Scroll View
        if (contentContainer == null)
        {
            Transform t = transform.Find("Scroll View/Viewport/Content")
                       ?? transform.Find("PaneHeroHUD/Scroll View/Viewport/Content");
            if (t != null) contentContainer = t as RectTransform;
            if (contentContainer == null)
            {
                var scroll = GetComponentInChildren<ScrollRect>(true);
                if (scroll != null && scroll.content != null) contentContainer = scroll.content;
            }
        }

        // Tìm CardHero mẫu trong Content
        if (cardTemplate == null && contentContainer != null)
        {
            if (contentContainer.childCount > 0)
            {
                cardTemplate = contentContainer.GetChild(0).gameObject;
            }
            else
            {
                var existingCard = contentContainer.GetComponentInChildren<CardHeroScaleHandler>(true);
                if (existingCard != null)
                {
                    cardTemplate = existingCard.transform.parent != null && existingCard.transform.parent != contentContainer 
                        ? existingCard.transform.parent.gameObject 
                        : existingCard.gameObject;
                }
            }
        }

        // Tìm PaneHeroHUD trước để giới hạn phạm vi tìm kiếm UI của màn hình danh sách
        if (paneHeroHudRoot == null)
        {
            var p = transform.Find("PaneHeroHUD") ?? (panelRoot != null ? panelRoot.transform.Find("PaneHeroHUD") : null);
            if (p != null) paneHeroHudRoot = p.gameObject;
        }

        Transform hudScope = paneHeroHudRoot != null ? paneHeroHudRoot.transform : transform;

        // Nếu tham chiếu cũ vô tình trỏ nhầm sang nhánh ngoài PaneHeroHUD (VD: trỏ vào PanelLevelUpHero),
        // tự động xóa để tìm lại đúng component nằm trong PaneHeroHUD.
        if (paneHeroHudRoot != null)
        {
            if (heroNameText != null && !heroNameText.transform.IsChildOf(hudScope)) heroNameText = null;
            if (roleText != null && !roleText.transform.IsChildOf(hudScope)) roleText = null;
            if (combatStrengthText != null && !combatStrengthText.transform.IsChildOf(hudScope)) combatStrengthText = null;
            if (levelText != null && !levelText.transform.IsChildOf(hudScope)) levelText = null;
            if (roleIconImage != null && !roleIconImage.transform.IsChildOf(hudScope)) roleIconImage = null;
            if (qualityImage != null && !qualityImage.transform.IsChildOf(hudScope)) qualityImage = null;
            if (heroDetailFrameImage != null && !heroDetailFrameImage.transform.IsChildOf(hudScope)) heroDetailFrameImage = null;
            if (statsDetailToggleButton != null && !statsDetailToggleButton.transform.IsChildOf(hudScope)) statsDetailToggleButton = null;
            if (statsDetailArrowIcon != null && !statsDetailArrowIcon.transform.IsChildOf(hudScope)) statsDetailArrowIcon = null;
            if (statsInfoPanelRoot != null && !statsInfoPanelRoot.transform.IsChildOf(hudScope)) statsInfoPanelRoot = null;
            if (statsInfoDetailText != null && !statsInfoDetailText.transform.IsChildOf(hudScope)) statsInfoDetailText = null;
        }

        // Tìm các Text hiển thị thông tin trong phạm vi PaneHeroHUD
        FindTextComponent(ref heroNameText, "HeroName", hudScope);
        FindTextComponent(ref roleText, "Role", hudScope);
        FindTextComponent(ref combatStrengthText, "CombatStrength", hudScope);
        FindTextComponent(ref levelText, "Level", hudScope);

        // Tìm nút Detail & bảng chỉ số StatsInfo
        var detailToggleTrans = FindDeepChild(hudScope, "Detail");
        if (detailToggleTrans != null)
        {
            if (statsDetailToggleButton == null)
            {
                statsDetailToggleButton = detailToggleTrans.GetComponent<Button>();
            }
            if (statsDetailArrowIcon == null)
            {
                var arrowTrans = detailToggleTrans.Find("Image");
                if (arrowTrans != null)
                {
                    statsDetailArrowIcon = arrowTrans.GetComponent<RectTransform>();
                }
            }
        }
        if (statsDetailArrowIcon != null && !hasCachedStatsArrowRotation)
        {
            statsArrowClosedRotation = statsDetailArrowIcon.localRotation;
            hasCachedStatsArrowRotation = true;
        }

        var statsInfoTrans = FindDeepChild(hudScope, "StatsInfo");
        if (statsInfoTrans != null)
        {
            if (statsInfoPanelRoot == null)
            {
                statsInfoPanelRoot = statsInfoTrans.gameObject;
            }
            if (statsInfoDetailText == null)
            {
                var txtTrans = statsInfoTrans.Find("Text (TMP)") ?? statsInfoTrans.Find("DetailText");
                statsInfoDetailText = txtTrans != null
                    ? txtTrans.GetComponent<TextMeshProUGUI>()
                    : statsInfoTrans.GetComponentInChildren<TextMeshProUGUI>(true);
            }
            if (statsInfoDetailText != null)
            {
                statsInfoDetailText.richText = true;
                statsInfoDetailText.raycastTarget = false;
            }
        }

        if (!hasInitializedStatsInfoState && statsDetailToggleButton != null && statsInfoPanelRoot != null)
        {
            hasInitializedStatsInfoState = true;
            ApplyStatsInfoPanelState(false);
        }

        // Tìm Icon của Role (Role/Image) trong phạm vi PaneHeroHUD
        if (roleIconImage == null)
        {
            var roleTransform = FindDeepChild(hudScope, "Role");
            if (roleTransform != null)
            {
                var childImgTransform = roleTransform.Find("Image") ?? roleTransform.Find("Icon") ?? roleTransform.Find("RoleIcon");
                if (childImgTransform != null)
                {
                    roleIconImage = childImgTransform.GetComponent<Image>();
                }

                if (roleIconImage == null)
                {
                    var images = roleTransform.GetComponentsInChildren<Image>(true);
                    for (int i = 0; i < images.Length; i++)
                    {
                        if (images[i] != null && images[i].transform != roleTransform)
                        {
                            roleIconImage = images[i];
                            break;
                        }
                    }
                }
            }
        }

        // Tìm Quality Image (Phẩm chất dùng Image, không dùng Text)
        if (qualityImage == null)
        {
            var q = FindDeepChild(hudScope, "Quality");
            if (q != null) qualityImage = q.GetComponent<Image>();
        }

        // Tìm Star Container và Star Template
        if (starContainer == null)
        {
            var starTransform = FindDeepChild(hudScope, "Star");
            if (starTransform != null)
            {
                starTemplate = starTransform.gameObject;
                starContainer = starTransform.parent as RectTransform;
            }
        }

        // Tìm OffPanel Button
        if (offPanelButton == null)
        {
            var btn = FindDeepChild(hudScope, "OffPanel");
            if (btn == null && panelRoot != null) btn = FindDeepChild(panelRoot.transform, "OffPanel");
            if (btn != null) offPanelButton = btn.GetComponent<Button>();
        }

        // Tìm HeroLevelUpView
        if (levelUpView == null)
        {
            levelUpView = GetComponentInChildren<HeroLevelUpView>(true);
            if (levelUpView == null && panelRoot != null)
            {
                levelUpView = panelRoot.GetComponentInChildren<HeroLevelUpView>(true);
            }
            if (levelUpView == null)
            {
                var lvlGo = transform.Find("PanelLevelUpHero") ?? (panelRoot != null ? panelRoot.transform.Find("PanelLevelUpHero") : null);
                if (lvlGo != null)
                {
                    levelUpView = lvlGo.GetComponent<HeroLevelUpView>() ?? lvlGo.gameObject.AddComponent<HeroLevelUpView>();
                }
            }
        }

        // Tìm Khung Chi Tiết Tướng để mở PanelLevelUpHero (Image 1360885191)
        if (heroDetailButton == null)
        {
            Transform searchScope = paneHeroHudRoot != null ? paneHeroHudRoot.transform : transform;
            var buttons = searchScope.GetComponentsInChildren<Button>(true);
            foreach (var btn in buttons)
            {
                if (btn != offPanelButton && btn != statsDetailToggleButton &&
                    (btn.transform.Find("HeroName") != null || btn.transform.Find("CombatStrength") != null))
                {
                    heroDetailButton = btn;
                    break;
                }
            }
            if (heroDetailButton == null)
            {
                var img = searchScope.Find("Image");
                if (img != null) heroDetailButton = img.GetComponent<Button>();
            }
        }

        if (heroDetailFrameImage == null && heroDetailButton != null)
        {
            heroDetailFrameImage = heroDetailButton.GetComponent<Image>();
        }

        if (heroDetailFrameImage != null && !hasCachedDetailFrameAlpha)
        {
            detailFrameBaseAlpha = heroDetailFrameImage.color.a > 0.01f ? heroDetailFrameImage.color.a : 1f;
            hasCachedDetailFrameAlpha = true;
        }

        BindInteractionButtons();

#if UNITY_EDITOR
        AutoLoadDefaultRaritySprites();
#endif
    }

    private void BindInteractionButtons()
    {
        if (heroDetailButton != null)
        {
            heroDetailButton.onClick.RemoveListener(HandleOpenLevelUpClicked);
            heroDetailButton.onClick.AddListener(HandleOpenLevelUpClicked);
        }

        if (statsDetailToggleButton != null)
        {
            statsDetailToggleButton.onClick.RemoveListener(HandleStatsInfoToggleClicked);
            statsDetailToggleButton.onClick.AddListener(HandleStatsInfoToggleClicked);
        }
    }

    private void HandleOpenLevelUpClicked()
    {
        OnOpenLevelUpRequested?.Invoke();
    }

    private void HandleStatsInfoToggleClicked()
    {
        OnStatsInfoToggleRequested?.Invoke();
    }

    public void TriggerOpenLevelUp()
    {
        OnOpenLevelUpRequested?.Invoke();
    }

    public void SetStatsInfoVisible(bool visible)
    {
        AutoFindReferences();
        ApplyStatsInfoPanelState(visible);
    }

    public void DisplayStatsInfoDetail(string detailText)
    {
        AutoFindReferences();
        if (statsInfoDetailText != null)
        {
            statsInfoDetailText.text = detailText ?? "";
        }
    }

    private void ApplyStatsInfoPanelState(bool visible)
    {
        if (statsInfoPanelRoot != null)
        {
            statsInfoPanelRoot.SetActive(visible);
        }
        if (statsDetailArrowIcon != null)
        {
            Quaternion closedRot = hasCachedStatsArrowRotation ? statsArrowClosedRotation : Quaternion.identity;
            statsDetailArrowIcon.localRotation = visible
                ? closedRot * Quaternion.Euler(0f, 0f, 180f)
                : closedRot;
        }
    }

    /// <summary>
    /// Điều khiển ẩn/hiện PaneHeroHUD (khung giao diện danh sách chính).
    /// </summary>
    public void SetPaneHeroHudVisible(bool visible)
    {
        if (paneHeroHudRoot != null)
        {
            paneHeroHudRoot.SetActive(visible);
        }
    }

    /// <summary>
    /// Cập nhật ảnh minh họa lớn của Tướng (ImageHero).
    /// </summary>
    public void UpdateImageHero(HeroDisplayData data)
    {
        if (data == null || imageHero == null) return;
        Sprite spriteToUse = data.FullBodyImage != null ? data.FullBodyImage : data.Avatar;
        if (spriteToUse != null)
        {
            imageHero.sprite = spriteToUse;
            imageHero.preserveAspect = true;
            imageHero.enabled = true;
        }
        else
        {
            imageHero.enabled = false;
        }
    }

    private void FindTextComponent(ref TextMeshProUGUI target, string objectName, Transform searchRoot = null)
    {
        if (target != null) return;
        Transform scope = searchRoot != null ? searchRoot : transform;
        Transform t = FindDeepChild(scope, objectName);
        if (t != null)
        {
            target = t.GetComponent<TextMeshProUGUI>() ?? t.GetComponentInChildren<TextMeshProUGUI>(true);
        }
    }

    private Transform FindDeepChild(Transform parent, string childName)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name.Equals(childName, StringComparison.OrdinalIgnoreCase)) return child;
            Transform found = FindDeepChild(child, childName);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>
    /// Hiển thị thông tin chi tiết của Tướng được chọn lên màn hình.
    /// </summary>
    public void DisplayHeroDetail(HeroDisplayData data)
    {
        if (data == null) return;

        if (roleText == null || (paneHeroHudRoot != null && !roleText.transform.IsChildOf(paneHeroHudRoot.transform)))
        {
            AutoFindReferences();
        }

        // 1. Cập nhật ảnh minh họa lớn (ImageHero)
        if (imageHero != null)
        {
            Sprite spriteToUse = data.FullBodyImage != null ? data.FullBodyImage : data.Avatar;
            if (spriteToUse != null)
            {
                imageHero.sprite = spriteToUse;
                imageHero.preserveAspect = true;
                imageHero.enabled = true;
            }
            else
            {
                imageHero.enabled = false;
            }
        }

        // 2. Cập nhật các trường thông tin dạng Text
        if (heroNameText != null) heroNameText.text = data.HeroName;
        if (roleText != null) roleText.text = data.Role;
        if (combatStrengthText != null) combatStrengthText.text = data.FormattedCombatPower;
        if (levelText != null) levelText.text = data.FormattedLevel;

        // 2b. Cập nhật ảnh Biểu tượng Chức nghiệp / Class (Role Icon)
        if (roleIconImage != null)
        {
            Sprite rSprite = data.RoleSprite != null ? data.RoleSprite : GetRoleSprite(data.RoleType);
            if (rSprite != null)
            {
                roleIconImage.sprite = rSprite;
                roleIconImage.preserveAspect = true;
                Color c = roleIconImage.color;
                if (c.a < 0.01f)
                {
                    roleIconImage.color = new Color(c.r, c.g, c.b, 1f);
                }
                roleIconImage.enabled = true;
            }
            else
            {
                roleIconImage.enabled = false;
            }
        }

        // 3. Cập nhật ảnh Biểu tượng Phẩm chất (Quality Image)
        if (qualityImage != null)
        {
            Sprite qSprite = data.RaritySprite != null ? data.RaritySprite : GetRaritySprite(data.Rarity);
            if (qSprite != null)
            {
                qualityImage.sprite = qSprite;
                qualityImage.preserveAspect = true;
                qualityImage.enabled = true;
            }
            else
            {
                qualityImage.enabled = false;
            }
        }

        // 4. Cập nhật hiển thị số Sao (Star)
        UpdateStarDisplay(data.Star);

        // 5. Đổi màu khung chi tiết PaneHeroHUD theo Phẩm chất
        if (heroDetailFrameImage != null)
        {
            float alpha = hasCachedDetailFrameAlpha ? detailFrameBaseAlpha : 1f;
            heroDetailFrameImage.color = HeroQualityConfig.GetQualityColorWithAlpha(data.Quality, alpha);
        }

        // 6. Cập nhật bảng chỉ số StatsInfo
        UpdateStatsInfoDisplay(data);

        Debug.Log($"[HeroRosterView] Đang hiển thị Tướng: {data.HeroName} | {data.FormattedLevel} | Phẩm: {data.QualityName} | {data.Role} | {data.FormattedCombatPower} | Sao: {data.Star}");
    }

    private void UpdateStatsInfoDisplay(HeroDisplayData data)
    {
        if (data == null) return;

        if (statsInfoDetailText != null)
        {
            statsInfoDetailText.text = EquipmentUiHelper.BuildHeroPowerDetailText(data, fontScale: 0.85f);
        }
    }

    /// <summary>
    /// Lấy ảnh biểu tượng phẩm chất tương ứng với độ hiếm (R, SR, SSR, UR).
    /// </summary>
    public Sprite GetRaritySprite(HeroRarity rarity)
    {
        switch (rarity)
        {
            case HeroRarity.R:   return raritySpriteR;
            case HeroRarity.SR:  return raritySpriteSR;
            case HeroRarity.SSR: return raritySpriteSSR;
            case HeroRarity.UR:  return raritySpriteUR != null ? raritySpriteUR : raritySpriteSSR;
            default:             return raritySpriteSSR;
        }
    }

    /// <summary>
    /// Lấy ảnh biểu tượng Chức nghiệp / Class tương ứng với <see cref="HeroRole"/>.
    /// </summary>
    public Sprite GetRoleSprite(HeroRole role)
    {
        switch (role)
        {
            case HeroRole.Warrior:  return roleSpriteWarrior;
            case HeroRole.Tank:     return roleSpriteTank;
            case HeroRole.Assassin: return roleSpriteAssassin;
            case HeroRole.Mage:     return roleSpriteMage;
            case HeroRole.Archer:   return roleSpriteArcher;
            case HeroRole.Support:  return roleSpriteSupport;
            case HeroRole.Healer:   return roleSpriteHealer;
            default:                return roleSpriteWarrior;
        }
    }

    /// <summary>
    /// Cập nhật hiển thị cố định 5 sao: sao đã mở khóa có màu vàng, sao chưa mở khóa có màu xám.
    /// </summary>
    private void UpdateStarDisplay(int starCount)
    {
        if (starContainer == null || starTemplate == null) return;

        starCount = Mathf.Clamp(starCount, 0, maxStars);

        // 1. Đảm bảo container luôn có đủ số lượng sao cố định (mặc định 5 sao)
        while (starContainer.childCount < maxStars)
        {
            var newStar = Instantiate(starTemplate, starContainer);
            newStar.name = $"Star_{starContainer.childCount}";
        }

        // 2. Cập nhật trạng thái màu sắc cho từng sao
        for (int i = 0; i < starContainer.childCount; i++)
        {
            Transform starTransform = starContainer.GetChild(i);

            // Chỉ hiển thị tối đa maxStars, nếu thừa thì ẩn
            if (i >= maxStars)
            {
                starTransform.gameObject.SetActive(false);
                continue;
            }

            starTransform.gameObject.SetActive(true);

            // Đổi màu vàng cho sao đã mở khóa, màu xám cho sao chưa mở khóa
            bool isUnlocked = i < starCount;
            Color targetColor = isUnlocked ? unlockedStarColor : lockedStarColor;

            var starImage = starTransform.GetComponent<Image>() 
                         ?? starTransform.GetComponentInChildren<Image>(true);
            if (starImage != null)
            {
                starImage.color = targetColor;
            }
        }
    }

    /// <summary>
    /// Nạp danh sách thẻ Tướng vào Content của ScrollView.
    /// </summary>
    public List<CardHeroView> PopulateCards(List<HeroDisplayData> heroes, Action<HeroDisplayData> onSelectHero)
    {
        AutoFindReferences();

        if (contentContainer == null)
        {
            Debug.LogError("[HeroRosterView] Không tìm thấy contentContainer (Content của ScrollView)!");
            return spawnedCards;
        }

        if (cardTemplate == null)
        {
            Debug.LogError("[HeroRosterView] Chưa có cardTemplate (CardHero Prefab) để sinh thẻ Tướng!");
            return spawnedCards;
        }

        // Nếu cardTemplate là một GameObject nằm trực tiếp trong contentContainer của Scene, ẩn nó đi để làm mẫu
        bool isTemplateInContent = cardTemplate.transform.IsChildOf(contentContainer);
        if (isTemplateInContent)
        {
            cardTemplate.SetActive(false);
        }

        // 1. Thu thập các thẻ CardHeroView đã được Instantiate sẵn trong Content (bỏ qua cardTemplate mẫu nếu nằm trong scene)
        var existingCards = new List<CardHeroView>();
        for (int c = 0; c < contentContainer.childCount; c++)
        {
            Transform child = contentContainer.GetChild(c);
            if (isTemplateInContent && child.gameObject == cardTemplate) continue;

            var cardView = child.GetComponent<CardHeroView>();
            if (cardView != null)
            {
                existingCards.Add(cardView);
            }
        }

        spawnedCards.Clear();

        // 2. Đồng bộ từng Tướng với một Thẻ UI
        for (int i = 0; i < heroes.Count; i++)
        {
            var heroData = heroes[i];
            if (heroData != null)
            {
                if (heroData.RaritySprite == null)
                {
                    heroData.RaritySprite = GetRaritySprite(heroData.Rarity);
                }
                if (heroData.RoleSprite == null)
                {
                    heroData.RoleSprite = GetRoleSprite(heroData.RoleType);
                }
            }

            CardHeroView cardView = null;

            if (i < existingCards.Count)
            {
                // Tái sử dụng thẻ đã sinh trước đó trong Content
                cardView = existingCards[i];
            }
            else
            {
                // Sinh thẻ mới từ cardTemplate vào contentContainer
                GameObject newObj = Instantiate(cardTemplate, contentContainer);
                newObj.transform.localScale = Vector3.one;
                cardView = newObj.GetComponent<CardHeroView>() ?? newObj.AddComponent<CardHeroView>();
            }

            if (cardView != null)
            {
                cardView.gameObject.SetActive(true);
                cardView.name = $"CardHero_{heroData.HeroName}";
                cardView.AutoFindReferences();
                cardView.Bind(heroData, onSelectHero);
                spawnedCards.Add(cardView);
            }
        }

        // 3. Ẩn các thẻ thừa không dùng tới
        for (int i = heroes.Count; i < existingCards.Count; i++)
        {
            existingCards[i].gameObject.SetActive(false);
        }

        Debug.Log($"[HeroRosterView] Đã nạp thành công {spawnedCards.Count} thẻ Tướng vào Content.");
        OnCardsPopulated?.Invoke();
        return spawnedCards;
    }

    /// <summary>
    /// Điều khiển ẩn/hiện PanelHero.
    /// </summary>
    public void SetPanelVisible(bool visible)
    {
        if (PanelRoot != null)
        {
            PanelRoot.SetActive(visible);
        }
    }

#if UNITY_EDITOR
    private void Reset()
    {
        AutoFindReferences();
        AutoLoadDefaultRaritySprites();
    }

    private void OnValidate()
    {
        AutoLoadDefaultRaritySprites();
    }

    private void AutoLoadDefaultRaritySprites()
    {
        if (raritySpriteR == null)
            raritySpriteR = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/Biểu tượng chữ R băng tinh thể huyền ảo.png");
        if (raritySpriteSR == null)
            raritySpriteSR = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/Biểu tượng vàng huyền ảo SR.png");
        if (raritySpriteSSR == null)
            raritySpriteSSR = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/Biểu tượng SSR lửa vàng huyền ảo.png");
        if (raritySpriteUR == null)
            raritySpriteUR = raritySpriteSSR;
        if (cardTemplate == null)
            cardTemplate = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/CardHero.prefab");

        AutoLoadDefaultRoleSprites();
    }

    private void AutoLoadDefaultRoleSprites()
    {
        UnityEngine.Object[] allSprites = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Image/Bộ biểu tượng phiêu lưu trắng tối giản.png");
        if (allSprites == null || allSprites.Length == 0) return;

        foreach (var obj in allSprites)
        {
            if (obj is Sprite sp)
            {
                if (sp.name.EndsWith("_0") && roleSpriteArcher == null) roleSpriteArcher = sp;
                else if (sp.name.EndsWith("_1") && roleSpriteTank == null) roleSpriteTank = sp;
                else if (sp.name.EndsWith("_2") && roleSpriteAssassin == null) roleSpriteAssassin = sp;
                else if (sp.name.EndsWith("_3") && roleSpriteMage == null) roleSpriteMage = sp;
                else if (sp.name.EndsWith("_4") && roleSpriteWarrior == null) roleSpriteWarrior = sp;
                else if (sp.name.EndsWith("_5") && roleSpriteSupport == null) roleSpriteSupport = sp;
                else if (sp.name.EndsWith("_6") && roleSpriteHealer == null) roleSpriteHealer = sp;
            }
        }
    }
#endif
}
