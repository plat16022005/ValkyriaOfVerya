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
    private const string PREFS_ACTIVE_TEAM_KEY = "VALKYRIA_ACTIVE_TEAM_INDEX";

    private static string GetTeamPrefsKey(int teamIndex)
    {
        int idx = PlayerFormationDocument.ClampTeamIndex(teamIndex);
        return idx == 1 ? PREFS_FORMATION_KEY : $"{PREFS_FORMATION_KEY}_TEAM_{idx}";
    }

    /// <summary>
    /// Lấy chỉ số đội hình đang được đặt làm mặc định (1..3).
    /// </summary>
    public static int GetActiveTeamIndex()
    {
        if (PlayerDataManager.Instance != null && PlayerDataManager.Instance.Formation != null)
        {
            return PlayerDataManager.Instance.ActiveTeamIndex;
        }

        return PlayerFormationDocument.ClampTeamIndex(PlayerPrefs.GetInt(PREFS_ACTIVE_TEAM_KEY, 1));
    }

    /// <summary>
    /// Lưu cấu hình đội hình hiện tại từ FormationGrid vào đội hình mặc định đang kích hoạt.
    /// </summary>
    public static void SaveFormation(FormationGrid grid, bool syncToServer = true, Action onSuccess = null, Action<string> onFailure = null)
    {
        SaveFormation(grid, GetActiveTeamIndex(), setAsActive: false, syncToServer: syncToServer, onSuccess: onSuccess, onFailure: onFailure);
    }

    /// <summary>
    /// Lưu cấu hình đội hình hiện tại từ FormationGrid vào đội hình chỉ định (1..3) và đồng bộ lên Firebase Firestore.
    /// </summary>
    public static void SaveFormation(FormationGrid grid, int teamIndex, bool setAsActive = false, bool syncToServer = true, Action onSuccess = null, Action<string> onFailure = null)
    {
        if (grid == null)
        {
            Debug.LogWarning("[FormationStorageService] FormationGrid rỗng, không thể lưu!");
            onFailure?.Invoke("FormationGrid rỗng.");
            return;
        }

        int clampedIndex = PlayerFormationDocument.ClampTeamIndex(teamIndex);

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
        PlayerPrefs.SetString(GetTeamPrefsKey(clampedIndex), json);
        if (setAsActive)
        {
            PlayerPrefs.SetInt(PREFS_ACTIVE_TEAM_KEY, clampedIndex);
        }
        PlayerPrefs.Save();

        // 2. Lưu trực tiếp vào Singleton PlayerDataManager & đồng bộ Firebase
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.SetTeamFormation(clampedIndex, firebaseSlots, setAsActive, syncToServer, onSuccess, onFailure);
        }
        else
        {
            onSuccess?.Invoke();
        }

        Debug.Log($"💾 [FormationStorageService] Đã cập nhật Đội {clampedIndex} ({data.slots.Count} tướng | Active={setAsActive}) -> PlayerDataManager & Firebase.");
    }

    /// <summary>
    /// Nạp cấu hình đội hình mặc định đang kích hoạt từ Singleton PlayerDataManager (dữ liệu Firebase).
    /// </summary>
    public static SavedFormationData LoadFormation()
    {
        return LoadFormation(GetActiveTeamIndex());
    }

    /// <summary>
    /// Nạp cấu hình đội hình theo chỉ số đội (1..3) từ Singleton PlayerDataManager (dữ liệu Firebase).
    /// </summary>
    public static SavedFormationData LoadFormation(int teamIndex)
    {
        int clampedIndex = PlayerFormationDocument.ClampTeamIndex(teamIndex);

        // 1. Ưu tiên đọc từ Singleton PlayerDataManager (Firebase)
        if (PlayerDataManager.Instance != null && PlayerDataManager.Instance.Formation != null)
        {
            var teamSlots = PlayerDataManager.Instance.GetTeamFormation(clampedIndex);
            SavedFormationData firebaseData = new SavedFormationData();
            if (teamSlots != null)
            {
                foreach (var slot in teamSlots)
                {
                    if (slot != null && !string.IsNullOrEmpty(slot.HeroId))
                    {
                        firebaseData.slots.Add(new SavedFormationSlot(slot.HeroId, slot.Row, slot.Column));
                    }
                }
            }

            // Khi dữ liệu server đã tải xong (hoặc đội này đã có dữ liệu), trả về trực tiếp để Team 2/3 trống không bị fallback nhầm PlayerPrefs
            if (firebaseData.slots.Count > 0 || PlayerDataManager.Instance.IsDataLoaded)
            {
                return firebaseData;
            }
        }

        // 2. Fallback: Nếu đang test độc lập chưa nạp dữ liệu Firebase
        if (PlayerDataManager.Instance == null || !PlayerDataManager.Instance.IsDataLoaded)
        {
            string prefsKey = GetTeamPrefsKey(clampedIndex);
            if (PlayerPrefs.HasKey(prefsKey))
            {
                string json = PlayerPrefs.GetString(prefsKey, string.Empty);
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
    /// Kiểm tra xem người chơi đang có đội hình mặc định hợp lệ hay chưa.
    /// </summary>
    public static bool HasSavedFormation()
    {
        return HasSavedFormation(GetActiveTeamIndex());
    }

    /// <summary>
    /// Kiểm tra xem đội hình chỉ định (1..3) có dữ liệu đã lưu hay chưa.
    /// </summary>
    public static bool HasSavedFormation(int teamIndex)
    {
        int clampedIndex = PlayerFormationDocument.ClampTeamIndex(teamIndex);

        if (PlayerDataManager.Instance != null && PlayerDataManager.Instance.Formation != null)
        {
            var teamSlots = PlayerDataManager.Instance.GetTeamFormation(clampedIndex);
            if (teamSlots != null && teamSlots.Count > 0)
            {
                return true;
            }

            if (PlayerDataManager.Instance.IsDataLoaded)
            {
                return false;
            }
        }

        string prefsKey = GetTeamPrefsKey(clampedIndex);
        if (!PlayerPrefs.HasKey(prefsKey)) return false;
        SavedFormationData data = LoadFormation(clampedIndex);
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
