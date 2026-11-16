using System;

/// <summary>
/// Phân loại danh mục vật phẩm trong game Valkyria of Verya.
/// </summary>
public enum ItemType
{
    /// <summary>Vật phẩm tiêu hao có thể sử dụng (Bình thể lực, Sách EXP, Rương quà,...)</summary>
    Consumable = 0,

    /// <summary>Nguyên liệu nâng cấp, đột phá sao, tăng cấp kỹ năng, phôi đúc trang bị</summary>
    Material = 1,

    /// <summary>Trang bị gắn lên người Tướng (Vũ khí, Giáp, Mũ, Giày, Phụ kiện)</summary>
    Equipment = 2,

    /// <summary>Mảnh ghép (Mảnh tướng triệu hồi, mảnh trang bị cao cấp)</summary>
    Shard = 3,

    /// <summary>Vé gacha, vé phó bản, vé đấu trường hoặc tiền tệ đặc thù</summary>
    Ticket = 4
}

/// <summary>
/// Phẩm chất / Độ hiếm của Vật phẩm & Trang bị (Đồng điệu với HeroRarity).
/// </summary>
public enum ItemRarity
{
    /// <summary>Phổ thông (Trắng / Cấp N)</summary>
    Common = 0,

    /// <summary>Hiếm (Lam / Cấp R)</summary>
    Rare = 1,

    /// <summary>Sử Thi (Tím / Cấp SR)</summary>
    Epic = 2,

    /// <summary>Huyền Thoại (Vàng Kim / Cấp SSR)</summary>
    Legendary = 3,

    /// <summary>Thần Thoại (Đỏ / Cấp UR)</summary>
    Mythic = 4
}

/// <summary>
/// Vị trí trang bị trên người Tướng.
/// </summary>
public enum EquipSlot
{
    None = 0,
    Weapon = 1,    // Vũ khí (Tăng ATK, Crit Rate)
    Helmet = 2,    // Mũ / Nón (Tăng HP, Def)
    Armor = 3,     // Giáp (Tăng HP, Def)
    Boots = 4,     // Giày (Tăng Speed, Dodge)
    Accessory = 5  // Phụ kiện / Nhẫn / Dây chuyền (Tăng ATK, Crit Dmg, Parry)
}

/// <summary>
/// Loại hiệu ứng khi người chơi sử dụng một vật phẩm tiêu hao.
/// </summary>
public enum ConsumableEffectType
{
    None = 0,
    AddExpToHero = 1,       // Cộng điểm kinh nghiệm cho Tướng được chọn
    AddEnergyToPlayer = 2,  // Hồi phục thể lực (Energy) cho người chơi
    AddGoldToPlayer = 3,    // Thêm Vàng (Gold) vào ví
    AddGemsToPlayer = 4,    // Thêm Ngọc (Gems) vào ví
    OpenChestRandom = 5,    // Mở rương ngẫu nhiên vật phẩm
    OpenChestSelector = 6   // Mở hộp tự chọn 1 trong nhiều phần quà
}

