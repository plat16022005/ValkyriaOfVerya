#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Firebase.Firestore;
using Firebase.Extensions;

/// <summary>
/// [Editor Utility] Công cụ nạp nhanh vật phẩm mẫu vào kho đồ người chơi và LƯU TRỰC TIẾP LÊN FIRESTORE.
/// Menu: Tools -> Valkyria -> 🎁 Nhận 50 Chip EXP Test
/// </summary>
public static class InventoryTestCheatUtility
{
    [MenuItem("Tools/Valkyria/🎁 Nhận 50 Chip EXP Test (item_01, item_02, item_03)", false, 2)]
    public static void GrantSampleExpChips()
    {
        var itemsToAdd = new System.Collections.Generic.Dictionary<string, int>
        {
            { "item_01", 50 },
            { "item_02", 20 },
            { "item_03", 10 }
        };

        string summary =
            "• Chip cải tiến sơ cấp (item_01): +50\n" +
            "• Chip cải tiến trung cấp (item_02): +20\n" +
            "• Chip cải tiến cao cấp (item_03): +10";

        GrantTestItems(itemsToAdd, "Nạp Chip EXP", summary);
    }

    [MenuItem("Tools/Valkyria/💎 Nhận 20 Lõi Thăng Hoa Test (item_06)", false, 3)]
    public static void GrantQualityPromotionCores()
    {
        var itemsToAdd = new System.Collections.Generic.Dictionary<string, int>
        {
            { "item_06", 20 }
        };

        string summary = "• Lõi thăng hoa (item_06): +20";

        GrantTestItems(itemsToAdd, "Nạp Lõi Thăng Hoa", summary);
    }

    [MenuItem("Tools/Valkyria/⭐ Nhận Mảnh Tướng Test (shard_hero_*)", false, 4)]
    public static void GrantHeroShardsTest()
    {
        var itemsToAdd = new System.Collections.Generic.Dictionary<string, int>
        {
            { "shard_hero_hitomi", 200 },
            { "shard_hero_yuki", 200 },
            { "shard_hero_setsuna", 200 },
            { "shard_hero_ayu", 200 },
            { "shard_hero_irina", 200 },
            { "shard_hero_mika", 200 },
            { "shard_hero_neve", 200 },
            { "shard_hero_yuuha", 200 }
        };

        string summary =
            "• Tất cả Mảnh Tướng (shard_hero_hitomi, yuki, setsuna, ayu, irina, mika, neve, yuuha): +200 mỗi loại";

        GrantTestItems(itemsToAdd, "Nạp Mảnh Tướng Test", summary);
    }

    private static void GrantTestItems(
        System.Collections.Generic.Dictionary<string, int> itemsToAdd,
        string actionTitle,
        string summaryText)
    {
        // 1. Nếu game đang Play trong Editor: Dùng InventoryService để cập nhật RAM & Lưu Firestore
        if (Application.isPlaying && InventoryService.Instance != null)
        {
            EditorUtility.DisplayProgressBar(actionTitle, "Đang nạp vật phẩm và LƯU LÊN FIRESTORE...", 0.5f);
            InventoryService.Instance.AddItemsAndSaveToFirestore(itemsToAdd, (success, msg) =>
            {
                EditorUtility.ClearProgressBar();
                if (!success)
                {
                    EditorUtility.DisplayDialog("Lỗi", $"Không thể nạp vật phẩm qua Server: {msg}", "Đóng");
                    return;
                }

                Debug.Log($"<color=green><b>[Cheat] {actionTitle} thành công và đã LƯU LÊN FIRESTORE!</b></color>");
                EditorUtility.DisplayDialog("Thành Công",
                    $"Đã nạp thành công và ĐÃ LƯU LÊN FIRESTORE:\n\n{summaryText}\n\n" +
                    "Dữ liệu đã được ghi vào Shard Document (Users/.../UserData/Inventory) và cập nhật tức thì lên giao diện!", "Tuyệt vời");
            });
            return;
        }

        // 2. Nếu đang ở chế độ Edit (chưa Play): Nạp trực tiếp lên Firestore cho tài khoản đang đăng nhập
        string uid = "";
        if (FirebaseAuthService.Instance != null && FirebaseAuthService.Instance.CurrentUser != null)
        {
            uid = FirebaseAuthService.Instance.CurrentUser.UserId;
        }
        if (string.IsNullOrEmpty(uid) && Firebase.Auth.FirebaseAuth.DefaultInstance != null && Firebase.Auth.FirebaseAuth.DefaultInstance.CurrentUser != null)
        {
            uid = Firebase.Auth.FirebaseAuth.DefaultInstance.CurrentUser.UserId;
        }
        if (string.IsNullOrEmpty(uid))
        {
            uid = PlayerPrefs.GetString("LastLoggedInUserId", "");
        }

        if (string.IsNullOrEmpty(uid))
        {
            EditorUtility.DisplayDialog("Thông báo",
                "Chưa tìm thấy UID tài khoản đăng nhập.\n\n" +
                "👉 Hãy BẤM PLAY game trong Unity trước, sau đó bấm lại nút này để nạp thẳng vào túi đồ đang chơi và lưu Firestore!", "Đã hiểu");
            return;
        }

        EditorUtility.DisplayProgressBar(actionTitle, "Đang nạp vật phẩm lên Firestore Shard...", 0.5f);

        FirebaseFirestore db = PlayerSessionManager.Instance != null
            ? PlayerSessionManager.Instance.GetCurrentServerDatabase()
            : FirebaseFirestore.DefaultInstance;

        var invDoc = db.Collection("Users").Document(uid).Collection("UserData").Document("Inventory");
        var firestoreUpdates = new System.Collections.Generic.Dictionary<string, object>();
        foreach (var kv in itemsToAdd)
        {
            firestoreUpdates[kv.Key] = FieldValue.Increment(kv.Value);
        }

        invDoc.SetAsync(firestoreUpdates, SetOptions.MergeAll).ContinueWithOnMainThread(task =>
        {
            EditorUtility.ClearProgressBar();
            if (task.IsCompletedSuccessfully)
            {
                EditorUtility.DisplayDialog("Thành Công", $"Đã nạp và LƯU LÊN FIRESTORE thành công:\n{summaryText}\n\nUID: {uid}", "Tuyệt vời");
            }
            else
            {
                EditorUtility.DisplayDialog("Lỗi", $"Không thể ghi lên Firestore: {task.Exception?.Message}", "Đóng");
            }
        });
    }
}
#endif
