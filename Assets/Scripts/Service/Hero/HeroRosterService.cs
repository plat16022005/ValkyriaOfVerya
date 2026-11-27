using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Service] Xử lý nghiệp vụ danh sách Tướng người chơi sở hữu (Clean Architecture / MVC).
/// <para>
/// Trách nhiệm:
/// 1. Đọc danh sách Tướng đã lưu trong bộ nhớ máy chủ (PlayerDataManager.Instance.Heroes).
/// 2. Liên kết thông số động (Level, Star) với cấu hình tĩnh (HeroStats) từ SystemConfigManager.
/// 3. Tính toán chính xác Lực chiến (Combat Power) và chuẩn hóa dữ liệu hiển thị cho UI.
/// </para>
/// </summary>
public class HeroRosterService
{
    private static HeroRosterService instance;
    public static HeroRosterService Instance => instance ??= new HeroRosterService();

    /// <summary>
    /// Lấy toàn bộ danh sách Tướng người chơi sở hữu đã được đóng gói đầy đủ thông tin hiển thị.
    /// </summary>
    public List<HeroDisplayData> GetOwnedHeroes()
    {
        var resultList = new List<HeroDisplayData>();

        var playerMgr = PlayerDataManager.Instance;
        var heroesDoc = playerMgr != null ? playerMgr.Heroes : null;
        var ownedDict = heroesDoc != null ? heroesDoc.Heroes : null;

        if (ownedDict != null && ownedDict.Count > 0)
        {
            foreach (var kvp in ownedDict)
            {
                var entry = kvp.Value;
                if (entry == null) continue;

                var displayData = BuildDisplayData(entry);
                if (displayData != null)
                {
                    resultList.Add(displayData);
                }
            }
        }

        // Failsafe: Nếu chưa có tướng nào (VD: test trực tiếp trong Editor), tạo mặc định Hitomi tân thủ
        if (resultList.Count == 0)
        {
            var fallbackEntry = new UserHeroData("hero_hitomi", 1, 1);
            var fallbackData = BuildDisplayData(fallbackEntry);
            if (fallbackData != null)
            {
                resultList.Add(fallbackData);
            }
        }

        return resultList;
    }

    /// <summary>
    /// Xây dựng đối tượng HeroDisplayData từ dữ liệu UserHeroData.
    /// </summary>
    public HeroDisplayData BuildDisplayData(UserHeroData entry)
    {
        if (entry == null) return null;

        string heroId = entry.HeroId;
        HeroStats stats = null;

        // 1. Tìm cấu hình tĩnh từ PlayerDataManager / SystemConfigManager
        if (PlayerDataManager.Instance != null)
        {
            stats = PlayerDataManager.Instance.ResolveHeroStats(heroId);
        }
        else if (SystemConfigManager.Instance != null)
        {
            stats = SystemConfigManager.Instance.GetHeroStats(heroId);
        }

        // Fallback: Tìm ScriptableObject từ Resources hoặc AssetDatabase nếu chưa nạp SystemConfigManager
        if (stats == null)
        {
            string cleanName = heroId.Replace("hero_", "");
            stats = CombatResourceCache.GetHeroStats($"Hero/{cleanName}") 
                 ?? CombatResourceCache.GetHeroStats($"Hero/{heroId}");
#if UNITY_EDITOR
            if (stats == null)
            {
                string capName = char.ToUpper(cleanName[0]) + cleanName.Substring(1);
                stats = UnityEditor.AssetDatabase.LoadAssetAtPath<HeroStats>($"Assets/DataObject/Hero/{capName}.asset")
                     ?? UnityEditor.AssetDatabase.LoadAssetAtPath<HeroStats>($"Assets/DataObject/Hero/{cleanName}.asset");
            }
#endif
        }

        string heroName = stats != null ? stats.HeroName : FormatDefaultHeroName(heroId);
        HeroRarity rarity = stats != null ? stats.Rarity : HeroRarity.SSR;
        HeroRole roleType = stats != null ? stats.Role : DetermineHeroRoleEnum(heroId);
        Sprite avatar = stats != null ? (stats.AvatarImage != null ? stats.AvatarImage : stats.Avatar) : null;
        Sprite fullBody = stats != null ? stats.FullBodyImage : null;
        string role = roleType.ToDisplayName();

        // 2. Tính toán Lực chiến (Combat Power) chuẩn hóa toàn game
        long cp = 1000;
        if (PlayerDataManager.Instance != null)
        {
            cp = PlayerDataManager.Instance.GetHeroCombatPower(heroId);
        }
        else if (stats != null)
        {
            var runtime = HeroStatService.CreateRuntimeStats(stats, entry);
            cp = (long)(runtime.MaxHp * 0.2f + runtime.Atk * 5f + runtime.Def * 3f + runtime.Speed * 15f);
        }

        return new HeroDisplayData
        {
            HeroId = heroId,
            HeroName = heroName,
            Level = Mathf.Max(1, entry.Level),
            Star = Mathf.Max(1, entry.Star),
            Quality = HeroQualityConfig.ClampQuality(entry.Quality),
            CombatPower = cp,
            Rarity = rarity,
            RoleType = roleType,
            Role = role,
            Avatar = avatar,
            FullBodyImage = fullBody,
            PlayerEntry = entry,
            ConfigStats = stats
        };
    }

    /// <summary>
    /// Fallback đoán vai trò theo ID tướng nếu dữ liệu cấu hình chưa được nạp.
    /// </summary>
    public static HeroRole DetermineHeroRoleEnum(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return HeroRole.Warrior;

        string clean = heroId.ToLower().Trim();
        if (clean.Contains("hitomi")) return HeroRole.Mage;
        if (clean.Contains("ayu")) return HeroRole.Archer;
        if (clean.Contains("mika")) return HeroRole.Tank;
        if (clean.Contains("irina")) return HeroRole.Assassin;
        if (clean.Contains("neve")) return HeroRole.Warrior;
        if (clean.Contains("setsuna")) return HeroRole.Warrior;
        if (clean.Contains("yuki")) return HeroRole.Mage;
        if (clean.Contains("yuuha")) return HeroRole.Support;

        return HeroRole.Warrior;
    }

    /// <summary>
    /// Xác định vai trò / chức nghiệp chiến thuật của Tướng dạng chuỗi.
    /// </summary>
    public static string DetermineHeroRole(string heroId)
    {
        return DetermineHeroRoleEnum(heroId).ToDisplayName();
    }

    private static string FormatDefaultHeroName(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return "Valkyrie";
        string name = heroId.Replace("hero_", "").Replace("_", " ");
        if (name.Length > 0)
        {
            return char.ToUpper(name[0]) + name.Substring(1);
        }
        return name;
    }
}

