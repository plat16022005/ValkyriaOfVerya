using System;
using UnityEngine;

/// <summary>
/// [Service] Điều phối luồng tải dữ liệu người chơi theo mô hình kiến trúc MVC / Clean Architecture.
/// Class C# thuần túy (Pure C# Service) - KHÔNG kế thừa MonoBehaviour, KHÔNG tạo GameObject DontDestroyOnLoad.
/// 
/// Trách nhiệm:
/// 1. Xử lý logic nghiệp vụ phân đoạn tiến trình (0% -> 100%).
/// 2. Ủy thác việc gọi Firebase hoàn toàn cho PlayerUserDataRepository.
/// 3. Nạp dữ liệu hoàn chỉnh vào State Manager (PlayerDataManager).
/// 4. Sau khi tải xong, giải phóng hoàn toàn và không để lại rác bộ nhớ trong các Scene sau.
/// </summary>
public class PlayerLoadingFlowService
{
    // ── Singleton Instance (Pure C#) ─────────────────────────────────────────
    public static PlayerLoadingFlowService Instance { get; } = new PlayerLoadingFlowService();

    /// <summary>
    /// Bắt đầu luồng tải dữ liệu người chơi bảo mật thông qua chuỗi callback bất đồng bộ.
    /// </summary>
    /// <param name="onProgress">Callback tiến độ (float 0.0 -> 1.0, string trạng thái)</param>
    /// <param name="onSuccess">Callback khi toàn bộ dữ liệu đã được nạp xong</param>
    /// <param name="onFailure">Callback khi gặp lỗi</param>
    public void StartLoadingFlow(Action<float, string> onProgress, Action onSuccess, Action<string> onFailure)
    {
        // ── Bước 1: Kiểm tra phiên đăng nhập ─────────────────────────────────
        onProgress?.Invoke(0.1f, "Đang kiểm tra kết nối...");

        var authService = FirebaseAuthService.Instance;
        if (authService == null || authService.CurrentUser == null || string.IsNullOrEmpty(authService.CurrentUser.UserId))
        {
            string err = "Phiên đăng nhập đã hết hạn hoặc không hợp lệ. Vui lòng đăng nhập lại.";
            Debug.LogError($"[PlayerLoadingFlowService] {err}");
            onFailure?.Invoke(err);
            return;
        }

        string userId = authService.CurrentUser.UserId;
        string serverId = PlayerSessionManager.Instance != null
            ? PlayerSessionManager.Instance.CurrentServerId
            : "server-1";
        string serverName = PlayerSessionManager.Instance != null
            ? PlayerSessionManager.Instance.CurrentServerName
            : "Server 01";

        Debug.Log($"[PlayerLoadingFlowService] Bắt đầu luồng tải dữ liệu server '{serverId}' ({serverName}) cho UID: {userId}");

        // ── Bước 2: Repository gọi Cloud Function, nhận về trọn bộ 6 Document ─
        onProgress?.Invoke(0.3f, "Đang tải dữ liệu...");

        PlayerUserDataRepository.Instance.RequestInitialUserData(
            serverId,
            onSuccess: userBundle =>
            {
                if (userBundle == null || userBundle.Profile == null)
                {
                    string missingErr = "Chưa tìm thấy dữ liệu nhân vật trên máy chủ này.";
                    Debug.LogError($"[PlayerLoadingFlowService] {missingErr}");
                    onFailure?.Invoke(missingErr);
                    return;
                }

                // ── Bước 3: Nạp vào State Manager (RAM) ──
                onProgress?.Invoke(0.70f, "Đang xử lý dữ liệu...");
                if (userBundle.GachaState != null)
                {
                    string activeServerId = PlayerSessionManager.Instance != null
                        ? PlayerSessionManager.Instance.CurrentServerId
                        : null;
                    GachaBannerService.Instance.ApplyInitialGachaState(userBundle.GachaState, null, activeServerId);
                }
                PlayerDataManager.Instance.ApplyBundle(userBundle);

                if (Application.isPlaying)
                {
                    AccountSessionService.Instance.AdoptDeviceSessionId(userBundle.ActiveSessionId);
                    string effectiveSessionId = AccountSessionService.Instance.EnsureDeviceSessionId();
                    string effectiveRole = !string.IsNullOrWhiteSpace(userBundle.UserRole)
                        ? userBundle.UserRole
                        : (UserRepository.Instance != null && UserRepository.Instance.CurrentProfile != null
                            ? UserRepository.Instance.CurrentProfile.Role
                            : "player");
                    RuntimeSessionGuard.Instance.StartWatching(
                        userId,
                        serverId,
                        effectiveSessionId,
                        effectiveRole,
                        isBanned: false);
                }

                // ── Bước 4: Đảm bảo Banner Gacha hiện tại & Sprite R2 đã nạp vào SystemConfigManager ──
                GachaBannerService.Instance.EnsureActiveBannersLoaded(
                    forceRefresh: false,
                    onProgress: (bannerProg, _) =>
                    {
                        onProgress?.Invoke(0.70f + Mathf.Clamp01(bannerProg) * 0.25f, "Đang tải tài nguyên...");
                    },
                    onComplete: () =>
                    {
                        // ── Bước 5: Hoàn tất ──
                        onProgress?.Invoke(1.0f, "Đang tải tài nguyên...");
                        Debug.Log($"[PlayerLoadingFlowService] Tải dữ liệu hoàn tất: {userBundle.Profile.InGameName} (Lv.{userBundle.Profile.Level})");
                        onSuccess?.Invoke();
                    },
                    onFailure: bannerErr =>
                    {
                        // Không chặn người chơi vào game nếu lỗi tải banner/ảnh R2
                        Debug.LogWarning($"[PlayerLoadingFlowService] Bỏ qua lỗi tải Banner Gacha: {bannerErr}");
                        onProgress?.Invoke(1.0f, "Đang tải tài nguyên...");
                        onSuccess?.Invoke();
                    }
                );
            },
            onFailure: err =>
            {
                Debug.LogError($"[PlayerLoadingFlowService] Lỗi tải dữ liệu: {err}");
                onFailure?.Invoke(err);
            }
        );
    }
}
