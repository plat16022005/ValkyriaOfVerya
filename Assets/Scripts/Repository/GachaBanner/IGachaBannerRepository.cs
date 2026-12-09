using System;

/// <summary>
/// [Repository Interface] Truy xuất cấu hình Banner Gacha từ Master Database "(default)" (Collection: "GachaBanners").
/// </summary>
public interface IGachaBannerRepository
{
    /// <summary>
    /// Lấy mùa Banner Gacha đang hoạt động (IsActive == true) từ Firestore "(default)".
    /// </summary>
    void GetActiveSeason(Action<GachaSeasonDocument> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Đọc trạng thái Pity & tổng lượt quay Gacha của người chơi từ Firestore Shard (UserData/GachaState).
    /// </summary>
    void FetchPlayerGachaState(string userId, string serverId, Action<PlayerGachaStateDocument> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Gọi Cloud Function 'rollHeroGacha' để thực hiện Transaction quay Gacha hoàn toàn phía Server.
    /// </summary>
    void RollHeroGacha(string serverId, string seasonId, string bannerId, int rollCount, Action<GachaRollOutcome> onSuccess, Action<string> onFailure, bool isTutorialRoll = false);
}

