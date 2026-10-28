using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// [Service/Selector] Bộ chọn mục tiêu chiến đấu thông minh trên Lưới 3x3 (Grid Target Selector).
/// <para>
/// <b>Quy tắc Chọn Mục Tiêu Mặc Định:</b>
/// <list type="number">
///   <item><b>Duyệt theo từng hàng từ gần ra xa</b>: Xét tuần tự Hàng 0 (Tiền Tuyến) ➔ Hàng 1 (Trung Tuyến) ➔ Hàng 2 (Hậu Phương).</item>
///   <item><b>Ưu tiên Đối Diện</b>: Tại hàng đang xét, nếu có kẻ địch đứng cùng Cột (Col) với người đánh ➔ Chọn ngay kẻ địch này.</item>
///   <item><b>Gần Nhất cùng hàng</b>: Nếu tại hàng đang xét không có ai đối diện ➔ Chọn kẻ địch có khoảng cách Cột gần nhất (|Col_địch - Col_ta| nhỏ nhất).</item>
///   <item><b>Chuyển hàng</b>: Chỉ khi toàn bộ hàng hiện tại không còn ai còn sống thì mới chuyển sang hàng tiếp theo.</item>
/// </list>
/// </para>
/// </summary>
public static class GridTargetSelector
{
    public const int MAX_ROWS = 3;
    public const int MAX_COLUMNS = 3;

    /// <summary>
    /// Tìm mục tiêu mặc định cho nhân vật theo quy tắc Đối Diện ➔ Gần Nhất từng hàng.
    /// Tự động duyệt từ Row 0 (Tiền Tuyến) đến Row 2 (Hậu Phương) theo quy chuẩn 3x3.
    /// </summary>
    public static HeroCombatController SelectDefaultTarget(
        HeroCombatController caster, 
        List<HeroCombatController> enemies)
    {
        if (caster == null || enemies == null || enemies.Count == 0) return null;

        int casterCol = caster.GridColumn;

        // Duyệt lần lượt theo từng Hàng: Row 0 (Tiền Tuyến) -> Row 1 (Trung Tuyến) -> Row 2 (Hậu Phương)
        for (int row = 0; row < MAX_ROWS; row++)
        {
            var rowEnemies = enemies.Where(e => e != null && !e.IsDead && e.GridRow == row).ToList();
            if (rowEnemies.Count == 0) continue; // Hàng này trống -> Xét tiếp hàng sau

            // 1. Ưu tiên số 1: Kẻ địch ĐỐI DIỆN cùng Cột ở hàng này
            var facingEnemy = rowEnemies.FirstOrDefault(e => e.GridColumn == casterCol);
            if (facingEnemy != null)
            {
                return facingEnemy;
            }

            // 2. Ưu tiên số 2: Kẻ địch có Cột GẦN NHẤT ở hàng này (|e.GridColumn - casterCol| nhỏ nhất)
            var nearestEnemy = rowEnemies
                .OrderBy(e => Mathf.Abs(e.GridColumn - casterCol))
                .ThenBy(e => e.GridColumn) // Nếu khoảng cách bằng nhau (Col 0 và Col 2) -> Ưu tiên Col bên trái
                .FirstOrDefault();

            return nearestEnemy;
        }

        // Fallback an toàn nếu có unit ngoài lưới 3x3
        return enemies.FirstOrDefault(e => e != null && !e.IsDead);
    }

    /// <summary>
    /// Tìm mục tiêu đối diện hoặc gần nhất tại một Hàng cụ thể (dành cho chiêu nhắm thẳng vào Hàng Sau / Hàng Giữa).
    /// </summary>
    public static HeroCombatController SelectTargetInSpecificRow(
        int targetRow, 
        HeroCombatController caster, 
        List<HeroCombatController> enemies)
    {
        if (enemies == null || enemies.Count == 0) return null;

        int casterCol = caster != null ? caster.GridColumn : 1;
        var rowEnemies = enemies.Where(e => e != null && !e.IsDead && e.GridRow == targetRow).ToList();

        if (rowEnemies.Count > 0)
        {
            var facing = rowEnemies.FirstOrDefault(e => e.GridColumn == casterCol);
            if (facing != null) return facing;

            return rowEnemies.OrderBy(e => Mathf.Abs(e.GridColumn - casterCol))
                             .ThenBy(e => e.GridColumn)
                             .FirstOrDefault();
        }

        // Nếu hàng đó không có ai -> Fallback theo quy tắc thông thường
        return SelectDefaultTarget(caster, enemies);
    }

    /// <summary>
    /// Xuất danh sách thứ tự ưu tiên nhắm bắn của toàn bộ kẻ địch đối với một tướng ra Console.
    /// </summary>
    public static List<HeroCombatController> GetTargetPriorityList(
        HeroCombatController caster, 
        List<HeroCombatController> enemies)
    {
        List<HeroCombatController> list = new List<HeroCombatController>();
        if (caster == null || enemies == null) return list;

        int casterCol = caster.GridColumn;

        for (int r = 0; r < MAX_ROWS; r++)
        {
            var rowEnemies = enemies.Where(e => e != null && !e.IsDead && e.GridRow == r).ToList();
            if (rowEnemies.Count == 0) continue;

            var sortedRow = rowEnemies
                .OrderBy(e => e.GridColumn == casterCol ? 0 : 1) // Đối diện lên trước
                .ThenBy(e => Mathf.Abs(e.GridColumn - casterCol))  // Gần nhất lên tiếp
                .ThenBy(e => e.GridColumn);

            list.AddRange(sortedRow);
        }

        return list;
    }

    /// <summary>
    /// Lấy toàn bộ kẻ địch còn sống ở hàng gần nhất (Tiền tuyến còn sống -> Trung tuyến -> Hậu phương).
    /// Áp dụng cho quy tắc chọn mục tiêu từng hàng: không được đánh vượt hàng khi hàng trước còn địch.
    /// </summary>
    public static List<HeroCombatController> GetFrontmostRowEnemies(List<HeroCombatController> enemies)
    {
        if (enemies == null || enemies.Count == 0) return new List<HeroCombatController>();

        for (int r = 0; r < MAX_ROWS; r++)
        {
            var rowEnemies = enemies.Where(e => e != null && !e.IsDead && e.GridRow == r).ToList();
            if (rowEnemies.Count > 0)
            {
                return rowEnemies;
            }
        }

        return enemies.Where(e => e != null && !e.IsDead).ToList();
    }

    /// <summary>
    /// Lấy toàn bộ kẻ địch còn sống ở hàng xa nhất (Hậu phương -> Trung tuyến -> Tiền tuyến).
    /// Áp dụng cho các chiêu thức sát thủ móc lốp nhắm vào hàng sau.
    /// </summary>
    public static List<HeroCombatController> GetBackmostRowEnemies(List<HeroCombatController> enemies)
    {
        if (enemies == null || enemies.Count == 0) return new List<HeroCombatController>();

        for (int r = MAX_ROWS - 1; r >= 0; r--)
        {
            var rowEnemies = enemies.Where(e => e != null && !e.IsDead && e.GridRow == r).ToList();
            if (rowEnemies.Count > 0)
            {
                return rowEnemies;
            }
        }

        return enemies.Where(e => e != null && !e.IsDead).ToList();
    }

    /// <summary>
    /// Lấy kẻ địch tại một hàng chỉ định, nếu hàng đó đã hết địch thì lùi về hàng gần nhất còn sống.
    /// </summary>
    public static List<HeroCombatController> GetEnemiesInRowOrFallback(int targetRow, List<HeroCombatController> enemies)
    {
        if (enemies == null || enemies.Count == 0) return new List<HeroCombatController>();

        var rowEnemies = enemies.Where(e => e != null && !e.IsDead && e.GridRow == targetRow).ToList();
        if (rowEnemies.Count > 0) return rowEnemies;

        return GetFrontmostRowEnemies(enemies);
    }
}
