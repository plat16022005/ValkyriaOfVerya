using System;
using System.Collections.Generic;

/// <summary>
/// [DTO] Gói dữ liệu tổng hợp chứa đủ 6 Document của người chơi tại một Server Shard.
/// Tham chiếu: .agents/rules/firebase_backend_and_role_management.md (Mục 4).
/// </summary>
public class PlayerUserDataBundle
{
    public string ActiveSessionId { get; set; }
    public string UserRole { get; set; }
    public PlayerProfileDocument Profile { get; set; }
    public PlayerWalletDocument Wallet { get; set; }
    public PlayerHeroesDocument Heroes { get; set; }
    public PlayerFormationDocument Formation { get; set; }
    public PlayerInventoryDocument Inventory { get; set; }
    public PlayerProgressDocument Progress { get; set; }
    public PlayerEquipmentsDocument Equipments { get; set; }
    public PlayerGachaStateDocument GachaState { get; set; }
}

/// <summary>
/// [Repository Interface] Quản lý dữ liệu người chơi theo phân vùng Server Shard (Users/{userId}/UserData/...).
/// Tuân thủ quy tắc kiến trúc Firebase của dự án:
/// - Toàn bộ thao tác Ghi/Cấp phát tài nguyên: Phải chạy qua Cloud Function 'getInitialUserData' (Firebase Admin SDK).
/// - Thao tác Đọc: Đọc trực tiếp từ Firestore SDK qua GetSnapshotAsync (Tối ưu tốc độ, giảm chi phí).
/// </summary>
public interface IPlayerUserDataRepository
{
    /// <summary>
    /// Ủy thác Server (Cloud Function 'getInitialUserData') xác thực, đồng bộ LastServerId và khởi tạo gói tân thủ (nếu là người mới).
    /// TUYỆT ĐỐI KHÔNG ghi trực tiếp từ Client.
    /// </summary>
    void RequestInitialUserData(string serverId, Action<PlayerUserDataBundle> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Đọc trực tiếp 6 Document từ Subcollection UserData trên Database Shard tương ứng (Read-only).
    /// </summary>
    void FetchAllUserDataDocuments(string userId, string serverId, Action<PlayerUserDataBundle> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Ủy thác Server (Cloud Function 'saveUserFormation') lưu cấu hình Đội hình 3x3 và Lực chiến tổng lên Firestore Shard.
    /// </summary>
    void SaveFormation(string serverId, PlayerFormationDocument formation, long totalCombatPower, Action onSuccess = null, Action<string> onFailure = null);
}

