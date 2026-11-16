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

    // ── Thuộc tính Trang bị (Equipment) ───────────────────────────────────────
    [FirestoreProperty] public int Slot { get; set; } = 0;
    [FirestoreProperty] public float BonusHp { get; set; } = 0f;
    [FirestoreProperty] public float BonusAtk { get; set; } = 0f;
    [FirestoreProperty] public float BonusDef { get; set; } = 0f;
    [FirestoreProperty] public float BonusSpeed { get; set; } = 0f;
    [FirestoreProperty] public float BonusCritRate { get; set; } = 0f;
    [FirestoreProperty] public float BonusCritDamage { get; set; } = 0f;

    // ── Thuộc tính Mảnh ghép (Shard) ──────────────────────────────────────────
    [FirestoreProperty] public string TargetHeroId { get; set; } = "";
    [FirestoreProperty] public int RequiredShardsToSummon { get; set; } = 50;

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
            BonusHp = config.BonusHp,
            BonusAtk = config.BonusAtk,
            BonusDef = config.BonusDef,
            BonusSpeed = config.BonusSpeed,
            BonusCritRate = config.BonusCritRate,
            BonusCritDamage = config.BonusCritDamage,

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
            { "BonusHp", BonusHp },
            { "BonusAtk", BonusAtk },
            { "BonusDef", BonusDef },
            { "BonusSpeed", BonusSpeed },
            { "BonusCritRate", BonusCritRate },
            { "BonusCritDamage", BonusCritDamage },

            { "TargetHeroId", TargetHeroId },
            { "RequiredShardsToSummon", RequiredShardsToSummon }
        };
    }
}

