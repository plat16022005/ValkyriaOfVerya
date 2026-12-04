#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Tự động đồng bộ <see cref="ItemDatabaseSO"/> trước khi Build Player
/// để đảm bảo toàn bộ ScriptableObject <see cref="ItemConfigSO"/> và Sprite Icon (bao gồm Mảnh Tướng)
/// luôn được đóng gói vào bản build Android / Standalone.
/// </summary>
public class BuildAssetSyncPreprocess : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        SyncAllItemDatabases(logDetails: true);
    }

    [MenuItem("Valkyria/Sync ItemDatabase & Config Assets")]
    public static void SyncFromMenu()
    {
        int count = SyncAllItemDatabases(logDetails: true);
        Debug.Log($"[BuildAssetSyncPreprocess] Đã đồng bộ xong {count} vật phẩm vào ItemDatabase.");
    }

    public static int SyncAllItemDatabases(bool logDetails)
    {
        string[] candidatePaths = new[]
        {
            "Assets/Resources/Configs/ItemDatabase.asset",
            "Assets/DataObject/ItemsDatabase.asset"
        };

        int totalPrimaryCount = 0;
        var missingIconIds = new List<string>();

        for (int p = 0; p < candidatePaths.Length; p++)
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(candidatePaths[p]);
            if (db == null) continue;

            db.AutoPopulateFromProject();
            List<ItemConfigSO> items = db.GetAllLocalItems();

            if (p == 0)
            {
                totalPrimaryCount = items != null ? items.Count : 0;
                if (items != null)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        var item = items[i];
                        if (item != null && item.Icon == null)
                        {
                            missingIconIds.Add(item.ItemId);
                        }
                    }
                }
            }
        }

        AssetDatabase.SaveAssets();

        if (logDetails)
        {
            if (missingIconIds.Count > 0)
            {
                Debug.LogWarning($"[BuildAssetSyncPreprocess] Các vật phẩm sau chưa có Icon: {string.Join(", ", missingIconIds)}");
            }
            else
            {
                Debug.Log($"[BuildAssetSyncPreprocess] Đã đồng bộ {totalPrimaryCount} ItemConfigSO (0 thiếu Icon) trước khi build.");
            }
        }

        return totalPrimaryCount;
    }
}
#endif
