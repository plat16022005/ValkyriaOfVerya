using System;
using System.Collections.Generic;
using Firebase.Firestore;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [Service / Runtime Guard] Giám sát thời gian thực khi người chơi đang trong game:
/// 1. Bảo trì toàn hệ thống (<c>GameInfo/Information</c> trên Master DB).
/// 2. Bảo trì cụm máy chủ hiện tại (<c>ServerConfig/Config</c> trên Shard DB, có xét Whitelist).
/// 3. Phiên đăng nhập duy nhất (<c>Users/{uid}.ActiveSessionId</c> và trạng thái khóa tài khoản).
/// Khi vi phạm điều kiện, tự động dọn phiên và đưa người chơi về <c>SampleScene</c> kèm thông báo rõ ràng.
/// </summary>
public class RuntimeSessionGuard : MonoBehaviour
{
    private const string DEFAULT_GLOBAL_MAINTENANCE_MSG = "Hệ thống hiện tại đang bảo trì. Vui lòng quay lại game sau.";
    private const string DEFAULT_SERVER_MAINTENANCE_MSG = "Máy chủ đang tiến hành bảo trì nâng cấp. Vui lòng quay lại sau.";

    private static RuntimeSessionGuard instance;

    public static bool HasInstance => instance != null;

    public static RuntimeSessionGuard Instance
    {
        get
        {
            if (instance == null && Application.isPlaying)
            {
                instance = FindAnyObjectByType<RuntimeSessionGuard>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[RuntimeSessionGuard]");
                    instance = go.AddComponent<RuntimeSessionGuard>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    private readonly object queueLock = new object();
    private readonly Queue<Action> mainThreadQueue = new Queue<Action>();

    private ListenerRegistration globalMaintenanceListener;
    private ListenerRegistration serverMaintenanceListener;
    private ListenerRegistration userSessionListener;

    private PlayerSessionManager subscribedSessionManager;

    private bool isWatching;
    private bool isForcingExit;
    private string activeUid = string.Empty;
    private string activeServerId = string.Empty;
    private string activeSessionId = string.Empty;
    private string cachedUserRole = "player";
    private bool cachedIsBanned;

    private bool hasServerSnapshot;
    private bool latestServerMaintenance;
    private bool latestAllowTesterWhitelist;
    private ServerInfo latestServerInfo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapOnLoad()
    {
        if (Application.isPlaying)
        {
            _ = Instance;
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TrySubscribeServerChanged();
    }

    private void OnDestroy()
    {
        StopWatching();
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        if (subscribedSessionManager != null)
        {
            subscribedSessionManager.OnServerChanged -= HandleServerChanged;
            subscribedSessionManager = null;
        }

        if (instance == this)
        {
            instance = null;
        }
    }

    private void Update()
    {
        while (true)
        {
            Action next = null;
            lock (queueLock)
            {
                if (mainThreadQueue.Count == 0) break;
                next = mainThreadQueue.Dequeue();
            }

            try
            {
                next?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[RuntimeSessionGuard] Lỗi xử lý sự kiện snapshot: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Bắt đầu giám sát bảo trì và phiên thiết bị cho người chơi đang vào game.
    /// </summary>
    public void StartWatching(string uid, string serverId, string sessionId, string userRole = null, bool isBanned = false)
    {
        if (!Application.isPlaying) return;
        if (string.IsNullOrWhiteSpace(uid) || string.IsNullOrWhiteSpace(sessionId))
        {
            Debug.LogWarning("[RuntimeSessionGuard] Thiếu UID hoặc SessionId, bỏ qua StartWatching.");
            return;
        }

        StopWatching();
        TrySubscribeServerChanged();

        activeUid = uid.Trim();
        activeServerId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim();
        activeSessionId = sessionId.Trim();
        cachedUserRole = string.IsNullOrWhiteSpace(userRole) ? "player" : userRole.Trim().ToLowerInvariant();
        cachedIsBanned = isBanned;
        isForcingExit = false;
        isWatching = true;

        AttachGlobalMaintenanceListener();
        AttachServerMaintenanceListener(activeServerId);
        AttachUserSessionListener(activeUid);

        Debug.Log($"[RuntimeSessionGuard] Bắt đầu giám sát realtime (UID={activeUid}, Server={activeServerId}, Session={activeSessionId}).");
    }

    /// <summary>
    /// Dừng toàn bộ listener và dọn hàng đợi khi đăng xuất hoặc quay về SampleScene.
    /// </summary>
    public void StopWatching()
    {
        isWatching = false;
        StopListener(ref globalMaintenanceListener);
        StopListener(ref serverMaintenanceListener);
        StopListener(ref userSessionListener);

        lock (queueLock)
        {
            mainThreadQueue.Clear();
        }

        activeUid = string.Empty;
        activeServerId = string.Empty;
        activeSessionId = string.Empty;
        cachedUserRole = "player";
        cachedIsBanned = false;
        hasServerSnapshot = false;
        latestServerMaintenance = false;
        latestAllowTesterWhitelist = false;
        latestServerInfo = null;
    }

    private void TrySubscribeServerChanged()
    {
        if (subscribedSessionManager != null) return;
        if (PlayerSessionManager.Instance != null)
        {
            subscribedSessionManager = PlayerSessionManager.Instance;
            subscribedSessionManager.OnServerChanged += HandleServerChanged;
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single &&
            string.Equals(scene.name, AccountSessionService.LoginSceneName, StringComparison.OrdinalIgnoreCase))
        {
            StopWatching();
        }
    }

    private void HandleServerChanged(ServerInfo newServer)
    {
        if (!isWatching || isForcingExit || newServer == null || string.IsNullOrWhiteSpace(newServer.ServerId))
        {
            return;
        }

        string nextServerId = newServer.ServerId.Trim();
        if (string.Equals(activeServerId, nextServerId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        activeServerId = nextServerId;
        hasServerSnapshot = false;
        latestServerMaintenance = false;
        latestAllowTesterWhitelist = false;
        latestServerInfo = null;
        AttachServerMaintenanceListener(activeServerId);
    }

    private void AttachGlobalMaintenanceListener()
    {
        StopListener(ref globalMaintenanceListener);

        try
        {
            FirebaseFirestore defaultDb = FirebaseFirestore.DefaultInstance;
            if (defaultDb == null) return;

            globalMaintenanceListener = defaultDb
                .Collection("GameInfo")
                .Document("Information")
                .Listen(snapshot =>
                {
                    if (snapshot == null || !snapshot.Exists) return;
                    bool isFromCache = snapshot.Metadata != null && snapshot.Metadata.IsFromCache;
                    bool maint = ReadBool(snapshot, "Maintenance");
                    string msg = ReadString(snapshot, "MaintenanceMessage");
                    EnqueueMainThread(() => ProcessGlobalMaintenanceSnapshot(maint, msg, isFromCache));
                });
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[RuntimeSessionGuard] Không thể gắn listener GameInfo/Information: {ex.Message}");
        }
    }

    private void AttachServerMaintenanceListener(string serverId)
    {
        StopListener(ref serverMaintenanceListener);

        try
        {
            FirebaseFirestore shardDb = ResolveShardFirestore(serverId);
            if (shardDb == null) return;

            serverMaintenanceListener = shardDb
                .Collection("ServerConfig")
                .Document("Config")
                .Listen(snapshot =>
                {
                    if (snapshot == null || !snapshot.Exists) return;
                    bool isFromCache = snapshot.Metadata != null && snapshot.Metadata.IsFromCache;
                    bool maint = ReadBool(snapshot, "Maintenance");
                    bool allowWhitelist = ReadBool(snapshot, "AllowTesterWhitelist");
                    string msg = ReadString(snapshot, "MaintenanceMessage");
                    string reason = ReadFirstNonEmpty(snapshot, "Reason", "MaintenanceReason");
                    string startTime = ReadFirstNonEmpty(snapshot, "StartTime", "MaintenanceStartTime");
                    string endTime = ReadFirstNonEmpty(snapshot, "EndTime", "MaintenanceEndTime");

                    EnqueueMainThread(() => ProcessServerMaintenanceSnapshot(
                        serverId,
                        maint,
                        allowWhitelist,
                        msg,
                        reason,
                        startTime,
                        endTime,
                        isFromCache));
                });
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[RuntimeSessionGuard] Không thể gắn listener ServerConfig/Config cho '{serverId}': {ex.Message}");
        }
    }

    private void AttachUserSessionListener(string uid)
    {
        StopListener(ref userSessionListener);

        try
        {
            FirebaseFirestore defaultDb = FirebaseFirestore.DefaultInstance;
            if (defaultDb == null) return;

            userSessionListener = defaultDb
                .Collection("Users")
                .Document(uid)
                .Listen(snapshot =>
                {
                    if (snapshot == null || !snapshot.Exists) return;
                    bool isFromCache = snapshot.Metadata != null && snapshot.Metadata.IsFromCache;
                    string remoteSessionId = ReadString(snapshot, "ActiveSessionId");
                    string remoteRole = ReadString(snapshot, "Role");
                    string remoteStatus = ReadString(snapshot, "Status");
                    bool remoteIsBanned = ReadBool(snapshot, "IsBanned");

                    EnqueueMainThread(() => ProcessUserSessionSnapshot(
                        uid,
                        remoteSessionId,
                        remoteRole,
                        remoteStatus,
                        remoteIsBanned,
                        isFromCache));
                });
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[RuntimeSessionGuard] Không thể gắn listener Users/{uid}: {ex.Message}");
        }
    }

    private void ProcessGlobalMaintenanceSnapshot(bool isMaintenance, string maintenanceMessage, bool isFromCache)
    {
        if (!CanEvaluateSnapshot()) return;
        if (!SessionGuardEvaluator.ShouldKickForGlobalMaintenance(isMaintenance, isFromCache)) return;

        string finalMessage = string.IsNullOrWhiteSpace(maintenanceMessage)
            ? DEFAULT_GLOBAL_MAINTENANCE_MSG
            : maintenanceMessage.Trim();

        TriggerForceExit(new AccountSessionService.ForceExitNotice
        {
            Reason = ForceExitReason.GlobalMaintenance,
            Title = "BẢO TRÌ HỆ THỐNG",
            Message = finalMessage,
            RequiresSignOut = false,
        });
    }

    private void ProcessServerMaintenanceSnapshot(
        string serverId,
        bool isMaintenance,
        bool allowTesterWhitelist,
        string message,
        string reason,
        string startTime,
        string endTime,
        bool isFromCache)
    {
        if (!CanEvaluateSnapshot()) return;
        if (!string.Equals(activeServerId, serverId, StringComparison.OrdinalIgnoreCase)) return;

        string serverName = PlayerSessionManager.Instance != null &&
                            PlayerSessionManager.Instance.CurrentServer != null &&
                            string.Equals(PlayerSessionManager.Instance.CurrentServerId, serverId, StringComparison.OrdinalIgnoreCase)
            ? PlayerSessionManager.Instance.CurrentServerName
            : serverId;

        latestServerInfo = new ServerInfo
        {
            ServerId = serverId,
            Name = serverName,
            Maintenance = isMaintenance,
            Status = isMaintenance ? "Maintenance" : "Normal",
            MaintenanceMessage = string.IsNullOrWhiteSpace(message) ? DEFAULT_SERVER_MAINTENANCE_MSG : message.Trim(),
            MaintenanceReason = reason ?? string.Empty,
            MaintenanceStartTime = startTime ?? string.Empty,
            MaintenanceEndTime = endTime ?? string.Empty,
            AllowTesterWhitelist = allowTesterWhitelist,
        };
        latestServerMaintenance = isMaintenance;
        latestAllowTesterWhitelist = allowTesterWhitelist;
        hasServerSnapshot = !isFromCache;

        if (!SessionGuardEvaluator.ShouldKickForServerMaintenance(
                isMaintenance,
                allowTesterWhitelist,
                cachedUserRole,
                cachedIsBanned,
                isFromCache))
        {
            return;
        }

        TriggerForceExit(new AccountSessionService.ForceExitNotice
        {
            Reason = ForceExitReason.ServerMaintenance,
            Title = "BẢO TRÌ MÁY CHỦ",
            Message = latestServerInfo.MaintenanceMessage,
            Server = latestServerInfo,
            RequiresSignOut = false,
        });
    }

    private void ProcessUserSessionSnapshot(
        string uid,
        string remoteSessionId,
        string remoteRole,
        string remoteStatus,
        bool remoteIsBanned,
        bool isFromCache)
    {
        if (!CanEvaluateSnapshot()) return;
        if (!string.Equals(activeUid, uid, StringComparison.Ordinal)) return;

        if (!string.IsNullOrWhiteSpace(remoteRole))
        {
            cachedUserRole = remoteRole.Trim().ToLowerInvariant();
        }
        cachedIsBanned = remoteIsBanned ||
                         string.Equals((remoteStatus ?? string.Empty).Trim(), "banned", StringComparison.OrdinalIgnoreCase);

        if (SessionGuardEvaluator.ShouldKickForAccountBan(remoteIsBanned, remoteStatus, isFromCache))
        {
            TriggerForceExit(new AccountSessionService.ForceExitNotice
            {
                Reason = ForceExitReason.AccountBanned,
                Title = "Tài khoản bị khóa",
                Message = "Tài khoản của bạn đã bị khóa bởi quản trị viên.\nVui lòng kiểm tra thông báo tại màn hình đăng nhập.",
                RequiresSignOut = true,
            });
            return;
        }

        if (SessionGuardEvaluator.ShouldKickForConcurrentLogin(activeSessionId, remoteSessionId, isFromCache))
        {
            TriggerForceExit(new AccountSessionService.ForceExitNotice
            {
                Reason = ForceExitReason.ConcurrentLogin,
                Title = "Đăng nhập thiết bị khác",
                Message = "Tài khoản của bạn đã được đăng nhập trên một thiết bị khác.\nHệ thống đã tự động đăng xuất để bảo vệ tài khoản.",
                RequiresSignOut = true,
            });
            return;
        }

        // Nếu vai trò vừa bị hạ cấp trong lúc server đang bật AllowTesterWhitelist
        if (hasServerSnapshot && SessionGuardEvaluator.ShouldKickForServerMaintenance(
                latestServerMaintenance,
                latestAllowTesterWhitelist,
                cachedUserRole,
                cachedIsBanned,
                isFromCache))
        {
            TriggerForceExit(new AccountSessionService.ForceExitNotice
            {
                Reason = ForceExitReason.ServerMaintenance,
                Title = "BẢO TRÌ MÁY CHỦ",
                Message = latestServerInfo != null && !string.IsNullOrWhiteSpace(latestServerInfo.MaintenanceMessage)
                    ? latestServerInfo.MaintenanceMessage
                    : DEFAULT_SERVER_MAINTENANCE_MSG,
                Server = latestServerInfo,
                RequiresSignOut = false,
            });
        }
    }

    private bool CanEvaluateSnapshot()
    {
        if (!isWatching || isForcingExit) return false;
        Scene activeScene = SceneManager.GetActiveScene();
        if (string.Equals(activeScene.name, AccountSessionService.LoginSceneName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        return true;
    }

    private void TriggerForceExit(AccountSessionService.ForceExitNotice notice)
    {
        if (isForcingExit) return;
        isForcingExit = true;
        Debug.LogWarning($"[RuntimeSessionGuard] Buộc thoát phiên chơi về {AccountSessionService.LoginSceneName}: Reason={notice?.Reason}");
        StopWatching();
        AccountSessionService.Instance.ForceExitToLoginScene(notice);
    }

    private void EnqueueMainThread(Action action)
    {
        if (action == null) return;
        lock (queueLock)
        {
            mainThreadQueue.Enqueue(action);
        }
    }

    private static FirebaseFirestore ResolveShardFirestore(string serverId)
    {
        if (string.IsNullOrWhiteSpace(serverId) || serverId.Equals("(default)", StringComparison.OrdinalIgnoreCase))
        {
            return FirebaseFirestore.DefaultInstance;
        }

        try
        {
            return FirebaseFirestore.GetInstance(serverId);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[RuntimeSessionGuard] Không thể kết nối shard '{serverId}', fallback DefaultInstance: {ex.Message}");
            return FirebaseFirestore.DefaultInstance;
        }
    }

    private static void StopListener(ref ListenerRegistration listener)
    {
        if (listener == null) return;
        try
        {
            listener.Stop();
        }
        catch (Exception)
        {
            // Bỏ qua lỗi khi giải phóng listener đã đóng
        }
        listener = null;
    }

    private static bool ReadBool(DocumentSnapshot snap, string field)
    {
        if (snap == null || !snap.TryGetValue(field, out object val) || val == null) return false;
        if (val is bool b) return b;
        return bool.TryParse(val.ToString(), out bool parsed) && parsed;
    }

    private static string ReadString(DocumentSnapshot snap, string field)
    {
        if (snap == null || !snap.TryGetValue(field, out object val) || val == null) return string.Empty;
        return val.ToString();
    }

    private static string ReadFirstNonEmpty(DocumentSnapshot snap, string primaryField, string fallbackField)
    {
        string primary = ReadString(snap, primaryField);
        if (!string.IsNullOrWhiteSpace(primary)) return primary;
        return ReadString(snap, fallbackField);
    }
}
