using System;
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

    // ── DTO Requests cho Firebase Callable Functions ─────────────────────────
    [Serializable]
    private class SaveUserRequestData
    {
        public string userId;
        public string username;
        public string email;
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
    public void SaveUserProfile(string userId, string username, string email, Action onSuccess = null, Action<string> onFailure = null)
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
            email = email ?? ""
        };

        string jsonPayload = JsonUtility.ToJson(data);

        FirebaseFunctionsCaller.CallFunction("saveUserProfile", jsonPayload,
            responseJson =>
            {
                Debug.Log($"[UserRepository] Lưu UserProfile qua Cloud Function thành công: {userId} ({username})");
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

        SaveUserProfile(profile.UserId, profile.Username, profile.Email, onSuccess, onFailure);
    }

    /// <summary>
    /// Tăng bộ đếm kiểm kê tài khoản thông qua Firebase Cloud Function 'incrementAccountCount'.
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
                Debug.Log($"[UserRepository] AccountStats.{accountType} +1 qua Cloud Function");
            },
            error =>
            {
                Debug.LogWarning($"[UserRepository] IncrementAccountCount('{accountType}') qua Function thất bại: {error}");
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
            userId = userId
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

                UserProfile profile = new UserProfile
                {
                    UserId    = snap.TryGetValue("UserId",    out string uid)   ? uid   : userId,
                    Username  = snap.TryGetValue("Username",  out string uname) ? uname : "",
                    Email     = snap.TryGetValue("Email",     out string email) ? email : "",
                    Role      = snap.TryGetValue("Role",      out string role)  ? role  : "player",
                    CreatedAt = snap.TryGetValue("CreatedAt", out string cat)   ? cat   : "",
                    LastLogin = snap.TryGetValue("LastLogin", out string llg)   ? llg   : ""
                };

                onSuccess?.Invoke(profile);
            });
    }
}
