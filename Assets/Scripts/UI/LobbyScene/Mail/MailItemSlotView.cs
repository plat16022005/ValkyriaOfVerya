using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Hiển thị một thẻ thư (LetterUI.prefab) trong danh sách bên trái của PanelLetter.
/// Tự động liên kết với cấu trúc con của LetterUI.prefab:
/// - State (TextMeshProUGUI): "Chưa đọc" / "Chưa nhận" / "Đã đọc" / "Đã nhận"
/// - Title (TextMeshProUGUI): Tiêu đề thư
/// - Sender (TextMeshProUGUI): Người gửi
/// - Image -> Type (TextMeshProUGUI): Phân loại thư ("Đền bù", "Thông báo", "Quà tặng", "Hỗ trợ", "Sự kiện")
/// </summary>
public class MailItemSlotView : MonoBehaviour
{
    [Header("── Tham Chiếu UI (Tự động tìm nếu để trống) ────────")]
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Button clickButton;
    [SerializeField] private TextMeshProUGUI stateText;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI senderText;
    [SerializeField] private Image typeBadgeImage;
    [SerializeField] private TextMeshProUGUI typeText;

    private static readonly Color ColorStateUnread = new Color(0.28f, 0.96f, 0.85f, 1f);
    private static readonly Color ColorStateUnclaimed = new Color(1f, 0.84f, 0.28f, 1f);
    private static readonly Color ColorStateReadOrClaimed = new Color(0.58f, 0.58f, 0.58f, 1f);

    private static readonly Color ColorCardSelected = new Color(1f, 1f, 1f, 1f);
    private static readonly Color ColorCardUnread = new Color(0.92f, 0.96f, 1f, 0.96f);
    private static readonly Color ColorCardRead = new Color(0.76f, 0.80f, 0.86f, 0.85f);

    public SystemMailData Data { get; private set; }
    public bool IsSelected { get; private set; }

    private Action<SystemMailData> onSelectCallback;

    private void Awake()
    {
        AutoFindReferences();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        AutoFindReferences();
    }
#endif

    public void AutoFindReferences()
    {
        if (backgroundImage == null)
        {
            backgroundImage = GetComponent<Image>();
        }

        if (clickButton == null)
        {
            clickButton = GetComponent<Button>();
        }

        if (stateText == null)
        {
            Transform t = transform.Find("State");
            if (t != null) stateText = t.GetComponent<TextMeshProUGUI>();
        }

        if (titleText == null)
        {
            Transform t = transform.Find("Title");
            if (t != null) titleText = t.GetComponent<TextMeshProUGUI>();
        }

        if (senderText == null)
        {
            Transform t = transform.Find("Sender");
            if (t != null) senderText = t.GetComponent<TextMeshProUGUI>();
        }

        if (typeBadgeImage == null)
        {
            Transform t = transform.Find("Image");
            if (t != null) typeBadgeImage = t.GetComponent<Image>();
        }

        if (typeText == null)
        {
            if (typeBadgeImage != null)
            {
                Transform t = typeBadgeImage.transform.Find("Type");
                if (t != null) typeText = t.GetComponent<TextMeshProUGUI>();
                if (typeText == null)
                {
                    typeText = typeBadgeImage.GetComponentInChildren<TextMeshProUGUI>(true);
                }
            }
            if (typeText == null)
            {
                Transform t = transform.Find("Type");
                if (t != null) typeText = t.GetComponent<TextMeshProUGUI>();
            }
        }

        EnsureLayoutElement();
    }

    private void EnsureLayoutElement()
    {
        var rect = transform as RectTransform;
        float width = rect != null && rect.sizeDelta.x > 100f ? rect.sizeDelta.x : 1429.3f;
        float height = rect != null && rect.sizeDelta.y > 50f ? rect.sizeDelta.y : 249.27f;

        var layoutElem = GetComponent<LayoutElement>();
        if (layoutElem == null)
        {
            layoutElem = gameObject.AddComponent<LayoutElement>();
        }
        layoutElem.preferredWidth = width;
        layoutElem.preferredHeight = height;
        layoutElem.minHeight = height;
    }

    public void Bind(SystemMailData mail, Action<SystemMailData> onSelect, bool selected)
    {
        AutoFindReferences();

        Data = mail;
        onSelectCallback = onSelect;
        IsSelected = selected;

        if (mail == null)
        {
            gameObject.SetActive(false);
            return;
        }

        if (titleText != null)
        {
            titleText.text = mail.Title;
            titleText.overflowMode = TextOverflowModes.Ellipsis;
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 24f;
            titleText.fontSizeMax = 52f;
            titleText.enableWordWrapping = false;
            titleText.color = Color.white;
        }

        if (senderText != null)
        {
            senderText.text = string.IsNullOrWhiteSpace(mail.SenderName)
                ? "Hội Đồng Veyra"
                : $"Từ: {mail.SenderName}";
            senderText.overflowMode = TextOverflowModes.Ellipsis;
        }

        if (typeText != null)
        {
            typeText.text = mail.GetCategoryDisplayLabel();
        }

        if (typeBadgeImage != null)
        {
            typeBadgeImage.color = mail.GetCategoryBadgeColor();
        }

        if (stateText != null)
        {
            stateText.text = mail.GetStateDisplayLabel();
            if (mail.HasUnclaimedRewards)
            {
                stateText.color = ColorStateUnclaimed;
            }
            else if (!mail.IsRead)
            {
                stateText.color = ColorStateUnread;
            }
            else
            {
                stateText.color = ColorStateReadOrClaimed;
            }
        }

        ApplySelectionVisual(selected);

        if (clickButton != null)
        {
            clickButton.onClick.RemoveAllListeners();
            clickButton.onClick.AddListener(HandleClicked);
        }
    }

    public void SetSelected(bool selected)
    {
        IsSelected = selected;
        ApplySelectionVisual(selected);
    }

    private void ApplySelectionVisual(bool selected)
    {
        bool needsAttention = Data != null && Data.NeedsAttention;

        if (backgroundImage != null)
        {
            if (selected)
            {
                backgroundImage.color = ColorCardSelected;
            }
            else
            {
                backgroundImage.color = needsAttention ? ColorCardUnread : ColorCardRead;
            }
        }

        transform.localScale = selected ? new Vector3(1.015f, 1.015f, 1f) : Vector3.one;
    }

    private void HandleClicked()
    {
        if (Data != null)
        {
            onSelectCallback?.Invoke(Data);
        }
    }
}
