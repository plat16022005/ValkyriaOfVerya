using System;
using UnityEngine;

/// <summary>
/// [ScriptableObject] Cấu hình thông tin gốc (Master Data) của một Vật phẩm, Trang bị hoặc Nguyên liệu.
/// Dùng để thiết lập thông số trong Unity Editor và đồng bộ với ID dữ liệu trên máy chủ.
/// </summary>
[CreateAssetMenu(fileName = "Item_NewItem", menuName = "Game Config/Item Config")]
public class ItemConfigSO : ScriptableObject
{
    [Header("── 1. Định Danh Cơ Bản ──────────────────────")]
    [Tooltip("Mã định danh duy nhất của Item, khớp 100% với key trên Firestore (VD: item_exp_book_small, equip_sword_ssr)")]
    [SerializeField] private string itemId = "item_default";

    [Tooltip("Tên hiển thị của Vật phẩm")]
    [SerializeField] private string itemName = "Tên Vật Phẩm";

    [Tooltip("Mô tả chi tiết, công dụng, xuất xứ của vật phẩm")]
    [TextArea(2, 4)]
    [SerializeField] private string description = "Mô tả công dụng...";

    [Header("── 2. Phân Loại & Hiển Thị ───────────────────")]
    [Tooltip("Phân loại vật phẩm")]
    [SerializeField] private ItemType type = ItemType.Material;

    [Tooltip("Phẩm chất / Độ hiếm")]
    [SerializeField] private ItemRarity rarity = ItemRarity.Common;

    [Tooltip("Sprite Icon hiển thị trên ô túi đồ")]
    [SerializeField] private Sprite icon;

    [Tooltip("Số lượng xếp chồng tối đa trong 1 ô túi đồ (Mặc định: 9999)")]
    [SerializeField] private int maxStack = 9999;

    [Tooltip("Gợi ý nguồn gốc rơi ra vật phẩm để dẫn đường cho người chơi (VD: Ải 2-4, Phó bản Vàng)")]
    [SerializeField] private string dropLocationHint = "Rớt tại các ải cốt truyện hoặc sự kiện";

    [Header("── 3. Thuộc Tính Tiêu Hao (Khi Type == Consumable) ─")]
    [Tooltip("Loại tác dụng khi bấm nút Sử Dụng")]
    [SerializeField] private ConsumableEffectType consumableType = ConsumableEffectType.None;

    [Tooltip("Giá trị tác dụng (VD: 1000 EXP cho sách exp, 60 Energy cho bình thể lực)")]
    [SerializeField] private int effectValue = 0;

    [Header("── 4. Thuộc Tính Trang Bị (Khi Type == Equipment) ──")]
    [Tooltip("Vị trí trang bị trên người Tướng")]
    [SerializeField] private EquipSlot slot = EquipSlot.None;

    [Tooltip("Máu cộng thêm")]
    [SerializeField] private float bonusHp = 0f;

    [Tooltip("Tấn công cộng thêm")]
    [SerializeField] private float bonusAtk = 0f;

    [Tooltip("Phòng thủ cộng thêm")]
    [SerializeField] private float bonusDef = 0f;

    [Tooltip("Tốc độ cộng thêm")]
    [SerializeField] private float bonusSpeed = 0f;

    [Tooltip("Tỷ lệ Bạo kích cộng thêm (%)")]
    [SerializeField] private float bonusCritRate = 0f;

    [Tooltip("Sát thương Bạo kích cộng thêm (%)")]
    [SerializeField] private float bonusCritDamage = 0f;

    [Header("── 5. Thuộc Tính Mảnh Ghép (Khi Type == Shard) ────")]
    [Tooltip("HeroId của Tướng liên quan (VD: hero_hitomi)")]
    [SerializeField] private string targetHeroId = "";

    [Tooltip("Số mảnh cần thiết để triệu hồi Tướng")]
    [SerializeField] private int requiredShardsToSummon = 50;

    // ── Public Getters ────────────────────────────────────────────────────────
    public string ItemId => itemId;
    public string ItemName => itemName;
    public string Description => description;
    public ItemType Type => type;
    public ItemRarity Rarity => rarity;
    public Sprite Icon => icon;
    public int MaxStack => maxStack;
    public string DropLocationHint => dropLocationHint;

    // Consumable
    public ConsumableEffectType ConsumableType => consumableType;
    public int EffectValue => effectValue;

    // Equipment
    public EquipSlot Slot => slot;
    public float BonusHp => bonusHp;
    public float BonusAtk => bonusAtk;
    public float BonusDef => bonusDef;
    public float BonusSpeed => bonusSpeed;
    public float BonusCritRate => bonusCritRate;
    public float BonusCritDamage => bonusCritDamage;

    // Shard
    public string TargetHeroId => targetHeroId;
    public int RequiredShardsToSummon => requiredShardsToSummon;

    /// <summary>
    /// Lấy mã màu Hex đại diện cho phẩm chất để hiển thị trên Text hoặc Viền.
    /// </summary>
    public string GetRarityHexColor()
    {
        switch (rarity)
        {
            case ItemRarity.Common: return "#FFFFFF";    // Trắng
            case ItemRarity.Rare: return "#4DA6FF";      // Lam
            case ItemRarity.Epic: return "#B366FF";      // Tím
            case ItemRarity.Legendary: return "#FFB733"; // Vàng Kim
            case ItemRarity.Mythic: return "#FF3B30";    // Đỏ
            default: return "#FFFFFF";
        }
    }

    /// <summary>
    /// Lấy tên tiếng Việt của vị trí trang bị.
    /// </summary>
    public string GetSlotDisplayName()
    {
        switch (slot)
        {
            case EquipSlot.Weapon: return "Vũ Khí";
            case EquipSlot.Helmet: return "Mũ";
            case EquipSlot.Armor: return "Áo Giáp";
            case EquipSlot.Boots: return "Giày";
            case EquipSlot.Accessory: return "Phụ Kiện";
            default: return "Chung";
        }
    }

    /// <summary>
    /// Tạo chuỗi tóm tắt chỉ số cộng thêm của Trang bị (VD: "ATK +150 | Crit +5%").
    /// </summary>
    public string FormatStatsSummary()
    {
        if (type != ItemType.Equipment) return string.Empty;

        var parts = new System.Collections.Generic.List<string>();
        if (bonusHp > 0) parts.Add($"HP +{bonusHp:N0}");
        if (bonusAtk > 0) parts.Add($"ATK +{bonusAtk:N0}");
        if (bonusDef > 0) parts.Add($"DEF +{bonusDef:N0}");
        if (bonusSpeed > 0) parts.Add($"SPD +{bonusSpeed:N0}");
        if (bonusCritRate > 0) parts.Add($"Crit +{bonusCritRate:0.#}%");
        if (bonusCritDamage > 0) parts.Add($"Crit Dmg +{bonusCritDamage:0.#}%");

        return parts.Count > 0 ? string.Join(" | ", parts) : "Không có chỉ số";
    }

    /// <summary>
    /// Sao chép (Clone) instance ItemConfigSO này thành một ScriptableObject runtime độc lập.
    /// Giữ nguyên Sprite Icon cục bộ nhưng không làm ghi đè trực tiếp lên Asset file trong Editor khi áp dụng dữ liệu từ Firestore.
    /// </summary>
    public ItemConfigSO Clone()
    {
        var clone = CreateInstance<ItemConfigSO>();
        clone.name = this.name;
        clone.itemId = this.itemId;
        clone.itemName = this.itemName;
        clone.description = this.description;
        clone.type = this.type;
        clone.rarity = this.rarity;
        clone.icon = this.icon;
        clone.maxStack = this.maxStack;
        clone.dropLocationHint = this.dropLocationHint;
        clone.consumableType = this.consumableType;
        clone.effectValue = this.effectValue;
        clone.slot = this.slot;
        clone.bonusHp = this.bonusHp;
        clone.bonusAtk = this.bonusAtk;
        clone.bonusDef = this.bonusDef;
        clone.bonusSpeed = this.bonusSpeed;
        clone.bonusCritRate = this.bonusCritRate;
        clone.bonusCritDamage = this.bonusCritDamage;
        clone.targetHeroId = this.targetHeroId;
        clone.requiredShardsToSummon = this.requiredShardsToSummon;
        return clone;
    }

    /// <summary>
    /// Ghi đè/cập nhật các thông số vật phẩm từ dữ liệu Cloud Firestore (<see cref="ItemConfigData"/>).
    /// </summary>
    public void ApplyRemoteConfig(ItemConfigData remote)
    {
        if (remote == null) return;

        if (!string.IsNullOrEmpty(remote.ItemId)) this.itemId = remote.ItemId;
        if (!string.IsNullOrEmpty(remote.ItemName)) this.itemName = remote.ItemName;
        if (remote.Description != null) this.description = remote.Description;

        if (Enum.IsDefined(typeof(ItemType), remote.Type))
        {
            this.type = (ItemType)remote.Type;
        }
        if (Enum.IsDefined(typeof(ItemRarity), remote.Rarity))
        {
            this.rarity = (ItemRarity)remote.Rarity;
        }

        if (remote.MaxStack > 0) this.maxStack = remote.MaxStack;
        if (remote.DropLocationHint != null) this.dropLocationHint = remote.DropLocationHint;

        if (Enum.IsDefined(typeof(ConsumableEffectType), remote.ConsumableType))
        {
            this.consumableType = (ConsumableEffectType)remote.ConsumableType;
        }
        this.effectValue = remote.EffectValue;

        if (Enum.IsDefined(typeof(EquipSlot), remote.Slot))
        {
            this.slot = (EquipSlot)remote.Slot;
        }
        this.bonusHp = remote.BonusHp;
        this.bonusAtk = remote.BonusAtk;
        this.bonusDef = remote.BonusDef;
        this.bonusSpeed = remote.BonusSpeed;
        this.bonusCritRate = remote.BonusCritRate;
        this.bonusCritDamage = remote.BonusCritDamage;

        if (!string.IsNullOrEmpty(remote.TargetHeroId)) this.targetHeroId = remote.TargetHeroId;
        if (remote.RequiredShardsToSummon > 0) this.requiredShardsToSummon = remote.RequiredShardsToSummon;
    }

    /// <summary>
    /// Khởi tạo mới một ItemConfigSO runtime từ dữ liệu Firestore (khi chưa có file ScriptableObject cục bộ).
    /// </summary>
    public static ItemConfigSO CreateFromRemote(ItemConfigData remote, Sprite fallbackIcon = null)
    {
        var instance = CreateInstance<ItemConfigSO>();
        if (remote != null)
        {
            instance.name = !string.IsNullOrEmpty(remote.ItemName) ? remote.ItemName : remote.ItemId;
            instance.ApplyRemoteConfig(remote);
        }
        instance.icon = fallbackIcon;
        return instance;
    }
}

