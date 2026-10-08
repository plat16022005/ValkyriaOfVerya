using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [DTO] Dữ liệu vị trí của 1 tướng trong đội hình lưu trữ.
/// </summary>
[Serializable]
public class SavedFormationSlot
{
    public string heroId;
    public int row;
    public int column;

    public SavedFormationSlot() { }

    public SavedFormationSlot(string heroId, int row, int column)
    {
        this.heroId = heroId;
        this.row = row;
        this.column = column;
    }
}

/// <summary>
/// [DTO] Danh sách toàn bộ các tướng trong đội hình lưu trữ.
/// </summary>
[Serializable]
public class SavedFormationData
{
    public List<SavedFormationSlot> slots = new List<SavedFormationSlot>();
}

/// <summary>
/// [Service] Dịch vụ lưu trữ và nạp dữ liệu Đội hình Xuất Trận (Formation Setup).
/// <para>
/// - Mức hiện tại: Lưu/đọc JSON thông qua PlayerPrefs để truyền qua lại giữa các Scene.
/// - Sẵn sàng mở rộng: Tách biệt hoàn toàn, sau này có thể đồng bộ lên Firebase Firestore dễ dàng.
/// </para>
/// </summary>
public static class FormationStorageService
{
    private const string PREFS_FORMATION_KEY = "VALKYRIA_SAVED_FORMATION";

    /// <summary>
    /// Lưu cấu hình đội hình hiện tại từ FormationGrid xuống bộ nhớ máy.
    /// </summary>
    public static void SaveFormation(FormationGrid grid)
    {
        if (grid == null)
        {
            Debug.LogWarning("[FormationStorageService] FormationGrid rỗng, không thể lưu!");
            return;
        }

        SavedFormationData data = new SavedFormationData();
        var occupiedSlots = grid.GetOccupiedSlots();

        foreach (var slot in occupiedSlots)
        {
            string id = slot.HeroStats != null ? slot.HeroStats.HeroId : slot.HeroId;
            if (!string.IsNullOrEmpty(id))
            {
                data.slots.Add(new SavedFormationSlot(id, slot.Row, slot.Column));
            }
        }

        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(PREFS_FORMATION_KEY, json);
        PlayerPrefs.Save();

        Debug.Log($"💾 [FormationStorageService] Đã lưu đội hình thành công ({data.slots.Count} tướng):\n{json}");
    }

    /// <summary>
    /// Nạp cấu hình đội hình đã lưu từ bộ nhớ máy.
    /// </summary>
    public static SavedFormationData LoadFormation()
    {
        if (!PlayerPrefs.HasKey(PREFS_FORMATION_KEY))
        {
            return new SavedFormationData();
        }

        string json = PlayerPrefs.GetString(PREFS_FORMATION_KEY, string.Empty);
        if (string.IsNullOrEmpty(json))
        {
            return new SavedFormationData();
        }

        try
        {
            SavedFormationData data = JsonUtility.FromJson<SavedFormationData>(json);
            return data ?? new SavedFormationData();
        }
        catch (Exception ex)
        {
            Debug.LogError($"[FormationStorageService] Lỗi khi giải mã dữ liệu đội hình JSON: {ex.Message}");
            return new SavedFormationData();
        }
    }

    /// <summary>
    /// Kiểm tra xem người chơi đã lưu đội hình hợp lệ hay chưa.
    /// </summary>
    public static bool HasSavedFormation()
    {
        if (!PlayerPrefs.HasKey(PREFS_FORMATION_KEY)) return false;
        SavedFormationData data = LoadFormation();
        return data != null && data.slots != null && data.slots.Count > 0;
    }

    /// <summary>
    /// Xóa dữ liệu đội hình đã lưu trong PlayerPrefs.
    /// </summary>
    public static void ClearSavedFormation()
    {
        PlayerPrefs.DeleteKey(PREFS_FORMATION_KEY);
        PlayerPrefs.Save();
        Debug.Log("🗑️ [FormationStorageService] Đã xóa dữ liệu đội hình lưu.");
    }
}
