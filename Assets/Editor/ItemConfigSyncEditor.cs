#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Editor Utility] Công cụ đồng bộ toàn bộ ScriptableObject ItemConfigSO tự tạo từ thư mục
/// Assets/DataObject/Items lên Cloud Firestore tại Database Master "(default)" (Collection: "ItemConfigs").
/// </summary>
public static class ItemConfigSyncEditor
{
    private const string ITEMS_PATH = "Assets/DataObject/Items";
    private const string RESOURCES_DIR = "Assets/Resources/Configs";

    [MenuItem("Tools/Valkyria/Firebase/⚡ Sync All ItemConfigs to Firestore (DataObject/Items)", false, 110)]
    [MenuItem("Tools/Firebase/⚡ Sync All ItemConfigs to Firestore (DataObject/Items)", false, 110)]
    public static void SyncAllItemConfigsToFirestore()
    {
        // 1. Quét tìm toàn bộ ItemConfigSO trong Assets/DataObject/Items
        string[] guids = AssetDatabase.FindAssets("t:ItemConfigSO", new[] { ITEMS_PATH });
        if (guids == null || guids.Length == 0)
        {
            // Fallback quét toàn bộ Assets/DataObject
            guids = AssetDatabase.FindAssets("t:ItemConfigSO", new[] { "Assets/DataObject" });
        }

        if (guids == null || guids.Length == 0)
        {
            EditorUtility.DisplayDialog("Thông báo", $"Không tìm thấy ScriptableObject ItemConfigSO nào trong {ITEMS_PATH}!", "OK");
            return;
        }

        List<ItemConfigData> configList = new List<ItemConfigData>();
        List<ItemConfigSO> soList = new List<ItemConfigSO>();
        string summary = "";

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ItemConfigSO itemSO = AssetDatabase.LoadAssetAtPath<ItemConfigSO>(path);
            if (itemSO == null || string.IsNullOrEmpty(itemSO.ItemId)) continue;

            ItemConfigData config = ItemConfigData.FromItemConfigSO(itemSO);
            configList.Add(config);
            soList.Add(itemSO);

            string effectInfo = itemSO.Type == ItemType.Consumable ? $"(+{itemSO.EffectValue} EXP/Energy)" : "";
            summary += $"- [{config.ItemId}] {config.ItemName} [{itemSO.Type}] {effectInfo}\n";
        }

        if (configList.Count == 0)
        {
            EditorUtility.DisplayDialog("Thông báo", "Không có ItemConfigSO hợp lệ (thiếu ItemId) để đồng bộ.", "OK");
            return;
        }

        bool confirm = EditorUtility.DisplayDialog(
            "Xác nhận Đồng Bộ Vật Phẩm lên Firestore",
            $"Tìm thấy {configList.Count} Vật phẩm tự tạo trong {ITEMS_PATH}:\n\n{summary}\nBạn có muốn ghi đè lên collection 'ItemConfigs' trên Firestore Master (default) không?",
            "Đồng Bộ Ngay",
            "Hủy"
        );

        if (!confirm) return;

        EditorUtility.DisplayProgressBar("Firebase Sync", "Đang đồng bộ danh mục vật phẩm lên Firestore (default)...", 0.5f);

        ItemConfigRepository.Instance.SaveAllItemConfigs(
            configList,
            onSuccess: () =>
            {
                EditorUtility.ClearProgressBar();

                // Đồng bộ luôn vào ItemDatabaseSO cho Runtime
                UpdateRuntimeItemDatabase(soList);

                EditorUtility.DisplayDialog("Thành Công", $"Đã đồng bộ thành công {configList.Count} vật phẩm lên Cloud Firestore collection 'ItemConfigs'!", "Tuyệt vời");
                Debug.Log($"<color=green><b>[ItemConfigSyncEditor] Đồng bộ thành công {configList.Count} ItemConfigs lên Firestore!</b></color>");
            },
            onFailure: error =>
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("Lỗi Đồng Bộ", $"Không thể đồng bộ lên Firestore:\n{error}", "Đóng");
                Debug.LogError($"[ItemConfigSyncEditor] Lỗi đồng bộ: {error}");
            }
        );
    }

    [MenuItem("Tools/Valkyria/Firebase/🔍 Xem Danh Sách Item Trên Firestore (Console)", false, 111)]
    [MenuItem("Tools/Firebase/🔍 Xem Danh Sách Item Trên Firestore (Console)", false, 111)]
    public static void FetchAllItemConfigsPreview()
    {
        Debug.Log("[ItemConfigSyncEditor] Đang lấy danh sách ItemConfigs từ Firestore Master (default)...");
        ItemConfigRepository.Instance.GetAllItemConfigs(
            onSuccess: list =>
            {
                Debug.Log($"<color=cyan><b>[ItemConfigSyncEditor] Firestore trả về {list.Count} vật phẩm:</b></color>");
                foreach (var it in list)
                {
                    Debug.Log($" • ID: {it.ItemId} | Name: {it.ItemName} | Type: {(ItemType)it.Type} | Rarity: {(ItemRarity)it.Rarity} | EffectVal: {it.EffectValue}");
                }
            },
            onFailure: err =>
            {
                Debug.LogError($"[ItemConfigSyncEditor] Lấy danh sách thất bại: {err}");
            }
        );
    }

    [MenuItem("Tools/Valkyria/Item/🗂️ Cập Nhật & Phân Loại ItemDatabase Theo Type", false, 2)]
    public static void RebuildAndOrganizeLocalDatabases()
    {
        var soList = CollectAllItemConfigs();
        if (soList.Count == 0)
        {
            EditorUtility.DisplayDialog("Thông báo", $"Không tìm thấy ScriptableObject ItemConfigSO nào trong {ITEMS_PATH}!", "OK");
            return;
        }

        UpdateRuntimeItemDatabase(soList);
        EditorUtility.DisplayDialog(
            "Thành Công",
            $"Đã cập nhật và tự phân loại {soList.Count} vật phẩm theo Type vào:\n" +
            $"• {RESOURCES_DIR}/ItemDatabase.asset\n" +
            "• Assets/DataObject/ItemsDatabase.asset",
            "OK"
        );
    }

    private static List<ItemConfigSO> CollectAllItemConfigs()
    {
        string[] guids = AssetDatabase.FindAssets("t:ItemConfigSO", new[] { ITEMS_PATH });
        if (guids == null || guids.Length == 0)
        {
            guids = AssetDatabase.FindAssets("t:ItemConfigSO", new[] { "Assets/DataObject" });
        }

        var list = new List<ItemConfigSO>();
        if (guids == null) return list;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ItemConfigSO itemSO = AssetDatabase.LoadAssetAtPath<ItemConfigSO>(path);
            if (itemSO != null && !string.IsNullOrEmpty(itemSO.ItemId))
            {
                list.Add(itemSO);
            }
        }
        return list;
    }

    /// <summary>
    /// Cập nhật các Item tự tạo này vào ItemDatabaseSO để Runtime client có thể nạp ngay.
    /// </summary>
    private static void UpdateRuntimeItemDatabase(List<ItemConfigSO> items)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }
        if (!AssetDatabase.IsValidFolder(RESOURCES_DIR))
        {
            AssetDatabase.CreateFolder("Assets/Resources", "Configs");
        }

        SyncDatabaseAsset($"{RESOURCES_DIR}/ItemDatabase.asset", createIfMissing: true, items);
        SyncDatabaseAsset("Assets/DataObject/ItemsDatabase.asset", createIfMissing: false, items);
        AssetDatabase.SaveAssets();
    }

    private static void SyncDatabaseAsset(string dbPath, bool createIfMissing, List<ItemConfigSO> items)
    {
        ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(dbPath);
        if (database == null)
        {
            if (!createIfMissing) return;
            database = ScriptableObject.CreateInstance<ItemDatabaseSO>();
            AssetDatabase.CreateAsset(database, dbPath);
        }

        foreach (var item in items)
        {
            database.RegisterItem(item);
        }

        database.OrganizeByType();
        EditorUtility.SetDirty(database);
    }
}
#endif

