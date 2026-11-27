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

    /// <summary>Số sao hiện tại của Tướng (1 -> 5).</summary>
    [FirestoreProperty] public int Star { get; set; } = 1;

    /// <summary>Bậc phẩm chất đột phá của Tướng (0 = Thường .. 5 = Đỏ).</summary>
    [FirestoreProperty] public int Quality { get; set; } = 0;

    /// <summary>Điểm kinh nghiệm hiện tại của Tướng.</summary>
    [FirestoreProperty] public int Exp { get; set; } = 0;

    /// <summary>Cấp độ các kỹ năng [Skill1, Skill2, Ultimate].</summary>
    [FirestoreProperty] public List<int> SkillLvs { get; set; } = new List<int> { 1, 1, 1 };

    /// <summary>[Legacy] Danh sách ID trang bị kiểu cũ (không còn dùng cho chỉ số). Giữ để tương thích dữ liệu cũ.</summary>
    [FirestoreProperty] public List<string> EquippedItemIds { get; set; } = new List<string>();

    /// <summary>
    /// 6 ô trang bị: key = <see cref="EquipSlot"/> (1..6), value = EquipUid của món đang mặc.
    /// (Không gắn FirestoreProperty vì Firestore chỉ hỗ trợ key chuỗi - parse thủ công qua FromDictionary.)
    /// </summary>
    public Dictionary<int, string> EquippedSlots { get; set; } = new Dictionary<int, string>();

    public UserHeroData() { }

    public UserHeroData(string heroId, int level = 1, int star = 1, int exp = 0, int quality = 0)
    {
        HeroId = heroId ?? "";
        Level = Math.Max(1, level);
        Star = HeroStarConfig.ClampStar(star);
        Quality = Math.Clamp(quality, 0, HeroQualityConfig.MAX_QUALITY);
        Exp = Math.Max(0, exp);
        SkillLvs = new List<int> { 1, 1, 1 };
        EquippedItemIds = new List<string>();
        EquippedSlots = new Dictionary<int, string>();
    }

    /// <summary>Lấy EquipUid đang mặc ở một ô (rỗng nếu trống).</summary>
    public string GetEquippedUid(EquipSlot slot)
    {
        if (EquippedSlots == null) return "";
        return EquippedSlots.TryGetValue((int)slot, out var uid) && uid != null ? uid : "";
    }

    /// <summary>Gán (hoặc xóa nếu uid rỗng) trang bị ở một ô trong RAM.</summary>
    public void SetEquippedUid(EquipSlot slot, string uid)
    {
        if (EquippedSlots == null) EquippedSlots = new Dictionary<int, string>();
        if (string.IsNullOrEmpty(uid)) EquippedSlots.Remove((int)slot);
        else EquippedSlots[(int)slot] = uid;
    }

    /// <summary>Sao chép 6 ô trang bị (dùng cho tính chỉ số so sánh / xem trước).</summary>
    public Dictionary<int, string> CloneEquippedSlots()
    {
        return EquippedSlots != null
            ? new Dictionary<int, string>(EquippedSlots)
            : new Dictionary<int, string>();
    }

    /// <summary>Phân giải map { "1": uid, ... } từ Firestore/Cloud Function sang Dictionary int-key.</summary>
    public static Dictionary<int, string> ParseEquippedSlots(object raw)
    {
        var result = new Dictionary<int, string>();
        if (raw is IDictionary<string, object> map)
        {
            foreach (var kv in map)
            {
                if (kv.Value == null) continue;
                if (int.TryParse(kv.Key, out int slot) && EquipSlotUtil.IsValid(slot))
                {
                    string uid = kv.Value.ToString();
                    if (!string.IsNullOrEmpty(uid)) result[slot] = uid;
                }
            }
        }
        return result;
    }

    public static UserHeroData FromDictionary(string heroId, IDictionary<string, object> dict)
    {
        var entry = new UserHeroData { HeroId = heroId };
        if (dict == null) return entry;

        if (dict.TryGetValue("Level", out var lv) && lv != null) entry.Level = Convert.ToInt32(lv);
        if (dict.TryGetValue("Star", out var st) && st != null) entry.Star = HeroStarConfig.ClampStar(Convert.ToInt32(st));
        if (dict.TryGetValue("Quality", out var q) && q != null) entry.Quality = Math.Clamp(Convert.ToInt32(q), 0, HeroQualityConfig.MAX_QUALITY);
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

        if (dict.TryGetValue("EquippedSlots", out var slots))
        {
            entry.EquippedSlots = ParseEquippedSlots(slots);
        }

        return entry;
    }
}
