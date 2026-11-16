using System;
using UnityEngine;

/// <summary>
/// [Model / DTO] Đóng gói dữ liệu hiển thị hoàn chỉnh của một Vật phẩm trong túi đồ người chơi (UI).
/// Kết hợp giữa dữ liệu động người chơi sở hữu (ItemId + Quantity từ PlayerInventoryDocument)
/// và cấu hình tĩnh (ItemConfigSO).
/// </summary>
[Serializable]
public class ItemDisplayData
{
    public string ItemId { get; set; } = "";
    public int Quantity { get; set; } = 0;
    public ItemConfigSO Config { get; set; }

    // ── Getters chuyển tiếp từ Config để UI truy xuất nhanh ───────────────────
    public string ItemName => Config != null ? Config.ItemName : ItemId;
    public string Description => Config != null ? Config.Description : string.Empty;
    public ItemType Type => Config != null ? Config.Type : ItemType.Material;
    public ItemRarity Rarity => Config != null ? Config.Rarity : ItemRarity.Common;
    public Sprite Icon => Config != null ? Config.Icon : null;
    public EquipSlot Slot => Config != null ? Config.Slot : EquipSlot.None;
    public string DropLocationHint => Config != null ? Config.DropLocationHint : string.Empty;

    /// <summary>Chuỗi hiển thị số lượng chuẩn hóa UI (VD: "x1", "x150", "x1.5K")</summary>
    public string FormattedQuantity => Quantity > 1 ? $"x{PlayerWalletDocument.FormatCurrency(Quantity)}" : string.Empty;

    /// <summary>Chuỗi hiển thị số lượng đầy đủ (VD: "150")</summary>
    public string RawQuantityString => Quantity.ToString("N0");

    /// <summary>Kiểm tra xem vật phẩm này có nút 'Sử dụng' hay không</summary>
    public bool CanUse => Config != null && Config.Type == ItemType.Consumable && Config.ConsumableType != ConsumableEffectType.None && Quantity > 0;

    /// <summary>Kiểm tra xem vật phẩm này có thể trang bị cho Tướng hay không</summary>
    public bool CanEquip => Config != null && Config.Type == ItemType.Equipment && Config.Slot != EquipSlot.None;

    /// <summary>Kiểm tra xem mảnh tướng này đã đủ số lượng để triệu hồi hay chưa</summary>
    public bool CanSummonHero => Config != null && Config.Type == ItemType.Shard && !string.IsNullOrEmpty(Config.TargetHeroId) && Quantity >= Config.RequiredShardsToSummon;
}

