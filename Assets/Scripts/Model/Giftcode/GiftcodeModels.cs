using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// [Model / DTO] Kết quả trả về sau khi nhập mã quà tặng (Giftcode) thông qua Cloud Function redeemGiftcode.
/// </summary>
[Serializable]
public class GiftcodeRedeemOutcome
{
    public bool Success;
    public string Message = "";
    public string Code = "";
    public string Title = "";
    public string MailId = "";
    public bool DeliveredViaMail = true;
    public string ServerId = "";
    public string RedeemedAt = "";
    public SystemMailRewardsData Rewards = new SystemMailRewardsData();

    /// <summary>
    /// Tạo chuỗi tóm tắt danh sách phần thưởng nhận được (thuần chữ, không chứa icon/emoji).
    /// </summary>
    public string BuildRewardSummaryText()
    {
        if (Rewards == null || !Rewards.HasAnyReward)
        {
            return "";
        }

        var parts = new List<string>();
        if (Rewards.Gold > 0)
        {
            parts.Add($"Vàng x{PlayerWalletDocument.FormatCurrency(Rewards.Gold)}");
        }
        if (Rewards.Gems > 0)
        {
            parts.Add($"Kim Cương x{PlayerWalletDocument.FormatCurrency(Rewards.Gems)}");
        }
        if (Rewards.Energy > 0)
        {
            parts.Add($"Năng Lượng x{Rewards.Energy}");
        }

        if (Rewards.Items != null)
        {
            for (int i = 0; i < Rewards.Items.Count; i++)
            {
                var item = Rewards.Items[i];
                if (item == null || string.IsNullOrWhiteSpace(item.ItemId)) continue;
                string itemName = string.IsNullOrWhiteSpace(item.ItemName) ? item.ItemId : item.ItemName.Trim();
                parts.Add($"{itemName} x{item.Quantity}");
            }
        }

        if (parts.Count == 0) return "";

        var sb = new StringBuilder("Nhận được: ");
        for (int i = 0; i < parts.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(parts[i]);
        }
        return sb.ToString();
    }
}
