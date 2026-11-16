using System;
using System.Collections.Generic;
using UnityEngine;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Repository] Thao tác trực tiếp với Cloud Firestore tại Database Master "(default)" 
/// để lấy và lưu cấu hình danh mục Vật phẩm (collection: "ItemConfigs").
/// </summary>
public class ItemConfigRepository
{
    private const string COLLECTION_ITEM_CONFIGS = "ItemConfigs";

    public static ItemConfigRepository Instance { get; } = new ItemConfigRepository();

    /// <summary>
    /// Lấy toàn bộ danh sách cấu hình vật phẩm từ Firestore (collection: ItemConfigs).
    /// </summary>
    public void GetAllItemConfigs(Action<List<ItemConfigData>> onSuccess, Action<string> onFailure)
    {
        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_ITEM_CONFIGS)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    string err = task.Exception != null ? task.Exception.GetBaseException().Message : "Lỗi không xác định khi tải ItemConfigs";
                    Debug.LogError($"[ItemConfigRepository] GetAllItemConfigs thất bại: {err}");
                    onFailure?.Invoke(err);
                    return;
                }

                var list = new List<ItemConfigData>();
                foreach (var docSnap in task.Result.Documents)
                {
                    if (docSnap.Exists)
                    {
                        var data = docSnap.ConvertTo<ItemConfigData>();
                        if (data != null)
                        {
                            if (string.IsNullOrEmpty(data.ItemId)) data.ItemId = docSnap.Id;
                            list.Add(data);
                        }
                    }
                }

                Debug.Log($"[ItemConfigRepository] Đã tải thành công {list.Count} ItemConfigs từ Firestore.");
                onSuccess?.Invoke(list);
            });
    }

    /// <summary>
    /// Đồng bộ hàng loạt (Batch Write) danh sách ItemConfigs lên Firestore Master "(default)".
    /// </summary>
    public void SaveAllItemConfigs(List<ItemConfigData> configs, Action onSuccess, Action<string> onFailure)
    {
        if (configs == null || configs.Count == 0)
        {
            onSuccess?.Invoke();
            return;
        }

        var db = FirebaseFirestore.DefaultInstance;
        var batch = db.StartBatch();

        foreach (var config in configs)
        {
            if (string.IsNullOrEmpty(config.ItemId)) continue;
            var docRef = db.Collection(COLLECTION_ITEM_CONFIGS).Document(config.ItemId);
            batch.Set(docRef, config.ToFirestoreDictionary(), SetOptions.MergeAll);
        }

        batch.CommitAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                string err = task.Exception != null ? task.Exception.GetBaseException().Message : "Lỗi khi ghi batch ItemConfigs";
                Debug.LogError($"[ItemConfigRepository] Batch commit thất bại: {err}");
                onFailure?.Invoke(err);
                return;
            }

            Debug.Log($"[ItemConfigRepository] Đã ghi thành công {configs.Count} ItemConfigs lên Firestore!");
            onSuccess?.Invoke();
        });
    }
}

