using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Quản lý hiển thị của một Thẻ Tướng (CardHero) trong danh sách ScrollView.
/// </summary>
public class CardHeroView : MonoBehaviour
{
    [Header("── Tham Chiếu UI ───────────────────────────────")]
    [SerializeField] private Image avatarImage;
    [SerializeField] private Image qualityImage;
    [SerializeField] private Image borderImage;

    [Header("── Hiệu Ứng Scale & Click ───────────────────────")]
    [SerializeField] private CardHeroScaleHandler scaleHandler;
    [SerializeField] private Button clickButton;

    public HeroDisplayData Data { get; private set; }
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
        if (avatarImage == null || clickButton == null || scaleHandler == null)
        {
            AutoFindReferences();
        }

        Data = data;
        onSelectCallback = onSelect;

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
