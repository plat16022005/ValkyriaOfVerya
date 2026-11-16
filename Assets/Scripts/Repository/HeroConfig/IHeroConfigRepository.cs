using System;
using System.Collections.Generic;

/// <summary>
/// Interface định nghĩa các thao tác lấy và lưu cấu hình Tướng (HeroConfig) từ Cloud Firestore.
/// </summary>
public interface IHeroConfigRepository
{
    /// <summary>
    /// Lấy toàn bộ danh sách cấu hình tướng từ Firestore (collection HeroConfigs).
    /// </summary>
    void GetAllHeroConfigs(Action<List<HeroConfigData>> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Lưu hoặc cập nhật một cấu hình tướng lên Firestore.
    /// </summary>
    void SaveHeroConfig(HeroConfigData config, Action onSuccess = null, Action<string> onFailure = null);

    /// <summary>
    /// Đồng bộ hàng loạt (Batch write) danh sách cấu hình tướng lên Firestore.
    /// </summary>
    void SaveAllHeroConfigs(List<HeroConfigData> configs, Action onSuccess = null, Action<string> onFailure = null);
}
