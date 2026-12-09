using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Ô hiển thị một món trang bị trong lưới kho của PanelEquipment (prefab ItemEquipment.prefab).
/// Phẩm chất thể hiện qua màu sắc nền (backgroundImage); hỗ trợ hiển thị cấp cường hóa (+L),
/// nhãn tên nhân vật đang mặc (ownerBadgeRoot) và Border chọn (selectedIndicator).
/// </summary>
public class EquipmentSlotItemView : MonoBehaviour
{
    [Header("── Tham Chiếu UI (Tùy chọn gán Inspector) ─────────")]
    [Tooltip("Image nền ở GameObject gốc của ItemEquipment.prefab — đổi màu theo Phẩm chất trang bị (để trống sẽ tự lấy Image trên root).")]
    [SerializeField] private Image backgroundImage;
    [Tooltip("Image hiển thị icon trang bị (child 'Image' trong ItemEquipment.prefab). Để trống sẽ tự tìm child Image không chứa Text.")]
    [SerializeField] private Image iconImage;
    [Tooltip("TextMeshProUGUI hiển thị cấp cường hóa +Level (child 'Text (TMP)' trực tiếp trong ItemEquipment.prefab). Để trống sẽ tự tìm.")]
    [SerializeField] private TextMeshProUGUI enhanceLevelText;
    [Tooltip("Component Button để bấm chọn ô trang bị (trên root ItemEquipment.prefab). Để trống sẽ tự lấy Button trên root.")]
    [SerializeField] private Button clickButton;
    [Tooltip("GameObject viền/hiệu ứng highlight khi ô trang bị đang được chọn (child 'Border' trong ItemEquipment.prefab).")]
    [SerializeField] private GameObject selectedIndicator = null;

    [Header("── Nhãn Nhân Vật Đang Mặc ──────────────────────")]
    [Tooltip("GameObject khung nhãn tên nhân vật đang mặc (child 'Image' có chứa Text (TMP) ở góc trên ItemEquipment.prefab). Tự động bật khi trang bị đã có người mặc.")]
    [SerializeField] private GameObject ownerBadgeRoot = null;
    [Tooltip("TextMeshProUGUI hiển thị tên nhân vật đang mặc bên trong nhãn (vd: Image/Text (TMP)).")]
    [SerializeField] private TextMeshProUGUI ownerNameText = null;

    public EquipmentDisplayData Data { get; private set; }
    public bool IsSelected { get; private set; }
    public Button ClickButton => clickButton;
    private Action<EquipmentDisplayData> onSelectCallback;

    private void Awake()
    {
        AutoFindReferences();
    }

    public void AutoFindReferences()
    {
        if (backgroundImage == null) backgroundImage = GetComponent<Image>();
        if (clickButton == null) clickButton = GetComponent<Button>() ?? GetComponentInChildren<Button>(true);

        if (selectedIndicator == null)
        {
            var b = transform.Find("Border");
            if (b != null) selectedIndicator = b.gameObject;
        }

        // Tìm nhãn chủ sở hữu (child có Image + TextMeshProUGUI con)
        if (ownerBadgeRoot == null)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child.GetComponent<Image>() == null) continue;
                var nestedTmp = child.GetComponentInChildren<TextMeshProUGUI>(true);
                if (nestedTmp != null)
                {
                    ownerBadgeRoot = child.gameObject;
                    if (ownerNameText == null) ownerNameText = nestedTmp;
                    break;
                }
            }
        }
        else if (ownerNameText == null)
        {
            ownerNameText = ownerBadgeRoot.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (ownerBadgeRoot == null && ownerNameText != null)
        {
            ownerBadgeRoot = ownerNameText.transform.parent != null && ownerNameText.transform.parent != transform
                ? ownerNameText.transform.parent.gameObject
                : ownerNameText.gameObject;
        }

        // Không để nhãn nhân vật chắn click vào ItemEquipment
        if (ownerBadgeRoot != null)
        {
            foreach (var g in ownerBadgeRoot.GetComponentsInChildren<Graphic>(true))
            {
                g.raycastTarget = false;
            }
        }

        // Tìm Level Text là child TextMeshProUGUI trực tiếp của root (tránh nhầm ownerNameText)
        if (enhanceLevelText == null)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                var tmp = transform.GetChild(i).GetComponent<TextMeshProUGUI>();
                if (tmp != null && tmp != ownerNameText)
                {
                    enhanceLevelText = tmp;
                    break;
                }
            }
        }

        // Tìm Icon là child Image trực tiếp không chứa Text (tránh nhầm ownerBadgeRoot và Border)
        if (iconImage == null)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child.gameObject == ownerBadgeRoot || child.gameObject == selectedIndicator) continue;
                var img = child.GetComponent<Image>();
                if (img != null && child.GetComponentInChildren<TextMeshProUGUI>(true) == null)
                {
                    iconImage = img;
                    break;
                }
            }
        }
    }

    public void Bind(EquipmentDisplayData data, Action<EquipmentDisplayData> onSelect, bool selected = false)
    {
        AutoFindReferences();

        Data = data;
        onSelectCallback = onSelect;
        SetSelected(selected);

        if (data == null)
        {
            if (backgroundImage != null) backgroundImage.color = Color.white;
            if (iconImage != null) iconImage.enabled = false;
            if (enhanceLevelText != null) enhanceLevelText.text = "";
            UpdateOwnerBadge(false, "");
            return;
        }

        if (backgroundImage != null)
        {
            backgroundImage.color = data.RarityColor;
        }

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

        if (enhanceLevelText != null)
        {
            enhanceLevelText.text = data.EnhanceLevel > 0 ? data.FormattedLevel : "";
            enhanceLevelText.enabled = data.EnhanceLevel > 0;
        }

        bool hasOwner = data.IsEquipped && !string.IsNullOrEmpty(data.EquippedHeroName);
        UpdateOwnerBadge(hasOwner, data.EquippedHeroName);

        if (clickButton != null)
        {
            clickButton.onClick.RemoveAllListeners();
            clickButton.onClick.AddListener(HandleClick);
        }
    }

    private void UpdateOwnerBadge(bool visible, string heroName)
    {
        if (ownerBadgeRoot != null)
        {
            ownerBadgeRoot.SetActive(visible);
        }
        if (ownerNameText != null)
        {
            ownerNameText.text = visible ? heroName : "";
            if (ownerBadgeRoot == null)
            {
                ownerNameText.gameObject.SetActive(visible);
            }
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
            transform.localScale = selected ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;
        }
    }

    private void HandleClick()
    {
        if (Data != null) onSelectCallback?.Invoke(Data);
    }
}
