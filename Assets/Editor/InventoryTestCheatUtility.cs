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

        // 1. Nếu game đang Play trong Editor: Dùng InventoryService để cập nhật RAM & Lưu Firestore
        if (Application.isPlaying && InventoryService.Instance != null)
        {
            EditorUtility.DisplayProgressBar("Nạp Chip EXP", "Đang nạp 50 Chip EXP và LƯU LÊN FIRESTORE...", 0.5f);
            InventoryService.Instance.AddItemsAndSaveToFirestore(itemsToAdd, (success, msg) =>
            {
                EditorUtility.ClearProgressBar();
                Debug.Log("<color=green><b>[Cheat] Đã thêm thành công: 50x item_01, 20x item_02, 10x item_03 và LƯU LÊN FIRESTORE!</b></color>");
                EditorUtility.DisplayDialog("Thành Công",
                    "Đã nạp thành công và ĐÃ LƯU LÊN FIRESTORE:\n\n" +
                    "• Chip cải tiến sơ cấp (item_01): +50\n" +
                    "• Chip cải tiến trung cấp (item_02): +20\n" +
                    "• Chip cải tiến cao cấp (item_03): +10\n\n" +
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

        EditorUtility.DisplayProgressBar("Nạp Chip Test", "Đang nạp 50 Chip EXP lên Firestore Shard...", 0.5f);

        FirebaseFirestore db = PlayerSessionManager.Instance != null
            ? PlayerSessionManager.Instance.GetCurrentServerDatabase()
            : FirebaseFirestore.DefaultInstance;

        var invDoc = db.Collection("Users").Document(uid).Collection("UserData").Document("Inventory");

        invDoc.SetAsync(new System.Collections.Generic.Dictionary<string, object>
        {
            { "item_01", FieldValue.Increment(50) },
            { "item_02", FieldValue.Increment(20) },
            { "item_03", FieldValue.Increment(10) }
        }, SetOptions.MergeAll).ContinueWithOnMainThread(task =>
        {
            EditorUtility.ClearProgressBar();
            if (task.IsCompletedSuccessfully)
            {
                EditorUtility.DisplayDialog("Thành Công", $"Đã nạp và LƯU LÊN FIRESTORE thành công:\n+50x item_01\n+20x item_02\n+10x item_03\n\nUID: {uid}", "Tuyệt vời");
            }
            else
            {
                EditorUtility.DisplayDialog("Lỗi", $"Không thể ghi lên Firestore: {task.Exception?.Message}", "Đóng");
            }
        });
    }
}
#endif
