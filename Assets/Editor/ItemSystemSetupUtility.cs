#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Editor Utility] Công cụ tạo tự động các vật phẩm mẫu và cơ sở dữ liệu ItemDatabase.
/// Menu: Tools -> Game Config -> 🎒 Generate Sample Items & Database
/// </summary>
public static class ItemSystemSetupUtility
{
    private const string ITEM_DIR = "Assets/DataObject/Item";
    private const string RESOURCES_DIR = "Assets/Resources/Configs";

    [MenuItem("Tools/Valkyria/Item/🎒 Sinh Vật Phẩm Mẫu & Database", false, 1)]
    [MenuItem("Tools/Valkyria/🎒 Generate Sample Items & Database", false, 50)]
    [MenuItem("Tools/Game Config/🎒 Generate Sample Items & Database", false, 50)]
    [MenuItem("Assets/Valkyria/🎒 Generate Sample Items & Database", false, 1)]
    public static void GenerateSampleItemsAndDatabase()
    {
        // 1. Tạo thư mục nếu chưa có
        if (!AssetDatabase.IsValidFolder("Assets/DataObject"))
        {
            AssetDatabase.CreateFolder("Assets", "DataObject");
        }
        if (!AssetDatabase.IsValidFolder(ITEM_DIR))
        {
            AssetDatabase.CreateFolder("Assets/DataObject", "Item");
        }
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }
        if (!AssetDatabase.IsValidFolder(RESOURCES_DIR))
        {
            AssetDatabase.CreateFolder("Assets/Resources", "Configs");
        }

        // 2. Tìm hoặc tạo ItemDatabase.asset
        string dbPath = $"{ITEM_DIR}/ItemDatabase.asset";
        ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(dbPath);
        if (database == null)
        {
            database = ScriptableObject.CreateInstance<ItemDatabaseSO>();
            AssetDatabase.CreateAsset(database, dbPath);
        }

        // 3. Tạo các vật phẩm mẫu
        CreateOrUpdateItem(database, "item_exp_book_small", "Sách EXP Sơ Cấp",
            "Chứa đựng tri thức cổ xưa, dùng để tăng 500 điểm kinh nghiệm cho Tướng.",
            ItemType.Consumable, ItemRarity.Common, 9999, "Rớt từ Ải 1-1 đến 2-5",
            ConsumableEffectType.AddExpToHero, 500);

        CreateOrUpdateItem(database, "item_exp_book_large", "Sách EXP Cao Cấp",
            "Bí tịch cổ ngữ chứa ma lực dày đặc, dùng để tăng 2,500 điểm kinh nghiệm cho Tướng.",
            ItemType.Consumable, ItemRarity.Rare, 9999, "Rớt từ Phó bản EXP Tinh Anh",
            ConsumableEffectType.AddExpToHero, 2500);

        CreateOrUpdateItem(database, "item_stamina_potion", "Bình Thể Lực",
            "Dung dịch ma thuật hồi phục thể lực, ngay lập tức hồi 60 điểm Thể Lực (Energy).",
            ItemType.Consumable, ItemRarity.Rare, 999, "Nhiệm vụ hàng ngày hoặc Cửa hàng",
            ConsumableEffectType.AddEnergyToPlayer, 60);

        CreateOrUpdateItem(database, "ticket_gacha_standard", "Vé Chiêu Mộ Tiêu Chuẩn",
            "Vé dùng để triệu hồi các Valkyrie tại Đài Triệu Hồi thường.",
            ItemType.Ticket, ItemRarity.Legendary, 999, "Nhiệm vụ cốt truyện, Điểm danh tuần");

        CreateOrUpdateItem(database, "ticket_gacha_limited", "Vé Chiêu Mộ Giới Hạn",
            "Vé đặc biệt dùng để triệu hồi các Valkyrie Rate-up tại sự kiện giới hạn.",
            ItemType.Ticket, ItemRarity.Mythic, 999, "Sự kiện đặc biệt hoặc Nạp đầu");

        CreateOrUpdateItem(database, "mat_breakthrough_stone", "Đá Đột Phá Thần Bí",
            "Nguyên liệu quý giá cần thiết để nâng sao và khai phá giới hạn cấp độ của Tướng.",
            ItemType.Material, ItemRarity.Epic, 9999, "Phó bản Đột Phá Thần Bí");

        CreateOrUpdateShardItem(database, "shard_hero_hitomi", "Mảnh Hồn Hitomi",
            "Thu thập đủ 50 mảnh để triệu hồi hoặc tăng sao cho Hitomi - Nữ Thần Ánh Sáng.",
            ItemRarity.Legendary, "hero_hitomi", 50, "Cửa hàng Đấu Trường, Vượt ải Tinh Anh");

        CreateOrUpdateEquipment(database, "equip_weapon_valkyrie_sword", "Thánh Kiếm Valkyrie",
            "Thanh kiếm huyền thoại được rèn từ tinh thể quang minh, ban tặng uy lực tấn công vô song.",
            EquipSlot.Weapon, ItemRarity.Legendary, atk: 250f, critRate: 5f, hint: "Tháp Thử Thách Tầng 50");

        CreateOrUpdateEquipment(database, "equip_armor_valkyrie_plate", "Chiến Giáp Valkyrie",
            "Bộ giáp hộ thân làm từ thép thánh, bảo vệ người mặc trước mọi sát thương hiểm hóc.",
            EquipSlot.Armor, ItemRarity.Legendary, hp: 2000f, def: 120f, hint: "Tháp Thử Thách Tầng 60");

        // Đồng bộ lookup
        database.InitializeLookup();
        EditorUtility.SetDirty(database);

        // Lưu bản copy vào Resources/Configs để Runtime Resources.Load được
        string resPath = $"{RESOURCES_DIR}/ItemDatabase.asset";
        AssetDatabase.CopyAsset(dbPath, resPath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("Thành Công",
            "Đã khởi tạo thành công 9 Vật phẩm mẫu và đăng ký vào ItemDatabase!\n\n" +
            $"• Database lưu tại: {dbPath}\n" +
            $"• Bản sao Runtime: {resPath}", "Tuyệt vời");
    }

    private static void CreateOrUpdateItem(ItemDatabaseSO db, string id, string name, string desc,
        ItemType type, ItemRarity rarity, int maxStack, string hint,
        ConsumableEffectType consType = ConsumableEffectType.None, int effectVal = 0)
    {
        string path = $"{ITEM_DIR}/{id}.asset";
        ItemConfigSO item = AssetDatabase.LoadAssetAtPath<ItemConfigSO>(path);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<ItemConfigSO>();
            AssetDatabase.CreateAsset(item, path);
        }

        var so = new SerializedObject(item);
        so.FindProperty("itemId").stringValue = id;
        so.FindProperty("itemName").stringValue = name;
        so.FindProperty("description").stringValue = desc;
        so.FindProperty("type").enumValueIndex = (int)type;
        so.FindProperty("rarity").enumValueIndex = (int)rarity;
        so.FindProperty("maxStack").intValue = maxStack;
        so.FindProperty("dropLocationHint").stringValue = hint;
        so.FindProperty("consumableType").enumValueIndex = (int)consType;
        so.FindProperty("effectValue").intValue = effectVal;
        so.ApplyModifiedProperties();

        EditorUtility.SetDirty(item);
        db.RegisterItem(item);
    }

    private static void CreateOrUpdateShardItem(ItemDatabaseSO db, string id, string name, string desc,
        ItemRarity rarity, string targetHeroId, int requiredShards, string hint)
    {
        string path = $"{ITEM_DIR}/{id}.asset";
        ItemConfigSO item = AssetDatabase.LoadAssetAtPath<ItemConfigSO>(path);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<ItemConfigSO>();
            AssetDatabase.CreateAsset(item, path);
        }

        var so = new SerializedObject(item);
        so.FindProperty("itemId").stringValue = id;
        so.FindProperty("itemName").stringValue = name;
        so.FindProperty("description").stringValue = desc;
        so.FindProperty("type").enumValueIndex = (int)ItemType.Shard;
        so.FindProperty("rarity").enumValueIndex = (int)rarity;
        so.FindProperty("targetHeroId").stringValue = targetHeroId;
        so.FindProperty("requiredShardsToSummon").intValue = requiredShards;
        so.FindProperty("dropLocationHint").stringValue = hint;
        so.ApplyModifiedProperties();

        EditorUtility.SetDirty(item);
        db.RegisterItem(item);
    }

    private static void CreateOrUpdateEquipment(ItemDatabaseSO db, string id, string name, string desc,
        EquipSlot slot, ItemRarity rarity, float hp = 0, float atk = 0, float def = 0, float speed = 0, float critRate = 0, string hint = "")
    {
        string path = $"{ITEM_DIR}/{id}.asset";
        ItemConfigSO item = AssetDatabase.LoadAssetAtPath<ItemConfigSO>(path);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<ItemConfigSO>();
            AssetDatabase.CreateAsset(item, path);
        }

        var so = new SerializedObject(item);
        so.FindProperty("itemId").stringValue = id;
        so.FindProperty("itemName").stringValue = name;
        so.FindProperty("description").stringValue = desc;
        so.FindProperty("type").enumValueIndex = (int)ItemType.Equipment;
        so.FindProperty("slot").enumValueIndex = (int)slot;
        so.FindProperty("rarity").enumValueIndex = (int)rarity;
        so.FindProperty("bonusHp").floatValue = hp;
        so.FindProperty("bonusAtk").floatValue = atk;
        so.FindProperty("bonusDef").floatValue = def;
        so.FindProperty("bonusSpeed").floatValue = speed;
        so.FindProperty("bonusCritRate").floatValue = critRate;
        so.FindProperty("dropLocationHint").stringValue = hint;
        so.ApplyModifiedProperties();

        EditorUtility.SetDirty(item);
        db.RegisterItem(item);
    }
}
#endif

