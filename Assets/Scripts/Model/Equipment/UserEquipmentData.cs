using System;
using System.Collections.Generic;
using Firebase.Firestore;

/// <summary>
/// Một dòng chỉ số roll ngẫu nhiên (MainStat hoặc SubStat) trên từng món trang bị.
/// </summary>
[Serializable]
[FirestoreData]
public class EquipmentStatRoll
{
    [FirestoreProperty] public int StatType { get; set; } = 0;
    [FirestoreProperty] public float BaseValue { get; set; } = 0f;
    [FirestoreProperty] public float Value { get; set; } = 0f;
    [FirestoreProperty] public int UpgradeCount { get; set; } = 0;

    public EquipStatType TypeEnum => EquipStatUtil.IsValid(StatType) ? (EquipStatType)StatType : EquipStatType.None;

    public EquipmentStatRoll Clone()
    {
        return new EquipmentStatRoll
        {
            StatType = StatType,
            BaseValue = BaseValue,
            Value = Value,
            UpgradeCount = UpgradeCount
        };
    }

    public static EquipmentStatRoll FromDictionary(IDictionary<string, object> dict)
    {
        if (dict == null) return null;
        var roll = new EquipmentStatRoll();
        if (dict.TryGetValue("StatType", out var st) && st != null) roll.StatType = Convert.ToInt32(st);
        if (dict.TryGetValue("BaseValue", out var bv) && bv != null) roll.BaseValue = Convert.ToSingle(bv);
        if (dict.TryGetValue("Value", out var v) && v != null) roll.Value = Convert.ToSingle(v);
        if (dict.TryGetValue("UpgradeCount", out var uc) && uc != null) roll.UpgradeCount = Convert.ToInt32(uc);
        return roll;
    }
}

/// <summary>
/// [Model] Một thực thể trang bị động mà người chơi sở hữu (Users/{uid}/UserData/Equipments/{equipUid}).
/// Rarity, MainStat và SubStats được roll ngẫu nhiên từ Server và lưu trực tiếp trên thực thể này.
/// </summary>
[Serializable]
[FirestoreData]
public class UserEquipmentData
{
    [FirestoreProperty] public string EquipUid { get; set; } = "";
    [FirestoreProperty] public string TemplateId { get; set; } = "";
    [FirestoreProperty] public int Slot { get; set; } = 0;
    [FirestoreProperty] public int Rarity { get; set; } = 0;
    [FirestoreProperty] public int EnhanceLevel { get; set; } = 0;
    [FirestoreProperty] public string EquippedHeroId { get; set; } = "";
    [FirestoreProperty] public bool IsLocked { get; set; } = false;
    [FirestoreProperty] public string SetId { get; set; } = "";
    [FirestoreProperty] public long CreatedAt { get; set; } = 0;
    [FirestoreProperty] public EquipmentStatRoll MainStat { get; set; } = null;
    [FirestoreProperty] public List<EquipmentStatRoll> SubStats { get; set; } = new List<EquipmentStatRoll>();

    public UserEquipmentData() { }

    public bool IsEquipped => !string.IsNullOrEmpty(EquippedHeroId);
    public bool IsDynamic => MainStat != null && EquipStatUtil.IsValid(MainStat.StatType);

    public UserEquipmentData Clone()
    {
        var copy = new UserEquipmentData
        {
            EquipUid = EquipUid,
            TemplateId = TemplateId,
            Slot = Slot,
            Rarity = Rarity,
            EnhanceLevel = EnhanceLevel,
            EquippedHeroId = EquippedHeroId,
            IsLocked = IsLocked,
            SetId = SetId,
            CreatedAt = CreatedAt,
            MainStat = MainStat != null ? MainStat.Clone() : null,
            SubStats = new List<EquipmentStatRoll>()
        };
        if (SubStats != null)
        {
            foreach (var s in SubStats)
            {
                if (s != null) copy.SubStats.Add(s.Clone());
            }
        }
        return copy;
    }

    public static UserEquipmentData FromDictionary(string equipUid, IDictionary<string, object> dict)
    {
        var e = new UserEquipmentData { EquipUid = equipUid ?? "" };
        if (dict == null) return e;

        if (dict.TryGetValue("EquipUid", out var uid) && uid != null && uid.ToString().Length > 0) e.EquipUid = uid.ToString();
        if (dict.TryGetValue("TemplateId", out var t) && t != null) e.TemplateId = t.ToString();
        if (dict.TryGetValue("Slot", out var s) && s != null) e.Slot = Convert.ToInt32(s);
        if (dict.TryGetValue("Rarity", out var r) && r != null) e.Rarity = Convert.ToInt32(r);
        if (dict.TryGetValue("EnhanceLevel", out var l) && l != null) e.EnhanceLevel = Convert.ToInt32(l);
        if (dict.TryGetValue("EquippedHeroId", out var h) && h != null) e.EquippedHeroId = h.ToString();
        if (dict.TryGetValue("IsLocked", out var lk) && lk != null) e.IsLocked = Convert.ToBoolean(lk);
        if (dict.TryGetValue("SetId", out var sid) && sid != null) e.SetId = sid.ToString();
        if (dict.TryGetValue("CreatedAt", out var c) && c != null) e.CreatedAt = Convert.ToInt64(c);

        if (dict.TryGetValue("MainStat", out var msObj) && msObj is IDictionary<string, object> msDict)
        {
            e.MainStat = EquipmentStatRoll.FromDictionary(msDict);
        }

        if (dict.TryGetValue("SubStats", out var ssObj) && ssObj is IEnumerable<object> ssList)
        {
            e.SubStats = new List<EquipmentStatRoll>();
            foreach (var item in ssList)
            {
                if (item is IDictionary<string, object> subDict)
                {
                    var parsed = EquipmentStatRoll.FromDictionary(subDict);
                    if (parsed != null) e.SubStats.Add(parsed);
                }
            }
        }

        return e;
    }
}
