using System;
using System.Collections.Generic;
using Firebase.Firestore;

/// <summary>
/// [Model / DTO] Cấu hình thông số gốc của một Vật phẩm được lưu trữ và đồng bộ trên Cloud Firestore
/// tại Database Master "(default)" (Collection: "ItemConfigs").
/// </summary>
[FirestoreData]
[Serializable]
public class ItemConfigData
{
    [FirestoreProperty] public string ItemId { get; set; } = "";
    [FirestoreProperty] public string ItemName { get; set; } = "";
    [FirestoreProperty] public string Description { get; set; } = "";
    [FirestoreProperty] public int Type { get; set; } = (int)ItemType.Material;
    [FirestoreProperty] public int Rarity { get; set; } = (int)ItemRarity.Common;
    [FirestoreProperty] public int MaxStack { get; set; } = 9999;
    [FirestoreProperty] public string DropLocationHint { get; set; } = "";

    // ── Thuộc tính Tiêu hao (Consumable) ──────────────────────────────────────
    [FirestoreProperty] public int ConsumableType { get; set; } = 0;
    [FirestoreProperty] public int EffectValue { get; set; } = 0;

    // ── Thuộc tính Trang bị (Equipment - mẫu Slot & SetId) ────────────────────
    [FirestoreProperty] public int Slot { get; set; } = 0;
    [FirestoreProperty] public string SetId { get; set; } = "";

    // ── Thuộc tính Mảnh ghép (Shard) ──────────────────────────────────────────
    [FirestoreProperty] public string TargetHeroId { get; set; } = "";
    [FirestoreProperty] public int RequiredShardsToSummon { get; set; } = 50;

    // ── Trường tương thích ngược do Web Admin / Cloud Function ghi vào document ──
    // Chỉ để đọc (không ghi lại ở ToFirestoreDictionary, SaveAllItemConfigs dùng MergeAll nên không bị mất dữ liệu).
    // Khai báo để Firestore không còn cảnh báo "No writable property for Firestore field ...".
    [FirestoreProperty] public double BonusHp { get; set; } = 0;
    [FirestoreProperty] public double BonusAtk { get; set; } = 0;
    [FirestoreProperty] public double BonusDef { get; set; } = 0;
    [FirestoreProperty] public double BonusSpeed { get; set; } = 0;
    [FirestoreProperty] public double BonusCritRate { get; set; } = 0;
    [FirestoreProperty] public double BonusCritDamage { get; set; } = 0;
    [FirestoreProperty] public double BonusDodgeRate { get; set; } = 0;
    [FirestoreProperty] public double BonusParryRate { get; set; } = 0;
    [FirestoreProperty] public object LastUpdated { get; set; }
    [FirestoreProperty] public string UpdatedBy { get; set; } = "";

    public ItemConfigData() { }

    /// <summary>
    /// Chuyển đổi từ ScriptableObject <see cref="ItemConfigSO"/> sang DTO Firestore.
    /// </summary>
    public static ItemConfigData FromItemConfigSO(ItemConfigSO config)
    {
        if (config == null) return null;

        return new ItemConfigData
        {
            ItemId = config.ItemId,
            ItemName = config.ItemName,
            Description = config.Description,
            Type = (int)config.Type,
            Rarity = (int)config.Rarity,
            MaxStack = config.MaxStack,
            DropLocationHint = config.DropLocationHint,

            ConsumableType = (int)config.ConsumableType,
            EffectValue = config.EffectValue,

            Slot = (int)config.Slot,
            SetId = config.SetId,

            TargetHeroId = config.TargetHeroId,
            RequiredShardsToSummon = config.RequiredShardsToSummon
        };
    }

    /// <summary>
    /// Đóng gói dữ liệu thành Dictionary để ghi BatchWrite lên Cloud Firestore.
    /// </summary>
    public Dictionary<string, object> ToFirestoreDictionary()
    {
        return new Dictionary<string, object>
        {
            { "ItemId", ItemId },
            { "ItemName", ItemName },
            { "Description", Description },
            { "Type", Type },
            { "Rarity", Rarity },
            { "MaxStack", MaxStack },
            { "DropLocationHint", DropLocationHint },

            { "ConsumableType", ConsumableType },
            { "EffectValue", EffectValue },

            { "Slot", Slot },
            { "SetId", SetId ?? "" },

            { "TargetHeroId", TargetHeroId },
            { "RequiredShardsToSummon", RequiredShardsToSummon }
        };
    }
}

