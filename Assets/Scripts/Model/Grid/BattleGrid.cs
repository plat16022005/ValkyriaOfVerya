using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// [Model] Quản lý dữ liệu toàn bộ Lưới Trận Hình 3x3 (Phe Ta 3x3 và Phe Địch 3x3).
/// Cung cấp các API tra cứu vị trí, hàng, cột, chữ thập, và in sơ đồ ASCII ra Console.
/// </summary>
public class BattleGrid
{
    public const int DEFAULT_ROWS = 3;
    public const int DEFAULT_COLUMNS = 3;

    public int Rows { get; }
    public int Columns { get; }

    private readonly BattleCell[,] allyCells;
    private readonly BattleCell[,] enemyCells;

    public BattleGrid(int rows = DEFAULT_ROWS, int columns = DEFAULT_COLUMNS)
    {
        Rows = rows;
        Columns = columns;

        allyCells = new BattleCell[Rows, Columns];
        enemyCells = new BattleCell[Rows, Columns];

        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                allyCells[r, c] = new BattleCell(r, c, TeamSide.Ally);
                enemyCells[r, c] = new BattleCell(r, c, TeamSide.Enemy);
            }
        }
    }

    // ── TRA CỨU Ô (CELL LOOKUP) ──────────────────────────────────────────────

    public BattleCell GetCell(int row, int column, TeamSide team)
    {
        if (row < 0 || row >= Rows || column < 0 || column >= Columns)
            return null;

        return team == TeamSide.Ally ? allyCells[row, column] : enemyCells[row, column];
    }

    public BattleCell GetCell(GridPosition pos, TeamSide team)
    {
        return GetCell(pos.Row, pos.Column, team);
    }

    public BattleCell FindHeroCell(HeroCombatController hero)
    {
        if (hero == null) return null;

        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                if (allyCells[r, c].Occupant == hero) return allyCells[r, c];
                if (enemyCells[r, c].Occupant == hero) return enemyCells[r, c];
            }
        }
        return null;
    }

    // ── BỐ TRÍ & THAY ĐỔI VỊ TRÍ ─────────────────────────────────────────────

    public bool PlaceHero(HeroCombatController hero, int row, int column, TeamSide team)
    {
        BattleCell cell = GetCell(row, column, team);
        if (cell == null)
        {
            Debug.LogError($"[BattleGrid] Vị trí [{row}, {column}] không hợp lệ trên lưới {team}!");
            return false;
        }

        // Nếu hero đang đứng ở ô khác, giải phóng ô cũ
        BattleCell oldCell = FindHeroCell(hero);
        if (oldCell != null && oldCell != cell)
        {
            oldCell.ClearOccupant();
        }

        cell.SetOccupant(hero);
        if (hero != null)
        {
            hero.Team = team;
        }
        return true;
    }

    public bool RemoveHero(HeroCombatController hero)
    {
        BattleCell cell = FindHeroCell(hero);
        if (cell != null)
        {
            cell.ClearOccupant();
            return true;
        }
        return false;
    }

    public void CleanDeadUnits()
    {
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                if (allyCells[r, c].Occupant != null && allyCells[r, c].Occupant.IsDead)
                {
                    allyCells[r, c].ClearOccupant();
                }
                if (enemyCells[r, c].Occupant != null && enemyCells[r, c].Occupant.IsDead)
                {
                    enemyCells[r, c].ClearOccupant();
                }
            }
        }
    }

    // ── LẤY DANH SÁCH TƯỚNG ──────────────────────────────────────────────────

    public List<HeroCombatController> GetHeroes(TeamSide team, bool aliveOnly = true)
    {
        List<HeroCombatController> result = new List<HeroCombatController>();
        BattleCell[,] grid = team == TeamSide.Ally ? allyCells : enemyCells;

        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                var occ = grid[r, c].Occupant;
                if (occ != null)
                {
                    if (!aliveOnly || !occ.IsDead)
                    {
                        result.Add(occ);
                    }
                }
            }
        }
        return result;
    }

    public List<HeroCombatController> GetAllAliveHeroes()
    {
        var list = GetHeroes(TeamSide.Ally, aliveOnly: true);
        list.AddRange(GetHeroes(TeamSide.Enemy, aliveOnly: true));
        return list;
    }

    // ── TRA CỨU THEO HÀNG / CỘT / VÙNG ẢNH HƯỞNG ────────────────────────────

    public List<BattleCell> GetRowCells(int row, TeamSide team)
    {
        List<BattleCell> cells = new List<BattleCell>();
        if (row < 0 || row >= Rows) return cells;

        for (int c = 0; c < Columns; c++)
        {
            cells.Add(GetCell(row, c, team));
        }
        return cells;
    }

    public List<BattleCell> GetColumnCells(int col, TeamSide team)
    {
        List<BattleCell> cells = new List<BattleCell>();
        if (col < 0 || col >= Columns) return cells;

        for (int r = 0; r < Rows; r++)
        {
            cells.Add(GetCell(r, col, team));
        }
        return cells;
    }

    public List<BattleCell> GetCrossCells(int centerRow, int centerCol, TeamSide team)
    {
        List<BattleCell> cells = new List<BattleCell>();
        BattleCell center = GetCell(centerRow, centerCol, team);
        if (center != null) cells.Add(center);

        int[] dr = { -1, 1, 0, 0 };
        int[] dc = { 0, 0, -1, 1 };

        for (int i = 0; i < 4; i++)
        {
            BattleCell neighbor = GetCell(centerRow + dr[i], centerCol + dc[i], team);
            if (neighbor != null) cells.Add(neighbor);
        }
        return cells;
    }

    // ── CONSOLE ASCII VIEW ───────────────────────────────────────────────────

    public string GetAsciiGrid(HeroCombatController activeHero = null, HeroCombatController targetHero = null)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("╔═══════════════════════════════ ALLY 3x3 ═══════════════════════════════╗   ╔═══════════════════════════════ ENEMY 3x3 ══════════════════════════════╗");

        string[] rowLabels = {
            "Tiền Tuyến  (Row 0 - Frontline)",
            "Trung Tuyến (Row 1 - Midline)",
            "Hậu Phương  (Row 2 - Backline)"
        };

        for (int r = 0; r < Rows; r++)
        {
            string label = r < rowLabels.Length ? rowLabels[r] : $"Hàng {r} (Row {r})";
            sb.AppendLine($"║ {label,-71}║   ║ {label,-71}║");

            string allyRowStr = FormatRowCells(r, TeamSide.Ally, activeHero, targetHero);
            string enemyRowStr = FormatRowCells(r, TeamSide.Enemy, activeHero, targetHero);

            sb.AppendLine($"║ {allyRowStr} ║   ║ {enemyRowStr} ║");
            if (r < Rows - 1)
            {
                sb.AppendLine("╟────────────────────────────────────────────────────────────────────────╢   ╟────────────────────────────────────────────────────────────────────────╢");
            }
        }

        sb.AppendLine("╚════════════════════════════════════════════════════════════════════════╝   ╚════════════════════════════════════════════════════════════════════════╝");
        return sb.ToString();
    }

    private string FormatRowCells(int row, TeamSide team, HeroCombatController activeHero, HeroCombatController targetHero)
    {
        List<string> cellStrs = new List<string>();
        for (int c = 0; c < Columns; c++)
        {
            var cell = GetCell(row, c, team);
            string label;

            if (cell.IsOccupied)
            {
                var h = cell.Occupant;
                string marker = "";
                if (h == activeHero) marker = "▶ ";
                else if (h == targetHero) marker = "🎯 ";

                float hp = h.RuntimeStats != null ? h.RuntimeStats.CurrentHp : 0;
                float maxHp = h.RuntimeStats != null ? h.RuntimeStats.MaxHp : 0;
                float rage = h.RuntimeStats != null ? h.RuntimeStats.CurrentRage : 0;

                string unitName = h.name.Length > 10 ? h.name.Substring(0, 9) + "." : h.name;
                label = $"[{marker}{unitName} | {hp:F0}HP | {rage:F0}R]";
            }
            else
            {
                label = $"[    (Trống C{c})    ]";
            }

            cellStrs.Add(label.PadRight(22));
        }

        return string.Join(" ", cellStrs);
    }
}
