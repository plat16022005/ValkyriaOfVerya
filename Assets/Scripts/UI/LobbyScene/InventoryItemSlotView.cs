using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Quản lý hiển thị của một ô Vật phẩm (Item Slot) trong danh sách ScrollView của PanelInventory.
/// <para>Phẩm chất (Rarity) được thể hiện trực quan thông qua màu sắc của khung viền ô vật phẩm.</para>
/// </summary>
public class InventoryItemSlotView : MonoBehaviour
{
    [Header("── Tham Chiếu UI (Tùy chọn gán Inspector) ─────────")]
    [Tooltip("Khung viền / Nền của ô vật phẩm (sẽ đổi màu theo Phẩm chất)")]
    [SerializeField] private Image frameImage;

    [Tooltip("Ảnh Icon vật phẩm")]
    [SerializeField] private Image iconImage;

    [Tooltip("Text hiển thị số lượng vật phẩm")]
    [SerializeField] private TextMeshProUGUI quantityText;

    [Tooltip("Nút bấm chọn ô vật phẩm")]
    [SerializeField] private Button clickButton;

    [Tooltip("Khung viền / Chỉ báo khi ô được chọn (Tùy chọn)")]
    [SerializeField] private GameObject selectedIndicator;

    [Header("── Bảng Màu Phẩm Chất (Rarity Colors) ──────────────")]
    [Tooltip("Màu phẩm chất Phổ thông (Common / N) - Trắng Bạc")]
    [SerializeField] private Color colorCommon = new Color(0.85f, 0.85f, 0.85f, 1f);

    [Tooltip("Màu phẩm chất Hiếm (Rare / R) - Xanh Lam")]
    [SerializeField] private Color colorRare = new Color(0.25f, 0.65f, 1f, 1f);

    [Tooltip("Màu phẩm chất Sử Thi (Epic / SR) - Tím")]
    [SerializeField] private Color colorEpic = new Color(0.72f, 0.35f, 1f, 1f);

    [Tooltip("Màu phẩm chất Huyền Thoại (Legendary / SSR) - Vàng Kim")]
    [SerializeField] private Color colorLegendary = new Color(1f, 0.75f, 0.1f, 1f);

    [Tooltip("Màu phẩm chất Thần Thoại (Mythic / UR) - Đỏ")]
    [SerializeField] private Color colorMythic = new Color(1f, 0.22f, 0.35f, 1f);

    public ItemDisplayData Data { get; private set; }
    public bool IsSelected { get; private set; }
    public Button ClickButton => clickButton;
    private Action<ItemDisplayData> onSelectCallback;

    private void Awake()
    {
        AutoFindReferences();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        AutoFindReferences();
    }

    private void Reset()
    {
        AutoFindReferences();
    }
#endif

    /// <summary>
    /// Tự động tìm kiếm các component nếu chưa gán Inspector.
    /// </summary>
    public void AutoFindReferences()
    {
        if (frameImage == null)
        {
            // Frame chính là Image nằm ở root của Item
            frameImage = GetComponent<Image>();
        }

        if (clickButton == null)
        {
            clickButton = GetComponent<Button>() ?? GetComponentInChildren<Button>(true);
        }

        if (quantityText == null)
        {
            quantityText = GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (iconImage == null)
        {
            // Trong prefab Item: Root có Image nền (frameImage), con thứ nhất là Icon 200x200, con thứ 2 là badge có TMP
            var images = GetComponentsInChildren<Image>(true);
            foreach (var img in images)
            {
                if (img.gameObject == gameObject) continue; // Bỏ qua Image của root
                if (img.GetComponentInChildren<TextMeshProUGUI>(true) != null) continue; // Bỏ qua badge số lượng
                iconImage = img;
                break;
            }
        }
    }

    /// <summary>
    /// Nạp dữ liệu vật phẩm và hiển thị màu sắc theo Phẩm chất (Rarity).
    /// </summary>
    public void Bind(ItemDisplayData data, Action<ItemDisplayData> onSelect, bool selected = false)
    {
        AutoFindReferences();

        Data = data;
        onSelectCallback = onSelect;
        SetSelected(selected);

        if (data == null)
        {
            if (iconImage != null) iconImage.enabled = false;
            if (quantityText != null) quantityText.text = "";
            if (frameImage != null) frameImage.color = colorCommon;
            return;
        }

        // 1. Đổi màu Khung viền (frameImage) theo Phẩm chất (Rarity)
        if (frameImage != null)
        {
            frameImage.color = GetRarityColor(data.Rarity);
        }

        // 2. Cập nhật icon
        if (iconImage != null)
        {
            if (data.Icon != null)
            {
                iconImage.sprite = data.Icon;
                iconImage.preserveAspect = true;
                iconImage.color = Color.white;
                iconImage.enabled = true;
            }
            else
            {
                iconImage.enabled = false;
            }
        }

        // 3. Cập nhật số lượng
        if (quantityText != null)
        {
            if (data.Quantity > 0)
            {
                quantityText.text = data.Quantity > 1 ? data.Quantity.ToString("N0") : (data.Type == ItemType.Equipment ? "" : "1");
                quantityText.enabled = true;
            }
            else
            {
                quantityText.text = "0";
            }
        }

        // 4. Đăng ký sự kiện click
        if (clickButton != null)
        {
            clickButton.onClick.RemoveAllListeners();
            clickButton.onClick.AddListener(HandleClicked);
        }
    }

    /// <summary>
    /// Lấy mã màu tương ứng với từng bậc Phẩm chất.
    /// </summary>
    public Color GetRarityColor(ItemRarity rarity)
    {
        switch (rarity)
        {
            case ItemRarity.Common: return colorCommon;
            case ItemRarity.Rare: return colorRare;
            case ItemRarity.Epic: return colorEpic;
            case ItemRarity.Legendary: return colorLegendary;
            case ItemRarity.Mythic: return colorMythic;
            default: return colorCommon;
        }
    }

    public void SetSelected(bool selected)
    {
        IsSelected = selected;
        if (selectedIndicator != null)
        {
            selectedIndicator.SetActive(selected);
        }
        else
        {
            // Hiệu ứng scale nhẹ khi được chọn
            transform.localScale = selected ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;
        }
    }

    private void HandleClicked()
    {
        if (Data != null)
        {
            onSelectCallback?.Invoke(Data);
        }
    }
}
