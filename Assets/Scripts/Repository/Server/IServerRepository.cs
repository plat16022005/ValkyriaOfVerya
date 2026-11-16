using System;
using System.Collections.Generic;

/// <summary>
/// [Repository Interface] Định nghĩa các phương thức lấy danh sách Server từ Firestore.
/// </summary>
public interface IServerRepository
{
    /// <summary>
    /// Lấy toàn bộ danh sách server từ document GameConfig/ServerList trên Firestore.
    /// </summary>
    void GetServerList(Action<List<ServerInfo>> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Lấy cấu hình runtime chi tiết của một máy chủ từ ServerConfig/Config trên Database tương ứng.
    /// </summary>
    void GetServerConfig(string serverId, Action<ServerConfigData> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Cập nhật thông tin bảo trì mới nhất cho ServerInfo từ ServerConfig/Config.
    /// </summary>
    void SyncServerMaintenanceStatus(ServerInfo server, Action<ServerInfo> onCompleted);

    /// <summary>
    /// Đồng bộ trạng thái bảo trì cho toàn bộ danh sách máy chủ.
    /// </summary>
    void SyncAllServersMaintenanceStatus(List<ServerInfo> servers, Action onCompleted);
}
