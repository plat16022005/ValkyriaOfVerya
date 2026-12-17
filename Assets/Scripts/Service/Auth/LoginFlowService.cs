using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [Service] Quản lý toàn bộ nghiệp vụ luồng Đăng nhập, Kiểm tra cấu hình hệ thống, Danh sách máy chủ,
/// Xác thực bảo trì / Whitelist và Điều khoản dịch vụ tại Login Scene theo chuẩn kiến trúc 5 lớp (MVC + Service + Repository).
/// <para>
/// Đóng vai trò tầng Service trung gian để các Controller (<see cref="AuthController"/>, <see cref="LoadAndCheckFlowController"/>)
/// không phải gọi trực tiếp các Repository (<see cref="GameConfigRepository"/>, <see cref="ServerRepository"/>, <see cref="UserRepository"/>, <see cref="TermsRepository"/>).
/// </para>
/// </summary>
public class LoginFlowService
{
    private static LoginFlowService instance;
    public static LoginFlowService Instance => instance ??= new LoginFlowService();

    private bool isVerifyingServerBeforeStart;

    // ── Truy xuất Cấu hình, Máy chủ, Hồ sơ & Điều khoản qua Repository ────────

    public void GetRemoteConfig(Action<RemoteGameConfig> onSuccess, Action<string> onFailure)
    {
        GameConfigRepository.Instance.GetRemoteConfig(onSuccess, onFailure);
    }

    public void GetServerList(Action<List<ServerInfo>> onSuccess, Action<string> onFailure)
    {
        ServerRepository.Instance.GetServerList(onSuccess, onFailure);
    }

    public void GetUserProfile(string uid, Action<UserProfile> onSuccess, Action<string> onFailure)
    {
        UserRepository.Instance.GetUserProfile(uid, onSuccess, onFailure);
    }

    public void GetTermsList(Action<List<GameTermItem>> onSuccess, Action<string> onFailure)
    {
        TermsRepository.Instance.GetTermsList(onSuccess, onFailure);
    }

    public void GetPolicyList(Action<List<GameTermItem>> onSuccess, Action<string> onFailure)
    {
        TermsRepository.Instance.GetPolicyList(onSuccess, onFailure);
    }

    // ── Quản lý Phiên Máy chủ (Server Session) ───────────────────────────────

    public void SelectServer(ServerInfo server)
    {
        if (server == null || PlayerSessionManager.Instance == null) return;
        PlayerSessionManager.Instance.SetSelectedServer(server);
    }

    public ServerInfo SyncServerFromRemote(string serverId, List<ServerInfo> serverList)
    {
        if (PlayerSessionManager.Instance == null) return null;
        PlayerSessionManager.Instance.SyncServerFromRemote(serverId, serverList);
        return PlayerSessionManager.Instance.CurrentServer;
    }

    // ── Kiểm tra Bảo trì / Whitelist Thời gian thực & Vào Game ──────────────

    public void VerifyServerAndEnterGame(
        ServerInfo selectedServer,
        Action<ServerInfo> onServerRefreshed,
        Action<ServerInfo> onBlockedByMaintenance,
        Action<string> onBlockedByGlobalMaintenance = null)
    {
        if (isVerifyingServerBeforeStart) return;

        isVerifyingServerBeforeStart = true;
        GameConfigRepository.Instance.GetRemoteConfig(
            remoteConfig =>
            {
                if (remoteConfig != null && remoteConfig.Maintenance)
                {
                    isVerifyingServerBeforeStart = false;
                    string maintMsg = string.IsNullOrWhiteSpace(remoteConfig.MaintenanceMessage)
                        ? "Hệ thống hiện tại đang bảo trì. Vui lòng quay lại game sau."
                        : remoteConfig.MaintenanceMessage;
                    Debug.LogWarning("[LoginFlowService] Hệ thống đang bảo trì toàn cục. Chặn vào game.");
                    onBlockedByGlobalMaintenance?.Invoke(maintMsg);
                    return;
                }

                ContinueVerifyShardAndEnterGame(selectedServer, onServerRefreshed, onBlockedByMaintenance);
            },
            err =>
            {
                Debug.LogWarning($"[LoginFlowService] Không thể kiểm tra bảo trì toàn cục ({err}), tiếp tục kiểm tra máy chủ.");
                ContinueVerifyShardAndEnterGame(selectedServer, onServerRefreshed, onBlockedByMaintenance);
            });
    }

    private void ContinueVerifyShardAndEnterGame(
        ServerInfo selectedServer,
        Action<ServerInfo> onServerRefreshed,
        Action<ServerInfo> onBlockedByMaintenance)
    {
        if (selectedServer == null)
        {
            isVerifyingServerBeforeStart = false;
            string sId = PlayerSessionManager.Instance != null ? PlayerSessionManager.Instance.CurrentServerId : "server-1";
            string sName = PlayerSessionManager.Instance != null ? PlayerSessionManager.Instance.CurrentServerName : "Server 01";
            Debug.Log($"[LoginFlowService] Bắt đầu vào game với Server: {sId} ({sName})");
            TransitionToGameScene();
            return;
        }

        Debug.Log($"[LoginFlowService] Đang kiểm tra trạng thái thời gian thực máy chủ '{selectedServer.ServerId}' trước khi vào game...");

        ServerRepository.Instance.SyncServerMaintenanceStatus(selectedServer, refreshedServer =>
        {
            isVerifyingServerBeforeStart = false;

            if (refreshedServer == null)
            {
                refreshedServer = selectedServer;
            }
            else
            {
                onServerRefreshed?.Invoke(refreshedServer);
            }

            if (refreshedServer.IsMaintenance)
            {
                string currentUid = FirebaseAuthService.Instance != null && FirebaseAuthService.Instance.CurrentUser != null
                    ? FirebaseAuthService.Instance.CurrentUser.UserId
                    : "";

                if (refreshedServer.AllowTesterWhitelist && !string.IsNullOrEmpty(currentUid))
                {
                    isVerifyingServerBeforeStart = true;
                    UserRepository.Instance.GetUserProfile(
                        currentUid,
                        freshProfile =>
                        {
                            isVerifyingServerBeforeStart = false;
                            bool isWhitelistUser = freshProfile != null && !freshProfile.IsBanned && (
                                string.Equals(freshProfile.Role, "admin", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(freshProfile.Role, "tester", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(freshProfile.Role, "whitelist", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(freshProfile.Role, "developer", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(freshProfile.Role, "manager", StringComparison.OrdinalIgnoreCase)
                            );

                            if (isWhitelistUser)
                            {
                                Debug.Log($"[LoginFlowService] Máy chủ '{refreshedServer.Name}' đang bảo trì, xác thực Firestore cho phép [{freshProfile.Username ?? freshProfile.UserId}] (Role: {freshProfile.Role}) truy cập.");
                                SelectServer(refreshedServer);
                                TransitionToGameScene();
                                return;
                            }

                            Debug.LogWarning($"[LoginFlowService] Máy chủ '{refreshedServer.Name}' đang bảo trì. Chặn vào game.");
                            onBlockedByMaintenance?.Invoke(refreshedServer);
                        },
                        err =>
                        {
                            isVerifyingServerBeforeStart = false;
                            Debug.LogWarning($"[LoginFlowService] Không thể xác thực Whitelist từ Firestore ({err}). Chặn vào game.");
                            onBlockedByMaintenance?.Invoke(refreshedServer);
                        });
                    return;
                }

                Debug.LogWarning($"[LoginFlowService] Máy chủ '{refreshedServer.Name}' đang bảo trì. Chặn vào game.");
                onBlockedByMaintenance?.Invoke(refreshedServer);
                return;
            }

            SelectServer(refreshedServer);
            string activeId = PlayerSessionManager.Instance != null ? PlayerSessionManager.Instance.CurrentServerId : refreshedServer.ServerId;
            string activeName = PlayerSessionManager.Instance != null ? PlayerSessionManager.Instance.CurrentServerName : refreshedServer.Name;
            Debug.Log($"[LoginFlowService] Bắt đầu vào game thành công với Server: {activeId} ({activeName})");

            TransitionToGameScene();
        });
    }

    public void TransitionToGameScene()
    {
        if (Application.CanStreamedLevelBeLoaded("LoadingScene"))
        {
            SceneManager.LoadScene("LoadingScene");
        }
        else
        {
            Debug.LogWarning("[LoginFlowService] LoadingScene chưa được thêm vào Build Settings, chuyển trực tiếp sang LobbyScene.");
            SceneManager.LoadScene("LobbyScene");
        }
    }
}
