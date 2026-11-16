using System;

/// <summary>
/// Định nghĩa vai trò / chức nghiệp chiến thuật của Tướng trong game.
/// </summary>
public enum HeroRole
{
    Warrior = 0,   // Đấu Sĩ / Chiến Binh (Cân bằng công thủ)
    Tank = 1,      // Đỡ Đòn (Máu và Giáp cao, thu hút sát thương)
    Assassin = 2,  // Sát Thủ (Bạo kích và tốc độ cao, dồn sát thương mục tiêu yếu)
    Mage = 3,      // Pháp Sư (Sát thương phép thuật diện rộng / khống chế)
    Archer = 4,    // Xạ Thủ (Sát thương vật lý tầm xa liên tục)
    Support = 5,   // Hỗ Trợ (Tăng buff đồng đội, khống chế, tạo giáp)
    Healer = 6     // Trị Liệu (Hồi phục sinh lực, hóa giải hiệu ứng bất lợi)
}

/// <summary>
/// Các phương thức mở rộng hỗ trợ hiển thị và chuyển đổi HeroRole.
/// </summary>
public static class HeroRoleExtensions
{
    /// <summary>
    /// Chuyển đổi enum HeroRole thành tên hiển thị tiếng Việt trên giao diện UI.
    /// </summary>
    public static string ToDisplayName(this HeroRole role)
    {
        switch (role)
        {
            case HeroRole.Warrior:  return "Đấu Sĩ";
            case HeroRole.Tank:     return "Đỡ Đòn";
            case HeroRole.Assassin: return "Sát Thủ";
            case HeroRole.Mage:     return "Pháp Sư";
            case HeroRole.Archer:   return "Xạ Thủ";
            case HeroRole.Support:  return "Hỗ Trợ";
            case HeroRole.Healer:   return "Trị Liệu";
            default:                return "Chiến Binh";
        }
    }

    /// <summary>
    /// Parse chuỗi (tiếng Anh hoặc tiếng Việt) thành HeroRole an toàn.
    /// </summary>
    public static HeroRole ParseRole(string roleStr, HeroRole fallback = HeroRole.Warrior)
    {
        if (string.IsNullOrEmpty(roleStr)) return fallback;

        string clean = roleStr.Trim().ToLower();

        if (clean.Contains("heal") || clean.Contains("trị") || clean.Contains("y sĩ") || clean.Contains("hồi")) return HeroRole.Healer;
        if (clean.Contains("mage") || clean.Contains("pháp")) return HeroRole.Mage;
        if (clean.Contains("tank") || clean.Contains("đỡ") || clean.Contains("thủ")) return HeroRole.Tank;
        if (clean.Contains("archer") || clean.Contains("xạ") || clean.Contains("ranger")) return HeroRole.Archer;
        if (clean.Contains("assassin") || clean.Contains("sát")) return HeroRole.Assassin;
        if (clean.Contains("support") || clean.Contains("hỗ")) return HeroRole.Support;
        if (clean.Contains("warrior") || clean.Contains("đấu") || clean.Contains("chiến")) return HeroRole.Warrior;

        if (Enum.TryParse<HeroRole>(roleStr, true, out var result))
        {
            return result;
        }

        return fallback;
    }
}

