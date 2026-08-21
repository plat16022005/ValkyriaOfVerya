using System;
using Firebase;

/// <summary>
/// [Service Interface] Quản lý quá trình kiểm tra và khởi tạo Firebase App dependencies.
/// </summary>
public interface IFirebaseInitService
{
    /// <summary>
    /// Kiểm tra trạng thái đã khởi tạo thành công hay chưa.
    /// </summary>
    bool IsInitialized { get; }

    /// <summary>
    /// Trạng thái DependencyStatus sau khi kiểm tra.
    /// </summary>
    DependencyStatus DependencyStatus { get; }

    /// <summary>
    /// Kiểm tra và sửa lỗi Firebase dependencies.
    /// </summary>
    void CheckAndFixDependencies(Action onSuccess, Action<string> onFailure);
}
