using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Hiển thị thuần túy một ô Tướng trong ObtainableHeroes (chỉ đổi ảnh Avatar và tên Tướng, không gắn Button).
/// </summary>
public class GachaObtainableHeroCardView : MonoBehaviour
{
    [Header("── Tham Chiếu UI Thẻ Tướng (Chỉ Hiển Thị) ─────")]
    [SerializeField] private Image avatarImage;
    [SerializeField] private TextMeshProUGUI heroNameText;

    public HeroDisplayData Data { get; private set; }

    private void Awake()
    {
        AutoFindReferences();
    }

    public void AutoFindReferences()
    {
        if (avatarImage == null)
        {
            Transform avatarTr = transform.Find("Mask/Avatar") ?? transform.Find("Avatar");
            if (avatarTr != null) avatarImage = avatarTr.GetComponent<Image>();
        }

        if (heroNameText == null)
        {
            Transform labelTr = transform.Find("Label/Text (TMP)") ?? transform.Find("Label");
            if (labelTr != null)
            {
                heroNameText = labelTr.GetComponentInChildren<TextMeshProUGUI>(true);
            }
            if (heroNameText == null)
            {
                heroNameText = GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }
    }

    public void Bind(HeroDisplayData hero, GachaUiSpriteConfig spriteConfig)
    {
        AutoFindReferences();
        Data = hero;

        if (hero == null) return;

        if (avatarImage != null)
        {
            Sprite portrait = hero.Avatar != null ? hero.Avatar : hero.FullBodyImage;
            avatarImage.sprite = portrait;
            avatarImage.enabled = portrait != null;
            avatarImage.color = Color.white;
        }

        if (heroNameText != null)
        {
            spriteConfig?.EnsureFontSupportsText(heroNameText, hero.HeroName);
            heroNameText.text = hero.HeroName;
            heroNameText.overflowMode = TextOverflowModes.Ellipsis;
        }
    }
}
