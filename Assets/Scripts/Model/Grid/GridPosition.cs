using System;
using UnityEngine;

/// <summary>
/// [Model] Đại diện cho tọa độ một ô trên Lưới Trận Hình 3x3.
/// <para>
/// - Row (Hàng ngang): 0 = Hàng Trước (Tiền Tuyến), 1 = Hàng Giữa (Trung Tuyến), 2 = Hàng Sau (Hậu Phương).
/// - Column (Cột dọc): 0 = Cột Trái, 1 = Cột Giữa, 2 = Cột Phải.
/// </para>
/// </summary>
[Serializable]
public struct GridPosition : IEquatable<GridPosition>
{
    public int Row;
    public int Column;

    public GridPosition(int row, int column)
    {
        Row = row;
        Column = column;
    }

    public static GridPosition Zero => new GridPosition(0, 0);

    public bool IsValid(int maxRows = 3, int maxColumns = 3)
    {
        return Row >= 0 && Row < maxRows && Column >= 0 && Column < maxColumns;
    }

    /// <summary>
    /// Khoảng cách Manhattan (|dx| + |dy|) giữa 2 ô trên lưới.
    /// </summary>
    public int ManhattanDistance(GridPosition other)
    {
        return Mathf.Abs(Row - other.Row) + Mathf.Abs(Column - other.Column);
    }

    /// <summary>
    /// Kiểm tra 2 ô có nằm kề cận (trên, dưới, trái, phải) hay không.
    /// </summary>
    public bool IsAdjacent(GridPosition other)
    {
        return ManhattanDistance(other) == 1;
    }

    /// <summary>
    /// Kiểm tra 2 ô có cùng nằm trên một Hàng ngang hay không.
    /// </summary>
    public bool IsSameRow(GridPosition other)
    {
        return Row == other.Row;
    }

    /// <summary>
    /// Kiểm tra 2 ô có cùng nằm trên một Cột dọc hay không.
    /// </summary>
    public bool IsSameColumn(GridPosition other)
    {
        return Column == other.Column;
    }

    public bool Equals(GridPosition other)
    {
        return Row == other.Row && Column == other.Column;
    }

    public override bool Equals(object obj)
    {
        return obj is GridPosition other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Row, Column);
    }

    public static bool operator ==(GridPosition left, GridPosition right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(GridPosition left, GridPosition right)
    {
        return !left.Equals(right);
    }

    public override string ToString()
    {
        string rowName = Row == 0 ? "Front" : (Row == 1 ? "Mid" : "Back");
        string colName = Column == 0 ? "Left" : (Column == 1 ? "Mid" : "Right");
        return $"[R{Row}:{rowName}, C{Column}:{colName}]";
    }
}
