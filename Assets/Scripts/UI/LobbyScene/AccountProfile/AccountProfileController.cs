using System;
using UnityEngine;
#if !UNITY_EDITOR
using Firebase.Extensions;
using Google;
#endif

/// <summary>
/// [Controller] Điều phối Trang Hồ Sơ Chỉ Huy (<c>PanelAccountProfile</c>) theo chuẩn MVC 5 lớp:
/// - Nạp &amp; cập nhật realtime dữ liệu từ <see cref="PlayerDataManager"/>, <see cref="AccountSessionService"/>, <see cref="PlayerSessionManager"/>.
/// - Xử lý Đổi tên (<see cref="PlayerNameInputController"/>), Sao chép UID, Xem chi tiết đội hình/kho tướng,
///   Liên kết tài khoản Khách (Email / Google) và Đăng xuất.
/// </summary>
public class AccountProfileController : MonoBehaviour
{
    private const string GoogleWebClientId = "1095233330488-34ob3csh3h0o10gmpt7b9js95tb0jmbk.apps.googleusercontent.com";

    [SerializeField] private AccountProfileView view;

    public event Action OnCloseRequested;
    public event Action OnOpenFullInspectRequested;

    private bool isLinkingInProgress;
    private Sprite fallbackAvatarSprite;

    public void SetView(AccountProfileView targetView)
    {
        if (view == targetView && view != null) return;
        UnbindViewEvents();
        view = targetView;
        EnsureView();
        BindViewEvents();
    }

    public void SetFallbackAvatarSprite(Sprite sprite)
    {
        if (sprite != null)
        {
            fallbackAvatarSprite = sprite;
        }
    }

    private void Awake()
    {
        EnsureView();
        BindViewEvents();
    }

    private void OnEnable()
    {
        EnsureView();
        BindViewEvents();
        SubscribeDataEvents();
        RefreshProfile();
    }

    private void OnDisable()
    {
        UnsubscribeDataEvents();
    }

    private void OnDestroy()
    {
        UnsubscribeDataEvents();
        UnbindViewEvents();
    }

    public void OpenPanel(Sprite lobbyAvatarSprite = null)
    {
        if (lobbyAvatarSprite != null)
        {
            fallbackAvatarSprite = lobbyAvatarSprite;
        }

        EnsureView();
        BindViewEvents();
        SubscribeDataEvents();
        view.Show();
        view.SetStatusMessage("");
        RefreshProfile();
    }

    public void ClosePanel()
    {
        if (view != null)
        {
            view.Hide();
        }
    }

    private void EnsureView()
    {
        if (view == null)
        {
            view = GetComponent<AccountProfileView>() ?? gameObject.AddComponent<AccountProfileView>();
        }
        view.AutoFindReferences();
        view.BindUIEvents();
    }

    private void BindViewEvents()
    {
        if (view == null) return;
        UnbindViewEvents();

        view.OnCloseClicked += HandleCloseClicked;
        view.OnRenameClicked += HandleRenameClicked;
        view.OnCopyUidClicked += HandleCopyUidClicked;
        view.OnInspectLineupClicked += HandleInspectLineupClicked;
        view.OnOpenLinkModalClicked += HandleOpenLinkModalClicked;
        view.OnSubmitLinkEmail += HandleSubmitLinkEmail;
        view.OnLinkGoogleClicked += HandleLinkGoogleClicked;
        view.OnCancelLinkClicked += HandleCancelLinkClicked;
        view.OnOpenLogoutConfirmClicked += HandleOpenLogoutConfirmClicked;
        view.OnConfirmLogoutClicked += HandleConfirmLogoutClicked;
        view.OnCancelLogoutClicked += HandleCancelLogoutClicked;
    }

    private void UnbindViewEvents()
    {
        if (view == null) return;

        view.OnCloseClicked -= HandleCloseClicked;
        view.OnRenameClicked -= HandleRenameClicked;
        view.OnCopyUidClicked -= HandleCopyUidClicked;
        view.OnInspectLineupClicked -= HandleInspectLineupClicked;
        view.OnOpenLinkModalClicked -= HandleOpenLinkModalClicked;
        view.OnSubmitLinkEmail -= HandleSubmitLinkEmail;
        view.OnLinkGoogleClicked -= HandleLinkGoogleClicked;
        view.OnCancelLinkClicked -= HandleCancelLinkClicked;
        view.OnOpenLogoutConfirmClicked -= HandleOpenLogoutConfirmClicked;
        view.OnConfirmLogoutClicked -= HandleConfirmLogoutClicked;
        view.OnCancelLogoutClicked -= HandleCancelLogoutClicked;
    }

    private void SubscribeDataEvents()
    {
        var mgr = PlayerDataManager.Instance;
        if (mgr == null) return;

        mgr.OnProfileUpdated -= HandleProfileUpdated;
        mgr.OnProfileUpdated += HandleProfileUpdated;
        mgr.OnWalletUpdated -= HandleWalletUpdated;
        mgr.OnWalletUpdated += HandleWalletUpdated;
        mgr.OnHeroesUpdated -= HandleHeroesUpdated;
        mgr.OnHeroesUpdated += HandleHeroesUpdated;
        mgr.OnEquipmentsUpdated -= HandleEquipmentsUpdated;
        mgr.OnEquipmentsUpdated += HandleEquipmentsUpdated;
        mgr.OnProgressUpdated -= HandleProgressUpdated;
        mgr.OnProgressUpdated += HandleProgressUpdated;
    }

    private void UnsubscribeDataEvents()
    {
        var mgr = PlayerDataManager.Instance;
        if (mgr == null) return;

        mgr.OnProfileUpdated -= HandleProfileUpdated;
        mgr.OnWalletUpdated -= HandleWalletUpdated;
        mgr.OnHeroesUpdated -= HandleHeroesUpdated;
        mgr.OnEquipmentsUpdated -= HandleEquipmentsUpdated;
        mgr.OnProgressUpdated -= HandleProgressUpdated;
    }

    private void HandleProfileUpdated(PlayerProfileDocument _) => RefreshProfile();
    private void HandleWalletUpdated(PlayerWalletDocument _) => RefreshProfile();
    private void HandleHeroesUpdated(PlayerHeroesDocument _) => RefreshProfile();
    private void HandleEquipmentsUpdated(PlayerEquipmentsDocument _) => RefreshProfile();
    private void HandleProgressUpdated(PlayerProgressDocument _) => RefreshProfile();

    public void RefreshProfile()
    {
        if (view == null) return;

        var mgr = PlayerDataManager.Instance;
        var profile = mgr != null ? mgr.Profile : null;
        var wallet = mgr != null ? mgr.Wallet : null;
        var progress = mgr != null ? mgr.Progress : null;

        int level = profile != null ? Mathf.Max(1, profile.Level) : 1;
        int curExp = profile != null ? Mathf.Max(0, profile.Exp) : 0;
        long reqExp = Math.Max(100L, level * 1000L);
        float expRatio = Mathf.Clamp01((float)curExp / reqExp);

        long combatPower = profile != null ? Math.Max(0L, profile.TotalCombatPower) : 0L;
        if (mgr != null && combatPower <= 0L)
        {
            combatPower = mgr.CalculateActiveTeamCombatPower();
        }

        int totalStars = 0;
        if (progress != null && progress.StarsWon != null)
        {
            foreach (var kv in progress.StarsWon)
            {
                totalStars += Mathf.Max(0, kv.Value);
            }
        }

        string maxStage = progress != null && !string.IsNullOrWhiteSpace(progress.MaxStage)
            ? progress.MaxStage.Trim()
            : "1-1";
        int heroCount = mgr != null && mgr.Heroes != null && mgr.Heroes.Heroes != null ? mgr.Heroes.Heroes.Count : 0;
        int equipCount = mgr != null && mgr.Equipments != null ? mgr.Equipments.Count : 0;

        string uid = mgr != null && !string.IsNullOrWhiteSpace(mgr.CurrentUserId)
            ? mgr.CurrentUserId
            : (FirebaseAuthService.Instance != null && FirebaseAuthService.Instance.CurrentUser != null
                ? FirebaseAuthService.Instance.CurrentUser.UserId
                : "---");

        string serverName = PlayerSessionManager.Instance != null && !string.IsNullOrWhiteSpace(PlayerSessionManager.Instance.CurrentServerName)
            ? PlayerSessionManager.Instance.CurrentServerName
            : "Server 01";

        bool isGuest = AccountSessionService.Instance.IsGuestAccount();
        AccountSessionService.Instance.GetAccountProviderInfo(out _, out string providerLabel, out string email);

        string emailLine = !string.IsNullOrWhiteSpace(email)
            ? $"Email: {email}"
            : (isGuest
                ? "Tài khoản chưa gắn Email / Google"
                : "Đã xác minh phương thức đăng nhập");

        var vm = new AccountProfileView.ViewModel
        {
            InGameName = profile != null && !string.IsNullOrWhiteSpace(profile.InGameName) ? profile.InGameName : "Valkyrie",
            Level = level,
            ExpText = $"EXP: {curExp:N0} / {reqExp:N0}",
            ExpRatio = expRatio,
            UidText = uid,
            ServerName = serverName,
            AvatarSprite = ResolveCurrentPlayerAvatarSprite(mgr, profile),
            CombatPowerText = PlayerWalletDocument.FormatCurrency(combatPower),
            CampaignProgressText = totalStars > 0 ? $"Ải {maxStage} ({totalStars}★)" : $"Ải {maxStage}",
            HeroCountText = $"{heroCount} Tướng",
            EquipCountText = $"{equipCount} Món",
            GoldText = wallet != null ? wallet.FormattedGold : "0",
            GemsText = wallet != null ? wallet.FormattedGems : "0",
            EnergyText = wallet != null ? $"{wallet.Energy}/{wallet.MaxEnergy}" : "0/0",
            IsGuest = isGuest,
            AccountStatusLabel = providerLabel,
            AccountEmailLabel = emailLine,
        };

        view.Render(vm);
    }

    private Sprite ResolveCurrentPlayerAvatarSprite(PlayerDataManager mgr, PlayerProfileDocument profile)
    {
        if (profile != null && !string.IsNullOrWhiteSpace(profile.AvatarId) && SystemConfigManager.Instance != null)
        {
            string avatarId = profile.AvatarId.Trim();
            HeroStats stats = SystemConfigManager.Instance.GetHeroStats(avatarId);
            if (stats == null && !avatarId.StartsWith("hero_", StringComparison.OrdinalIgnoreCase))
            {
                stats = SystemConfigManager.Instance.GetHeroStats("hero_" + avatarId);
            }
            if (stats != null)
            {
                Sprite s = stats.AvatarImage != null ? stats.AvatarImage : stats.Avatar;
                if (s != null) return s;
            }
        }

        if (fallbackAvatarSprite != null) return fallbackAvatarSprite;

        if (mgr != null && mgr.Formation != null && SystemConfigManager.Instance != null)
        {
            var active = mgr.Formation.GetActiveTeam();
            if (active != null && active.Count > 0 && !string.IsNullOrWhiteSpace(active[0].HeroId))
            {
                HeroStats stats = SystemConfigManager.Instance.GetHeroStats(active[0].HeroId);
                if (stats != null)
                {
                    return stats.AvatarImage != null ? stats.AvatarImage : stats.Avatar;
                }
            }
        }

        return null;
    }

    private void HandleCloseClicked()
    {
        ClosePanel();
        OnCloseRequested?.Invoke();
    }

    private void HandleRenameClicked()
    {
        PlayerNameInputController.EnsureInstance().Open(
            newName =>
            {
                if (this == null || view == null) return;
                RefreshProfile();
                view.SetStatusMessage($"Đã đổi tên chỉ huy thành '{newName}'!");
            },
            customTitle: "ĐỔI TÊN CHỈ HUY",
            customSubtitle: "Nhập tên mới (2–16 ký tự)");
    }

    private void HandleCopyUidClicked()
    {
        var mgr = PlayerDataManager.Instance;
        string uid = mgr != null && !string.IsNullOrWhiteSpace(mgr.CurrentUserId)
            ? mgr.CurrentUserId
            : (FirebaseAuthService.Instance != null && FirebaseAuthService.Instance.CurrentUser != null
                ? FirebaseAuthService.Instance.CurrentUser.UserId
                : "");

        if (string.IsNullOrWhiteSpace(uid))
        {
            view?.SetStatusMessage("Chưa có UID hợp lệ để sao chép.", isWarning: true);
            return;
        }

        GUIUtility.systemCopyBuffer = uid;
        view?.SetStatusMessage($"Đã sao chép UID: {uid}");
    }

    private void HandleInspectLineupClicked()
    {
        ClosePanel();
        OnOpenFullInspectRequested?.Invoke();
    }

    private void HandleOpenLinkModalClicked()
    {
        if (!AccountSessionService.Instance.IsGuestAccount())
        {
            RefreshProfile();
            view?.SetStatusMessage("Tài khoản đã được liên kết rồi!");
            return;
        }

        view?.ShowLinkModal();
    }

    private void HandleSubmitLinkEmail(string email, string password, string confirmPassword)
    {
        if (isLinkingInProgress || view == null) return;

        isLinkingInProgress = true;
        view.SetLinkError("");
        view.SetLinkSubmitting(true);

        AccountSessionService.Instance.LinkGuestWithEmail(
            email,
            password,
            confirmPassword,
            onSuccess: () =>
            {
                isLinkingInProgress = false;
                if (this == null || view == null) return;
                view.SetLinkSubmitting(false);
                view.HideLinkModal();
                RefreshProfile();
                view.SetStatusMessage("Liên kết tài khoản Email thành công! Tiến trình game đã được bảo vệ.");
            },
            onFailure: err =>
            {
                isLinkingInProgress = false;
                if (this == null || view == null) return;
                view.SetLinkSubmitting(false);
                view.SetLinkError(err);
            });
    }

    private void HandleLinkGoogleClicked()
    {
        if (isLinkingInProgress || view == null) return;
        view.SetLinkError("");

#if UNITY_EDITOR
        Debug.LogWarning("[AccountProfileController] Liên kết Google Native SDK cần chạy trên thiết bị di động (Android / iOS).");
        view.SetLinkError("Liên kết Google chỉ hoạt động trên thiết bị di động (Android / iOS). Hãy dùng liên kết Email khi test trên Editor.");
#else
        isLinkingInProgress = true;
        view.SetLinkSubmitting(true);
        try
        {
            if (GoogleSignIn.Configuration == null)
            {
                GoogleSignIn.Configuration = new GoogleSignInConfiguration
                {
                    WebClientId = GoogleWebClientId,
                    RequestEmail = true,
                    RequestIdToken = true
                };
            }

            GoogleSignIn.DefaultInstance.SignIn().ContinueWithOnMainThread(task =>
            {
                if (this == null || view == null)
                {
                    isLinkingInProgress = false;
                    return;
                }

                if (task.IsCanceled)
                {
                    isLinkingInProgress = false;
                    view.SetLinkSubmitting(false);
                    view.SetLinkError("Liên kết Google đã bị hủy.");
                    return;
                }
                if (task.IsFaulted)
                {
                    isLinkingInProgress = false;
                    view.SetLinkSubmitting(false);
                    string err = task.Exception?.Flatten().InnerException?.Message ?? "Lỗi đăng nhập Google.";
                    view.SetLinkError(err);
                    return;
                }

                string idToken = task.Result != null ? task.Result.IdToken : "";
                AccountSessionService.Instance.LinkGuestWithGoogle(
                    idToken,
                    onSuccess: () =>
                    {
                        isLinkingInProgress = false;
                        if (this == null || view == null) return;
                        view.SetLinkSubmitting(false);
                        view.HideLinkModal();
                        RefreshProfile();
                        view.SetStatusMessage("Liên kết tài khoản Google thành công! Tiến trình game đã được bảo vệ.");
                    },
                    onFailure: linkErr =>
                    {
                        isLinkingInProgress = false;
                        if (this == null || view == null) return;
                        view.SetLinkSubmitting(false);
                        view.SetLinkError(linkErr);
                    });
            });
        }
        catch (Exception ex)
        {
            isLinkingInProgress = false;
            view.SetLinkSubmitting(false);
            view.SetLinkError($"Không thể mở Google Sign-In: {ex.Message}");
        }
#endif
    }

    private void HandleCancelLinkClicked()
    {
        if (isLinkingInProgress) return;
        view?.HideLinkModal();
    }

    private void HandleOpenLogoutConfirmClicked()
    {
        bool isGuest = AccountSessionService.Instance.IsGuestAccount();
        view?.ShowLogoutConfirmModal(isGuest);
    }

    private void HandleCancelLogoutClicked()
    {
        view?.HideLogoutConfirmModal();
    }

    private void HandleConfirmLogoutClicked()
    {
        view?.HideLogoutConfirmModal();
        AccountSessionService.Instance.SignOutToLoginScene();
    }
}
