using System;
using System.Collections.Generic;
using UnityEngine;

public enum ShopCategory
{
    Daily = 0,
    Equipment = 1,
    Shards = 2,
    Special = 3,
}

public enum ShopCurrencyType
{
    Gold = 0,
    Gems = 1,
}

public enum ShopRewardType
{
    Item = 0,
    Equipment = 1,
    Gold = 2,
    Energy = 3,
}

/// <summary>
/// [Model / DTO] Một mặt hàng đang bày bán trong Cửa hàng.
/// </summary>
[Serializable]
public class ShopOfferData
{
    public string OfferId = "";
    public ShopCategory Category = ShopCategory.Daily;
    public string Title = "";
    public string Subtitle = "";
    public string Description = "";
    public ShopRewardType RewardType = ShopRewardType.Item;
    public string ItemId = "";
    public int RewardQuantity = 1;
    public ShopCurrencyType CurrencyType = ShopCurrencyType.Gold;
    public long Price = 0;
    public long OriginalPrice = 0;
    public int DiscountPercent = 0;
    public int DailyLimit = 1;
    public int PurchasedToday = 0;
    public int Rarity = 0;
    public int EquipSlot = 0;
    public int MinRarity = 0;
    public int MaxRarity = 0;

    public int RemainingStock => Mathf.Max(0, DailyLimit - PurchasedToday);
    public bool IsSoldOut => DailyLimit > 0 && RemainingStock <= 0;
    public bool HasDiscount => DiscountPercent > 0;
    public string CurrencyLabel => CurrencyType == ShopCurrencyType.Gold ? "Vàng" : "Kim Cương";
}

/// <summary>
/// [Model / DTO] Danh sách mặt hàng Cửa hàng từ Cloud Function <c>getShopCatalog</c>.
/// </summary>
[Serializable]
public class ShopCatalogData
{
    public bool Success;
    public string ResetDateUtc = "";
    public List<ShopOfferData> Offers = new List<ShopOfferData>();
}

/// <summary>
/// [Model / DTO] Kết quả giao dịch mua hàng từ Cloud Function <c>purchaseShopItem</c>.
/// </summary>
[Serializable]
public class ShopPurchaseResult
{
    public bool Success;
    public string Message = "";
    public string OfferId = "";
    public int Quantity = 1;
    public int PurchasedToday = 0;
    public int RemainingStock = 0;
    public PlayerWalletDocument UpdatedWallet;
    public Dictionary<string, int> InventoryDelta = new Dictionary<string, int>();
    public List<UserEquipmentData> GrantedEquipments = new List<UserEquipmentData>();
}

/// <summary>
/// [Model / Fallback] Danh mục Cửa hàng mặc định hiển thị ngay tức thì trước khi Server trả về.
/// Khớp 1:1 với <c>SHOP_CATALOG</c> trong <c>functions/modules/shop/shopController.js</c>.
/// </summary>
public static class ShopDefaultCatalog
{
    public static ShopCatalogData CreateFallback()
    {
        var catalog = new ShopCatalogData
        {
            Success = true,
            ResetDateUtc = DateTime.UtcNow.ToString("yyyy-MM-dd"),
            Offers = new List<ShopOfferData>
            {
                // 1. Daily
                Offer("daily_exp_chip_1", ShopCategory.Daily, "Chip Cải Tiến Sơ Cấp", "Gói ×10 Chip EXP nhỏ", "Tăng kinh nghiệm nhanh cho Valkyrie mới gia nhập.", ShopRewardType.Item, "item_01", 10, ShopCurrencyType.Gold, 5000, 5000, 0, 5, 0),
                Offer("daily_exp_chip_2", ShopCategory.Daily, "Chip Cải Tiến Trung Cấp", "Gói ×5 Chip EXP vừa", "Nguồn kinh nghiệm ổn định giúp Valkyrie thăng cấp.", ShopRewardType.Item, "item_02", 5, ShopCurrencyType.Gold, 12000, 12000, 0, 3, 1),
                Offer("daily_exp_chip_3", ShopCategory.Daily, "Chip Cải Tiến Cao Cấp", "Gói ×3 Chip EXP lớn", "Cung cấp lượng lớn EXP cho các Valkyrie chủ lực.", ShopRewardType.Item, "item_03", 3, ShopCurrencyType.Gold, 30000, 30000, 0, 2, 2),
                Offer("daily_enhance_stone", ShopCategory.Daily, "Đá Cường Hóa", "Gói ×10 Đá cường hóa", "Nguyên liệu thiết yếu để cường hóa trang bị Valkyrie.", ShopRewardType.Item, "item_07", 10, ShopCurrencyType.Gold, 15000, 15000, 0, 5, 1),
                Offer("daily_ascension_core", ShopCategory.Daily, "Lõi Thăng Hoa", "Gói ×2 Lõi đột phá", "Dùng để đột phá phẩm chất và mở giới hạn cấp độ Tướng.", ShopRewardType.Item, "item_06", 2, ShopCurrencyType.Gold, 25000, 25000, 0, 2, 2),
                Offer("daily_ticket_std", ShopCategory.Daily, "Lõi Cộng Hưởng Sơ Cấp", "×1 Vé Chiêu Mộ Thường", "Dùng để triệu hồi Valkyrie tại Banner Thường.", ShopRewardType.Item, "item_04", 1, ShopCurrencyType.Gems, 120, 120, 0, 5, 2),
                Offer("daily_ticket_prem", ShopCategory.Daily, "Lõi Cộng Hưởng Cao Cấp", "×1 Vé Chiêu Mộ Giới Hạn", "Dùng để triệu hồi Valkyrie SSR/UR tại Banner Đặc Biệt.", ShopRewardType.Item, "item_05", 1, ShopCurrencyType.Gems, 240, 240, 0, 3, 3),
                Offer("daily_energy_pack", ShopCategory.Daily, "Tiếp Tế Thể Lực", "+60 Thể lực chiến dịch", "Bổ sung ngay 60 Thể lực để tiếp tục chinh phục ải PVE.", ShopRewardType.Energy, "currency_energy", 60, ShopCurrencyType.Gems, 50, 50, 0, 5, 1),
                Offer("daily_gold_pouch", ShopCategory.Daily, "Rương Vàng Tiếp Tế", "+50,000 Vàng", "Nhận ngay 50,000 Vàng phục vụ nâng cấp & cường hóa.", ShopRewardType.Gold, "currency_gold", 50000, ShopCurrencyType.Gems, 80, 80, 0, 5, 2),

                // 2. Equipment
                Equip("equip_weapon_01", "Trường Kiếm Rực Lửa", "Vũ Khí (Hiếm ~ Huyền Thoại)", "Rèn ngẫu nhiên chỉ số khi mua. Tối ưu cho Tướng tấn công.", "equip_weapon_01", ShopCurrencyType.Gold, 35000, 2, 2, 1, 1, 3),
                Equip("equip_helmet_01", "Chiến Khôi Lửa", "Mũ (Hiếm ~ Huyền Thoại)", "Rèn ngẫu nhiên chỉ số HP/DEF giúp tăng sức chống chịu.", "equip_helmet_01", ShopCurrencyType.Gold, 30000, 2, 2, 2, 1, 3),
                Equip("equip_armor_01", "Chiến Giáp Hoàng Kim", "Áo Giáp (Hiếm ~ Huyền Thoại)", "Rèn ngẫu nhiên chỉ số giáp và sinh lực cho tiền tuyến.", "equip_armor_01", ShopCurrencyType.Gold, 30000, 2, 2, 3, 1, 3),
                Equip("equip_boots_01", "Chiến Hài Bạc", "Giày (Hiếm ~ Huyền Thoại)", "Rèn ngẫu nhiên tốc độ và né tránh để giành lượt đi trước.", "equip_boots_01", ShopCurrencyType.Gold, 30000, 2, 2, 4, 1, 3),
                Equip("equip_accessory_02", "Dây Chuyền Tinh Tú", "Phụ Kiện (Sử Thi ~ Thần Thoại)", "Cơ hội ra phẩm Thần Thoại! Tăng mạnh Bạo kích & ST Bạo.", "equip_accessory_02", ShopCurrencyType.Gems, 180, 2, 3, 5, 2, 4),
                Equip("equip_gloves_02", "Nhẫn Ma Tinh", "Găng Tay (Sử Thi ~ Thần Thoại)", "Cơ hội ra phẩm Thần Thoại! Gia tăng Công, ST Bạo và Đỡ đòn.", "equip_gloves_02", ShopCurrencyType.Gems, 180, 2, 3, 6, 2, 4),
                Equip("equip_weapon_02", "Lưỡi Kiếm Ám Ảnh", "Vũ Khí (Sử Thi ~ Thần Thoại)", "Vũ khí cao cấp với tỉ lệ roll dòng phụ ATK% và Bạo kích cao.", "equip_weapon_02", ShopCurrencyType.Gems, 220, 1, 4, 1, 2, 4),
                Equip("equip_armor_02", "Áo Choàng Tinh Linh", "Áo Giáp (Sử Thi ~ Thần Thoại)", "Giáp tinh linh cao cấp giúp gia tăng vượt bậc DEF% & HP%.", "equip_armor_02", ShopCurrencyType.Gems, 200, 1, 3, 3, 2, 4),

                // 3. Shards
                Offer("shard_hitomi", ShopCategory.Shards, "Mảnh Hitomi", "×5 Mảnh Tướng (Pháp Sư)", "Dùng để đột phá sao cho Valkyrie Hitomi.", ShopRewardType.Item, "shard_hero_hitomi", 5, ShopCurrencyType.Gold, 25000, 25000, 0, 2, 2),
                Offer("shard_ayu", ShopCategory.Shards, "Mảnh Ayu", "×5 Mảnh Tướng (Xạ Thủ)", "Dùng để đột phá sao cho Valkyrie Ayu.", ShopRewardType.Item, "shard_hero_ayu", 5, ShopCurrencyType.Gold, 25000, 25000, 0, 2, 2),
                Offer("shard_mika", ShopCategory.Shards, "Mảnh Mika", "×5 Mảnh Tướng (Đỡ Đòn)", "Dùng để đột phá sao cho Valkyrie Mika.", ShopRewardType.Item, "shard_hero_mika", 5, ShopCurrencyType.Gold, 25000, 25000, 0, 2, 2),
                Offer("shard_neve", ShopCategory.Shards, "Mảnh Neve", "×5 Mảnh Tướng (Đấu Sĩ)", "Dùng để đột phá sao cho Valkyrie Neve.", ShopRewardType.Item, "shard_hero_neve", 5, ShopCurrencyType.Gold, 25000, 25000, 0, 2, 2),
                Offer("shard_irina", ShopCategory.Shards, "Mảnh Irina", "×5 Mảnh Tướng (Sát Thủ)", "Dùng để đột phá sao cho Valkyrie Irina.", ShopRewardType.Item, "shard_hero_irina", 5, ShopCurrencyType.Gems, 120, 120, 0, 2, 3),
                Offer("shard_yuuha", ShopCategory.Shards, "Mảnh Yuuha", "×5 Mảnh Tướng (Hỗ Trợ)", "Dùng để đột phá sao cho Valkyrie Yuuha.", ShopRewardType.Item, "shard_hero_yuuha", 5, ShopCurrencyType.Gems, 120, 120, 0, 2, 3),
                Offer("shard_yuki", ShopCategory.Shards, "Mảnh Yuki", "×5 Mảnh Tướng (Pháp Sư)", "Dùng để đột phá sao cho Valkyrie Yuki.", ShopRewardType.Item, "shard_hero_yuki", 5, ShopCurrencyType.Gems, 160, 160, 0, 2, 3),
                Offer("shard_setsuna", ShopCategory.Shards, "Mảnh Setsuna", "×5 Mảnh Tướng (Đấu Sĩ UR)", "Mảnh đột phá hiếm cho Valkyrie Setsuna.", ShopRewardType.Item, "shard_hero_setsuna", 5, ShopCurrencyType.Gems, 250, 250, 0, 1, 4),

                // 4. Special
                Offer("special_std_ticket_x5", ShopCategory.Special, "Bộ 5 Lõi Cộng Hưởng", "×5 Vé Chiêu Mộ Thường", "Tiết kiệm 13% so với mua lẻ hàng ngày.", ShopRewardType.Item, "item_04", 5, ShopCurrencyType.Gems, 520, 600, 13, 2, 2),
                Offer("special_prem_ticket_x5", ShopCategory.Special, "Bộ 5 Lõi Cao Cấp", "×5 Vé Chiêu Mộ Giới Hạn", "Ưu đãi đặc biệt dành cho nhà thám hiểm.", ShopRewardType.Item, "item_05", 5, ShopCurrencyType.Gems, 1050, 1200, 12, 1, 4),
                Offer("special_ascension_x5", ShopCategory.Special, "Túi Lõi Thăng Hoa", "×5 Lõi Đột Phá Tướng", "Đủ nguyên liệu nâng phẩm chất cho đội hình chính.", ShopRewardType.Item, "item_06", 5, ShopCurrencyType.Gems, 180, 200, 10, 2, 3),
                Offer("special_stone_x30", ShopCategory.Special, "Kho Đá Cường Hóa", "×30 Đá cường hóa", "Cường hóa trang bị lên các mốc +10/+20 dễ dàng.", ShopRewardType.Item, "item_07", 30, ShopCurrencyType.Gems, 100, 120, 15, 3, 2),
                Offer("special_chip3_x10", ShopCategory.Special, "Hộp Chip EXP Cao Cấp", "×10 Chip cải tiến cao cấp", "Đẩy nhanh cấp độ đội hình chủ lực.", ShopRewardType.Item, "item_03", 10, ShopCurrencyType.Gems, 120, 135, 10, 3, 2),
                Offer("special_gold_chest", ShopCategory.Special, "Kho Báu Vàng Lớn", "+200,000 Vàng", "Gói vàng ưu đãi giúp thoải mái nâng cấp trang bị & tướng.", ShopRewardType.Gold, "currency_gold", 200000, ShopCurrencyType.Gems, 280, 320, 12, 2, 3),
            }
        };
        return catalog;
    }

    private static ShopOfferData Offer(
        string id, ShopCategory cat, string title, string sub, string desc,
        ShopRewardType rType, string itemId, int qty,
        ShopCurrencyType cur, long price, long origPrice, int discount, int limit, int rarity)
    {
        return new ShopOfferData
        {
            OfferId = id,
            Category = cat,
            Title = title,
            Subtitle = sub,
            Description = desc,
            RewardType = rType,
            ItemId = itemId,
            RewardQuantity = qty,
            CurrencyType = cur,
            Price = price,
            OriginalPrice = origPrice,
            DiscountPercent = discount,
            DailyLimit = limit,
            PurchasedToday = 0,
            Rarity = rarity,
        };
    }

    private static ShopOfferData Equip(
        string id, string title, string sub, string desc, string itemId,
        ShopCurrencyType cur, long price, int limit, int rarity, int slot, int minR, int maxR)
    {
        return new ShopOfferData
        {
            OfferId = id,
            Category = ShopCategory.Equipment,
            Title = title,
            Subtitle = sub,
            Description = desc,
            RewardType = ShopRewardType.Equipment,
            ItemId = itemId,
            RewardQuantity = 1,
            CurrencyType = cur,
            Price = price,
            OriginalPrice = price,
            DiscountPercent = 0,
            DailyLimit = limit,
            PurchasedToday = 0,
            Rarity = rarity,
            EquipSlot = slot,
            MinRarity = minR,
            MaxRarity = maxR,
        };
    }
}
