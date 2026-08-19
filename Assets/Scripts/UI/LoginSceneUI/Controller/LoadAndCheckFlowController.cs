using System.Collections;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối toàn bộ luồng tải và kiểm tra khi khởi động game ở Login Scene.
/// <para>
/// Không trực tiếp thao tác UI — chỉ gọi method của <see cref="LoginSceneView"/>.
/// Không trực tiếp gọi Firebase — ủy thác cho <see cref="FirebaseService"/>.
/// </para>
/// Luồng: Chờ → Kiểm tra mạng → Kết nối CSDL → Kiểm tra bảo trì → Kiểm tra phiên bản → OK
/// </summary>
public class LoadAndCheckFlowController : MonoBehaviour
{
    [Header("── MVC References ──────────────────────")]
    [Tooltip("LoginSceneView component quản lý toàn bộ UI")]
    [SerializeField] private LoginSceneView view;

    [Tooltip("FirebaseService singleton (gán GameObject chứa FirebaseService)")]
    [SerializeField] private FirebaseService firebaseService;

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

        view.OnRetryClicked += OnRetryRequested;
        StartCoroutine(RunFlow());
    }

    private void OnDestroy()
    {
        if (view != null)
            view.OnRetryClicked -= OnRetryRequested;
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
        yield return new WaitForSeconds(delayBeforeCheck);

        // ── Bước 2: Kiểm tra đường truyền mạng ──────────────────────────────
        view.SetSubText("Đang kiểm tra đường truyền mạng...");

        if (Application.internetReachability == NetworkReachability.NotReachable)
        {
            Debug.LogWarning("[LoadAndCheckFlowController] Không có kết nối mạng.");
            view.ShowNoNetworkPanel(
                "Không có kết nối mạng.\nVui lòng kiểm tra Wi-Fi hoặc dữ liệu di động.");
            yield break;
        }

        // ── Bước 3: Kết nối Firebase và tải RemoteGameConfig ─────────────────
        view.SetSubText("Kết nối mạng thành công!");
        yield return null; // 1 frame để UI cập nhật

        view.SetSubText("Đang kết nối Cơ sở dữ liệu...");

        if (firebaseService == null)
        {
            Debug.LogWarning("[LoadAndCheckFlowController] firebaseService chưa được gán trong Inspector!");
            yield break;
        }

        bool             done         = false;
        RemoteGameConfig remoteConfig = null;
        string           fetchError   = null;

        firebaseService.FetchConfig(
            onSuccess: cfg   => { remoteConfig = cfg;   done = true; },
            onFailure: error => { fetchError   = error; done = true; }
        );

        yield return new WaitUntil(() => done);

        if (fetchError != null)
        {
            Debug.LogWarning($"[LoadAndCheckFlowController] Firebase error: {fetchError}");
            view.ShowFirebaseErrorPanel(
                "Không thể kết nối đến máy chủ.\nVui lòng thử lại sau.");
            yield break;
        }

        // ── Bước 4: Kiểm tra bảo trì ────────────────────────────────────────
        view.SetSubText("Đang kiểm tra thông tin game...");

        if (remoteConfig.Maintenance)
        {
            Debug.LogWarning("[LoadAndCheckFlowController] Server đang bảo trì.");
            view.ShowMaintenancePanel(remoteConfig.MaintenanceMessage);
            yield break;
        }

        // ── Bước 5: So sánh phiên bản local với MinSupportedVersion server ───
        //   GameInfo.Version                 = phiên bản bản game người chơi đang cài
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

        // ── Bước 6: Kiểm tra phiên đăng nhập tự động (Auto-Login) ───────────
        view.SetSubText("Đang tải thông tin tài khoản...");
        Debug.Log($"[LoadAndCheckFlowController] Kiểm tra OK. " +
                  $"Local={GameInfo.Version} / MinSupported={remoteConfig.MinSupportedVersion}");

        if (firebaseService != null && firebaseService.CurrentUser != null)
        {
            var user = firebaseService.CurrentUser;
            string username = !string.IsNullOrEmpty(user.DisplayName) ? user.DisplayName : user.Email;
            Debug.Log($"[LoadAndCheckFlowController] Khôi phục phiên đăng nhập thành công cho: {user.Email}");

            // Tắt Loading Panel, bật BGM và Animations khi lấy thông tin xong
            view.ShowCharacterAndLoginButton();
            view.ShowNoticeDialog("Thành Công", $"Đăng nhập thành công!\nXin chào {username}.");
            view.OpenEnterGame();
        }
        else
        {
            // Nếu chưa đăng nhập, tắt Loading Panel và hiện nút Đăng Nhập
            view.ShowCharacterAndLoginButton();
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
