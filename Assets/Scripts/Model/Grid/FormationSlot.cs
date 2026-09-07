using System;

/// <summary>
/// [Model] Đại diện cho một vị trí (Slot) trong Lưới Thiết Lập Đội Hình (Formation Setup Grid 3x3).
/// Lưu trữ thông tin tướng được người chơi gán vào ô trước khi vào trận đấu.
/// </summary>
[Serializable]
public class FormationSlot
{
    public GridPosition Position { get; private set; }
    public string HeroId { get; private set; }
    public HeroStats HeroStats { get; private set; }
    public UserHeroData UserData { get; private set; }

    public int Row => Position.Row;
    public int Column => Position.Column;
    public bool IsOccupied => !string.IsNullOrEmpty(HeroId) || HeroStats != null;
    public bool IsEmpty => !IsOccupied;

    public event Action<FormationSlot> OnSlotChanged;

    public FormationSlot(int row, int column)
    {
        Position = new GridPosition(row, column);
        HeroId = null;
        HeroStats = null;
        UserData = null;
    }

    public FormationSlot(GridPosition position)
    {
        Position = position;
        HeroId = null;
        HeroStats = null;
        UserData = null;
    }

    /// <summary>
    /// Gán Tướng vào vị trí này trong đội hình.
    /// </summary>
    public void Assign(HeroStats stats, UserHeroData userData = null)
    {
        HeroStats = stats;
        HeroId = stats != null ? stats.HeroId : null;
        UserData = userData;
        OnSlotChanged?.Invoke(this);
    }

    /// <summary>
    /// Gán Tướng theo mã ID.
    /// </summary>
    public void Assign(string heroId, UserHeroData userData = null)
    {
        HeroId = heroId;
        HeroStats = null;
        UserData = userData;
        OnSlotChanged?.Invoke(this);
    }

    /// <summary>
    /// Gỡ Tướng khỏi vị trí này.
    /// </summary>
    public void Clear()
    {
        HeroId = null;
        HeroStats = null;
        UserData = null;
        OnSlotChanged?.Invoke(this);
    }

    public override string ToString()
    {
        string name = HeroStats != null ? HeroStats.HeroName : (HeroId ?? "Empty");
        return $"Slot {Position} => {name}";
    }
}
