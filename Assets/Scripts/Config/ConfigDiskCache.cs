using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// [Cache] Lưu và nạp bộ cấu hình tĩnh (<c>HeroConfigs</c>, <c>ItemConfigs</c>, <c>HeroSkillConfigs</c>)
/// xuống ổ đĩa theo <c>ConfigVersion</c> từ <c>GameInfo/Information</c> để giảm lượt đọc Firestore mỗi lần mở game.
/// </summary>
public static class ConfigDiskCache
{
    private const int CacheSchemaVersion = 1;
    private const string CacheFileName = "vov_system_configs_cache_v1.json";

    [Serializable]
    private class ConfigDiskCacheBundle
    {
        public int schemaVersion = CacheSchemaVersion;
        public int configVersion;
        public long savedAtUtcSeconds;
        public List<CachedHeroDto> heroes = new List<CachedHeroDto>();
        public List<CachedItemDto> items = new List<CachedItemDto>();
        public List<CachedSkillDto> skills = new List<CachedSkillDto>();
    }

    [Serializable]
    private class CachedHeroDto
    {
        public string heroId;
        public string heroName;
        public int rarity;
        public int role;
        public float baseHp;
        public float hpGrowthPerLevel;
        public float baseAtk;
        public float atkGrowthPerLevel;
        public float baseDef;
        public float defGrowthPerLevel;
        public float baseSpeed;
        public float baseCritRate;
        public float baseCritDamage;
        public float maxRage;
        public float baseDodgeRate;
        public float baseParryRate;

        public static CachedHeroDto From(HeroConfigData src)
        {
            return new CachedHeroDto
            {
                heroId = src.HeroId ?? "",
                heroName = src.HeroName ?? "",
                rarity = (int)src.Rarity,
                role = (int)src.Role,
                baseHp = src.BaseHp,
                hpGrowthPerLevel = src.HpGrowthPerLevel,
                baseAtk = src.BaseAtk,
                atkGrowthPerLevel = src.AtkGrowthPerLevel,
                baseDef = src.BaseDef,
                defGrowthPerLevel = src.DefGrowthPerLevel,
                baseSpeed = src.BaseSpeed,
                baseCritRate = src.BaseCritRate,
                baseCritDamage = src.BaseCritDamage,
                maxRage = src.MaxRage,
                baseDodgeRate = src.BaseDodgeRate,
                baseParryRate = src.BaseParryRate,
            };
        }

        public HeroConfigData ToModel()
        {
            return new HeroConfigData
            {
                HeroId = heroId ?? "",
                HeroName = heroName ?? "",
                Rarity = (HeroRarity)rarity,
                Role = (HeroRole)role,
                BaseHp = baseHp,
                HpGrowthPerLevel = hpGrowthPerLevel,
                BaseAtk = baseAtk,
                AtkGrowthPerLevel = atkGrowthPerLevel,
                BaseDef = baseDef,
                DefGrowthPerLevel = defGrowthPerLevel,
                BaseSpeed = baseSpeed,
                BaseCritRate = baseCritRate,
                BaseCritDamage = baseCritDamage,
                MaxRage = maxRage,
                BaseDodgeRate = baseDodgeRate,
                BaseParryRate = baseParryRate,
            };
        }
    }

    [Serializable]
    private class CachedItemDto
    {
        public string itemId;
        public string itemName;
        public string description;
        public int type;
        public int rarity;
        public int maxStack;
        public string dropLocationHint;
        public int consumableType;
        public int effectValue;
        public int slot;
        public string setId;
        public string targetHeroId;
        public int requiredShardsToSummon;
        public double bonusHp;
        public double bonusAtk;
        public double bonusDef;
        public double bonusSpeed;
        public double bonusCritRate;
        public double bonusCritDamage;
        public double bonusDodgeRate;
        public double bonusParryRate;
        public string updatedBy;

        public static CachedItemDto From(ItemConfigData src)
        {
            return new CachedItemDto
            {
                itemId = src.ItemId ?? "",
                itemName = src.ItemName ?? "",
                description = src.Description ?? "",
                type = src.Type,
                rarity = src.Rarity,
                maxStack = src.MaxStack,
                dropLocationHint = src.DropLocationHint ?? "",
                consumableType = src.ConsumableType,
                effectValue = src.EffectValue,
                slot = src.Slot,
                setId = src.SetId ?? "",
                targetHeroId = src.TargetHeroId ?? "",
                requiredShardsToSummon = src.RequiredShardsToSummon,
                bonusHp = src.BonusHp,
                bonusAtk = src.BonusAtk,
                bonusDef = src.BonusDef,
                bonusSpeed = src.BonusSpeed,
                bonusCritRate = src.BonusCritRate,
                bonusCritDamage = src.BonusCritDamage,
                bonusDodgeRate = src.BonusDodgeRate,
                bonusParryRate = src.BonusParryRate,
                updatedBy = src.UpdatedBy ?? "",
            };
        }

        public ItemConfigData ToModel()
        {
            return new ItemConfigData
            {
                ItemId = itemId ?? "",
                ItemName = itemName ?? "",
                Description = description ?? "",
                Type = type,
                Rarity = rarity,
                MaxStack = maxStack,
                DropLocationHint = dropLocationHint ?? "",
                ConsumableType = consumableType,
                EffectValue = effectValue,
                Slot = slot,
                SetId = setId ?? "",
                TargetHeroId = targetHeroId ?? "",
                RequiredShardsToSummon = requiredShardsToSummon,
                BonusHp = bonusHp,
                BonusAtk = bonusAtk,
                BonusDef = bonusDef,
                BonusSpeed = bonusSpeed,
                BonusCritRate = bonusCritRate,
                BonusCritDamage = bonusCritDamage,
                BonusDodgeRate = bonusDodgeRate,
                BonusParryRate = bonusParryRate,
                UpdatedBy = updatedBy ?? "",
            };
        }
    }

    [Serializable]
    private class CachedSkillItemDto
    {
        public string name;
        public string type;
        public string desc;
    }

    [Serializable]
    private class CachedSkillDto
    {
        public string heroId;
        public string heroName;
        public string title;
        public string birthday;
        public string height;
        public string weight;
        public string cv;
        public string image;
        public string lore;
        public string quote;
        public string releaseVersion;
        public string status;
        public long updatedAt;
        public List<CachedSkillItemDto> skills = new List<CachedSkillItemDto>();

        public static CachedSkillDto From(HeroSkillConfigData src)
        {
            var dto = new CachedSkillDto
            {
                heroId = src.HeroId ?? "",
                heroName = src.HeroName ?? "",
                title = src.Title ?? "",
                birthday = src.Birthday ?? "",
                height = src.Height ?? "",
                weight = src.Weight ?? "",
                cv = src.Cv ?? "",
                image = src.Image ?? "",
                lore = src.Lore ?? "",
                quote = src.Quote ?? "",
                releaseVersion = src.ReleaseVersion ?? "",
                status = src.Status ?? "",
                updatedAt = src.UpdatedAt,
                skills = new List<CachedSkillItemDto>(),
            };

            if (src.Skills != null && src.Skills.Count > 0)
            {
                for (int i = 0; i < src.Skills.Count; i++)
                {
                    var it = src.Skills[i];
                    if (it == null) continue;
                    dto.skills.Add(new CachedSkillItemDto
                    {
                        name = it.name ?? "",
                        type = it.type ?? "",
                        desc = it.desc ?? "",
                    });
                }
            }
            else
            {
                AddFallbackSkill(dto.skills, src.NormalAttack?.SkillName, src.NormalAttack?.SkillType, src.NormalAttack?.Description, "Đòn Đánh Thường");
                AddFallbackSkill(dto.skills, src.ActiveSkill?.SkillName, src.ActiveSkill?.SkillType, src.ActiveSkill?.Description, "Chiến Kỹ");
                AddFallbackSkill(dto.skills, src.UltimateSkill?.SkillName, src.UltimateSkill?.SkillType, src.UltimateSkill?.Description, "Tuyệt Kỹ");
                AddFallbackSkill(dto.skills, src.PassiveSkill?.PassiveName, src.PassiveSkill?.SkillType, src.PassiveSkill?.Description, "Nội Tại");
            }

            return dto;
        }

        private static void AddFallbackSkill(
            List<CachedSkillItemDto> list,
            string sName,
            string sType,
            string sDesc,
            string defaultType)
        {
            if (string.IsNullOrEmpty(sName) && string.IsNullOrEmpty(sDesc)) return;
            list.Add(new CachedSkillItemDto
            {
                name = sName ?? "",
                type = !string.IsNullOrEmpty(sType) ? sType : defaultType,
                desc = sDesc ?? "",
            });
        }

        public HeroSkillConfigData ToModel()
        {
            var skillList = new List<object>();
            if (skills != null)
            {
                for (int i = 0; i < skills.Count; i++)
                {
                    var s = skills[i];
                    if (s == null) continue;
                    skillList.Add(new Dictionary<string, object>
                    {
                        { "name", s.name ?? "" },
                        { "type", s.type ?? "" },
                        { "desc", s.desc ?? "" },
                    });
                }
            }

            var dict = new Dictionary<string, object>
            {
                { "HeroId", heroId ?? "" },
                { "HeroName", heroName ?? "" },
                { "Title", title ?? "" },
                { "Birthday", birthday ?? "" },
                { "Height", height ?? "" },
                { "Weight", weight ?? "" },
                { "Cv", cv ?? "" },
                { "Image", image ?? "" },
                { "Lore", lore ?? "" },
                { "Quote", quote ?? "" },
                { "ReleaseVersion", releaseVersion ?? "" },
                { "Status", status ?? "" },
                { "UpdatedAt", updatedAt },
                { "Skills", skillList },
            };

            return HeroSkillConfigData.FromDictionary(dict, heroId ?? "");
        }
    }

    private static string GetCacheFilePath()
    {
        return Path.Combine(Application.persistentDataPath, CacheFileName);
    }

    /// <summary>
    /// Đọc bộ cấu hình từ file cache cục bộ nếu khớp <paramref name="expectedConfigVersion"/>.
    /// </summary>
    public static bool TryLoadValidBundle(
        int expectedConfigVersion,
        out List<HeroConfigData> heroes,
        out List<ItemConfigData> items,
        out List<HeroSkillConfigData> skills)
    {
        heroes = null;
        items = null;
        skills = null;

        if (expectedConfigVersion <= 0) return false;

        try
        {
            string path = GetCacheFilePath();
            if (!File.Exists(path)) return false;

            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return false;

            var bundle = JsonUtility.FromJson<ConfigDiskCacheBundle>(json);
            if (bundle == null ||
                bundle.schemaVersion != CacheSchemaVersion ||
                bundle.configVersion != expectedConfigVersion ||
                bundle.heroes == null || bundle.heroes.Count == 0 ||
                bundle.items == null || bundle.items.Count == 0 ||
                bundle.skills == null || bundle.skills.Count == 0)
            {
                return false;
            }

            var heroList = new List<HeroConfigData>(bundle.heroes.Count);
            for (int i = 0; i < bundle.heroes.Count; i++)
            {
                var h = bundle.heroes[i];
                if (h != null && !string.IsNullOrWhiteSpace(h.heroId))
                {
                    heroList.Add(h.ToModel());
                }
            }

            var itemList = new List<ItemConfigData>(bundle.items.Count);
            for (int i = 0; i < bundle.items.Count; i++)
            {
                var it = bundle.items[i];
                if (it != null && !string.IsNullOrWhiteSpace(it.itemId))
                {
                    itemList.Add(it.ToModel());
                }
            }

            var skillList = new List<HeroSkillConfigData>(bundle.skills.Count);
            for (int i = 0; i < bundle.skills.Count; i++)
            {
                var sk = bundle.skills[i];
                if (sk != null && !string.IsNullOrWhiteSpace(sk.heroId))
                {
                    var model = sk.ToModel();
                    if (model != null) skillList.Add(model);
                }
            }

            if (heroList.Count == 0 || itemList.Count == 0 || skillList.Count == 0)
            {
                return false;
            }

            heroes = heroList;
            items = itemList;
            skills = skillList;
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[ConfigDiskCache] Không thể đọc cache cấu hình ({ex.Message}). Sẽ tải lại từ Firestore.");
            return false;
        }
    }

    /// <summary>
    /// Lưu bộ cấu hình từ Firestore xuống đĩa gắn với <paramref name="configVersion"/>.
    /// </summary>
    public static void SaveBundle(
        int configVersion,
        IEnumerable<HeroConfigData> heroes,
        IEnumerable<ItemConfigData> items,
        IEnumerable<HeroSkillConfigData> skills)
    {
        if (configVersion <= 0) return;

        try
        {
            var bundle = new ConfigDiskCacheBundle
            {
                schemaVersion = CacheSchemaVersion,
                configVersion = configVersion,
                savedAtUtcSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                heroes = new List<CachedHeroDto>(),
                items = new List<CachedItemDto>(),
                skills = new List<CachedSkillDto>(),
            };

            var seenHeroes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (heroes != null)
            {
                foreach (var h in heroes)
                {
                    if (h == null || string.IsNullOrWhiteSpace(h.HeroId)) continue;
                    string key = h.HeroId.Trim();
                    if (seenHeroes.Add(key))
                    {
                        bundle.heroes.Add(CachedHeroDto.From(h));
                    }
                }
            }

            var seenItems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (items != null)
            {
                foreach (var it in items)
                {
                    if (it == null || string.IsNullOrWhiteSpace(it.ItemId)) continue;
                    string key = it.ItemId.Trim();
                    if (seenItems.Add(key))
                    {
                        bundle.items.Add(CachedItemDto.From(it));
                    }
                }
            }

            var seenSkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (skills != null)
            {
                foreach (var sk in skills)
                {
                    if (sk == null || string.IsNullOrWhiteSpace(sk.HeroId)) continue;
                    string key = sk.HeroId.Trim();
                    if (seenSkills.Add(key))
                    {
                        bundle.skills.Add(CachedSkillDto.From(sk));
                    }
                }
            }

            if (bundle.heroes.Count == 0 || bundle.items.Count == 0 || bundle.skills.Count == 0)
            {
                return;
            }

            string path = GetCacheFilePath();
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, JsonUtility.ToJson(bundle));
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[ConfigDiskCache] Không thể lưu cache cấu hình: {ex.Message}");
        }
    }

    /// <summary>
    /// Xóa file cache cấu hình cục bộ.
    /// </summary>
    public static void ClearCache()
    {
        try
        {
            string path = GetCacheFilePath();
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[ConfigDiskCache] Không thể xóa cache: {ex.Message}");
        }
    }
}
