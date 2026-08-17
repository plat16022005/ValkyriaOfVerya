/// <summary>
/// [Model] Dữ liệu cấu hình lấy từ Firestore (Collection: GameInfo → Document: Information).
/// Dùng để so sánh với thông tin bản game local <see cref="GameInfo"/>.
/// </summary>
public class RemoteGameConfig
{
    /// <summary>Phiên bản game mới nhất trên server.</summary>
    public string Version = "1.0.0";

    /// <summary>Phiên bản tối thiểu mà client phải có để vào game.</summary>
    public string MinSupportedVersion = "1.0.0";

    /// <summary>Phiên bản schema save data hiện tại của server.</summary>
    public int SaveDataVersion = 1;

    /// <summary>Phiên bản config hiện tại của server.</summary>
    public int ConfigVersion = 1;

    /// <summary>Game có đang trong chế độ bảo trì không.</summary>
    public bool Maintenance = false;

    /// <summary>Nội dung thông báo bảo trì hiển thị cho người chơi.</summary>
    public string MaintenanceMessage = "Hệ thống hiện tại đang bảo trì. Vui lòng quay lại game sau.";
}
