using System;
using UnityEngine;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;

/// <summary>
/// [Service] Quản lý logic Authentication với Firebase Auth.
/// Tự động ủy thác các tác vụ lưu dữ liệu Firestore sang <see cref="IUserRepository"/>.
/// </summary>
public class FirebaseAuthService : MonoBehaviour, IAuthService
{
    private static FirebaseAuthService instance;
    public static FirebaseAuthService Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<FirebaseAuthService>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[FirebaseAuthService]");
                    instance = go.AddComponent<FirebaseAuthService>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    // ── Repository Dependency ────────────────────────────────────────────────
    private IUserRepository userRepository;

    public FirebaseAuth Auth => FirebaseAuth.DefaultInstance;
    public FirebaseUser CurrentUser => Auth != null ? Auth.CurrentUser : null;
    public bool IsCurrentUserAnonymous => CurrentUser != null && CurrentUser.IsAnonymous;

    // ── Events ──────────────────────────────────────────────────────────────
    /// <summary>
    /// Phát sự kiện khi phát hiện tài khoản bị khóa trên Firestore.
    /// </summary>
    public event Action<UserProfile> OnUserBannedDetected;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        if (userRepository == null)
        {
            userRepository = UserRepository.Instance;
        }
    }

    /// <summary>
    /// Cho phép inject custom IUserRepository nếu cần testing.
    /// </summary>
    public void SetUserRepository(IUserRepository repo)
    {
        userRepository = repo;
    }

    private IUserRepository EnsureUserRepository()
    {
        return userRepository ?? (userRepository = UserRepository.Instance);
    }

    // ── Public API: Sign In with Email ───────────────────────────────────────

    public void SignInWithEmail(string email, string password, Action<FirebaseUser> onSuccess, Action<string> onFailure)
    {
        if (Auth == null)
        {
            onFailure?.Invoke("Chưa khởi tạo Firebase Authentication.");
            return;
        }

        // Chống dò mật khẩu: hỏi máy chủ xem email / IP này có đang bị khóa tạm thời không
        LoginThrottleService.CheckAllowed(
            LoginThrottleService.ActionLogin,
            email,
            onAllowed: () => DoSignInWithEmail(email, password, onSuccess, onFailure),
            onBlocked: message => onFailure?.Invoke(message));
    }

    private void DoSignInWithEmail(string email, string password, Action<FirebaseUser> onSuccess, Action<string> onFailure)
    {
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
                Debug.LogWarning($"[FirebaseAuthService] Sign In Failed: {message}");

                if (IsCredentialFailure(task.Exception))
                {
                    LoginThrottleService.ReportFailure(email, extra =>
                        onFailure?.Invoke(string.IsNullOrEmpty(extra) ? message : $"{message}\n{extra}"));
                    return;
                }

                onFailure?.Invoke(message);
                return;
            }

            AuthResult result = task.Result;
            FirebaseUser user = result.User;
            Debug.Log($"[FirebaseAuthService] Đăng nhập thành công: {user.Email} (UID: {user.UserId})");
            LoginThrottleService.ReportSuccess();

            // Kiểm tra trạng thái khóa tài khoản trên Firestore
            EnsureUserRepository().GetUserProfile(user.UserId,
                profile =>
                {
                    if (profile != null && (profile.IsBanned || (!string.IsNullOrEmpty(profile.Status) && profile.Status.Equals("banned", StringComparison.OrdinalIgnoreCase))))
                    {
                        Auth.SignOut();
                        OnUserBannedDetected?.Invoke(profile);
                        string banReason = profile.BanDetails != null
                            ? profile.BanDetails.GetFormattedReasonsSummary(false)
                            : "Vi phạm Điều khoản Dịch vụ.";
                        string banNote = profile.BanDetails != null && !string.IsNullOrEmpty(profile.BanDetails.note)
                            ? $"\nGhi chú: {profile.BanDetails.note}"
                            : "";
                        string msg = $"Tài khoản của bạn đã bị khóa.\nLý do:\n{banReason}{banNote}";
                        Debug.LogWarning($"[FirebaseAuthService] Tài khoản {user.UserId} bị khóa: {msg}");
                        onFailure?.Invoke(msg);
                        return;
                    }

                    // Hợp lệ → Cấp mã phiên thiết bị mới & cập nhật LastLogin (đá thiết bị cũ nếu đang online)
                    AccountSessionService.Instance.RotateDeviceSessionId();
                    EnsureUserRepository().UpdateLastLogin(user.UserId);
                    onSuccess?.Invoke(user);
                },
                err =>
                {
                    Debug.LogWarning($"[FirebaseAuthService] Không thể xác minh trạng thái tài khoản ({err}). Cho phép đăng nhập và tạo/cập nhật hồ sơ dự phòng.");
                    string displayName = !string.IsNullOrEmpty(user.DisplayName) ? user.DisplayName : (user.Email ?? "Player");
                    EnsureUserRepository().SaveUserProfile(user.UserId, displayName, user.Email ?? "",
                        () =>
                        {
                            AccountSessionService.Instance.RotateDeviceSessionId();
                            EnsureUserRepository().UpdateLastLogin(user.UserId);
                            onSuccess?.Invoke(user);
                        },
                        _ =>
                        {
                            onSuccess?.Invoke(user);
                        }, "Email");
                });
        });
    }

    // ── Public API: Sign In with Google ──────────────────────────────────────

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
                Debug.LogWarning($"[FirebaseAuthService] Google Sign In Failed: {message}");
                onFailure?.Invoke(message);
                return;
            }

            FirebaseUser user = task.Result;
            Debug.Log($"[FirebaseAuthService] Đăng nhập bằng Google thành công: {user.Email} (UID: {user.UserId})");

            string displayName = !string.IsNullOrEmpty(user.DisplayName) ? user.DisplayName : (user.Email ?? "Google User");

            // Kiểm tra xem đã có profile chưa (phân biệt tài khoản mới vs đăng nhập lại)
            EnsureUserRepository().GetUserProfile(user.UserId,
                profile =>
                {
                    if (profile != null && (profile.IsBanned || (!string.IsNullOrEmpty(profile.Status) && profile.Status.Equals("banned", StringComparison.OrdinalIgnoreCase))))
                    {
                        Auth.SignOut();
                        OnUserBannedDetected?.Invoke(profile);
                        string banReason = profile.BanDetails != null
                            ? profile.BanDetails.GetFormattedReasonsSummary(false)
                            : "Vi phạm Điều khoản Dịch vụ.";
                        string banNote = profile.BanDetails != null && !string.IsNullOrEmpty(profile.BanDetails.note)
                            ? $"\nGhi chú: {profile.BanDetails.note}"
                            : "";
                        string msg = $"Tài khoản của bạn đã bị khóa.\nLý do:\n{banReason}{banNote}";
                        Debug.LogWarning($"[FirebaseAuthService] Google User {user.UserId} bị khóa: {msg}");
                        onFailure?.Invoke(msg);
                        return;
                    }

                    AccountSessionService.Instance.RotateDeviceSessionId();
                    EnsureUserRepository().UpdateLastLogin(user.UserId);
                    onSuccess?.Invoke(user);
                },
                __ =>
                {
                    // Tài khoản mới → lưu profile và tăng counter với provider "Google"
                    EnsureUserRepository().SaveUserProfile(user.UserId, displayName, user.Email ?? "", () =>
                    {
                        AccountSessionService.Instance.RotateDeviceSessionId();
                        EnsureUserRepository().UpdateLastLogin(user.UserId);
                        EnsureUserRepository().IncrementAccountCount("GoogleCount");
                        onSuccess?.Invoke(user);
                    }, err =>
                    {
                        Debug.LogWarning($"[FirebaseAuthService] Lưu thông tin Firestore cho Google User thất bại: {err}");
                        onSuccess?.Invoke(user);
                    }, "Google");
                });
        });
    }

    // ── Public API: Sign In Anonymously (Guest) ──────────────────────────────

    public void SignInAnonymously(Action<FirebaseUser> onSuccess, Action<string> onFailure)
    {
        if (Auth == null)
        {
            onFailure?.Invoke("Chưa khởi tạo Firebase Authentication.");
            return;
        }

        // Chống spam tạo hàng loạt tài khoản khách từ cùng IP
        LoginThrottleService.CheckAllowed(
            LoginThrottleService.ActionGuest,
            "",
            onAllowed: () => DoSignInAnonymously(onSuccess, onFailure),
            onBlocked: message => onFailure?.Invoke(message));
    }

    private void DoSignInAnonymously(Action<FirebaseUser> onSuccess, Action<string> onFailure)
    {
        Auth.SignInAnonymouslyAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled)
            {
                onFailure?.Invoke("Đăng nhập khách bị hủy.");
                return;
            }
            if (task.IsFaulted)
            {
                string message = GetVietnameseErrorMessage(task.Exception);
                Debug.LogWarning($"[FirebaseAuthService] Anonymous Sign In Failed: {message}");
                onFailure?.Invoke(message);
                return;
            }

            AuthResult result = task.Result;
            FirebaseUser user = result.User;
            Debug.Log($"[FirebaseAuthService] Đăng nhập khách thành công (UID: {user.UserId})");

            // Kiểm tra xem Guest đã có profile chưa (tái sử dụng Anonymous session)
            EnsureUserRepository().GetUserProfile(user.UserId,
                existingProfile =>
                {
                    if (existingProfile != null && (existingProfile.IsBanned || (!string.IsNullOrEmpty(existingProfile.Status) && existingProfile.Status.Equals("banned", StringComparison.OrdinalIgnoreCase))))
                    {
                        Auth.SignOut();
                        OnUserBannedDetected?.Invoke(existingProfile);
                        string banReason = existingProfile.BanDetails != null
                            ? existingProfile.BanDetails.GetFormattedReasonsSummary(false)
                            : "Vi phạm Điều khoản Dịch vụ.";
                        string banNote = existingProfile.BanDetails != null && !string.IsNullOrEmpty(existingProfile.BanDetails.note)
                            ? $"\nGhi chú: {existingProfile.BanDetails.note}"
                            : "";
                        string msg = $"Tài khoản khách này đã bị khóa.\nLý do:\n{banReason}{banNote}";
                        Debug.LogWarning($"[FirebaseAuthService] Guest {user.UserId} bị khóa: {msg}");
                        onFailure?.Invoke(msg);
                        return;
                    }

                    AccountSessionService.Instance.RotateDeviceSessionId();
                    EnsureUserRepository().UpdateLastLogin(user.UserId);
                    onSuccess?.Invoke(user);
                },
                _ =>
                {
                    // Chưa có profile → cấp phát GuestX và lưu mới với provider "Guest"
                    EnsureUserRepository().AllocateGuestUsername(
                        guestName =>
                        {
                            EnsureUserRepository().SaveUserProfile(user.UserId, guestName, "",
                                () =>
                                {
                                    AccountSessionService.Instance.RotateDeviceSessionId();
                                    EnsureUserRepository().UpdateLastLogin(user.UserId);
                                    EnsureUserRepository().IncrementAccountCount("GuestCount");
                                    Debug.Log($"[FirebaseAuthService] Đã lưu profile Guest: {guestName} (UID: {user.UserId})");
                                    onSuccess?.Invoke(user);
                                },
                                saveErr =>
                                {
                                    Debug.LogWarning($"[FirebaseAuthService] Lưu profile Guest thất bại: {saveErr}");
                                    onSuccess?.Invoke(user); // Vẫn vào game dù lưu thất bại
                                }, "Guest");
                        },
                        allocErr =>
                        {
                            Debug.LogWarning($"[FirebaseAuthService] Cấp phát GuestUsername thất bại: {allocErr}");
                            onSuccess?.Invoke(user); // Vẫn vào game dù không có username
                        });
                });
        });
    }

    // ── Public API: Register with Email ──────────────────────────────────────

    public void RegisterWithEmail(string username, string email, string password, Action<FirebaseUser> onSuccess, Action<string> onFailure)
    {
        if (Auth == null)
        {
            onFailure?.Invoke("Chưa khởi tạo Firebase Authentication.");
            return;
        }

        if (!PasswordPolicy.Validate(password, out string policyError))
        {
            onFailure?.Invoke(policyError);
            return;
        }

        // Chống spam tạo hàng loạt tài khoản Email từ cùng IP
        LoginThrottleService.CheckAllowed(
            LoginThrottleService.ActionRegister,
            email,
            onAllowed: () => DoRegisterWithEmail(username, email, password, onSuccess, onFailure),
            onBlocked: message => onFailure?.Invoke(message));
    }

    private void DoRegisterWithEmail(string username, string email, string password, Action<FirebaseUser> onSuccess, Action<string> onFailure)
    {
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
                Debug.LogWarning($"[FirebaseAuthService] Register Failed: {message}");
                onFailure?.Invoke(message);
                return;
            }

            AuthResult result = task.Result;
            FirebaseUser user = result.User;
            Debug.Log($"[FirebaseAuthService] Đăng ký thành công: {user.Email} (UID: {user.UserId})");

            // Cập nhật DisplayName
            Firebase.Auth.UserProfile profile = new Firebase.Auth.UserProfile { DisplayName = username };
            user.UpdateUserProfileAsync(profile).ContinueWithOnMainThread(profileTask =>
            {
                if (profileTask.IsFaulted)
                {
                    Debug.LogWarning("[FirebaseAuthService] Không thể cập nhật DisplayName.");
                }

                // Ủy thác lưu hồ sơ sang UserRepository với provider "Email"
                EnsureUserRepository().SaveUserProfile(user.UserId, username, email, () =>
                {
                    EnsureUserRepository().IncrementAccountCount("EmailCount");
                    onSuccess?.Invoke(user);
                }, err =>
                {
                    Debug.LogWarning($"[FirebaseAuthService] Lưu hồ sơ Firestore thất bại: {err}");
                    onSuccess?.Invoke(user);
                }, "Email");
            });
        });
    }

    // ── Public API: Password Reset ───────────────────────────────────────────

    public void SendPasswordResetEmail(string email, Action onSuccess, Action<string> onFailure)
    {
        if (Auth == null)
        {
            onFailure?.Invoke("Chưa khởi tạo Firebase Authentication.");
            return;
        }

        // Chống spam email khôi phục mật khẩu (email bombing) theo email và IP
        LoginThrottleService.CheckAllowed(
            LoginThrottleService.ActionReset,
            email,
            onAllowed: () => DoSendPasswordResetEmail(email, onSuccess, onFailure),
            onBlocked: message => onFailure?.Invoke(message));
    }

    private void DoSendPasswordResetEmail(string email, Action onSuccess, Action<string> onFailure)
    {
        Auth.SendPasswordResetEmailAsync(email).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled)
            {
                onFailure?.Invoke("Yêu cầu gửi email bị hủy.");
                return;
            }
            if (task.IsFaulted)
            {
                // Không tiết lộ email có tồn tại hay không: coi như đã gửi thành công
                if (IsUserNotFound(task.Exception))
                {
                    onSuccess?.Invoke();
                    return;
                }

                string message = GetVietnameseErrorMessage(task.Exception);
                Debug.LogWarning($"[FirebaseAuthService] Password Reset Failed: {message}");
                onFailure?.Invoke(message);
                return;
            }

            Debug.Log("[FirebaseAuthService] Đã gửi yêu cầu email khôi phục mật khẩu.");
            onSuccess?.Invoke();
        });
    }

    private static bool IsCredentialFailure(AggregateException exception)
    {
        Exception inner = exception != null ? exception.Flatten().InnerException : null;
        if (inner is FirebaseException firebaseEx)
        {
            AuthError code = (AuthError)firebaseEx.ErrorCode;
            return code == AuthError.WrongPassword || code == AuthError.InvalidCredential || code == AuthError.UserNotFound;
        }
        return false;
    }

    private static bool IsUserNotFound(AggregateException exception)
    {
        Exception inner = exception != null ? exception.Flatten().InnerException : null;
        return inner is FirebaseException firebaseEx && (AuthError)firebaseEx.ErrorCode == AuthError.UserNotFound;
    }

    // ── Public API: Link Anonymous (Guest) Account ─────────────────────────

    public void LinkAnonymousWithEmail(string email, string password, Action<FirebaseUser> onSuccess, Action<string> onFailure)
    {
        if (!PasswordPolicy.Validate(password, out string policyError))
        {
            onFailure?.Invoke(policyError);
            return;
        }

        LinkCurrentUserWithCredential(
            EmailAuthProvider.GetCredential(email, password),
            providerLabel: "Email",
            fallbackEmail: email,
            onSuccess: onSuccess,
            onFailure: onFailure);
    }

    public void LinkAnonymousWithGoogle(string idToken, Action<FirebaseUser> onSuccess, Action<string> onFailure)
    {
        if (string.IsNullOrEmpty(idToken))
        {
            onFailure?.Invoke("Không nhận được Google ID Token.");
            return;
        }

        LinkCurrentUserWithCredential(
            GoogleAuthProvider.GetCredential(idToken, null),
            providerLabel: "Google",
            fallbackEmail: "",
            onSuccess: onSuccess,
            onFailure: onFailure);
    }

    private void LinkCurrentUserWithCredential(
        Credential credential,
        string providerLabel,
        string fallbackEmail,
        Action<FirebaseUser> onSuccess,
        Action<string> onFailure)
    {
        if (Auth == null || Auth.CurrentUser == null)
        {
            onFailure?.Invoke("Không tìm thấy phiên đăng nhập hiện tại.");
            return;
        }

        FirebaseUser user = Auth.CurrentUser;
        if (!user.IsAnonymous)
        {
            onFailure?.Invoke("Tài khoản này đã được liên kết trước đó.");
            return;
        }

        user.LinkWithCredentialAsync(credential).ContinueWithOnMainThread(linkTask =>
        {
            if (linkTask.IsCanceled)
            {
                onFailure?.Invoke("Thao tác liên kết tài khoản đã bị hủy.");
                return;
            }
            if (linkTask.IsFaulted)
            {
                string message = GetVietnameseErrorMessage(linkTask.Exception);
                Debug.LogWarning($"[FirebaseAuthService] LinkWithCredential ({providerLabel}) failed: {message}");
                onFailure?.Invoke(message);
                return;
            }

            FirebaseUser linkedUser = linkTask.Result != null && linkTask.Result.User != null
                ? linkTask.Result.User
                : Auth.CurrentUser;

            if (linkedUser == null)
            {
                onFailure?.Invoke("Liên kết thành công nhưng không đọc được thông tin tài khoản.");
                return;
            }

            linkedUser.ReloadAsync().ContinueWithOnMainThread(_ =>
            {
                linkedUser.TokenAsync(true).ContinueWithOnMainThread(__ =>
                {
                    FirebaseUser refreshedUser = Auth.CurrentUser ?? linkedUser;
                    string resolvedEmail = !string.IsNullOrEmpty(refreshedUser.Email) ? refreshedUser.Email : (fallbackEmail ?? "");
                    UserProfile cachedUserProfile = UserRepository.Instance != null ? UserRepository.Instance.CurrentProfile : null;
                    string displayName = !string.IsNullOrEmpty(refreshedUser.DisplayName)
                        ? refreshedUser.DisplayName
                        : (cachedUserProfile != null && !string.IsNullOrEmpty(cachedUserProfile.Username)
                            ? cachedUserProfile.Username
                            : (!string.IsNullOrEmpty(resolvedEmail) ? resolvedEmail : "Player"));

                    EnsureUserRepository().SaveUserProfile(
                        refreshedUser.UserId,
                        displayName,
                        resolvedEmail,
                        onSuccess: () =>
                        {
                            EnsureUserRepository().GetUserProfile(
                                refreshedUser.UserId,
                                ___ => onSuccess?.Invoke(refreshedUser),
                                ___ => onSuccess?.Invoke(refreshedUser));
                        },
                        onFailure: saveErr =>
                        {
                            Debug.LogWarning($"[FirebaseAuthService] Đã liên kết Auth ({providerLabel}) nhưng đồng bộ Firestore cảnh báo: {saveErr}");
                            onSuccess?.Invoke(refreshedUser);
                        },
                        provider: providerLabel);
                });
            });
        });
    }

    // ── Public API: Sign Out ─────────────────────────────────────────────────

    public void SignOut()
    {
        if (Auth != null && Auth.CurrentUser != null)
        {
            Auth.SignOut();
            Debug.Log("[FirebaseAuthService] Đã đăng xuất tài khoản.");
        }
    }

    // ── Helper: Exception sang Tiếng Việt ───────────────────────────────────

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
                case AuthError.UserNotFound:
                    // Gộp chung thông báo để không lộ email nào đã đăng ký (chống dò tài khoản)
                    return "Email hoặc mật khẩu không chính xác.";
                case AuthError.UserDisabled:
                    return "Tài khoản này đã bị khóa.";
                case AuthError.EmailAlreadyInUse:
                    return "Địa chỉ Email này đã được sử dụng bởi một tài khoản khác.";
                case AuthError.CredentialAlreadyInUse:
                    return "Tài khoản này đã được liên kết với một người chơi khác.";
                case AuthError.ProviderAlreadyLinked:
                    return "Tài khoản hiện tại đã liên kết phương thức đăng nhập này rồi.";
                case AuthError.RequiresRecentLogin:
                    return "Phiên đăng nhập đã cũ. Vui lòng đăng nhập lại rồi thử liên kết.";
                case AuthError.WeakPassword:
                    return "Mật khẩu quá yếu. Vui lòng dùng ít nhất 8 ký tự gồm chữ và số.";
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
