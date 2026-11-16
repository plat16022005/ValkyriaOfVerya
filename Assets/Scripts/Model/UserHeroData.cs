using System;
using System.Collections.Generic;
using Firebase.Firestore;

/// <summary>
/// [Model] Dữ liệu động của một Tướng mà người chơi sở hữu (lưu trên Database / Firestore / Savefile).
/// Đồng bộ trực tiếp với Singleton PlayerDataManager.Instance.Heroes.
/// </summary>
[Serializable]
[FirestoreData]
public class UserHeroData
{
    /// <summary>Mã định danh của Tướng (liên kết với <see cref="HeroStats.HeroId"/>).</summary>
    [FirestoreProperty] public string HeroId { get; set; } = "";

    /// <summary>Cấp độ hiện tại của Tướng.</summary>
    [FirestoreProperty] public int Level { get; set; } = 1;

    /// <summary>Số sao / Cấp thăng phẩm của Tướng.</summary>
    [FirestoreProperty] public int Star { get; set; } = 1;

    /// <summary>Điểm kinh nghiệm hiện tại của Tướng.</summary>
    [FirestoreProperty] public int Exp { get; set; } = 0;

    /// <summary>Cấp độ các kỹ năng [Skill1, Skill2, Ultimate].</summary>
    [FirestoreProperty] public List<int> SkillLvs { get; set; } = new List<int> { 1, 1, 1 };

    /// <summary>Danh sách ID trang bị tướng đang mang.</summary>
    [FirestoreProperty] public List<string> EquippedItemIds { get; set; } = new List<string>();

    public UserHeroData() { }

    public UserHeroData(string heroId, int level = 1, int star = 1, int exp = 0)
    {
        HeroId = heroId ?? "";
        Level = Math.Max(1, level);
        Star = Math.Max(1, star);
        Exp = Math.Max(0, exp);
        SkillLvs = new List<int> { 1, 1, 1 };
        EquippedItemIds = new List<string>();
    }

    public static UserHeroData FromDictionary(string heroId, IDictionary<string, object> dict)
    {
        var entry = new UserHeroData { HeroId = heroId };
        if (dict == null) return entry;

        if (dict.TryGetValue("Level", out var lv) && lv != null) entry.Level = Convert.ToInt32(lv);
        if (dict.TryGetValue("Star", out var st) && st != null) entry.Star = Convert.ToInt32(st);
        if (dict.TryGetValue("Exp", out var exp) && exp != null) entry.Exp = Convert.ToInt32(exp);

        if (dict.TryGetValue("SkillLvs", out var sk) && sk is IEnumerable<object> skList)
        {
            entry.SkillLvs = new List<int>();
            foreach (var item in skList) entry.SkillLvs.Add(Convert.ToInt32(item));
        }

        if (dict.TryGetValue("EquippedItemIds", out var eq) && eq is IEnumerable<object> eqList)
        {
            entry.EquippedItemIds = new List<string>();
            foreach (var item in eqList) entry.EquippedItemIds.Add(item.ToString());
        }

        return entry;
    }
}
