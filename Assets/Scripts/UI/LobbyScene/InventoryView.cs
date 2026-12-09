using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Quản lý hiển thị giao diện Túi Đồ (PanelInventory) theo chuẩn MVC 5 lớp.
/// <para>
/// Trách nhiệm thuần View:
/// - Giữ tham chiếu UI (ScrollView, Tabs, Detail Panel, Prefab).
/// - Nhận danh sách dữ liệu đã lọc từ <see cref="InventoryController"/> để render lên lưới.
/// - Phát sự kiện (C# event) khi người dùng bấm Tab phân loại, nút lọc ô trang bị, chọn vật phẩm, hoặc đóng bảng.
/// - Tuyệt đối không gọi trực tiếp Service / Repository / DataManager.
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

    [Tooltip("Nút Ghép mảnh tướng trong bảng chi tiết (chỉ hiện khi chọn Mảnh)")]
    [SerializeField] private Button craftShardButton;

    [Tooltip("Text hiển thị trên nút Ghép mảnh")]
    [SerializeField] private TextMeshProUGUI craftShardButtonLabel;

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

    [Header("── Tab Trang Bị (Equipment Sub-Tab) ────────────────")]
    [Tooltip("Prefab hiển thị từng món trang bị (ItemEquipment.prefab). Để trống sẽ tự tải.")]
    [SerializeField] private GameObject equipmentSlotPrefab;

    [Tooltip("Container chứa 6 nút lọc ô trang bị (TabsEquip) trong panel Equipment")]
    [SerializeField] private Transform equipmentTabsRoot;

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

    private class EquipSlotTabBinding
    {
        public Button Button;
        public Image Image;
        public Color BaseImageColor;
        public EquipSlot Slot;
    }

    private ItemDisplayData selectedItem;
    private string selectedEquipUid;
    private EquipSlot activeEquipSlot = EquipSlot.None;
    private readonly List<InventoryItemSlotView> spawnedSlots = new List<InventoryItemSlotView>();
    private readonly List<EquipmentSlotItemView> spawnedEquipSlots = new List<EquipmentSlotItemView>();
    private readonly Dictionary<ItemType, TypePanelBinding> typePanels = new Dictionary<ItemType, TypePanelBinding>();
    private readonly List<TabButtonBinding> tabBindings = new List<TabButtonBinding>();
    private readonly List<EquipSlotTabBinding> equipTabBindings = new List<EquipSlotTabBinding>();
    private readonly Dictionary<Button, (Color imgColor, Color txtColor)> cachedTabBaseColors = new Dictionary<Button, (Color, Color)>();

    private bool hasLastTabState = false;
    private bool lastFilterByType = false;
    private ItemType lastTargetItemType = ItemType.Material;
    private EquipSlot lastEquipSlot = EquipSlot.None;

    public bool IsFilteringByType => filterByType;
    public ItemType TargetItemType => targetItemType;
    public EquipSlot ActiveEquipSlot => activeEquipSlot;
    public Button CloseButton => closeButton;
    public Button CraftShardButton => craftShardButton;

    // ── Events phát lên InventoryController ──────────────────────────────────
    public event Action OnCloseRequested;
    public event Action OnFilterAllRequested;
    public event Action<ItemType> OnFilterTypeRequested;
    public event Action<EquipSlot> OnEquipSlotFilterToggled;
    public event Action<ItemDisplayData> OnItemSelected;
    public event Action<EquipmentDisplayData> OnEquipmentSelected;
    public event Action<ItemDisplayData> OnCraftShardRequested;
    public event Action OnRefreshRequested;
    public event Action OnItemsRendered;

    public Button GetTabButton(ItemType type)
    {
        if (tabBindings.Count == 0)
        {
            SetupTabs();
        }
        for (int i = 0; i < tabBindings.Count; i++)
        {
            var b = tabBindings[i];
            if (b != null && !b.IsAllTab && b.FilterType == type && b.Button != null)
            {
                return b.Button;
            }
        }
        return null;
    }

    public Button GetItemSlotButton(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId)) return null;
        string clean = itemId.Trim();
        for (int i = 0; i < spawnedSlots.Count; i++)
        {
            var slot = spawnedSlots[i];
            if (slot != null &&
                slot.Data != null &&
                string.Equals(slot.Data.ItemId, clean, StringComparison.OrdinalIgnoreCase))
            {
                return slot.ClickButton != null ? slot.ClickButton : slot.GetComponentInChildren<Button>(true);
            }
        }
        return null;
    }

    public ItemDisplayData SelectedItem => selectedItem;

    private GameObject toastRoot;
    private Image toastBackground;
    private TextMeshProUGUI toastText;
    private Coroutine toastCoroutine;

    private void Awake()
    {
        AutoFindReferences();
        EnsureControllerAttached();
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
        EnsureControllerAttached();

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(HandleCloseButtonClicked);
            closeButton.onClick.AddListener(HandleCloseButtonClicked);
        }

        if (craftShardButton != null)
        {
            craftShardButton.onClick.RemoveListener(HandleCraftShardButtonClicked);
            craftShardButton.onClick.AddListener(HandleCraftShardButtonClicked);
        }

        activeEquipSlot = EquipSlot.None;
        SetupTabs();
        SetupEquipSlotTabs();
    }

    private void OnDisable()
    {
        if (craftShardButton != null)
        {
            craftShardButton.onClick.RemoveListener(HandleCraftShardButtonClicked);
        }

        if (toastCoroutine != null)
        {
            StopCoroutine(toastCoroutine);
            toastCoroutine = null;
        }
        if (toastRoot != null)
        {
            toastRoot.SetActive(false);
        }
    }

    private void HandleCraftShardButtonClicked()
    {
        if (selectedItem != null)
        {
            OnCraftShardRequested?.Invoke(selectedItem);
        }
    }

    private void EnsureControllerAttached()
    {
        if (!Application.isPlaying) return;
        if (GetComponent<InventoryController>() == null)
        {
            gameObject.AddComponent<InventoryController>();
        }
    }

    private void HandleCloseButtonClicked()
    {
        if (OnCloseRequested != null)
        {
            OnCloseRequested.Invoke();
        }
        else
        {
            ClosePanel();
        }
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
            if (detailIconImage == null)
            {
                var iconT = detailPanelRoot.transform.Find("Image");
                if (iconT != null) detailIconImage = iconT.GetComponent<Image>();
            }

            if (detailQuantityText == null && detailIconImage != null)
            {
                detailQuantityText = detailIconImage.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            if (detailNameText == null)
            {
                var nameT = detailPanelRoot.transform.Find("Text (TMP)");
                if (nameT != null) detailNameText = nameT.GetComponent<TextMeshProUGUI>();
            }

            if (craftShardButton == null)
            {
                var craftBtnT = detailPanelRoot.transform.Find("Button");
                if (craftBtnT != null)
                {
                    craftShardButton = craftBtnT.GetComponent<Button>();
                }
                if (craftShardButton == null)
                {
                    craftShardButton = detailPanelRoot.GetComponentInChildren<Button>(true);
                }
            }

            if (craftShardButtonLabel == null && craftShardButton != null)
            {
                craftShardButtonLabel = craftShardButton.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            if (detailDescText == null)
            {
                var scrollTransform = detailPanelRoot.transform.Find("Scroll View");
                if (scrollTransform != null)
                {
                    detailDescText = scrollTransform.GetComponentInChildren<TextMeshProUGUI>(true);
                }

                if (detailDescText == null)
                {
                    var allTmps = detailPanelRoot.GetComponentsInChildren<TextMeshProUGUI>(true);
                    foreach (var t in allTmps)
                    {
                        if (t != detailNameText && t != detailQuantityText && t != craftShardButtonLabel)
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

        // 6. Tự động ánh xạ các panel con theo Type dưới Inventory (Material, Ticket, Shard, Equipment...)
        DiscoverTypePanels();

        // 7. Tự động tìm thanh lọc ô trang bị (TabsEquip) và prefab ItemEquipment
        if (equipmentTabsRoot == null && typePanels.TryGetValue(ItemType.Equipment, out var equipPanel) && equipPanel.Root != null)
        {
            var foundTabs = equipPanel.Root.transform.Find("TabsEquip");
            if (foundTabs != null) equipmentTabsRoot = foundTabs;
        }
        equipmentSlotPrefab = EquipmentUiHelper.ResolveItemEquipmentPrefab(equipmentSlotPrefab);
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

    private void SetupEquipSlotTabs()
    {
        equipTabBindings.Clear();
        if (equipmentTabsRoot == null) return;

        var buttons = equipmentTabsRoot.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            var btn = buttons[i];
            if (btn == null) continue;

            var img = btn.GetComponent<Image>();
            if (!cachedTabBaseColors.ContainsKey(btn))
            {
                Color baseImg = img != null ? img.color : Color.white;
                cachedTabBaseColors[btn] = (baseImg, Color.white);
            }

            EquipSlot slot = ResolveEquipSlotFromTab(btn.gameObject, i);
            if (slot == EquipSlot.None) continue;

            btn.onClick.RemoveAllListeners();
            EquipSlot captured = slot;
            btn.onClick.AddListener(() => ToggleEquipSlotFilter(captured));

            equipTabBindings.Add(new EquipSlotTabBinding
            {
                Button = btn,
                Image = img,
                BaseImageColor = cachedTabBaseColors[btn].imgColor,
                Slot = slot
            });
        }
    }

    private static EquipSlot ResolveEquipSlotFromTab(GameObject tabGo, int fallbackIndex)
    {
        if (tabGo != null)
        {
            foreach (var childImg in tabGo.GetComponentsInChildren<Image>(true))
            {
                if (childImg.gameObject == tabGo || childImg.sprite == null) continue;
                string spName = childImg.sprite.name;
                int under = spName.LastIndexOf('_');
                if (under >= 0 && int.TryParse(spName.Substring(under + 1), out int spriteIdx))
                {
                    switch (spriteIdx)
                    {
                        case 0: return EquipSlot.Weapon;
                        case 1: return EquipSlot.Armor;
                        case 2: return EquipSlot.Helmet;
                        case 3: return EquipSlot.Boots;
                        case 4: return EquipSlot.Accessory;
                        case 5: return EquipSlot.Gloves;
                    }
                }
            }

            string goName = tabGo.name;
            if (goName.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0) return EquipSlot.Weapon;
            if (goName.IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0) return EquipSlot.Helmet;
            if (goName.IndexOf("Armor", StringComparison.OrdinalIgnoreCase) >= 0) return EquipSlot.Armor;
            if (goName.IndexOf("Boots", StringComparison.OrdinalIgnoreCase) >= 0) return EquipSlot.Boots;
            if (goName.IndexOf("Accessory", StringComparison.OrdinalIgnoreCase) >= 0) return EquipSlot.Accessory;
            if (goName.IndexOf("Gloves", StringComparison.OrdinalIgnoreCase) >= 0) return EquipSlot.Gloves;
        }

        EquipSlot[] defaultOrder =
        {
            EquipSlot.Weapon, EquipSlot.Armor, EquipSlot.Helmet,
            EquipSlot.Boots, EquipSlot.Accessory, EquipSlot.Gloves
        };
        return fallbackIndex >= 0 && fallbackIndex < defaultOrder.Length
            ? defaultOrder[fallbackIndex]
            : EquipSlot.None;
    }

    private void ToggleEquipSlotFilter(EquipSlot slot)
    {
        activeEquipSlot = activeEquipSlot == slot ? EquipSlot.None : slot;
        if (OnEquipSlotFilterToggled != null)
        {
            OnEquipSlotFilterToggled.Invoke(activeEquipSlot);
        }
        else
        {
            OnRefreshRequested?.Invoke();
        }
    }

    private void UpdateEquipTabVisuals()
    {
        for (int i = 0; i < equipTabBindings.Count; i++)
        {
            var tab = equipTabBindings[i];
            if (tab == null || tab.Image == null) continue;

            Color c = tab.BaseImageColor;
            if (activeEquipSlot == EquipSlot.None)
            {
                tab.Image.color = c;
                tab.Button.transform.localScale = Vector3.one;
            }
            else
            {
                bool selected = tab.Slot == activeEquipSlot;
                tab.Image.color = selected
                    ? c
                    : new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, c.a * 0.85f);
                tab.Button.transform.localScale = selected ? new Vector3(1.08f, 1.08f, 1f) : Vector3.one;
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
        if (OnFilterTypeRequested != null)
        {
            OnFilterTypeRequested.Invoke(type);
        }
        else
        {
            OnRefreshRequested?.Invoke();
        }
    }

    /// <summary>
    /// Hiển thị toàn bộ vật phẩm trong kho đồ mà không phân loại.
    /// </summary>
    public void SetFilterAll()
    {
        filterByType = false;
        if (OnFilterAllRequested != null)
        {
            OnFilterAllRequested.Invoke();
        }
        else
        {
            OnRefreshRequested?.Invoke();
        }
    }

    /// <summary>
    /// Gửi yêu cầu làm mới dữ liệu lên <see cref="InventoryController"/>.
    /// </summary>
    public void RefreshInventory()
    {
        EnsureControllerAttached();
        OnRefreshRequested?.Invoke();
    }

    /// <summary>
    /// Chuẩn bị container tương ứng với tab đang mở và trả về RectTransform chứa các ô item.
    /// </summary>
    private RectTransform PrepareActiveTabContainer(out GameObject activeTemplate)
    {
        AutoFindReferences();
        if (tabBindings.Count == 0 && tabsContainer != null)
        {
            SetupTabs();
        }
        if (equipTabBindings.Count == 0 && equipmentTabsRoot != null)
        {
            SetupEquipSlotTabs();
        }
        UpdateTabVisuals();
        UpdateEquipTabVisuals();

        bool isEquipTab = filterByType && targetItemType == ItemType.Equipment;
        bool tabChanged = !hasLastTabState ||
                          lastFilterByType != filterByType ||
                          lastTargetItemType != targetItemType ||
                          (isEquipTab && lastEquipSlot != activeEquipSlot);
        hasLastTabState = true;
        lastFilterByType = filterByType;
        lastTargetItemType = targetItemType;
        lastEquipSlot = activeEquipSlot;

        RectTransform activeContainer = contentContainer;
        activeTemplate = itemPrefab;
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

        if (tabChanged && activeScroll != null)
        {
            activeScroll.verticalNormalizedPosition = 1f;
        }

        return activeContainer;
    }

    /// <summary>
    /// [Pure View Render] Hiển thị danh sách vật phẩm đã được <see cref="InventoryController"/> lấy từ Service.
    /// </summary>
    public void RenderItems(List<ItemDisplayData> items)
    {
        items ??= new List<ItemDisplayData>();
        RectTransform activeContainer = PrepareActiveTabContainer(out GameObject activeTemplate);

        if (activeContainer == null || activeTemplate == null)
        {
            Debug.LogWarning("[InventoryView] contentContainer hoặc itemPrefab chưa sẵn sàng.");
            return;
        }

        if (activeTemplate.transform.IsChildOf(activeContainer))
        {
            activeTemplate.SetActive(false);
        }
        if (itemPrefab != null && itemPrefab.transform.IsChildOf(activeContainer))
        {
            itemPrefab.SetActive(false);
        }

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

        if (items.Count > 0)
        {
            ItemDisplayData refreshed = selectedItem != null
                ? items.Find(it => it.ItemId == selectedItem.ItemId)
                : null;
            selectedItem = refreshed ?? items[0];
            HandleSelectItem(selectedItem);
        }
        else
        {
            selectedItem = null;
            ClearItemDetail();
        }

        OnItemsRendered?.Invoke();
    }

    /// <summary>
    /// [Pure View Render] Hiển thị danh sách trang bị động ở tab Trang bị đã được <see cref="InventoryController"/> lấy từ Service.
    /// </summary>
    public void RenderEquipments(List<EquipmentDisplayData> equips)
    {
        equips ??= new List<EquipmentDisplayData>();
        RectTransform equipContainer = PrepareActiveTabContainer(out _);
        equipmentSlotPrefab = EquipmentUiHelper.ResolveItemEquipmentPrefab(equipmentSlotPrefab);

        if (equipContainer == null || equipmentSlotPrefab == null)
        {
            Debug.LogWarning("[InventoryView] Chưa sẵn sàng container hoặc ItemEquipment.prefab cho tab Trang bị.");
            return;
        }

        if (equips.Count > 0)
        {
            var chosen = !string.IsNullOrEmpty(selectedEquipUid)
                ? equips.Find(e => e != null && e.EquipUid == selectedEquipUid)
                : null;
            if (chosen == null) chosen = equips[0];
            selectedEquipUid = chosen.EquipUid;

            EquipmentUiHelper.PopulateEquipmentGrid(
                equipContainer,
                equipmentSlotPrefab,
                equips,
                selectedEquipUid,
                spawnedEquipSlots,
                HandleSelectEquipment);

            DisplayEquipmentDetail(chosen);
        }
        else
        {
            selectedEquipUid = null;
            EquipmentUiHelper.PopulateEquipmentGrid(
                equipContainer,
                equipmentSlotPrefab,
                equips,
                null,
                spawnedEquipSlots,
                HandleSelectEquipment);
            ClearItemDetail();
            if (detailNameText != null)
            {
                detailNameText.text = activeEquipSlot == EquipSlot.None
                    ? "Chưa có trang bị"
                    : $"Chưa có {EquipSlotUtil.GetDisplayName(activeEquipSlot)}";
            }
        }
    }

    private void HandleSelectEquipment(EquipmentDisplayData equip)
    {
        selectedEquipUid = equip != null ? equip.EquipUid : null;
        DisplayEquipmentDetail(equip);

        foreach (var slot in spawnedEquipSlots)
        {
            if (slot != null && slot.Data != null)
            {
                slot.SetSelected(equip != null && slot.Data.EquipUid == equip.EquipUid);
            }
        }

        OnEquipmentSelected?.Invoke(equip);
    }

    public void DisplayEquipmentDetail(EquipmentDisplayData equip)
    {
        if (equip == null)
        {
            ClearItemDetail();
            return;
        }

        if (detailPanelRoot != null && !detailPanelRoot.activeSelf)
        {
            detailPanelRoot.SetActive(true);
        }

        if (detailIconImage != null)
        {
            if (equip.Icon != null)
            {
                detailIconImage.sprite = equip.Icon;
                detailIconImage.preserveAspect = true;
                detailIconImage.color = Color.white;
                detailIconImage.enabled = true;
            }
            else
            {
                detailIconImage.enabled = false;
            }
        }

        if (detailQuantityText != null)
        {
            detailQuantityText.text = equip.EnhanceLevel > 0 ? equip.FormattedLevel : "+0";
            detailQuantityText.enabled = true;
        }

        if (detailNameText != null)
        {
            detailNameText.text = equip.Name;
        }

        if (detailDescText != null)
        {
            detailDescText.text = EquipmentUiHelper.BuildDetailMetaAndStatsText(equip, includeDescription: true);
        }

        SetCraftShardButtonState(false, false, string.Empty);
    }

    private void HandleSelectItem(ItemDisplayData item)
    {
        selectedItem = item;
        DisplayItemDetail(item);

        foreach (var slot in spawnedSlots)
        {
            if (slot != null && slot.Data != null)
            {
                slot.SetSelected(item != null && slot.Data.ItemId == item.ItemId);
            }
        }

        OnItemSelected?.Invoke(item);
    }

    /// <summary>
    /// Hiển thị thông tin chi tiết của vật phẩm lên bảng Detail bên phải.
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

        if (detailQuantityText != null)
        {
            detailQuantityText.text = item.Quantity > 0 ? item.Quantity.ToString("N0") : "0";
            detailQuantityText.enabled = true;
        }

        if (detailNameText != null)
        {
            detailNameText.text = item.ItemName;
        }

        if (detailDescText != null)
        {
            detailDescText.text = item.Description;
        }

        if (item.Type != ItemType.Shard)
        {
            SetCraftShardButtonState(false, false, string.Empty);
        }
    }

    public void ClearItemDetail()
    {
        if (detailIconImage != null) detailIconImage.enabled = false;
        if (detailQuantityText != null) detailQuantityText.text = "";
        if (detailNameText != null) detailNameText.text = "";
        if (detailDescText != null) detailDescText.text = "";
        SetCraftShardButtonState(false, false, string.Empty);
    }

    /// <summary>
    /// Cập nhật trạng thái hiển thị & tương tác của nút Ghép mảnh tướng trên bảng chi tiết.
    /// </summary>
    public void SetCraftShardButtonState(bool visible, bool interactable, string labelText, string extraDescLine = null)
    {
        if (craftShardButton != null)
        {
            if (craftShardButton.gameObject.activeSelf != visible)
            {
                craftShardButton.gameObject.SetActive(visible);
            }
            craftShardButton.interactable = visible && interactable;
        }

        if (craftShardButtonLabel != null && !string.IsNullOrEmpty(labelText))
        {
            craftShardButtonLabel.text = labelText;
        }

        if (detailDescText != null && selectedItem != null && selectedItem.Type == ItemType.Shard && !string.IsNullOrEmpty(extraDescLine))
        {
            string baseDesc = selectedItem.Description ?? string.Empty;
            detailDescText.text = string.IsNullOrEmpty(baseDesc)
                ? extraDescLine.TrimStart()
                : baseDesc + extraDescLine;
        }
    }

    /// <summary>
    /// Hiển thị thông báo nổi ngắn gọn khi ghép mảnh thành công hoặc có lỗi.
    /// </summary>
    public void ShowFeedbackToast(string message, bool isError = false)
    {
        if (string.IsNullOrEmpty(message)) return;
        EnsureToastCreated();
        if (toastRoot == null || toastText == null) return;

        toastText.text = message;
        if (toastBackground != null)
        {
            toastBackground.color = isError
                ? new Color(0.55f, 0.14f, 0.16f, 0.94f)
                : new Color(0.11f, 0.34f, 0.22f, 0.94f);
        }
        toastText.color = isError
            ? new Color(1f, 0.88f, 0.88f, 1f)
            : new Color(0.95f, 1f, 0.90f, 1f);

        toastRoot.SetActive(true);
        toastRoot.transform.SetAsLastSibling();

        if (toastCoroutine != null)
        {
            StopCoroutine(toastCoroutine);
        }
        if (gameObject.activeInHierarchy)
        {
            toastCoroutine = StartCoroutine(HideToastAfterDelay(2.6f));
        }
    }

    private void EnsureToastCreated()
    {
        if (toastRoot != null) return;

        toastRoot = new GameObject("ShardFeedbackToast", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        toastRoot.transform.SetParent(transform, false);
        var rt = toastRoot.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.08f);
        rt.anchorMax = new Vector2(0.5f, 0.08f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(760f, 84f);
        rt.anchoredPosition = Vector2.zero;

        toastBackground = toastRoot.GetComponent<Image>();
        toastBackground.raycastTarget = false;

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(toastRoot.transform, false);
        var textRt = textGo.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(24f, 8f);
        textRt.offsetMax = new Vector2(-24f, -8f);

        toastText = textGo.GetComponent<TextMeshProUGUI>();
        if (detailNameText != null && detailNameText.font != null)
        {
            toastText.font = detailNameText.font;
        }
        toastText.fontSize = 30f;
        toastText.alignment = TextAlignmentOptions.Center;
        toastText.enableWordWrapping = true;
        toastText.raycastTarget = false;

        toastRoot.SetActive(false);
    }

    private System.Collections.IEnumerator HideToastAfterDelay(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        if (toastRoot != null)
        {
            toastRoot.SetActive(false);
        }
        toastCoroutine = null;
    }

    public void ClosePanel()
    {
        gameObject.SetActive(false);
    }
}
