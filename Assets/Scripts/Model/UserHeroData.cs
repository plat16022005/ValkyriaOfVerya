using System;
using System.Collections.Generic;

/// <summary>
/// [Model] Dữ liệu động của một Tướng mà người chơi sở hữu (lưu trên Database / Firestore / Savefile).
/// </summary>
[Serializable]
public class UserHeroData
{
    /// <summary>Mã định danh của Tướng (liên kết với <see cref="HeroStats.HeroId"/>).</summary>
    public string HeroId { get; set; }

    /// <summary>Cấp độ hiện tại của Tướng.</summary>
    public int Level { get; set; } = 1;

    /// <summary>Số sao / Cấp thăng phẩm của Tướng.</summary>
    public int Star { get; set; } = 1;

    /// <summary>Danh sách ID trang bị tướng đang mang.</summary>
    public List<string> EquippedItemIds { get; set; } = new List<string>();

    public UserHeroData() { }

    public UserHeroData(string heroId, int level = 1, int star = 1)
    {
        HeroId = heroId;
        Level = level;
        Star = star;
        EquippedItemIds = new List<string>();
    }
}
