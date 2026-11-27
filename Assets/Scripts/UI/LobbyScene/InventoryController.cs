using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối toàn bộ luồng dữ liệu Túi Đồ (PanelInventory) theo chuẩn MVC 5 lớp:
/// Lắng nghe sự kiện từ <see cref="InventoryView"/> -> truy xuất <see cref="InventoryService"/> & <see cref="EquipmentService"/>
/// -> đẩy danh sách dữ liệu đã chuẩn hóa về <see cref="InventoryView"/> để hiển thị.
/// </summary>
public class InventoryController : MonoBehaviour
{
    [Tooltip("Component InventoryView quản lý giao diện trên PanelInventory (để trống sẽ tự gắn trên cùng GameObject).")]
    [SerializeField] private InventoryView view;

    private void Awake()
    {
        EnsureView();
        BindViewEvents();
    }

    private void OnEnable()
    {
        EnsureView();
        BindViewEvents();
        SubscribeServiceEvents();
        RefreshInventory();
    }

    private void OnDisable()
    {
        UnsubscribeServiceEvents();
    }

    private void EnsureView()
    {
        if (view == null)
        {
            view = GetComponent<InventoryView>() ?? gameObject.AddComponent<InventoryView>();
        }
        view.AutoFindReferences();
    }

    private void BindViewEvents()
    {
        if (view == null) return;

        view.OnCloseRequested -= HandleCloseRequested;
        view.OnCloseRequested += HandleCloseRequested;

        view.OnFilterAllRequested -= HandleFilterAllRequested;
        view.OnFilterAllRequested += HandleFilterAllRequested;

        view.OnFilterTypeRequested -= HandleFilterTypeRequested;
        view.OnFilterTypeRequested += HandleFilterTypeRequested;

        view.OnEquipSlotFilterToggled -= HandleEquipSlotFilterToggled;
        view.OnEquipSlotFilterToggled += HandleEquipSlotFilterToggled;

        view.OnRefreshRequested -= RefreshInventory;
        view.OnRefreshRequested += RefreshInventory;
    }

    private void SubscribeServiceEvents()
    {
        if (InventoryService.Instance != null)
        {
            InventoryService.Instance.OnInventoryChanged -= RefreshInventory;
            InventoryService.Instance.OnInventoryChanged += RefreshInventory;
        }

        if (EquipmentService.Instance != null)
        {
            EquipmentService.Instance.OnEquipmentStateChanged -= HandleEquipmentChanged;
            EquipmentService.Instance.OnEquipmentStateChanged += HandleEquipmentChanged;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnInventoryUpdated -= HandlePlayerInventoryUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated += HandlePlayerInventoryUpdated;
            PlayerDataManager.Instance.OnEquipmentsUpdated -= HandlePlayerEquipmentsUpdated;
            PlayerDataManager.Instance.OnEquipmentsUpdated += HandlePlayerEquipmentsUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated -= HandlePlayerHeroesUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated += HandlePlayerHeroesUpdated;
        }

        if (SystemConfigManager.HasInstance)
        {
            SystemConfigManager.Instance.OnItemConfigsLoaded -= RefreshInventory;
            SystemConfigManager.Instance.OnItemConfigsLoaded += RefreshInventory;
        }
    }

    private void UnsubscribeServiceEvents()
    {
        if (InventoryService.Instance != null)
        {
            InventoryService.Instance.OnInventoryChanged -= RefreshInventory;
        }

        if (EquipmentService.Instance != null)
        {
            EquipmentService.Instance.OnEquipmentStateChanged -= HandleEquipmentChanged;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnInventoryUpdated -= HandlePlayerInventoryUpdated;
            PlayerDataManager.Instance.OnEquipmentsUpdated -= HandlePlayerEquipmentsUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated -= HandlePlayerHeroesUpdated;
        }

        if (SystemConfigManager.HasInstance)
        {
            SystemConfigManager.Instance.OnItemConfigsLoaded -= RefreshInventory;
        }
    }

    private void HandlePlayerInventoryUpdated(PlayerInventoryDocument _) => RefreshInventory();

    private void HandlePlayerEquipmentsUpdated(PlayerEquipmentsDocument _)
    {
        if (view != null && view.IsFilteringByType && view.TargetItemType == ItemType.Equipment)
        {
            RefreshInventory();
        }
    }

    private void HandlePlayerHeroesUpdated(PlayerHeroesDocument _)
    {
        if (view != null && view.IsFilteringByType && view.TargetItemType == ItemType.Equipment)
        {
            RefreshInventory();
        }
    }

    private void HandleEquipmentChanged()
    {
        if (view != null && view.IsFilteringByType && view.TargetItemType == ItemType.Equipment)
        {
            RefreshInventory();
        }
    }

    private void HandleCloseRequested()
    {
        if (view != null)
        {
            view.ClosePanel();
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    private void HandleFilterAllRequested() => RefreshInventory();
    private void HandleFilterTypeRequested(ItemType _) => RefreshInventory();
    private void HandleEquipSlotFilterToggled(EquipSlot _) => RefreshInventory();

    /// <summary>
    /// Lấy danh sách vật phẩm hoặc trang bị từ Service theo bộ lọc hiện tại của View và ra lệnh cho View hiển thị.
    /// </summary>
    public void RefreshInventory()
    {
        if (view == null) return;

        bool isEquipTab = view.IsFilteringByType && view.TargetItemType == ItemType.Equipment;
        if (isEquipTab)
        {
            List<EquipmentDisplayData> equips = EquipmentService.Instance != null
                ? EquipmentService.Instance.GetAllEquipments(view.ActiveEquipSlot)
                : new List<EquipmentDisplayData>();
            view.RenderEquipments(equips);
            return;
        }

        List<ItemDisplayData> items;
        if (view.IsFilteringByType)
        {
            items = InventoryService.Instance != null
                ? InventoryService.Instance.GetOwnedItemsByType(view.TargetItemType)
                : new List<ItemDisplayData>();
        }
        else
        {
            items = InventoryService.Instance != null
                ? InventoryService.Instance.GetAllOwnedItems()
                : new List<ItemDisplayData>();
        }

        view.RenderItems(items);
    }
}
