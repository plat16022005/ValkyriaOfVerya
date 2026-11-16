using System;
using System.Collections.Generic;
using UnityEngine;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Repository] Thao tác trực tiếp với Cloud Firestore để lấy danh sách máy chủ từ "GameConfig/ServerList"
/// và trạng thái bảo trì thời gian thực từ document "ServerConfig/Config" trên từng Database máy chủ.
/// </summary>
public class ServerRepository : IServerRepository
{
    private const string COLLECTION_GAME_CONFIG = "GameConfig";
    private const string DOCUMENT_SERVER_LIST = "ServerList";
    private const string COLLECTION_SERVER_CONFIG = "ServerConfig";
    private const string DOCUMENT_CONFIG = "Config";

    public static ServerRepository Instance { get; } = new ServerRepository();

    /// <summary>
    /// Đọc document GameConfig/ServerList từ Firestore, phân giải các map field {server-x} thành danh sách ServerInfo,
    /// đồng thời tự động đồng bộ cấu hình bảo trì từ ServerConfig/Config của từng Database.
    /// </summary>
    public void GetServerList(Action<List<ServerInfo>> onSuccess, Action<string> onFailure)
    {
        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_GAME_CONFIG)
            .Document(DOCUMENT_SERVER_LIST)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    string error = task.Exception?.Flatten().InnerException?.Message
                                   ?? "Không thể tải danh sách server từ Firestore.";
                    Debug.LogError($"[ServerRepository] GetServerList Error: {error}");
                    onFailure?.Invoke(error);
                    return;
                }

                DocumentSnapshot snap = task.Result;
                if (!snap.Exists)
                {
                    string error = "Document GameConfig/ServerList không tồn tại trên Firestore.";
                    Debug.LogError($"[ServerRepository] {error}");
                    onFailure?.Invoke(error);
                    return;
                }

                List<ServerInfo> servers = new List<ServerInfo>();
                var dict = snap.ToDictionary();
                if (dict != null)
                {
                    foreach (var kvp in dict)
                    {
                        string serverId = kvp.Key;
                        if (kvp.Value is Dictionary<string, object> serverData)
                        {
                            string dbLocation = serverData.TryGetValue("DatabaseLocation", out object dbLocObj) && dbLocObj != null
                                ? dbLocObj.ToString()
                                : (serverData.TryGetValue("Location", out object locObj) && locObj != null
                                    ? locObj.ToString()
                                    : (serverData.TryGetValue("Region", out object regObj) && regObj != null ? regObj.ToString() : "asia-southeast1"));

                            ServerInfo info = new ServerInfo
                            {
                                ServerId               = serverId,
                                Name                   = serverData.TryGetValue("Name", out object nameObj) && nameObj != null ? nameObj.ToString() : serverId,
                                DatabaseLocation       = dbLocation,
                                Region                 = dbLocation,
                                Status                 = serverData.TryGetValue("Status", out object statusObj) && statusObj != null ? statusObj.ToString() : "Normal",
                                IsNew                  = serverData.TryGetValue("IsNew", out object isNewObj) && isNewObj is bool b && b,
                                CreateAt               = serverData.TryGetValue("CreateAt", out object caObj) && caObj != null ? caObj.ToString() : (serverData.TryGetValue("CreatedAt", out object catObj) && catObj != null ? catObj.ToString() : ""),
                                MaintenanceMessage     = serverData.TryGetValue("MaintenanceMessage", out object mmObj) && mmObj != null ? mmObj.ToString() : "",
                                MaintenanceReason      = serverData.TryGetValue("MaintenanceReason", out object mrObj) && mrObj != null ? mrObj.ToString() : "",
                                MaintenanceStartTime   = serverData.TryGetValue("MaintenanceStartTime", out object msObj) && msObj != null ? msObj.ToString() : "",
                                MaintenanceEndTime     = serverData.TryGetValue("MaintenanceEndTime", out object meObj) && meObj != null ? meObj.ToString() : "",
                                LastStatusChange       = serverData.TryGetValue("LastStatusChange", out object lscObj) && lscObj != null ? lscObj.ToString() : ""
                            };
                            servers.Add(info);
                        }
                    }
                }

                // Sắp xếp theo ServerId
                servers.Sort((a, b) => string.Compare(a.ServerId, b.ServerId, StringComparison.OrdinalIgnoreCase));
                Debug.Log($"[ServerRepository] Tải thành công {servers.Count} server từ GameConfig/ServerList. Đang đồng bộ trạng thái bảo trì chi tiết...");

                // Tự động đồng bộ trạng thái bảo trì từ ServerConfig/Config của từng server
                SyncAllServersMaintenanceStatus(servers, () =>
                {
                    onSuccess?.Invoke(servers);
                });
            });
    }

    /// <summary>
    /// Lấy cấu hình runtime chi tiết của một máy chủ từ ServerConfig/Config trên Database tương ứng.
    /// </summary>
    public void GetServerConfig(string serverId, Action<ServerConfigData> onSuccess, Action<string> onFailure)
    {
        if (string.IsNullOrEmpty(serverId))
        {
            onFailure?.Invoke("ServerId rỗng hoặc không hợp lệ.");
            return;
        }

        FirebaseFirestore targetDb;
        if (serverId.Equals("(default)", StringComparison.OrdinalIgnoreCase))
        {
            targetDb = FirebaseFirestore.DefaultInstance;
        }
        else
        {
            try
            {
                targetDb = FirebaseFirestore.GetInstance(serverId);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ServerRepository] Không thể kết nối Database '{serverId}', fallback DefaultInstance: {ex.Message}");
                targetDb = FirebaseFirestore.DefaultInstance;
            }
        }

        if (targetDb == null)
        {
            onFailure?.Invoke("Không thể khởi tạo đối tượng Firestore.");
            return;
        }

        targetDb.Collection(COLLECTION_SERVER_CONFIG)
            .Document(DOCUMENT_CONFIG)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    string err = task.Exception?.Flatten().InnerException?.Message ?? "Lỗi truy vấn ServerConfig/Config";
                    Debug.LogWarning($"[ServerRepository] Lỗi tải ServerConfig cho '{serverId}': {err}");

                    // Fallback thử tìm ở DefaultInstance nếu targetDb không phải default
                    if (targetDb != FirebaseFirestore.DefaultInstance)
                    {
                        TryGetConfigFromDefault(serverId, onSuccess, onFailure);
                        return;
                    }

                    onFailure?.Invoke(err);
                    return;
                }

                DocumentSnapshot snap = task.Result;
                if (!snap.Exists)
                {
                    // Fallback thử tìm ở DefaultInstance
                    if (targetDb != FirebaseFirestore.DefaultInstance)
                    {
                        TryGetConfigFromDefault(serverId, onSuccess, onFailure);
                        return;
                    }

                    onFailure?.Invoke($"Document {COLLECTION_SERVER_CONFIG}/{DOCUMENT_CONFIG} không tồn tại trên '{serverId}'.");
                    return;
                }

                ServerConfigData config = ParseServerConfigSnapshot(snap);
                Debug.Log($"[ServerRepository] Tải cấu hình máy chủ '{serverId}' thành công: Maintenance={config.Maintenance}");
                onSuccess?.Invoke(config);
            });
    }

    private void TryGetConfigFromDefault(string serverId, Action<ServerConfigData> onSuccess, Action<string> onFailure)
    {
        FirebaseFirestore.DefaultInstance
            .Collection(COLLECTION_SERVER_CONFIG)
            .Document(DOCUMENT_CONFIG)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (!task.IsFaulted && !task.IsCanceled && task.Result != null && task.Result.Exists)
                {
                    onSuccess?.Invoke(ParseServerConfigSnapshot(task.Result));
                }
                else
                {
                    onFailure?.Invoke($"Không tìm thấy {COLLECTION_SERVER_CONFIG}/{DOCUMENT_CONFIG} cho server '{serverId}'.");
                }
            });
    }

    private ServerConfigData ParseServerConfigSnapshot(DocumentSnapshot snap)
    {
        ServerConfigData config = new ServerConfigData();

        if (snap.TryGetValue("Maintenance", out object maintObj) && maintObj != null)
        {
            if (maintObj is bool b) config.Maintenance = b;
            else if (bool.TryParse(maintObj.ToString(), out bool pb)) config.Maintenance = pb;
        }

        if (snap.TryGetValue("MaintenanceMessage", out string msg) && !string.IsNullOrEmpty(msg))
            config.MaintenanceMessage = msg;

        if (snap.TryGetValue("Reason", out string r) && !string.IsNullOrEmpty(r))
            config.Reason = r;
        else if (snap.TryGetValue("MaintenanceReason", out string mr) && !string.IsNullOrEmpty(mr))
            config.Reason = mr;

        if (snap.TryGetValue("StartTime", out string st) && !string.IsNullOrEmpty(st))
            config.StartTime = st;
        else if (snap.TryGetValue("MaintenanceStartTime", out string mst) && !string.IsNullOrEmpty(mst))
            config.StartTime = mst;

        if (snap.TryGetValue("EndTime", out string et) && !string.IsNullOrEmpty(et))
            config.EndTime = et;
        else if (snap.TryGetValue("MaintenanceEndTime", out string met) && !string.IsNullOrEmpty(met))
            config.EndTime = met;

        if (snap.TryGetValue("AllowTesterWhitelist", out object atwObj) && atwObj != null)
        {
            if (atwObj is bool bAtw) config.AllowTesterWhitelist = bAtw;
            else if (bool.TryParse(atwObj.ToString(), out bool pAtw)) config.AllowTesterWhitelist = pAtw;
        }

        if (snap.TryGetValue("LastUpdated", out string lu) && !string.IsNullOrEmpty(lu))
            config.LastUpdated = lu;

        if (snap.TryGetValue("UpdatedBy", out string ub) && !string.IsNullOrEmpty(ub))
            config.UpdatedBy = ub;

        return config;
    }

    /// <summary>
    /// Đồng bộ trạng thái bảo trì thời gian thực cho một đối tượng ServerInfo từ ServerConfig/Config.
    /// </summary>
    public void SyncServerMaintenanceStatus(ServerInfo server, Action<ServerInfo> onCompleted)
    {
        if (server == null)
        {
            onCompleted?.Invoke(null);
            return;
        }

        GetServerConfig(server.ServerId,
            config =>
            {
                server.Maintenance = config.Maintenance;
                if (config.Maintenance)
                {
                    server.Status = "Maintenance";
                }
                else if (server.Status.Equals("Maintenance", StringComparison.OrdinalIgnoreCase) ||
                         server.Status.Equals("BaoTri", StringComparison.OrdinalIgnoreCase))
                {
                    server.Status = "Normal";
                }

                if (!string.IsNullOrEmpty(config.MaintenanceMessage)) server.MaintenanceMessage = config.MaintenanceMessage;
                if (!string.IsNullOrEmpty(config.Reason))             server.MaintenanceReason  = config.Reason;
                if (!string.IsNullOrEmpty(config.StartTime))          server.MaintenanceStartTime = config.StartTime;
                if (!string.IsNullOrEmpty(config.EndTime))            server.MaintenanceEndTime   = config.EndTime;
                server.AllowTesterWhitelist = config.AllowTesterWhitelist;

                onCompleted?.Invoke(server);
            },
            err =>
            {
                // Nếu không lấy được ServerConfig riêng, giữ nguyên trạng thái hiện tại
                onCompleted?.Invoke(server);
            });
    }

    /// <summary>
    /// Đồng bộ trạng thái bảo trì cho toàn bộ danh sách máy chủ.
    /// </summary>
    public void SyncAllServersMaintenanceStatus(List<ServerInfo> servers, Action onCompleted)
    {
        if (servers == null || servers.Count == 0)
        {
            onCompleted?.Invoke();
            return;
        }

        int remaining = servers.Count;
        foreach (var server in servers)
        {
            SyncServerMaintenanceStatus(server, _ =>
            {
                remaining--;
                if (remaining <= 0)
                {
                    onCompleted?.Invoke();
                }
            });
        }
    }
}
