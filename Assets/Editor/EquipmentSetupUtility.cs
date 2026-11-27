#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [Editor Utility] Công cụ khởi tạo Master Data Trang bị (12 mẫu hình ảnh/tên + Đá cường hóa item_07),
/// kết nối UI PanelEquipment trong LobbyScene và cấp đồ test qua Cloud Function.
/// </summary>
public static class EquipmentSetupUtility
{
    private const string ITEMS_DIR = "Assets/DataObject/Items";
    private const string EQUIP_DIR = "Assets/DataObject/Items/Equipment";
    private const string RESOURCES_DIR = "Assets/Resources/Configs";
    private const string COLOR_SHEET_PATH = "Assets/Image/Items/Bộ trang bị RPG anime bốn hệ sắc màu-Photoroom.png";
    private const string STONE_ICON_PATH = "Assets/Image/Items/Tinh Thạch Thăng Cấp Tím.png";

    private static readonly string[] SlotKeys = { "", "weapon", "helmet", "armor", "boots", "accessory", "gloves" };
    private static readonly string[] RarityKeys = { "common", "rare", "epic", "legendary", "mythic" };

    // 2 mẫu ngoại hình mỗi ô (hàng 0 = Đỏ Lửa, hàng 1 = Tím Ám Ảnh trong sprite sheet 4x6).
    // DataObject chỉ dùng giữ Hình ảnh & Tên mẫu; còn Rarity, MainStat, SubStats được roll động trên Server.
    private static readonly string[,] VisualNames =
    {
        { "", "" },
        { "Trường Kiếm Rực Lửa", "Lưỡi Kiếm Ám Ảnh" },
        { "Chiến Khôi Lửa", "Mũ Trùm Bóng Đêm" },
        { "Chiến Giáp Hoàng Kim", "Áo Choàng Tinh Linh" },
        { "Chiến Hài Bạc", "Ủng Bóng Tối" },
        { "Huy Hiệu Sư Tử", "Dây Chuyền Tinh Tú" },
        { "Thủ Giáp Thép", "Nhẫn Ma Tinh" }
    };

    [MenuItem("Tools/Valkyria/Equipment/1. Tạo Master Data Trang Bị (12 Mẫu Hình Ảnh) & Đá Cường Hóa", false, 1)]
    public static void GenerateEquipmentMasterData()
    {
        EnsureFolders();

        // Dọn bộ 30 file mẫu tĩnh cũ theo phẩm chất (equip_<slot>_<rarity>_01) nếu còn tồn tại
        for (int slot = 1; slot <= EquipSlotUtil.Count; slot++)
        {
            for (int r = 0; r < RarityKeys.Length; r++)
            {
                string legacyPath = $"{EQUIP_DIR}/equip_{SlotKeys[slot]}_{RarityKeys[r]}_01.asset";
                if (AssetDatabase.LoadAssetAtPath<ItemConfigSO>(legacyPath) != null)
                {
                    AssetDatabase.DeleteAsset(legacyPath);
                }
            }
        }

        var colorSprites = LoadSubSpritesByName(COLOR_SHEET_PATH);
        Sprite stoneSprite = LoadFirstSprite(STONE_ICON_PATH);

        var created = new List<ItemConfigSO>();

        // 1. Tạo Đá cường hóa (item_07)
        var stone = LoadOrCreateAsset($"{ITEMS_DIR}/Đá cường hóa.asset");
        ApplyItemProperties(stone, new ItemSeedArgs
        {
            Id = EquipmentConfig.ENHANCE_STONE_ITEM_ID,
            Name = "Đá cường hóa",
            Desc = "Nguyên liệu dùng để cường hóa trang bị.",
            Type = ItemType.Material,
            Rarity = ItemRarity.Rare,
            MaxStack = 9999,
            Hint = "Rớt từ phó bản, phân giải trang bị",
            Icon = stoneSprite
        });
        created.Add(stone);

        // 2. Tạo 12 mẫu hình ảnh & tên trang bị (2 mẫu mỗi ô; chỉ số/phẩm chất roll ngẫu nhiên trên Server)
        for (int slot = 1; slot <= EquipSlotUtil.Count; slot++)
        {
            var slotEnum = (EquipSlot)slot;
            for (int variant = 0; variant < 2; variant++)
            {
                string itemId = $"equip_{SlotKeys[slot]}_{variant + 1:00}";
                string assetPath = $"{EQUIP_DIR}/{itemId}.asset";
                int spriteIndex = variant * 6 + (slot - 1);
                colorSprites.TryGetValue(spriteIndex, out var icon);

                var eq = LoadOrCreateAsset(assetPath);
                ApplyItemProperties(eq, new ItemSeedArgs
                {
                    Id = itemId,
                    Name = VisualNames[slot, variant],
                    Desc = $"{EquipSlotUtil.GetDisplayName(slotEnum)} — Phẩm chất, chỉ số chính và dòng phụ sinh ngẫu nhiên.",
                    Type = ItemType.Equipment,
                    Rarity = ItemRarity.Common,
                    MaxStack = 1,
                    Hint = "Rớt ngẫu nhiên từ phó bản, sự kiện hoặc cửa hàng",
                    Slot = slotEnum,
                    Icon = icon
                });
                created.Add(eq);
            }
        }

        // 3. Cập nhật ItemDatabaseSO ở cả Resources và DataObject
        RegisterAllInDatabase($"{RESOURCES_DIR}/ItemDatabase.asset", createIfMissing: true, created);
        RegisterAllInDatabase("Assets/DataObject/ItemsDatabase.asset", createIfMissing: false, created);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "Hoàn Tất Master Data Trang Bị Động",
            $"Đã tạo/cập nhật {created.Count} asset (1 Đá cường hóa item_07 + 12 Mẫu hình ảnh/tên trang bị — 2 mẫu mỗi ô) và dọn mẫu tĩnh cũ!\n\n" +
            "Bước tiếp theo: Vào Play Mode bằng tài khoản Admin và chọn 'Tools/Valkyria/Equipment/5. Seed 13 ItemConfigs Mẫu Lên Server' hoặc dùng Sync All ItemConfigs.",
            "OK");
    }

    [MenuItem("Tools/Valkyria/Equipment/2. Gắn Script & Kết Nối PanelEquipment (LobbyScene)", false, 2)]
    public static void WirePanelEquipmentInLobbyScene()
    {
        // 1. Gắn EquipmentSlotItemView lên ItemEquipment.prefab
        string prefabPath = "Assets/Prefabs/UI/ItemEquipment.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab != null)
        {
            var prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            if (prefabRoot.GetComponent<EquipmentSlotItemView>() == null)
            {
                var view = prefabRoot.AddComponent<EquipmentSlotItemView>();
                view.AutoFindReferences();
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
            }
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        // 2. Kết nối PanelEquipment trong LobbyScene hiện tại
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.name.Equals("LobbyScene"))
        {
            EditorUtility.DisplayDialog("Lưu ý", "Hãy mở LobbyScene trước khi chạy lệnh này.", "OK");
            return;
        }

        GameObject panelEquip = null;
        LobbySceneUI lobbyUi = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (lobbyUi == null) lobbyUi = root.GetComponentInChildren<LobbySceneUI>(true);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "PanelEquipment")
                {
                    panelEquip = t.gameObject;
                    break;
                }
            }
        }

        if (panelEquip == null)
        {
            EditorUtility.DisplayDialog("Không tìm thấy", "Không tìm thấy GameObject 'PanelEquipment' trong LobbyScene.", "OK");
            return;
        }

        var leftoverInv = panelEquip.GetComponent<InventoryView>();
        if (leftoverInv != null) Object.DestroyImmediate(leftoverInv);

        var equipView = panelEquip.GetComponent<EquipmentPanelView>() ?? panelEquip.AddComponent<EquipmentPanelView>();
        equipView.AutoFindReferences();

        if (equipView.DetailPopup != null)
        {
            var uiSprites = LoadSubSpritesByName("Assets/Image/UI/Bộ nút giao diện neon tím tương lai.png");
            var popupSo = new SerializedObject(equipView.DetailPopup);
            var lockedProp = popupSo.FindProperty("lockedSprite");
            var unlockedProp = popupSo.FindProperty("unlockedSprite");
            if (lockedProp != null && lockedProp.objectReferenceValue == null && uiSprites.TryGetValue(1, out var lockedSp))
                lockedProp.objectReferenceValue = lockedSp;
            if (unlockedProp != null && unlockedProp.objectReferenceValue == null && uiSprites.TryGetValue(2, out var unlockedSp))
                unlockedProp.objectReferenceValue = unlockedSp;
            popupSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(equipView.DetailPopup);
        }

        var equipCtrl = panelEquip.GetComponent<EquipmentPanelController>() ?? panelEquip.AddComponent<EquipmentPanelController>();
        var ctrlSo = new SerializedObject(equipCtrl);
        ctrlSo.FindProperty("view").objectReferenceValue = equipView;
        ctrlSo.ApplyModifiedProperties();

        // Đảm bảo Border trên 6 ô trang bị không chặn click vào Button bên trong
        var centerRaw = panelEquip.GetComponentInChildren<UnityEngine.UI.RawImage>(true);
        if (centerRaw != null)
        {
            foreach (var slot in EquipSlotUtil.All)
            {
                var slotT = centerRaw.transform.Find(slot.ToString());
                var borderImg = slotT?.Find("Border")?.GetComponent<UnityEngine.UI.Image>();
                if (borderImg != null) borderImg.raycastTarget = false;
            }
        }

        if (lobbyUi != null)
        {
            var uiSo = new SerializedObject(lobbyUi);
            uiSo.FindProperty("panelEquipment").objectReferenceValue = panelEquip;
            var navBtn = FindEquipNavButton(lobbyUi.transform);
            if (navBtn != null) uiSo.FindProperty("equipmentButton").objectReferenceValue = navBtn;
            uiSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(lobbyUi);
        }

        panelEquip.SetActive(false);
        EditorUtility.SetDirty(panelEquip);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog("Thành Công", "Đã gắn EquipmentPanelView/Controller, kết nối LobbySceneUI và sửa Raycast Border xong!", "OK");
    }

    [MenuItem("Tools/Valkyria/Equipment/3. Nhận 10 Trang Bị Động Ngẫu Nhiên Test (6 Ô)", false, 20)]
    public static void GrantTestEquipmentsInPlayMode()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Thông báo", "Hãy BẤM PLAY trong Unity rồi chạy lại lệnh này để gọi Cloud Function 'grantEquipments'.", "OK");
            return;
        }

        EditorUtility.DisplayProgressBar("Trang bị Động Test", "Đang gọi Cloud Function 'grantEquipments' roll 10 trang bị ngẫu nhiên...", 0.5f);
        EquipmentService.Instance.GrantRandomTestEquipments(10, 0, 4, null, (ok, msg) =>
        {
            EditorUtility.ClearProgressBar();
            EditorUtility.DisplayDialog(ok ? "Thành Công" : "Lỗi", msg, "OK");
        });
    }

    [MenuItem("Tools/Valkyria/Equipment/4. Nhận 100 Đá Cường Hóa Test (item_07)", false, 21)]
    public static void GrantTestEnhanceStones()
    {
        if (!Application.isPlaying || InventoryService.Instance == null)
        {
            EditorUtility.DisplayDialog("Thông báo", "Hãy BẤM PLAY trong Unity rồi chạy lại lệnh này.", "OK");
            return;
        }

        var items = new Dictionary<string, int> { { EquipmentConfig.ENHANCE_STONE_ITEM_ID, 100 } };
        EditorUtility.DisplayProgressBar("Đá cường hóa", "Đang gọi 'addInventoryItems'...", 0.5f);
        InventoryService.Instance.AddItemsAndSaveToFirestore(items, (ok, msg) =>
        {
            EditorUtility.ClearProgressBar();
            EditorUtility.DisplayDialog(ok ? "Thành Công" : "Lỗi", ok ? "Đã nhận +100 Đá cường hóa (item_07)!" : msg, "OK");
        });
    }

    [MenuItem("Tools/Valkyria/Equipment/5. Seed 13 ItemConfigs Mẫu Lên Server (Play Mode)", false, 22)]
    public static void SeedEquipmentConfigsViaCloudFunction()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Thông báo", "Hãy BẤM PLAY bằng tài khoản Admin rồi chạy lại lệnh này.", "OK");
            return;
        }

        EditorUtility.DisplayProgressBar("Seed ItemConfigs", "Đang gọi Cloud Function 'seedEquipmentConfigs'...", 0.5f);
        EquipmentRepository.Instance.SeedEquipmentConfigs(
            msg =>
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("Thành Công", msg, "OK");
            },
            err =>
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("Lỗi", err, "OK");
            });
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private struct ItemSeedArgs
    {
        public string Id, Name, Desc, Hint;
        public ItemType Type;
        public ItemRarity Rarity;
        public int MaxStack;
        public EquipSlot Slot;
        public Sprite Icon;
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/DataObject")) AssetDatabase.CreateFolder("Assets", "DataObject");
        if (!AssetDatabase.IsValidFolder(ITEMS_DIR)) AssetDatabase.CreateFolder("Assets/DataObject", "Items");
        if (!AssetDatabase.IsValidFolder(EQUIP_DIR)) AssetDatabase.CreateFolder(ITEMS_DIR, "Equipment");
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(RESOURCES_DIR)) AssetDatabase.CreateFolder("Assets/Resources", "Configs");
    }

    private static ItemConfigSO LoadOrCreateAsset(string path)
    {
        var asset = AssetDatabase.LoadAssetAtPath<ItemConfigSO>(path);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<ItemConfigSO>();
            AssetDatabase.CreateAsset(asset, path);
        }
        return asset;
    }

    private static void ApplyItemProperties(ItemConfigSO item, ItemSeedArgs args)
    {
        var so = new SerializedObject(item);
        so.FindProperty("itemId").stringValue = args.Id;
        so.FindProperty("itemName").stringValue = args.Name;
        so.FindProperty("description").stringValue = args.Desc;
        so.FindProperty("type").intValue = (int)args.Type;
        so.FindProperty("rarity").intValue = (int)args.Rarity;
        so.FindProperty("maxStack").intValue = args.MaxStack;
        so.FindProperty("dropLocationHint").stringValue = args.Hint;
        so.FindProperty("slot").intValue = (int)args.Slot;
        so.FindProperty("setId").stringValue = "";
        if (args.Icon != null) so.FindProperty("icon").objectReferenceValue = args.Icon;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(item);
    }

    private static void RegisterAllInDatabase(string dbPath, bool createIfMissing, List<ItemConfigSO> items)
    {
        var db = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(dbPath);
        if (db == null)
        {
            if (!createIfMissing) return;
            db = ScriptableObject.CreateInstance<ItemDatabaseSO>();
            AssetDatabase.CreateAsset(db, dbPath);
        }
        foreach (var it in items) db.RegisterItem(it);
        db.OrganizeByType();
        EditorUtility.SetDirty(db);
    }

    private static Dictionary<int, Sprite> LoadSubSpritesByName(string texturePath)
    {
        var map = new Dictionary<int, Sprite>();
        foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(texturePath))
        {
            if (obj is Sprite sp)
            {
                int under = sp.name.LastIndexOf('_');
                if (under >= 0 && int.TryParse(sp.name.Substring(under + 1), out int idx))
                {
                    map[idx] = sp;
                }
            }
        }
        return map;
    }

    private static Sprite LoadFirstSprite(string texturePath)
    {
        foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(texturePath))
        {
            if (obj is Sprite sp) return sp;
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(texturePath);
    }

    private static UnityEngine.UI.Button FindEquipNavButton(Transform root)
    {
        foreach (var btn in root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
        {
            var tmp = btn.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (tmp != null && tmp.text.IndexOf("Trang bị", System.StringComparison.OrdinalIgnoreCase) >= 0) return btn;
            if (btn.gameObject.name.Equals("Valkyria (1)", System.StringComparison.OrdinalIgnoreCase)) return btn;
        }
        return null;
    }
}
#endif
