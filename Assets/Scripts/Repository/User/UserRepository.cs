using System;
using System.Collections.Generic;
using UnityEngine;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Repository] Quản lý dữ liệu người dùng (Users).
/// Các thao tác ghi (SaveUserProfile, IncrementAccountCount, AllocateGuestUsername, UpdateLastLogin)
/// được ủy thác sang Firebase Cloud Functions (Callable onCall) để bảo đảm tính toàn vẹn và an toàn dữ liệu trên Server.
/// Thao tác đọc (GetUserProfile) đọc trực tiếp từ Firestore để tối ưu tốc độ và bộ nhớ cache.
/// </summary>
public class UserRepository : IUserRepository
{
    private const string COLLECTION_USERS = "Users";

    // ── Singleton Instance ───────────────────────────────────────────────────
    public static UserRepository Instance { get; } = new UserRepository();

    /// <summary>Hồ sơ người dùng hiện tại trong phiên đăng nhập</summary>
    public UserProfile CurrentProfile { get; private set; }

    /// <summary>Xóa cache hồ sơ người dùng khi đăng xuất</summary>
    public void ClearCurrentProfile()
    {
        CurrentProfile = null;
    }

    // ── DTO Requests cho Firebase Callable Functions ─────────────────────────
    [Serializable]
    private class SaveUserRequestData
    {
        public string userId;
        public string username;
        public string email;
        public string provider;
    }

    [Serializable]
    private class IncrementAccountRequestData
    {
        public string accountType;
    }

    [Serializable]
    private class UpdateLastLoginRequestData
    {
        public string userId;
        public string sessionId;
        public bool claimSession;
    }

    // ── DTO Response envelopes ───────────────────────────────────────────────
    [Serializable]
    private class AllocateGuestEnvelope
    {
        public AllocateGuestResult result;
    }

    [Serializable]
    private class AllocateGuestResult
    {
        public bool success;
        public string username;
    }

    /// <summary>
    /// Lưu thông tin UserProfile thông qua Firebase Cloud Function 'saveUserProfile'.
    /// </summary>
    public void SaveUserProfile(string userId, string username, string email, Action onSuccess = null, Action<string> onFailure = null, string provider = "Email")
    {
        if (string.IsNullOrEmpty(userId))
        {
            onFailure?.Invoke("UserId không hợp lệ.");
            return;
        }

        SaveUserRequestData data = new SaveUserRequestData
        {
            userId = userId,
            username = username ?? "",
            email = email ?? "",
            provider = string.IsNullOrEmpty(provider) ? "Email" : provider
        };

        string jsonPayload = JsonUtility.ToJson(data);

        FirebaseFunctionsCaller.CallFunction("saveUserProfile", jsonPayload,
            responseJson =>
            {
                Debug.Log($"[UserRepository] Lưu UserProfile qua Cloud Function thành công: {userId} ({username}) [Provider: {data.provider}]");
                onSuccess?.Invoke();
            },
            error =>
            {
                Debug.LogWarning($"[UserRepository] SaveUserProfile qua Cloud Function thất bại: {error}");
                onFailure?.Invoke(error);
            });
    }

    /// <summary>
    /// Lưu đối tượng UserProfile thông qua Firebase Cloud Function 'saveUserProfile'.
    /// </summary>
    public void SaveUserProfile(UserProfile profile, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (profile == null || string.IsNullOrEmpty(profile.UserId))
        {
            onFailure?.Invoke("UserProfile không hợp lệ.");
            return;
        }

        SaveUserProfile(profile.UserId, profile.Username, profile.Email, onSuccess, onFailure, profile.Provider);
    }

    /// <summary>
    /// [Zero-Trust] Chuyển hướng sang Cloud Function 'incrementAccountCount' thay vì ghi trực tiếp từ Client.
    /// </summary>
    public void UpdateAccountStatsCounter(string method)
    {
        if (string.IsNullOrEmpty(method)) return;

        string cleanMethod = "EmailCount";
        if (method.IndexOf("google", StringComparison.OrdinalIgnoreCase) >= 0) cleanMethod = "GoogleCount";
        else if (method.IndexOf("guest", StringComparison.OrdinalIgnoreCase) >= 0) cleanMethod = "GuestCount";

        IncrementAccountCount(cleanMethod);
    }

    /// <summary>
    /// Tăng bộ đếm kiểm kê tài khoản thông qua Firebase Cloud Function 'incrementAccountCount' (Admin SDK).
    /// Server tự suy ra loại tài khoản từ Auth Token và đảm bảo mỗi UID chỉ tính 1 lần.
    /// </summary>
    /// <param name="accountType">Tên field: "GuestCount" | "EmailCount" | "GoogleCount"</param>
    public void IncrementAccountCount(string accountType)
    {
        if (string.IsNullOrEmpty(accountType)) return;

        IncrementAccountRequestData data = new IncrementAccountRequestData
        {
            accountType = accountType
        };

        string jsonPayload = JsonUtility.ToJson(data);

        FirebaseFunctionsCaller.CallFunction("incrementAccountCount", jsonPayload,
            responseJson =>
            {
                Debug.Log($"[UserRepository] AccountStats.{accountType} đã đồng bộ qua Cloud Function");
            },
            error =>
            {
                Debug.LogWarning($"[UserRepository] incrementAccountCount thất bại: {error}");
            });
    }

    /// <summary>
    /// Cấp phát tên "GuestX" kế tiếp thông qua Firebase Cloud Function 'allocateGuestUsername'.
    /// Function chạy Transaction server-side trên Counters/AccountStats.GuestCount để đảm bảo nguyên tử (atomic).
    /// </summary>
    public void AllocateGuestUsername(Action<string> onSuccess, Action<string> onFailure)
    {
        FirebaseFunctionsCaller.CallFunction("allocateGuestUsername", "{}",
            responseJson =>
            {
                try
                {
                    AllocateGuestEnvelope envelope = JsonUtility.FromJson<AllocateGuestEnvelope>(responseJson);
                    if (envelope != null && envelope.result != null && !string.IsNullOrEmpty(envelope.result.username))
                    {
                        string guestName = envelope.result.username;
                        Debug.Log($"[UserRepository] Cấp phát GuestUsername qua Function thành công: {guestName}");
                        onSuccess?.Invoke(guestName);
                    }
                    else
                    {
                        string fallbackErr = "Không nhận được tên Guest hợp lệ từ phản hồi Cloud Function.";
                        Debug.LogWarning($"[UserRepository] {fallbackErr}");
                        onFailure?.Invoke(fallbackErr);
                    }
                }
                catch (Exception ex)
                {
                    string parseErr = $"Lỗi phân giải JSON kết quả AllocateGuest: {ex.Message}";
                    Debug.LogError($"[UserRepository] {parseErr}");
                    onFailure?.Invoke(parseErr);
                }
            },
            error =>
            {
                Debug.LogWarning($"[UserRepository] AllocateGuestUsername qua Function thất bại: {error}");
                onFailure?.Invoke(error);
            });
    }

    /// <summary>
    /// Cập nhật thời gian đăng nhập mới nhất (LastLogin) thông qua Firebase Cloud Function 'updateLastLogin'.
    /// </summary>
    public void UpdateLastLogin(string userId, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (string.IsNullOrEmpty(userId))
        {
            onFailure?.Invoke("UserId không hợp lệ.");
            return;
        }

        UpdateLastLoginRequestData data = new UpdateLastLoginRequestData
        {
            userId = userId,
            sessionId = AccountSessionService.Instance.EnsureDeviceSessionId(),
            claimSession = true
        };

        string jsonPayload = JsonUtility.ToJson(data);

        FirebaseFunctionsCaller.CallFunction("updateLastLogin", jsonPayload,
            responseJson =>
            {
                Debug.Log($"[UserRepository] Cập nhật LastLogin qua Cloud Function thành công cho UID: {userId}");
                onSuccess?.Invoke();
            },
            error =>
            {
                Debug.LogWarning($"[UserRepository] UpdateLastLogin qua Function thất bại: {error}");
                onFailure?.Invoke(error);
            });
    }

    /// <summary>
    /// Lấy thông tin UserProfile từ Firestore theo UserId (Đọc trực tiếp từ Firestore SDK).
    /// </summary>
    public void GetUserProfile(string userId, Action<UserProfile> onSuccess, Action<string> onFailure)
    {
        if (string.IsNullOrEmpty(userId))
        {
            onFailure?.Invoke("UserId không hợp lệ.");
            return;
        }

        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_USERS)
            .Document(userId)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    string error = task.Exception?.Flatten().InnerException?.Message ?? "Không thể lấy thông tin người dùng từ Firestore.";
                    Debug.LogWarning($"[UserRepository] GetUserProfile Failed: {error}");
                    onFailure?.Invoke(error);
                    return;
                }

                DocumentSnapshot snap = task.Result;
                if (!snap.Exists)
                {
                    onFailure?.Invoke($"Không tìm thấy UserProfile cho UID: {userId}");
                    return;
                }

                var data = snap.ToDictionary();
                object GetVal(string key)
                {
                    if (data == null) return null;
                    if (data.TryGetValue(key, out var v)) return v;
                    foreach (var kvp in data)
                    {
                        if (kvp.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                            return kvp.Value;
                    }
                    return null;
                }

                string GetString(string key, string fallback = "")
                {
                    var val = GetVal(key);
                    return val != null ? val.ToString() : fallback;
                }

                bool GetBool(string key, bool fallback = false)
                {
                    var val = GetVal(key);
                    if (val == null) return fallback;
                    if (val is bool b) return b;
                    string str = val.ToString().Trim();
                    if (bool.TryParse(str, out bool pb)) return pb;
                    if (str == "1") return true;
                    if (str.Equals("banned", StringComparison.OrdinalIgnoreCase)) return true;
                    return fallback;
                }

                UserProfile profile = new UserProfile
                {
                    UserId    = GetString("UserId", userId),
                    Username  = GetString("Username", ""),
                    Email     = GetString("Email", ""),
                    Role      = GetString("Role", "player"),
                    Status    = GetString("Status", "active"),
                    IsBanned  = GetBool("IsBanned", false),
                    Provider  = GetString("Provider", "Email"),
                    CreatedAt = GetString("CreatedAt", ""),
                    LastLogin = GetString("LastLogin", ""),
                    LastServerId = GetString("LastServerId", "")
                };

                // Chuẩn hóa trạng thái nếu Status là banned (không phân biệt hoa/thường: Banned, banned, BANNED...)
                if (!string.IsNullOrEmpty(profile.Status) && profile.Status.Equals("banned", StringComparison.OrdinalIgnoreCase))
                {
                    profile.IsBanned = true;
                }

                // Đọc BanDetails nếu tài khoản bị khóa (chấp nhận cả BanDetails lẫn banDetails, và mọi kiểu IDictionary)
                object banObj = GetVal("BanDetails");
                if (banObj is System.Collections.IDictionary banDict && banDict != null)
                {
                    string GetBanStr(string k)
                    {
                        foreach (var keyObj in banDict.Keys)
                        {
                            if (keyObj != null && keyObj.ToString().Equals(k, StringComparison.OrdinalIgnoreCase))
                            {
                                var valObj = banDict[keyObj];
                                return valObj != null ? valObj.ToString() : "";
                            }
                        }
                        return "";
                    }

                    List<string> GetBanStringList(string k)
                    {
                        var list = new List<string>();
                        foreach (var keyObj in banDict.Keys)
                        {
                            if (keyObj != null && keyObj.ToString().Equals(k, StringComparison.OrdinalIgnoreCase))
                            {
                                var valObj = banDict[keyObj];
                                if (valObj is System.Collections.IEnumerable enumerable && !(valObj is string))
                                {
                                    foreach (var item in enumerable)
                                    {
                                        if (item != null)
                                        {
                                            list.Add(item.ToString());
                                        }
                                    }
                                }
                                break;
                            }
                        }
                        return list;
                    }

                    List<BanTermDetail> GetBanTermsList(string k)
                    {
                        var list = new List<BanTermDetail>();
                        foreach (var keyObj in banDict.Keys)
                        {
                            if (keyObj != null && keyObj.ToString().Equals(k, StringComparison.OrdinalIgnoreCase))
                            {
                                var valObj = banDict[keyObj];
                                if (valObj is System.Collections.IEnumerable enumerable && !(valObj is string))
                                {
                                    foreach (var item in enumerable)
                                    {
                                        if (item is System.Collections.IDictionary itemDict)
                                        {
                                            string id = "";
                                            string title = "";
                                            string content = "";
                                            foreach (var subKey in itemDict.Keys)
                                            {
                                                if (subKey == null) continue;
                                                string sk = subKey.ToString();
                                                string sv = itemDict[subKey]?.ToString() ?? "";
                                                if (sk.Equals("id", StringComparison.OrdinalIgnoreCase)) id = sv;
                                                else if (sk.Equals("title", StringComparison.OrdinalIgnoreCase)) title = sv;
                                                else if (sk.Equals("content", StringComparison.OrdinalIgnoreCase)) content = sv;
                                            }
                                            list.Add(new BanTermDetail(id, title, content));
                                        }
                                    }
                                }
                                break;
                            }
                        }
                        return list;
                    }

                    profile.BanDetails = new BanDetailsData
                    {
                        termId      = GetBanStr("termId"),
                        termTitle   = GetBanStr("termTitle"),
                        termContent = GetBanStr("termContent"),
                        termIds     = GetBanStringList("termIds"),
                        termTitles  = GetBanStringList("termTitles"),
                        terms       = GetBanTermsList("terms"),
                        note        = GetBanStr("note"),
                        bannedAt    = GetBanStr("bannedAt"),
                        bannedBy    = GetBanStr("bannedBy"),
                        username    = GetBanStr("username"),
                        email       = GetBanStr("email"),
                    };
                }

                CurrentProfile = profile;
                onSuccess?.Invoke(profile);
            });
    }

    /// <summary>
    /// Cập nhật Server người chơi đã chọn gần nhất (LastServerId) vào Firestore.
    /// </summary>
    public void UpdateLastServer(string userId, string serverId, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(serverId)) return;

        try
        {
            FirebaseFirestore.DefaultInstance
                .Collection(COLLECTION_USERS)
                .Document(userId)
                .SetAsync(new System.Collections.Generic.Dictionary<string, object>
                {
                    { "LastServerId", serverId }
                }, SetOptions.MergeAll)
                .ContinueWithOnMainThread(task =>
                {
                    if (task.IsFaulted || task.IsCanceled)
                    {
                        string err = task.Exception?.Flatten().InnerException?.Message ?? "Lỗi cập nhật LastServerId.";
                        Debug.LogWarning($"[UserRepository] UpdateLastServer thất bại: {err}");
                        onFailure?.Invoke(err);
                    }
                    else
                    {
                        Debug.Log($"[UserRepository] Cập nhật LastServerId = {serverId} cho UID: {userId} thành công.");
                        onSuccess?.Invoke();
                    }
                });
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[UserRepository] Lỗi ngoại lệ UpdateLastServer: {ex.Message}");
            onFailure?.Invoke(ex.Message);
        }
    }
}
