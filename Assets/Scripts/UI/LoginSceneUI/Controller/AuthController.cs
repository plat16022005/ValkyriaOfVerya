using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using Firebase.Extensions;
using Google;

/// <summary>
/// [Controller] Quản lý logic nghiệp vụ cho luồng Đăng nhập, Đăng ký và Quên mật khẩu.
/// Tiếp nhận sự kiện từ <see cref="LoginSceneView"/>, gọi <see cref="FirebaseAuthService"/> và điều hướng UI.
/// </summary>
public class AuthController : MonoBehaviour
{
    [Header("── MVC & Service References ──────────")]
    [SerializeField] private LoginSceneView view;
    [SerializeField] private FirebaseAuthService authService;

    [Header("── Google Sign-In Configuration ─────────")]
    [SerializeField] private string webClientId = "1095233330488-34ob3csh3h0o10gmpt7b9js95tb0jmbk.apps.googleusercontent.com";
    public string WebClientId => webClientId;

    // Email Regex Pattern
    private static readonly Regex EmailRegex = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

    // ─────────────────────────────────────────────────────────────────────────
    private void Start()
    {
        if (view == null) view = GetComponent<LoginSceneView>();
        if (authService == null) authService = FirebaseAuthService.Instance;

        if (authService != null)
        {
            authService.OnUserBannedDetected += HandleUserBanned;
        }

        if (view != null)
        {
            view.OnSubmitLogin += HandleLogin;
            view.OnSubmitGoogleLogin += HandleGoogleLogin;
            view.OnSubmitGuestLogin += HandleGuestLogin;
            view.OnSubmitRegister += HandleRegister;
            view.OnSubmitForgotPassword += HandleForgotPassword;
            view.OnOpenRegisterClicked += HandleOpenRegister;
            view.OnOpenForgotPasswordClicked += HandleOpenForgotPassword;
            view.OnBackToLoginClicked += HandleBackToLogin;
            view.OnLogoutClicked += HandleLogout;
            view.OnOpenTermsClicked += HandleOpenTerms;
            view.OnOpenPolicyClicked += HandleOpenPolicy;
            view.OnBannedViewTermsClicked += HandleBannedViewTerms;
        }
    }

    private void OnDestroy()
    {
        if (authService != null)
        {
            authService.OnUserBannedDetected -= HandleUserBanned;
        }

        if (view != null)
        {
            view.OnSubmitLogin -= HandleLogin;
            view.OnSubmitGoogleLogin -= HandleGoogleLogin;
            view.OnSubmitGuestLogin -= HandleGuestLogin;
            view.OnSubmitRegister -= HandleRegister;
            view.OnSubmitForgotPassword -= HandleForgotPassword;
            view.OnOpenRegisterClicked -= HandleOpenRegister;
            view.OnOpenForgotPasswordClicked -= HandleOpenForgotPassword;
            view.OnBackToLoginClicked -= HandleBackToLogin;
            view.OnLogoutClicked -= HandleLogout;
            view.OnOpenTermsClicked -= HandleOpenTerms;
            view.OnOpenPolicyClicked -= HandleOpenPolicy;
            view.OnBannedViewTermsClicked -= HandleBannedViewTerms;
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

    private void HandleGuestLogin()
    {
        if (view == null) return;

        view.SetLoginLoading(true);
        EnsureAuthService().SignInAnonymously(
            user =>
            {
                view.SetLoginLoading(false);
                Debug.Log($"[AuthController] Đăng nhập khách thành công (UID: {user.UserId})");
                view.OpenEnterGame();
            },
            error =>
            {
                view.SetLoginLoading(false);
                view.ShowNoticeDialog("Lỗi", $"Không thể đăng nhập khách.\n{error}");
                Debug.LogWarning($"[AuthController] Đăng nhập khách thất bại: {error}");
            });
    }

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

        // 2. Call Auth Service
        view.SetLoginLoading(true);
        EnsureAuthService().SignInWithEmail(email, password,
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
                view.ShowLoginError(!string.IsNullOrEmpty(error) ? error : "Sai tài khoản hoặc mật khẩu.");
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
        if (!view.IsTermsAccepted)
        {
            view.ShowRegisterError("Vui lòng đọc và đồng ý với Điều khoản & Dịch vụ.");
            return;
        }

        // 2. Call Auth Service
        view.SetRegisterLoading(true);
        EnsureAuthService().RegisterWithEmail(username, email, password,
            user =>
            {
                Debug.Log("[AuthController] Tạo tài khoản thành công");
                view.SetRegisterLoading(false);
                view.ShowLoginPanel();
                view.ShowNoticeDialog("Thành Công", "Đăng ký tài khoản thành công!\nVui lòng đăng nhập để tiếp tục.");
            },
            error =>
            {
                Debug.LogWarning($"[AuthController] Tạo tài khoản thất bại: {error}");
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

        // 2. Call Auth Service
        view.SetForgotLoading(true);
        EnsureAuthService().SendPasswordResetEmail(email,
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
            if (GoogleSignIn.Configuration == null)
            {
                GoogleSignIn.Configuration = new GoogleSignInConfiguration
                {
                    WebClientId = webClientId,
                    RequestEmail = true,
                    RequestIdToken = true
                };
            }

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
                    string errorMsg = "Lỗi không xác định.";
                    if (task.Exception != null)
                    {
                        Exception baseEx = task.Exception.Flatten().InnerException ?? task.Exception;
                        if (baseEx is GoogleSignIn.SignInException signInEx)
                        {
                            switch (signInEx.Status)
                            {
                                case GoogleSignInStatusCode.DeveloperError:
                                    errorMsg = "Lỗi cấu hình (DeveloperError - Code 10): Mã SHA-1 của máy chưa được thêm vào Firebase Console hoặc Web Client ID chưa khớp.";
                                    break;
                                case GoogleSignInStatusCode.NetworkError:
                                    errorMsg = "Lỗi kết nối mạng khi đăng nhập Google.";
                                    break;
                                case GoogleSignInStatusCode.ApiNotConnected:
                                    errorMsg = "Dịch vụ Google Play Services chưa được kết nối trên thiết bị.";
                                    break;
                                case GoogleSignInStatusCode.Timeout:
                                    errorMsg = "Đăng nhập Google quá thời gian chờ (Timeout). Vui lòng thử lại.";
                                    break;
                                case GoogleSignInStatusCode.Canceled:
                                    errorMsg = "Đăng nhập Google bị hủy.";
                                    break;
                                default:
                                    errorMsg = $"Lỗi Google Sign-In ({signInEx.Status}): {signInEx.Message}";
                                    break;
                            }
                        }
                        else
                        {
                            errorMsg = baseEx.Message;
                        }
                    }
                    Debug.LogError($"[AuthController] Google Sign-In error: {errorMsg}");
                    view.ShowLoginError(errorMsg);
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
        EnsureAuthService().SignInWithGoogle(idToken,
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
        EnsureAuthService().SignOut();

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
            Debug.LogWarning($"[AuthController] Google SignOut warning: {ex.Message}");
        }
#endif

        if (view != null)
        {
            view.ShowLoginStateAfterLogout();
            view.ShowNoticeDialog("Thông Báo", "Đăng xuất tài khoản thành công!");
        }
        Debug.Log("[AuthController] Đăng xuất tài khoản thành công.");
    }

    private FirebaseAuthService EnsureAuthService()
    {
        if (authService == null)
        {
            authService = FirebaseAuthService.Instance;
        }
        return authService;
    }

    // ── Banned & Terms Handlers ──────────────────────────────────────────────

    private UserProfile lastBannedProfile;

    private void HandleUserBanned(UserProfile profile)
    {
        lastBannedProfile = profile;
        if (view != null && profile != null)
        {
            view.SetLoginLoading(false);
            view.ShowBannedDialog(profile);
        }
    }

    private void HandleBannedViewTerms()
    {
        if (view == null) return;

        var banDetails = view.CurrentBanDetails ?? lastBannedProfile?.BanDetails;
        if (banDetails != null && (banDetails.terms?.Count > 0 || !string.IsNullOrEmpty(banDetails.termContent) || banDetails.termTitles?.Count > 0 || !string.IsNullOrEmpty(banDetails.termTitle)))
        {
            view.ShowTermsPolicyPanel("CHI TIẾT ĐIỀU KHOẢN VI PHẠM", banDetails.GetFormattedDetailedContent());
        }
        else
        {
            HandleOpenTerms();
        }
    }

    private void HandleOpenTerms()
    {
        if (view == null) return;
        view.SetTermsLoading(true);
        view.ShowTermsPolicyPanel("ĐIỀU KHOẢN DỊCH VỤ", "Đang tải dữ liệu từ máy chủ...");

        var currentBan = view.CurrentBanDetails ?? lastBannedProfile?.BanDetails;
        var violatedIds = currentBan?.termIds ?? new List<string>();
        var violatedTitles = currentBan?.GetViolationTitles() ?? new List<string>();

        LoginFlowService.Instance.GetTermsList(
            items =>
            {
                if (items == null || items.Count == 0)
                {
                    view.ShowTermsPolicyPanel("ĐIỀU KHOẢN DỊCH VỤ", "Hiện chưa có thông tin điều khoản dịch vụ.");
                    return;
                }

                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    bool isViolated = false;
                    if (currentBan != null)
                    {
                        if (violatedIds.Exists(id => string.Equals(id, item.Id, StringComparison.OrdinalIgnoreCase)))
                        {
                            isViolated = true;
                        }
                        else
                        {
                            foreach (var vt in violatedTitles)
                            {
                                if (!string.IsNullOrEmpty(vt) && !string.IsNullOrEmpty(item.Title) &&
                                    (vt.Equals(item.Title, StringComparison.OrdinalIgnoreCase) ||
                                     vt.IndexOf(item.Title, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     item.Title.IndexOf(vt, StringComparison.OrdinalIgnoreCase) >= 0))
                                {
                                    isViolated = true;
                                    break;
                                }
                            }
                        }
                    }

                    if (isViolated)
                    {
                        sb.AppendLine($"<color=#FF4444><b>[VI PHẠM] {i + 1}. {item.Title.ToUpper()}</b></color>");
                        sb.AppendLine($"<color=#FFB4B4>{item.Content}</color>");
                    }
                    else
                    {
                        sb.AppendLine($"<color=#FFCC00><b>{i + 1}. {item.Title.ToUpper()}</b></color>");
                        sb.AppendLine(item.Content);
                    }
                    sb.AppendLine();
                }
                view.ShowTermsPolicyPanel("ĐIỀU KHOẢN DỊCH VỤ", sb.ToString().TrimEnd());
            },
            error =>
            {
                view.ShowTermsPolicyPanel("ĐIỀU KHOẢN DỊCH VỤ", $"Không thể tải điều khoản dịch vụ:\n{error}");
            });
    }

    private void HandleOpenPolicy()
    {
        if (view == null) return;
        view.SetTermsLoading(true);
        view.ShowTermsPolicyPanel("CHÍNH SÁCH BẢO MẬT", "Đang tải dữ liệu từ máy chủ...");

        LoginFlowService.Instance.GetPolicyList(
            items =>
            {
                if (items == null || items.Count == 0)
                {
                    view.ShowTermsPolicyPanel("CHÍNH SÁCH BẢO MẬT", "Hiện chưa có thông tin chính sách bảo mật.");
                    return;
                }

                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                for (int i = 0; i < items.Count; i++)
                {
                    sb.AppendLine($"<color=#FFCC00><b>{i + 1}. {items[i].Title.ToUpper()}</b></color>");
                    sb.AppendLine(items[i].Content);
                    sb.AppendLine();
                }
                view.ShowTermsPolicyPanel("CHÍNH SÁCH BẢO MẬT", sb.ToString().TrimEnd());
            },
            error =>
            {
                view.ShowTermsPolicyPanel("CHÍNH SÁCH BẢO MẬT", $"Không thể tải chính sách bảo mật:\n{error}");
            });
    }


}
