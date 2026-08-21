using System;
using System.Collections.Generic;
using UnityEngine;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Repository] Quản lý trực tiếp các thao tác với Cloud Firestore cho collection "Users".
/// </summary>
public class UserRepository : IUserRepository
{
    private const string COLLECTION_USERS = "Users";

    // ── Singleton Instance ───────────────────────────────────────────────────
    public static UserRepository Instance { get; } = new UserRepository();

    /// <summary>
    /// Lưu thông tin UserProfile lên Firestore (dạng parameters).
    /// </summary>
    public void SaveUserProfile(string userId, string username, string email, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (string.IsNullOrEmpty(userId))
        {
            onFailure?.Invoke("UserId không hợp lệ.");
            return;
        }

        var userDict = new Dictionary<string, object>
        {
            { "UserId", userId },
            { "Username", username ?? "" },
            { "Email", email ?? "" },
            { "CreatedAt", DateTime.UtcNow.ToString("o") },
            { "LastLogin", DateTime.UtcNow.ToString("o") }
        };

        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_USERS)
            .Document(userId)
            .SetAsync(userDict)
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    string error = task.Exception?.Flatten().InnerException?.Message ?? "Lỗi lưu thông tin người dùng lên Firestore.";
                    Debug.LogWarning($"[UserRepository] SaveUserProfile Failed: {error}");
                    onFailure?.Invoke(error);
                }
                else
                {
                    Debug.Log($"[UserRepository] Lưu thông tin UserProfile thành công: {userId}");
                    onSuccess?.Invoke();
                }
            });
    }

    /// <summary>
    /// Lưu đối tượng UserProfile lên Firestore.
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
    /// Cập nhật thời gian đăng nhập mới nhất (LastLogin) của người dùng.
    /// </summary>
    public void UpdateLastLogin(string userId, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (string.IsNullOrEmpty(userId))
        {
            onFailure?.Invoke("UserId không hợp lệ.");
            return;
        }

        var updates = new Dictionary<string, object>
        {
            { "LastLogin", DateTime.UtcNow.ToString("o") }
        };

        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_USERS)
            .Document(userId)
            .UpdateAsync(updates)
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    string error = task.Exception?.Flatten().InnerException?.Message ?? "Lỗi cập nhật LastLogin.";
                    Debug.LogWarning($"[UserRepository] UpdateLastLogin Failed: {error}");
                    onFailure?.Invoke(error);
                }
                else
                {
                    Debug.Log($"[UserRepository] Cập nhật LastLogin thành công cho UID: {userId}");
                    onSuccess?.Invoke();
                }
            });
    }

    /// <summary>
    /// Lấy thông tin UserProfile từ Firestore theo UserId.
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
                    CreatedAt = snap.TryGetValue("CreatedAt", out string cat)   ? cat   : "",
                    LastLogin = snap.TryGetValue("LastLogin", out string llg)   ? llg   : ""
                };

                onSuccess?.Invoke(profile);
            });
    }
}
