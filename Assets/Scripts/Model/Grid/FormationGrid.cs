using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// [Model] Quản lý Lưới Thiết Lập Đội Hình 3x3 (Formation Setup Grid).
/// Dùng cho giao diện trước trận đấu: Sắp xếp vị trí 3x3 (Tiền tuyến, Trung tuyến, Hậu phương),
/// giới hạn số lượng tướng xuất trận, hoán đổi vị trí, và chuyển đổi sang BattleGrid khi vào trận.
/// </summary>
public class FormationGrid
{
    public const int DEFAULT_ROWS = 3;
    public const int DEFAULT_COLUMNS = 3;
    public const int DEFAULT_MAX_HEROES = 5;

    public int Rows { get; }
    public int Columns { get; }
    public int MaxHeroes { get; set; }

    private readonly FormationSlot[,] slots;

    public int OccupiedCount
    {
        get
        {
            int count = 0;
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Columns; c++)
                {
                    if (slots[r, c].IsOccupied) count++;
                }
            }
            return count;
        }
    }

    public bool IsFull => OccupiedCount >= MaxHeroes;
    public bool IsEmpty => OccupiedCount == 0;

    public event Action OnFormationChanged;

    public FormationGrid(int rows = DEFAULT_ROWS, int columns = DEFAULT_COLUMNS, int maxHeroes = DEFAULT_MAX_HEROES)
    {
        Rows = rows;
        Columns = columns;
        MaxHeroes = maxHeroes;

        slots = new FormationSlot[Rows, Columns];
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                slots[r, c] = new FormationSlot(r, c);
                slots[r, c].OnSlotChanged += (_) => OnFormationChanged?.Invoke();
            }
        }
    }

    // ── TRA CỨU SLOT (SLOT LOOKUP) ───────────────────────────────────────────

    public FormationSlot GetSlot(int row, int col)
    {
        if (row < 0 || row >= Rows || col < 0 || col >= Columns)
            return null;

        return slots[row, col];
    }

    public FormationSlot GetSlot(GridPosition pos)
    {
        return GetSlot(pos.Row, pos.Column);
    }

    public FormationSlot FindHeroSlot(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return null;

        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                if (slots[r, c].HeroId == heroId) return slots[r, c];
            }
        }
        return null;
    }

    public FormationSlot FindHeroSlot(HeroStats stats)
    {
        if (stats == null) return null;
        return FindHeroSlot(stats.HeroId);
    }

    public List<FormationSlot> GetOccupiedSlots()
    {
        List<FormationSlot> result = new List<FormationSlot>();
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                if (slots[r, c].IsOccupied)
                {
                    result.Add(slots[r, c]);
                }
            }
        }
        return result;
    }

    // ── THAO TÁC ĐỘI HÌNH (FORMATION OPERATIONS) ─────────────────────────────

    /// <summary>
    /// Gán một Tướng vào vị trí [Row, Column] trong đội hình.
    /// Nếu tướng đã có ở vị trí khác, sẽ tự động chuyển vị trí.
    /// </summary>
    public bool AssignHero(HeroStats stats, int row, int col, UserHeroData userData = null)
    {
        if (stats == null) return false;

        FormationSlot targetSlot = GetSlot(row, col);
        if (targetSlot == null)
        {
            Debug.LogError($"[FormationGrid] Vị trí [{row}, {col}] nằm ngoài phạm vi 3x3!");
            return false;
        }

        FormationSlot currentSlot = FindHeroSlot(stats);
        if (currentSlot == targetSlot) return true;

        // Nếu là tướng mới mà đội hình đã đầy
        if (currentSlot == null && IsFull && !targetSlot.IsOccupied)
        {
            Debug.LogWarning($"[FormationGrid] Đội hình đã đạt giới hạn tối đa ({MaxHeroes} tướng)!");
            return false;
        }

        // Nếu ô mục tiêu đang có tướng khác -> hoán đổi
        if (targetSlot.IsOccupied && currentSlot != null)
        {
            SwapSlots(currentSlot.Row, currentSlot.Column, targetSlot.Row, targetSlot.Column);
            return true;
        }

        // Giải phóng ô cũ nếu có
        currentSlot?.Clear();

        // Gán vào ô mới
        targetSlot.Assign(stats, userData);
        return true;
    }

    /// <summary>
    /// Gán một Tướng theo mã heroId vào vị trí [Row, Column] trong đội hình.
    /// </summary>
    public bool AssignHero(string heroId, int row, int col, UserHeroData userData = null)
    {
        if (string.IsNullOrEmpty(heroId)) return false;

        FormationSlot targetSlot = GetSlot(row, col);
        if (targetSlot == null)
        {
            Debug.LogError($"[FormationGrid] Vị trí [{row}, {col}] nằm ngoài phạm vi 3x3!");
            return false;
        }

        FormationSlot currentSlot = FindHeroSlot(heroId);
        if (currentSlot == targetSlot) return true;

        if (currentSlot == null && IsFull && !targetSlot.IsOccupied)
        {
            Debug.LogWarning($"[FormationGrid] Đội hình đã đạt giới hạn tối đa ({MaxHeroes} tướng)!");
            return false;
        }

        if (targetSlot.IsOccupied && currentSlot != null)
        {
            SwapSlots(currentSlot.Row, currentSlot.Column, targetSlot.Row, targetSlot.Column);
            return true;
        }

        currentSlot?.Clear();
        targetSlot.Assign(heroId, userData);
        return true;
    }

    /// <summary>
    /// Gỡ Tướng khỏi vị trí [Row, Column].
    /// </summary>
    public bool RemoveAt(int row, int col)
    {
        FormationSlot slot = GetSlot(row, col);
        if (slot != null && slot.IsOccupied)
        {
            slot.Clear();
            return true;
        }
        return false;
    }

    /// <summary>
    /// Gỡ Tướng theo HeroId khỏi đội hình.
    /// </summary>
    public bool RemoveHero(string heroId)
    {
        FormationSlot slot = FindHeroSlot(heroId);
        if (slot != null)
        {
            slot.Clear();
            return true;
        }
        return false;
    }

    /// <summary>
    /// Hoán đổi vị trí giữa 2 ô trên Lưới Đội Hình.
    /// </summary>
    public bool SwapSlots(int r1, int c1, int r2, int c2)
    {
        FormationSlot slot1 = GetSlot(r1, c1);
        FormationSlot slot2 = GetSlot(r2, c2);

        if (slot1 == null || slot2 == null) return false;

        var tempStats = slot1.HeroStats;
        var tempId = slot1.HeroId;
        var tempData = slot1.UserData;

        if (slot2.HeroStats != null) slot1.Assign(slot2.HeroStats, slot2.UserData);
        else if (!string.IsNullOrEmpty(slot2.HeroId)) slot1.Assign(slot2.HeroId, slot2.UserData);
        else slot1.Clear();

        if (tempStats != null) slot2.Assign(tempStats, tempData);
        else if (!string.IsNullOrEmpty(tempId)) slot2.Assign(tempId, tempData);
        else slot2.Clear();

        return true;
    }

    /// <summary>
    /// Xóa toàn bộ đội hình hiện tại.
    /// </summary>
    public void ClearFormation()
    {
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                slots[r, c].Clear();
            }
        }
    }

    // ── CHUYỂN ĐỔI SANG BATTLE GRID (EXPORT TO BATTLE) ────────────────────────

    /// <summary>
    /// Chuyển đổi toàn bộ thiết lập đội hình sang Lưới Chiến Đấu (BattleGrid 3x3) trực tiếp 1:1.
    /// </summary>
    public void ApplyToBattleGrid(
        BattleGrid battleGrid, 
        TeamSide team, 
        Func<FormationSlot, HeroCombatController> heroSpawner)
    {
        if (battleGrid == null || heroSpawner == null) return;

        var occupied = GetOccupiedSlots();
        foreach (var slot in occupied)
        {
            HeroCombatController controller = heroSpawner(slot);
            if (controller != null)
            {
                battleGrid.PlaceHero(controller, slot.Row, slot.Column, team);
            }
        }
    }

    // ── CONSOLE ASCII VIEW ───────────────────────────────────────────────────

    /// <summary>
    /// Xuất chuỗi hiển thị giao diện sắp xếp đội hình 3x3 ra Console.
    /// </summary>
    public string GetAsciiFormationView()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("╔═════════════════════════════ SETUP TRẬN HÌNH 3x3 ═════════════════════════════╗");
        sb.AppendLine($"║ Số lượng tướng: [{OccupiedCount}/{MaxHeroes}]                                                           ║");
        sb.AppendLine("╟───────────────────────────────────────────────────────────────────────────────╢");

        string[] rowLabels = { "Hàng Trước (Tiền Tuyến - Row 0)", "Hàng Giữa  (Trung Tuyến - Row 1)", "Hàng Sau   (Hậu Phương - Row 2)" };

        for (int r = 0; r < Rows; r++)
        {
            sb.AppendLine($"║ {rowLabels[r],-77} ║");

            List<string> rowStrs = new List<string>();
            for (int c = 0; c < Columns; c++)
            {
                var slot = slots[r, c];
                string label;
                if (slot.IsOccupied)
                {
                    string name = slot.HeroStats != null ? slot.HeroStats.HeroName : slot.HeroId;
                    if (name.Length > 12) name = name.Substring(0, 11) + ".";
                    label = $"[⚔️ {name,-12}]";
                }
                else
                {
                    label = $"[   (Trống C{c})   ]";
                }
                rowStrs.Add(label.PadRight(24));
            }

            sb.AppendLine($"║ {string.Join(" ", rowStrs)} ║");
            if (r < Rows - 1)
            {
                sb.AppendLine("╟───────────────────────────────────────────────────────────────────────────────╢");
            }
        }

        sb.AppendLine("╚═══════════════════════════════════════════════════════════════════════════════╝");
        return sb.ToString();
    }
}
