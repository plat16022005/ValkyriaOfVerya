using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Model] Cấu trúc dữ liệu Hòm thư Hệ thống &amp; Đền bù (Hybrid Mailbox Architecture).
/// Đồng bộ 100% với schema trên Web CMS (D:\VoVWeb) và firestore.server.rules:
/// - Thư toàn server: Mailbox/{mailId} (Type == "global") + trạng thái tại Users/{uid}/UserData/MailState
/// - Thư cá nhân: Users/{uid}/Mailbox/{mailId} (Type == "personal", có sẵn IsRead, IsClaimed, ClaimedAt)
/// </summary>
[Serializable]
public class SystemMailRewardItemData
{
    public string ItemId = "";
    public string ItemName = "";
    public int Quantity = 1;
    public int Rarity = 0;

    public static SystemMailRewardItemData FromDictionary(IDictionary<string, object> dict)
    {
        if (dict == null) return null;

        string id = TryGetString(dict, "ItemId", "itemId");
        if (string.IsNullOrWhiteSpace(id)) return null;

        string name = TryGetString(dict, "ItemName", "itemName");
        int qty = Mathf.Max(1, TryGetInt(dict, 1, "Quantity", "quantity"));
        int rarity = Mathf.Clamp(TryGetInt(dict, 0, "Rarity", "rarity"), 0, 4);

        return new SystemMailRewardItemData
        {
            ItemId = id.Trim(),
            ItemName = string.IsNullOrWhiteSpace(name) ? id.Trim() : name.Trim(),
            Quantity = qty,
            Rarity = rarity
        };
    }

    internal static string TryGetString(IDictionary<string, object> dict, params string[] keys)
    {
        if (dict == null || keys == null) return "";
        for (int i = 0; i < keys.Length; i++)
        {
            if (dict.TryGetValue(keys[i], out object val) && val != null)
            {
                return val.ToString();
            }
        }
        return "";
    }

    internal static int TryGetInt(IDictionary<string, object> dict, int fallback, params string[] keys)
    {
        if (dict == null || keys == null) return fallback;
        for (int i = 0; i < keys.Length; i++)
        {
            if (dict.TryGetValue(keys[i], out object val) && val != null)
            {
                try { return Convert.ToInt32(val); }
                catch { }
            }
        }
        return fallback;
    }

    internal static long TryGetLong(IDictionary<string, object> dict, long fallback, params string[] keys)
    {
        if (dict == null || keys == null) return fallback;
        for (int i = 0; i < keys.Length; i++)
        {
            if (dict.TryGetValue(keys[i], out object val) && val != null)
            {
                try { return Convert.ToInt64(val); }
                catch { }
            }
        }
        return fallback;
    }

    internal static bool TryGetBool(IDictionary<string, object> dict, bool fallback, params string[] keys)
    {
        if (dict == null || keys == null) return fallback;
        for (int i = 0; i < keys.Length; i++)
        {
            if (dict.TryGetValue(keys[i], out object val) && val != null)
            {
                if (val is bool b) return b;
                if (bool.TryParse(val.ToString(), out bool parsed)) return parsed;
            }
        }
        return fallback;
    }
}

/// <summary>
/// [Model] Gói phần thưởng đính kèm trong một bức thư (Gold, Gems, Energy, Items).
/// </summary>
[Serializable]
public class SystemMailRewardsData
{
    public long Gold = 0;
    public int Gems = 0;
    public int Energy = 0;
    public List<SystemMailRewardItemData> Items = new List<SystemMailRewardItemData>();

    public bool HasAnyReward =>
        Gold > 0 ||
        Gems > 0 ||
        Energy > 0 ||
        (Items != null && Items.Count > 0);

    public static SystemMailRewardsData FromDictionary(IDictionary<string, object> dict)
    {
        var rewards = new SystemMailRewardsData();
        if (dict == null) return rewards;

        rewards.Gold = Math.Max(0L, SystemMailRewardItemData.TryGetLong(dict, 0L, "Gold", "gold"));
        rewards.Gems = Mathf.Max(0, SystemMailRewardItemData.TryGetInt(dict, 0, "Gems", "gems"));
        rewards.Energy = Mathf.Max(0, SystemMailRewardItemData.TryGetInt(dict, 0, "Energy", "energy"));

        object rawItems = null;
        if (!dict.TryGetValue("Items", out rawItems))
        {
            dict.TryGetValue("items", out rawItems);
        }

        if (rawItems is IEnumerable<object> itemList)
        {
            foreach (object entry in itemList)
            {
                if (entry is IDictionary<string, object> itemDict)
                {
                    var parsed = SystemMailRewardItemData.FromDictionary(itemDict);
                    if (parsed != null)
                    {
                        rewards.Items.Add(parsed);
                    }
                }
            }
        }

        return rewards;
    }
}

/// <summary>
/// [Model] Trạng thái đọc/nhận của người chơi đối với từng bức thư (lưu tại Users/{uid}/UserData/MailState).
/// </summary>
[Serializable]
public class PlayerMailEntryState
{
    public string MailId = "";
    public bool IsRead = false;
    public string ReadAt = "";
    public bool IsClaimed = false;
    public string ClaimedAt = "";
    public bool IsDeleted = false;

    public static PlayerMailEntryState FromDictionary(string mailId, IDictionary<string, object> dict)
    {
        var state = new PlayerMailEntryState { MailId = mailId ?? "" };
        if (dict == null) return state;

        state.IsRead = SystemMailRewardItemData.TryGetBool(dict, false, "IsRead", "isRead");
        state.ReadAt = SystemMailRewardItemData.TryGetString(dict, "ReadAt", "readAt");
        state.IsClaimed = SystemMailRewardItemData.TryGetBool(dict, false, "IsClaimed", "isClaimed");
        state.ClaimedAt = SystemMailRewardItemData.TryGetString(dict, "ClaimedAt", "claimedAt");
        state.IsDeleted = SystemMailRewardItemData.TryGetBool(dict, false, "IsDeleted", "isDeleted");
        return state;
    }
}

/// <summary>
/// [Model / Document] Toàn bộ trạng thái hòm thư của người chơi tại Users/{uid}/UserData/MailState.
/// </summary>
[Serializable]
public class PlayerMailStateDocument
{
    public Dictionary<string, PlayerMailEntryState> Entries { get; set; } =
        new Dictionary<string, PlayerMailEntryState>(StringComparer.Ordinal);

    public PlayerMailEntryState GetEntry(string mailId)
    {
        if (string.IsNullOrEmpty(mailId) || Entries == null) return null;
        Entries.TryGetValue(mailId, out var entry);
        return entry;
    }

    public static PlayerMailStateDocument FromDictionary(IDictionary<string, object> dict)
    {
        var doc = new PlayerMailStateDocument();
        if (dict == null) return doc;

        foreach (var kvp in dict)
        {
            if (string.IsNullOrWhiteSpace(kvp.Key)) continue;
            if (kvp.Value is IDictionary<string, object> subDict)
            {
                doc.Entries[kvp.Key.Trim()] = PlayerMailEntryState.FromDictionary(kvp.Key.Trim(), subDict);
            }
        }
        return doc;
    }
}

/// <summary>
/// [Model] Dữ liệu hoàn chỉnh của một bức thư hiển thị trong Hộp thư người chơi.
/// </summary>
[Serializable]
public class SystemMailData
{
    public string MailId = "";
    public string ServerId = "";
    public string Type = "global";       // "global" | "personal"
    public string Category = "NOTICE";   // "NOTICE" | "COMPENSATION" | "REWARD" | "SUPPORT" | "EVENT"
    public string Title = "";
    public string Content = "";
    public string SenderName = "Hội Đồng Veyra";
    public string ReceiverId = "";
    public string ReceiverName = "";
    public bool HasRewards = false;
    public SystemMailRewardsData Rewards = new SystemMailRewardsData();
    public string ReferenceTicketId = "";
    public string Status = "SENT";       // "SENT" | "REVOKED"
    public bool IsRead = false;
    public bool IsClaimed = false;
    public string ClaimedAt = "";
    public string ExpiresAt = "";
    public string CreatedAt = "";
    public string UpdatedAt = "";

    /// <summary>Thư có quà đính kèm nhưng chưa nhận.</summary>
    public bool HasUnclaimedRewards => HasRewards && !IsClaimed && (Rewards != null && Rewards.HasAnyReward);

    /// <summary>Thư cần báo chấm đỏ ở sảnh Lobby (chưa đọc hoặc còn quà chưa nhận).</summary>
    public bool NeedsAttention => !IsRead || HasUnclaimedRewards;

    /// <summary>Kiểm tra thư có còn hiệu lực hiển thị cho người chơi hay không.</summary>
    public bool IsActiveAndValid(DateTime utcNow)
    {
        if (!string.Equals(Status, "SENT", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        return !IsExpired(utcNow);
    }

    public bool IsExpired(DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(ExpiresAt)) return false;
        if (DateTime.TryParse(
                ExpiresAt.Trim(),
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
                out DateTime expUtc))
        {
            return expUtc <= utcNow;
        }
        return false;
    }

    /// <summary>Nhãn hiển thị ở ô Type trên LetterUI.prefab ("Đền bù", "Thông báo", "Quà tặng", "Hỗ trợ", "Sự kiện").</summary>
    public string GetCategoryDisplayLabel()
    {
        string cat = (Category ?? "").Trim().ToUpperInvariant();
        switch (cat)
        {
            case "COMPENSATION": return "Đền bù";
            case "REWARD":       return "Quà tặng";
            case "SUPPORT":      return "Hỗ trợ";
            case "EVENT":        return "Sự kiện";
            case "NOTICE":
            default:             return "Thông báo";
        }
    }

    /// <summary>Màu nền nhãn phân loại trên LetterUI.prefab.</summary>
    public Color GetCategoryBadgeColor()
    {
        string cat = (Category ?? "").Trim().ToUpperInvariant();
        switch (cat)
        {
            case "COMPENSATION": return new Color(1f, 0.78f, 0.82f, 1f);     // Hồng cam đền bù
            case "REWARD":       return new Color(1f, 0.92f, 0.68f, 1f);     // Vàng kim quà tặng
            case "SUPPORT":      return new Color(0.81f, 1f, 0.96f, 1f);     // Ngọc lục bảo hỗ trợ
            case "EVENT":        return new Color(0.88f, 0.80f, 1f, 1f);     // Tím sự kiện
            case "NOTICE":
            default:             return new Color(0.81f, 0.95f, 1f, 1f);     // Lam sáng thông báo
        }
    }

    /// <summary>Nhãn trạng thái hiển thị ở góc phải LetterUI.prefab ("Chưa đọc", "Đã đọc", "Đã nhận").</summary>
    public string GetStateDisplayLabel()
    {
        if (HasRewards && Rewards != null && Rewards.HasAnyReward)
        {
            if (IsClaimed) return "Đã nhận";
            return IsRead ? "Chưa nhận" : "Chưa đọc";
        }
        return IsRead ? "Đã đọc" : "Chưa đọc";
    }

    public static SystemMailData FromDictionary(
        string fallbackId,
        IDictionary<string, object> dict,
        string defaultServerId = "",
        string forcedType = "",
        PlayerMailStateDocument mailState = null)
    {
        if (dict == null) return null;

        string mailId = SystemMailRewardItemData.TryGetString(dict, "MailId", "mailId");
        if (string.IsNullOrWhiteSpace(mailId)) mailId = fallbackId ?? "";
        mailId = mailId.Trim();
        if (string.IsNullOrEmpty(mailId)) return null;

        string status = SystemMailRewardItemData.TryGetString(dict, "Status", "status");
        if (string.IsNullOrWhiteSpace(status)) status = "SENT";

        string rawType = !string.IsNullOrWhiteSpace(forcedType)
            ? forcedType
            : SystemMailRewardItemData.TryGetString(dict, "Type", "type");
        string type = string.Equals(rawType, "personal", StringComparison.OrdinalIgnoreCase) ? "personal" : "global";

        string category = SystemMailRewardItemData.TryGetString(dict, "Category", "category");
        if (string.IsNullOrWhiteSpace(category)) category = "NOTICE";

        string title = SystemMailRewardItemData.TryGetString(dict, "Title", "title");
        string content = SystemMailRewardItemData.TryGetString(dict, "Content", "content");
        string sender = SystemMailRewardItemData.TryGetString(dict, "SenderName", "senderName");
        if (string.IsNullOrWhiteSpace(sender)) sender = "Hội Đồng Veyra";

        IDictionary<string, object> rewardsDict = null;
        if (dict.TryGetValue("Rewards", out object rObj) && rObj is IDictionary<string, object> r1)
        {
            rewardsDict = r1;
        }
        else if (dict.TryGetValue("rewards", out object rObj2) && rObj2 is IDictionary<string, object> r2)
        {
            rewardsDict = r2;
        }

        var rewards = SystemMailRewardsData.FromDictionary(rewardsDict);
        bool hasRewards = rewards.HasAnyReward;

        bool isRead = SystemMailRewardItemData.TryGetBool(dict, false, "IsRead", "isRead");
        bool isClaimed = SystemMailRewardItemData.TryGetBool(dict, false, "IsClaimed", "isClaimed");
        string claimedAt = SystemMailRewardItemData.TryGetString(dict, "ClaimedAt", "claimedAt");

        PlayerMailEntryState stateEntry = mailState != null ? mailState.GetEntry(mailId) : null;
        if (stateEntry != null)
        {
            if (stateEntry.IsDeleted) return null;
            isRead = isRead || stateEntry.IsRead;
            isClaimed = isClaimed || stateEntry.IsClaimed;
            if (string.IsNullOrWhiteSpace(claimedAt) && !string.IsNullOrWhiteSpace(stateEntry.ClaimedAt))
            {
                claimedAt = stateEntry.ClaimedAt;
            }
        }

        return new SystemMailData
        {
            MailId = mailId,
            ServerId = SystemMailRewardItemData.TryGetString(dict, "ServerId", "serverId") is string s && !string.IsNullOrWhiteSpace(s)
                ? s.Trim()
                : (defaultServerId ?? ""),
            Type = type,
            Category = category.Trim().ToUpperInvariant(),
            Title = string.IsNullOrWhiteSpace(title) ? mailId : title.Trim(),
            Content = content ?? "",
            SenderName = sender.Trim(),
            ReceiverId = SystemMailRewardItemData.TryGetString(dict, "ReceiverId", "receiverId", "UserId", "userId").Trim(),
            ReceiverName = SystemMailRewardItemData.TryGetString(dict, "ReceiverName", "receiverName").Trim(),
            HasRewards = hasRewards,
            Rewards = rewards,
            ReferenceTicketId = SystemMailRewardItemData.TryGetString(dict, "ReferenceTicketId", "referenceTicketId").Trim(),
            Status = status.Trim().ToUpperInvariant(),
            IsRead = isRead,
            IsClaimed = isClaimed,
            ClaimedAt = claimedAt ?? "",
            ExpiresAt = SystemMailRewardItemData.TryGetString(dict, "ExpiresAt", "expiresAt").Trim(),
            CreatedAt = SystemMailRewardItemData.TryGetString(dict, "CreatedAt", "createdAt").Trim(),
            UpdatedAt = SystemMailRewardItemData.TryGetString(dict, "UpdatedAt", "updatedAt").Trim()
        };
    }
}

/// <summary>
/// [ViewModel] Dữ liệu hiển thị của một ô phần thưởng (Reward.prefab) trong chi tiết thư.
/// </summary>
[Serializable]
public class MailRewardSlotDisplayData
{
    public bool IsCurrency;
    public string CurrencyType; // "GOLD", "GEMS", "ENERGY"
    public string ItemId;
    public string DisplayName;
    public long Quantity;
    public ItemRarity Rarity;
    public Sprite Icon;
    public bool IsClaimed;
}

/// <summary>
/// [DTO] Kết quả trả về sau khi nhận quà từ 1 thư hoặc tất cả thư qua Cloud Function.
/// </summary>
public class MailClaimOutcome
{
    public bool Success;
    public string Message;
    public List<string> ClaimedMailIds = new List<string>();
    public string ClaimedAt = "";
    public SystemMailRewardsData TotalRewards = new SystemMailRewardsData();
}
