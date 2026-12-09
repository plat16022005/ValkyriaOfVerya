using System;
using Firebase.Auth;

/// <summary>
/// [Service Interface] Quản lý các chức năng xác thực người dùng (Authentication).
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Thông tin người dùng hiện tại đang đăng nhập.
    /// </summary>
    FirebaseUser CurrentUser { get; }

    /// <summary>
    /// Kiểm tra tài khoản hiện tại có đang là tài khoản Khách (Anonymous) hay không.
    /// </summary>
    bool IsCurrentUserAnonymous { get; }

    /// <summary>
    /// Liên kết tài khoản Khách hiện tại với Email & Mật khẩu (giữ nguyên UID & tiến trình game).
    /// </summary>
    void LinkAnonymousWithEmail(string email, string password, Action<FirebaseUser> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Liên kết tài khoản Khách hiện tại với Google ID Token (giữ nguyên UID & tiến trình game).
    /// </summary>
    void LinkAnonymousWithGoogle(string idToken, Action<FirebaseUser> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Đăng nhập bằng Email và Password.
    /// </summary>
    void SignInWithEmail(string email, string password, Action<FirebaseUser> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Đăng nhập bằng Google ID Token.
    /// </summary>
    void SignInWithGoogle(string idToken, Action<FirebaseUser> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Đăng nhập ẩn danh (Firebase Anonymous Auth) — dành cho tài khoản Khách.
    /// </summary>
    void SignInAnonymously(Action<FirebaseUser> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Đăng ký tài khoản mới bằng Email và Password.
    /// </summary>
    void RegisterWithEmail(string username, string email, string password, Action<FirebaseUser> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Gửi email đặt lại / khôi phục mật khẩu.
    /// </summary>
    void SendPasswordResetEmail(string email, Action onSuccess, Action<string> onFailure);

    /// <summary>
    /// Đăng xuất tài khoản hiện tại.
    /// </summary>
    void SignOut();
}
