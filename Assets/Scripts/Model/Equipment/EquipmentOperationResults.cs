/// <summary>
/// [DTO] Kết quả so sánh khi thay một món trang bị: chênh lệch chỉ số & sức mạnh (candidate - current).
/// </summary>
public class EquipmentCompareResult
{
    public EquipSlot Slot;
    public EquipmentDisplayData Current;
    public EquipmentDisplayData Candidate;
    public EquipmentStatBonus Delta;
    public long DeltaPower;
    /// <summary>Món ứng viên đang được tướng khác mặc (mặc sẽ tự tháo khỏi tướng đó).</summary>
    public bool CandidateOwnedByOtherHero;
    public string OtherHeroName = "";
}

/// <summary>
/// [DTO] Xem trước kết quả cường hóa (chi phí, chỉ số trước/sau, đủ tài nguyên hay chưa).
/// </summary>
public class EquipmentEnhancePreview
{
    public bool CanEnhance;
    public string Reason = "";
    public int FromLevel;
    public int ToLevel;
    public int MaxLevel;
    public int MilestonesCrossed;
    public long GoldCost;
    public int StoneCost;
    public long OwnedGold;
    public int OwnedStones;
    public EquipmentStatBonus StatsBefore;
    public EquipmentStatBonus StatsAfter;
}

/// <summary>
/// [DTO] Kết quả cường hóa thực tế do Server xác nhận.
/// </summary>
public class EquipmentEnhanceResult
{
    public string EquipUid;
    public int OldLevel;
    public int NewLevel;
    public long GoldSpent;
    public int StonesSpent;
    public EquipmentStatBonus StatsBefore;
    public EquipmentStatBonus StatsAfter;
}

/// <summary>
/// [DTO] Xem trước / kết quả phân giải hàng loạt.
/// </summary>
public class EquipmentSalvageResult
{
    public int Count;
    public long Gold;
    public int Stones;
}
