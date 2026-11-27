using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Hiển thị một ô phần thưởng đính kèm (Reward.prefab) trong thanh cuộn ngang của PanelLetter.
/// Cấu trúc Reward.prefab:
/// - Root (Reward): Image khung viền (150x150)
/// - Con 1 (Image): Ảnh Icon vật phẩm / tiền tệ (150x150)
/// - Con 2 (Image): Thanh nền tối phía dưới chứa Text (TMP) số lượng
/// </summary>
public class MailRewardSlotView : MonoBehaviour
{
    [Header("── Tham Chiếu UI (Tự động tìm nếu để trống) ────────")]
    [SerializeField] private Image frameImage;
    [SerializeField] private Image iconImage;
    [SerializeField] private TextMeshProUGUI quantityText;

    private static readonly Color ColorCommon = new Color(0.85f, 0.85f, 0.85f, 1f);
    private static readonly Color ColorRare = new Color(0.25f, 0.65f, 1f, 1f);
    private static readonly Color ColorEpic = new Color(0.72f, 0.35f, 1f, 1f);
    private static readonly Color ColorLegendary = new Color(1f, 0.75f, 0.1f, 1f);
    private static readonly Color ColorMythic = new Color(1f, 0.22f, 0.35f, 1f);

    public Sprite InitialIconSprite { get; private set; }
    public MailRewardSlotDisplayData Data { get; private set; }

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
        if (frameImage == null)
        {
            frameImage = GetComponent<Image>();
        }

        if (quantityText == null)
        {
            quantityText = GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (iconImage == null)
        {
            Image[] images = GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                var img = images[i];
                if (img == null || img.gameObject == gameObject) continue;
                if (img.GetComponentInChildren<TextMeshProUGUI>(true) != null) continue;
                iconImage = img;
                break;
            }
        }

        if (InitialIconSprite == null && iconImage != null && iconImage.sprite != null)
        {
            InitialIconSprite = iconImage.sprite;
        }

        var layoutElem = GetComponent<LayoutElement>();
        if (layoutElem == null)
        {
            layoutElem = gameObject.AddComponent<LayoutElement>();
        }
        layoutElem.preferredWidth = 150f;
        layoutElem.preferredHeight = 150f;
        layoutElem.minWidth = 150f;
        layoutElem.minHeight = 150f;
    }

    public void Bind(MailRewardSlotDisplayData data)
    {
        AutoFindReferences();
        Data = data;

        if (data == null)
        {
            gameObject.SetActive(false);
            return;
        }

        Color rarityColor = GetRarityColor(data.Rarity);
        float dimFactor = data.IsClaimed ? 0.55f : 1f;

        if (frameImage != null)
        {
            frameImage.color = new Color(
                rarityColor.r * dimFactor,
                rarityColor.g * dimFactor,
                rarityColor.b * dimFactor,
                1f);
        }

        if (iconImage != null)
        {
            Sprite targetSprite = data.Icon != null ? data.Icon : InitialIconSprite;
            if (targetSprite != null)
            {
                iconImage.sprite = targetSprite;
                iconImage.preserveAspect = true;
                iconImage.color = data.IsClaimed
                    ? new Color(0.6f, 0.6f, 0.6f, 0.85f)
                    : Color.white;
                iconImage.enabled = true;
            }
            else
            {
                iconImage.enabled = false;
            }
        }

        if (quantityText != null)
        {
            string formattedQty = PlayerWalletDocument.FormatCurrency(data.Quantity);
            quantityText.text = formattedQty;
            quantityText.color = data.IsClaimed
                ? new Color(0.75f, 0.95f, 0.78f, 0.9f)
                : Color.white;
        }
    }

    private static Color GetRarityColor(ItemRarity rarity)
    {
        switch (rarity)
        {
            case ItemRarity.Common:    return ColorCommon;
            case ItemRarity.Rare:      return ColorRare;
            case ItemRarity.Epic:      return ColorEpic;
            case ItemRarity.Legendary: return ColorLegendary;
            case ItemRarity.Mythic:    return ColorMythic;
            default:                   return ColorCommon;
        }
    }
}
