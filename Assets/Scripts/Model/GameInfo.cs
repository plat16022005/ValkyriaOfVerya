/// <summary>
/// [Model] Thông tin về bản game hiện tại đang chạy trên thiết bị của người chơi (client-side).
/// Các giá trị này được cố định lúc build game, dùng để so sánh với <see cref="RemoteGameConfig"/>.
/// </summary>
public static class GameInfo
{
    /// <summary>Phiên bản game hiện tại đang cài trên máy người chơi.</summary>
    public const string Version = "1.0.0";

    /// <summary>Phiên bản schema dữ liệu lưu game (save data).</summary>
    public const int SaveDataVersion = 1;

    /// <summary>Phiên bản config cục bộ.</summary>
    public const int ConfigVersion = 1;
}
