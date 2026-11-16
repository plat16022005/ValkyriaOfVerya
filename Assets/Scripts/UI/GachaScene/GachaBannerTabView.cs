using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Hiển thị một Tab Banner Gacha trong danh sách cuộn bên trái (BannerGacha).
/// View thuần túy: chỉ cập nhật hình ảnh, tiêu đề, badge và phát sự kiện khi người dùng bấm chọn.
/// </summary>
public class GachaBannerTabView : MonoBehaviour
{
    [Header("── Tham Chiếu UI Tab Banner ────────────────────")]
    [SerializeField] private Button selectButton;
    [SerializeField] private Image maskFillImage;
    [SerializeField] private Image tabArtworkImage;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private Image badgeFrameImage;
    [SerializeField] private TextMeshProUGUI badgeTypeText;

    public GachaBannerConfig Data { get; private set; }
    private Action<GachaBannerConfig> onSelectCallback;
    private bool isSelected;

    private void Awake()
    {
        AutoFindReferences();
    }

    public void AutoFindReferences()
    {
        Transform maskTr = transform.Find("Mask");
        if (maskTr != null)
        {
            if (selectButton == null) selectButton = maskTr.GetComponent<Button>();
            if (maskFillImage == null) maskFillImage = maskTr.GetComponent<Image>();

            if (tabArtworkImage == null)
            {
                Transform artTr = maskTr.Find("Bg") ?? maskTr.Find("Avatar") ?? maskTr.Find("Image");
                if (artTr != null)
                {
                    tabArtworkImage = artTr.GetComponent<Image>();
                }
                else
                {
                    var childImages = maskTr.GetComponentsInChildren<Image>(true);
                    for (int i = 0; i < childImages.Length; i++)
                    {
                        if (childImages[i] != null && childImages[i].transform != maskTr)
                        {
                            tabArtworkImage = childImages[i];
                            break;
                        }
                    }
                }
            }

            if (titleText == null)
            {
                Transform titleTr = maskTr.Find("NameHero") ?? maskTr.Find("Text (TMP)");
                titleText = titleTr != null
                    ? titleTr.GetComponent<TextMeshProUGUI>()
                    : maskTr.GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }

        if (selectButton == null)
        {
            selectButton = GetComponentInChildren<Button>(true);
        }

        // Badge khung viền & chữ loại banner (Limited / Novice / Standard) nằm ở sibling của Mask
        if (badgeFrameImage == null || badgeTypeText == null)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null || child == maskTr) continue;

                Image frameImg = child.GetComponent<Image>();
                TextMeshProUGUI badgeTmp = child.GetComponentInChildren<TextMeshProUGUI>(true);
                if (frameImg != null || badgeTmp != null)
                {
                    if (badgeFrameImage == null) badgeFrameImage = frameImg;
                    if (badgeTypeText == null) badgeTypeText = badgeTmp;
                    break;
                }
            }
        }

        // Badge khung viền (_1/_3/_5) nằm đè phía trên Mask (sibling) nên phải tắt RaycastTarget
        // để cú click đi xuyên xuống Button trên Mask
        if (badgeFrameImage != null) badgeFrameImage.raycastTarget = false;
        if (badgeTypeText != null) badgeTypeText.raycastTarget = false;
    }

    public void Bind(GachaBannerConfig banner, GachaUiSpriteConfig spriteConfig, Action<GachaBannerConfig> onSelected)
    {
        AutoFindReferences();
        Data = banner;
        onSelectCallback = onSelected;

        if (banner == null) return;

        // 1. Tiêu đề Banner
        if (titleText != null)
        {
            string displayTitle = !string.IsNullOrWhiteSpace(banner.Title) ? banner.Title : banner.BannerId;
            spriteConfig?.EnsureFontSupportsText(titleText, displayTitle);
            titleText.text = displayTitle;
            titleText.overflowMode = TextOverflowModes.Ellipsis;
        }

        // 2. Nền & Khung viền theo BannerType (Limited / Novice / Standard)
        if (spriteConfig != null)
        {
            spriteConfig.GetBannerTabSprites(banner.BannerType, out Sprite fillSprite, out Sprite frameSprite);
            if (maskFillImage != null && fillSprite != null) maskFillImage.sprite = fillSprite;
            if (badgeFrameImage != null && frameSprite != null) badgeFrameImage.sprite = frameSprite;
        }

        // 3. Nhãn loại Banner
        if (badgeTypeText != null)
        {
            badgeTypeText.text = GachaUiSpriteConfig.GetBannerTypeDisplayLabel(banner.BannerType);
        }

        // 4. Ảnh Tab Banner tải từ Cloudflare R2 (BannerTabSprite hoặc fallback BannerSprite)
        if (tabArtworkImage != null)
        {
            Sprite artSprite = banner.ResolvedTabSprite;
            if (artSprite != null)
            {
                tabArtworkImage.gameObject.SetActive(true);
                tabArtworkImage.sprite = artSprite;
                tabArtworkImage.preserveAspect = false;
            }
            else
            {
                // Nếu chưa có ảnh riêng, ẩn ảnh placeholder để lộ nền gradient theo loại Banner
                tabArtworkImage.gameObject.SetActive(false);
            }
        }

        // 5. Sự kiện click chọn Banner
        if (selectButton != null)
        {
            selectButton.onClick.RemoveListener(HandleClicked);
            selectButton.onClick.AddListener(HandleClicked);
        }
    }

    public void SetSelected(bool selected)
    {
        isSelected = selected;

        transform.localScale = selected ? Vector3.one : new Vector3(0.96f, 0.96f, 1f);

        Color artTint = selected ? Color.white : new Color(0.74f, 0.72f, 0.82f, 1f);
        if (tabArtworkImage != null) tabArtworkImage.color = artTint;
        if (maskFillImage != null) maskFillImage.color = selected ? Color.white : new Color(0.75f, 0.75f, 0.85f, 1f);
        if (badgeFrameImage != null) badgeFrameImage.color = selected ? Color.white : new Color(0.8f, 0.8f, 0.9f, 1f);
    }

    private void HandleClicked()
    {
        if (Data != null)
        {
            onSelectCallback?.Invoke(Data);
        }
    }

    private void OnDestroy()
    {
        if (selectButton != null)
        {
            selectButton.onClick.RemoveListener(HandleClicked);
        }
    }
}
