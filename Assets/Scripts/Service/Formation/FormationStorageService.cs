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
/// - Đồng bộ trực tiếp với Singleton <see cref="PlayerDataManager.Instance"/> (<see cref="PlayerFormationDocument"/>) và Firebase Firestore.
/// - Có dự phòng (Fallback) qua PlayerPrefs khi chạy độc lập không có kết nối mạng.
/// </para>
/// </summary>
public static class FormationStorageService
{
    private const string PREFS_FORMATION_KEY = "VALKYRIA_SAVED_FORMATION";

    /// <summary>
    /// Lưu cấu hình đội hình hiện tại từ FormationGrid vào Singleton PlayerDataManager và đồng bộ lên Firebase Firestore.
    /// </summary>
    public static void SaveFormation(FormationGrid grid, bool syncToServer = true, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (grid == null)
        {
            Debug.LogWarning("[FormationStorageService] FormationGrid rỗng, không thể lưu!");
            onFailure?.Invoke("FormationGrid rỗng.");
            return;
        }

        SavedFormationData data = new SavedFormationData();
        List<FormationSlotData> firebaseSlots = new List<FormationSlotData>();
        var occupiedSlots = grid.GetOccupiedSlots();

        foreach (var slot in occupiedSlots)
        {
            string id = slot.HeroStats != null ? slot.HeroStats.HeroId : slot.HeroId;
            if (!string.IsNullOrEmpty(id))
            {
                data.slots.Add(new SavedFormationSlot(id, slot.Row, slot.Column));
                firebaseSlots.Add(new FormationSlotData(id, slot.Row, slot.Column));
            }
        }

        if (firebaseSlots.Count < 1)
        {
            const string msg = "Đội hình phải có ít nhất 1 nhân vật trong trận mới có thể lưu!";
            Debug.LogWarning($"⚠️ [FormationStorageService] {msg}");
            onFailure?.Invoke(msg);
            return;
        }

        // 1. Lưu bản sao dự phòng xuống PlayerPrefs
        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(PREFS_FORMATION_KEY, json);
        PlayerPrefs.Save();

        // 2. Lưu trực tiếp vào Singleton PlayerDataManager & đồng bộ Firebase
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.SetActiveTeamFormation(firebaseSlots, syncToServer, onSuccess, onFailure);
        }
        else
        {
            onSuccess?.Invoke();
        }

        Debug.Log($"💾 [FormationStorageService] Đã cập nhật đội hình ({data.slots.Count} tướng) -> PlayerDataManager & Firebase.");
    }

    /// <summary>
    /// Nạp cấu hình đội hình từ Singleton PlayerDataManager (dữ liệu Firebase).
    /// </summary>
    public static SavedFormationData LoadFormation()
    {
        // 1. Ưu tiên đọc từ Singleton PlayerDataManager (Firebase)
        if (PlayerDataManager.Instance != null && PlayerDataManager.Instance.Formation != null)
        {
            var activeSlots = PlayerDataManager.Instance.GetActiveTeamFormation();
            if (activeSlots != null && activeSlots.Count > 0)
            {
                SavedFormationData firebaseData = new SavedFormationData();
                foreach (var slot in activeSlots)
                {
                    if (slot != null && !string.IsNullOrEmpty(slot.HeroId))
                    {
                        firebaseData.slots.Add(new SavedFormationSlot(slot.HeroId, slot.Row, slot.Column));
                    }
                }
                return firebaseData;
            }
        }

        // 2. Fallback: Nếu đang test độc lập chưa nạp dữ liệu Firebase
        if (PlayerDataManager.Instance == null || !PlayerDataManager.Instance.IsDataLoaded)
        {
            if (PlayerPrefs.HasKey(PREFS_FORMATION_KEY))
            {
                string json = PlayerPrefs.GetString(PREFS_FORMATION_KEY, string.Empty);
                if (!string.IsNullOrEmpty(json))
                {
                    try
                    {
                        SavedFormationData data = JsonUtility.FromJson<SavedFormationData>(json);
                        if (data != null && data.slots != null && data.slots.Count > 0)
                        {
                            return data;
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[FormationStorageService] Lỗi khi giải mã dữ liệu đội hình JSON: {ex.Message}");
                    }
                }
            }
        }

        return new SavedFormationData();
    }

    /// <summary>
    /// Kiểm tra xem người chơi đang có đội hình hợp lệ trong Singleton PlayerDataManager hay chưa.
    /// </summary>
    public static bool HasSavedFormation()
    {
        if (PlayerDataManager.Instance != null && PlayerDataManager.Instance.Formation != null)
        {
            var activeSlots = PlayerDataManager.Instance.GetActiveTeamFormation();
            if (activeSlots != null && activeSlots.Count > 0)
            {
                return true;
            }

            if (PlayerDataManager.Instance.IsDataLoaded)
            {
                return false;
            }
        }

        if (!PlayerPrefs.HasKey(PREFS_FORMATION_KEY)) return false;
        SavedFormationData data = LoadFormation();
        return data != null && data.slots != null && data.slots.Count > 0;
    }

    /// <summary>
    /// Xóa dữ liệu đội hình trong Singleton PlayerDataManager và đồng bộ lên Firebase.
    /// </summary>
    public static void ClearSavedFormation(bool syncToServer = true)
    {
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.ClearActiveTeamFormation(syncToServer);
        }

        PlayerPrefs.DeleteKey(PREFS_FORMATION_KEY);
        PlayerPrefs.Save();
        Debug.Log("🗑️ [FormationStorageService] Đã xóa dữ liệu đội hình trên PlayerDataManager & Firebase.");
    }
}
