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

    [Tooltip("Container gốc chứa các panel theo loại (Material, Ticket, Shard...)")]
    [SerializeField] private Transform panelsContainer;

    [Header("── Nút Điều Hướng (Navigation) ───────────────────────")]
    [Tooltip("Nút đóng / thoát PanelInventory")]
    [SerializeField] private Button closeButton;

    private class TypePanelBinding
    {
        public ItemType Type;
        public GameObject Root;
        public ScrollRect ScrollRect;
        public RectTransform Content;
        public GameObject LocalTemplate;
    }

    private class TabButtonBinding
    {
        public Button Button;
        public Image Image;
        public TextMeshProUGUI Label;
        public Color BaseImageColor;
        public Color BaseTextColor;
        public bool IsAllTab;
        public ItemType FilterType;
    }

    private ItemDisplayData selectedItem;
    private readonly List<InventoryItemSlotView> spawnedSlots = new List<InventoryItemSlotView>();
    private readonly Dictionary<ItemType, TypePanelBinding> typePanels = new Dictionary<ItemType, TypePanelBinding>();
    private readonly List<TabButtonBinding> tabBindings = new List<TabButtonBinding>();
    private readonly Dictionary<Button, (Color imgColor, Color txtColor)> cachedTabBaseColors = new Dictionary<Button, (Color, Color)>();

    private bool hasLastTabState = false;
    private bool lastFilterByType = false;
    private ItemType lastTargetItemType = ItemType.Material;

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

        // 6. Tự động ánh xạ các panel con theo Type dưới Inventory (Material, Ticket, Shard...)
        DiscoverTypePanels();
    }

    private void DiscoverTypePanels()
    {
        typePanels.Clear();

        if (panelsContainer == null)
        {
            panelsContainer = transform.Find("Inventory");
        }

        if (panelsContainer == null) return;

        for (int i = 0; i < panelsContainer.childCount; i++)
        {
            Transform child = panelsContainer.GetChild(i);
            if (!TryParseItemType(child.name, out ItemType panelType)) continue;
            if (typePanels.ContainsKey(panelType)) continue;

            var scroll = child.GetComponentInChildren<ScrollRect>(true);
            RectTransform content = scroll != null ? scroll.content : null;
            if (content == null) continue;

            GameObject localTemplate = null;
            var templateTrans = content.Find("Item");
            if (templateTrans != null)
            {
                localTemplate = templateTrans.gameObject;
                if (Application.isPlaying)
                {
                    localTemplate.SetActive(false);
                }
            }

            typePanels[panelType] = new TypePanelBinding
            {
                Type = panelType,
                Root = child.gameObject,
                ScrollRect = scroll,
                Content = content,
                LocalTemplate = localTemplate
            };
        }
    }

    private static bool TryParseItemType(string rawLabel, out ItemType type)
    {
        type = ItemType.Material;
        if (string.IsNullOrEmpty(rawLabel)) return false;

        if (rawLabel.IndexOf("Vật phẩm", StringComparison.OrdinalIgnoreCase) >= 0 ||
            rawLabel.IndexOf("Tiêu hao", StringComparison.OrdinalIgnoreCase) >= 0 ||
            rawLabel.IndexOf("Consumable", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            type = ItemType.Consumable;
            return true;
        }

        if (rawLabel.IndexOf("Nguyên liệu", StringComparison.OrdinalIgnoreCase) >= 0 ||
            rawLabel.IndexOf("Material", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            type = ItemType.Material;
            return true;
        }

        if (rawLabel.IndexOf("Trang bị", StringComparison.OrdinalIgnoreCase) >= 0 ||
            rawLabel.IndexOf("Equipment", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            type = ItemType.Equipment;
            return true;
        }

        if (rawLabel.IndexOf("Mảnh", StringComparison.OrdinalIgnoreCase) >= 0 ||
            rawLabel.IndexOf("Shard", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            type = ItemType.Shard;
            return true;
        }

        if (rawLabel.IndexOf("Tiền tệ", StringComparison.OrdinalIgnoreCase) >= 0 ||
            rawLabel.IndexOf("Tiền", StringComparison.OrdinalIgnoreCase) >= 0 ||
            rawLabel.IndexOf("Currency", StringComparison.OrdinalIgnoreCase) >= 0 ||
            rawLabel.IndexOf("Vé", StringComparison.OrdinalIgnoreCase) >= 0 ||
            rawLabel.IndexOf("Ticket", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            type = ItemType.Ticket;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Gán sự kiện cho các tab phân loại trong NVarbar (nếu có).
    /// </summary>
    private void SetupTabs()
    {
        tabBindings.Clear();
        if (tabsContainer == null) return;

        var tabButtons = tabsContainer.GetComponentsInChildren<Button>(true);
        foreach (var btn in tabButtons)
        {
            if (btn == null) continue;
            var img = btn.GetComponent<Image>();
            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            string label = tmp != null ? tmp.text : btn.gameObject.name;

            if (!cachedTabBaseColors.ContainsKey(btn))
            {
                Color baseImg = img != null ? img.color : Color.white;
                Color baseTxt = tmp != null ? tmp.color : Color.white;
                cachedTabBaseColors[btn] = (baseImg, baseTxt);
            }
            var baseColors = cachedTabBaseColors[btn];

            bool isAll = label.IndexOf("Tất cả", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         label.Equals("All", StringComparison.OrdinalIgnoreCase);

            ItemType matchedType = ItemType.Material;
            bool isTyped = !isAll && TryParseItemType(label, out matchedType);
            if (!isAll && !isTyped)
            {
                isAll = true;
            }

            btn.onClick.RemoveAllListeners();
            if (isAll)
            {
                btn.onClick.AddListener(SetFilterAll);
            }
            else
            {
                ItemType captured = matchedType;
                btn.onClick.AddListener(() => SetFilterType(captured));
            }

            tabBindings.Add(new TabButtonBinding
            {
                Button = btn,
                Image = img,
                Label = tmp,
                BaseImageColor = baseColors.imgColor,
                BaseTextColor = baseColors.txtColor,
                IsAllTab = isAll,
                FilterType = matchedType
            });
        }
    }

    private void UpdateTabVisuals()
    {
        for (int i = 0; i < tabBindings.Count; i++)
        {
            var tab = tabBindings[i];
            if (tab == null) continue;

            bool isActive = tab.IsAllTab
                ? !filterByType
                : (filterByType && tab.FilterType == targetItemType);

            if (tab.Image != null)
            {
                Color c = tab.BaseImageColor;
                tab.Image.color = isActive
                    ? c
                    : new Color(c.r * 0.65f, c.g * 0.65f, c.b * 0.65f, c.a * 0.85f);
            }

            if (tab.Label != null)
            {
                Color tc = tab.BaseTextColor;
                tab.Label.color = isActive
                    ? tc
                    : new Color(tc.r, tc.g, tc.b, tc.a * 0.72f);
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
        if (tabBindings.Count == 0 && tabsContainer != null)
        {
            SetupTabs();
        }
        UpdateTabVisuals();

        bool tabChanged = !hasLastTabState ||
                          lastFilterByType != filterByType ||
                          lastTargetItemType != targetItemType;
        hasLastTabState = true;
        lastFilterByType = filterByType;
        lastTargetItemType = targetItemType;

        RectTransform activeContainer = contentContainer;
        GameObject activeTemplate = itemPrefab;
        ScrollRect activeScroll = null;

        if (typePanels.Count > 0)
        {
            TypePanelBinding activePanel = null;
            if (filterByType && typePanels.TryGetValue(targetItemType, out var matchedPanel))
            {
                activePanel = matchedPanel;
            }
            else
            {
                foreach (var kv in typePanels)
                {
                    if (kv.Value != null)
                    {
                        activePanel = kv.Value;
                        break;
                    }
                }
            }

            foreach (var kv in typePanels)
            {
                if (kv.Value != null && kv.Value.Root != null)
                {
                    kv.Value.Root.SetActive(kv.Value == activePanel);
                }
            }

            if (activePanel != null)
            {
                activeContainer = activePanel.Content;
                activeTemplate = activePanel.LocalTemplate != null ? activePanel.LocalTemplate : itemPrefab;
                activeScroll = activePanel.ScrollRect;
            }
        }

        if (activeContainer == null || activeTemplate == null)
        {
            Debug.LogWarning("[InventoryView] contentContainer hoặc itemPrefab chưa sẵn sàng.");
            return;
        }

        if (tabChanged && activeScroll != null)
        {
            activeScroll.verticalNormalizedPosition = 1f;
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

        // 2. Ẩn template gốc nếu nằm trong activeContainer
        if (activeTemplate.transform.IsChildOf(activeContainer))
        {
            activeTemplate.SetActive(false);
        }
        if (itemPrefab != null && itemPrefab.transform.IsChildOf(activeContainer))
        {
            itemPrefab.SetActive(false);
        }

        // 3. Tái sử dụng hoặc sinh mới các slot
        spawnedSlots.Clear();
        int activeIndex = 0;

        for (int i = 0; i < activeContainer.childCount; i++)
        {
            Transform child = activeContainer.GetChild(i);
            bool isTemplate = child.gameObject == activeTemplate ||
                              child.gameObject == itemPrefab ||
                              child.gameObject.name.Equals("Item", StringComparison.Ordinal);
            if (isTemplate)
            {
                child.gameObject.SetActive(false);
                continue;
            }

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
            var newGo = Instantiate(activeTemplate, activeContainer);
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
