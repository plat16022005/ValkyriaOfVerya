using System;
using System.Collections.Generic;

/// <summary>
/// [Repository Interface] Truy xuất và đồng bộ dữ liệu Hòm thư (Hybrid Mailbox) trên từng Server Shard.
/// </summary>
public interface IMailRepository
{
    /// <summary>
    /// Tải danh sách toàn bộ thư hợp lệ (Global + Personal) và trạng thái đọc/nhận của người chơi.
    /// </summary>
    void FetchPlayerMailbox(
        string userId,
        string serverId,
        Action<List<SystemMailData>, PlayerMailStateDocument> onSuccess,
        Action<string> onFailure);

    /// <summary>
    /// Bắt đầu lắng nghe thay đổi hòm thư thời gian thực (Real-time Snapshot Listener) trên Server Shard.
    /// </summary>
    void StartRealtimeListeners(
        string userId,
        string serverId,
        Action onChanged);

    /// <summary>
    /// Dừng toàn bộ listener hòm thư đang chạy.
    /// </summary>
    void StopRealtimeListeners();

    /// <summary>
    /// Gọi Cloud Function 'markMailRead' để đánh dấu một thư là Đã đọc.
    /// </summary>
    void MarkMailRead(
        string serverId,
        string mailId,
        Action onSuccess = null,
        Action<string> onFailure = null);

    /// <summary>
    /// Gọi Cloud Function 'claimMailReward' để nhận phần thưởng của một bức thư cụ thể.
    /// </summary>
    void ClaimMailReward(
        string serverId,
        string mailId,
        Action<MailClaimOutcome> onSuccess,
        Action<string> onFailure);

    /// <summary>
    /// Gọi Cloud Function 'claimAllMailRewards' để nhận tất cả phần thưởng từ mọi thư chưa nhận.
    /// </summary>
    void ClaimAllMailRewards(
        string serverId,
        Action<MailClaimOutcome> onSuccess,
        Action<string> onFailure);
}
