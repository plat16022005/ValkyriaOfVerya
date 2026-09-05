using System;

/// <summary>
/// [Repository Interface] Định nghĩa các thao tác CRUD với dữ liệu người dùng trên Firestore (collection: Users).
/// </summary>
public interface IUserRepository
{
    /// <summary>
    /// Lưu thông tin UserProfile lên Firestore.
    /// </summary>
    void SaveUserProfile(string userId, string username, string email, Action onSuccess = null, Action<string> onFailure = null);

    /// <summary>
    /// Lưu đối tượng UserProfile lên Firestore.
    /// </summary>
    void SaveUserProfile(UserProfile profile, Action onSuccess = null, Action<string> onFailure = null);

    /// <summary>
    /// Cấp phát tên "GuestX" kế tiếp bằng cách tăng atomic counter trên Firestore.
    /// </summary>
    void AllocateGuestUsername(Action<string> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Tăng bộ đếm kiểm kê tài khoản theo loại trong Counters/AccountStats.
    /// </summary>
    /// <param name="accountType">Tên field cần tăng: "GuestCount" | "EmailCount" | "GoogleCount"</param>
    void IncrementAccountCount(string accountType);

    /// <summary>
    /// Cập nhật thời gian đăng nhập mới nhất (LastLogin) của người dùng.
    /// </summary>
    void UpdateLastLogin(string userId, Action onSuccess = null, Action<string> onFailure = null);

    /// <summary>
    /// Lấy thông tin UserProfile từ Firestore theo UserId.
    /// </summary>
    void GetUserProfile(string userId, Action<UserProfile> onSuccess, Action<string> onFailure);
}
