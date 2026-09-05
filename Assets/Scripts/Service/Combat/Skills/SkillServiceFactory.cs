using System;
using UnityEngine;

/// <summary>
/// [Factory] Cấp phát Service logic kỹ năng tương ứng với từng HeroId.
/// </summary>
public static class SkillServiceFactory
{
    public static ISkillService Create(string heroId)
    {
        if (string.IsNullOrEmpty(heroId))
        {
            return new DefaultHeroSkillService();
        }

        switch (heroId.ToLower().Trim())
        {
            case "hero_hitomi":
            case "hitomi":
                return new HitomiSkillService();

            default:
                return new DefaultHeroSkillService();
        }
    }
}
