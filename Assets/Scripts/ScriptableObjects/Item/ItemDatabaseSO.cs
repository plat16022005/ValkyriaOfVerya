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
                    instance = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>("Assets/DataObject/Item/ItemDatabase.asset");
                }
#endif
            }
            return instance;
        }
    }

    [Header("── Danh Sách Toàn Bộ Vật Phẩm Trong Game ──")]
    [SerializeField] private List<ItemConfigSO> allItems = new List<ItemConfigSO>();

    private Dictionary<string, ItemConfigSO> lookupTable;

    private void OnEnable()
    {
        InitializeLookup();
    }

    /// <summary>
    /// Khởi tạo bảng tra cứu nhanh theo ItemId (Không phân biệt hoa thường).
    /// </summary>
    public void InitializeLookup()
    {
        lookupTable = new Dictionary<string, ItemConfigSO>(StringComparer.OrdinalIgnoreCase);

        if (allItems == null) return;

        foreach (var item in allItems)
        {
            if (item != null && !string.IsNullOrEmpty(item.ItemId))
            {
                lookupTable[item.ItemId] = item;
            }
        }
    }

    /// <summary>
    /// Tìm cấu hình ItemConfigSO theo ItemId.
    /// </summary>
    public ItemConfigSO GetItem(string itemId)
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
    /// Lấy danh sách toàn bộ vật phẩm theo phân loại ItemType.
    /// </summary>
    public List<ItemConfigSO> GetItemsByType(ItemType type)
    {
        var result = new List<ItemConfigSO>();
        if (allItems == null) return result;

        foreach (var item in allItems)
        {
            if (item != null && item.Type == type)
            {
                result.Add(item);
            }
        }
        return result;
    }

    /// <summary>
    /// Lấy danh sách toàn bộ trang bị phù hợp với một vị trí EquipSlot.
    /// </summary>
    public List<ItemConfigSO> GetEquipmentsBySlot(EquipSlot slot)
    {
        var result = new List<ItemConfigSO>();
        if (allItems == null) return result;

        foreach (var item in allItems)
        {
            if (item != null && item.Type == ItemType.Equipment && item.Slot == slot)
            {
                result.Add(item);
            }
        }
        return result;
    }

    /// <summary>
    /// Thêm vật phẩm vào database trong Editor hoặc Runtime.
    /// </summary>
    public void RegisterItem(ItemConfigSO item)
    {
        if (item == null || string.IsNullOrEmpty(item.ItemId)) return;

        if (allItems == null) allItems = new List<ItemConfigSO>();
        if (!allItems.Contains(item))
        {
            allItems.Add(item);
        }

        if (lookupTable == null) InitializeLookup();
        lookupTable[item.ItemId] = item;
    }
}

