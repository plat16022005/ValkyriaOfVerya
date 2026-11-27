using System;
using System.Collections.Generic;

/// <summary>
/// [DTO] Dữ liệu thay đổi trả về từ Cloud Functions hệ thống Trang bị để đồng bộ RAM.
/// </summary>
public class EquipmentMutationResponse
{
    public string Message = "";
    public long? TotalCombatPower;
    public Dictionary<string, Dictionary<int, string>> HeroSlots = new Dictionary<string, Dictionary<int, string>>();
    public Dictionary<string, UserEquipmentData> Equipments = new Dictionary<string, UserEquipmentData>();
    public List<string> RemovedEquipUids = new List<string>();

    // Thông tin bổ sung cho Enhance / Lock / Salvage
    public int OldLevel;
    public int NewLevel;
    public long GoldSpent;
    public int StonesSpent;
    public long GoldGained;
    public int StonesGained;
    public long? NewGold;
    public int? RemainingStones;
    public bool IsLocked;
}

/// <summary>
/// [Repository Interface] Tầng duy nhất giao tiếp Cloud Functions cho hệ thống Trang bị.
/// </summary>
public interface IEquipmentRepository
{
    void EquipHeroEquipment(string serverId, string heroId, string equipUid,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure);

    void UnequipHeroEquipment(string serverId, string heroId, EquipSlot slot,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure);

    void UnequipAllHeroEquipments(string serverId, string heroId,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure);

    void AutoEquipBestHero(string serverId, string heroId,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure);

    void EnhanceEquipment(string serverId, string equipUid, int levels,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure);

    void ToggleEquipmentLock(string serverId, string equipUid,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure);

    void SalvageEquipments(string serverId, List<string> equipUids,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure);

    void GrantEquipments(string serverId, List<string> templateIds,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure);

    void GrantRandomEquipments(string serverId, int count, int minRarity, int maxRarity, List<int> slots,
        Action<EquipmentMutationResponse> onSuccess, Action<string> onFailure);

    void SeedEquipmentConfigs(Action<string> onSuccess, Action<string> onFailure);
}
