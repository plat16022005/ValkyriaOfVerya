using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Firebase.Auth;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Repository] Truy xuất dữ liệu Hòm thư theo Kiến trúc Hòm Thư Lai (Hybrid Mailbox Architecture):
/// - Đọc trực tiếp song song từ Firestore Shard:
///   1) Mailbox (where Status == 'SENT' && Type == 'global')
///   2) Users/{userId}/Mailbox (where Status == 'SENT')
///   3) Users/{userId}/UserData/MailState
/// - Tự động fallback sang Cloud Function 'getPlayerMailbox' nếu cần.
/// - Lắng nghe Real-time Snapshot Listener để hiển thị chấm đỏ và thư mới ngay khi Web CMS phát thư.
/// - Mọi thao tác Ghi / Nhận thưởng đều thực thi qua Cloud Functions ('markMailRead', 'claimMailReward', 'claimAllMailRewards').
/// </summary>
public class MailRepository : IMailRepository
{
    public static MailRepository Instance { get; } = new MailRepository();

    private readonly List<ListenerRegistration> activeListeners = new List<ListenerRegistration>();
    private string listeningUserId = "";
    private string listeningServerId = "";

    private List<DocumentSnapshot> latestGlobalDocs;
    private List<DocumentSnapshot> latestPersonalDocs;
    private PlayerMailStateDocument latestMailState;
    private bool hasGlobalSnapshot;
    private bool hasPersonalSnapshot;
    private bool hasStateSnapshot;

    [Serializable]
    private class ServerOnlyPayload
    {
        public string serverId;
    }

    [Serializable]
    private class MailActionPayload
    {
        public string serverId;
        public string mailId;
    }

    public void FetchPlayerMailbox(
        string userId,
        string serverId,
        Action<List<SystemMailData>, PlayerMailStateDocument> onSuccess,
        Action<string> onFailure)
    {
        string cleanServerId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(userId))
        {
            FetchViaCloudFunction(cleanServerId, onSuccess, onFailure);
            return;
        }

        FirebaseUser currentUser = FirebaseAuth.DefaultInstance != null
            ? FirebaseAuth.DefaultInstance.CurrentUser
            : null;

        if (currentUser == null)
        {
            onFailure?.Invoke("Người chơi chưa đăng nhập Firebase.");
            return;
        }

        FirebaseFirestore db = ResolveShardFirestore(cleanServerId);
        if (db == null)
        {
            FetchViaCloudFunction(cleanServerId, onSuccess, onFailure);
            return;
        }

        // Theo firestore.server.rules:
        // - Mailbox/{mailId} yêu cầu Status == 'SENT' && Type == 'global' đối với người chơi thường
        // - Users/{userId}/Mailbox/{mailId} yêu cầu isOwner(userId) && Status == 'SENT'
        Task<QuerySnapshot> taskGlobal = db.Collection("Mailbox")
            .WhereEqualTo("Status", "SENT")
            .WhereEqualTo("Type", "global")
            .GetSnapshotAsync();

        Task<QuerySnapshot> taskPersonal = db.Collection("Users")
            .Document(userId)
            .Collection("Mailbox")
            .WhereEqualTo("Status", "SENT")
            .GetSnapshotAsync();

        Task<DocumentSnapshot> taskState = db.Collection("Users")
            .Document(userId)
            .Collection("UserData")
            .Document("MailState")
            .GetSnapshotAsync();

        Task.WhenAll(taskGlobal, taskPersonal, taskState).ContinueWithOnMainThread(completed =>
        {
            if (completed.IsFaulted || completed.IsCanceled)
            {
                string directErr = completed.Exception?.Flatten().InnerException?.Message ?? "Lỗi đọc Firestore Mailbox.";
                Debug.LogWarning($"[MailRepository] Đọc trực tiếp Firestore Mailbox gặp lỗi ({directErr}), chuyển sang Cloud Function 'getPlayerMailbox'...");
                FetchViaCloudFunction(
                    cleanServerId,
                    onSuccess,
                    fnErr => onFailure?.Invoke(directErr));
                return;
            }

            try
            {
                PlayerMailStateDocument mailState = taskState.Result != null && taskState.Result.Exists
                    ? PlayerMailStateDocument.FromDictionary(taskState.Result.ToDictionary())
                    : new PlayerMailStateDocument();

                var list = BuildMergedMailbox(
                    cleanServerId,
                    taskGlobal.Result != null ? taskGlobal.Result.Documents : null,
                    taskPersonal.Result != null ? taskPersonal.Result.Documents : null,
                    mailState);
                onSuccess?.Invoke(list, mailState);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MailRepository] Lỗi phân giải dữ liệu Mailbox trực tiếp: {ex.Message}. Fallback sang Cloud Function...");
                FetchViaCloudFunction(cleanServerId, onSuccess, onFailure);
            }
        });
    }

    private void FetchViaCloudFunction(
        string serverId,
        Action<List<SystemMailData>, PlayerMailStateDocument> onSuccess,
        Action<string> onFailure)
    {
        string json = JsonUtility.ToJson(new ServerOnlyPayload { serverId = serverId });
        FirebaseFunctionsCaller.CallFunction(
            "getPlayerMailbox",
            json,
            onSuccess: responseJson =>
            {
                try
                {
                    var root = Valkyria.Utils.MiniJson.Deserialize(responseJson) as Dictionary<string, object>;
                    if (root == null || !root.TryGetValue("result", out object resObj) || !(resObj is Dictionary<string, object> res))
                    {
                        onFailure?.Invoke("Phản hồi getPlayerMailbox không hợp lệ.");
                        return;
                    }

                    PlayerMailStateDocument mailState = res.TryGetValue("mailState", out object stateObj) && stateObj is Dictionary<string, object> stateDict
                        ? PlayerMailStateDocument.FromDictionary(stateDict)
                        : new PlayerMailStateDocument();

                    var list = new List<SystemMailData>();
                    DateTime utcNow = DateTime.UtcNow;

                    if (res.TryGetValue("mails", out object mailsObj) && mailsObj is IEnumerable<object> rawList)
                    {
                        foreach (object item in rawList)
                        {
                            if (item is IDictionary<string, object> mDict)
                            {
                                var parsed = SystemMailData.FromDictionary("", mDict, serverId, "", mailState);
                                if (parsed != null && parsed.IsActiveAndValid(utcNow))
                                {
                                    list.Add(parsed);
                                }
                            }
                        }
                    }

                    SortMailList(list);
                    onSuccess?.Invoke(list, mailState);
                }
                catch (Exception ex)
                {
                    onFailure?.Invoke(ex.Message);
                }
            },
            onFailure: err => onFailure?.Invoke(err));
    }

    private static List<SystemMailData> BuildMergedMailbox(
        string cleanServerId,
        IEnumerable<DocumentSnapshot> globalDocs,
        IEnumerable<DocumentSnapshot> personalDocs,
        PlayerMailStateDocument mailState)
    {
        var byId = new Dictionary<string, SystemMailData>(StringComparer.Ordinal);
        DateTime utcNow = DateTime.UtcNow;

        if (globalDocs != null)
        {
            foreach (DocumentSnapshot doc in globalDocs)
            {
                if (doc == null || !doc.Exists) continue;
                var parsed = SystemMailData.FromDictionary(doc.Id, doc.ToDictionary(), cleanServerId, "global", mailState);
                if (parsed != null && parsed.IsActiveAndValid(utcNow))
                {
                    byId[parsed.MailId] = parsed;
                }
            }
        }

        if (personalDocs != null)
        {
            foreach (DocumentSnapshot doc in personalDocs)
            {
                if (doc == null || !doc.Exists) continue;
                var parsed = SystemMailData.FromDictionary(doc.Id, doc.ToDictionary(), cleanServerId, "personal", mailState);
                if (parsed != null && parsed.IsActiveAndValid(utcNow))
                {
                    byId[parsed.MailId] = parsed;
                }
            }
        }

        var list = new List<SystemMailData>(byId.Values);
        SortMailList(list);
        return list;
    }

    public bool IsListeningFor(string userId, string serverId)
    {
        string cleanServerId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant();
        return activeListeners.Count > 0 &&
               !string.IsNullOrWhiteSpace(userId) &&
               string.Equals(listeningUserId, userId, StringComparison.Ordinal) &&
               string.Equals(listeningServerId, cleanServerId, StringComparison.OrdinalIgnoreCase);
    }

    public void StartRealtimeListeners(
        string userId,
        string serverId,
        Action onChanged)
    {
        StartRealtimeListeners(
            userId,
            serverId,
            onSnapshotUpdated: (_, __) => onChanged?.Invoke(),
            onError: null);
    }

    public bool StartRealtimeListeners(
        string userId,
        string serverId,
        Action<List<SystemMailData>, PlayerMailStateDocument> onSnapshotUpdated,
        Action<string> onError = null)
    {
        string cleanServerId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(userId)) return false;

        if (IsListeningFor(userId, cleanServerId))
        {
            return true;
        }

        StopRealtimeListeners();
        listeningUserId = userId;
        listeningServerId = cleanServerId;

        FirebaseFirestore db = ResolveShardFirestore(cleanServerId);
        if (db == null)
        {
            listeningUserId = "";
            listeningServerId = "";
            return false;
        }

        Action tryEmit = () =>
        {
            if (!hasGlobalSnapshot || !hasPersonalSnapshot || !hasStateSnapshot) return;
            PlayerMailStateDocument state = latestMailState ?? new PlayerMailStateDocument();
            List<SystemMailData> merged = BuildMergedMailbox(
                cleanServerId,
                latestGlobalDocs,
                latestPersonalDocs,
                state);
            onSnapshotUpdated?.Invoke(merged, state);
        };

        try
        {
            var globalListener = db.Collection("Mailbox")
                .WhereEqualTo("Status", "SENT")
                .WhereEqualTo("Type", "global")
                .Listen(snapshot =>
                {
                    latestGlobalDocs = snapshot != null && snapshot.Documents != null
                        ? new List<DocumentSnapshot>(snapshot.Documents)
                        : new List<DocumentSnapshot>();
                    hasGlobalSnapshot = true;
                    tryEmit();
                });
            activeListeners.Add(globalListener);

            var personalListener = db.Collection("Users")
                .Document(userId)
                .Collection("Mailbox")
                .WhereEqualTo("Status", "SENT")
                .Listen(snapshot =>
                {
                    latestPersonalDocs = snapshot != null && snapshot.Documents != null
                        ? new List<DocumentSnapshot>(snapshot.Documents)
                        : new List<DocumentSnapshot>();
                    hasPersonalSnapshot = true;
                    tryEmit();
                });
            activeListeners.Add(personalListener);

            var stateListener = db.Collection("Users")
                .Document(userId)
                .Collection("UserData")
                .Document("MailState")
                .Listen(snapshot =>
                {
                    latestMailState = snapshot != null && snapshot.Exists
                        ? PlayerMailStateDocument.FromDictionary(snapshot.ToDictionary())
                        : new PlayerMailStateDocument();
                    hasStateSnapshot = true;
                    tryEmit();
                });
            activeListeners.Add(stateListener);
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[MailRepository] Không thể khởi tạo Realtime Listener cho Mailbox: {ex.Message}");
            StopRealtimeListeners();
            onError?.Invoke(ex.Message);
            return false;
        }
    }

    public void StopRealtimeListeners()
    {
        for (int i = 0; i < activeListeners.Count; i++)
        {
            try { activeListeners[i]?.Stop(); }
            catch { }
        }
        activeListeners.Clear();
        listeningUserId = "";
        listeningServerId = "";
        latestGlobalDocs = null;
        latestPersonalDocs = null;
        latestMailState = null;
        hasGlobalSnapshot = false;
        hasPersonalSnapshot = false;
        hasStateSnapshot = false;
    }

    public void MarkMailRead(
        string serverId,
        string mailId,
        Action onSuccess = null,
        Action<string> onFailure = null)
    {
        if (string.IsNullOrWhiteSpace(mailId))
        {
            onFailure?.Invoke("Mã thư không hợp lệ.");
            return;
        }

        string payload = JsonUtility.ToJson(new MailActionPayload
        {
            serverId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant(),
            mailId = mailId.Trim()
        });

        FirebaseFunctionsCaller.CallFunction(
            "markMailRead",
            payload,
            onSuccess: _ => onSuccess?.Invoke(),
            onFailure: err => onFailure?.Invoke(err));
    }

    public void ClaimMailReward(
        string serverId,
        string mailId,
        Action<MailClaimOutcome> onSuccess,
        Action<string> onFailure)
    {
        if (string.IsNullOrWhiteSpace(mailId))
        {
            onFailure?.Invoke("Mã thư không hợp lệ.");
            return;
        }

        string payload = JsonUtility.ToJson(new MailActionPayload
        {
            serverId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant(),
            mailId = mailId.Trim()
        });

        FirebaseFunctionsCaller.CallFunction(
            "claimMailReward",
            payload,
            onSuccess: responseJson => ParseClaimResponse(responseJson, mailId.Trim(), onSuccess, onFailure),
            onFailure: err => onFailure?.Invoke(err));
    }

    public void ClaimAllMailRewards(
        string serverId,
        Action<MailClaimOutcome> onSuccess,
        Action<string> onFailure)
    {
        string payload = JsonUtility.ToJson(new ServerOnlyPayload
        {
            serverId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant()
        });

        FirebaseFunctionsCaller.CallFunction(
            "claimAllMailRewards",
            payload,
            onSuccess: responseJson => ParseClaimResponse(responseJson, null, onSuccess, onFailure),
            onFailure: err => onFailure?.Invoke(err));
    }

    private static void ParseClaimResponse(
        string responseJson,
        string singleMailId,
        Action<MailClaimOutcome> onSuccess,
        Action<string> onFailure)
    {
        try
        {
            var root = Valkyria.Utils.MiniJson.Deserialize(responseJson) as Dictionary<string, object>;
            if (root == null || !root.TryGetValue("result", out object resObj) || !(resObj is Dictionary<string, object> res))
            {
                onFailure?.Invoke("Phản hồi nhận thưởng thư từ máy chủ không hợp lệ.");
                return;
            }

            var outcome = new MailClaimOutcome
            {
                Success = SystemMailRewardItemData.TryGetBool(res, true, "success"),
                Message = SystemMailRewardItemData.TryGetString(res, "message")
            };

            if (res.TryGetValue("data", out object dataObj) && dataObj is Dictionary<string, object> data)
            {
                outcome.ClaimedAt = SystemMailRewardItemData.TryGetString(data, "claimedAt");
                if (string.IsNullOrEmpty(outcome.ClaimedAt))
                {
                    outcome.ClaimedAt = DateTime.UtcNow.ToString("o");
                }

                if (!string.IsNullOrEmpty(singleMailId))
                {
                    outcome.ClaimedMailIds.Add(singleMailId);
                }
                else if (data.TryGetValue("claimedMailIds", out object idsObj) && idsObj is IEnumerable<object> idList)
                {
                    foreach (object idItem in idList)
                    {
                        if (idItem != null && !string.IsNullOrWhiteSpace(idItem.ToString()))
                        {
                            outcome.ClaimedMailIds.Add(idItem.ToString().Trim());
                        }
                    }
                }

                if (data.TryGetValue("rewards", out object rewObj) && rewObj is IDictionary<string, object> rewDict)
                {
                    outcome.TotalRewards = SystemMailRewardsData.FromDictionary(rewDict);
                }

                // Đồng bộ ngay Wallet, Inventory, Equipments trả về từ Server vào PlayerDataManager
                var mgr = PlayerDataManager.Instance;
                if (mgr != null)
                {
                    if (data.TryGetValue("wallet", out object wObj) && wObj is IDictionary<string, object> wDict)
                    {
                        mgr.ApplyWallet(PlayerWalletDocument.FromDictionary(wDict));
                    }

                    if (data.TryGetValue("inventory", out object invObj) && invObj is IDictionary<string, object> invDict)
                    {
                        mgr.ApplyInventory(PlayerInventoryDocument.FromDictionary(invDict));
                        InventoryService.Instance?.NotifyInventoryChanged();
                    }

                    if (data.TryGetValue("createdEquipments", out object eqObj) && eqObj is IDictionary<string, object> eqDict && eqDict.Count > 0)
                    {
                        if (mgr.Equipments == null)
                        {
                            mgr.ApplyEquipments(PlayerEquipmentsDocument.FromDictionary(eqDict));
                        }
                        else
                        {
                            foreach (var kv in eqDict)
                            {
                                if (kv.Value is IDictionary<string, object> subEq)
                                {
                                    mgr.Equipments.Upsert(UserEquipmentData.FromDictionary(kv.Key, subEq));
                                }
                            }
                            mgr.ApplyEquipments(mgr.Equipments);
                        }
                        EquipmentService.Instance?.NotifyChanged();
                    }
                }
            }

            onSuccess?.Invoke(outcome);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[MailRepository] Lỗi phân giải phản hồi nhận thưởng thư: {ex.Message}");
            onFailure?.Invoke(ex.Message);
        }
    }

    public static void SortMailList(List<SystemMailData> list)
    {
        if (list == null) return;
        list.Sort((a, b) =>
        {
            if (a == null && b == null) return 0;
            if (a == null) return 1;
            if (b == null) return -1;

            // Ưu tiên thư chưa nhận quà / chưa đọc lên trước, sau đó sắp xếp theo thời gian mới nhất
            bool aUnreadOrUnclaimed = a.NeedsAttention;
            bool bUnreadOrUnclaimed = b.NeedsAttention;
            if (aUnreadOrUnclaimed != bUnreadOrUnclaimed)
            {
                return bUnreadOrUnclaimed.CompareTo(aUnreadOrUnclaimed);
            }

            DateTime dtA = ParseIsoDate(a.CreatedAt);
            DateTime dtB = ParseIsoDate(b.CreatedAt);
            int cmp = dtB.CompareTo(dtA);
            if (cmp != 0) return cmp;

            return string.Compare(b.MailId, a.MailId, StringComparison.Ordinal);
        });
    }

    private static DateTime ParseIsoDate(string iso)
    {
        if (!string.IsNullOrWhiteSpace(iso) &&
            DateTime.TryParse(
                iso.Trim(),
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
                out DateTime dt))
        {
            return dt;
        }
        return DateTime.MinValue;
    }

    private static FirebaseFirestore ResolveShardFirestore(string serverId)
    {
        if (PlayerSessionManager.Instance != null &&
            string.Equals(PlayerSessionManager.Instance.CurrentServerId, serverId, StringComparison.OrdinalIgnoreCase))
        {
            var sessionDb = PlayerSessionManager.Instance.GetCurrentServerDatabase();
            if (sessionDb != null) return sessionDb;
        }

        if (string.IsNullOrWhiteSpace(serverId) ||
            serverId.Equals("(default)", StringComparison.OrdinalIgnoreCase) ||
            serverId.Equals("default", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            return FirebaseFirestore.GetInstance(serverId.Trim());
        }
        catch
        {
            return null;
        }
    }
}
