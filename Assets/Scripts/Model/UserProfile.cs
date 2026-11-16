using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// [Model] Thông tin hồ sơ người chơi được lưu trữ trên Firebase Firestore (collection: Users).
/// Đồng bộ 100% các trường với Web Admin Dashboard (VoVWeb).
/// </summary>
[Serializable]
public class UserProfile
{
    public string UserId { get; set; }
    public string Username { get; set; }
    public string Email { get; set; }
    public string Role { get; set; } = "player";
    public string Status { get; set; } = "active"; // "active" | "banned" | "pending"
    public bool IsBanned { get; set; } = false;
    public string Provider { get; set; } = "Email"; // "Email" | "Google" | "Guest"
    public string CreatedAt { get; set; }
    public string LastLogin { get; set; }
    public string LastServerId { get; set; }
    public BanDetailsData BanDetails { get; set; }

    public UserProfile() { }

    public UserProfile(string userId, string username, string email, string role = "player", string provider = "Email")
    {
        UserId = userId;
        Username = username;
        Email = email;
        Role = role;
        Provider = provider;
        Status = "active";
        IsBanned = false;
        CreatedAt = DateTime.UtcNow.ToString("o");
        LastLogin = DateTime.UtcNow.ToString("o");
    }
}

/// <summary>
/// [Model] Thông tin chi tiết một điều khoản bị vi phạm.
/// </summary>
[Serializable]
public class BanTermDetail
{
    public string id;
    public string title;
    public string content;

    public BanTermDetail() { }
    public BanTermDetail(string id, string title, string content)
    {
        this.id = id;
        this.title = title;
        this.content = content;
    }
}

/// <summary>
/// [Model] Chi tiết lý do khóa tài khoản do Admin quản lý trên Web.
/// Hỗ trợ cả 1 lý do đơn lẻ lẫn chọn nhiều điều khoản vi phạm cùng lúc.
/// </summary>
[Serializable]
public class BanDetailsData
{
    public string termId;
    public string termTitle;
    public string termContent;
    public List<string> termIds = new List<string>();
    public List<string> termTitles = new List<string>();
    public List<BanTermDetail> terms = new List<BanTermDetail>();
    public string note;
    public string bannedAt;
    public string bannedBy;
    public string username;
    public string email;

    /// <summary>
    /// Lấy danh sách các tiêu đề điều khoản vi phạm (hỗ trợ cả tài khoản cũ có 1 lý do và mới có nhiều lý do).
    /// </summary>
    public List<string> GetViolationTitles()
    {
        if (termTitles != null && termTitles.Count > 0)
        {
            return new List<string>(termTitles);
        }

        if (terms != null && terms.Count > 0)
        {
            var list = new List<string>();
            foreach (var t in terms)
            {
                if (!string.IsNullOrEmpty(t.title)) list.Add(t.title);
            }
            if (list.Count > 0) return list;
        }

        if (!string.IsNullOrEmpty(termTitle))
        {
            if (termTitle.Contains(" • "))
            {
                var parts = termTitle.Split(new string[] { " • " }, StringSplitOptions.RemoveEmptyEntries);
                var list = new List<string>();
                foreach (var p in parts)
                {
                    if (!string.IsNullOrWhiteSpace(p)) list.Add(p.Trim());
                }
                if (list.Count > 0) return list;
            }
            return new List<string> { termTitle };
        }

        return new List<string> { "Vi phạm Điều khoản Dịch vụ." };
    }

    /// <summary>
    /// Trả về chuỗi hiển thị tóm tắt các lý do vi phạm (gạch đầu dòng nếu có nhiều lý do).
    /// </summary>
    public string GetFormattedReasonsSummary(bool includeHeader = true)
    {
        var titles = GetViolationTitles();
        if (titles.Count > 1)
        {
            var sb = new StringBuilder();
            if (includeHeader)
            {
                sb.AppendLine($"<color=#FF6B6B>Lý do vi phạm ({titles.Count} điều khoản):</color>");
            }
            for (int i = 0; i < titles.Count; i++)
            {
                sb.AppendLine($"• {titles[i]}");
            }
            return sb.ToString().TrimEnd();
        }
        else if (titles.Count == 1)
        {
            return includeHeader ? $"Lý do vi phạm:\n{titles[0]}" : titles[0];
        }

        return includeHeader ? "Lý do vi phạm:\nVi phạm Điều khoản Dịch vụ." : "Vi phạm Điều khoản Dịch vụ.";
    }

    /// <summary>
    /// Trả về nội dung chi tiết của tất cả các điều khoản vi phạm để hiển thị trên Terms Panel.
    /// </summary>
    public string GetFormattedDetailedContent()
    {
        // 1. Nếu có danh sách terms chi tiết (có tiêu đề và nội dung)
        if (terms != null && terms.Count > 0)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<color=#FF4444><b>DANH SÁCH ĐIỀU KHOẢN TÀI KHOẢN ĐÃ VI PHẠM:</b></color>");
            sb.AppendLine();
            for (int i = 0; i < terms.Count; i++)
            {
                sb.AppendLine($"<color=#FFCC00><b>{i + 1}. {terms[i].title?.ToUpper()}</b></color>");
                string c = !string.IsNullOrEmpty(terms[i].content) ? terms[i].content : "(Chưa có nội dung chi tiết)";
                sb.AppendLine(c);
                sb.AppendLine();
            }

            if (!string.IsNullOrEmpty(note))
            {
                sb.AppendLine("────────────────────────");
                sb.AppendLine($"<color=#AAAAAA><b>Ghi chú từ BQT:</b> {note}</color>");
            }
            if (!string.IsNullOrEmpty(bannedAt))
            {
                sb.AppendLine($"<color=#888888>Thời gian xử lý: {bannedAt}</color>");
            }

            return sb.ToString().TrimEnd();
        }

        // 2. Nếu có termContent từ Web (đã được format dạng [1] Title:\nContent...)
        if (!string.IsNullOrEmpty(termContent))
        {
            var sb = new StringBuilder();
            sb.AppendLine("<color=#FF4444><b>DANH SÁCH ĐIỀU KHOẢN TÀI KHOẢN ĐÃ VI PHẠM:</b></color>");
            sb.AppendLine();
            sb.AppendLine(termContent);

            if (!string.IsNullOrEmpty(note))
            {
                sb.AppendLine();
                sb.AppendLine("────────────────────────");
                sb.AppendLine($"<color=#AAAAAA><b>Ghi chú từ BQT:</b> {note}</color>");
            }
            if (!string.IsNullOrEmpty(bannedAt))
            {
                sb.AppendLine($"<color=#888888>Thời gian xử lý: {bannedAt}</color>");
            }

            return sb.ToString().TrimEnd();
        }

        // 3. Fallback theo danh sách tiêu đề & note
        var fallbackSb = new StringBuilder();
        fallbackSb.AppendLine("<color=#FF4444><b>DANH SÁCH ĐIỀU KHOẢN TÀI KHOẢN ĐÃ VI PHẠM:</b></color>");
        fallbackSb.AppendLine();
        var vTitles = GetViolationTitles();
        for (int i = 0; i < vTitles.Count; i++)
        {
            fallbackSb.AppendLine($"<color=#FFCC00><b>{i + 1}. {vTitles[i].ToUpper()}</b></color>");
        }
        if (!string.IsNullOrEmpty(note))
        {
            fallbackSb.AppendLine();
            fallbackSb.AppendLine("────────────────────────");
            fallbackSb.AppendLine($"<color=#AAAAAA><b>Ghi chú từ BQT:</b> {note}</color>");
        }
        return fallbackSb.ToString().TrimEnd();
    }
}

