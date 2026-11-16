using System;
using System.Collections.Generic;
using UnityEngine;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Repository] Thao tác trực tiếp với Cloud Firestore để lấy và lưu cấu hình Tướng (collection: "HeroConfigs").
/// </summary>
public class HeroConfigRepository : IHeroConfigRepository
{
    private const string COLLECTION_HERO_CONFIGS = "HeroConfigs";

    // ── Singleton Instance ───────────────────────────────────────────────────
    public static HeroConfigRepository Instance { get; } = new HeroConfigRepository();

    /// <summary>
    /// Lấy toàn bộ danh sách cấu hình tướng từ Firestore (collection HeroConfigs).
    /// </summary>
    public void GetAllHeroConfigs(Action<List<HeroConfigData>> onSuccess, Action<string> onFailure)
    {
        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_HERO_CONFIGS)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    string error = task.Exception?.Flatten().InnerException?.Message
                                   ?? "Không thể tải danh sách HeroConfig từ Firestore.";
                    Debug.LogError($"[HeroConfigRepository] GetAllHeroConfigs Error: {error}");
                    onFailure?.Invoke(error);
                    return;
                }

                QuerySnapshot snapshot = task.Result;
                List<HeroConfigData> list = new List<HeroConfigData>();

                if (snapshot != null && snapshot.Documents != null)
                {
                    foreach (DocumentSnapshot doc in snapshot.Documents)
                    {
                        if (!doc.Exists) continue;
                        HeroConfigData data = HeroConfigData.FromSnapshot(doc);
                        if (data != null && !string.IsNullOrEmpty(data.HeroId))
                        {
                            list.Add(data);
                        }
                    }
                }

                Debug.Log($"[HeroConfigRepository] Tải cấu hình tướng thành công. Tổng số: {list.Count}");
                onSuccess?.Invoke(list);
            });
    }

    /// <summary>
    /// Lưu hoặc cập nhật một cấu hình tướng lên Firestore.
    /// </summary>
    public void SaveHeroConfig(HeroConfigData config, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (config == null || string.IsNullOrEmpty(config.HeroId))
        {
            onFailure?.Invoke("HeroConfig hoặc HeroId không hợp lệ.");
            return;
        }

        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_HERO_CONFIGS)
            .Document(config.HeroId)
            .SetAsync(config.ToFirestoreDictionary(), SetOptions.MergeAll)
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    string error = task.Exception?.Flatten().InnerException?.Message
                                   ?? $"Lỗi khi lưu HeroConfig '{config.HeroId}' lên Firestore.";
                    Debug.LogError($"[HeroConfigRepository] SaveHeroConfig Error: {error}");
                    onFailure?.Invoke(error);
                    return;
                }

                Debug.Log($"[HeroConfigRepository] Đã lưu HeroConfig '{config.HeroId}' lên Firestore.");
                onSuccess?.Invoke();
            });
    }

    /// <summary>
    /// Đồng bộ hàng loạt (Batch write) danh sách cấu hình tướng lên Firestore trong 1 giao dịch.
    /// </summary>
    public void SaveAllHeroConfigs(List<HeroConfigData> configs, Action onSuccess = null, Action<string> onFailure = null)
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
            if (config == null || string.IsNullOrEmpty(config.HeroId)) continue;
            var docRef = db.Collection(COLLECTION_HERO_CONFIGS).Document(config.HeroId);
            batch.Set(docRef, config.ToFirestoreDictionary(), SetOptions.MergeAll);
        }

        batch.CommitAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                string error = task.Exception?.Flatten().InnerException?.Message
                               ?? "Lỗi khi đồng bộ hàng loạt HeroConfig lên Firestore.";
                Debug.LogError($"[HeroConfigRepository] SaveAllHeroConfigs Error: {error}");
                onFailure?.Invoke(error);
                return;
            }

            Debug.Log($"[HeroConfigRepository] Đồng bộ thành công {configs.Count} tướng lên Firestore.");
            onSuccess?.Invoke();
        });
    }
}
