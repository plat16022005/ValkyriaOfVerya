using System;
using System.Text.RegularExpressions;
using Firebase.Auth;
using UnityEngine;
using UnityEngine.SceneManagement;
#if !UNITY_EDITOR
using Google;
#endif

/// <summary>
/// [Service] Quản lý phiên tài khoản ở trong game (LobbyScene):
/// - Nhận diện tài khoản Khách (Anonymous) vs tài khoản đã liên kết (Email / Google).
/// - Kiểm tra form & liên kết tài khoản Khách sang Email hoặc Google (giữ nguyên UID & tiến trình).
/// - Đăng xuất an toàn, dọn dữ liệu phiên & quay về màn hình Đăng nhập (<c>SampleScene</c>).
/// </summary>
public class AccountSessionService
{
    public const string LoginSceneName = "SampleScene";
    private static readonly Regex EmailRegex = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

    private static AccountSessionService instance;
    public static AccountSessionService Instance => instance ??= new AccountSessionService();

    /// <summary>
    /// Thông tin lý do vừa bị hệ thống buộc thoát về màn hình đăng nhập.
    /// </summary>
    public class ForceExitNotice
    {
        public ForceExitReason Reason { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
        public ServerInfo Server { get; set; }
        public bool RequiresSignOut { get; set; }
    }

    private ForceExitNotice pendingForceExitNotice;

    /// <summary>Mã phiên làm việc duy nhất của thiết bị hiện tại (dùng phát hiện đăng nhập trùng thiết bị).</summary>
    public string CurrentDeviceSessionId { get; private set; } = string.Empty;

    public bool HasPendingForceExitNotice => pendingForceExitNotice != null;

    public string EnsureDeviceSessionId()
    {
        if (string.IsNullOrWhiteSpace(CurrentDeviceSessionId))
        {
            CurrentDeviceSessionId = Guid.NewGuid().ToString("N");
        }
        return CurrentDeviceSessionId;
    }

    public string RotateDeviceSessionId()
    {
        CurrentDeviceSessionId = Guid.NewGuid().ToString("N");
        return CurrentDeviceSessionId;
    }

    public void AdoptDeviceSessionId(string sessionId)
    {
        if (!string.IsNullOrWhiteSpace(sessionId))
        {
            CurrentDeviceSessionId = sessionId.Trim();
        }
    }

    public void ClearDeviceSessionId()
    {
        CurrentDeviceSessionId = string.Empty;
    }

    public ForceExitNotice ConsumePendingForceExitNotice()
    {
        ForceExitNotice notice = pendingForceExitNotice;
        pendingForceExitNotice = null;
        return notice;
    }

    public void ClearPendingForceExitNotice()
    {
        pendingForceExitNotice = null;
    }

    /// <summary>
    /// Kiểm tra tài khoản hiện tại có phải tài khoản Khách (chưa liên kết Email / Google) hay không.
    /// </summary>
    public bool IsGuestAccount()
    {
        FirebaseUser user = FirebaseAuthService.Instance != null ? FirebaseAuthService.Instance.CurrentUser : null;
        if (user != null)
        {
            if (user.IsAnonymous) return true;

            if (user.ProviderData != null)
            {
                foreach (var info in user.ProviderData)
                {
                    if (info != null &&
                        (string.Equals(info.ProviderId, "google.com", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(info.ProviderId, "password", StringComparison.OrdinalIgnoreCase)))
                    {
                        return false;
                    }
                }
            }
        }

        UserProfile cachedProfile = UserRepository.Instance != null ? UserRepository.Instance.CurrentProfile : null;
        if (cachedProfile != null && !string.IsNullOrWhiteSpace(cachedProfile.Provider))
        {
            return string.Equals(cachedProfile.Provider.Trim(), "Guest", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    /// <summary>
    /// Lấy thông tin hiển thị phương thức đăng nhập hiện tại (providerKey, label tiếng Việt, email).
    /// </summary>
    public void GetAccountProviderInfo(out string providerKey, out string providerLabel, out string email)
    {
        providerKey = "Guest";
        providerLabel = "Tài khoản Khách";
        email = "";

        FirebaseUser user = FirebaseAuthService.Instance != null ? FirebaseAuthService.Instance.CurrentUser : null;
        UserProfile cachedProfile = UserRepository.Instance != null ? UserRepository.Instance.CurrentProfile : null;

        if (user != null)
        {
            if (!string.IsNullOrWhiteSpace(user.Email))
            {
                email = user.Email.Trim();
            }

            if (IsGuestAccount())
            {
                providerKey = "Guest";
                providerLabel = "Tài khoản Khách (Chưa liên kết)";
                return;
            }

            bool hasGoogle = false;
            bool hasPassword = false;
            if (user.ProviderData != null)
            {
                foreach (var info in user.ProviderData)
                {
                    if (info == null) continue;
                    if (string.Equals(info.ProviderId, "google.com", StringComparison.OrdinalIgnoreCase))
                    {
                        hasGoogle = true;
                        if (string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(info.Email))
                        {
                            email = info.Email.Trim();
                        }
                    }
                    else if (string.Equals(info.ProviderId, "password", StringComparison.OrdinalIgnoreCase))
                    {
                        hasPassword = true;
                        if (string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(info.Email))
                        {
                            email = info.Email.Trim();
                        }
                    }
                }
            }

            if (hasGoogle)
            {
                providerKey = "Google";
                providerLabel = "Đã liên kết Google";
                return;
            }

            if (hasPassword)
            {
                providerKey = "Email";
                providerLabel = "Đã liên kết Email";
                return;
            }
        }

        if (cachedProfile != null)
        {
            if (string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(cachedProfile.Email))
            {
                email = cachedProfile.Email.Trim();
            }

            if (string.Equals(cachedProfile.Provider, "Google", StringComparison.OrdinalIgnoreCase))
            {
                providerKey = "Google";
                providerLabel = "Đã liên kết Google";
            }
            else if (string.Equals(cachedProfile.Provider, "Email", StringComparison.OrdinalIgnoreCase))
            {
                providerKey = "Email";
                providerLabel = "Đã liên kết Email";
            }
        }
    }

    public bool ValidateLinkEmailForm(string rawEmail, string password, string confirmPassword, out string cleanEmail, out string error)
    {
        cleanEmail = string.IsNullOrWhiteSpace(rawEmail) ? "" : rawEmail.Trim();

        if (string.IsNullOrEmpty(cleanEmail))
        {
            error = "Vui lòng nhập địa chỉ Email.";
            return false;
        }

        if (!EmailRegex.IsMatch(cleanEmail))
        {
            error = "Email không đúng định dạng.";
            return false;
        }

        if (!PasswordPolicy.Validate(password, out string passwordPolicyError))
        {
            error = passwordPolicyError;
            return false;
        }

        if (password != confirmPassword)
        {
            error = "Mật khẩu nhập lại không khớp.";
            return false;
        }

        error = "";
        return true;
    }

    public void LinkGuestWithEmail(string rawEmail, string password, string confirmPassword, Action onSuccess, Action<string> onFailure)
    {
        if (!IsGuestAccount())
        {
            onFailure?.Invoke("Tài khoản này đã được liên kết trước đó.");
            return;
        }

        if (!ValidateLinkEmailForm(rawEmail, password, confirmPassword, out string cleanEmail, out string validationError))
        {
            onFailure?.Invoke(validationError);
            return;
        }

        FirebaseAuthService.Instance.LinkAnonymousWithEmail(
            cleanEmail,
            password,
            onSuccess: _ => onSuccess?.Invoke(),
            onFailure: err => onFailure?.Invoke(string.IsNullOrWhiteSpace(err) ? "Không thể liên kết Email." : err));
    }

    public void LinkGuestWithGoogle(string idToken, Action onSuccess, Action<string> onFailure)
    {
        if (!IsGuestAccount())
        {
            onFailure?.Invoke("Tài khoản này đã được liên kết trước đó.");
            return;
        }

        if (string.IsNullOrWhiteSpace(idToken))
        {
            onFailure?.Invoke("Không nhận được Google ID Token.");
            return;
        }

        FirebaseAuthService.Instance.LinkAnonymousWithGoogle(
            idToken,
            onSuccess: _ => onSuccess?.Invoke(),
            onFailure: err => onFailure?.Invoke(string.IsNullOrWhiteSpace(err) ? "Không thể liên kết Google." : err));
    }

    /// <summary>
    /// Đăng xuất toàn bộ phiên chơi hiện tại, giải phóng bộ nhớ và quay về màn hình Đăng nhập.
    /// </summary>
    public void SignOutToLoginScene()
    {
        ClearPendingForceExitNotice();
        CleanupSessionAndReturnToLoginScene(signOutAuth: true);
    }

    /// <summary>
    /// Buộc người chơi thoát phiên hiện tại (khi bảo trì hoặc đăng nhập trên thiết bị khác),
    /// lưu lại thông báo để hiển thị tại <c>SampleScene</c>.
    /// </summary>
    public void ForceExitToLoginScene(ForceExitNotice notice)
    {
        pendingForceExitNotice = notice;
        bool shouldSignOut = notice == null || notice.RequiresSignOut;
        CleanupSessionAndReturnToLoginScene(signOutAuth: shouldSignOut);
    }

    private void CleanupSessionAndReturnToLoginScene(bool signOutAuth)
    {
        if (RuntimeSessionGuard.HasInstance)
        {
            RuntimeSessionGuard.Instance.StopWatching();
        }

        Time.timeScale = 1f;
        BattleLoadingPreloadService.Instance?.ResetPreloadState();

        if (PlaytimeSessionTracker.HasInstance)
        {
            PlaytimeSessionTracker.Instance.EndSessionAndFlush();
        }

        if (TutorialController.Instance != null)
        {
            TutorialController.Instance.ResetForLogout();
        }
        else if (DialogueController.Instance != null)
        {
            DialogueController.Instance.Stop(invokeCallback: false);
        }

        if (signOutAuth)
        {
            FirebaseAuthService.Instance?.SignOut();

#if !UNITY_EDITOR
            try
            {
                if (GoogleSignIn.DefaultInstance != null)
                {
                    GoogleSignIn.DefaultInstance.SignOut();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AccountSessionService] Google SignOut warning: {ex.Message}");
            }
#endif

            ClearDeviceSessionId();
            UserRepository.Instance?.ClearCurrentProfile();
        }

        PlayerDataManager.Instance?.Clear();

        Debug.Log($"[AccountSessionService] Chuyển về màn hình Đăng nhập (signOutAuth={signOutAuth}).");
        SceneManager.LoadScene(LoginSceneName, LoadSceneMode.Single);
    }
}
