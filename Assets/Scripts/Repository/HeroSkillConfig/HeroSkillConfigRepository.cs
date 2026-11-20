using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Repository] Thao tác trực tiếp với Cloud Firestore tại Database Master "(default)"
/// để đọc và lưu thông tin Kỹ năng Nhân vật tại đường dẫn:
/// "HeroConfigs/{heroId}/Profile/info" (trường mảng "Skills": [{ name, type, desc }]).
/// </summary>
public class HeroSkillConfigRepository
{
    private const string COLLECTION_HERO_CONFIGS = "HeroConfigs";
    private const string SUBCOLLECTION_PROFILE = "Profile";
    private const string DOCUMENT_INFO = "info";

    private static readonly string[] DEFAULT_HERO_IDS = new[]
    {
        "hero_hitomi",
        "hero_ayu",
        "hero_irina",
        "hero_mika",
        "hero_neve",
        "hero_setsuna",
        "hero_yuki",
        "hero_yuuha"
    };

    public static HeroSkillConfigRepository Instance { get; } = new HeroSkillConfigRepository();

    /// <summary>
    /// Lấy toàn bộ thông tin Kỹ năng & Profile của tất cả các Tướng từ đường dẫn:
    /// "HeroConfigs/{heroId}/Profile/info" trên Cloud Firestore.
    /// Thực thi đọc song song (Task.WhenAll) cho toàn bộ danh sách Tướng để đạt tốc độ nhanh nhất.
    /// </summary>
    public void GetAllHeroSkillConfigs(Action<List<HeroSkillConfigData>> onSuccess, Action<string> onFailure)
    {
        var db = FirebaseFirestore.DefaultInstance;

        // 1. Thu thập danh sách HeroId cần tải (kết hợp từ SystemConfigManager Cache và danh sách tướng mặc định)
        var heroIdSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string id in DEFAULT_HERO_IDS)
        {
            heroIdSet.Add(id);
        }

        if (SystemConfigManager.HasInstance)
        {
            var rawHeroes = SystemConfigManager.Instance.GetAllRawConfigs();
            if (rawHeroes != null)
            {
                foreach (var h in rawHeroes)
                {
                    if (h != null && !string.IsNullOrEmpty(h.HeroId))
                    {
                        heroIdSet.Add(h.HeroId.Trim());
                    }
                }
            }

            var statHeroes = SystemConfigManager.Instance.GetAllHeroStats();
            if (statHeroes != null)
            {
                foreach (var s in statHeroes)
                {
                    if (s != null && !string.IsNullOrEmpty(s.HeroId))
                    {
                        heroIdSet.Add(s.HeroId.Trim());
                    }
                }
            }
        }

        if (PlayerDataManager.Instance != null &&
            PlayerDataManager.Instance.Heroes != null &&
            PlayerDataManager.Instance.Heroes.Heroes != null)
        {
            foreach (var kvp in PlayerDataManager.Instance.Heroes.Heroes)
            {
                if (kvp.Value != null && !string.IsNullOrEmpty(kvp.Value.HeroId))
                {
                    heroIdSet.Add(kvp.Value.HeroId.Trim());
                }
            }
        }

        var heroIds = new List<string>(heroIdSet);
        var tasks = new List<Task<DocumentSnapshot>>(heroIds.Count);

        for (int i = 0; i < heroIds.Count; i++)
        {
            string hId = heroIds[i];
            DocumentReference infoRef = db
                .Collection(COLLECTION_HERO_CONFIGS)
                .Document(hId)
                .Collection(SUBCOLLECTION_PROFILE)
                .Document(DOCUMENT_INFO);

            tasks.Add(infoRef.GetSnapshotAsync());
        }

        Task.WhenAll(tasks).ContinueWithOnMainThread(completed =>
        {
            var list = new List<HeroSkillConfigData>();
            int faultedCount = 0;
            string firstError = null;

            for (int i = 0; i < tasks.Count; i++)
            {
                var t = tasks[i];
                if (t.IsCompletedSuccessfully)
                {
                    if (t.Result != null && t.Result.Exists)
                    {
                        string hId = heroIds[i];
                        var parsed = HeroSkillConfigData.FromSnapshot(t.Result, hId);
                        if (parsed != null && !string.IsNullOrEmpty(parsed.HeroId))
                        {
                            list.Add(parsed);
                        }
                    }
                }
                else
                {
                    faultedCount++;
                    if (firstError == null)
                    {
                        firstError = t.Exception?.Flatten().InnerException?.Message
                                     ?? (t.IsCanceled ? "Tác vụ bị hủy." : "Lỗi đọc Firestore.");
                    }
                }
            }

            if (list.Count == 0 && faultedCount == tasks.Count && tasks.Count > 0)
            {
                string err = firstError ?? "Không thể tải HeroConfigs/{heroId}/Profile/info từ Firestore.";
                Debug.LogWarning($"[HeroSkillConfigRepository] GetAllHeroSkillConfigs lỗi: {err}");
                onFailure?.Invoke(err);
                return;
            }

            if (faultedCount > 0)
            {
                Debug.LogWarning($"[HeroSkillConfigRepository] Có {faultedCount}/{tasks.Count} tướng không tải được Profile/info: {firstError}");
            }

            Debug.Log($"[HeroSkillConfigRepository] Đã tải thành công {list.Count}/{heroIds.Count} document 'HeroConfigs/{{heroId}}/Profile/info' từ Firestore.");
            onSuccess?.Invoke(list);
        });
    }

    /// <summary>
    /// Lấy trực tiếp thông tin "HeroConfigs/{heroId}/Profile/info" của một Tướng cụ thể từ Firestore.
    /// </summary>
    public void GetHeroSkillConfigById(string heroId, Action<HeroSkillConfigData> onSuccess, Action<string> onFailure = null)
    {
        if (string.IsNullOrEmpty(heroId))
        {
            onFailure?.Invoke("HeroId không hợp lệ.");
            return;
        }

        string cleanHeroId = heroId.Trim();
        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_HERO_CONFIGS)
            .Document(cleanHeroId)
            .Collection(SUBCOLLECTION_PROFILE)
            .Document(DOCUMENT_INFO)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    string err = task.Exception?.Flatten().InnerException?.Message
                                 ?? $"Không thể tải HeroConfigs/{cleanHeroId}/Profile/info.";
                    onFailure?.Invoke(err);
                    return;
                }

                DocumentSnapshot snap = task.Result;
                if (snap == null || !snap.Exists)
                {
                    onSuccess?.Invoke(null);
                    return;
                }

                var data = HeroSkillConfigData.FromSnapshot(snap, cleanHeroId);
                onSuccess?.Invoke(data);
            });
    }

    /// <summary>
    /// Đồng bộ hàng loạt (Batch Write) danh sách Skills [{ name, type, desc }] vào
    /// đường dẫn "HeroConfigs/{heroId}/Profile/info" trên Firestore Master "(default)".
    /// Dùng SetOptions.MergeAll để giữ nguyên các trường Cv, Image, Lore, Quote, ReleaseVersion trên Web.
    /// </summary>
    public void SaveAllHeroSkillConfigs(List<HeroSkillConfigData> configs, Action onSuccess = null, Action<string> onFailure = null)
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

            DocumentReference infoRef = db
                .Collection(COLLECTION_HERO_CONFIGS)
                .Document(config.HeroId.Trim())
                .Collection(SUBCOLLECTION_PROFILE)
                .Document(DOCUMENT_INFO);

            batch.Set(infoRef, config.ToFirestoreDictionary(), SetOptions.MergeAll);
        }

        batch.CommitAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                string err = task.Exception?.Flatten().InnerException?.Message
                             ?? "Lỗi khi ghi batch vào HeroConfigs/{heroId}/Profile/info.";
                Debug.LogError($"[HeroSkillConfigRepository] SaveAllHeroSkillConfigs thất bại: {err}");
                onFailure?.Invoke(err);
                return;
            }

            Debug.Log($"[HeroSkillConfigRepository] Đã đồng bộ thành công {configs.Count} bộ kỹ năng vào 'HeroConfigs/{{heroId}}/Profile/info' trên Firestore!");
            onSuccess?.Invoke();
        });
    }
}
