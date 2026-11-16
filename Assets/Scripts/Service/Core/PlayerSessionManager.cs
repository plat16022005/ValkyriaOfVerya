using System;
using UnityEngine;
using Firebase.Firestore;

/// <summary>
/// [Manager / Service] Quản lý phiên chơi của người chơi xuyên suốt các Scene (DontDestroyOnLoad).
/// Giữ thông tin Server đã chọn (ServerId, Name, Status) và truyền dữ liệu khi vào game (LobbyScene, BattleScene,...).
/// </summary>
public class PlayerSessionManager : MonoBehaviour
{
    private static PlayerSessionManager instance;
    public static PlayerSessionManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<PlayerSessionManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[PlayerSessionManager]");
                    instance = go.AddComponent<PlayerSessionManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    /// <summary>Thông tin Server hiện tại mà người chơi đã chọn</summary>
    public ServerInfo CurrentServer { get; private set; }

    /// <summary>ID của Server hiện tại (ví dụ: "server-1")</summary>
    public string CurrentServerId => CurrentServer != null ? CurrentServer.ServerId : PlayerPrefs.GetString("SelectedServerId", "server-1");

    /// <summary>Tên hiển thị của Server hiện tại (ví dụ: "Server 01")</summary>
    public string CurrentServerName => CurrentServer != null ? CurrentServer.Name : PlayerPrefs.GetString("SelectedServerName", "Server 01");

    /// <summary>Sự kiện kích hoạt khi người chơi chuyển sang server khác</summary>
    public event Action<ServerInfo> OnServerChanged;

    /// <summary>
    /// Lấy đối tượng FirebaseFirestore kết nối chính xác vào Database của Server hiện tại.
    /// Nếu ServerId là "(default)" hoặc rỗng thì dùng DefaultInstance,
    /// nếu là "server-1" thì gọi FirebaseFirestore.GetInstance("server-1").
    /// </summary>
    public FirebaseFirestore GetCurrentServerDatabase()
    {
        string serverId = CurrentServerId;
        if (string.IsNullOrEmpty(serverId) || serverId.Equals("(default)", StringComparison.OrdinalIgnoreCase))
        {
            return FirebaseFirestore.DefaultInstance;
        }

        try
        {
            return FirebaseFirestore.GetInstance(serverId);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[PlayerSessionManager] Không thể kết nối Database '{serverId}', fallback DefaultInstance: {ex.Message}");
            return FirebaseFirestore.DefaultInstance;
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

        // Khôi phục cache server đã lưu trước đó nếu có
        string savedId = PlayerPrefs.GetString("SelectedServerId", "server-1");
        string savedName = PlayerPrefs.GetString("SelectedServerName", "Server 01");
        CurrentServer = new ServerInfo
        {
            ServerId = savedId,
            Name = savedName
        };
    }

    /// <summary>
    /// Cập nhật Server người chơi lựa chọn, ghi nhớ vào PlayerPrefs và đồng bộ lên Firebase nếu đã đăng nhập.
    /// </summary>
    /// <param name="server">Đối tượng thông tin Server được chọn.</param>
    /// <param name="syncToFirebase">Có đồng bộ ngay lên Firestore Users/{userId}.LastServerId hay không.</param>
    public void SetSelectedServer(ServerInfo server, bool syncToFirebase = true)
    {
        if (server == null) return;

        CurrentServer = server;

        // 1. Lưu cục bộ PlayerPrefs (Tức thì - 0ms - Offline khả dụng)
        PlayerPrefs.SetString("SelectedServerId", server.ServerId);
        PlayerPrefs.SetString("SelectedServerName", server.Name);
        PlayerPrefs.Save();

        Debug.Log($"[PlayerSessionManager] Đã lưu Server vào PlayerPrefs: {server.ServerId} ({server.Name})");
        OnServerChanged?.Invoke(server);

        // 2. Đồng bộ lên Firebase (Đám mây - Theo tài khoản người chơi)
        if (syncToFirebase)
        {
            SyncCurrentServerToFirebase();
        }
    }

    /// <summary>
    /// Đẩy Server đang chọn hiện tại lên Firebase Firestore (Users/{userId}.LastServerId).
    /// </summary>
    public void SyncCurrentServerToFirebase()
    {
        if (CurrentServer == null) return;

        var currentUser = FirebaseAuthService.Instance?.CurrentUser;
        if (currentUser != null && !string.IsNullOrEmpty(currentUser.UserId))
        {
            UserRepository.Instance.UpdateLastServer(currentUser.UserId, CurrentServer.ServerId);
        }
    }

    /// <summary>
    /// Đồng bộ Server từ thông tin tài khoản trên Firebase (LastServerId) về Client và PlayerPrefs.
    /// </summary>
    public void SyncServerFromRemote(string remoteServerId, System.Collections.Generic.List<ServerInfo> availableServers = null)
    {
        if (string.IsNullOrEmpty(remoteServerId)) return;

        // Nếu có danh sách server khả dụng thì khớp ServerInfo
        if (availableServers != null && availableServers.Count > 0)
        {
            ServerInfo matched = availableServers.Find(s => s.ServerId.Equals(remoteServerId, StringComparison.OrdinalIgnoreCase));
            if (matched != null)
            {
                SetSelectedServer(matched, syncToFirebase: false);
                return;
            }
        }

        // Nếu chỉ có remoteServerId, cập nhật tạm thời
        CurrentServer = new ServerInfo
        {
            ServerId = remoteServerId,
            Name = PlayerPrefs.GetString("SelectedServerName", remoteServerId)
        };
        PlayerPrefs.SetString("SelectedServerId", remoteServerId);
        PlayerPrefs.Save();

        OnServerChanged?.Invoke(CurrentServer);
    }
}
