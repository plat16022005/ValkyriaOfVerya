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

        // Ưu tiên kiểm tra qua HeroSkill config nếu heroId trong stats là default
        string skillHeroId = stats.HeroSkillConfig != null ? stats.HeroSkillConfig.HeroId : "";
        if (!string.IsNullOrEmpty(skillHeroId))
        {
            var serviceBySkill = Create(skillHeroId, stats.HeroName);
            if (!(serviceBySkill is DefaultHeroSkillService))
            {
                return serviceBySkill;
            }
        }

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

        // Nhận diện Mika qua ID ("2", "hero_mika", "mika") hoặc Tên ("mika")
        if (idKey == "2" || idKey == "hero_mika" || idKey == "mika" || nameKey == "mika")
        {
            return new MikaSkillService();
        }

        // Nhận diện Irina qua ID ("3", "hero_irina", "irina") hoặc Tên ("irina")
        if (idKey == "3" || idKey == "hero_irina" || idKey == "irina" || nameKey == "irina")
        {
            return new IrinaSkillService();
        }

        // Nhận diện Yuki qua ID ("4", "hero_yuki", "yuki") hoặc Tên ("yuki")
        if (idKey == "4" || idKey == "hero_yuki" || idKey == "yuki" || nameKey == "yuki")
        {
            return new YukiSkillService();
        }

        // Nhận diện Neve qua ID ("5", "hero_neve", "neve") hoặc Tên ("neve")
        if (idKey == "5" || idKey == "hero_neve" || idKey == "neve" || nameKey == "neve")
        {
            return new NeveSkillService();
        }

        // Nhận diện Ayu qua ID ("6", "hero_ayu", "ayu") hoặc Tên ("ayu")
        if (idKey == "6" || idKey == "hero_ayu" || idKey == "ayu" || nameKey == "ayu")
        {
            return new AyuSkillService();
        }

        // Nhận diện Setsuna qua ID ("7", "hero_setsuna", "setsuna") hoặc Tên ("setsuna")
        if (idKey == "7" || idKey == "hero_setsuna" || idKey == "setsuna" || nameKey == "setsuna")
        {
            return new SetsunaSkillService();
        }

        // Nhận diện Yuuha qua ID ("8", "hero_yuuha", "yuuha") hoặc Tên ("yuuha")
        if (idKey == "8" || idKey == "hero_yuuha" || idKey == "yuuha" || nameKey == "yuuha" || nameKey.Contains("yuuha"))
        {
            return new YuuhaSkillService();
        }

        return new DefaultHeroSkillService();
    }
}
