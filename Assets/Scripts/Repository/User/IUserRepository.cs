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
    /// Cập nhật thời gian đăng nhập mới nhất (LastLogin) của người dùng.
    /// </summary>
    void UpdateLastLogin(string userId, Action onSuccess = null, Action<string> onFailure = null);

    /// <summary>
    /// Lấy thông tin UserProfile từ Firestore theo UserId.
    /// </summary>
    void GetUserProfile(string userId, Action<UserProfile> onSuccess, Action<string> onFailure);
}
