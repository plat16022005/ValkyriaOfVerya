using System;
using UnityEngine;

/// <summary>
/// [DTO / Mapping] Cấu hình ánh xạ giữa Hero ID, ScriptableObject chỉ số (HeroStats) và Prefab mô hình 3D (Character Prefab).
/// Giúp hệ thống tự động tìm và sinh nhân vật 3D tương ứng khi đọc dữ liệu đội hình lưu trữ của người chơi.
/// </summary>
[Serializable]
public class HeroPrefabMapping
{
    [Tooltip("Mã định danh Tướng (VD: hero_hitomi, hero_ayu, hero_irina, hero_mika)")]
    public string heroId = "hero_default";

    [Tooltip("Tên hiển thị gợi nhớ (tùy chọn)")]
    public string displayName = "Hero";

    [Tooltip("ScriptableObject chứa chỉ số và cấu hình kỹ năng")]
    public HeroStats heroStats;

    [Tooltip("Prefab nhân vật 3D chứa Animator (lấy từ Assets/Prefabs/Characters)")]
    public GameObject characterPrefab;

    public bool IsMatch(string queryId)
    {
        if (string.IsNullOrEmpty(queryId)) return false;

        string cleanQuery = queryId.Trim().ToLower();
        string cleanHeroId = !string.IsNullOrEmpty(heroId) ? heroId.Trim().ToLower() : "";
        string cleanDisplayName = !string.IsNullOrEmpty(displayName) ? displayName.Trim().ToLower() : "";

        // Khớp tuyệt đối hoặc tương đối
        if (cleanHeroId == cleanQuery || cleanDisplayName == cleanQuery) return true;

        // Bỏ tiền tố "hero_" để so sánh (VD: "hero_hitomi" khớp với "hitomi")
        string strippedHeroId = cleanHeroId.StartsWith("hero_") ? cleanHeroId.Substring(5) : cleanHeroId;
        string strippedQuery = cleanQuery.StartsWith("hero_") ? cleanQuery.Substring(5) : cleanQuery;

        if (strippedHeroId == strippedQuery) return true;

        // Khớp theo tên của HeroStats asset nếu có
        if (heroStats != null)
        {
            if (heroStats.HeroId.Equals(cleanQuery, StringComparison.OrdinalIgnoreCase) ||
                heroStats.HeroName.Equals(cleanQuery, StringComparison.OrdinalIgnoreCase) ||
                heroStats.name.Equals(cleanQuery, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        // Khớp theo tên của Prefab nếu có
        if (characterPrefab != null && characterPrefab.name.Equals(cleanQuery, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }
}
