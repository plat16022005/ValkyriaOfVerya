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
    private const string COLLECTION_USERS    = "Users";
    private const string COLLECTION_COUNTERS = "Counters";
    private const string ACCOUNT_STATS_DOC   = "AccountStats";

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
    /// Tăng bộ đếm kiểm kê tài khoản trong Counters/AccountStats (fire-and-forget).
    /// </summary>
    /// <param name="accountType">Tên field: "GuestCount" | "EmailCount" | "GoogleCount"</param>
    public void IncrementAccountCount(string accountType)
    {
        if (string.IsNullOrEmpty(accountType)) return;

        var statsRef = FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_COUNTERS)
            .Document(ACCOUNT_STATS_DOC);

        var update = new Dictionary<string, object>
        {
            { accountType, FieldValue.Increment(1) }
        };

        // SetAsync với merge: tạo document nếu chưa có, cộng dồn nếu đã có
        statsRef.SetAsync(update, SetOptions.MergeAll)
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                    Debug.LogWarning($"[UserRepository] IncrementAccountCount('{accountType}') Failed: " +
                                     $"{task.Exception?.Flatten().InnerException?.Message}");
                else
                    Debug.Log($"[UserRepository] AccountStats.{accountType} +1");
            });
    }

    /// <summary>
    /// Cấp phát tên "GuestX" kế tiếp bằng Transaction trên Counters/AccountStats.GuestCount.
    /// Vừa đánh số thứ tự vừa kiểm kê Guest trong một bước.
    /// </summary>
    public void AllocateGuestUsername(Action<string> onSuccess, Action<string> onFailure)
    {
        var db         = FirebaseFirestore.DefaultInstance;
        var statsRef   = db.Collection(COLLECTION_COUNTERS).Document(ACCOUNT_STATS_DOC);

        db.RunTransactionAsync(transaction =>
        {
            return transaction.GetSnapshotAsync(statsRef).ContinueWith(snapTask =>
            {
                long currentCount = 0;
                if (snapTask.Result.Exists &&
                    snapTask.Result.TryGetValue("GuestCount", out long val))
                {
                    currentCount = val;
                }

                long newCount = currentCount + 1;
                transaction.Set(statsRef, new Dictionary<string, object>
                {
                    { "GuestCount", newCount }
                }, SetOptions.MergeAll);

                return $"Guest{newCount}";
            });
        })
        .ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                string error = task.Exception?.Flatten().InnerException?.Message
                               ?? "Không thể cấp phát tên Guest.";
                Debug.LogWarning($"[UserRepository] AllocateGuestUsername Failed: {error}");
                onFailure?.Invoke(error);
            }
            else
            {
                string username = task.Result;
                Debug.Log($"[UserRepository] AccountStats.GuestCount +1 → username: {username}");
                onSuccess?.Invoke(username);
            }
        });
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
