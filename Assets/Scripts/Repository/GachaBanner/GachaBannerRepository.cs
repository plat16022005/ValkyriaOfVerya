using System;
using System.Collections.Generic;
using UnityEngine;
using Firebase.Auth;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Repository] Đọc cấu hình Banner Gacha từ Master Database "(default)" (Collection: "GachaBanners").
/// Cấu hình banner là dữ liệu công khai, chỉ đọc (Read-only phía Client) nên đọc trực tiếp Firestore SDK để tối ưu độ trễ.
/// </summary>
public class GachaBannerRepository : IGachaBannerRepository
{
    private const string COLLECTION_GACHA_BANNERS = "GachaBanners";

    public static GachaBannerRepository Instance { get; } = new GachaBannerRepository();

    [Serializable]
    private class RollHeroGachaPayload
    {
        public string serverId;
        public string seasonId;
        public string bannerId;
        public int rollCount;
        public bool isTutorialRoll;
    }

    [Serializable]
    private class GetGachaStatePayload
    {
        public string serverId;
    }

    /// <summary>
    /// Lấy mùa Banner Gacha đang hoạt động hiện tại từ Firestore "(default)".
    /// </summary>
    public void GetActiveSeason(Action<GachaSeasonDocument> onSuccess, Action<string> onFailure)
    {
        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_GACHA_BANNERS)
            .WhereEqualTo("IsActive", true)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    string error = task.Exception?.Flatten().InnerException?.Message
                                   ?? "Không thể tải dữ liệu GachaBanners từ Firestore.";
                    Debug.LogError($"[GachaBannerRepository] GetActiveSeason Error: {error}");
                    onFailure?.Invoke(error);
                    return;
                }

                QuerySnapshot snapshot = task.Result;
                var candidates = new List<GachaSeasonDocument>();

                if (snapshot != null && snapshot.Documents != null)
                {
                    foreach (DocumentSnapshot doc in snapshot.Documents)
                    {
                        var parsed = GachaSeasonDocument.FromSnapshot(doc);
                        if (parsed != null && parsed.IsActive)
                        {
                            candidates.Add(parsed);
                        }
                    }
                }

                if (candidates.Count == 0)
                {
                    Debug.LogWarning("[GachaBannerRepository] Không tìm thấy Season GachaBanner nào đang IsActive=true.");
                    onSuccess?.Invoke(null);
                    return;
                }

                GachaSeasonDocument selected = SelectBestActiveSeason(candidates);
                Debug.Log($"[GachaBannerRepository] Đã tải mùa banner '{selected.SeasonId}' (v{selected.Version}, {selected.Banners.Count} banners).");
                onSuccess?.Invoke(selected);
            });
    }

    private static GachaSeasonDocument SelectBestActiveSeason(List<GachaSeasonDocument> candidates)
    {
        DateTime utcNow = DateTime.UtcNow;

        // Ưu tiên mùa đang nằm trong khung giờ StartTime -> EndTime, sau đó theo Version giảm dần
        candidates.Sort((a, b) =>
        {
            bool aInSchedule = a.IsWithinSchedule(utcNow);
            bool bInSchedule = b.IsWithinSchedule(utcNow);
            int scheduleCmp = bInSchedule.CompareTo(aInSchedule);
            if (scheduleCmp != 0) return scheduleCmp;

            int verCmp = b.Version.CompareTo(a.Version);
            if (verCmp != 0) return verCmp;

            return string.Compare(b.LastUpdated, a.LastUpdated, StringComparison.Ordinal);
        });

        return candidates[0];
    }

    /// <summary>
    /// Đọc trạng thái Pity và tổng lượt quay từ Users/{userId}/UserData/GachaState trên Firestore Shard.
    /// </summary>
    public void FetchPlayerGachaState(string userId, string serverId, Action<PlayerGachaStateDocument> onSuccess, Action<string> onFailure)
    {
        if (string.IsNullOrEmpty(userId))
        {
            onFailure?.Invoke("UserId không hợp lệ khi tải GachaState.");
            return;
        }

        string normalizedServerId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim();
        var initService = FirebaseInitService.Instance;
        if (initService != null && !initService.IsInitialized)
        {
            initService.CheckAndFixDependencies(
                onSuccess: () => FetchPlayerGachaStateInternal(userId, normalizedServerId, onSuccess, onFailure),
                onFailure: initErr =>
                {
                    Debug.LogWarning($"[GachaBannerRepository] FirebaseInit thất bại khi tải GachaState: {initErr}");
                    onFailure?.Invoke(initErr);
                }
            );
            return;
        }

        FetchPlayerGachaStateInternal(userId, normalizedServerId, onSuccess, onFailure);
    }

    private void FetchPlayerGachaStateInternal(
        string userId,
        string normalizedServerId,
        Action<PlayerGachaStateDocument> onSuccess,
        Action<string> onFailure)
    {
        FirebaseUser currentUser = FirebaseAuth.DefaultInstance != null
            ? FirebaseAuth.DefaultInstance.CurrentUser
            : null;

        if (currentUser == null)
        {
            Debug.LogWarning($"[GachaBannerRepository] FetchPlayerGachaState: CurrentUser null (serverId={normalizedServerId}, userId={userId}).");
            onFailure?.Invoke("Người chơi chưa đăng nhập Firebase.");
            return;
        }

        if (!string.Equals(currentUser.UserId, userId, StringComparison.Ordinal))
        {
            Debug.LogWarning($"[GachaBannerRepository] FetchPlayerGachaState: userId không khớp (requested={userId}, authUid={currentUser.UserId}, serverId={normalizedServerId}).");
            onFailure?.Invoke("UserId không khớp với tài khoản Firebase đang đăng nhập.");
            return;
        }

        // Đảm bảo Auth ID token đã sẵn sàng trước khi gọi named Firestore shard
        currentUser.TokenAsync(false).ContinueWithOnMainThread(tokenTask =>
        {
            if (tokenTask.IsFaulted || tokenTask.IsCanceled || string.IsNullOrEmpty(tokenTask.Result))
            {
                string tokenErr = tokenTask.Exception?.Flatten().InnerException?.Message ?? "Không lấy được Auth token.";
                Debug.LogWarning($"[GachaBannerRepository] TokenAsync lỗi (serverId={normalizedServerId}, uid={currentUser.UserId}): {tokenErr}. Fallback sang getGachaState.");
                FetchPlayerGachaStateViaFunction(normalizedServerId, onSuccess, onFailure);
                return;
            }

            FirebaseFirestore db = ResolveShardFirestore(normalizedServerId, out string resolveErr);
            if (db == null)
            {
                Debug.LogWarning($"[GachaBannerRepository] ResolveShardFirestore lỗi (serverId={normalizedServerId}, uid={userId}): {resolveErr}. Fallback sang getGachaState.");
                FetchPlayerGachaStateViaFunction(normalizedServerId, onSuccess, onFailure);
                return;
            }

            db.Collection("Users")
                .Document(userId)
                .Collection("UserData")
                .Document("GachaState")
                .GetSnapshotAsync()
                .ContinueWithOnMainThread(task =>
                {
                    if (task.IsFaulted || task.IsCanceled)
                    {
                        string err = task.Exception?.Flatten().InnerException?.Message
                                     ?? "Không thể đọc trạng thái Pity Gacha từ Firestore.";
                        Debug.LogWarning($"[GachaBannerRepository] Direct FetchPlayerGachaState lỗi (serverId={normalizedServerId}, userId={userId}, authUid={currentUser.UserId}): {err}. Fallback sang Cloud Function 'getGachaState'...");
                        FetchPlayerGachaStateViaFunction(
                            normalizedServerId,
                            onSuccess,
                            fallbackErr => onFailure?.Invoke($"{err} (Fallback getGachaState lỗi: {fallbackErr})")
                        );
                        return;
                    }

                    PlayerGachaStateDocument doc = PlayerGachaStateDocument.FromSnapshot(task.Result);
                    onSuccess?.Invoke(doc);
                });
        });
    }

    private void FetchPlayerGachaStateViaFunction(
        string serverId,
        Action<PlayerGachaStateDocument> onSuccess,
        Action<string> onFailure)
    {
        var payload = new GetGachaStatePayload
        {
            serverId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim()
        };
        string json = JsonUtility.ToJson(payload);

        FirebaseFunctionsCaller.CallFunction(
            "getGachaState",
            json,
            onSuccess: responseJson =>
            {
                try
                {
                    var root = Valkyria.Utils.MiniJson.Deserialize(responseJson) as Dictionary<string, object>;
                    if (root == null || !root.TryGetValue("result", out object resObj) || !(resObj is Dictionary<string, object> resDict))
                    {
                        onFailure?.Invoke("Phản hồi từ Cloud Function 'getGachaState' không hợp lệ.");
                        return;
                    }

                    var stateDict = resDict.TryGetValue("gachaState", out object stateObj)
                        ? stateObj as Dictionary<string, object>
                        : null;
                    PlayerGachaStateDocument doc = PlayerGachaStateDocument.FromDictionary(stateDict);
                    onSuccess?.Invoke(doc);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[GachaBannerRepository] Lỗi phân giải getGachaState: {ex.Message}");
                    onFailure?.Invoke(ex.Message);
                }
            },
            onFailure: error =>
            {
                Debug.LogWarning($"[GachaBannerRepository] Cloud Function getGachaState thất bại: {error}");
                onFailure?.Invoke(error);
            }
        );
    }

    /// <summary>
    /// Gửi yêu cầu quay Gacha tới Cloud Function 'rollHeroGacha' (Server-Authoritative Transaction).
    /// </summary>
    public void RollHeroGacha(string serverId, string seasonId, string bannerId, int rollCount, Action<GachaRollOutcome> onSuccess, Action<string> onFailure, bool isTutorialRoll = false)
    {
        var payload = new RollHeroGachaPayload
        {
            serverId = string.IsNullOrEmpty(serverId) ? "server-1" : serverId,
            seasonId = seasonId ?? "",
            bannerId = bannerId ?? "",
            rollCount = rollCount,
            isTutorialRoll = isTutorialRoll
        };

        string json = JsonUtility.ToJson(payload);
        FirebaseFunctionsCaller.CallFunction(
            "rollHeroGacha",
            json,
            onSuccess: responseJson =>
            {
                try
                {
                    var root = Valkyria.Utils.MiniJson.Deserialize(responseJson) as Dictionary<string, object>;
                    if (root == null || !root.TryGetValue("result", out object resObj) || !(resObj is Dictionary<string, object> resDict))
                    {
                        onFailure?.Invoke("Phản hồi từ Cloud Function 'rollHeroGacha' không hợp lệ.");
                        return;
                    }

                    GachaRollOutcome outcome = GachaRollOutcome.FromCallableResponse(resDict);
                    if (outcome == null || !outcome.Success)
                    {
                        onFailure?.Invoke(outcome != null && !string.IsNullOrEmpty(outcome.Message)
                            ? outcome.Message
                            : "Quay Gacha thất bại.");
                        return;
                    }

                    onSuccess?.Invoke(outcome);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[GachaBannerRepository] Lỗi phân giải kết quả rollHeroGacha: {ex.Message}");
                    onFailure?.Invoke(ex.Message);
                }
            },
            onFailure: error =>
            {
                Debug.LogWarning($"[GachaBannerRepository] RollHeroGacha thất bại: {error}");
                onFailure?.Invoke(error);
            }
        );
    }

    private static FirebaseFirestore ResolveShardFirestore(string serverId, out string errorReason)
    {
        errorReason = null;
        if (string.IsNullOrWhiteSpace(serverId) || serverId.Trim().Equals("(default)", StringComparison.OrdinalIgnoreCase))
        {
            errorReason = $"ServerId không hợp lệ cho Shard UserData: '{serverId ?? "null"}'.";
            return null;
        }

        string trimmedServerId = serverId.Trim();
        try
        {
            // Luôn lấy đúng named database của Shard, tuyệt đối không âm thầm fallback về (default)
            return FirebaseFirestore.GetInstance(trimmedServerId);
        }
        catch (Exception ex)
        {
            errorReason = ex.Message;
            return null;
        }
    }
}

