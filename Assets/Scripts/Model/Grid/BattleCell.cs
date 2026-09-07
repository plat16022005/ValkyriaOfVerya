using System;

/// <summary>
/// [Model] Quản lý dữ liệu trạng thái của một Ô Chiến Đấu trên Lưới.
/// </summary>
public class BattleCell
{
    public GridPosition Position { get; private set; }
    public TeamSide Team { get; private set; }
    public HeroCombatController Occupant { get; private set; }

    public int Row => Position.Row;
    public int Column => Position.Column;
    public bool IsOccupied => Occupant != null && !Occupant.IsDead;
    public bool IsEmpty => !IsOccupied;

    public event Action<HeroCombatController> OnOccupantChanged;

    public BattleCell(int row, int column, TeamSide team)
    {
        Position = new GridPosition(row, column);
        Team = team;
        Occupant = null;
    }

    public BattleCell(GridPosition position, TeamSide team)
    {
        Position = position;
        Team = team;
        Occupant = null;
    }

    /// <summary>
    /// Đặt Tướng vào ô này và cập nhật GridRow/GridColumn cho Tướng.
    /// </summary>
    public bool SetOccupant(HeroCombatController hero)
    {
        Occupant = hero;
        if (hero != null)
        {
            hero.GridRow = Position.Row;
            hero.GridColumn = Position.Column;
        }
        OnOccupantChanged?.Invoke(Occupant);
        return true;
    }

    /// <summary>
    /// Giải phóng ô trống.
    /// </summary>
    public HeroCombatController ClearOccupant()
    {
        var prev = Occupant;
        Occupant = null;
        OnOccupantChanged?.Invoke(null);
        return prev;
    }

    public override string ToString()
    {
        string occupantName = IsOccupied ? Occupant.name : "Empty";
        return $"{Team} Cell {Position} => {occupantName}";
    }
}
