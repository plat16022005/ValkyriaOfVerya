using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Service] Singleton quản lý Firebase App, Auth và Firestore.
/// Hỗ trợ FetchConfig, Đăng nhập, Đăng ký và Quên mật khẩu.
/// </summary>
public class FirebaseService : MonoBehaviour
{
    // ── Singleton ────────────────────────────────────────────────────────────
    public static FirebaseService Instance { get; private set; }

    // ── Firestore path ───────────────────────────────────────────────────────
    private const string COLLECTION_GAME_INFO = "GameInfo";
    private const string DOCUMENT_INFORMATION = "Information";
    private const string COLLECTION_USERS      = "Users";

    // ── Firebase Auth & User ────────────────────────────────────────────────
    public FirebaseAuth Auth => FirebaseAuth.DefaultInstance;
    public FirebaseUser CurrentUser => Auth != null ? Auth.CurrentUser : null;

    // ─────────────────────────────────────────────────────────────────────────
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    // ── Public API: Remote Config ───────────────────────────────────────────
    /// <summary>
    /// Khởi tạo Firebase và tải <see cref="RemoteGameConfig"/> từ Firestore.
    /// </summary>
    public void FetchConfig(Action<RemoteGameConfig> onSuccess, Action<string> onFailure)
    {
        StartCoroutine(FetchRoutine(onSuccess, onFailure));
    }

    private IEnumerator FetchRoutine(Action<RemoteGameConfig> onSuccess, Action<string> onFailure)
    {
        bool done = false;
        string error = null;

        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.Result != DependencyStatus.Available)
                error = $"Firebase dependency error: {task.Result}";
            else
                Debug.Log("[FirebaseService] Dependencies OK.");
            done = true;
        });

        yield return new WaitUntil(() => done);

        if (error != null)
        {
            Debug.LogError($"[FirebaseService] {error}");
            onFailure?.Invoke(error);
            yield break;
        }

        done = false;
        error = null;
        RemoteGameConfig config = null;

        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_GAME_INFO)
            .Document(DOCUMENT_INFORMATION)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    error = task.Exception?.Flatten().InnerException?.Message
                            ?? "Không thể tải dữ liệu từ Firestore.";
                }
                else
                {
                    DocumentSnapshot snap = task.Result;
                    if (snap.Exists)
                    {
                        config = new RemoteGameConfig
                        {
                            Version             = snap.TryGetValue("Version",             out string ver)    ? ver    : "1.0.0",
                            MinSupportedVersion = snap.TryGetValue("MinSupportedVersion",  out string minVer) ? minVer : "1.0.0",
                            SaveDataVersion     = snap.TryGetValue("SaveDataVersion",      out long   sv)     ? (int)sv : 1,
                            ConfigVersion       = snap.TryGetValue("ConfigVersion",        out long   cv)     ? (int)cv : 1,
                            Maintenance         = snap.TryGetValue("Maintenance",          out bool   maint)  ? maint  : false,
                            MaintenanceMessage  = snap.TryGetValue("MaintenanceMessage",   out string msg)    ? msg    : "Hệ thống đang bảo trì.",
                        };
                    }
                    else
                    {
                        error = "Document GameInfo/Information không tồn tại trên Firestore.";
                    }
                }
                done = true;
            });

        yield return new WaitUntil(() => done);

        if (error != null)
        {
            Debug.LogError($"[FirebaseService] Firestore error: {error}");
            onFailure?.Invoke(error);
            yield break;
        }

        Debug.Log($"[FirebaseService] Tải thành công. Version={config.Version}, Maintenance={config.Maintenance}");
        onSuccess?.Invoke(config);
    }

    // ── Public API: Firebase Authentication ──────────────────────────────────

    /// <summary>
    /// Đăng nhập bằng Email và Password.
    /// </summary>
    public void SignInWithEmail(string email, string password, Action<FirebaseUser> onSuccess, Action<string> onFailure)
    {
        if (Auth == null)
        {
            onFailure?.Invoke("Chưa khởi tạo Firebase Authentication.");
            return;
        }

        Auth.SignInWithEmailAndPasswordAsync(email, password).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled)
            {
                onFailure?.Invoke("Đăng nhập bị hủy.");
                return;
            }
            if (task.IsFaulted)
            {
                string message = GetVietnameseErrorMessage(task.Exception);
                Debug.LogWarning($"[FirebaseService] Sign In Failed: {message}");
                onFailure?.Invoke(message);
                return;
            }

            AuthResult result = task.Result;
            FirebaseUser user = result.User;
            Debug.Log($"[FirebaseService] Đăng nhập thành công: {user.Email} (UID: {user.UserId})");

            // Cập nhật LastLogin trên Firestore
            UpdateLastLogin(user.UserId);

            onSuccess?.Invoke(user);
        });
    }

    /// <summary>
    /// Đăng nhập bằng ID Token từ Google Sign-In.
    /// </summary>
    public void SignInWithGoogle(string idToken, Action<FirebaseUser> onSuccess, Action<string> onFailure)
    {
        if (Auth == null)
        {
            onFailure?.Invoke("Chưa khởi tạo Firebase Authentication.");
            return;
        }

        Credential credential = GoogleAuthProvider.GetCredential(idToken, null);
        Auth.SignInWithCredentialAsync(credential).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled)
            {
                onFailure?.Invoke("Đăng nhập bằng Google bị hủy.");
                return;
            }
            if (task.IsFaulted)
            {
                string message = GetVietnameseErrorMessage(task.Exception);
                Debug.LogWarning($"[FirebaseService] Google Sign In Failed: {message}");
                onFailure?.Invoke(message);
                return;
            }

            FirebaseUser user = task.Result;
            Debug.Log($"[FirebaseService] Đăng nhập bằng Google thành công: {user.Email} (UID: {user.UserId})");

            string displayName = !string.IsNullOrEmpty(user.DisplayName) ? user.DisplayName : (user.Email ?? "Google User");
            SaveUserProfileToFirestore(user.UserId, displayName, user.Email ?? "", () =>
            {
                onSuccess?.Invoke(user);
            }, err =>
            {
                Debug.LogWarning($"[FirebaseService] Lưu Firestore cho Google User thất bại: {err}");
                onSuccess?.Invoke(user);
            });
        });
    }

    /// <summary>
    /// Đăng ký tài khoản bằng Username, Email và Password.
    /// </summary>
    public void RegisterWithEmail(string username, string email, string password, Action<FirebaseUser> onSuccess, Action<string> onFailure)
    {
        if (Auth == null)
        {
            onFailure?.Invoke("Chưa khởi tạo Firebase Authentication.");
            return;
        }

        Auth.CreateUserWithEmailAndPasswordAsync(email, password).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled)
            {
                onFailure?.Invoke("Đăng ký bị hủy.");
                return;
            }
            if (task.IsFaulted)
            {
                string message = GetVietnameseErrorMessage(task.Exception);
                Debug.LogWarning($"[FirebaseService] Register Failed: {message}");
                onFailure?.Invoke(message);
                return;
            }

            AuthResult result = task.Result;
            FirebaseUser user = result.User;
            Debug.Log($"[FirebaseService] Đăng ký thành công: {user.Email} (UID: {user.UserId})");

            // Cập nhật DisplayName
            Firebase.Auth.UserProfile profile = new Firebase.Auth.UserProfile { DisplayName = username };
            user.UpdateUserProfileAsync(profile).ContinueWithOnMainThread(profileTask =>
            {
                if (profileTask.IsFaulted)
                {
                    Debug.LogWarning("[FirebaseService] Không thể cập nhật DisplayName.");
                }

                // Lưu thông tin người dùng vào Firestore Collection 'Users'
                SaveUserProfileToFirestore(user.UserId, username, email, () =>
                {
                    onSuccess?.Invoke(user);
                }, err =>
                {
                    Debug.LogWarning($"[FirebaseService] Lưu Firestore thất bại: {err}");
                    onSuccess?.Invoke(user); // Vẫn trả về user đã tạo thành công
                });
            });
        });
    }

    /// <summary>
    /// Gửi email khôi phục / đặt lại mật khẩu.
    /// </summary>
    public void SendPasswordResetEmail(string email, Action onSuccess, Action<string> onFailure)
    {
        if (Auth == null)
        {
            onFailure?.Invoke("Chưa khởi tạo Firebase Authentication.");
            return;
        }

        Auth.SendPasswordResetEmailAsync(email).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled)
            {
                onFailure?.Invoke("Yêu cầu gửi email bị hủy.");
                return;
            }
            if (task.IsFaulted)
            {
                string message = GetVietnameseErrorMessage(task.Exception);
                Debug.LogWarning($"[FirebaseService] Password Reset Failed: {message}");
                onFailure?.Invoke(message);
                return;
            }

            Debug.Log($"[FirebaseService] Đã gửi email khôi phục tới: {email}");
            onSuccess?.Invoke();
        });
    }

    /// <summary>
    /// Đăng xuất tài khoản hiện tại.
    /// </summary>
    public void SignOut()
    {
        if (Auth != null && Auth.CurrentUser != null)
        {
            Auth.SignOut();
            Debug.Log("[FirebaseService] Đã đăng xuất tài khoản.");
        }
    }

    // ── Firestore User Profile Operations ───────────────────────────────────

    private void SaveUserProfileToFirestore(string userId, string username, string email, Action onSuccess, Action<string> onFailure)
    {
        var userDict = new Dictionary<string, object>
        {
            { "UserId", userId },
            { "Username", username },
            { "Email", email },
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
                    onFailure?.Invoke(task.Exception?.Flatten().InnerException?.Message ?? "Lỗi lưu thông tin người dùng.");
                }
                else
                {
                    onSuccess?.Invoke();
                }
            });
    }

    private void UpdateLastLogin(string userId)
    {
        var updates = new Dictionary<string, object>
        {
            { "LastLogin", DateTime.UtcNow.ToString("o") }
        };

        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_USERS)
            .Document(userId)
            .UpdateAsync(updates);
    }

    // ── Helper: Map Exception sang thông báo tiếng Việt ─────────────────────

    private string GetVietnameseErrorMessage(AggregateException exception)
    {
        if (exception == null) return "Đã xảy ra lỗi không xác định.";

        Exception inner = exception.Flatten().InnerException;
        if (inner is FirebaseException firebaseEx)
        {
            AuthError errorCode = (AuthError)firebaseEx.ErrorCode;
            switch (errorCode)
            {
                case AuthError.InvalidEmail:
                    return "Địa chỉ Email không hợp lệ.";
                case AuthError.WrongPassword:
                case AuthError.InvalidCredential:
                    return "Mật khẩu không chính xác.";
                case AuthError.UserNotFound:
                    return "Tài khoản với Email này không tồn tại.";
                case AuthError.UserDisabled:
                    return "Tài khoản này đã bị khóa.";
                case AuthError.EmailAlreadyInUse:
                    return "Địa chỉ Email này đã được sử dụng bởi một tài khoản khác.";
                case AuthError.WeakPassword:
                    return "Mật khẩu quá yếu (yêu cầu ít nhất 6 ký tự).";
                case AuthError.TooManyRequests:
                    return "Quá nhiều yêu cầu không hợp lệ. Vui lòng thử lại sau ít phút.";
                case AuthError.NetworkRequestFailed:
                    return "Lỗi kết nối mạng khi gửi yêu cầu tới Firebase.";
                default:
                    return $"Lỗi Firebase: {firebaseEx.Message}";
            }
        }

        return inner?.Message ?? "Đã xảy ra lỗi không xác định.";
    }
}
