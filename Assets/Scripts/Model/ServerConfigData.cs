using System;
using Firebase.Firestore;

/// <summary>
/// [Model / DTO] Dữ liệu cấu hình thời gian thực của máy chủ (được lưu tại Firestore: Database '{serverId}' → Collection: 'ServerConfig' → Document: 'Config').
/// Phục vụ cho việc kiểm tra trạng thái bảo trì, lý do, thời gian bảo trì và cơ chế Whitelist Tester.
/// </summary>
[Serializable]
[FirestoreData]
public class ServerConfigData
{
    /// <summary>Cờ xác định máy chủ có đang bảo trì hay không</summary>
    [FirestoreProperty] public bool Maintenance { get; set; } = false;

    /// <summary>Nội dung thông báo bảo trì hiển thị cho người chơi</summary>
    [FirestoreProperty] public string MaintenanceMessage { get; set; } = "Máy chủ đang trong quá trình bảo trì nâng cấp. Vui lòng quay lại sau.";

    /// <summary>Lý do bảo trì máy chủ</summary>
    [FirestoreProperty] public string Reason { get; set; } = "";

    /// <summary>Thời gian bắt đầu bảo trì</summary>
    [FirestoreProperty] public string StartTime { get; set; } = "";

    /// <summary>Thời gian dự kiến kết thúc bảo trì</summary>
    [FirestoreProperty] public string EndTime { get; set; } = "";

    /// <summary>Cho phép tài khoản Whitelist/Tester/Admin truy cập vào máy chủ khi đang bảo trì hay không</summary>
    [FirestoreProperty] public bool AllowTesterWhitelist { get; set; } = true;

    /// <summary>Thời điểm cập nhật trạng thái gần nhất</summary>
    [FirestoreProperty] public string LastUpdated { get; set; } = "";

    /// <summary>Tài khoản Quản trị viên cập nhật gần nhất</summary>
    [FirestoreProperty] public string UpdatedBy { get; set; } = "";
}

