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

    [Header("── Danh Sách Tướng Có Sẵn (Tự Động Tra Cứu Khi Nạp Đội Hình) ──")]
    [Tooltip("Danh sách các ScriptableObject HeroStats để nạp tự động khi xếp trong Formation Setup")]
    [SerializeField] private List<HeroStats> availableHeroes = new List<HeroStats>();

    /// <summary>
    /// Tìm HeroStats trong danh sách có sẵn theo heroId hoặc nạp từ Resources
    /// </summary>
    private HeroStats ResolveHeroStats(string heroId, HeroStats fallbackHitomi)
    {
        if (string.IsNullOrEmpty(heroId)) return null;

        // Ưu tiên tra cứu từ SystemConfigManager (Firebase)
        if (SystemConfigManager.Instance != null)
        {
            var systemStat = SystemConfigManager.Instance.GetHeroStats(heroId);
            if (systemStat != null) return systemStat;
        }

        if (availableHeroes != null)
        {
            foreach (var h in availableHeroes)
            {
                if (h != null && (h.HeroId == heroId || h.name.Equals(heroId, System.StringComparison.OrdinalIgnoreCase)))
                {
                    return h;
                }
            }
        }

        if (heroId == "hero_hitomi" || heroId.ToLower().Contains("hitomi"))
        {
            return fallbackHitomi;
        }

        return null;
    }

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

        // 3. Chuẩn bị Đội hình Phe Ta (Allies) từ Formation Setup (hoặc Fallback Hitomi)
        List<HeroCombatController> allies = new List<HeroCombatController>();
        HeroCombatController primaryHero = null;

        if (FormationStorageService.HasSavedFormation())
        {
            SavedFormationData savedData = FormationStorageService.LoadFormation();
            Debug.Log($"📥 [FORMATION TO COMBAT] Phát hiện đội hình đã lưu gồm {savedData.slots.Count} tướng. Đang tải vào trận đấu...");

            foreach (var slot in savedData.slots)
            {
                HeroStats stats = ResolveHeroStats(slot.heroId, heroStatsToUse);
                if (stats == null)
                {
                    Debug.LogWarning($"[CombatSystemDemo] Không tìm thấy config cho '{slot.heroId}', tạo stats tạm.");
                    stats = HeroStats.Create(slot.heroId, slot.heroId, 1200f, 150f, 40f);
                }

                GameObject heroObj = new GameObject($"Hero_{stats.HeroName}_[R{slot.row}_C{slot.column}]");
                HeroCombatController heroCtrl = heroObj.AddComponent<HeroCombatController>();
                heroCtrl.GridRow = slot.row;
                heroCtrl.GridColumn = slot.column;
                heroCtrl.Initialize(stats, null, teamSpService);
                allies.Add(heroCtrl);

                Debug.Log($"   🛡️ [Xuất Trận] {stats.HeroName} xuất trận tại [Hàng {slot.row}, Cột {slot.column}] (HP: {stats.BaseHp}, ATK: {stats.BaseAtk})");

                if (primaryHero == null || stats.HeroId == "hero_hitomi")
                {
                    primaryHero = heroCtrl;
                }
            }
        }

        // Fallback: Nếu chưa có đội hình lưu hoặc danh sách trống
        if (allies.Count == 0)
        {
            Debug.Log("ℹ️ [FORMATION TO COMBAT] Chưa có đội hình lưu từ Formation Setup ➔ Dùng Hitomi mặc định tại [Row 0, Col 1].");
            GameObject hitomiObj = new GameObject("Hero_Hitomi");
            HeroCombatController defaultHitomi = hitomiObj.AddComponent<HeroCombatController>();
            defaultHitomi.GridRow = 0;
            defaultHitomi.GridColumn = 1;
            defaultHitomi.Initialize(heroStatsToUse, null, teamSpService);
            allies.Add(defaultHitomi);
            primaryHero = defaultHitomi;
        }

        HeroCombatController hitomi = primaryHero;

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

        List<HeroCombatController> enemies = new List<HeroCombatController> { e1, e2, e3, e4 };

        // Đăng ký lắng nghe sự kiện OnTakeHit cho tất cả Enemy để in Debug chi tiết mỗi khi bị đánh
        foreach (var enemy in enemies)
        {
            var targetEnemy = enemy;
            targetEnemy.OnTakeHit += (dmgResult, attacker) =>
            {
                string critTxt = dmgResult.IsCrit ? "💥 [CRITICAL!]" : "";
                string attackerName = attacker != null ? attacker.name : "DoT / Ngoại cảnh";
                Debug.Log($"   🩸 [ON TAKE HIT] {targetEnemy.name} bị [{attackerName}] đánh trúng! Nhận {dmgResult.FinalDamage} sát thương {critTxt} ➔ Máu còn lại: {targetEnemy.RuntimeStats.CurrentHp:F0}/{targetEnemy.RuntimeStats.MaxHp:F0}");
            };
        }

        var config = hitomi.SkillService.Config;
        Debug.Log("📋 TRẬN HÌNH ĐỊCH 3x3 (3 Hàng x 3 Cột):");
        Debug.Log("   [Hàng Sau 2 - Back]   (Trống)           (Trống)             🔴 Enemy 4 (Col 2)");
        Debug.Log("   [Hàng Giữa 1 - Mid]   (Trống)           🔴 Enemy 3 (Col 1)  (Trống)");
        Debug.Log("   [Hàng Trước 0 - Front]🔴 Enemy 1 (Col 0)👉 Enemy 2 (Col 1)  (Trống)");
        Debug.Log("----------------------------------------------------------");
        // ── 0. KÍCH HOẠT NỘI TẠI ĐẦU TRẬN (COMBAT START) ─────────────────────
        foreach (var ally in allies) ally.OnCombatStart(allies, enemies);
        foreach (var enemy in enemies) enemy.OnCombatStart(enemies, allies);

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
        Debug.Log("----------------------------------------------------------");

        // ── BƯỚC 6: MÔ PHỎNG STATUS EFFECT (DoT, CHOÁNG, KHIÊN CHẮN, BUFF) ────
        Debug.Log("➡️ BƯỚC 6: MÔ PHỎNG HỆ THỐNG EFFECT ĐA HÌNH (STATUS EFFECT SERVICE)");

        // 6.1. Hitomi gán Thiêu Đốt (DoT 3 lượt, 150 dame) và Choáng (Stun 1 lượt) lên Enemy 1
        var burnEffect = new DotStatusEffect("effect_burn", "Thiêu Đốt", durationTurns: 3, damagePerTurn: 150f, maxStacks: 3);
        var stunEffect = new StunStatusEffect("effect_stun", "Choáng", durationTurns: 1);
        
        e1.ApplyEffect(burnEffect, hitomi);
        e1.ApplyEffect(stunEffect, hitomi);

        Debug.Log($"   🔥 Đã gán [Thiêu Đốt - 3 Lượt, 150 Sát Thương] và [Choáng - 1 Lượt] lên {e1.name}. HP hiện tại: {e1.RuntimeStats.CurrentHp}/{e1.RuntimeStats.MaxHp}");

        // 6.2. LƯỢT 1 CỦA ENEMY 1
        Debug.Log($"   ⏳ --- BẮT ĐẦU LƯỢT 1 CỦA {e1.name} ---");
        bool canActL1 = e1.OnTurnStart(); // Kích hoạt DoT trừ 150 máu, kiểm tra Choáng
        Debug.Log($"      🩸 Máu {e1.name} sau khi dính DoT đầu lượt: {e1.RuntimeStats.CurrentHp}/{e1.RuntimeStats.MaxHp}");
        Debug.Log($"      ❓ {e1.name} có được phép hành động không? {(canActL1 ? "CÓ" : "KHÔNG (BỊ CHOÁNG MẤT LƯỢT)")}");
        
        if (!canActL1)
        {
            Debug.Log($"      🚫 {e1.name} bị Choáng nên bỏ qua lượt đánh!");
        }
        e1.OnTurnEnd(); // Giảm số lượt hiệu lực của các effect: Burn còn 2, Stun còn 0 (hết hạn)

        // 6.3. LƯỢT 2 CỦA ENEMY 1
        Debug.Log($"   ⏳ --- BẮT ĐẦU LƯỢT 2 CỦA {e1.name} (Hết Choáng) ---");
        bool canActL2 = e1.OnTurnStart(); // Kích hoạt DoT trừ tiếp 150 máu
        Debug.Log($"      🩸 Máu {e1.name} sau khi dính DoT lượt 2: {e1.RuntimeStats.CurrentHp}/{e1.RuntimeStats.MaxHp}");
        Debug.Log($"      ❓ {e1.name} có được phép hành động không? {(canActL2 ? "CÓ (HÀNH ĐỘNG BÌNH THƯỜNG)" : "KHÔNG")}");

        // 6.4. Hitomi bật Giảm Sát Thương (-40%), Khiên Chắn (Shield 300 HP) và Buff Công (+50 ATK)
        Debug.Log("   🛡️ Hitomi tự bật [Giảm Sát Thương -40%], [Khiên Hộ Thể 300 HP] và Buff [Chiến Ý +50 ATK]");
        var dmgReduction = new DamageReductionEffect("effect_dmg_reduction", "Kim Cương Bất Hoại (-40% Sát Thương)", durationTurns: 2, reductionValue: 40f, reductionType: ModifierType.Percent);
        var shield = new ShieldStatusEffect("effect_shield", "Khiên Hộ Thể", durationTurns: 2, shieldAmount: 300f);
        var atkBuff = new StatModifierEffect("effect_buff_atk", "Chiến Ý", durationTurns: 2, StatType.Atk, ModifierType.Flat, 50f);
        hitomi.ApplyEffect(dmgReduction, hitomi);
        hitomi.ApplyEffect(shield, hitomi);
        hitomi.ApplyEffect(atkBuff, hitomi);

        // 6.5. Enemy 1 tung chiêu tấn công Hitomi qua TOÀN BỘ 3 LỚP PHÒNG THỦ:
        // - Lớp 1 (Giáp nền DEF của Hitomi = 50): DamageCalculator trừ bớt sát thương từ ATK của Enemy
        // - Lớp 2 (Hiệu ứng Giảm Sát Thương = -40%): DamageReductionEffect triệt tiêu tiếp
        // - Lớp 3 (Khiên Giáp Ảo = 300 HP): ShieldStatusEffect hấp thụ phần còn lại
        Debug.Log($"   🛡️ Trạng thái Hitomi trước đòn đánh: DEF={hitomi.RuntimeStats.Def:F0} | Giáp Ảo={hitomi.RuntimeStats.Shield:F0}/300 | HP={hitomi.RuntimeStats.CurrentHp:F0}");
        Debug.Log($"   ⚔️ Enemy 1 tung Kỹ năng (Hệ số 2.5x, ATK={e1.RuntimeStats.Atk:F0}) nhắm vào Hitomi...");

        // Bước A: Tính sát thương chuẩn qua DamageCalculator (Tự động trừ theo DEF của Hitomi)
        DamageResult calculatedDamage = DamageCalculator.Instance.CalculateDamage(
            attacker: e1.RuntimeStats, 
            defender: hitomi.RuntimeStats, 
            skillMultiplier: 2.5f, 
            enableVariance: false // Tắt random ±5% để số liệu demo hiển thị chuẩn xác, dễ theo dõi
        );

        Debug.Log($"      📊 [DamageCalculator] Sát thương gốc: {calculatedDamage.RawDamage} ➔ Giáp DEF ({hitomi.RuntimeStats.Def}) giảm trừ {calculatedDamage.MitigatedDamage} ➔ Sát thương qua giáp: {calculatedDamage.FinalDamage}");

        // Bước B: Hitomi nhận đòn -> Kích hoạt tiếp Hiệu ứng Giảm Sát Thương & Trừ vào Khiên
        hitomi.ReceiveDamage(calculatedDamage, e1);

        Debug.Log($"      ❤️ Máu Hitomi sau khi nhận đòn: {hitomi.RuntimeStats.CurrentHp}/{hitomi.RuntimeStats.MaxHp} (Không mất máu!)");
        Debug.Log($"      🛡️ Giáp Ảo còn lại của Hitomi: {hitomi.RuntimeStats.Shield:F0}/300");

        e1.OnTurnEnd();

        // Dọn dẹp GameObjects tạm
        foreach (var ally in allies)
        {
            if (ally != null && ally.gameObject != null)
            {
                DestroyImmediate(ally.gameObject);
            }
        }
        DestroyImmediate(e1Obj);
        DestroyImmediate(e2Obj);
        DestroyImmediate(e3Obj);
        DestroyImmediate(e4Obj);

        Debug.Log("==========================================================");
        Debug.Log("✅ MÔ PHỎNG CHIẾN ĐẤU & HỆ THỐNG STATUS EFFECT THÀNH CÔNG! ✅");
        Debug.Log("==========================================================");
    }
}
