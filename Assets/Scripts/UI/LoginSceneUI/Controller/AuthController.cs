using System;
using System.Text.RegularExpressions;
using UnityEngine;
using Firebase.Extensions;
using Google;

/// <summary>
/// [Controller] Quản lý logic nghiệp vụ cho luồng Đăng nhập, Đăng ký và Quên mật khẩu.
/// Tiếp nhận sự kiện từ <see cref="LoginSceneView"/>, gọi <see cref="FirebaseService"/> và điều hướng UI.
/// </summary>
public class AuthController : MonoBehaviour
{
    [Header("── MVC References ──────────────────────")]
    [SerializeField] private LoginSceneView view;
    [SerializeField] private FirebaseService firebaseService;

    [Header("── Google Sign-In Configuration ─────────")]
    [SerializeField] private string webClientId = "1095233330488-34ob3csh3h0o10gmpt7b9js95tb0jmbk.apps.googleusercontent.com";

    // Email Regex Pattern
    private static readonly Regex EmailRegex = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

    // ─────────────────────────────────────────────────────────────────────────
    private void Start()
    {
        if (view == null) view = GetComponent<LoginSceneView>();
        if (firebaseService == null) firebaseService = FirebaseService.Instance;

        if (view != null)
        {
            view.OnSubmitLogin += HandleLogin;
            view.OnSubmitGoogleLogin += HandleGoogleLogin;
            view.OnSubmitRegister += HandleRegister;
            view.OnSubmitForgotPassword += HandleForgotPassword;
            view.OnOpenRegisterClicked += HandleOpenRegister;
            view.OnOpenForgotPasswordClicked += HandleOpenForgotPassword;
            view.OnBackToLoginClicked += HandleBackToLogin;
            view.OnLogoutClicked += HandleLogout;
        }
    }

    private void OnDestroy()
    {
        if (view != null)
        {
            view.OnSubmitLogin -= HandleLogin;
            view.OnSubmitGoogleLogin -= HandleGoogleLogin;
            view.OnSubmitRegister -= HandleRegister;
            view.OnSubmitForgotPassword -= HandleForgotPassword;
            view.OnOpenRegisterClicked -= HandleOpenRegister;
            view.OnOpenForgotPasswordClicked -= HandleOpenForgotPassword;
            view.OnBackToLoginClicked -= HandleBackToLogin;
            view.OnLogoutClicked -= HandleLogout;
        }
    }


    // ── Navigation Handlers ──────────────────────────────────────────────────

    private void HandleOpenRegister()
    {
        if (view != null) view.ShowRegisterPanel();
    }

    private void HandleOpenForgotPassword()
    {
        if (view != null) view.ShowForgotPasswordPanel();
    }

    private void HandleBackToLogin()
    {
        if (view != null) view.ShowLoginPanel();
    }

    // ── Auth Logic Handlers ──────────────────────────────────────────────────

    private void HandleLogin(string email, string password)
    {
        if (view == null) return;
        view.ClearLoginError();

        // 1. Form Validation
        if (string.IsNullOrEmpty(email))
        {
            view.ShowLoginError("Vui lòng nhập Email.");
            return;
        }
        if (!EmailRegex.IsMatch(email))
        {
            view.ShowLoginError("Email không đúng định dạng.");
            return;
        }
        if (string.IsNullOrEmpty(password))
        {
            view.ShowLoginError("Vui lòng nhập Mật khẩu.");
            return;
        }

        // 2. Call Firebase Service
        view.SetLoginLoading(true);
        EnsureFirebaseService().SignInWithEmail(email, password,
            user =>
            {
                view.SetLoginLoading(false);
                string username = !string.IsNullOrEmpty(user.DisplayName) ? user.DisplayName : user.Email;
                view.ShowNoticeDialog("Thành Công", $"Đăng nhập thành công!\nXin chào {username}.");
                view.OpenEnterGame();
                Debug.Log($"[AuthController] Đăng nhập thành công cho UID: {user.UserId}");
            },
            error =>
            {
                view.SetLoginLoading(false);
                view.ShowLoginError("Sai tài khoản hoặc mật khẩu.");
            });
    }

    private void HandleRegister(string username, string email, string password, string rePassword)
    {
        if (view == null) return;
        view.ClearRegisterError();

        // 1. Form Validation
        if (string.IsNullOrEmpty(username))
        {
            view.ShowRegisterError("Vui lòng nhập Tên người dùng.");
            return;
        }
        if (string.IsNullOrEmpty(email))
        {
            view.ShowRegisterError("Vui lòng nhập Email.");
            return;
        }
        if (!EmailRegex.IsMatch(email))
        {
            view.ShowRegisterError("Email không đúng định dạng.");
            return;
        }
        if (string.IsNullOrEmpty(password))
        {
            view.ShowRegisterError("Vui lòng nhập Mật khẩu.");
            return;
        }
        if (password.Length < 6)
        {
            view.ShowRegisterError("Mật khẩu phải chứa ít nhất 6 ký tự.");
            return;
        }
        if (password != rePassword)
        {
            view.ShowRegisterError("Mật khẩu nhập lại không khớp.");
            return;
        }

        // 2. Call Firebase Service
        view.SetRegisterLoading(true);
        EnsureFirebaseService().RegisterWithEmail(username, email, password,
            user =>
            {
                Debug.Log("[FirebaseService] Tạo tài khoản thành công");
                view.SetRegisterLoading(false);
                view.ShowLoginPanel();
                view.ShowNoticeDialog("Thành Công", "Đăng ký tài khoản thành công!\nVui lòng đăng nhập để tiếp tục.");
            },
            error =>
            {
                Debug.LogWarning("[FirebaseService] Tạo tài khoản thất bại");
                view.SetRegisterLoading(false);
                view.ShowRegisterError(error);
            });
    }

    private void HandleForgotPassword(string email)
    {
        if (view == null) return;
        view.ClearForgotStatus();

        // 1. Form Validation
        if (string.IsNullOrEmpty(email))
        {
            view.ShowForgotStatus("Vui lòng nhập Email khôi phục.", isError: true);
            return;
        }
        if (!EmailRegex.IsMatch(email))
        {
            view.ShowForgotStatus("Email không đúng định dạng.", isError: true);
            return;
        }

        // 2. Call Firebase Service
        view.SetForgotLoading(true);
        EnsureFirebaseService().SendPasswordResetEmail(email,
            () =>
            {
                view.SetForgotLoading(false);
                view.ShowForgotStatus("Đã gửi email khôi phục mật khẩu. Vui lòng kiểm tra hộp thư!", isError: false);
                view.ShowNoticeDialog("Thông Báo", "Link đặt lại mật khẩu đã được gửi đến email của bạn.");
            },
            error =>
            {
                view.SetForgotLoading(false);
                view.ShowForgotStatus(error, isError: true);
            });
    }

    private void HandleGoogleLogin()
    {
        if (view == null) return;
        view.ClearLoginError();

#if UNITY_EDITOR
        Debug.LogWarning("[AuthController] Đăng nhập Google Native SDK cần chạy trên thiết bị di động (Android / iOS).");
        view.ShowNoticeDialog("Thông Báo", "Đăng nhập bằng google chỉ hoạt động trên các thiết bị di động.");
#else
        view.SetLoginLoading(true);
        try
        {
            GoogleSignIn.Configuration = new GoogleSignInConfiguration
            {
                WebClientId = webClientId,
                RequestEmail = true,
                RequestIdToken = true
            };

            GoogleSignIn.DefaultInstance.SignIn().ContinueWithOnMainThread(task =>
            {
                if (task.IsCanceled)
                {
                    view.SetLoginLoading(false);
                    view.ShowLoginError("Đăng nhập bằng Google bị hủy.");
                }
                else if (task.IsFaulted)
                {
                    view.SetLoginLoading(false);
                    string errorMsg = task.Exception?.Flatten().InnerException?.Message ?? "Lỗi không xác định.";
                    Debug.LogError($"[AuthController] Google Sign-In error: {errorMsg}");
                    view.ShowLoginError($"Lỗi Google Sign-In: {errorMsg}");
                }
                else
                {
                    string idToken = task.Result.IdToken;
                    SignInWithGoogleIdToken(idToken);
                }
            });
        }
        catch (Exception ex)
        {
            view.SetLoginLoading(false);
            Debug.LogError($"[AuthController] Google Sign-In exception: {ex.Message}");
            view.ShowLoginError($"Không thể mở Google Sign-In: {ex.Message}");
        }
#endif
    }

    /// <summary>
    /// Xử lý đăng nhập với Firebase Auth sau khi nhận được ID Token từ Google Sign-In Native SDK.
    /// </summary>
    public void SignInWithGoogleIdToken(string idToken)
    {
        if (view == null) return;
        if (string.IsNullOrEmpty(idToken))
        {
            view.ShowLoginError("Không nhận được Google ID Token.");
            return;
        }

        view.SetLoginLoading(true);
        EnsureFirebaseService().SignInWithGoogle(idToken,
            user =>
            {
                view.SetLoginLoading(false);
                string username = !string.IsNullOrEmpty(user.DisplayName) ? user.DisplayName : user.Email;
                view.ShowNoticeDialog("Thành Công", $"Đăng nhập thành công!\nXin chào {username}.");
                view.OpenEnterGame();
                Debug.Log($"[AuthController] Đăng nhập Google thành công cho UID: {user.UserId}");
            },
            error =>
            {
                view.SetLoginLoading(false);
                view.ShowLoginError($"Đăng nhập Google thất bại: {error}");
            });
    }

    private void HandleLogout()
    {
        EnsureFirebaseService().SignOut();
        if (view != null)
        {
            view.ShowLoginStateAfterLogout();
            view.ShowNoticeDialog("Thông Báo", "Đăng xuất tài khoản thành công!");
        }
        Debug.Log("[AuthController] Đăng xuất tài khoản thành công.");
    }

    private FirebaseService EnsureFirebaseService()
    {
        if (firebaseService == null)
        {
            firebaseService = FirebaseService.Instance;
        }
        return firebaseService;
    }


}
