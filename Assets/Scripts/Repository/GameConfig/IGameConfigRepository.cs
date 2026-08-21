using System;

/// <summary>
/// [Repository Interface] Định nghĩa các phương thức đọc cấu hình game từ Firebase Firestore.
/// </summary>
public interface IGameConfigRepository
{
    /// <summary>
    /// Lấy dữ liệu cấu hình RemoteGameConfig từ Firestore (document: GameInfo/Information).
    /// </summary>
    void GetRemoteConfig(Action<RemoteGameConfig> onSuccess, Action<string> onFailure);
}
