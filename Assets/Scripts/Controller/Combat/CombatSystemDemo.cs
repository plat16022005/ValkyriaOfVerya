using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Script demo kiểm thử chiến đấu hoàn toàn DỰA TRÊN DỮ LIỆU CẤU HÌNH (HeroSkillConfig) TRÊN TRẬN HÌNH 3x3 (9 Ô):
/// - Trận hình: Row 0 (Hàng Trước), Row 1 (Hàng Giữa), Row 2 (Hàng Sau) x Col 0 (Trái), Col 1 (Giữa), Col 2 (Phải)
/// - Đánh thường: Đọc từ Config.NormalAttack (+1 SP, +25 Nộ, 100% ATK)
/// - Chiến kỹ đặc biệt: Đọc từ Config.ActiveSkill (-1 SP, +30 Nộ, chém quét cả Hàng Ngang EnemyRow)
/// - Tuyệt Kỹ: Đọc từ Config.UltimateSkill (Multi-Stance 3 Thức: Thức 1 Ngang, Thức 2 Dọc, Thức 3 Toàn Sân 3x3)
/// - Nội tại: Đọc từ Config.PassiveSkill (HP < 50% tăng 20% ATK)
/// </summary>
public class CombatSystemDemo : MonoBehaviour
{
    [Header("── Hero Stats Cấu Hình (Tùy Chọn Kéo Thả) ──────")]
    [SerializeField] private HeroStats hitomiStats;

    [ContextMenu("▶ Run Full Combat Simulation")]
    public void RunSimulation()
    {
        Debug.Log("==========================================================");
        Debug.Log("⚔️ BẮT ĐẦU MÔ PHỎNG CHIẾN ĐẤU TRÊN TRẬN HÌNH 3x3 (9 Ô) ⚔️");
        Debug.Log("==========================================================");

        // 1. Tạo Dịch vụ Điểm Chiến Kỹ Chung cho đội (3/5 SP)
        ISkillPointService teamSpService = new SkillPointService(startPoints: 3, maxPoints: 5);
        teamSpService.OnSkillPointsChanged += (cur, max) =>
        {
            Debug.Log($"   💎 [TEAM SP UPDATE] Điểm Kỹ Năng Đội: [{cur}/{max}]");
        };

        // 2. Chuẩn bị HeroStats & HeroSkillConfig mẫu cho Hitomi nếu chưa gán trong Inspector
        HeroStats heroStatsToUse = hitomiStats;
        if (heroStatsToUse == null || heroStatsToUse.HeroSkillConfig == null)
        {
            var normalEntry = new SkillConfigEntry
            {
                skillId = "skill_hitomi_normal",
                skillName = "Kiếm Khí Trảm",
                skillPointDelta = 1,
                rageGain = 25f,
                hits = new List<SkillHitEntry> { new SkillHitEntry("Đòn Chém Đơn", TargetScope.SingleEnemy, 1.0f) }
            };

            var activeEntry = new SkillConfigEntry
            {
                skillId = "skill_hitomi_active",
                skillName = "Bão Kiếm Quét Hàng",
                skillPointDelta = -1,
                rageGain = 30f,
                hits = new List<SkillHitEntry> { new SkillHitEntry("Chém Quét Ngang", TargetScope.EnemyRow, 1.6f) }
            };

            var ultEntry = new SkillConfigEntry
            {
                skillId = "skill_hitomi_ult",
                skillName = "Trảm Nguyệt Tam Thức",
                rageCost = 100f,
                hits = new List<SkillHitEntry>
                {
                    new SkillHitEntry("Thức 1: Hoành Trảm", TargetScope.EnemyRow, 0.5f, 0f),
                    new SkillHitEntry("Thức 2: Tung Trảm", TargetScope.EnemyColumn, 0.7f, 0f),
                    new SkillHitEntry("Thức 3: Thiên Tuyệt Trảm", TargetScope.AllEnemies, 1.6f, 20f)
                }
            };

            var passiveEntry = new PassiveConfigEntry
            {
                passiveId = "passive_hitomi_bloodblade",
                passiveName = "Huyết Kiếm"
            };

            HeroSkillConfig sampleSkillConfig = HeroSkillConfig.Create("hero_hitomi", normalEntry, activeEntry, ultEntry, passiveEntry);

            heroStatsToUse = HeroStats.Create(
                id: "hero_hitomi",
                name: "Hitomi",
                hp: 2000f,
                atk: 250f,
                def: 50f,
                speed: 110f,
                critRate: 20f,
                critDamage: 150f,
                maxRage: 100f,
                skillConfig: sampleSkillConfig
            );
        }

        // 3. Tạo Hero Hitomi đứng ở Tiền Tuyến (Row 0, Col 1)
        GameObject hitomiObj = new GameObject("Hero_Hitomi");
        HeroCombatController hitomi = hitomiObj.AddComponent<HeroCombatController>();
        hitomi.GridRow = 0;
        hitomi.GridColumn = 1;
        hitomi.Initialize(heroStatsToUse, null, teamSpService);

        // 4. Tạo Đội hình Quái trên Lưới 3x3:
        // [Hàng Sau 2]    (Trống)                    (Trống)                    🔴 Enemy 4 (Row 2, Col 2)
        // [Hàng Giữa 1]   (Trống)                    🔴 Enemy 3 (Row 1, Col 1)  (Trống)
        // [Hàng Trước 0]  🔴 Enemy 1 (Row 0, Col 0)  👉 Enemy 2 (Row 0, Col 1)  (Trống)
        HeroStats enemyStatsSample = HeroStats.Create("enemy_slime", "Enemy Slime", hp: 1500f, atk: 80f, def: 30f);

        GameObject e1Obj = new GameObject("Enemy_1_[Row0_Col0]");
        HeroCombatController e1 = e1Obj.AddComponent<HeroCombatController>();
        e1.GridRow = 0; e1.GridColumn = 0;
        e1.Initialize(enemyStatsSample, null, new SkillPointService());

        GameObject e2Obj = new GameObject("Enemy_2_[Row0_Col1] (Mục tiêu chọn)");
        HeroCombatController e2 = e2Obj.AddComponent<HeroCombatController>();
        e2.GridRow = 0; e2.GridColumn = 1;
        e2.Initialize(enemyStatsSample, null, new SkillPointService());

        GameObject e3Obj = new GameObject("Enemy_3_[Row1_Col1]");
        HeroCombatController e3 = e3Obj.AddComponent<HeroCombatController>();
        e3.GridRow = 1; e3.GridColumn = 1;
        e3.Initialize(enemyStatsSample, null, new SkillPointService());

        GameObject e4Obj = new GameObject("Enemy_4_[Row2_Col2]");
        HeroCombatController e4 = e4Obj.AddComponent<HeroCombatController>();
        e4.GridRow = 2; e4.GridColumn = 2;
        e4.Initialize(enemyStatsSample, null, new SkillPointService());

        List<HeroCombatController> allies = new List<HeroCombatController> { hitomi };
        List<HeroCombatController> enemies = new List<HeroCombatController> { e1, e2, e3, e4 };

        var config = hitomi.SkillService.Config;
        Debug.Log("📋 TRẬN HÌNH ĐỊCH 3x3 (3 Hàng x 3 Cột):");
        Debug.Log("   [Hàng Sau 2 - Back]   (Trống)           (Trống)             🔴 Enemy 4 (Col 2)");
        Debug.Log("   [Hàng Giữa 1 - Mid]   (Trống)           🔴 Enemy 3 (Col 1)  (Trống)");
        Debug.Log("   [Hàng Trước 0 - Front]🔴 Enemy 1 (Col 0)👉 Enemy 2 (Col 1)  (Trống)");
        Debug.Log("----------------------------------------------------------");

        // ── BƯỚC 1: ĐÁNH THƯỜNG DỰA TRÊN CONFIG (+1 SP, +25 NỘ) ───────────────
        Debug.Log($"➡️ BƯỚC 1: Hitomi thi triển Đánh Thường [{config.NormalAttack.skillName}] vào Enemy 2");
        SkillResult normalRes = hitomi.CastNormalAttack(e2, allies, enemies);
        Debug.Log($"   💥 Kết quả: Thành công={normalRes.IsSuccess} | Hitomi Nộ: {hitomi.RuntimeStats.CurrentRage}/100 | SP: {teamSpService.CurrentPoints}/5");
        Debug.Log("----------------------------------------------------------");

        // ── BƯỚC 2: ACTIVE SKILL QUÉT HÀNG NGANG ROW 0 (-1 SP, +30 NỘ) ────────
        Debug.Log($"➡️ BƯỚC 2: Hitomi thi triển Active Skill [{config.ActiveSkill.skillName}] quét Hàng Ngang (Row 0)");
        SkillResult activeRes = hitomi.CastActiveSkill(e2, allies, enemies);
        Debug.Log($"   💥 Số mục tiêu trúng đòn Hàng Ngang (Row 0): {activeRes.TargetDamages.Count}");
        foreach (var td in activeRes.TargetDamages)
        {
            Debug.Log($"      🎯 {td.Target.name} nhận {td.TotalDamage} sát thương!");
        }
        Debug.Log($"   🔵 Hitomi Nộ: {hitomi.RuntimeStats.CurrentRage}/100 | SP còn lại: {teamSpService.CurrentPoints}/5");
        Debug.Log("----------------------------------------------------------");

        // ── BƯỚC 3: ĐÁNH THƯỜNG ĐỦ 100 NỘ (25 + 30 + 25 + 25 = 100 NỘ) ────────
        Debug.Log("➡️ BƯỚC 3: Hitomi đánh thường thêm 2 lần để nạp đủ 100 Nộ Khí");
        hitomi.CastNormalAttack(e2, allies, enemies);
        hitomi.CastNormalAttack(e2, allies, enemies);
        Debug.Log($"   🔵 Hitomi Nộ: {hitomi.RuntimeStats.CurrentRage}/100 -> Đủ điều kiện xả Tuyệt Kỹ? {hitomi.CanUnleashUltimate}");
        Debug.Log("----------------------------------------------------------");

        // ── BƯỚC 4: TUYỆT KỸ 3 THỨC ĐÁNH TRÊN LƯỚI 3x3 ───────────────────────
        Debug.Log($"🔥 BƯỚC 4: HITOMI XẢ TUYỆT KỸ [{config.UltimateSkill.skillName}] VÀO ENEMY 2 (Row 0, Col 1)!");
        Debug.Log("   ⚔️ Thức 1 (Hoành Trảm): Quét HÀNG NGANG (Row 0) -> Trúng Enemy 1, Enemy 2");
        Debug.Log("   ⚔️ Thức 2 (Tung Trảm): Quét xuyên CỘT DỌC (Col 1) -> Trúng Enemy 2 (Row 0) và Enemy 3 (Row 1)");
        Debug.Log("   ⚔️ Thức 3 (Thiên Tuyệt Trảm): Bộc phá TOÀN BỘ LƯỚI 3x3 -> Trúng CẢ 4 ENEMY (E1, E2, E3, E4)!");

        SkillResult ultRes = hitomi.CastUltimate(e2, allies, enemies);
        Debug.Log($"   💥 Tuyệt Kỹ thành công: {ultRes.IsSuccess}");
        foreach (var td in ultRes.TargetDamages)
        {
            Debug.Log($"      🎯 {td.Target.name} trúng {td.Damages.Count} đòn (Tổng sát thương: {td.TotalDamage}):");
            for (int i = 0; i < td.Damages.Count; i++)
            {
                var hitDmg = td.Damages[i];
                string critTxt = hitDmg.IsCrit ? "💥 CRITICAL!" : "thường";
                Debug.Log($"         - Thức {i + 1}: {hitDmg.FinalDamage} Dame ({critTxt})");
            }
        }
        Debug.Log($"   🔵 Hitomi Nộ sau khi xả: {hitomi.RuntimeStats.CurrentRage}/100");
        Debug.Log("----------------------------------------------------------");

        // ── BƯỚC 5: NỘI TẠI DỰA TRÊN CONFIG ───────────────────────────────────
        Debug.Log($"➡️ BƯỚC 5: Enemy đánh Hitomi mất 60% Máu để kích hoạt Nội Tại [{config.PassiveSkill.passiveName}]");
        int heavyDamage = Mathf.RoundToInt(hitomi.RuntimeStats.MaxHp * 0.6f);
        hitomi.ReceiveDamage(new DamageResult(heavyDamage, heavyDamage, 0, false), e1);
        Debug.Log($"   🔵 Hitomi ATK sau khi kích hoạt nội tại: {hitomi.RuntimeStats.Atk}");

        // Dọn dẹp GameObjects tạm
        DestroyImmediate(hitomiObj);
        DestroyImmediate(e1Obj);
        DestroyImmediate(e2Obj);
        DestroyImmediate(e3Obj);
        DestroyImmediate(e4Obj);

        Debug.Log("==========================================================");
        Debug.Log("✅ MÔ PHỎNG TRẬN HÌNH 3x3 THÀNH CÔNG HOÀN HẢO! ✅");
        Debug.Log("==========================================================");
    }
}
