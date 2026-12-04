using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [ScriptableObject] Cơ sở dữ liệu danh mục toàn bộ Vật phẩm, Trang bị và Nguyên liệu trong game.
/// Cho phép tra cứu nhanh ItemConfigSO từ ItemId.
/// </summary>
[CreateAssetMenu(fileName = "ItemDatabase", menuName = "Game Config/Item Database")]
public class ItemDatabaseSO : ScriptableObject
{
    private static ItemDatabaseSO instance;
    public static ItemDatabaseSO Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<ItemDatabaseSO>("Configs/ItemDatabase")
                        ?? Resources.Load<ItemDatabaseSO>("ItemDatabase");

#if UNITY_EDITOR
                if (instance == null)
                {
                    instance = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>("Assets/DataObject/ItemsDatabase.asset")
                            ?? UnityEditor.AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>("Assets/DataObject/Item/ItemDatabase.asset");
                }
#endif
            }
            return instance;
        }
    }

    [Header("── 1. Vật Phẩm Tiêu Hao (Consumable) ────────")]
    [SerializeField] private List<ItemConfigSO> consumables = new List<ItemConfigSO>();

    [Header("── 2. Nguyên Liệu (Material) ─────────────────")]
    [SerializeField] private List<ItemConfigSO> materials = new List<ItemConfigSO>();

    [Header("── 3. Trang Bị (Equipment) ───────────────────")]
    [SerializeField] private List<ItemConfigSO> equipments = new List<ItemConfigSO>();

    [Header("── 4. Mảnh Ghép Tướng (Shard) ────────────────")]
    [SerializeField] private List<ItemConfigSO> shards = new List<ItemConfigSO>();

    [Header("── 5. Vé & Tiền Tệ (Ticket) ──────────────────")]
    [SerializeField] private List<ItemConfigSO> tickets = new List<ItemConfigSO>();

    [HideInInspector]
    [SerializeField] private List<ItemConfigSO> allItems = new List<ItemConfigSO>();

    private Dictionary<string, ItemConfigSO> lookupTable;

    private void OnEnable()
    {
        MigrateLegacyItemsIfNeeded();
        InitializeLookup();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        MigrateLegacyItemsIfNeeded();
        InitializeLookup();
    }
#endif

    /// <summary>
    /// Khởi tạo bảng tra cứu nhanh theo ItemId (Không phân biệt hoa thường).
    /// </summary>
    public void InitializeLookup()
    {
        lookupTable = new Dictionary<string, ItemConfigSO>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in EnumerateAllItems())
        {
            if (item != null && !string.IsNullOrEmpty(item.ItemId))
            {
                lookupTable[item.ItemId] = item;
            }
        }
    }

    /// <summary>
    /// Tìm cấu hình ItemConfigSO theo ItemId.
    /// Khi đang chạy game (Runtime), ưu tiên đọc cấu hình đã đồng bộ từ Cloud Firestore trong SystemConfigManager trước,
    /// nếu chưa có mới fallback về ScriptableObject cục bộ.
    /// </summary>
    public ItemConfigSO GetItem(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return null;

        if (Application.isPlaying && SystemConfigManager.Instance != null)
        {
            var remoteOrMerged = SystemConfigManager.Instance.GetItemConfig(itemId);
            if (remoteOrMerged != null) return remoteOrMerged;
        }

        return GetLocalItemTemplate(itemId);
    }

    /// <summary>
    /// Tìm trực tiếp ScriptableObject ItemConfigSO cục bộ (không qua cache Firestore) để lấy Sprite Icon gốc hoặc đồng bộ Editor.
    /// </summary>
    public ItemConfigSO GetLocalItemTemplate(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return null;

        if (lookupTable == null || lookupTable.Count == 0)
        {
            InitializeLookup();
        }

        lookupTable.TryGetValue(itemId, out var itemConfig);

#if UNITY_EDITOR
        if (itemConfig == null)
        {
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:ItemConfigSO", new[] { "Assets/DataObject/Items", "Assets/DataObject" });
            if (guids != null)
            {
                foreach (var guid in guids)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                    var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemConfigSO>(path);
                    if (asset != null && string.Equals(asset.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    {
                        itemConfig = asset;
                        lookupTable[asset.ItemId] = asset;
                        break;
                    }
                }
            }
        }
#endif

        return itemConfig;
    }

    /// <summary>
    /// Lấy toàn bộ vật phẩm đang có (Runtime: ưu tiên danh sách đã merge từ Firestore trong SystemConfigManager; Editor: danh sách asset cục bộ).
    /// </summary>
    public List<ItemConfigSO> GetAllItems()
    {
        if (Application.isPlaying && SystemConfigManager.Instance != null)
        {
            var runtimeItems = SystemConfigManager.Instance.GetAllItemConfigs();
            if (runtimeItems != null && runtimeItems.Count > 0) return runtimeItems;
        }

        return GetAllLocalItems();
    }

    /// <summary>
    /// Lấy toàn bộ ScriptableObject ItemConfigSO cục bộ đang được đăng ký trong asset ItemDatabase.
    /// </summary>
    public List<ItemConfigSO> GetAllLocalItems()
    {
        var result = new List<ItemConfigSO>();
        foreach (var item in EnumerateAllItems())
        {
            if (item != null && !result.Contains(item))
            {
                result.Add(item);
            }
        }
        return result;
    }

    /// <summary>
    /// Lấy danh sách toàn bộ vật phẩm theo phân loại ItemType (ưu tiên dữ liệu Firestore khi đang Play).
    /// </summary>
    public List<ItemConfigSO> GetItemsByType(ItemType type)
    {
        if (Application.isPlaying && SystemConfigManager.Instance != null)
        {
            var runtimeByType = SystemConfigManager.Instance.GetItemConfigsByType(type);
            if (runtimeByType != null && runtimeByType.Count > 0) return runtimeByType;
        }

        var result = new List<ItemConfigSO>();
        foreach (var item in EnumerateAllItems())
        {
            if (item != null && item.Type == type && !result.Contains(item))
            {
                result.Add(item);
            }
        }
        return result;
    }

    /// <summary>
    /// Lấy danh sách toàn bộ trang bị phù hợp với một vị trí EquipSlot (ưu tiên dữ liệu Firestore khi đang Play).
    /// </summary>
    public List<ItemConfigSO> GetEquipmentsBySlot(EquipSlot slot)
    {
        if (Application.isPlaying && SystemConfigManager.Instance != null)
        {
            var runtimeBySlot = SystemConfigManager.Instance.GetEquipmentConfigsBySlot(slot);
            if (runtimeBySlot != null && runtimeBySlot.Count > 0) return runtimeBySlot;
        }

        var result = new List<ItemConfigSO>();
        if (equipments == null) return result;

        foreach (var item in equipments)
        {
            if (item != null && item.Type == ItemType.Equipment && item.Slot == slot && !result.Contains(item))
            {
                result.Add(item);
            }
        }
        return result;
    }

    /// <summary>
    /// Thêm vật phẩm vào đúng danh sách theo ItemType trong Editor hoặc Runtime.
    /// </summary>
    public void RegisterItem(ItemConfigSO item)
    {
        if (item == null || string.IsNullOrEmpty(item.ItemId)) return;

        MigrateLegacyItemsIfNeeded();

        var targetList = GetOrCreateListForType(item.Type);
        RemoveFromOtherLists(item, targetList);

        if (!targetList.Contains(item))
        {
            targetList.Add(item);
        }

        if (lookupTable == null) InitializeLookup();
        lookupTable[item.ItemId] = item;
    }

    /// <summary>
    /// Gom, lọc trùng và sắp xếp toàn bộ item về đúng danh sách theo <see cref="ItemConfigSO.Type"/>.
    /// </summary>
    [ContextMenu("🔄 Tự Phân Loại & Dọn Trùng Theo Type")]
    public void OrganizeByType()
    {
        var collected = GetAllItems();

        EnsureListsInitialized();
        consumables.Clear();
        materials.Clear();
        equipments.Clear();
        shards.Clear();
        tickets.Clear();
        allItems.Clear();

        foreach (var item in collected)
        {
            var targetList = GetOrCreateListForType(item.Type);
            if (!targetList.Contains(item))
            {
                targetList.Add(item);
            }
        }

        InitializeLookup();
    }

    private void MigrateLegacyItemsIfNeeded()
    {
        if (allItems == null || allItems.Count == 0) return;

        EnsureListsInitialized();
        foreach (var item in allItems)
        {
            if (item == null) continue;
            var targetList = GetOrCreateListForType(item.Type);
            if (!targetList.Contains(item))
            {
                targetList.Add(item);
            }
        }
        allItems.Clear();
    }

    private void EnsureListsInitialized()
    {
        if (consumables == null) consumables = new List<ItemConfigSO>();
        if (materials == null) materials = new List<ItemConfigSO>();
        if (equipments == null) equipments = new List<ItemConfigSO>();
        if (shards == null) shards = new List<ItemConfigSO>();
        if (tickets == null) tickets = new List<ItemConfigSO>();
        if (allItems == null) allItems = new List<ItemConfigSO>();
    }

    private List<ItemConfigSO> GetOrCreateListForType(ItemType type)
    {
        EnsureListsInitialized();
        switch (type)
        {
            case ItemType.Consumable: return consumables;
            case ItemType.Material:   return materials;
            case ItemType.Equipment:  return equipments;
            case ItemType.Shard:      return shards;
            case ItemType.Ticket:     return tickets;
            default:                  return materials;
        }
    }

    private void RemoveFromOtherLists(ItemConfigSO item, List<ItemConfigSO> keepList)
    {
        EnsureListsInitialized();
        if (consumables != keepList) consumables.RemoveAll(x => x == item);
        if (materials != keepList) materials.RemoveAll(x => x == item);
        if (equipments != keepList) equipments.RemoveAll(x => x == item);
        if (shards != keepList) shards.RemoveAll(x => x == item);
        if (tickets != keepList) tickets.RemoveAll(x => x == item);
        allItems.RemoveAll(x => x == item);
    }

    private IEnumerable<ItemConfigSO> EnumerateAllItems()
    {
        if (consumables != null) foreach (var i in consumables) yield return i;
        if (materials != null) foreach (var i in materials) yield return i;
        if (equipments != null) foreach (var i in equipments) yield return i;
        if (shards != null) foreach (var i in shards) yield return i;
        if (tickets != null) foreach (var i in tickets) yield return i;
        if (allItems != null) foreach (var i in allItems) yield return i;
    }

#if UNITY_EDITOR
    /// <summary>
    /// Quét toàn bộ <see cref="ItemConfigSO"/> trong <c>Assets/DataObject</c>, xóa tham chiếu bị missing/rỗng
    /// và nạp đầy đủ vào đúng danh sách theo <see cref="ItemType"/> để đảm bảo bản build đóng gói đủ Icon.
    /// </summary>
    [ContextMenu("⚡ Quét & Nạp Toàn Bộ Item (AssetDatabase)")]
    public void AutoPopulateFromProject()
    {
        EnsureListsInitialized();
        consumables.Clear();
        materials.Clear();
        equipments.Clear();
        shards.Clear();
        tickets.Clear();
        allItems.Clear();

        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:ItemConfigSO", new[] { "Assets/DataObject/Items", "Assets/DataObject" });
        var seen = new HashSet<ItemConfigSO>();

        if (guids != null)
        {
            for (int i = 0; i < guids.Length; i++)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                var item = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemConfigSO>(path);
                if (item != null && !string.IsNullOrEmpty(item.ItemId) && seen.Add(item))
                {
                    RegisterItem(item);
                }
            }
        }

        Comparison<ItemConfigSO> sortById = (a, b) => string.Compare(a.ItemId, b.ItemId, StringComparison.OrdinalIgnoreCase);
        consumables.Sort(sortById);
        materials.Sort(sortById);
        equipments.Sort(sortById);
        shards.Sort(sortById);
        tickets.Sort(sortById);

        InitializeLookup();
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}

