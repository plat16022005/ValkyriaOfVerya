using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Quản lý hiển thị cho từng thẻ Tướng (CharacterSelect Prefab) trong ScrollView của PanelLevelUpHero.
/// </summary>
public class CharacterSelectView : MonoBehaviour
{
    [Header("── UI References ───────────────────────────────")]
    [Tooltip("Ảnh đại diện nhân vật (SelectCharacter/CharacterAvatar)")]
    [SerializeField] private Image avatarImage;

    [Tooltip("Khung viền nhân vật (Border)")]
    [SerializeField] private Image borderImage;

    [Tooltip("Nút nhấn chọn nhân vật (SelectCharacter Button)")]
    [SerializeField] private Button selectButton;

    [Header("── Selection Visuals ───────────────────────────")]
    [Tooltip("Màu viền khi được chọn (màu vàng kim)")]
    [SerializeField] private Color selectedBorderColor = new Color(1f, 0.85f, 0.2f, 1f);

    [Tooltip("Màu viền bình thường")]
    [SerializeField] private Color defaultBorderColor = Color.white;

    [Tooltip("Tỉ lệ phóng to khi được chọn")]
    [SerializeField] private Vector3 selectedScale = new Vector3(1.05f, 1.05f, 1f);

    public HeroDisplayData Data { get; private set; }
    public Button SelectButton => selectButton;
    private Action<HeroDisplayData> onSelectCallback;
    private bool isSelected;

    private void Awake()
    {
        AutoFindReferences();
    }

    /// <summary>
    /// Tự động tìm kiếm các component trong hierarchy của CharacterSelect Prefab.
    /// </summary>
    public void AutoFindReferences()
    {
        if (avatarImage == null)
        {
            var t = transform.Find("SelectCharacter/CharacterAvatar") ?? transform.Find("CharacterAvatar");
            if (t != null) avatarImage = t.GetComponent<Image>();
            if (avatarImage == null)
            {
                foreach (var img in GetComponentsInChildren<Image>(true))
                {
                    if (img.gameObject.name.Equals("CharacterAvatar", StringComparison.OrdinalIgnoreCase))
                    {
                        avatarImage = img;
                        break;
                    }
                }
            }
        }

        if (borderImage == null)
        {
            var t = transform.Find("Border");
            if (t != null) borderImage = t.GetComponent<Image>();
        }

        if (selectButton == null)
        {
            selectButton = GetComponentInChildren<Button>(true);
        }
    }

    /// <summary>
    /// Gán dữ liệu Tướng và đăng ký sự kiện click chọn.
    /// </summary>
    public void Bind(HeroDisplayData data, Action<HeroDisplayData> onSelect)
    {
        AutoFindReferences();

        Data = data;
        onSelectCallback = onSelect;

        if (avatarImage != null && data != null && data.Avatar != null)
        {
            avatarImage.sprite = data.Avatar;
            avatarImage.enabled = true;
        }

        if (selectButton != null)
        {
            selectButton.onClick.RemoveAllListeners();
            selectButton.onClick.AddListener(HandleClicked);
        }
    }

    private void HandleClicked()
    {
        if (Data != null)
        {
            onSelectCallback?.Invoke(Data);
        }
    }

    /// <summary>
    /// Cập nhật hiển thị trạng thái được chọn (viền vàng, scale nhẹ).
    /// </summary>
    public void SetSelected(bool selected)
    {
        isSelected = selected;

        if (borderImage != null)
        {
            borderImage.color = isSelected ? selectedBorderColor : defaultBorderColor;
        }

        transform.localScale = isSelected ? selectedScale : Vector3.one;
    }
}

