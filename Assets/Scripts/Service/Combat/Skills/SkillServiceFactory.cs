using System;
using UnityEngine;

/// <summary>
/// [Factory] Cấp phát Service logic kỹ năng tương ứng với từng HeroId hoặc HeroName.
/// </summary>
public static class SkillServiceFactory
{
    public static ISkillService Create(HeroStats stats)
    {
        if (stats == null) return new DefaultHeroSkillService();
        return Create(stats.HeroId, stats.HeroName);
    }

    public static ISkillService Create(string heroId, string heroName = "")
    {
        string idKey = !string.IsNullOrEmpty(heroId) ? heroId.ToLower().Trim() : "";
        string nameKey = !string.IsNullOrEmpty(heroName) ? heroName.ToLower().Trim() : "";

        // Nhận diện Hitomi qua ID ("1", "hero_hitomi", "hitomi") hoặc Tên ("hitomi")
        if (idKey == "1" || idKey == "hero_hitomi" || idKey == "hitomi" || nameKey == "hitomi")
        {
            return new HitomiSkillService();
        }

        return new DefaultHeroSkillService();
    }
}
