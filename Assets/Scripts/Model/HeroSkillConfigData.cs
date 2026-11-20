using System;
using System.Collections.Generic;
using Firebase.Firestore;
using UnityEngine;

/// <summary>
/// [Model / DTO] Dữ liệu thông tin hồ sơ & bộ kỹ năng của Tướng lưu trên Cloud Firestore
/// tại đường dẫn: "HeroConfigs/{heroId}/Profile/info".
/// <para>
/// Cấu trúc trên Firestore:
/// - Birthday: string (VD: "14/02")
/// - Height: string (VD: "165")
/// - Weight: string (VD: "48")
/// - HeroId: string (VD: "hero_hitomi")
/// - HeroName: string (VD: "Hitomi")
/// - Image: string (URL Cloudflare R2)
/// - Lore: string
/// - Quote: string
/// - ReleaseVersion: string
/// - Status: string (VD: "Active")
/// - Title: string
/// - UpdatedAt: long
/// - Cv: string (tùy chọn, không hiển thị bắt buộc trên UI)
/// - Skills: Array/List gồm các phần tử Map { name, type, desc }
/// </para>
/// </summary>
[FirestoreData]
[Serializable]
public class HeroSkillConfigData
{
    [FirestoreProperty] public string HeroId { get; set; } = "";
    [FirestoreProperty] public string HeroName { get; set; } = "";
    [FirestoreProperty] public string Title { get; set; } = "";
    [FirestoreProperty] public string Birthday { get; set; } = "";
    [FirestoreProperty] public string Height { get; set; } = "";
    [FirestoreProperty] public string Weight { get; set; } = "";
    [FirestoreProperty] public string Cv { get; set; } = "";
    [FirestoreProperty] public string Image { get; set; } = "";
    [FirestoreProperty] public string Lore { get; set; } = "";
    [FirestoreProperty] public string Quote { get; set; } = "";
    [FirestoreProperty] public string ReleaseVersion { get; set; } = "";
    [FirestoreProperty] public string Status { get; set; } = "";
    [FirestoreProperty] public long UpdatedAt { get; set; } = 0;

    /// <summary>
    /// Danh sách kỹ năng đọc từ mảng "Skills" trong document "HeroConfigs/{heroId}/Profile/info".
    /// Mỗi phần tử gồm: { name, type, desc }.
    /// </summary>
    [FirestoreProperty] public List<HeroSkillInfoItem> Skills { get; set; } = new List<HeroSkillInfoItem>();

    // Các trường ánh xạ tiện ích tương ứng với 4 ô kỹ năng của Tướng
    public SkillEntryData NormalAttack { get; set; }
    public SkillEntryData ActiveSkill { get; set; }
    public SkillEntryData UltimateSkill { get; set; }
    public PassiveEntryData PassiveSkill { get; set; }

    public HeroSkillConfigData() { }

    /// <summary>
    /// Chuyển đổi từ ScriptableObject <see cref="HeroSkillConfig"/> sang cấu trúc "HeroConfigs/{heroId}/Profile/info".
    /// </summary>
    public static HeroSkillConfigData FromHeroSkillConfig(HeroSkillConfig config, string heroName = "")
    {
        if (config == null) return null;

        var data = new HeroSkillConfigData
        {
            HeroId        = config.HeroId ?? "",
            HeroName      = heroName ?? "",
            Skills        = new List<HeroSkillInfoItem>(),
            NormalAttack  = SkillEntryData.FromSkillConfigEntry(config.NormalAttack, "Đòn Đánh Thường"),
            ActiveSkill   = SkillEntryData.FromSkillConfigEntry(config.ActiveSkill, "Chiến Kỹ"),
            UltimateSkill = SkillEntryData.FromSkillConfigEntry(config.UltimateSkill, "Tuyệt Kỹ"),
            PassiveSkill  = PassiveEntryData.FromPassiveConfigEntry(config.PassiveSkill, "Nội Tại")
        };

        data.Skills.Add(new HeroSkillInfoItem
        {
            name = data.NormalAttack.SkillName,
            type = !string.IsNullOrEmpty(data.NormalAttack.SkillType) ? data.NormalAttack.SkillType : "Đòn Đánh Thường",
            desc = data.NormalAttack.Description
        });

        data.Skills.Add(new HeroSkillInfoItem
        {
            name = data.ActiveSkill.SkillName,
            type = !string.IsNullOrEmpty(data.ActiveSkill.SkillType) ? data.ActiveSkill.SkillType : "Chiến Kỹ",
            desc = data.ActiveSkill.Description
        });

        data.Skills.Add(new HeroSkillInfoItem
        {
            name = data.UltimateSkill.SkillName,
            type = !string.IsNullOrEmpty(data.UltimateSkill.SkillType) ? data.UltimateSkill.SkillType : "Tuyệt Kỹ",
            desc = data.UltimateSkill.Description
        });

        data.Skills.Add(new HeroSkillInfoItem
        {
            name = data.PassiveSkill.PassiveName,
            type = !string.IsNullOrEmpty(data.PassiveSkill.SkillType) ? data.PassiveSkill.SkillType : "Nội Tại",
            desc = data.PassiveSkill.Description
        });

        return data;
    }

    /// <summary>
    /// Chuyển đổi Firestore DocumentSnapshot ("HeroConfigs/{heroId}/Profile/info") thành HeroSkillConfigData.
    /// </summary>
    public static HeroSkillConfigData FromSnapshot(DocumentSnapshot snap, string fallbackHeroId = "")
    {
        if (snap == null || !snap.Exists) return null;
        string docHeroId = !string.IsNullOrEmpty(fallbackHeroId) ? fallbackHeroId : snap.Id;
        return FromDictionary(snap.ToDictionary(), docHeroId);
    }

    /// <summary>
    /// Chuyển đổi Dictionary từ document "HeroConfigs/{heroId}/Profile/info" thành HeroSkillConfigData.
    /// Đọc mảng "Skills" [{ name, type, desc }] và ánh xạ vào 4 kỹ năng: Đánh thường, Chiến kỹ, Tuyệt kỹ, Nội tại.
    /// </summary>
    public static HeroSkillConfigData FromDictionary(IDictionary<string, object> data, string fallbackHeroId = "")
    {
        if (data == null) return null;

        string resolvedHeroId = fallbackHeroId;
        if (data.TryGetValue("HeroId", out object hId) && hId != null && !string.IsNullOrWhiteSpace(hId.ToString()))
        {
            resolvedHeroId = hId.ToString().Trim();
        }

        var result = new HeroSkillConfigData
        {
            HeroId = resolvedHeroId,
            Skills = new List<HeroSkillInfoItem>()
        };

        result.HeroName       = TryReadString(data, "HeroName", "heroName", "Name", "name");
        result.Title          = TryReadString(data, "Title", "title");
        result.Birthday       = TryReadString(data, "Birthday", "birthday");
        result.Height         = TryReadString(data, "Height", "height");
        result.Weight         = TryReadString(data, "Weight", "weight");
        result.Cv             = TryReadString(data, "Cv", "cv", "CV");
        result.Image          = TryReadString(data, "Image", "image");
        result.Lore           = TryReadString(data, "Lore", "lore");
        result.Quote          = TryReadString(data, "Quote", "quote");
        result.ReleaseVersion = TryReadString(data, "ReleaseVersion", "releaseVersion");
        result.Status         = TryReadString(data, "Status", "status");
        if (data.TryGetValue("UpdatedAt", out object updObj) || data.TryGetValue("updatedAt", out updObj))
        {
            result.UpdatedAt = ParseLong(updObj, 0L);
        }

        // 1. Đọc mảng "Skills" chuẩn từ "HeroConfigs/{heroId}/Profile/info"
        //    Mỗi phần tử: { desc: "...", name: "...", type: "Đòn Đánh Thường" | "Chiến Kỹ" | "Tuyệt Kỹ" | "Nội Tại" }
        if ((data.TryGetValue("Skills", out object skillsObj) || data.TryGetValue("skills", out skillsObj)) &&
            skillsObj is System.Collections.IEnumerable skillsEnumerable &&
            !(skillsObj is string) && !(skillsObj is IDictionary<string, object>))
        {
            foreach (object item in skillsEnumerable)
            {
                if (item is IDictionary<string, object> skillMap)
                {
                    var infoItem = HeroSkillInfoItem.FromDictionary(skillMap);
                    if (infoItem != null)
                    {
                        result.Skills.Add(infoItem);
                    }
                }
            }
        }

        // Ánh xạ các phần tử trong mảng Skills sang 4 vị trí kỹ năng (ưu tiên khớp theo trường "type", fallback theo thứ tự index)
        if (result.Skills.Count > 0)
        {
            for (int i = 0; i < result.Skills.Count; i++)
            {
                var item = result.Skills[i];
                if (item == null) continue;

                int slotIdx = ResolveSkillSlotIndex(item.type, i);
                AssignSkillToSlot(result, item, slotIdx);
            }
        }

        // 2. Hỗ trợ thêm cấu trúc Map dự phòng (NormalAttack, ActiveSkill, UltimateSkill, PassiveSkill) nếu có
        if (result.NormalAttack == null && data.TryGetValue("NormalAttack", out object normalObj) && normalObj is IDictionary<string, object> normalMap)
        {
            result.NormalAttack = SkillEntryData.FromDictionary(normalMap);
        }
        if (result.ActiveSkill == null && data.TryGetValue("ActiveSkill", out object activeObj) && activeObj is IDictionary<string, object> activeMap)
        {
            result.ActiveSkill = SkillEntryData.FromDictionary(activeMap);
        }
        if (result.UltimateSkill == null && data.TryGetValue("UltimateSkill", out object ultObj) && ultObj is IDictionary<string, object> ultMap)
        {
            result.UltimateSkill = SkillEntryData.FromDictionary(ultMap);
        }
        if (result.PassiveSkill == null && data.TryGetValue("PassiveSkill", out object passiveObj) && passiveObj is IDictionary<string, object> passiveMap)
        {
            result.PassiveSkill = PassiveEntryData.FromDictionary(passiveMap);
        }

        bool hasAnyProfileData = result.Skills.Count > 0 ||
                                 result.NormalAttack != null ||
                                 result.ActiveSkill != null ||
                                 result.UltimateSkill != null ||
                                 result.PassiveSkill != null ||
                                 !string.IsNullOrEmpty(result.Lore) ||
                                 !string.IsNullOrEmpty(result.Quote) ||
                                 !string.IsNullOrEmpty(result.Birthday) ||
                                 !string.IsNullOrEmpty(result.Height) ||
                                 !string.IsNullOrEmpty(result.Weight) ||
                                 !string.IsNullOrEmpty(result.Title) ||
                                 !string.IsNullOrEmpty(result.ReleaseVersion) ||
                                 !string.IsNullOrEmpty(result.Status) ||
                                 !string.IsNullOrEmpty(result.HeroName);

        return hasAnyProfileData ? result : null;
    }

    public string GetFormattedHeight() => FormatMeasure(Height, "cm");
    public string GetFormattedWeight() => FormatMeasure(Weight, "kg");

    private static string FormatMeasure(string rawValue, string defaultUnit)
    {
        if (string.IsNullOrWhiteSpace(rawValue)) return "";
        string trimmed = rawValue.Trim();
        return float.TryParse(trimmed, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out _)
            ? $"{trimmed} {defaultUnit}"
            : trimmed;
    }

    private static string TryReadString(IDictionary<string, object> data, params string[] keys)
    {
        if (data == null || keys == null) return "";
        for (int i = 0; i < keys.Length; i++)
        {
            if (data.TryGetValue(keys[i], out object val) && val != null)
            {
                return val.ToString();
            }
        }
        return "";
    }

    /// <summary>
    /// Lấy phần tử kỹ năng từ mảng Skills ứng với slot (0: Đánh thường, 1: Chiến kỹ, 2: Tuyệt kỹ, 3: Nội tại).
    /// Ưu tiên khớp theo trường "type", fallback theo chỉ số thứ tự.
    /// </summary>
    public HeroSkillInfoItem GetSkillForSlot(int slotIndex)
    {
        if (Skills == null || Skills.Count == 0 || slotIndex < 0 || slotIndex > 3) return null;

        for (int i = 0; i < Skills.Count; i++)
        {
            var item = Skills[i];
            if (item == null) continue;
            if (ResolveSkillSlotIndex(item.type, i) == slotIndex)
            {
                return item;
            }
        }

        return slotIndex < Skills.Count ? Skills[slotIndex] : null;
    }

    /// <summary>
    /// Xác định vị trí slot (0..3) từ chuỗi "type" trên Firestore (VD: "Đòn Đánh Thường", "Chiến Kỹ", "Tuyệt Kỹ", "Nội Tại").
    /// Nếu không nhận diện được type thì dùng fallbackIndex.
    /// </summary>
    public static int ResolveSkillSlotIndex(string rawType, int fallbackIndex)
    {
        if (!string.IsNullOrWhiteSpace(rawType))
        {
            string norm = rawType.Trim().ToLowerInvariant();
            if (norm.Contains("thường") || norm.Contains("thuong") || norm.Contains("normal") || norm.Contains("cơ bản") || norm.Contains("co ban"))
                return 0;
            if (norm.Contains("chiến") || norm.Contains("chien") || norm.Contains("active") || norm.Contains("chủ động") || norm.Contains("đặc biệt"))
                return 1;
            if (norm.Contains("tuyệt") || norm.Contains("tuyet") || norm.Contains("ultimate") || norm.Contains("nộ") || norm.Contains("ult"))
                return 2;
            if (norm.Contains("nội tại") || norm.Contains("noi tai") || norm.Contains("passive"))
                return 3;
        }
        return fallbackIndex;
    }

    private static void AssignSkillToSlot(HeroSkillConfigData target, HeroSkillInfoItem item, int slotIdx)
    {
        if (target == null || item == null) return;

        switch (slotIdx)
        {
            case 0:
                if (target.NormalAttack == null)
                {
                    target.NormalAttack = new SkillEntryData
                    {
                        SkillName   = item.name,
                        SkillType   = !string.IsNullOrEmpty(item.type) ? item.type : "Đòn Đánh Thường",
                        Description = item.desc
                    };
                }
                break;
            case 1:
                if (target.ActiveSkill == null)
                {
                    target.ActiveSkill = new SkillEntryData
                    {
                        SkillName   = item.name,
                        SkillType   = !string.IsNullOrEmpty(item.type) ? item.type : "Chiến Kỹ",
                        Description = item.desc
                    };
                }
                break;
            case 2:
                if (target.UltimateSkill == null)
                {
                    target.UltimateSkill = new SkillEntryData
                    {
                        SkillName   = item.name,
                        SkillType   = !string.IsNullOrEmpty(item.type) ? item.type : "Tuyệt Kỹ",
                        Description = item.desc
                    };
                }
                break;
            case 3:
                if (target.PassiveSkill == null)
                {
                    target.PassiveSkill = new PassiveEntryData
                    {
                        PassiveName = item.name,
                        SkillType   = !string.IsNullOrEmpty(item.type) ? item.type : "Nội Tại",
                        Description = item.desc
                    };
                }
                break;
        }
    }

    /// <summary>
    /// Đóng gói dữ liệu theo đúng cấu trúc "HeroConfigs/{heroId}/Profile/info" trên Firestore.
    /// Chỉ ghi mảng "Skills" [{ name, type, desc }] và HeroId (dùng MergeAll để không ghi đè mất Lore, Quote, Image, Cv trên Web).
    /// </summary>
    public Dictionary<string, object> ToFirestoreDictionary()
    {
        var skillsArray = new List<Dictionary<string, object>>();

        if (Skills != null && Skills.Count > 0)
        {
            for (int i = 0; i < Skills.Count; i++)
            {
                if (Skills[i] != null)
                {
                    skillsArray.Add(Skills[i].ToFirestoreDictionary());
                }
            }
        }
        else
        {
            if (NormalAttack != null)
            {
                skillsArray.Add(new Dictionary<string, object>
                {
                    { "name", NormalAttack.SkillName ?? "" },
                    { "type", !string.IsNullOrEmpty(NormalAttack.SkillType) ? NormalAttack.SkillType : "Đòn Đánh Thường" },
                    { "desc", NormalAttack.Description ?? "" }
                });
            }
            if (ActiveSkill != null)
            {
                skillsArray.Add(new Dictionary<string, object>
                {
                    { "name", ActiveSkill.SkillName ?? "" },
                    { "type", !string.IsNullOrEmpty(ActiveSkill.SkillType) ? ActiveSkill.SkillType : "Chiến Kỹ" },
                    { "desc", ActiveSkill.Description ?? "" }
                });
            }
            if (UltimateSkill != null)
            {
                skillsArray.Add(new Dictionary<string, object>
                {
                    { "name", UltimateSkill.SkillName ?? "" },
                    { "type", !string.IsNullOrEmpty(UltimateSkill.SkillType) ? UltimateSkill.SkillType : "Tuyệt Kỹ" },
                    { "desc", UltimateSkill.Description ?? "" }
                });
            }
            if (PassiveSkill != null)
            {
                skillsArray.Add(new Dictionary<string, object>
                {
                    { "name", PassiveSkill.PassiveName ?? "" },
                    { "type", !string.IsNullOrEmpty(PassiveSkill.SkillType) ? PassiveSkill.SkillType : "Nội Tại" },
                    { "desc", PassiveSkill.Description ?? "" }
                });
            }
        }

        var dict = new Dictionary<string, object>
        {
            { "HeroId", HeroId ?? "" },
            { "Skills", skillsArray }
        };

        if (!string.IsNullOrEmpty(HeroName))
        {
            dict["HeroName"] = HeroName;
        }

        return dict;
    }

    internal static float ParseFloat(object obj, float fallback = 0f)
    {
        if (obj == null) return fallback;
        if (obj is float f) return f;
        if (obj is double d) return (float)d;
        if (obj is long l) return (float)l;
        if (obj is int i) return (float)i;
        if (float.TryParse(obj.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out float parsed))
            return parsed;
        return fallback;
    }

    internal static int ParseInt(object obj, int fallback = 0)
    {
        if (obj == null) return fallback;
        if (obj is int i) return i;
        if (obj is long l) return (int)l;
        if (obj is double d) return Mathf.RoundToInt((float)d);
        if (obj is float f) return Mathf.RoundToInt(f);
        if (int.TryParse(obj.ToString(), out int parsed))
            return parsed;
        return fallback;
    }

    internal static bool ParseBool(object obj, bool fallback = false)
    {
        if (obj == null) return fallback;
        if (obj is bool b) return b;
        if (bool.TryParse(obj.ToString(), out bool parsed)) return parsed;
        return fallback;
    }

    internal static long ParseLong(object obj, long fallback = 0L)
    {
        if (obj == null) return fallback;
        if (obj is long l) return l;
        if (obj is int i) return i;
        if (obj is double d) return (long)d;
        if (obj is float f) return (long)f;
        if (long.TryParse(obj.ToString(), out long parsed)) return parsed;
        return fallback;
    }
}

/// <summary>
/// [Model / DTO] Một phần tử kỹ năng trong mảng "Skills" của document "HeroConfigs/{heroId}/Profile/info".
/// Khớp 100% với schema trên Firestore: { desc: "Test nè", name: "Test", type: "Đòn Đánh Thường" }.
/// </summary>
[FirestoreData]
[Serializable]
public class HeroSkillInfoItem
{
    [FirestoreProperty("name")] public string name { get; set; } = "";
    [FirestoreProperty("type")] public string type { get; set; } = "";
    [FirestoreProperty("desc")] public string desc { get; set; } = "";

    public HeroSkillInfoItem() { }

    public static HeroSkillInfoItem FromDictionary(IDictionary<string, object> map)
    {
        if (map == null) return null;
        var item = new HeroSkillInfoItem();

        if (map.TryGetValue("name", out object n) && n != null) item.name = n.ToString();
        else if (map.TryGetValue("Name", out object n2) && n2 != null) item.name = n2.ToString();
        else if (map.TryGetValue("SkillName", out object n3) && n3 != null) item.name = n3.ToString();

        if (map.TryGetValue("type", out object t) && t != null) item.type = t.ToString();
        else if (map.TryGetValue("Type", out object t2) && t2 != null) item.type = t2.ToString();
        else if (map.TryGetValue("SkillType", out object t3) && t3 != null) item.type = t3.ToString();

        if (map.TryGetValue("desc", out object d) && d != null) item.desc = d.ToString();
        else if (map.TryGetValue("Desc", out object d2) && d2 != null) item.desc = d2.ToString();
        else if (map.TryGetValue("description", out object d3) && d3 != null) item.desc = d3.ToString();
        else if (map.TryGetValue("Description", out object d4) && d4 != null) item.desc = d4.ToString();

        return item;
    }

    public Dictionary<string, object> ToFirestoreDictionary()
    {
        return new Dictionary<string, object>
        {
            { "name", name ?? "" },
            { "type", type ?? "" },
            { "desc", desc ?? "" }
        };
    }
}

/// <summary>
/// [Model / DTO] Thông tin cấu hình của 1 kỹ năng chủ động (Đánh thường / Chiến kỹ / Tuyệt kỹ).
/// </summary>
[FirestoreData]
[Serializable]
public class SkillEntryData
{
    [FirestoreProperty] public string SkillId { get; set; } = "";
    [FirestoreProperty] public string SkillName { get; set; } = "";
    [FirestoreProperty] public string SkillType { get; set; } = "";
    [FirestoreProperty] public string Description { get; set; } = "";
    [FirestoreProperty] public string AnimationTrigger { get; set; } = "Attack";
    [FirestoreProperty] public int MovementType { get; set; } = (int)SkillMovementType.AutoByTargetScope;
    [FirestoreProperty] public float MoveUpDistanceOffset { get; set; } = 0f;
    [FirestoreProperty] public bool AllowFreeTargeting { get; set; } = false;
    [FirestoreProperty] public float HealMultiplier { get; set; } = 0f;
    [FirestoreProperty] public float BonusCritDamage { get; set; } = 0f;
    [FirestoreProperty] public int SkillPointDelta { get; set; } = 0;
    [FirestoreProperty] public float RageGain { get; set; } = 25f;
    [FirestoreProperty] public float RageCost { get; set; } = 0f;
    [FirestoreProperty] public float RageGivenToTarget { get; set; } = 15f;
    [FirestoreProperty] public List<SkillHitEntryData> Hits { get; set; } = new List<SkillHitEntryData>();

    public SkillEntryData() { }

    public static SkillEntryData FromSkillConfigEntry(SkillConfigEntry entry, string defaultType = "")
    {
        if (entry == null) return new SkillEntryData { SkillType = defaultType };

        var dto = new SkillEntryData
        {
            SkillId              = entry.skillId ?? "",
            SkillName            = entry.skillName ?? "",
            SkillType            = !string.IsNullOrEmpty(entry.skillType) ? entry.skillType : defaultType,
            Description          = entry.description ?? "",
            AnimationTrigger     = string.IsNullOrEmpty(entry.animationTrigger) ? "Attack" : entry.animationTrigger,
            MovementType         = (int)entry.movementType,
            MoveUpDistanceOffset = entry.moveUpDistanceOffset,
            AllowFreeTargeting   = entry.allowFreeTargeting,
            HealMultiplier       = entry.healMultiplier,
            BonusCritDamage      = entry.bonusCritDamage,
            SkillPointDelta      = entry.skillPointDelta,
            RageGain             = entry.rageGain,
            RageCost             = entry.rageCost,
            RageGivenToTarget    = entry.rageGivenToTarget,
            Hits                 = new List<SkillHitEntryData>()
        };

        if (entry.hits != null)
        {
            for (int i = 0; i < entry.hits.Count; i++)
            {
                var h = entry.hits[i];
                if (h == null) continue;
                dto.Hits.Add(SkillHitEntryData.FromSkillHitEntry(h));
            }
        }

        return dto;
    }

    public static SkillEntryData FromDictionary(IDictionary<string, object> map)
    {
        var dto = new SkillEntryData();
        if (map == null) return dto;

        if (map.TryGetValue("SkillId", out object sId) && sId != null) dto.SkillId = sId.ToString();
        else if (map.TryGetValue("skillId", out object sId2) && sId2 != null) dto.SkillId = sId2.ToString();

        if (map.TryGetValue("SkillName", out object sName) && sName != null) dto.SkillName = sName.ToString();
        else if (map.TryGetValue("skillName", out object sName2) && sName2 != null) dto.SkillName = sName2.ToString();
        else if (map.TryGetValue("name", out object sName3) && sName3 != null) dto.SkillName = sName3.ToString();

        if (map.TryGetValue("SkillType", out object sType) && sType != null) dto.SkillType = sType.ToString();
        else if (map.TryGetValue("type", out object sType2) && sType2 != null) dto.SkillType = sType2.ToString();

        if (map.TryGetValue("Description", out object desc) && desc != null) dto.Description = desc.ToString();
        else if (map.TryGetValue("description", out object desc2) && desc2 != null) dto.Description = desc2.ToString();
        else if (map.TryGetValue("desc", out object desc3) && desc3 != null) dto.Description = desc3.ToString();

        if (map.TryGetValue("AnimationTrigger", out object trig) && trig != null) dto.AnimationTrigger = trig.ToString();
        else if (map.TryGetValue("animationTrigger", out object trig2) && trig2 != null) dto.AnimationTrigger = trig2.ToString();

        if (map.TryGetValue("MovementType", out object mv) && mv != null)
        {
            if (Enum.TryParse<SkillMovementType>(mv.ToString(), true, out var parsedMv))
                dto.MovementType = (int)parsedMv;
            else
                dto.MovementType = HeroSkillConfigData.ParseInt(mv, 0);
        }

        if (map.TryGetValue("MoveUpDistanceOffset", out object offset)) dto.MoveUpDistanceOffset = HeroSkillConfigData.ParseFloat(offset, 0f);
        if (map.TryGetValue("AllowFreeTargeting", out object freeT)) dto.AllowFreeTargeting = HeroSkillConfigData.ParseBool(freeT, false);
        if (map.TryGetValue("HealMultiplier", out object healM)) dto.HealMultiplier = HeroSkillConfigData.ParseFloat(healM, 0f);
        if (map.TryGetValue("BonusCritDamage", out object bcd)) dto.BonusCritDamage = HeroSkillConfigData.ParseFloat(bcd, 0f);
        if (map.TryGetValue("SkillPointDelta", out object sp)) dto.SkillPointDelta = HeroSkillConfigData.ParseInt(sp, 0);
        if (map.TryGetValue("RageGain", out object rg)) dto.RageGain = HeroSkillConfigData.ParseFloat(rg, 25f);
        if (map.TryGetValue("RageCost", out object rc)) dto.RageCost = HeroSkillConfigData.ParseFloat(rc, 0f);
        if (map.TryGetValue("RageGivenToTarget", out object rgt)) dto.RageGivenToTarget = HeroSkillConfigData.ParseFloat(rgt, 15f);

        if (map.TryGetValue("Hits", out object hitsObj) && hitsObj is System.Collections.IEnumerable hitsList)
        {
            foreach (object item in hitsList)
            {
                if (item is IDictionary<string, object> hitMap)
                {
                    dto.Hits.Add(SkillHitEntryData.FromDictionary(hitMap));
                }
            }
        }

        return dto;
    }
}

/// <summary>
/// [Model / DTO] Thông tin cấu hình của 1 thức đánh (Hit) trong kỹ năng.
/// </summary>
[FirestoreData]
[Serializable]
public class SkillHitEntryData
{
    [FirestoreProperty] public string HitName { get; set; } = "Thức 1";
    [FirestoreProperty] public int TargetScope { get; set; } = (int)global::TargetScope.SingleEnemy;
    [FirestoreProperty] public float DamageMultiplier { get; set; } = 1.0f;
    [FirestoreProperty] public float BonusCritRate { get; set; } = 0f;

    public SkillHitEntryData() { }

    public static SkillHitEntryData FromSkillHitEntry(SkillHitEntry hit)
    {
        if (hit == null) return new SkillHitEntryData();
        return new SkillHitEntryData
        {
            HitName          = hit.hitName ?? "Thức 1",
            TargetScope      = (int)hit.targetScope,
            DamageMultiplier = hit.damageMultiplier,
            BonusCritRate    = hit.bonusCritRate
        };
    }

    public static SkillHitEntryData FromDictionary(IDictionary<string, object> map)
    {
        var dto = new SkillHitEntryData();
        if (map == null) return dto;

        if (map.TryGetValue("HitName", out object hName) && hName != null) dto.HitName = hName.ToString();
        else if (map.TryGetValue("hitName", out object hName2) && hName2 != null) dto.HitName = hName2.ToString();

        if (map.TryGetValue("TargetScope", out object ts) && ts != null)
        {
            if (Enum.TryParse<global::TargetScope>(ts.ToString(), true, out var parsedTs))
                dto.TargetScope = (int)parsedTs;
            else
                dto.TargetScope = HeroSkillConfigData.ParseInt(ts, 0);
        }

        if (map.TryGetValue("DamageMultiplier", out object dm)) dto.DamageMultiplier = HeroSkillConfigData.ParseFloat(dm, 1.0f);
        if (map.TryGetValue("BonusCritRate", out object bcr)) dto.BonusCritRate = HeroSkillConfigData.ParseFloat(bcr, 0f);

        return dto;
    }
}

/// <summary>
/// [Model / DTO] Thông tin cấu hình Nội tại (Passive Skill) của Tướng.
/// </summary>
[FirestoreData]
[Serializable]
public class PassiveEntryData
{
    [FirestoreProperty] public string PassiveId { get; set; } = "";
    [FirestoreProperty] public string PassiveName { get; set; } = "";
    [FirestoreProperty] public string SkillType { get; set; } = "Nội Tại";
    [FirestoreProperty] public string Description { get; set; } = "";

    public PassiveEntryData() { }

    public static PassiveEntryData FromPassiveConfigEntry(PassiveConfigEntry entry, string defaultType = "Nội Tại")
    {
        if (entry == null) return new PassiveEntryData { SkillType = defaultType };
        return new PassiveEntryData
        {
            PassiveId   = entry.passiveId ?? "",
            PassiveName = entry.passiveName ?? "",
            SkillType   = !string.IsNullOrEmpty(entry.skillType) ? entry.skillType : defaultType,
            Description = entry.description ?? ""
        };
    }

    public static PassiveEntryData FromDictionary(IDictionary<string, object> map)
    {
        var dto = new PassiveEntryData();
        if (map == null) return dto;

        if (map.TryGetValue("PassiveId", out object pId) && pId != null) dto.PassiveId = pId.ToString();
        else if (map.TryGetValue("passiveId", out object pId2) && pId2 != null) dto.PassiveId = pId2.ToString();

        if (map.TryGetValue("PassiveName", out object pName) && pName != null) dto.PassiveName = pName.ToString();
        else if (map.TryGetValue("passiveName", out object pName2) && pName2 != null) dto.PassiveName = pName2.ToString();
        else if (map.TryGetValue("name", out object pName3) && pName3 != null) dto.PassiveName = pName3.ToString();

        if (map.TryGetValue("SkillType", out object sType) && sType != null) dto.SkillType = sType.ToString();
        else if (map.TryGetValue("type", out object sType2) && sType2 != null) dto.SkillType = sType2.ToString();

        if (map.TryGetValue("Description", out object desc) && desc != null) dto.Description = desc.ToString();
        else if (map.TryGetValue("description", out object desc2) && desc2 != null) dto.Description = desc2.ToString();
        else if (map.TryGetValue("desc", out object desc3) && desc3 != null) dto.Description = desc3.ToString();

        return dto;
    }
}
