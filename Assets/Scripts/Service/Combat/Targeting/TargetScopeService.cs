using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// [Service] Dịch vụ xử lý, định tuyến và phân giải mục tiêu chiến đấu dựa trên TargetScope và Trận hình Lưới 3x3 (9 ô).
/// <para>
/// Hàng ngang (Row): 0 = Hàng Trước (Front), 1 = Hàng Giữa (Mid), 2 = Hàng Sau (Back).
/// Cột dọc (Column): 0 = Cột Trái, 1 = Cột Giữa, 2 = Cột Phải.
/// </para>
/// </summary>
public class TargetScopeService : ITargetScopeService
{
    private static TargetScopeService instance;
    public static TargetScopeService Instance => instance ??= new TargetScopeService();

    // ── 1. LẤY DANH SÁCH MỤC TIÊU BỊ ẢNH HƯỞNG TRONG LƯỚI 3x3 ────────────────
    public List<HeroCombatController> GetAffectedTargets(
        TargetScope scope,
        HeroCombatController caster,
        HeroCombatController mainTarget,
        List<HeroCombatController> allAllies,
        List<HeroCombatController> allEnemies)
    {
        List<HeroCombatController> targets = new List<HeroCombatController>();
        allAllies ??= new List<HeroCombatController>();
        allEnemies ??= new List<HeroCombatController>();

        switch (scope)
        {
            // ── Nhóm Tấn Công Kẻ Địch ──────────────────────────────────
            case TargetScope.SingleEnemy:
                if (mainTarget != null && !mainTarget.IsDead)
                {
                    targets.Add(mainTarget);
                }
                break;

            // 1. Cùng Hàng Ngang (Row 0, 1 hoặc 2)
            case TargetScope.EnemyRow:
                if (mainTarget != null)
                {
                    targets.AddRange(allEnemies.Where(e => e != null && !e.IsDead && e.GridRow == mainTarget.GridRow));
                }
                if (targets.Count == 0 && mainTarget != null && !mainTarget.IsDead)
                {
                    targets.Add(mainTarget);
                }
                break;

            // 2. Cùng Cột Dọc (Col 0, 1 hoặc 2 - Xuyên 3 hàng từ trước ra sau)
            case TargetScope.EnemyColumn:
                if (mainTarget != null)
                {
                    targets.AddRange(allEnemies.Where(e => e != null && !e.IsDead && e.GridColumn == mainTarget.GridColumn));
                }
                if (targets.Count == 0 && mainTarget != null && !mainTarget.IsDead)
                {
                    targets.Add(mainTarget);
                }
                break;

            // 3. Toàn bộ Hàng Trước (Row 0 Tiền Tuyến -> Row 1 -> Row 2)
            case TargetScope.FrontRowEnemies:
                targets.AddRange(allEnemies.Where(e => e != null && !e.IsDead && e.GridRow == 0));
                if (targets.Count == 0) targets.AddRange(allEnemies.Where(e => e != null && !e.IsDead && e.GridRow == 1));
                if (targets.Count == 0) targets.AddRange(allEnemies.Where(e => e != null && !e.IsDead && e.GridRow == 2));
                break;

            // 4. Toàn bộ Hàng Giữa (Row 1 Trung Tuyến -> Row 0 -> Row 2)
            case TargetScope.MidRowEnemies:
                targets.AddRange(allEnemies.Where(e => e != null && !e.IsDead && e.GridRow == 1));
                if (targets.Count == 0) targets.AddRange(allEnemies.Where(e => e != null && !e.IsDead && e.GridRow == 0));
                if (targets.Count == 0) targets.AddRange(allEnemies.Where(e => e != null && !e.IsDead && e.GridRow == 2));
                break;

            // 5. Toàn bộ Hàng Sau (Row 2 Hậu Phương -> Row 1 -> Row 0)
            case TargetScope.BackRowEnemies:
                targets.AddRange(allEnemies.Where(e => e != null && !e.IsDead && e.GridRow == 2));
                if (targets.Count == 0) targets.AddRange(allEnemies.Where(e => e != null && !e.IsDead && e.GridRow == 1));
                if (targets.Count == 0) targets.AddRange(allEnemies.Where(e => e != null && !e.IsDead && e.GridRow == 0));
                break;

            // 6. Chém Lan Cùng Hàng (Mục tiêu chính + ô trái/phải)
            case TargetScope.AdjacentEnemies:
                if (mainTarget != null && !mainTarget.IsDead)
                {
                    targets.Add(mainTarget);
                    var adj = allEnemies.Where(e => e != null && !e.IsDead && e != mainTarget &&
                                                    e.GridRow == mainTarget.GridRow &&
                                                    Mathf.Abs(e.GridColumn - mainTarget.GridColumn) == 1);
                    targets.AddRange(adj);
                }
                break;

            // 7. Hình Chữ Thập (Cross: Mục tiêu chính + Trên, Dưới, Trái, Phải trong 3x3)
            case TargetScope.CrossEnemies:
                if (mainTarget != null && !mainTarget.IsDead)
                {
                    targets.Add(mainTarget);
                    var cross = allEnemies.Where(e => e != null && !e.IsDead && e != mainTarget &&
                                                      Mathf.Abs(e.GridRow - mainTarget.GridRow) + Mathf.Abs(e.GridColumn - mainTarget.GridColumn) == 1);
                    targets.AddRange(cross);
                }
                break;

            // 7b. Đường Chéo (Diagonal: Mục tiêu chính + các kẻ địch nằm trên đường chéo qua mục tiêu trong lưới 3x3)
            case TargetScope.DiagonalEnemies:
                if (mainTarget != null && !mainTarget.IsDead)
                {
                    targets.Add(mainTarget);
                    // Đường chéo chính: Row == Col; Đường chéo phụ: Row + Col == 2
                    bool onMainDiag = (mainTarget.GridRow == mainTarget.GridColumn);
                    bool onAntiDiag = (mainTarget.GridRow + mainTarget.GridColumn == 2);

                    var diag = allEnemies.Where(e => e != null && !e.IsDead && e != mainTarget &&
                        ((onMainDiag && e.GridRow == e.GridColumn) ||
                         (onAntiDiag && (e.GridRow + e.GridColumn == 2)) ||
                         (!onMainDiag && !onAntiDiag && (Mathf.Abs(e.GridRow - mainTarget.GridRow) == Mathf.Abs(e.GridColumn - mainTarget.GridColumn)))));
                    targets.AddRange(diag);
                }
                break;

            // 8. Toàn bộ Lưới 3x3 (Toàn Sân)
            case TargetScope.AllEnemies:
                targets.AddRange(allEnemies.Where(e => e != null && !e.IsDead));
                break;

            case TargetScope.LowestHpEnemy:
                var lowestEnemy = allEnemies
                    .Where(e => e != null && !e.IsDead && e.RuntimeStats != null)
                    .OrderBy(e => e.RuntimeStats.HpNormalized)
                    .FirstOrDefault();
                if (lowestEnemy != null) targets.Add(lowestEnemy);
                break;

            case TargetScope.RandomEnemy:
                var aliveEnemies = allEnemies.Where(e => e != null && !e.IsDead).ToList();
                if (aliveEnemies.Count > 0)
                {
                    targets.Add(aliveEnemies[Random.Range(0, aliveEnemies.Count)]);
                }
                break;

            // ── Nhóm Hỗ Trợ / Hồi Máu Đồng Đội ─────────────────────────
            case TargetScope.Self:
                if (caster != null && !caster.IsDead)
                {
                    targets.Add(caster);
                }
                break;

            case TargetScope.SingleAlly:
                if (mainTarget != null && !mainTarget.IsDead)
                {
                    targets.Add(mainTarget);
                }
                break;

            case TargetScope.LowestHpAlly:
                var lowestAlly = allAllies
                    .Where(a => a != null && !a.IsDead && a.RuntimeStats != null)
                    .OrderBy(a => a.RuntimeStats.HpNormalized)
                    .FirstOrDefault();
                if (lowestAlly != null) targets.Add(lowestAlly);
                break;

            case TargetScope.AllAllies:
                targets.AddRange(allAllies.Where(a => a != null && !a.IsDead));
                break;
        }

        return targets;
    }

    // ── 2. LẤY DANH SÁCH MỤC TIÊU CÓ THỂ CLICK CHỌN TRÊN UI ────────────────
    public List<HeroCombatController> GetSelectableTargets(
        TargetScope scope,
        HeroCombatController caster,
        List<HeroCombatController> allAllies,
        List<HeroCombatController> allEnemies,
        bool allowFreeTargeting = false)
    {
        allAllies ??= new List<HeroCombatController>();
        allEnemies ??= new List<HeroCombatController>();

        if (IsOffensive(scope))
        {
            // A. KỸ NĂNG ĐẶC BIỆT: Cho phép tự do chọn toàn bộ kẻ địch trên sân
            if (allowFreeTargeting || scope == TargetScope.AllEnemies)
            {
                return allEnemies.Where(e => e != null && !e.IsDead).ToList();
            }

            // B. KỸ NĂNG ĐẶC BIỆT: Nhắm vào Hàng Sau (Back Row - Sát thủ móc lốp)
            if (scope == TargetScope.BackRowEnemies)
            {
                return GridTargetSelector.GetBackmostRowEnemies(allEnemies);
            }

            // C. KỸ NĂNG ĐẶC BIỆT: Nhắm vào Hàng Giữa (Mid Row)
            if (scope == TargetScope.MidRowEnemies)
            {
                return GridTargetSelector.GetEnemiesInRowOrFallback(1, allEnemies);
            }

            // D. KỸ NĂNG ĐẶC BIỆT: Nhắm vào Hàng Trước (Front Row)
            if (scope == TargetScope.FrontRowEnemies)
            {
                return GridTargetSelector.GetEnemiesInRowOrFallback(0, allEnemies);
            }

            // E. KỸ NĂNG ĐẶC BIỆT: Nhắm vào kẻ địch thấp máu nhất
            if (scope == TargetScope.LowestHpEnemy)
            {
                var lowest = allEnemies.Where(e => e != null && !e.IsDead && e.RuntimeStats != null)
                                       .OrderBy(e => e.RuntimeStats.HpNormalized)
                                       .FirstOrDefault();
                return lowest != null ? new List<HeroCombatController> { lowest } : new List<HeroCombatController>();
            }

            // F. NGUYÊN TẮC CHỌN TỪNG HÀNG (SingleEnemy, EnemyRow, EnemyColumn, Adjacent, Cross, Diagonal...):
            // Xét tuần tự từ hàng gần ra xa: Row 0 (Tiền Tuyến) -> Row 1 (Trung Tuyến) -> Row 2 (Hậu Phương).
            // Hàng trước còn ai thì người chơi chỉ được chọn các mục tiêu trong hàng đó!
            return GridTargetSelector.GetFrontmostRowEnemies(allEnemies);
        }
        else if (scope == TargetScope.Self)
        {
            return caster != null && !caster.IsDead ? new List<HeroCombatController> { caster } : new List<HeroCombatController>();
        }
        else if (scope == TargetScope.LowestHpAlly)
        {
            // Tự động tìm và khóa duy nhất đồng đội có % HP thấp nhất hiện tại
            var lowest = allAllies.Where(a => a != null && !a.IsDead && a.RuntimeStats != null)
                                  .OrderBy(a => a.RuntimeStats.HpNormalized)
                                  .FirstOrDefault();
            return lowest != null ? new List<HeroCombatController> { lowest } : new List<HeroCombatController>();
        }
        else
        {
            // Phe đồng đội (SingleAlly, AllAllies...): Có thể chọn bất kỳ đồng đội nào còn sống
            return allAllies.Where(a => a != null && !a.IsDead).ToList();
        }
    }

    // ── 3. TỰ ĐỘNG TÌM MỤC TIÊU TỐI ƯU (CHO AUTO / AI TRONG LƯỚI 3x3) ───────
    public HeroCombatController GetDefaultTarget(
        TargetScope scope,
        HeroCombatController caster,
        List<HeroCombatController> allAllies,
        List<HeroCombatController> allEnemies)
    {
        allAllies ??= new List<HeroCombatController>();
        allEnemies ??= new List<HeroCombatController>();

        switch (scope)
        {
            case TargetScope.LowestHpEnemy:
                return allEnemies.Where(e => e != null && !e.IsDead && e.RuntimeStats != null)
                                 .OrderBy(e => e.RuntimeStats.HpNormalized)
                                 .FirstOrDefault();

            case TargetScope.LowestHpAlly:
                return allAllies.Where(a => a != null && !a.IsDead && a.RuntimeStats != null)
                                .OrderBy(a => a.RuntimeStats.HpNormalized)
                                .FirstOrDefault();

            case TargetScope.Self:
                return caster;

            case TargetScope.SingleAlly:
            case TargetScope.AllAllies:
                return allAllies.Where(a => a != null && !a.IsDead && a.RuntimeStats != null)
                                .OrderBy(a => a.RuntimeStats.HpNormalized)
                                .FirstOrDefault();

            case TargetScope.BackRowEnemies:
                return GridTargetSelector.SelectTargetInSpecificRow(2, caster, allEnemies);

            case TargetScope.MidRowEnemies:
                return GridTargetSelector.SelectTargetInSpecificRow(1, caster, allEnemies);

            case TargetScope.FrontRowEnemies:
                return GridTargetSelector.SelectTargetInSpecificRow(0, caster, allEnemies);

            case TargetScope.EnemyRow:
            case TargetScope.EnemyColumn:
            case TargetScope.CrossEnemies:
            case TargetScope.DiagonalEnemies:
            case TargetScope.SingleEnemy:
            case TargetScope.AdjacentEnemies:
            case TargetScope.AllEnemies:
            default:
                // Áp dụng quy tắc chuẩn: Hàng gần nhất ➔ Đối diện (cùng Cột) ➔ Gần nhất cùng hàng
                return GridTargetSelector.SelectDefaultTarget(caster, allEnemies);
        }
    }

    // ── 4. PHÂN LOẠI CHIÊU THỨC ─────────────────────────────────────────────
    public bool IsOffensive(TargetScope scope)
    {
        switch (scope)
        {
            case TargetScope.SingleEnemy:
            case TargetScope.EnemyRow:
            case TargetScope.EnemyColumn:
            case TargetScope.FrontRowEnemies:
            case TargetScope.MidRowEnemies:
            case TargetScope.BackRowEnemies:
            case TargetScope.AdjacentEnemies:
            case TargetScope.CrossEnemies:
            case TargetScope.DiagonalEnemies:
            case TargetScope.AllEnemies:
            case TargetScope.LowestHpEnemy:
            case TargetScope.RandomEnemy:
                return true;

            default:
                return false;
        }
    }

    public bool IsSupport(TargetScope scope)
    {
        return !IsOffensive(scope);
    }
}
