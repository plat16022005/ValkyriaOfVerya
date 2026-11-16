using System;

/// <summary>
/// [Repository Interface] Định nghĩa các thao tác với dữ liệu người dùng (collection: Users).
/// Các thao tác ghi (Save, Increment, Allocate, Update) được thực thi bảo mật thông qua Firebase Cloud Functions.
/// </summary>
public interface IUserRepository
{
    /// <summary>
    /// Lưu thông tin UserProfile thông qua Firebase Cloud Function 'saveUserProfile'.
    /// </summary>
    void SaveUserProfile(string userId, string username, string email, Action onSuccess = null, Action<string> onFailure = null, string provider = "Email");

    /// <summary>
    /// Lưu đối tượng UserProfile thông qua Firebase Cloud Function 'saveUserProfile'.
    /// </summary>
    void SaveUserProfile(UserProfile profile, Action onSuccess = null, Action<string> onFailure = null);

    /// <summary>
    /// Cấp phát tên "GuestX" kế tiếp qua Firebase Cloud Function 'allocateGuestUsername'.
    /// </summary>
    void AllocateGuestUsername(Action<string> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Tăng bộ đếm kiểm kê tài khoản theo loại qua Firebase Cloud Function 'incrementAccountCount'.
    /// </summary>
    /// <param name="accountType">Tên field cần tăng: "GuestCount" | "EmailCount" | "GoogleCount"</param>
    void IncrementAccountCount(string accountType);

    /// <summary>
    /// Cập nhật bộ đếm tài khoản (Email, Google, Guest) vào Counters/AccountStats
    /// và subcollection Counters/AccountStats/DailyStats/{todayStr} trực tiếp trên Firestore,
    /// đồng bộ 100% với Web auth.service.ts.
    /// </summary>
    /// <param name="method">"Email" | "Google" | "Guest"</param>
    void UpdateAccountStatsCounter(string method);

    /// <summary>
    /// Cập nhật thời gian đăng nhập mới nhất (LastLogin) qua Firebase Cloud Function 'updateLastLogin'.
    /// </summary>
    void UpdateLastLogin(string userId, Action onSuccess = null, Action<string> onFailure = null);

    /// <summary>
    /// Cập nhật Server người chơi đã chọn gần nhất (LastServerId) vào Firestore.
    /// </summary>
    void UpdateLastServer(string userId, string serverId, Action onSuccess = null, Action<string> onFailure = null);

    /// <summary>
    /// Lấy thông tin UserProfile từ Firestore theo UserId.
    /// </summary>
    void GetUserProfile(string userId, Action<UserProfile> onSuccess, Action<string> onFailure);
}
