using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Quản lý hiển thị của một Thẻ Tướng (CardHero) trong danh sách ScrollView.
/// </summary>
public class CardHeroView : MonoBehaviour
{
    [Header("── Tham Chiếu UI ───────────────────────────────")]
    [SerializeField] private Image rectBackgroundImage;
    [SerializeField] private Image avatarImage;
    [SerializeField] private Image qualityImage;
    [SerializeField] private Image borderImage;
    [SerializeField] private Image[] starImages;

    private static readonly Color UnlockedStarColor = new Color(1f, 0.8240813f, 0f, 1f);
    private static readonly Color LockedStarColor = new Color(0.35f, 0.35f, 0.35f, 0.7f);

    [Header("── Hiệu Ứng Scale & Click ───────────────────────")]
    [SerializeField] private CardHeroScaleHandler scaleHandler;
    [SerializeField] private Button clickButton;

    public HeroDisplayData Data { get; private set; }
    public Button ClickButton => clickButton;
    private Action<HeroDisplayData> onSelectCallback;
    private bool suppressSelectionCallback;

    private void Awake()
    {
        AutoFindReferences();
    }

    /// <summary>
    /// Tự động dò tìm các component con nếu chưa được kéo thả trong Inspector.
    /// </summary>
    public void AutoFindReferences()
    {
        if (rectBackgroundImage == null)
        {
            var rectTrans = transform.Find("Rect");
            if (rectTrans != null) rectBackgroundImage = rectTrans.GetComponent<Image>();
        }

        if (avatarImage == null)
        {
            var t = transform.Find("Rect/HeroAvatar") ?? transform.Find("HeroAvatar");
            if (t != null) avatarImage = t.GetComponent<Image>();
            if (avatarImage == null)
            {
                foreach (var img in GetComponentsInChildren<Image>(true))
                {
                    if (img.gameObject.name.Equals("HeroAvatar", StringComparison.OrdinalIgnoreCase))
                    {
                        avatarImage = img;
                        break;
                    }
                }
            }
        }

        if (qualityImage == null)
        {
            var t = transform.Find("Quality");
            if (t != null) qualityImage = t.GetComponent<Image>();
        }

        if (borderImage == null)
        {
            var t = transform.Find("Border");
            if (t != null) borderImage = t.GetComponent<Image>();
        }

        if (starImages == null || starImages.Length == 0)
        {
            var panelTrans = transform.Find("Border/Panel");
            if (panelTrans != null)
            {
                int count = Mathf.Min(panelTrans.childCount, HeroStarConfig.MAX_STAR);
                var list = new System.Collections.Generic.List<Image>(count);
                for (int i = 0; i < count; i++)
                {
                    var img = panelTrans.GetChild(i).GetComponent<Image>()
                           ?? panelTrans.GetChild(i).GetComponentInChildren<Image>(true);
                    if (img != null) list.Add(img);
                }
                starImages = list.ToArray();
            }
        }

        if (scaleHandler == null)
        {
            scaleHandler = GetComponentInChildren<CardHeroScaleHandler>(true);
        }

        if (clickButton == null)
        {
            clickButton = GetComponentInChildren<Button>(true);
        }
    }

    /// <summary>
    /// Nạp dữ liệu Tướng và gán sự kiện khi click chọn thẻ.
    /// </summary>
    public void Bind(HeroDisplayData data, Action<HeroDisplayData> onSelect)
    {
        if (rectBackgroundImage == null || avatarImage == null || clickButton == null ||
            scaleHandler == null || starImages == null || starImages.Length == 0)
        {
            AutoFindReferences();
        }

        Data = data;
        onSelectCallback = onSelect;

        if (rectBackgroundImage != null && data != null)
        {
            float baseAlpha = rectBackgroundImage.color.a > 0.01f ? rectBackgroundImage.color.a : 1f;
            rectBackgroundImage.color = HeroQualityConfig.GetQualityColorWithAlpha(data.Quality, baseAlpha);
        }

        if (avatarImage != null && data != null && data.Avatar != null)
        {
            avatarImage.sprite = data.Avatar;
            avatarImage.enabled = true;
        }

        if (qualityImage != null && data != null && data.RaritySprite != null)
        {
            qualityImage.sprite = data.RaritySprite;
            qualityImage.preserveAspect = true;
            qualityImage.enabled = true;
        }

        UpdateStarDisplay(data != null ? HeroStarConfig.ClampStar(data.Star) : HeroStarConfig.MIN_STAR);

        // Đăng ký sự kiện click
        if (clickButton != null)
        {
            clickButton.onClick.RemoveAllListeners();
            clickButton.onClick.AddListener(HandleClicked);
        }

        if (scaleHandler != null)
        {
            scaleHandler.OnSelectionChanged -= HandleSelectionChanged;
            scaleHandler.OnSelectionChanged += HandleSelectionChanged;
        }
    }

    private void HandleClicked()
    {
        if (scaleHandler != null)
        {
            scaleHandler.Select();
        }
        else
        {
            onSelectCallback?.Invoke(Data);
        }
    }

    private void HandleSelectionChanged(bool selected)
    {
        // Bỏ qua sự kiện phát sinh từ SetSelected() do Controller chủ động gọi,
        // tránh vòng lặp đệ quy: SelectHero -> SetSelected -> Select -> callback -> SelectHero...
        if (suppressSelectionCallback) return;

        if (selected)
        {
            onSelectCallback?.Invoke(Data);
        }
    }

    /// <summary>
    /// Kích hoạt trạng thái chọn (phóng to thẻ) mà KHÔNG bắn lại callback chọn tướng.
    /// </summary>
    public void SetSelected(bool isSelected)
    {
        if (scaleHandler == null) return;

        // Đã đúng trạng thái thì không làm gì thêm
        if (scaleHandler.IsSelected == isSelected) return;

        suppressSelectionCallback = true;
        try
        {
            if (isSelected) scaleHandler.Select();
            else scaleHandler.Deselect();
        }
        finally
        {
            suppressSelectionCallback = false;
        }
    }

    private void UpdateStarDisplay(int starCount)
    {
        if (starImages == null || starImages.Length == 0) return;

        int clamped = HeroStarConfig.ClampStar(starCount);
        for (int i = 0; i < starImages.Length; i++)
        {
            if (starImages[i] == null) continue;
            starImages[i].gameObject.SetActive(i < HeroStarConfig.MAX_STAR);
            starImages[i].color = i < clamped ? UnlockedStarColor : LockedStarColor;
        }
    }

    private void OnDestroy()
    {
        if (scaleHandler != null)
        {
            scaleHandler.OnSelectionChanged -= HandleSelectionChanged;
        }
        if (clickButton != null)
        {
            clickButton.onClick.RemoveAllListeners();
        }
    }
}
