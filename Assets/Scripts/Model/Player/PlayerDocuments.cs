using System;
using System.Collections.Generic;
using Firebase.Firestore;
using UnityEngine;

// ====================================================================================
// CÁC DOCUMENT DỮ LIỆU NGƯỜI CHƠI TRÊN SERVER GAMEPLAY (Users/{userId}/UserData/{docId})
// Tham chiếu: firestore.server.rules & Docs/Firebase_Architecture_Blueprint.md
// ====================================================================================

#region 1. DOCUMENT: UserData/Profile
/// <summary>
/// [Model / Document] Hồ sơ nhân vật hiển thị của người chơi trong server hiện tại.
/// Path Firestore: Users/{userId}/UserData/Profile
/// Theo rule server: Công khai đọc cho mọi người chơi đã đăng nhập (phục vụ BXH, PvP, Bạn bè).
/// </summary>
[Serializable]
[FirestoreData]
public class PlayerProfileDocument
{
    [FirestoreProperty] public string InGameName { get; set; } = "Valkyrie";
    [FirestoreProperty] public int Level { get; set; } = 1;
    [FirestoreProperty] public int Exp { get; set; } = 0;
    [FirestoreProperty] public string AvatarId { get; set; } = "avatar_default";
    [FirestoreProperty] public string FrameId { get; set; } = "frame_default";
    [FirestoreProperty] public int RenameCount { get; set; } = 0;
    [FirestoreProperty] public long TotalCombatPower { get; set; } = 0;

    /// <summary>Chuỗi hiển thị Tổng lực chiến đã chuẩn hóa theo quy tắc K / M / B (VD: 25,480 | 1.25M)</summary>
    public string FormattedCombatPower => PlayerWalletDocument.FormatCurrency(TotalCombatPower);

    public PlayerProfileDocument() { }

    public PlayerProfileDocument(string name, string avatar = "avatar_default")
    {
        InGameName = name;
        Level = 1;
        Exp = 0;
        AvatarId = avatar;
        FrameId = "frame_default";
        RenameCount = 0;
        TotalCombatPower = 0;
    }

    public static PlayerProfileDocument FromDictionary(IDictionary<string, object> dict)
    {
        if (dict == null) return new PlayerProfileDocument();

        var doc = new PlayerProfileDocument();
        if (dict.TryGetValue("InGameName", out var name) && name != null) doc.InGameName = name.ToString();
        if (dict.TryGetValue("Level", out var lv) && lv != null) doc.Level = Convert.ToInt32(lv);
        if (dict.TryGetValue("Exp", out var exp) && exp != null) doc.Exp = Convert.ToInt32(exp);
        if (dict.TryGetValue("AvatarId", out var av) && av != null) doc.AvatarId = av.ToString();
        if (dict.TryGetValue("FrameId", out var fr) && fr != null) doc.FrameId = fr.ToString();
        if (dict.TryGetValue("RenameCount", out var rc) && rc != null) doc.RenameCount = Convert.ToInt32(rc);
        if (dict.TryGetValue("TotalCombatPower", out var cp) && cp != null) doc.TotalCombatPower = Convert.ToInt64(cp);
        return doc;
    }
}
#endregion

#region 2. DOCUMENT: UserData/Wallet
/// <summary>
/// [Model / Document] Tài sản tiền tệ và thể lực của người chơi trong server hiện tại.
/// Path Firestore: Users/{userId}/UserData/Wallet
/// Theo rule server: Chỉ chính chủ hoặc Admin/Manager mới có quyền đọc. Client KHÔNG được ghi trực tiếp.
/// </summary>
[Serializable]
[FirestoreData]
public class PlayerWalletDocument
{
    [FirestoreProperty] public long Gold { get; set; } = 0;
    [FirestoreProperty] public int Gems { get; set; } = 0;
    [FirestoreProperty] public int Energy { get; set; } = 120;
    [FirestoreProperty] public int MaxEnergy { get; set; } = 120;
    [FirestoreProperty] public long LastEnergyRecover { get; set; } = 0;

    /// <summary>Chuỗi hiển thị Vàng đã chuẩn hóa UI theo quy tắc M / B (VD: 50,000 | 1.25M | 2.5B)</summary>
    public string FormattedGold => FormatCurrency(Gold);

    /// <summary>Chuỗi hiển thị Ngọc đã chuẩn hóa UI theo quy tắc M / B (VD: 1,200 | 1.5M)</summary>
    public string FormattedGems => FormatCurrency(Gems);

    /// <summary>
    /// Định dạng số tiền/ngọc (Gold / Gems) chuẩn hóa cho UI:
    /// - Dưới 1,000,000 (dưới 1 triệu): Phân cách hàng nghìn (VD: 50,000).
    /// - Từ 1,000,000 đến dưới 1 tỷ: Rút gọn bằng hậu tố 'M' (VD: 1M, 1.25M, 15.5M).
    /// - Từ 1,000,000,000 trở lên: Rút gọn bằng hậu tố 'B' (VD: 1B, 2.5B).
    /// </summary>
    public static string FormatCurrency(long amount)
    {
        if (amount < 0) return "-" + FormatCurrency(-amount);

        // Từ 1 Tỷ trở lên => Hậu tố 'B'
        if (amount >= 1_000_000_000L)
        {
            double b = (double)amount / 1_000_000_000L;
            return b.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "B";
        }

        // Từ 1 Triệu trở lên => Hậu tố 'M'
        if (amount >= 1_000_000L)
        {
            double m = (double)amount / 1_000_000L;
            if (m >= 999.995) return "1B";
            return m.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "M";
        }

        // Dưới 1 Triệu => Phân cách hàng nghìn
        return amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }

    public static string FormatCurrency(int amount) => FormatCurrency((long)amount);

    public PlayerWalletDocument() { }

    public static PlayerWalletDocument FromDictionary(IDictionary<string, object> dict)
    {
        if (dict == null) return new PlayerWalletDocument();

        var doc = new PlayerWalletDocument();
        if (dict.TryGetValue("Gold", out var g) && g != null) doc.Gold = Convert.ToInt64(g);
        if (dict.TryGetValue("Gems", out var gem) && gem != null) doc.Gems = Convert.ToInt32(gem);
        if (dict.TryGetValue("Energy", out var e) && e != null) doc.Energy = Convert.ToInt32(e);
        if (dict.TryGetValue("MaxEnergy", out var me) && me != null) doc.MaxEnergy = Convert.ToInt32(me);
        if (dict.TryGetValue("LastEnergyRecover", out var lr) && lr != null) doc.LastEnergyRecover = Convert.ToInt64(lr);
        return doc;
    }
}
#endregion

#region 3. DOCUMENT: UserData/Heroes
/// <summary>
/// [Legacy Alias] Kế thừa trực tiếp từ <see cref="UserHeroData"/> để tương thích ngược 100%.
/// </summary>
[Serializable]
[FirestoreData]
public class PlayerHeroEntry : UserHeroData
{
    public PlayerHeroEntry() : base() { }
    public PlayerHeroEntry(string heroId, int level = 1, int star = 1, int exp = 0) : base(heroId, level, star, exp) { }
}

/// <summary>
/// [Model / Document] Kho toàn bộ tướng sở hữu của người chơi (Tối ưu gom vào 1 Document để chỉ tốn 1 lượt Read).
/// Path Firestore: Users/{userId}/UserData/Heroes
/// Mỗi trường (key) trong document là một HeroId (ví dụ: "hero_hitomi", "hero_mika").
/// </summary>
[Serializable]
public class PlayerHeroesDocument
{
    public Dictionary<string, UserHeroData> Heroes { get; set; } = new Dictionary<string, UserHeroData>();

    public PlayerHeroesDocument() { }

    public UserHeroData GetHero(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return null;
        Heroes.TryGetValue(heroId, out var hero);
        return hero;
    }

    public bool HasHero(string heroId)
    {
        return !string.IsNullOrEmpty(heroId) && Heroes.ContainsKey(heroId);
    }

    public static PlayerHeroesDocument FromDictionary(IDictionary<string, object> dict)
    {
        var doc = new PlayerHeroesDocument();
        if (dict == null) return doc;

        foreach (var kvp in dict)
        {
            if (kvp.Value is IDictionary<string, object> subDict)
            {
                doc.Heroes[kvp.Key] = UserHeroData.FromDictionary(kvp.Key, subDict);
            }
        }
        return doc;
    }
}
#endregion

#region 4. DOCUMENT: UserData/Formation
/// <summary>
/// [Model] Vị trí của một tướng trên bàn cờ trận hình 3x3 (SlotIndex từ 0 đến 8).
/// Quy ước: Row = SlotIndex / 3, Column = SlotIndex % 3 (SlotIndex = Row * 3 + Column).
/// </summary>
[Serializable]
[FirestoreData]
public class FormationSlotData
{
    [UnityEngine.SerializeField] private string heroId = "";
    [UnityEngine.SerializeField] private int slotIndex = 0;

    [FirestoreProperty]
    public string HeroId
    {
        get => heroId;
        set => heroId = value ?? "";
    }

    [FirestoreProperty]
    public int SlotIndex
    {
        get => slotIndex;
        set => slotIndex = UnityEngine.Mathf.Clamp(value, 0, 8);
    }

    /// <summary>Hàng trên bàn cờ 3x3 (0 = Tiền tuyến, 1 = Trung tuyến, 2 = Hậu phương)</summary>
    public int Row => slotIndex / 3;

    /// <summary>Cột trên bàn cờ 3x3 (0 = Trái, 1 = Giữa, 2 = Phải)</summary>
    public int Column => slotIndex % 3;

    public FormationSlotData() { }

    public FormationSlotData(string heroId, int slotIndex)
    {
        HeroId = heroId;
        SlotIndex = slotIndex;
    }

    public FormationSlotData(string heroId, int row, int column)
    {
        HeroId = heroId;
        SlotIndex = row * 3 + column;
    }
}

/// <summary>
/// [Model / Document] Cấu hình đội hình và trận thế chiến đấu bàn cờ 3x3.
/// Path Firestore: Users/{userId}/UserData/Formation
/// </summary>
[Serializable]
[FirestoreData]
public class PlayerFormationDocument
{
    public const int MAX_TEAM_HEROES = 5;
    public const int GRID_SIZE = 3;
    public const int MAX_TEAMS = 3;

    [FirestoreProperty] public int ActiveTeamIndex { get; set; } = 1;
    [FirestoreProperty] public List<FormationSlotData> Team1 { get; set; } = new List<FormationSlotData>();
    [FirestoreProperty] public List<FormationSlotData> Team2 { get; set; } = new List<FormationSlotData>();
    [FirestoreProperty] public List<FormationSlotData> Team3 { get; set; } = new List<FormationSlotData>();
    [FirestoreProperty] public List<FormationSlotData> ArenaTeam { get; set; } = new List<FormationSlotData>();

    public PlayerFormationDocument() { }

    public static int ClampTeamIndex(int teamIndex) => teamIndex < 1 ? 1 : (teamIndex > MAX_TEAMS ? MAX_TEAMS : teamIndex);

    public List<FormationSlotData> GetTeam(int teamIndex)
    {
        switch (ClampTeamIndex(teamIndex))
        {
            case 2: return Team2 ?? (Team2 = new List<FormationSlotData>());
            case 3: return Team3 ?? (Team3 = new List<FormationSlotData>());
            default: return Team1 ?? (Team1 = new List<FormationSlotData>());
        }
    }

    public void SetTeam(int teamIndex, List<FormationSlotData> slots)
    {
        var cleanList = slots ?? new List<FormationSlotData>();
        switch (ClampTeamIndex(teamIndex))
        {
            case 2: Team2 = cleanList; break;
            case 3: Team3 = cleanList; break;
            default: Team1 = cleanList; break;
        }
    }

    public List<FormationSlotData> GetActiveTeam() => GetTeam(ActiveTeamIndex);

    public void SetActiveTeam(List<FormationSlotData> slots) => SetTeam(ActiveTeamIndex, slots);

    /// <summary>
    /// Thêm mới, thay thế hoặc đổi vị trí một tướng vào ô [row, column] (SlotIndex = row * 3 + column).
    /// </summary>
    public bool SetHeroSlot(string heroId, int row, int column)
    {
        if (string.IsNullOrEmpty(heroId)) return false;
        if (row < 0 || row >= GRID_SIZE || column < 0 || column >= GRID_SIZE) return false;

        int targetSlotIndex = row * GRID_SIZE + column;
        var team = GetActiveTeam();

        FormationSlotData existingHeroSlot = team.Find(s =>
            s != null && string.Equals(s.HeroId, heroId, StringComparison.OrdinalIgnoreCase));
        FormationSlotData targetOccupant = team.Find(s =>
            s != null && s.SlotIndex == targetSlotIndex);

        // Nếu thêm tướng mới vào ô trống nhưng đội hình đã đủ tối đa 5 tướng -> từ chối
        if (existingHeroSlot == null && targetOccupant == null && team.Count >= MAX_TEAM_HEROES)
        {
            return false;
        }

        // Nếu ô đích đang có tướng khác đứng -> xóa tướng cũ tại ô đích (thay thế)
        if (targetOccupant != null && targetOccupant != existingHeroSlot)
        {
            team.Remove(targetOccupant);
        }

        if (existingHeroSlot != null)
        {
            existingHeroSlot.SlotIndex = targetSlotIndex;
        }
        else
        {
            team.Add(new FormationSlotData(heroId, targetSlotIndex));
        }

        return true;
    }

    /// <summary>
    /// Hoán đổi vị trí giữa 2 ô [rowA, colA] và [rowB, colB] trong đội hình đang kích hoạt.
    /// </summary>
    public void SwapSlots(int rowA, int colA, int rowB, int colB)
    {
        int slotA = rowA * GRID_SIZE + colA;
        int slotB = rowB * GRID_SIZE + colB;
        if (slotA == slotB) return;

        var team = GetActiveTeam();
        FormationSlotData occupantA = team.Find(s => s != null && s.SlotIndex == slotA);
        FormationSlotData occupantB = team.Find(s => s != null && s.SlotIndex == slotB);

        if (occupantA != null) occupantA.SlotIndex = slotB;
        if (occupantB != null) occupantB.SlotIndex = slotA;
    }

    /// <summary>
    /// Xóa một tướng khỏi đội hình đang kích hoạt theo HeroId.
    /// </summary>
    public bool RemoveHero(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return false;
        var team = GetActiveTeam();
        return team.RemoveAll(s => s != null && string.Equals(s.HeroId, heroId, StringComparison.OrdinalIgnoreCase)) > 0;
    }

    /// <summary>
    /// Xóa tướng tại ô [row, column] khỏi đội hình đang kích hoạt.
    /// </summary>
    public bool RemoveAtSlot(int row, int column)
    {
        int slotIndex = row * GRID_SIZE + column;
        var team = GetActiveTeam();
        return team.RemoveAll(s => s != null && s.SlotIndex == slotIndex) > 0;
    }

    /// <summary>
    /// Xóa toàn bộ tướng trong đội hình đang kích hoạt.
    /// </summary>
    public void ClearActiveTeam()
    {
        GetActiveTeam().Clear();
    }

    public static PlayerFormationDocument FromDictionary(IDictionary<string, object> dict)
    {
        if (dict == null) return new PlayerFormationDocument();

        var doc = new PlayerFormationDocument();
        if (dict.TryGetValue("ActiveTeamIndex", out var idx) && idx != null)
        {
            doc.ActiveTeamIndex = Convert.ToInt32(idx);
        }
        else if (dict.TryGetValue("activeTeamIndex", out var idxLower) && idxLower != null)
        {
            doc.ActiveTeamIndex = Convert.ToInt32(idxLower);
        }

        List<FormationSlotData> ParseTeam(string key, string altKey)
        {
            var list = new List<FormationSlotData>();
            object teamObj = null;
            if (!dict.TryGetValue(key, out teamObj))
            {
                dict.TryGetValue(altKey, out teamObj);
            }

            if (teamObj is IEnumerable<object> teamList)
            {
                foreach (var item in teamList)
                {
                    if (item is IDictionary<string, object> itemDict)
                    {
                        string hid = "";
                        if (itemDict.TryGetValue("HeroId", out var h) && h != null) hid = h.ToString();
                        else if (itemDict.TryGetValue("heroId", out var hl) && hl != null) hid = hl.ToString();

                        int slot = 0;
                        if (itemDict.TryGetValue("SlotIndex", out var s) && s != null) slot = Convert.ToInt32(s);
                        else if (itemDict.TryGetValue("slotIndex", out var sl) && sl != null) slot = Convert.ToInt32(sl);

                        if (!string.IsNullOrEmpty(hid))
                        {
                            list.Add(new FormationSlotData(hid, slot));
                        }
                    }
                }
            }
            return list;
        }

        doc.Team1 = ParseTeam("Team1", "team1");
        doc.Team2 = ParseTeam("Team2", "team2");
        doc.Team3 = ParseTeam("Team3", "team3");
        doc.ArenaTeam = ParseTeam("ArenaTeam", "arenaTeam");
        return doc;
    }
}
#endregion

#region 5. DOCUMENT: UserData/Inventory
/// <summary>
/// [Model / Document] Túi đồ chứa các vật phẩm xếp chồng (sách exp, vé gacha, đá cường hóa...).
/// Path Firestore: Users/{userId}/UserData/Inventory
/// Mỗi trường (key) là mã ItemId, giá trị là số lượng sở hữu (int).
/// </summary>
[Serializable]
public class PlayerInventoryDocument
{
    public Dictionary<string, int> Items { get; set; } = new Dictionary<string, int>();

    public PlayerInventoryDocument() { }

    public int GetQuantity(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return 0;
        return Items.TryGetValue(itemId, out int qty) ? qty : 0;
    }

    public bool HasEnoughItem(string itemId, int requiredAmount)
    {
        return GetQuantity(itemId) >= requiredAmount;
    }

    public static PlayerInventoryDocument FromDictionary(IDictionary<string, object> dict)
    {
        var doc = new PlayerInventoryDocument();
        if (dict == null) return doc;

        foreach (var kvp in dict)
        {
            try
            {
                doc.Items[kvp.Key] = Convert.ToInt32(kvp.Value);
            }
            catch
            {
                // Bỏ qua nếu field không thể parse thành int
            }
        }
        return doc;
    }
}
#endregion

#region 6. DOCUMENT: UserData/Progress
/// <summary>
/// [Model / Document] Tiến trình vượt ải phụ bản PVE, số sao đã tích lũy và danh sách rương mốc sao đã nhận.
/// Path Firestore: Users/{userId}/UserData/Progress
/// </summary>
[Serializable]
[FirestoreData]
public class PlayerProgressDocument
{
    [FirestoreProperty] public string MaxStage { get; set; } = "1-1";
    public Dictionary<string, int> StarsWon { get; set; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ClaimedChests { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> CompletedTutorials { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public PlayerProgressDocument() { }

    public int GetStarsForStage(string stageId)
    {
        if (string.IsNullOrWhiteSpace(stageId) || StarsWon == null) return 0;
        string normalized = CampaignDatabaseSO.NormalizeStageId(stageId);
        if (StarsWon.TryGetValue(normalized, out int stars)) return Mathf.Clamp(stars, 0, 3);
        if (StarsWon.TryGetValue(stageId.Trim(), out int rawStars)) return Mathf.Clamp(rawStars, 0, 3);
        return 0;
    }

    public bool IsChestClaimed(string chestId)
    {
        if (string.IsNullOrWhiteSpace(chestId) || ClaimedChests == null) return false;
        return ClaimedChests.Contains(chestId.Trim());
    }

    public bool IsTutorialCompleted(string tutorialId)
    {
        if (string.IsNullOrWhiteSpace(tutorialId) || CompletedTutorials == null) return false;
        return CompletedTutorials.Contains(tutorialId.Trim());
    }

    public static PlayerProgressDocument FromDictionary(IDictionary<string, object> dict)
    {
        if (dict == null) return new PlayerProgressDocument();

        var doc = new PlayerProgressDocument();
        if (dict.TryGetValue("MaxStage", out var ms) && ms != null && !string.IsNullOrWhiteSpace(ms.ToString()))
        {
            doc.MaxStage = CampaignDatabaseSO.NormalizeStageId(ms.ToString());
        }
        else if (dict.TryGetValue("maxStage", out var msLower) && msLower != null && !string.IsNullOrWhiteSpace(msLower.ToString()))
        {
            doc.MaxStage = CampaignDatabaseSO.NormalizeStageId(msLower.ToString());
        }

        object swObj = null;
        if (!dict.TryGetValue("StarsWon", out swObj))
        {
            dict.TryGetValue("starsWon", out swObj);
        }

        if (swObj is IDictionary<string, object> swDict)
        {
            foreach (var kvp in swDict)
            {
                try
                {
                    string key = CampaignDatabaseSO.NormalizeStageId(kvp.Key);
                    doc.StarsWon[key] = Mathf.Clamp(Convert.ToInt32(kvp.Value), 0, 3);
                }
                catch { }
            }
        }

        object chestsObj = null;
        if (!dict.TryGetValue("ClaimedChests", out chestsObj))
        {
            dict.TryGetValue("claimedChests", out chestsObj);
        }

        if (chestsObj is IEnumerable<object> chestList)
        {
            foreach (var item in chestList)
            {
                if (item != null && !string.IsNullOrWhiteSpace(item.ToString()))
                {
                    doc.ClaimedChests.Add(item.ToString().Trim());
                }
            }
        }
        else if (chestsObj is IDictionary<string, object> chestMap)
        {
            foreach (var kvp in chestMap)
            {
                if (kvp.Value is bool b && b && !string.IsNullOrWhiteSpace(kvp.Key))
                {
                    doc.ClaimedChests.Add(kvp.Key.Trim());
                }
            }
        }

        object tutObj = null;
        if (!dict.TryGetValue("CompletedTutorials", out tutObj))
        {
            dict.TryGetValue("completedTutorials", out tutObj);
        }

        if (tutObj is IEnumerable<object> tutList)
        {
            foreach (var item in tutList)
            {
                if (item != null && !string.IsNullOrWhiteSpace(item.ToString()))
                {
                    doc.CompletedTutorials.Add(item.ToString().Trim());
                }
            }
        }

        return doc;
    }
}
#endregion

#region 7. DOCUMENT: UserData/Equipments
/// <summary>
/// [Model / Document] Kho trang bị thực thể riêng của người chơi (gom vào 1 Document để chỉ tốn 1 lượt Read).
/// Path Firestore: Users/{userId}/UserData/Equipments
/// Mỗi trường (key) là EquipUid, giá trị là <see cref="UserEquipmentData"/>.
/// </summary>
[Serializable]
public class PlayerEquipmentsDocument
{
    public Dictionary<string, UserEquipmentData> Items { get; set; } = new Dictionary<string, UserEquipmentData>();

    public PlayerEquipmentsDocument() { }

    public int Count => Items != null ? Items.Count : 0;

    public UserEquipmentData GetByUid(string equipUid)
    {
        if (string.IsNullOrEmpty(equipUid) || Items == null) return null;
        Items.TryGetValue(equipUid, out var e);
        return e;
    }

    public void Upsert(UserEquipmentData equipment)
    {
        if (equipment == null || string.IsNullOrEmpty(equipment.EquipUid)) return;
        if (Items == null) Items = new Dictionary<string, UserEquipmentData>();
        Items[equipment.EquipUid] = equipment;
    }

    public bool Remove(string equipUid)
    {
        return !string.IsNullOrEmpty(equipUid) && Items != null && Items.Remove(equipUid);
    }

    public static PlayerEquipmentsDocument FromDictionary(IDictionary<string, object> dict)
    {
        var doc = new PlayerEquipmentsDocument();
        if (dict == null) return doc;

        foreach (var kvp in dict)
        {
            if (kvp.Value is IDictionary<string, object> sub)
            {
                doc.Items[kvp.Key] = UserEquipmentData.FromDictionary(kvp.Key, sub);
            }
        }
        return doc;
    }
}
#endregion
