using System;

/// <summary>
/// [Model] Thông tin của một máy chủ trong game (được lưu tại Firestore: GameConfig/ServerList).
/// </summary>
[Serializable]
public class ServerInfo
{
    /// <summary>Mã định danh server (key trong ServerList, ví dụ: "server-1")</summary>
    public string ServerId { get; set; }

    /// <summary>Tên hiển thị của máy chủ (ví dụ: "Server 01")</summary>
    public string Name { get; set; } = "Server 01";

    /// <summary>Vị trí khu vực máy chủ Database trên Google Cloud (ví dụ: "asia-southeast1")</summary>
    public string DatabaseLocation { get; set; } = "asia-southeast1";

    /// <summary>Khu vực máy chủ (alias cho DatabaseLocation / Region)</summary>
    public string Region { get; set; } = "asia-southeast1";

    /// <summary>Trạng thái máy chủ ("Normal", "Maintenance", "Busy", ...)</summary>
    public string Status { get; set; } = "Normal";

    /// <summary>Server mới hay không</summary>
    public bool IsNew { get; set; } = false;

    /// <summary>Thời gian tạo</summary>
    public string CreateAt { get; set; } = "";

    /// <summary>Thông báo bảo trì máy chủ (nếu có)</summary>
    public string MaintenanceMessage { get; set; } = "";

    /// <summary>Lý do bảo trì máy chủ</summary>
    public string MaintenanceReason { get; set; } = "";

    /// <summary>Thời gian bắt đầu bảo trì</summary>
    public string MaintenanceStartTime { get; set; } = "";

    /// <summary>Thời gian dự kiến kết thúc bảo trì</summary>
    public string MaintenanceEndTime { get; set; } = "";

    /// <summary>Thời điểm cập nhật trạng thái gần nhất</summary>
    public string LastStatusChange { get; set; } = "";

    /// <summary>Trạng thái bảo trì từ ServerConfig/Config</summary>
    public bool Maintenance { get; set; } = false;

    /// <summary>Cho phép Tester/Admin/Whitelist truy cập máy chủ khi đang bảo trì</summary>
    public bool AllowTesterWhitelist { get; set; } = true;

    /// <summary>Kiểm tra xem máy chủ có đang trong trạng thái bảo trì hay không</summary>
    public bool IsMaintenance =>
        Maintenance ||
        (!string.IsNullOrEmpty(Status) &&
         (Status.Equals("Maintenance", StringComparison.OrdinalIgnoreCase) ||
          Status.Equals("BaoTri", StringComparison.OrdinalIgnoreCase)));
}
