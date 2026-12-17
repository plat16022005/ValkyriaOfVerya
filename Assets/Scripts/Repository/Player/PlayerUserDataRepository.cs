using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Repository] Thao tác với dữ liệu người chơi trên các Server Shard (Users/{userId}/UserData/...).
/// Triển khai nghiêm ngặt theo quy chuẩn:
/// - .agents/rules/firebase_backend_and_role_management.md
/// - firestore.server.rules (allow write: if false)
/// 
/// 1. Ghi dữ liệu: BẮT BUỘC gọi Cloud Function 'getInitialUserData' qua FirebaseFunctionsCaller.
/// 2. Đọc dữ liệu: Đọc song song 6 Document từ Firestore SDK (Task.WhenAll) để tối ưu thời gian tải và chi phí.
/// </summary>
public class PlayerUserDataRepository : IPlayerUserDataRepository
{
    // ── Singleton Instance ───────────────────────────────────────────────────
    public static PlayerUserDataRepository Instance { get; } = new PlayerUserDataRepository();

    [Serializable]
    private class GetInitialUserDataPayload
    {
        public string serverId;
        public string sessionId;
    }

    [Serializable]
    private class FormationSlotDto
    {
        public string HeroId;
        public int SlotIndex;
    }

    [Serializable]
    private class SaveUserFormationPayload
    {
        public string serverId;
        public int ActiveTeamIndex;
        public List<FormationSlotDto> Team1;
        public List<FormationSlotDto> Team2;
        public List<FormationSlotDto> Team3;
    }

    /// <summary>
    /// Gửi yêu cầu tới Cloud Function 'getInitialUserData' để Server thực thi khởi tạo/đồng bộ.
    /// Toàn bộ việc ghi dữ liệu khởi đầu, tặng vàng, ngọc, tướng được xử lý an toàn tại Firebase Admin SDK.
    /// </summary>
    public void RequestInitialUserData(string serverId, Action<PlayerUserDataBundle> onSuccess, Action<string> onFailure)
    {
        string deviceSessionId = AccountSessionService.Instance.EnsureDeviceSessionId();
        var payload = new GetInitialUserDataPayload
        {
            serverId = serverId ?? "server-1",
            sessionId = deviceSessionId
        };
        string json = JsonUtility.ToJson(payload);

        FirebaseFunctionsCaller.CallFunction("getInitialUserData", json,
            responseJson =>
            {
                try
                {
                    var root = Valkyria.Utils.MiniJson.Deserialize(responseJson) as Dictionary<string, object>;
                    if (root == null || !root.TryGetValue("result", out var resObj) || !(resObj is Dictionary<string, object> res))
                    {
                        onFailure?.Invoke("Phản hồi getInitialUserData không hợp lệ.");
                        return;
                    }

                    Dictionary<string, object> Sub(string key) =>
                        res.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;

                    string Str(string key) =>
                        res.TryGetValue(key, out var v) && v != null ? v.ToString() : string.Empty;

                    var bundle = new PlayerUserDataBundle
                    {
                        ActiveSessionId = Str("activeSessionId"),
                        UserRole = Str("userRole"),
                        Profile = PlayerProfileDocument.FromDictionary(Sub("profile")),
                        Wallet = PlayerWalletDocument.FromDictionary(Sub("wallet")),
                        Heroes = PlayerHeroesDocument.FromDictionary(Sub("heroes")),
                        Formation = PlayerFormationDocument.FromDictionary(Sub("formation")),
                        Inventory = PlayerInventoryDocument.FromDictionary(Sub("inventory")),
                        Progress = PlayerProgressDocument.FromDictionary(Sub("progress")),
                        Equipments = res.ContainsKey("equipments")
                            ? PlayerEquipmentsDocument.FromDictionary(Sub("equipments"))
                            : new PlayerEquipmentsDocument(),
                        GachaState = res.ContainsKey("gachaState")
                            ? PlayerGachaStateDocument.FromDictionary(Sub("gachaState"))
                            : null
                    };
                    Debug.Log($"[PlayerUserDataRepository] Nhận dữ liệu từ Cloud Function: {bundle.Profile.InGameName} (Lv.{bundle.Profile.Level}, Vàng: {bundle.Wallet.FormattedGold}, Ngọc: {bundle.Wallet.FormattedGems}).");
                    onSuccess?.Invoke(bundle);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[PlayerUserDataRepository] Lỗi phân giải dữ liệu: {ex.Message}");
                    onFailure?.Invoke(ex.Message);
                }
            },
            error =>
            {
                Debug.LogWarning($"[PlayerUserDataRepository] RequestInitialUserData lỗi: {error}");
                onFailure?.Invoke(error);
            });
    }

    /// <summary>
    /// Đọc song song 6 Document từ Firestore Shard hiện tại.
    /// Tuân thủ quy tắc đọc trực tiếp (allow read: if isOwner). TUYỆT ĐỐI KHÔNG GHI.
    /// </summary>
    public void FetchAllUserDataDocuments(string userId, string serverId, Action<PlayerUserDataBundle> onSuccess, Action<string> onFailure)
    {
        if (string.IsNullOrEmpty(userId))
        {
            onFailure?.Invoke("UserId không hợp lệ.");
            return;
        }

        FirebaseFirestore db = PlayerSessionManager.Instance != null 
            ? PlayerSessionManager.Instance.GetCurrentServerDatabase() 
            : FirebaseFirestore.DefaultInstance;

        CollectionReference userDataCol = db.Collection("Users").Document(userId).Collection("UserData");

        Task<DocumentSnapshot> taskProfile = userDataCol.Document("Profile").GetSnapshotAsync();
        Task<DocumentSnapshot> taskWallet = userDataCol.Document("Wallet").GetSnapshotAsync();
        Task<DocumentSnapshot> taskHeroes = userDataCol.Document("Heroes").GetSnapshotAsync();
        Task<DocumentSnapshot> taskFormation = userDataCol.Document("Formation").GetSnapshotAsync();
        Task<DocumentSnapshot> taskInventory = userDataCol.Document("Inventory").GetSnapshotAsync();
        Task<DocumentSnapshot> taskProgress = userDataCol.Document("Progress").GetSnapshotAsync();
        Task<DocumentSnapshot> taskEquipments = userDataCol.Document("Equipments").GetSnapshotAsync();

        Task.WhenAll(taskProfile, taskWallet, taskHeroes, taskFormation, taskInventory, taskProgress, taskEquipments)
            .ContinueWithOnMainThread(completedTask =>
            {
                if (completedTask.IsFaulted || completedTask.IsCanceled)
                {
                    string err = completedTask.Exception?.Flatten().InnerException?.Message ?? "Lỗi đọc dữ liệu người chơi từ Firestore Shard.";
                    Debug.LogError($"[PlayerUserDataRepository] FetchAllUserDataDocuments thất bại: {err}");
                    onFailure?.Invoke(err);
                    return;
                }

                if (!taskProfile.Result.Exists)
                {
                    string missingErr = $"Chưa tìm thấy Document Profile cho UID: {userId} tại {serverId}.";
                    Debug.LogWarning($"[PlayerUserDataRepository] {missingErr}");
                    onFailure?.Invoke(missingErr);
                    return;
                }

                var bundle = new PlayerUserDataBundle
                {
                    Profile = PlayerProfileDocument.FromDictionary(taskProfile.Result.ToDictionary()),
                    Wallet = taskWallet.Result.Exists ? PlayerWalletDocument.FromDictionary(taskWallet.Result.ToDictionary()) : new PlayerWalletDocument(),
                    Heroes = taskHeroes.Result.Exists ? PlayerHeroesDocument.FromDictionary(taskHeroes.Result.ToDictionary()) : new PlayerHeroesDocument(),
                    Formation = taskFormation.Result.Exists ? PlayerFormationDocument.FromDictionary(taskFormation.Result.ToDictionary()) : new PlayerFormationDocument(),
                    Inventory = taskInventory.Result.Exists ? PlayerInventoryDocument.FromDictionary(taskInventory.Result.ToDictionary()) : new PlayerInventoryDocument(),
                    Progress = taskProgress.Result.Exists ? PlayerProgressDocument.FromDictionary(taskProgress.Result.ToDictionary()) : new PlayerProgressDocument(),
                    Equipments = taskEquipments.Result.Exists ? PlayerEquipmentsDocument.FromDictionary(taskEquipments.Result.ToDictionary()) : new PlayerEquipmentsDocument()
                };

                Debug.Log($"[PlayerUserDataRepository] Đã đọc thành công 6 Document cho {bundle.Profile.InGameName} (Lv.{bundle.Profile.Level}) tại {serverId}.");
                onSuccess?.Invoke(bundle);
            });
    }

    /// <summary>
    /// Gửi yêu cầu tới Cloud Function 'saveUserFormation' để lưu đội hình 3x3 và đồng bộ TotalCombatPower lên Firestore Shard.
    /// </summary>
    public void SaveFormation(string serverId, PlayerFormationDocument formation, long totalCombatPower, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (formation == null)
        {
            onFailure?.Invoke("Formation rỗng, không thể lưu.");
            return;
        }

        List<FormationSlotDto> ConvertTeam(List<FormationSlotData> source)
        {
            var result = new List<FormationSlotDto>();
            if (source == null) return result;
            foreach (var s in source)
            {
                if (s != null && !string.IsNullOrEmpty(s.HeroId))
                {
                    result.Add(new FormationSlotDto { HeroId = s.HeroId, SlotIndex = s.SlotIndex });
                }
            }
            return result;
        }

        var payload = new SaveUserFormationPayload
        {
            serverId = string.IsNullOrEmpty(serverId) ? "server-1" : serverId,
            ActiveTeamIndex = formation.ActiveTeamIndex,
            Team1 = ConvertTeam(formation.Team1),
            Team2 = ConvertTeam(formation.Team2),
            Team3 = ConvertTeam(formation.Team3)
        };

        string json = JsonUtility.ToJson(payload);
        FirebaseFunctionsCaller.CallFunction("saveUserFormation", json,
            responseJson =>
            {
                long serverCp = totalCombatPower;
                try
                {
                    var root = Valkyria.Utils.MiniJson.Deserialize(responseJson) as Dictionary<string, object>;
                    if (root != null && root.TryGetValue("result", out var resObj) && resObj is Dictionary<string, object> res)
                    {
                        if (res.TryGetValue("totalCombatPower", out var cpObj) && cpObj != null)
                        {
                            serverCp = Convert.ToInt64(cpObj);
                            if (PlayerDataManager.Instance != null && PlayerDataManager.Instance.Profile != null)
                            {
                                PlayerDataManager.Instance.Profile.TotalCombatPower = serverCp;
                                PlayerDataManager.Instance.ApplyProfile(PlayerDataManager.Instance.Profile);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[PlayerUserDataRepository] Không thể đọc totalCombatPower từ phản hồi server: {ex.Message}");
                }

                Debug.Log($"💾 [PlayerUserDataRepository] Đã đồng bộ Đội hình ({formation.GetActiveTeam().Count} tướng | CP Server: {serverCp:N0}) lên Firebase ({payload.serverId}).");
                onSuccess?.Invoke();
            },
            error =>
            {
                Debug.LogWarning($"[PlayerUserDataRepository] Đồng bộ đội hình lên Cloud Function tạm thời chưa hoàn tất: {error}");
                onFailure?.Invoke(error);
            });
    }
}

