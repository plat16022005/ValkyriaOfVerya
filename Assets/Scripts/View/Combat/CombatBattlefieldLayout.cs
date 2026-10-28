using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View / Layout] Quản lý biểu diễn không gian 3D của Lưới Trận Hình Chiến Đấu (Phe Ta và Phe Địch).
/// Thuộc tầng View trong kiến trúc MVC:
/// - Tính toán vị trí tâm ô 3D (Slot World Position) theo Row và Column trên chiến trường.
/// - Xoay hướng Tướng Phe Ta và Phe Địch đối diện trực tiếp nhau.
/// - Vẽ Gizmos trực quan trong Unity Scene View với màu Neon riêng biệt cho từng phe.
/// </summary>
public class CombatBattlefieldLayout : MonoBehaviour
{
    [Header("── Kích Thước Lưới (Grid Dimensions) ───────────")]
    [Tooltip("Số hàng của trận hình (mặc định 3: Tiền Tuyến, Trung Tuyến, Hậu Phương)")]
    [SerializeField] private int gridRows = 3;

    [Tooltip("Số cột của trận hình (mặc định 3: Cánh Trái, Trung Lộ, Cánh Phải)")]
    [SerializeField] private int gridColumns = 3;

    [Header("── Vị Trí Gốc Đội Hình (Grid Centers) ──────────────")]
    [Tooltip("Tọa độ trung tâm của Lưới Trận Hình Phe Ta (tương ứng Row 1 Trung Tuyến)")]
    [SerializeField] private Vector3 allyGridCenter = new Vector3(-3.5f, 0f, 0f);

    [Tooltip("Tọa độ trung tâm của Lưới Trận Hình Phe Địch (tương ứng Row 1 Trung Tuyến)")]
    [SerializeField] private Vector3 enemyGridCenter = new Vector3(3.5f, 0f, 0f);

    [Header("── Khoảng Cách Giữa Các Ô (Grid Spacing) ───────────")]
    [Tooltip("Khoảng cách giữa các hàng (Trục X: Row 0 gần tâm sân hơn, các hàng sau xa hơn)")]
    [SerializeField] private float rowSpacing = 2.2f;

    [Tooltip("Khoảng cách giữa các cột (Trục Z: Col 0 ở Cánh Trên +Z, Col 2 ở Cánh Dưới -Z đồng bộ trực tiếp giữa 2 phe)")]
    [SerializeField] private float colSpacing = 2.0f;

    [Tooltip("Độ cao chênh lệch sàn (Y-offset)")]
    [SerializeField] private float groundYOffset = 0.05f;

    [Header("── Tùy Chọn Slot Tùy Biến (Optional Custom Anchors) ─")]
    [Tooltip("Gán Root Transform của Phe Ta (nếu có trong Scene, script sẽ dùng làm gốc)")]
    [SerializeField] private Transform allyRootTransform;

    [Tooltip("Gán Root Transform của Phe Địch (nếu có trong Scene, script sẽ dùng làm gốc)")]
    [SerializeField] private Transform enemyRootTransform;

    [Header("── Hiển Thị Gizmos Trong Scene ─────────────────────")]
    [SerializeField] private bool showGizmos = true;
    [SerializeField] private Color allyGizmoColor = new Color(0f, 0.9f, 1f, 0.7f); // Neon Cyan
    [SerializeField] private Color enemyGizmoColor = new Color(1f, 0.3f, 0.3f, 0.7f); // Neon Red

    public int GridRows => gridRows;
    public int GridColumns => gridColumns;
    public Vector3 AllyCenter => allyRootTransform != null ? allyRootTransform.position : allyGridCenter;
    public Vector3 EnemyCenter => enemyRootTransform != null ? enemyRootTransform.position : enemyGridCenter;

    /// <summary>
    /// Lấy tọa độ 3D của ô theo (Row, Column) và TeamSide trên Lưới.
    /// Tự động căn chỉnh tâm theo cấu hình GridRows và GridColumns.
    /// </summary>
    public Vector3 GetSlotWorldPosition(int row, int column, TeamSide team)
    {
        Vector3 center = team == TeamSide.Ally ? AllyCenter : EnemyCenter;

        // Hướng từ đội hình nhìn sang đối phương (Phe Ta nhìn sang Phải +X, Phe Địch nhìn sang Trái -X)
        Vector3 forwardDir = (team == TeamSide.Ally) ? Vector3.right : Vector3.left;
        // Trục Cột đồng bộ giữa hai phe: Col 0 ở cùng một làn, đối diện trực tiếp nhau (Trục Z)
        Vector3 laneDir = Vector3.forward;

        // Tính khoảng lệch so với tâm lưới
        float centerRow = (gridRows - 1) / 2f;
        float centerCol = (gridColumns - 1) / 2f;

        // Row 0 là Tiền Tuyến (tiến về phía đối phương), các Row sau lùi dần về Hậu Phương
        float rowOffset = (centerRow - row) * rowSpacing;

        // Cột: Col 0 ở Cánh Trên (+Z), Col 1 ở Trung Lộ (0), Col 2 ở Cánh Dưới (-Z) đồng bộ hoàn toàn với Đội hình
        float colOffset = (centerCol - column) * colSpacing;

        Vector3 pos = center + (forwardDir * rowOffset) + (laneDir * colOffset);
        pos.y = center.y + groundYOffset;

        return pos;
    }

    /// <summary>
    /// Lấy góc xoay hướng mặt của nhân vật theo phe (Phe Ta nhìn sang Phe Địch, Phe Địch nhìn về Phe Ta).
    /// </summary>
    public Quaternion GetFacingRotation(TeamSide team)
    {
        Vector3 lookDir = (team == TeamSide.Ally) 
            ? (EnemyCenter - AllyCenter).normalized 
            : (AllyCenter - EnemyCenter).normalized;

        lookDir.y = 0; // Giữ thăng bằng trên mặt đất, không ngửa/cúi
        if (lookDir == Vector3.zero)
        {
            lookDir = team == TeamSide.Ally ? Vector3.right : Vector3.left;
        }

        return Quaternion.LookRotation(lookDir, Vector3.up);
    }

    /// <summary>
    /// Tính toán vị trí xuất chiêu của nhân vật trong không gian 3D dựa theo kiểu di chuyển của kỹ năng:
    /// <para>
    /// - StayInPlace: Đứng tại chỗ tấn công
    /// - InFrontOfTarget: Di chuyển đến trước mặt kẻ địch mục tiêu
    /// - InFrontOfEnemyRow: Đứng trước hàng ngang của địch (tại trung tâm hàng đó)
    /// - InFrontOfEnemyColumn: Đứng trước cột dọc của địch (tại tiền tuyến của cột đó)
    /// - InFrontOfEnemyFormation: Đứng trước toàn bộ đội hình địch (tại trung tâm tiền tuyến địch)
    /// </para>
    /// </summary>
    public Vector3 GetSkillAttackPosition(
        HeroCombatController attacker, 
        HeroCombatController mainTarget, 
        SkillMovementType movementType, 
        float meleeOffset = 1.3f, 
        float formationOffset = 1.6f)
    {
        if (movementType == SkillMovementType.StayInPlace || attacker == null)
        {
            return attacker != null ? attacker.transform.position : Vector3.zero;
        }

        TeamSide attackerTeam = attacker.Team;
        TeamSide defenderTeam = (mainTarget != null && mainTarget.Team != attackerTeam)
            ? mainTarget.Team
            : (attackerTeam == TeamSide.Ally ? TeamSide.Enemy : TeamSide.Ally);

        Vector3 forwardDir = (attackerTeam == TeamSide.Ally) ? Vector3.right : Vector3.left;

        switch (movementType)
        {
            case SkillMovementType.InFrontOfTarget:
            {
                if (mainTarget != null)
                {
                    Vector3 targetPos = mainTarget.transform.position;
                    Vector3 dest = targetPos - (forwardDir * meleeOffset);
                    dest.y = attacker.transform.position.y;
                    return dest;
                }
                goto case SkillMovementType.InFrontOfEnemyFormation;
            }

            case SkillMovementType.InFrontOfEnemyRow:
            {
                int targetRow = (mainTarget != null) ? Mathf.Clamp(mainTarget.GridRow, 0, gridRows - 1) : 0;
                int centerCol = (gridColumns - 1) / 2;
                Vector3 rowCenterSlot = GetSlotWorldPosition(targetRow, centerCol, defenderTeam);
                Vector3 dest = rowCenterSlot - (forwardDir * meleeOffset);
                dest.y = attacker.transform.position.y;
                return dest;
            }

            case SkillMovementType.InFrontOfEnemyColumn:
            {
                int targetCol = (mainTarget != null) ? Mathf.Clamp(mainTarget.GridColumn, 0, gridColumns - 1) : 1;
                Vector3 colFrontSlot = GetSlotWorldPosition(0, targetCol, defenderTeam);
                Vector3 dest = colFrontSlot - (forwardDir * meleeOffset);
                dest.y = attacker.transform.position.y;
                return dest;
            }

            case SkillMovementType.InFrontOfEnemyFormation:
            default:
            {
                int centerCol = (gridColumns - 1) / 2;
                Vector3 formationFrontSlot = GetSlotWorldPosition(0, centerCol, defenderTeam);
                Vector3 dest = formationFrontSlot - (forwardDir * formationOffset);
                dest.y = attacker.transform.position.y;
                return dest;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────
    // Tính Toán Tọa Độ Lướt Đâm Xuyên Trong Chiêu (In-Action Dash Positions)
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Tính toán tọa độ kết thúc khi đâm xuyên qua mục tiêu đơn lẻ (Vị trí đứng sau lưng đối thủ).
    /// </summary>
    public Vector3 GetPierceTargetEndPosition(
        HeroCombatController attacker, 
        HeroCombatController target, 
        float passThroughOffset = 1.3f)
    {
        if (attacker == null) return Vector3.zero;
        if (target == null) return attacker.transform.position;

        TeamSide attackerTeam = attacker.Team;
        Vector3 forwardDir = (attackerTeam == TeamSide.Ally) ? Vector3.right : Vector3.left;

        Vector3 dest = target.transform.position + (forwardDir * passThroughOffset);
        dest.y = attacker.transform.position.y;
        return dest;
    }

    /// <summary>
    /// Tính toán tọa độ kết thúc khi đâm xuyên suốt cột dọc đội hình địch (Sau hàng cuối cùng của cột đó).
    /// </summary>
    public Vector3 GetPierceColumnEndPosition(
        HeroCombatController attacker, 
        HeroCombatController target, 
        float passThroughOffset = 1.3f)
    {
        if (attacker == null) return Vector3.zero;

        TeamSide attackerTeam = attacker.Team;
        TeamSide defenderTeam = (target != null && target.Team != attackerTeam)
            ? target.Team
            : (attackerTeam == TeamSide.Ally ? TeamSide.Enemy : TeamSide.Ally);

        Vector3 forwardDir = (attackerTeam == TeamSide.Ally) ? Vector3.right : Vector3.left;
        int targetCol = (target != null) ? Mathf.Clamp(target.GridColumn, 0, gridColumns - 1) : 1;

        int lastRow = gridRows - 1;
        Vector3 colBackSlot = GetSlotWorldPosition(lastRow, targetCol, defenderTeam);

        Vector3 dest = colBackSlot + (forwardDir * passThroughOffset);
        dest.y = attacker.transform.position.y;
        return dest;
    }

    /// <summary>
    /// Tính toán tọa độ kết thúc khi đâm xuyên suốt hàng ngang đội hình địch (Quét từ cánh này sang cánh kia).
    /// </summary>
    public Vector3 GetPierceRowEndPosition(
        HeroCombatController attacker, 
        HeroCombatController target, 
        float passThroughOffset = 1.3f)
    {
        if (attacker == null) return Vector3.zero;

        TeamSide attackerTeam = attacker.Team;
        TeamSide defenderTeam = (target != null && target.Team != attackerTeam)
            ? target.Team
            : (attackerTeam == TeamSide.Ally ? TeamSide.Enemy : TeamSide.Ally);

        int targetRow = (target != null) ? Mathf.Clamp(target.GridRow, 0, gridRows - 1) : 0;
        int lastCol = gridColumns - 1;
        Vector3 rowEndSlot = GetSlotWorldPosition(targetRow, lastCol, defenderTeam);

        Vector3 laneDir = Vector3.forward;
        Vector3 dest = rowEndSlot - (laneDir * passThroughOffset);
        dest.y = attacker.transform.position.y;
        return dest;
    }

    /// <summary>
    /// Tính toán tọa độ kết thúc khi đâm xuyên toàn bộ đội hình địch (Từ trước tiền tuyến ra sau hậu phương).
    /// </summary>
    public Vector3 GetPierceFormationEndPosition(
        HeroCombatController attacker, 
        float passThroughOffset = 1.6f)
    {
        if (attacker == null) return Vector3.zero;

        TeamSide attackerTeam = attacker.Team;
        TeamSide defenderTeam = (attackerTeam == TeamSide.Ally) ? TeamSide.Enemy : TeamSide.Ally;
        Vector3 forwardDir = (attackerTeam == TeamSide.Ally) ? Vector3.right : Vector3.left;

        int centerCol = (gridColumns - 1) / 2;
        int lastRow = gridRows - 1;
        Vector3 formationBackSlot = GetSlotWorldPosition(lastRow, centerCol, defenderTeam);

        Vector3 dest = formationBackSlot + (forwardDir * passThroughOffset);
        dest.y = attacker.transform.position.y;
        return dest;
    }

    /// <summary>
    /// Tính toán vị trí kết thúc của pha lướt đâm xuyên dựa theo cấu hình SkillDashPhase.
    /// </summary>
    public Vector3 GetSkillDashEndPosition(
        HeroCombatController attacker, 
        HeroCombatController target, 
        SkillDashPhase phase)
    {
        if (attacker == null || phase == null) return attacker != null ? attacker.transform.position : Vector3.zero;

        TeamSide attackerTeam = attacker.Team;
        Vector3 forwardDir = (attackerTeam == TeamSide.Ally) ? Vector3.right : Vector3.left;

        switch (phase.trajectoryType)
        {
            case SkillDashTrajectoryType.PierceTarget:
                return GetPierceTargetEndPosition(attacker, target, phase.passThroughOffset);

            case SkillDashTrajectoryType.PierceColumn:
                return GetPierceColumnEndPosition(attacker, target, phase.passThroughOffset);

            case SkillDashTrajectoryType.PierceRow:
                return GetPierceRowEndPosition(attacker, target, phase.passThroughOffset);

            case SkillDashTrajectoryType.PierceFormation:
                return GetPierceFormationEndPosition(attacker, phase.passThroughOffset);

            case SkillDashTrajectoryType.DashForwardDistance:
            {
                Vector3 dest = attacker.transform.position + (forwardDir * phase.forwardDistance);
                dest.y = attacker.transform.position.y;
                return dest;
            }

            case SkillDashTrajectoryType.CustomOffset:
            {
                Vector3 dest = attacker.transform.position + phase.customOffset;
                dest.y = attacker.transform.position.y;
                return dest;
            }

            default:
                return attacker.transform.position;
        }
    }

    // ─────────────────────────────────────────────────────────────
    // TÍNH TOÁN HIỆU ỨNG VÙNG & Ô LƯỚI (AREA / GRID VFX TRANSFORMS)
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Lấy danh sách các ô (GridPosition) trong lưới 3x3 bị kỹ năng tác động dựa theo TargetScope và vị trí mục tiêu.
    /// </summary>
    public List<GridPosition> GetAffectedGridPositions(TargetScope scope, int targetRow, int targetCol)
    {
        List<GridPosition> positions = new List<GridPosition>();
        targetRow = Mathf.Clamp(targetRow, 0, gridRows - 1);
        targetCol = Mathf.Clamp(targetCol, 0, gridColumns - 1);

        switch (scope)
        {
            case TargetScope.SingleEnemy:
            case TargetScope.SingleAlly:
            case TargetScope.LowestHpEnemy:
            case TargetScope.LowestHpAlly:
            case TargetScope.RandomEnemy:
            case TargetScope.Self:
                positions.Add(new GridPosition(targetRow, targetCol));
                break;

            case TargetScope.EnemyRow:
                for (int c = 0; c < gridColumns; c++) positions.Add(new GridPosition(targetRow, c));
                break;

            case TargetScope.FrontRowEnemies:
                for (int c = 0; c < gridColumns; c++) positions.Add(new GridPosition(0, c));
                break;

            case TargetScope.MidRowEnemies:
                for (int c = 0; c < gridColumns; c++) positions.Add(new GridPosition(1, c));
                break;

            case TargetScope.BackRowEnemies:
                for (int c = 0; c < gridColumns; c++) positions.Add(new GridPosition(2, c));
                break;

            case TargetScope.EnemyColumn:
                for (int r = 0; r < gridRows; r++) positions.Add(new GridPosition(r, targetCol));
                break;

            case TargetScope.AdjacentEnemies:
                positions.Add(new GridPosition(targetRow, targetCol));
                if (targetCol > 0) positions.Add(new GridPosition(targetRow, targetCol - 1));
                if (targetCol < gridColumns - 1) positions.Add(new GridPosition(targetRow, targetCol + 1));
                break;

            case TargetScope.CrossEnemies:
                positions.Add(new GridPosition(targetRow, targetCol));
                if (targetRow > 0) positions.Add(new GridPosition(targetRow - 1, targetCol));
                if (targetRow < gridRows - 1) positions.Add(new GridPosition(targetRow + 1, targetCol));
                if (targetCol > 0) positions.Add(new GridPosition(targetRow, targetCol - 1));
                if (targetCol < gridColumns - 1) positions.Add(new GridPosition(targetRow, targetCol + 1));
                break;

            case TargetScope.DiagonalEnemies:
                // Đường chéo: Nếu thuộc đường chéo phụ (0,2)-(1,1)-(2,0)
                if (targetRow + targetCol == 2 && !(targetRow == 1 && targetCol == 1))
                {
                    positions.Add(new GridPosition(0, 2));
                    positions.Add(new GridPosition(1, 1));
                    positions.Add(new GridPosition(2, 0));
                }
                else
                {
                    // Mặc định hoặc thuộc đường chéo chính (0,0)-(1,1)-(2,2)
                    positions.Add(new GridPosition(0, 0));
                    positions.Add(new GridPosition(1, 1));
                    positions.Add(new GridPosition(2, 2));
                }
                break;

            case TargetScope.AllEnemies:
            case TargetScope.AllAllies:
            default:
                for (int r = 0; r < gridRows; r++)
                {
                    for (int c = 0; c < gridColumns; c++)
                    {
                        positions.Add(new GridPosition(r, c));
                    }
                }
                break;
        }

        return positions;
    }

    /// <summary>
    /// Lấy danh sách tọa độ không gian 3D của TỪNG Ô bị ảnh hưởng (Chế độ spawnPerTile = true).
    /// </summary>
    public List<Vector3> GetAffectedSlotWorldPositions(TargetScope scope, int targetRow, int targetCol, TeamSide defenderTeam, float yOffset = 0.05f)
    {
        List<GridPosition> gridPositions = GetAffectedGridPositions(scope, targetRow, targetCol);
        List<Vector3> worldPositions = new List<Vector3>(gridPositions.Count);

        for (int i = 0; i < gridPositions.Count; i++)
        {
            Vector3 pos = GetSlotWorldPosition(gridPositions[i].Row, gridPositions[i].Column, defenderTeam);
            pos.y += yOffset;
            worldPositions.Add(pos);
        }

        return worldPositions;
    }

    /// <summary>
    /// Lấy tọa độ trung tâm và góc xoay hướng cho MỘT VFX CHUNG bao trùm toàn vùng (Chế độ spawnPerTile = false).
    /// </summary>
    public (Vector3 centerPos, Quaternion rotation) GetAreaVfxTransform(
        TargetScope scope, 
        int targetRow, 
        int targetCol, 
        TeamSide attackerTeam, 
        TeamSide defenderTeam, 
        float yOffset = 0.05f)
    {
        targetRow = Mathf.Clamp(targetRow, 0, gridRows - 1);
        targetCol = Mathf.Clamp(targetCol, 0, gridColumns - 1);

        Vector3 center;
        Quaternion rotation;

        switch (scope)
        {
            case TargetScope.EnemyRow:
            case TargetScope.FrontRowEnemies:
            case TargetScope.MidRowEnemies:
            case TargetScope.BackRowEnemies:
            {
                int row = scope switch
                {
                    TargetScope.FrontRowEnemies => 0,
                    TargetScope.MidRowEnemies => 1,
                    TargetScope.BackRowEnemies => 2,
                    _ => targetRow
                };

                // Tâm đặt tại ô trung tâm của hàng đó (cột 1)
                center = GetSlotWorldPosition(row, 1, defenderTeam);

                // Hướng kéo dài theo hàng (từ Cột 0 sang Cột 2)
                Vector3 p0 = GetSlotWorldPosition(row, 0, defenderTeam);
                Vector3 p2 = GetSlotWorldPosition(row, 2, defenderTeam);
                Vector3 dir = (p2 - p0).normalized;
                rotation = (dir != Vector3.zero) ? Quaternion.LookRotation(dir, Vector3.up) : GetFacingRotation(attackerTeam);
                break;
            }

            case TargetScope.EnemyColumn:
            {
                // Tâm đặt tại ô trung tâm của cột đó (hàng 1)
                center = GetSlotWorldPosition(1, targetCol, defenderTeam);

                // Hướng kéo dài theo cột (từ Tiền tuyến Row 0 đến Hậu phương Row 2)
                Vector3 pFront = GetSlotWorldPosition(0, targetCol, defenderTeam);
                Vector3 pBack = GetSlotWorldPosition(2, targetCol, defenderTeam);
                Vector3 dir = (pBack - pFront).normalized;
                rotation = (dir != Vector3.zero) ? Quaternion.LookRotation(dir, Vector3.up) : GetFacingRotation(attackerTeam);
                break;
            }

            case TargetScope.DiagonalEnemies:
            {
                // Tâm đặt tại trung tâm sân (ô 1, 1)
                center = GetSlotWorldPosition(1, 1, defenderTeam);

                bool isAntiDiag = (targetRow + targetCol == 2 && !(targetRow == 1 && targetCol == 1));
                Vector3 pStart = isAntiDiag ? GetSlotWorldPosition(0, 2, defenderTeam) : GetSlotWorldPosition(0, 0, defenderTeam);
                Vector3 pEnd = isAntiDiag ? GetSlotWorldPosition(2, 0, defenderTeam) : GetSlotWorldPosition(2, 2, defenderTeam);
                Vector3 dir = (pEnd - pStart).normalized;
                rotation = (dir != Vector3.zero) ? Quaternion.LookRotation(dir, Vector3.up) : GetFacingRotation(attackerTeam);
                break;
            }

            case TargetScope.CrossEnemies:
            {
                center = GetSlotWorldPosition(targetRow, targetCol, defenderTeam);
                rotation = GetFacingRotation(attackerTeam);
                break;
            }

            case TargetScope.AllEnemies:
            case TargetScope.AllAllies:
            {
                center = (defenderTeam == TeamSide.Ally) ? AllyCenter : EnemyCenter;
                rotation = GetFacingRotation(attackerTeam);
                break;
            }

            case TargetScope.AdjacentEnemies:
            case TargetScope.SingleEnemy:
            case TargetScope.SingleAlly:
            default:
            {
                center = GetSlotWorldPosition(targetRow, targetCol, defenderTeam);
                rotation = GetFacingRotation(attackerTeam);
                break;
            }
        }

        center.y += yOffset;
        return (center, rotation);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!showGizmos) return;

        // 1. Vẽ Lưới Phe Ta (Ally 3x3)
        DrawTeamGridGizmos(TeamSide.Ally, allyGizmoColor);

        // 2. Vẽ Lưới Phe Địch (Enemy 3x3)
        DrawTeamGridGizmos(TeamSide.Enemy, enemyGizmoColor);

        // 3. Đường nối giữa 2 trung tâm
        Gizmos.color = new Color(1f, 1f, 1f, 0.3f);
        Gizmos.DrawLine(AllyCenter, EnemyCenter);
    }

    private void DrawTeamGridGizmos(TeamSide team, Color color)
    {
        Gizmos.color = color;
        Vector3 center = team == TeamSide.Ally ? AllyCenter : EnemyCenter;
        Gizmos.DrawWireCube(center, new Vector3(0.5f, 0.1f, 0.5f));

        for (int r = 0; r < gridRows; r++)
        {
            for (int c = 0; c < gridColumns; c++)
            {
                Vector3 slotPos = GetSlotWorldPosition(r, c, team);

                // Vẽ vòng tròn/đế ô
                Gizmos.color = color;
                Gizmos.DrawWireSphere(slotPos, 0.45f);

                // Vẽ mũi tên hướng nhìn
                Vector3 forward = (team == TeamSide.Ally ? Vector3.right : Vector3.left) * 0.5f;
                Gizmos.DrawLine(slotPos, slotPos + forward);

#if UNITY_EDITOR
                string rowRole = r switch
                {
                    0 => "Tiền Tuyến",
                    1 => "Trung Tuyến",
                    2 => "Hậu Phương",
                    _ => $"R{r}"
                };
                string label = $"{team} [R{r},C{c}]\n({rowRole})";
                UnityEditor.Handles.Label(slotPos + Vector3.up * 0.2f, label);
#endif
            }
        }
    }
#endif
}
