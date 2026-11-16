#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Editor Utility] Công cụ cho phép Dev đồng bộ nhanh toàn bộ ScriptableObject HeroStats trong dự án lên Cloud Firestore.
/// </summary>
public static class HeroConfigSyncEditor
{
    [MenuItem("Tools/Firebase/⚡ Sync All HeroStats to Firestore", false, 100)]
    public static void SyncAllHeroStatsToFirestore()
    {
        string[] guids = AssetDatabase.FindAssets("t:HeroStats", new[] { "Assets/DataObject/Hero" });
        if (guids == null || guids.Length == 0)
        {
            // Thử quét toàn bộ Assets nếu folder riêng không có
            guids = AssetDatabase.FindAssets("t:HeroStats");
        }

        if (guids == null || guids.Length == 0)
        {
            EditorUtility.DisplayDialog("Thông báo", "Không tìm thấy ScriptableObject HeroStats nào trong dự án!", "OK");
            return;
        }

        List<HeroConfigData> configList = new List<HeroConfigData>();
        string summary = "";

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            HeroStats stats = AssetDatabase.LoadAssetAtPath<HeroStats>(path);
            if (stats == null || string.IsNullOrEmpty(stats.HeroId)) continue;

            HeroConfigData config = HeroConfigData.FromHeroStats(stats);
            configList.Add(config);
            summary += $"- [{config.HeroId}] {config.HeroName} [{config.Role.ToDisplayName()}] (HP: {config.BaseHp}, ATK: {config.BaseAtk}, DEF: {config.BaseDef})\n";
        }

        if (configList.Count == 0)
        {
            EditorUtility.DisplayDialog("Thông báo", "Không có HeroStats hợp lệ để đồng bộ.", "OK");
            return;
        }

        bool confirm = EditorUtility.DisplayDialog(
            "Xác nhận Đồng Bộ lên Firebase Firestore",
            $"Tìm thấy {configList.Count} Tướng:\n\n{summary}\nBạn có muốn ghi đè lên collection 'HeroConfigs' trên Firestore không?",
            "Đồng Bộ Ngay",
            "Hủy"
        );

        if (!confirm) return;

        EditorUtility.DisplayProgressBar("Firebase Sync", "Đang đồng bộ danh sách tướng lên Firestore...", 0.5f);

        HeroConfigRepository.Instance.SaveAllHeroConfigs(
            configList,
            onSuccess: () =>
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("Thành Công", $"Đã đồng bộ thành công {configList.Count} tướng lên Cloud Firestore collection 'HeroConfigs'!", "Tuyệt vời");
                Debug.Log($"<color=green><b>[HeroConfigSyncEditor] Đồng bộ thành công {configList.Count} HeroConfig lên Firestore!</b></color>");
            },
            onFailure: error =>
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("Lỗi Đồng Bộ", $"Không thể đồng bộ lên Firestore:\n{error}", "Đóng");
                Debug.LogError($"[HeroConfigSyncEditor] Lỗi đồng bộ: {error}");
            }
        );
    }

    [MenuItem("Tools/Firebase/🔍 Xem Danh Sách Tướng Trên Firestore (Console)", false, 101)]
    public static void FetchAllHeroConfigsPreview()
    {
        Debug.Log("[HeroConfigSyncEditor] Đang lấy danh sách HeroConfigs từ Firestore...");
        HeroConfigRepository.Instance.GetAllHeroConfigs(
            onSuccess: list =>
            {
                Debug.Log($"<color=cyan><b>[HeroConfigSyncEditor] Firestore trả về {list.Count} tướng:</b></color>");
                foreach (var h in list)
                {
                    Debug.Log($" • ID: {h.HeroId} | Name: {h.HeroName} | Rarity: {h.Rarity} | HP: {h.BaseHp} (+{h.HpGrowthPerLevel}/lv) | ATK: {h.BaseAtk} (+{h.AtkGrowthPerLevel}/lv) | DEF: {h.BaseDef} (+{h.DefGrowthPerLevel}/lv) | SPD: {h.BaseSpeed} | CRIT: {h.BaseCritRate}%");
                }
            },
            onFailure: error =>
            {
                Debug.LogError($"[HeroConfigSyncEditor] Lấy danh sách thất bại: {error}");
            }
        );
    }
}
#endif
