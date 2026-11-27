using System;

/// <summary>
/// [Repository Interface] Giao diện truy vấn và đổi mã quà tặng (Giftcode) với Cloud Functions.
/// </summary>
public interface IGiftcodeRepository
{
    /// <summary>
    /// Gọi Cloud Function redeemGiftcode để xác thực mã và cộng thưởng vào tài khoản tại Server Shard hiện tại.
    /// </summary>
    void RedeemGiftcode(
        string serverId,
        string code,
        Action<GiftcodeRedeemOutcome> onSuccess,
        Action<string> onFailure);
}
