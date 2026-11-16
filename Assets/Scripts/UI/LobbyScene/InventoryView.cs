using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View / UI Controller] Quản lý toàn bộ giao diện Túi Đồ (PanelInventory).
/// <para>
/// Thiết kế tinh gọn theo mẫu giao diện:
/// 1. Hiển thị toàn bộ vật phẩm có trong kho đồ.
/// 2. Phẩm chất hiển thị trực quan qua màu sắc của khung ô vật phẩm (InventoryItemSlotView).
/// 3. Bảng chi tiết bên phải hiển thị Icon, Số lượng, Tên thuần và Mô tả chi tiết.
/// 4. Không hiển thị chữ Loại hay Phẩm chất dư thừa.
/// </para>
/// </summary>
public class InventoryView : MonoBehaviour
{
    [Header("── Danh Sách Ô Vật Phẩm (Grid Container) ────────────")]
    [Tooltip("Content của ScrollView trong Panel Inventory (nơi chứa các ô Item)")]
    [SerializeField] private RectTransform contentContainer;

    [Tooltip("Prefab hoặc GameObject mẫu Item")]
    [SerializeField] private GameObject itemPrefab;

    [Header("── Bảng Chi Tiết Vật Phẩm (Right Detail Panel) ──────")]
    [Tooltip("Gốc panel thông tin chi tiết (Image bên phải)")]
    [SerializeField] private GameObject detailPanelRoot;

    [Tooltip("Ảnh minh họa lớn của vật phẩm")]
    [SerializeField] private Image detailIconImage;

    [Tooltip("Text hiển thị số lượng vật phẩm trong ô xem trước bảng chi tiết")]
    [SerializeField] private TextMeshProUGUI detailQuantityText;

    [Tooltip("Tên vật phẩm")]
    [SerializeField] private TextMeshProUGUI detailNameText;

    [Tooltip("Mô tả công dụng và nguồn gốc")]
    [SerializeField] private TextMeshProUGUI detailDescText;

    [Header("── Bộ Lọc Phân Loại (Tùy Chọn) ──────────────────────")]
    [Tooltip("Mặc định false: Hiển thị toàn bộ vật phẩm trong túi mà không lọc")]
    [SerializeField] private bool filterByType = false;

    [Tooltip("Loại ItemType cần lọc nếu bật filterByType")]
    [SerializeField] private ItemType targetItemType = ItemType.Consumable;

    [Tooltip("Container chứa các nút Tab phân loại trong NVarbar")]
    [SerializeField] private RectTransform tabsContainer;

    [Header("── Nút Điều Hướng (Navigation) ───────────────────────")]
    [Tooltip("Nút đóng / thoát PanelInventory")]
    [SerializeField] private Button closeButton;

    private ItemDisplayData selectedItem;
    private readonly List<InventoryItemSlotView> spawnedSlots = new List<InventoryItemSlotView>();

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

    private void OnEnable()
    {
        AutoFindReferences();

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(ClosePanel);
            closeButton.onClick.AddListener(ClosePanel);
        }

        // Lắng nghe dữ liệu túi đồ cập nhật thời gian thực
        if (InventoryService.Instance != null)
        {
            InventoryService.Instance.OnInventoryChanged -= HandleInventoryChanged;
            InventoryService.Instance.OnInventoryChanged += HandleInventoryChanged;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnInventoryUpdated -= HandlePlayerDataInventoryUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated += HandlePlayerDataInventoryUpdated;
        }

        SetupTabs();
        RefreshInventory();
    }

    private void OnDisable()
    {
        if (InventoryService.Instance != null)
        {
            InventoryService.Instance.OnInventoryChanged -= HandleInventoryChanged;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnInventoryUpdated -= HandlePlayerDataInventoryUpdated;
        }
    }

    private void HandleInventoryChanged()
    {
        RefreshInventory();
    }

    private void HandlePlayerDataInventoryUpdated(PlayerInventoryDocument doc)
    {
        RefreshInventory();
    }

    /// <summary>
    /// Tự động dò tìm các đối tượng con theo cấu trúc phân cấp nếu chưa kéo vào Inspector.
    /// </summary>
    public void AutoFindReferences()
    {
        // 1. Tìm Content Container (Inventory -> Scroll View -> Viewport -> Content)
        if (contentContainer == null)
        {
            var invTransform = transform.Find("Inventory");
            if (invTransform != null)
            {
                var scroll = invTransform.GetComponentInChildren<ScrollRect>(true);
                if (scroll != null && scroll.content != null)
                {
                    contentContainer = scroll.content;
                }
            }
        }

        // 2. Tìm Item Template / Prefab
        if (itemPrefab == null && contentContainer != null)
        {
            var template = contentContainer.Find("Item");
            if (template != null)
            {
                itemPrefab = template.gameObject;
                itemPrefab.SetActive(false); // Ẩn bản mẫu gốc
            }
        }

        if (itemPrefab == null)
        {
            itemPrefab = Resources.Load<GameObject>("Prefabs/UI/Item");
#if UNITY_EDITOR
            if (itemPrefab == null)
            {
                itemPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Item.prefab");
            }
#endif
        }

        // 3. Tìm Detail Panel (Image bên phải)
        if (detailPanelRoot == null)
        {
            var detailTransform = transform.Find("Image");
            if (detailTransform != null)
            {
                detailPanelRoot = detailTransform.gameObject;
            }
        }

        if (detailPanelRoot != null)
        {
            // Icon lớn
            if (detailIconImage == null)
            {
                var iconT = detailPanelRoot.transform.Find("Image");
                if (iconT != null) detailIconImage = iconT.GetComponent<Image>();
            }

            // Text số lượng trong ô xem trước bên detail
            if (detailQuantityText == null && detailIconImage != null)
            {
                detailQuantityText = detailIconImage.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            // Tên vật phẩm
            if (detailNameText == null)
            {
                var nameT = detailPanelRoot.transform.Find("Text (TMP)");
                if (nameT != null) detailNameText = nameT.GetComponent<TextMeshProUGUI>();
            }

            // Mô tả công dụng trong Scroll View của detailPanelRoot
            if (detailDescText == null)
            {
                var scrollTransform = detailPanelRoot.transform.Find("Scroll View");
                if (scrollTransform != null)
                {
                    detailDescText = scrollTransform.GetComponentInChildren<TextMeshProUGUI>(true);
                }

                // Failsafe nếu Scroll View nằm ở cấp khác
                if (detailDescText == null)
                {
                    var allTmps = detailPanelRoot.GetComponentsInChildren<TextMeshProUGUI>(true);
                    foreach (var t in allTmps)
                    {
                        if (t != detailNameText && t != detailQuantityText)
                        {
                            detailDescText = t;
                            break;
                        }
                    }
                }
            }
        }

        // 4. Tìm Nút Đóng (Button direct child của PanelInventory)
        if (closeButton == null)
        {
            var btnT = transform.Find("Button");
            if (btnT != null)
            {
                closeButton = btnT.GetComponent<Button>();
            }
            if (closeButton == null)
            {
                var nvar = transform.Find("NVarbar");
                if (nvar != null)
                {
                    closeButton = nvar.GetComponentInChildren<Button>(true);
                }
            }
        }

        // 5. Tìm Tabs Container trong NVarbar
        if (tabsContainer == null)
        {
            var nvar = transform.Find("NVarbar");
            if (nvar != null)
            {
                var scroll = nvar.GetComponentInChildren<ScrollRect>(true);
                if (scroll != null && scroll.content != null)
                {
                    tabsContainer = scroll.content;
                }
            }
        }
    }

    /// <summary>
    /// Gán sự kiện cho các tab phân loại trong NVarbar (nếu có).
    /// </summary>
    private void SetupTabs()
    {
        if (tabsContainer == null) return;

        var tabButtons = tabsContainer.GetComponentsInChildren<Button>(true);
        foreach (var btn in tabButtons)
        {
            if (btn == null) continue;
            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            string label = tmp != null ? tmp.text : btn.gameObject.name;

            btn.onClick.RemoveAllListeners();

            if (label.IndexOf("Tất cả", StringComparison.OrdinalIgnoreCase) >= 0 || label.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                btn.onClick.AddListener(() => SetFilterAll());
            }
            else if (label.IndexOf("Vật phẩm", StringComparison.OrdinalIgnoreCase) >= 0 || label.IndexOf("Tiêu hao", StringComparison.OrdinalIgnoreCase) >= 0 || label.Equals("Consumable", StringComparison.OrdinalIgnoreCase))
            {
                btn.onClick.AddListener(() => SetFilterType(ItemType.Consumable));
            }
            else if (label.IndexOf("Nguyên liệu", StringComparison.OrdinalIgnoreCase) >= 0 || label.Equals("Material", StringComparison.OrdinalIgnoreCase))
            {
                btn.onClick.AddListener(() => SetFilterType(ItemType.Material));
            }
            else if (label.IndexOf("Trang bị", StringComparison.OrdinalIgnoreCase) >= 0 || label.Equals("Equipment", StringComparison.OrdinalIgnoreCase))
            {
                btn.onClick.AddListener(() => SetFilterType(ItemType.Equipment));
            }
            else if (label.IndexOf("Mảnh", StringComparison.OrdinalIgnoreCase) >= 0 || label.Equals("Shard", StringComparison.OrdinalIgnoreCase))
            {
                btn.onClick.AddListener(() => SetFilterType(ItemType.Shard));
            }
            else if (label.IndexOf("Vé", StringComparison.OrdinalIgnoreCase) >= 0 || label.Equals("Ticket", StringComparison.OrdinalIgnoreCase))
            {
                btn.onClick.AddListener(() => SetFilterType(ItemType.Ticket));
            }
            else
            {
                // Mặc định hiện tất cả
                btn.onClick.AddListener(() => SetFilterAll());
            }
        }
    }

    /// <summary>
    /// Chuyển bộ lọc hiển thị theo một ItemType cụ thể.
    /// </summary>
    public void SetFilterType(ItemType type)
    {
        filterByType = true;
        targetItemType = type;
        RefreshInventory();
    }

    /// <summary>
    /// Hiển thị toàn bộ vật phẩm trong kho đồ mà không phân loại.
    /// </summary>
    public void SetFilterAll()
    {
        filterByType = false;
        RefreshInventory();
    }

    /// <summary>
    /// Nạp và làm mới toàn bộ danh sách vật phẩm lên giao diện.
    /// </summary>
    public void RefreshInventory()
    {
        AutoFindReferences();

        if (contentContainer == null || itemPrefab == null)
        {
            Debug.LogWarning("[InventoryView] contentContainer hoặc itemPrefab chưa sẵn sàng.");
            return;
        }

        // 1. Lấy danh sách vật phẩm từ InventoryService
        List<ItemDisplayData> items;
        if (filterByType)
        {
            items = InventoryService.Instance.GetOwnedItemsByType(targetItemType);
        }
        else
        {
            items = InventoryService.Instance.GetAllOwnedItems();
        }

        Debug.Log($"[InventoryView] Nạp {items.Count} vật phẩm (Bộ lọc: {(filterByType ? targetItemType.ToString() : "Tất cả")})");

        // 2. Ẩn template gốc nếu nằm trong contentContainer
        if (itemPrefab.transform.IsChildOf(contentContainer))
        {
            itemPrefab.SetActive(false);
        }

        // 3. Tái sử dụng hoặc sinh mới các slot
        spawnedSlots.Clear();
        int activeIndex = 0;

        for (int i = 0; i < contentContainer.childCount; i++)
        {
            Transform child = contentContainer.GetChild(i);
            if (child.gameObject == itemPrefab) continue;

            var slot = child.GetComponent<InventoryItemSlotView>() 
                    ?? child.gameObject.AddComponent<InventoryItemSlotView>();

            if (activeIndex < items.Count)
            {
                child.gameObject.SetActive(true);
                var itemData = items[activeIndex];
                bool isSelected = selectedItem != null && selectedItem.ItemId == itemData.ItemId;
                slot.Bind(itemData, HandleSelectItem, isSelected);
                spawnedSlots.Add(slot);
                activeIndex++;
            }
            else
            {
                child.gameObject.SetActive(false);
            }
        }

        // Nếu còn thiếu thì sinh thêm
        while (activeIndex < items.Count)
        {
            var newGo = Instantiate(itemPrefab, contentContainer);
            newGo.name = $"ItemSlot_{activeIndex}";
            newGo.SetActive(true);

            var slot = newGo.GetComponent<InventoryItemSlotView>() 
                    ?? newGo.gameObject.AddComponent<InventoryItemSlotView>();

            var itemData = items[activeIndex];
            bool isSelected = selectedItem != null && selectedItem.ItemId == itemData.ItemId;
            slot.Bind(itemData, HandleSelectItem, isSelected);
            spawnedSlots.Add(slot);
            activeIndex++;
        }

        // 4. Tự động chọn vật phẩm đầu tiên
        if (items.Count > 0)
        {
            if (selectedItem == null || !items.Exists(it => it.ItemId == selectedItem.ItemId))
            {
                selectedItem = items[0];
            }
            HandleSelectItem(selectedItem);
        }
        else
        {
            selectedItem = null;
            ClearItemDetail();
        }
    }

    private void HandleSelectItem(ItemDisplayData item)
    {
        selectedItem = item;
        DisplayItemDetail(item);

        // Cập nhật trạng thái viền chọn cho các ô
        foreach (var slot in spawnedSlots)
        {
            if (slot != null && slot.Data != null)
            {
                slot.SetSelected(item != null && slot.Data.ItemId == item.ItemId);
            }
        }
    }

    /// <summary>
    /// Hiển thị thông tin chi tiết của vật phẩm lên bảng Detail bên phải (khớp mẫu giao diện).
    /// </summary>
    public void DisplayItemDetail(ItemDisplayData item)
    {
        if (item == null)
        {
            ClearItemDetail();
            return;
        }

        if (detailPanelRoot != null && !detailPanelRoot.activeSelf)
        {
            detailPanelRoot.SetActive(true);
        }

        // 1. Icon vật phẩm
        if (detailIconImage != null)
        {
            if (item.Icon != null)
            {
                detailIconImage.sprite = item.Icon;
                detailIconImage.preserveAspect = true;
                detailIconImage.color = Color.white;
                detailIconImage.enabled = true;
            }
            else
            {
                detailIconImage.enabled = false;
            }
        }

        // 2. Số lượng trong ô xem trước bên detail
        if (detailQuantityText != null)
        {
            detailQuantityText.text = item.Quantity > 0 ? item.Quantity.ToString("N0") : "0";
            detailQuantityText.enabled = true;
        }

        // 3. Tên vật phẩm (hiển thị thuần túy trong nút/banner tím)
        if (detailNameText != null)
        {
            detailNameText.text = item.ItemName;
        }

        // 4. Mô tả công dụng trong Scroll View
        if (detailDescText != null)
        {
            detailDescText.text = item.Description;
        }
    }

    public void ClearItemDetail()
    {
        if (detailIconImage != null) detailIconImage.enabled = false;
        if (detailQuantityText != null) detailQuantityText.text = "";
        if (detailNameText != null) detailNameText.text = "";
        if (detailDescText != null) detailDescText.text = "";
    }

    public void ClosePanel()
    {
        gameObject.SetActive(false);
    }
}
