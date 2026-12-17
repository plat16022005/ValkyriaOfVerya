using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối toàn bộ luồng tải và kiểm tra khi khởi động game ở Login Scene.
/// <para>
/// Không trực tiếp thao tác UI — chỉ gọi method của <see cref="LoginSceneView"/>.
/// Không trực tiếp gọi Firebase — ủy thác cho các Service (<see cref="FirebaseInitService"/>, <see cref="FirebaseAuthService"/>) và Repository (<see cref="GameConfigRepository"/>).
/// </para>
/// Luồng: Chờ → Kiểm tra mạng → Kết nối CSDL → Kiểm tra bảo trì → Kiểm tra phiên bản → OK
/// </summary>
public class LoadAndCheckFlowController : MonoBehaviour
{
    [Header("── MVC & Service References ──────────")]
    [Tooltip("LoginSceneView component quản lý toàn bộ UI")]
    [SerializeField] private LoginSceneView view;

    [Tooltip("FirebaseInitService singleton (tùy chọn gán trong Inspector)")]
    [SerializeField] private FirebaseInitService firebaseInitService;

    [Tooltip("FirebaseAuthService singleton (tùy chọn gán trong Inspector)")]
    [SerializeField] private FirebaseAuthService authService;

    [Header("── Settings ────────────────────────────")]
    [Tooltip("Số giây chờ trước khi bắt đầu kiểm tra (để màn loading hiển thị)")]
    [SerializeField] private float delayBeforeCheck = 2f;

    // ─────────────────────────────────────────────────────────────────────────
    private void Start()
    {
        if (view == null)
        {
            Debug.LogWarning("[LoadAndCheckFlowController] view chưa được gán trong Inspector!");
            return;
        }

        if (firebaseInitService == null) firebaseInitService = FirebaseInitService.Instance;
        if (authService == null) authService = FirebaseAuthService.Instance;

        view.OnRetryClicked += OnRetryRequested;
        view.OnServerSelected += HandleServerSelected;
        view.OnStartGameRequested += HandleStartGameRequested;
        view.OnEnterGamePanelOpened += HandleEnterGamePanelOpened;
        StartCoroutine(RunFlow());
    }
    private void OnDestroy()
    {
        if (view != null)
        {
            view.OnRetryClicked -= OnRetryRequested;
            view.OnServerSelected -= HandleServerSelected;
            view.OnStartGameRequested -= HandleStartGameRequested;
            view.OnEnterGamePanelOpened -= HandleEnterGamePanelOpened;
        }
    }

    private void HandleEnterGamePanelOpened()
    {
        if (view == null) return;
        if (view.CurrentSelectedServer == null)
        {
            LoginFlowService.Instance.GetServerList(
                servers =>
                {
                    if (view == null) return;
                    view.PopulateServerList(servers);
                    SyncRemoteServerForCurrentUser();
                },
                err => Debug.LogWarning($"[LoadAndCheckFlowController] Không thể tải danh sách server: {err}")
            );
        }
        else
        {
            SyncRemoteServerForCurrentUser();
        }
    }

    private void SyncRemoteServerForCurrentUser()
    {
        var currentAuth = authService != null ? authService : FirebaseAuthService.Instance;
        var currentUser = currentAuth != null ? currentAuth.CurrentUser : null;
        if (currentUser != null && !string.IsNullOrEmpty(currentUser.UserId))
        {
            LoginFlowService.Instance.GetUserProfile(
                currentUser.UserId,
                profile =>
                {
                    if (view != null && profile != null && !string.IsNullOrEmpty(profile.LastServerId))
                    {
                        ServerInfo synced = LoginFlowService.Instance.SyncServerFromRemote(profile.LastServerId, view.CachedServerList);
                        if (synced != null)
                        {
                            view.SetSelectedServer(synced);
                        }
                        else
                        {
                            view.SelectServerById(profile.LastServerId);
                        }
                    }
                },
                _ => { }
            );
        }
    }

    private void HandleServerSelected(ServerInfo server)
    {
        LoginFlowService.Instance.SelectServer(server);
    }

    private void HandleStartGameRequested(ServerInfo selectedServer)
    {
        LoginFlowService.Instance.VerifyServerAndEnterGame(
            selectedServer,
            onServerRefreshed: refreshed =>
            {
                if (view != null) view.SetSelectedServer(refreshed);
            },
            onBlockedByMaintenance: maintServer =>
            {
                if (view != null) view.ShowServerMaintenancePanel(maintServer);
            },
            onBlockedByGlobalMaintenance: maintMsg =>
            {
                if (view != null) view.ShowMaintenancePanel(maintMsg);
            });
    }

    // ── Retry (từ nút Retry của bất kỳ panel lỗi nào) ───────────────────────
    private void OnRetryRequested()
    {
        view.HideAllPanels();
        StartCoroutine(RunFlow());
    }

    // ── Main Flow ────────────────────────────────────────────────────────────
    private IEnumerator RunFlow()
    {
        // ── Bước 1: Chờ màn hình loading hiển thị ───────────────────────────
        float waitDuration = AccountSessionService.Instance.HasPendingForceExitNotice
            ? Mathf.Min(delayBeforeCheck, 0.35f)
            : delayBeforeCheck;
        yield return new WaitForSeconds(waitDuration);

        // ── Bước 2: Kiểm tra đường truyền mạng ──────────────────────────────
        view.SetSubText("Đang kiểm tra đường truyền mạng...");

        if (Application.internetReachability == NetworkReachability.NotReachable)
        {
            Debug.LogWarning("[LoadAndCheckFlowController] Không có kết nối mạng.");
            view.ShowNoNetworkPanel(
                "Không có kết nối mạng.\nVui lòng kiểm tra Wi-Fi hoặc dữ liệu di động.");
            yield break;
        }

        // ── Bước 3: Kiểm tra Firebase Dependencies & Kết nối Firestore ────────
        view.SetSubText("Kết nối mạng thành công!");
        yield return null; // 1 frame để UI cập nhật

        view.SetSubText("Đang kết nối Cơ sở dữ liệu...");

        bool   initDone  = false;
        string initError = null;

        var initService = firebaseInitService != null ? firebaseInitService : FirebaseInitService.Instance;
        initService.CheckAndFixDependencies(
            onSuccess: () => { initDone = true; },
            onFailure: err => { initError = err; initDone = true; }
        );

        yield return new WaitUntil(() => initDone);

        if (initError != null)
        {
            Debug.LogWarning($"[LoadAndCheckFlowController] Firebase Init Error: {initError}");
            view.ShowFirebaseErrorPanel(
                "Không thể kết nối đến máy chủ Firebase.\nVui lòng thử lại sau.");
            yield break;
        }

        // Khởi tạo FirebaseAuth trước khi các repository tạo named Firestore instance (vd: server-1)
        var resolvedAuthService = authService != null ? authService : FirebaseAuthService.Instance;
        if (resolvedAuthService != null)
        {
            var _ = resolvedAuthService.Auth;
        }

        // Tải RemoteGameConfig qua LoginFlowService
        bool             fetchDone    = false;
        RemoteGameConfig remoteConfig = null;
        string           fetchError   = null;

        LoginFlowService.Instance.GetRemoteConfig(
            onSuccess: cfg   => { remoteConfig = cfg;   fetchDone = true; },
            onFailure: error => { fetchError   = error; fetchDone = true; }
        );

        yield return new WaitUntil(() => fetchDone);

        if (fetchError != null)
        {
            Debug.LogWarning($"[LoadAndCheckFlowController] Firestore GameConfig Error: {fetchError}");
            view.ShowFirebaseErrorPanel(
                "Không thể kết nối đến máy chủ.\nVui lòng thử lại sau.");
            yield break;
        }

        // ── Bước 4: Kiểm tra bảo trì ────────────────────────────────────────
        view.SetSubText("Đang kiểm tra thông tin game...");

        if (remoteConfig.Maintenance)
        {
            Debug.LogWarning("[LoadAndCheckFlowController] Server đang bảo trì.");
            AccountSessionService.Instance.ClearPendingForceExitNotice();
            view.ShowMaintenancePanel(remoteConfig.MaintenanceMessage);
            yield break;
        }

        // ── Bước 5: So sánh phiên bản local với MinSupportedVersion server ───
        //   GameInfo.Version                 = phiên bản game người chơi đang cài
        //   remoteConfig.MinSupportedVersion = phiên bản tối thiểu server yêu cầu
        if (IsVersionLower(GameInfo.Version, remoteConfig.MinSupportedVersion))
        {
            Debug.LogWarning($"[LoadAndCheckFlowController] Phiên bản local ({GameInfo.Version}) " +
                             $"< MinSupported ({remoteConfig.MinSupportedVersion}).");
            view.ShowUpdateRequiredPanel(
                $"Game có phiên bản mới!\n\n" +
                $"Phiên bản của bạn: {GameInfo.Version}\n" +
                $"Phiên bản tối thiểu: {remoteConfig.MinSupportedVersion}\n\n" +
                $"Hãy cập nhật game để tiếp tục chơi.");
            yield break;
        }

        // Lưu remoteConfig vào instance cấu hình hệ thống chung
        SystemConfigManager.Instance.SetGameConfig(remoteConfig);

        // ── Bước 5b: Nạp cấu hình (Hero, Item, Skill) từ Disk Cache nếu khớp ConfigVersion ──
        if (SystemConfigManager.Instance.TryLoadAllConfigsFromDiskCache(remoteConfig.ConfigVersion))
        {
            view.SetSubText("Đã nạp dữ liệu trò chơi từ bộ nhớ đệm!");
        }
        else
        {
            // Tải cấu hình nhân vật (Hero Stats) từ Firestore vào SystemConfigManager
            view.SetSubText("Đang tải dữ liệu nhân vật...");
            bool heroFetchDone = false;
            string heroFetchError = null;

            SystemConfigManager.Instance.LoadHeroConfigsFromRemote(
                onSuccess: () => { heroFetchDone = true; },
                onFailure: err => { heroFetchError = err; heroFetchDone = true; }
            );

            yield return new WaitUntil(() => heroFetchDone);

            if (heroFetchError != null)
            {
                Debug.LogWarning($"[LoadAndCheckFlowController] Không thể tải dữ liệu nhân vật từ Firebase: {heroFetchError}. Đang sử dụng dữ liệu cục bộ.");
            }

            // Tải cấu hình vật phẩm (ItemConfigs) từ Firestore vào SystemConfigManager
            view.SetSubText("Đang tải dữ liệu vật phẩm...");
            bool itemFetchDone = false;
            string itemFetchError = null;

            SystemConfigManager.Instance.LoadItemConfigsFromRemote(
                onSuccess: () => { itemFetchDone = true; },
                onFailure: err => { itemFetchError = err; itemFetchDone = true; }
            );

            yield return new WaitUntil(() => itemFetchDone);

            if (itemFetchError != null)
            {
                Debug.LogWarning($"[LoadAndCheckFlowController] Không thể tải dữ liệu vật phẩm từ Firebase: {itemFetchError}. Đang sử dụng dữ liệu cục bộ.");
            }

            // Tải cấu hình kỹ năng nhân vật (HeroSkillConfigs) từ Firestore vào SystemConfigManager
            view.SetSubText("Đang tải dữ liệu kỹ năng...");
            bool skillFetchDone = false;
            string skillFetchError = null;

            SystemConfigManager.Instance.LoadHeroSkillConfigsFromRemote(
                onSuccess: () => { skillFetchDone = true; },
                onFailure: err => { skillFetchError = err; skillFetchDone = true; }
            );

            yield return new WaitUntil(() => skillFetchDone);

            if (skillFetchError != null)
            {
                Debug.LogWarning($"[LoadAndCheckFlowController] Không thể tải dữ liệu kỹ năng từ Firebase: {skillFetchError}. Đang sử dụng dữ liệu cục bộ.");
            }

            if (heroFetchError == null && itemFetchError == null && skillFetchError == null)
            {
                SystemConfigManager.Instance.SaveAllRemoteConfigsToDiskCache();
            }
        }

        // ── Bước 5c: Tải danh sách Máy chủ qua LoginFlowService ─
        view.SetSubText("Đang tải danh sách máy chủ...");
        bool serverFetchDone = false;
        System.Collections.Generic.List<ServerInfo> loadedServers = null;

        LoginFlowService.Instance.GetServerList(
            onSuccess: sList =>
            {
                loadedServers = sList;
                serverFetchDone = true;
            },
            onFailure: err =>
            {
                Debug.LogWarning($"[LoadAndCheckFlowController] Không thể tải danh sách Server: {err}");
                serverFetchDone = true;
            }
        );

        yield return new WaitUntil(() => serverFetchDone);

        if (loadedServers != null && loadedServers.Count > 0)
        {
            view.PopulateServerList(loadedServers);
        }

        // ── Bước 5d: Tải Banner Gacha hiện tại & Sprite ảnh từ Cloudflare R2 ──
        view.SetSubText("Đang tải tài nguyên...");
        bool bannerFetchDone = false;
        string bannerFetchError = null;

        GachaBannerService.Instance.EnsureActiveBannersLoaded(
            forceRefresh: false,
            onProgress: null,
            onComplete: () => { bannerFetchDone = true; },
            onFailure: err => { bannerFetchError = err; bannerFetchDone = true; }
        );

        yield return new WaitUntil(() => bannerFetchDone);

        if (bannerFetchError != null)
        {
            Debug.LogWarning($"[LoadAndCheckFlowController] Không thể tải Banner Gacha từ Firebase: {bannerFetchError}");
        }

        // ── Bước 6: Kiểm tra phiên đăng nhập tự động (Auto-Login) ───────────
        view.SetSubText("Đang tải thông tin tài khoản...");
        Debug.Log($"[LoadAndCheckFlowController] Kiểm tra OK. " +
                  $"Local={GameInfo.Version} / MinSupported={remoteConfig.MinSupportedVersion}");

        var currentAuth = authService != null ? authService : FirebaseAuthService.Instance;
        if (currentAuth != null && currentAuth.CurrentUser != null)
        {
            var user = currentAuth.CurrentUser;

            // Kiểm tra trạng thái khóa tài khoản qua LoginFlowService
            bool profileCheckDone = false;
            UserProfile userProfile = null;

            LoginFlowService.Instance.GetUserProfile(user.UserId,
                p => { userProfile = p; profileCheckDone = true; },
                _ => { profileCheckDone = true; }
            );

            yield return new WaitUntil(() => profileCheckDone);

            if (userProfile != null && (userProfile.IsBanned || (!string.IsNullOrEmpty(userProfile.Status) && userProfile.Status.Equals("banned", StringComparison.OrdinalIgnoreCase))))
            {
                currentAuth.SignOut();
                view.ShowCharacterAndLoginButton();
                view.ShowBannedDialog(userProfile);
                yield break;
            }

            if (userProfile == null)
            {
                Debug.LogWarning("[LoadAndCheckFlowController] Không thể tải UserProfile. Tiếp tục phiên với dữ liệu mặc định.");
            }

            // Tắt Loading Panel, bật BGM và Animations khi lấy thông tin xong
            view.ShowCharacterAndLoginButton();

            // Đồng bộ Server đã chơi gần nhất của tài khoản từ Firestore (nếu có)
            if (userProfile != null && !string.IsNullOrEmpty(userProfile.LastServerId))
            {
                ServerInfo synced = LoginFlowService.Instance.SyncServerFromRemote(userProfile.LastServerId, view.CachedServerList);
                if (synced != null)
                {
                    view.SetSelectedServer(synced);
                }
                else
                {
                    view.SelectServerById(userProfile.LastServerId);
                }
            }

            AccountSessionService.ForceExitNotice pendingNotice = AccountSessionService.Instance.ConsumePendingForceExitNotice();
            if (pendingNotice != null)
            {
                view.OpenEnterGame();
                if (pendingNotice.Reason == ForceExitReason.ServerMaintenance && pendingNotice.Server != null)
                {
                    view.ShowServerMaintenancePanel(pendingNotice.Server);
                }
                else
                {
                    view.ShowNoticeDialog(
                        string.IsNullOrWhiteSpace(pendingNotice.Title) ? "Thông Báo" : pendingNotice.Title,
                        pendingNotice.Message);
                }
            }
            else if (user.IsAnonymous)
            {
                // Anonymous (Guest) user: vào thẳng game, không hiện dialog
                Debug.Log($"[LoadAndCheckFlowController] Khôi phục phiên khách (Anonymous UID: {user.UserId})");
                view.OpenEnterGame();
            }
            else
            {
                string username = !string.IsNullOrEmpty(user.DisplayName)
                    ? user.DisplayName
                    : (!string.IsNullOrEmpty(user.Email) ? user.Email : "Người chơi");
                Debug.Log($"[LoadAndCheckFlowController] Khôi phục phiên đăng nhập thành công cho: {user.Email}");
                view.ShowNoticeDialog("Thành Công", $"Đăng nhập thành công!\nXin chào {username}.");
                view.OpenEnterGame();
            }
        }
        else
        {
            // Nếu chưa đăng nhập, tắt Loading Panel và hiện nút Đăng Nhập
            view.ShowCharacterAndLoginButton();

            AccountSessionService.ForceExitNotice pendingNotice = AccountSessionService.Instance.ConsumePendingForceExitNotice();
            if (pendingNotice != null)
            {
                view.ShowNoticeDialog(
                    string.IsNullOrWhiteSpace(pendingNotice.Title) ? "Thông Báo" : pendingNotice.Title,
                    pendingNotice.Message);
            }
        }
    }





    // ── Utility ──────────────────────────────────────────────────────────────
    /// <summary>Trả về true nếu phiên bản <paramref name="a"/> thấp hơn <paramref name="b"/>.</summary>
    private static bool IsVersionLower(string a, string b)
    {
        try
        {
            return new System.Version(a) < new System.Version(b);
        }
        catch
        {
            Debug.LogWarning($"[LoadAndCheckFlowController] Không thể so sánh phiên bản: '{a}' vs '{b}'");
            return false;
        }
    }
}
