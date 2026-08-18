using System;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// [Controller] Quản lý logic nghiệp vụ cho luồng Đăng nhập, Đăng ký và Quên mật khẩu.
/// Tiếp nhận sự kiện từ <see cref="LoginSceneView"/>, gọi <see cref="FirebaseService"/> và điều hướng UI.
/// </summary>
public class AuthController : MonoBehaviour
{
    [Header("── MVC References ──────────────────────")]
    [SerializeField] private LoginSceneView view;
    [SerializeField] private FirebaseService firebaseService;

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
            view.OnSubmitRegister += HandleRegister;
            view.OnSubmitForgotPassword += HandleForgotPassword;
            view.OnOpenRegisterClicked += HandleOpenRegister;
            view.OnOpenForgotPasswordClicked += HandleOpenForgotPassword;
            view.OnBackToLoginClicked += HandleBackToLogin;
        }
    }

    private void OnDestroy()
    {
        if (view != null)
        {
            view.OnSubmitLogin -= HandleLogin;
            view.OnSubmitRegister -= HandleRegister;
            view.OnSubmitForgotPassword -= HandleForgotPassword;
            view.OnOpenRegisterClicked -= HandleOpenRegister;
            view.OnOpenForgotPasswordClicked -= HandleOpenForgotPassword;
            view.OnBackToLoginClicked -= HandleBackToLogin;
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
                Debug.Log($"[AuthController] Đăng nhập thành công cho UID: {user.UserId}");
            },
            error =>
            {
                view.SetLoginLoading(false);
                view.ShowLoginError(error);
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

    private FirebaseService EnsureFirebaseService()
    {
        if (firebaseService == null)
        {
            firebaseService = FirebaseService.Instance;
        }
        return firebaseService;
    }
}
