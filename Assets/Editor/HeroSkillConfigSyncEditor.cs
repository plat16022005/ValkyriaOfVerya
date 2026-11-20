#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Editor Utility] Công cụ đồng bộ và kiểm tra thông tin bộ kỹ năng nhân vật từ thư mục
/// Assets/DataObject/Skill lên Cloud Firestore tại đường dẫn:
/// "HeroConfigs/{heroId}/Profile/info" (trường mảng "Skills": [{ name, type, desc }]).
/// </summary>
public static class HeroSkillConfigSyncEditor
{
    private const string SKILLS_PATH = "Assets/DataObject/Skill";

    [MenuItem("Tools/Valkyria/Firebase/⚡ Sync All HeroSkillConfigs to Firestore (HeroConfigs/{id}/Profile/info)", false, 120)]
    [MenuItem("Tools/Firebase/⚡ Sync All HeroSkillConfigs to Firestore (HeroConfigs/{id}/Profile/info)", false, 120)]
    public static void SyncAllHeroSkillConfigsToFirestore()
    {
        string[] guids = AssetDatabase.FindAssets("t:HeroSkillConfig", new[] { SKILLS_PATH });
        if (guids == null || guids.Length == 0)
        {
            guids = AssetDatabase.FindAssets("t:HeroSkillConfig");
        }

        if (guids == null || guids.Length == 0)
        {
            EditorUtility.DisplayDialog("Thông báo", $"Không tìm thấy ScriptableObject HeroSkillConfig nào trong {SKILLS_PATH}!", "OK");
            return;
        }

        List<HeroSkillConfigData> configList = new List<HeroSkillConfigData>();
        string summary = "";

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            HeroSkillConfig skillSO = AssetDatabase.LoadAssetAtPath<HeroSkillConfig>(path);
            if (skillSO == null || string.IsNullOrEmpty(skillSO.HeroId)) continue;

            HeroSkillConfigData config = HeroSkillConfigData.FromHeroSkillConfig(skillSO);
            configList.Add(config);

            string normalName = config.NormalAttack != null ? config.NormalAttack.SkillName : "-";
            string activeName = config.ActiveSkill != null ? config.ActiveSkill.SkillName : "-";
            string ultName = config.UltimateSkill != null ? config.UltimateSkill.SkillName : "-";
            string passiveName = config.PassiveSkill != null ? config.PassiveSkill.PassiveName : "-";

            summary += $"- [HeroConfigs/{config.HeroId}/Profile/info] Thường: {normalName} | Chiến kỹ: {activeName} | Tuyệt kỹ: {ultName} | Nội tại: {passiveName}\n";
        }

        if (configList.Count == 0)
        {
            EditorUtility.DisplayDialog("Thông báo", "Không có HeroSkillConfig hợp lệ (thiếu HeroId) để đồng bộ.", "OK");
            return;
        }

        bool confirm = EditorUtility.DisplayDialog(
            "Xác nhận Đồng Bộ Kỹ Năng lên HeroConfigs/{heroId}/Profile/info",
            $"Tìm thấy {configList.Count} bộ Kỹ năng Tướng trong {SKILLS_PATH}:\n\n{summary}\nBạn có muốn cập nhật mảng 'Skills' [{{\"name\", \"type\", \"desc\"}}] lên 'HeroConfigs/{{heroId}}/Profile/info' trên Firestore không? (Giữ nguyên Lore, Quote, Image, Cv)",
            "Đồng Bộ Ngay",
            "Hủy"
        );

        if (!confirm) return;

        EditorUtility.DisplayProgressBar("Firebase Sync", "Đang đồng bộ Skills vào HeroConfigs/{heroId}/Profile/info...", 0.5f);

        HeroSkillConfigRepository.Instance.SaveAllHeroSkillConfigs(
            configList,
            onSuccess: () =>
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog(
                    "Thành Công",
                    $"Đã đồng bộ thành công {configList.Count} bộ kỹ năng tướng vào 'HeroConfigs/{{heroId}}/Profile/info' trên Cloud Firestore!",
                    "Tuyệt vời"
                );
                Debug.Log($"<color=green><b>[HeroSkillConfigSyncEditor] Đồng bộ thành công {configList.Count} bộ kỹ năng vào HeroConfigs/{{heroId}}/Profile/info!</b></color>");
            },
            onFailure: error =>
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("Lỗi Đồng Bộ", $"Không thể đồng bộ lên Firestore:\n{error}", "Đóng");
                Debug.LogError($"[HeroSkillConfigSyncEditor] Lỗi đồng bộ: {error}");
            }
        );
    }

    [MenuItem("Tools/Valkyria/Firebase/🔍 Xem Danh Sách Skill Trên Firestore (HeroConfigs/{id}/Profile/info)", false, 121)]
    [MenuItem("Tools/Firebase/🔍 Xem Danh Sách Skill Trên Firestore (HeroConfigs/{id}/Profile/info)", false, 121)]
    public static void FetchAllHeroSkillConfigsPreview()
    {
        Debug.Log("[HeroSkillConfigSyncEditor] Đang đọc HeroConfigs/{heroId}/Profile/info từ Firestore Master (default)...");
        HeroSkillConfigRepository.Instance.GetAllHeroSkillConfigs(
            onSuccess: list =>
            {
                Debug.Log($"<color=cyan><b>[HeroSkillConfigSyncEditor] Firestore trả về {list.Count} document 'HeroConfigs/{{heroId}}/Profile/info':</b></color>");
                foreach (var sk in list)
                {
                    string skillsLog = "";
                    if (sk.Skills != null)
                    {
                        for (int i = 0; i < sk.Skills.Count; i++)
                        {
                            var item = sk.Skills[i];
                            if (item == null) continue;
                            skillsLog += $"   [{i}] ({item.type}) {item.name}: {item.desc}\n";
                        }
                    }
                    string hHeight = sk.GetFormattedHeight();
                    string hWeight = sk.GetFormattedWeight();
                    Debug.Log($" • HeroId: {sk.HeroId} ({sk.HeroName}) | Title: {sk.Title} | Birthday: {sk.Birthday} | Height: {hHeight} | Weight: {hWeight} | Ver: {sk.ReleaseVersion} ({sk.Status})\n   Quote: {sk.Quote}\n   Lore: {sk.Lore}\n{skillsLog}");
                }
            },
            onFailure: err =>
            {
                Debug.LogError($"[HeroSkillConfigSyncEditor] Lấy danh sách kỹ năng thất bại: {err}");
            }
        );
    }
}
#endif
