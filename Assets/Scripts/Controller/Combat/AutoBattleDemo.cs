using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Demo] Mô phỏng một trận đánh bình thường hoàn toàn tự động, không cần kịch bản.
/// <para>
/// Luật đấu:
///   - 2 Phe: Đồng minh (Hitomi + Ayu) vs Quái (3 Enemy).
///   - Thứ tự lượt dựa theo Speed (cao hơn đi trước).
///   - Mỗi lượt: ưu tiên Tuyệt Kỹ nếu đủ Nộ → Chiến Kỹ nếu đủ SP → Đánh Thường.
///   - Enemy luôn đánh thường vào mục tiêu HP thấp nhất của phe Đồng minh.
///   - Trận kết thúc khi một bên bị diệt hết.
/// </para>
/// Gắn vào bất kỳ GameObject nào trong Scene và chạy Play hoặc dùng
/// ContextMenu "▶ Run Auto Battle Demo".
/// </summary>
public class AutoBattleDemo : MonoBehaviour
{
    [Header("── Cấu Hình Tùy Chọn ─────────────────────────")]
    [Tooltip("Số lượt tối đa trước khi kết thúc giả lập (tránh vòng lặp vô hạn)")]
    [SerializeField] private int maxTurns = 40;

    [Tooltip("Tự động chạy khi Scene bắt đầu")]
    [SerializeField] private bool autoRunOnStart = true;

    // ── Danh sách các GameObject tạm (dọn dẹp sau khi xong) ──────────────────
    private readonly List<GameObject> _spawnedObjects = new List<GameObject>();

    // ─────────────────────────────────────────────────────────────────────────
    private void Start()
    {
        if (autoRunOnStart) RunAutoBattleDemo();
    }

    // ── Entry Point ───────────────────────────────────────────────────────────
    [ContextMenu("▶ Run Auto Battle Demo")]
    public void RunAutoBattleDemo()
    {
        CleanupPrevious();

        PrintHeader("⚔️  AUTO BATTLE DEMO — TRẬN ĐẤU TỰ ĐỘNG  ⚔️");

        // ── 1. Tạo Điểm Kỹ Năng chung cho phe Đồng Minh ─────────────────────
        ISkillPointService teamSP = new SkillPointService(startPoints: 3, maxPoints: 5);
        teamSP.OnSkillPointsChanged += (cur, max) =>
            Debug.Log($"   💎 [SP ĐỘI] {cur}/{max}");

        // ── 2. Khởi tạo đội Đồng Minh ─────────────────────────────────────────
        HeroCombatController hitomi = CreateHero("Hitomi", row: 0, col: 1,
            hp: 2000f, atk: 250f, def: 80f, speed: 110f,
            critRate: 25f, critDamage: 160f,
            isHitomi: true, teamSP: teamSP);

        HeroCombatController ayu = CreateHero("Ayu", row: 0, col: 2,
            hp: 1600f, atk: 170f, def: 60f, speed: 95f,
            critRate: 15f, critDamage: 140f,
            isHitomi: false, teamSP: teamSP);

        List<HeroCombatController> allies = new List<HeroCombatController> { hitomi, ayu };

        // ── 3. Khởi tạo đội Quái ───────────────────────────────────────────────
        HeroCombatController goblin = CreateEnemy("Goblin Chiến Binh", row: 0, col: 0,
            hp: 1200f, atk: 120f, def: 40f, speed: 85f);

        HeroCombatController orc = CreateEnemy("Orc Hung Thần", row: 0, col: 1,
            hp: 2200f, atk: 160f, def: 90f, speed: 70f);

        HeroCombatController darkMage = CreateEnemy("Pháp Sư Bóng Tối", row: 1, col: 1,
            hp: 900f, atk: 200f, def: 20f, speed: 100f);

        List<HeroCombatController> enemies = new List<HeroCombatController>
            { goblin, orc, darkMage };

        // ── 4. Đăng ký sự kiện log ─────────────────────────────────────────────
        RegisterEvents(allies, enemies);

        // ── 5. Kích hoạt OnCombatStart (nội tại đầu trận) ─────────────────────
        foreach (var ally in allies)  ally.OnCombatStart(allies, enemies);
        foreach (var enemy in enemies) enemy.OnCombatStart(enemies, allies);

        // ── 6. In thông tin phe và sơ đồ trận hình trước khi bắt đầu ───────────
        PrintSideStatus("ĐỘI ĐỒNG MINH", allies);
        PrintSideStatus("ĐỘI QUÁI", enemies);
        PrintBattlefield(allies, enemies);
        PrintDivider();

        // ── 7. Xếp hàng lượt theo Speed (Turn Queue) ──────────────────────────
        List<HeroCombatController> allCombatants = BuildTurnQueue(allies, enemies);

        // ── 8. Vòng lặp trận đánh ─────────────────────────────────────────────
        int globalTurn = 0;

        while (globalTurn < maxTurns)
        {
            globalTurn++;
            bool allyWin  = IsTeamDefeated(enemies);
            bool enemyWin = IsTeamDefeated(allies);

            if (allyWin || enemyWin)
            {
                PrintBattleResult(allyWin, enemies, allies, globalTurn);
                break;
            }

            Debug.Log($"\n🕐 ===== LƯỢT #{globalTurn} =====");

            // Mỗi lượt duyệt qua từng chiến binh theo thứ tự Speed
            foreach (var combatant in allCombatants)
            {
                if (combatant == null || combatant.IsDead) continue;

                bool isAlly = allies.Contains(combatant);
                List<HeroCombatController> myTeam    = isAlly ? allies  : enemies;
                List<HeroCombatController> enemyTeam = isAlly ? enemies : allies;

                // Kiểm tra điều kiện kết thúc trong lượt
                if (IsTeamDefeated(enemyTeam)) break;

                // OnTurnStart: tính DoT/HoT, kiểm tra Choáng
                bool canAct = combatant.OnTurnStart();
                if (!canAct)
                {
                    Debug.Log($"   🚫 {combatant.name} bị Choáng / Khống Chế — MẤT LƯỢT!");
                    combatant.OnTurnEnd();
                    continue;
                }

                // Chọn mục tiêu (kẻ địch HP thấp nhất còn sống)
                HeroCombatController target = PickLowestHpTarget(enemyTeam);
                if (target == null) continue;

                // Quyết định hành động
                if (isAlly)
                {
                    ActAsAlly(combatant, target, myTeam, enemyTeam);
                }
                else
                {
                    ActAsEnemy(combatant, target, myTeam, enemyTeam);
                }

                combatant.OnTurnEnd();
            }

            // In trạng thái HP cuối mỗi vòng lượt lớn
            PrintRoundSummary(allies, enemies);
        }

        if (globalTurn >= maxTurns && !IsTeamDefeated(allies) && !IsTeamDefeated(enemies))
        {
            Debug.Log($"\n⏰ Đã đạt tối đa {maxTurns} lượt — Kết thúc giả lập (HÒA).");
        }

        CleanupPrevious();
    }

    // ── LOGIC HÀNH ĐỘNG ───────────────────────────────────────────────────────

    /// <summary>
    /// Phe Đồng Minh: Ưu tiên Tuyệt Kỹ → Chiến Kỹ → Đánh Thường.
    /// </summary>
    private void ActAsAlly(
        HeroCombatController actor,
        HeroCombatController mainTarget,
        List<HeroCombatController> allies,
        List<HeroCombatController> enemies)
    {
        SkillResult result;

        // Ưu tiên 1: Tuyệt Kỹ nếu đủ 100 Nộ
        if (actor.CanUnleashUltimate)
        {
            Debug.Log($"\n🌟 {actor.name} XẢ TUYỆT KỸ vào [{mainTarget.name}]!");
            result = actor.CastUltimate(mainTarget, allies, enemies);
            LogSkillResult(result, actor);
            return;
        }

        // Ưu tiên 2: Chiến Kỹ nếu có SP
        if (actor.CanCastActiveSkill)
        {
            Debug.Log($"\n✨ {actor.name} tung CHIẾN KỸ vào [{mainTarget.name}]!");
            result = actor.CastActiveSkill(mainTarget, allies, enemies);
            LogSkillResult(result, actor);
            return;
        }

        // Mặc định: Đánh Thường
        Debug.Log($"\n⚔️ {actor.name} ĐÁNH THƯỜNG vào [{mainTarget.name}]");
        result = actor.CastNormalAttack(mainTarget, allies, enemies);
        LogSkillResult(result, actor);
    }

    /// <summary>
    /// Phe Quái: Luôn đánh thường vào mục tiêu HP thấp nhất.
    /// </summary>
    private void ActAsEnemy(
        HeroCombatController actor,
        HeroCombatController mainTarget,
        List<HeroCombatController> myTeam,
        List<HeroCombatController> enemyTeam)
    {
        Debug.Log($"\n👹 {actor.name} tấn công [{mainTarget.name}]");
        DamageResult dmg = DamageCalculator.Instance.CalculateDamage(
            actor.RuntimeStats, mainTarget.RuntimeStats, skillMultiplier: 1.0f);
        mainTarget.ReceiveDamage(dmg, actor);

        // Nạp Nộ khí khi tấn công
        float oldRage = actor.RuntimeStats.CurrentRage;
        actor.RuntimeStats.SetRage(
            RageService.CalculateRageOnAttack(oldRage, actor.RuntimeStats.MaxRage));
        actor.NotifyRageChanged();
    }

    // ── HELPER ────────────────────────────────────────────────────────────────

    private static HeroCombatController PickLowestHpTarget(List<HeroCombatController> team)
    {
        HeroCombatController best = null;
        float lowestHp = float.MaxValue;
        foreach (var c in team)
        {
            if (c == null || c.IsDead) continue;
            if (c.RuntimeStats.CurrentHp < lowestHp)
            {
                lowestHp = c.RuntimeStats.CurrentHp;
                best = c;
            }
        }
        return best;
    }

    private static bool IsTeamDefeated(List<HeroCombatController> team)
    {
        foreach (var c in team)
            if (c != null && !c.IsDead) return false;
        return true;
    }

    /// <summary>
    /// Xếp hàng tất cả chiến binh theo Speed giảm dần (bằng nhau thì phe Đồng Minh đi trước).
    /// </summary>
    private static List<HeroCombatController> BuildTurnQueue(
        List<HeroCombatController> allies,
        List<HeroCombatController> enemies) 
    {
        var all = new List<HeroCombatController>();
        all.AddRange(allies);
        all.AddRange(enemies);

        all.Sort((a, b) =>
        {
            int cmp = b.RuntimeStats.Speed.CompareTo(a.RuntimeStats.Speed);
            if (cmp != 0) return cmp;
            // Đồng tốc: Đồng Minh ưu tiên
            bool aIsAlly = allies.Contains(a);
            bool bIsAlly = allies.Contains(b);
            if (aIsAlly && !bIsAlly) return -1;
            if (!aIsAlly && bIsAlly) return  1;
            return 0;
        });

        Debug.Log("\n📋 THỨ TỰ LƯỢT (THEO SPEED):");
        foreach (var c in all)
            Debug.Log($"   • {c.name}  (Speed: {c.RuntimeStats.Speed})");

        return all;
    }

    // ── TẠO HERO / ENEMY ─────────────────────────────────────────────────────

    private HeroCombatController CreateHero(
        string heroName, int row, int col,
        float hp, float atk, float def, float speed,
        float critRate, float critDamage,
        bool isHitomi, ISkillPointService teamSP)
    {
        // Build SkillConfig inline
        var normalEntry = new SkillConfigEntry
        {
            skillId        = $"skill_{heroName.ToLower()}_normal",
            skillName      = isHitomi ? "Kiếm Khí Trảm" : "Đòn Đánh",
            skillPointDelta = 1,
            rageGain       = 25f,
            hits           = new List<SkillHitEntry>
                { new SkillHitEntry("Đòn Chém", TargetScope.SingleEnemy, 1.0f) }
        };

        var activeEntry = new SkillConfigEntry
        {
            skillId         = $"skill_{heroName.ToLower()}_active",
            skillName       = isHitomi ? "Bão Kiếm Quét Hàng" : "Chiến Kỹ",
            skillPointDelta = -1,
            rageGain        = 30f,
            hits            = new List<SkillHitEntry>
            {
                isHitomi
                    ? new SkillHitEntry("Chém Quét Ngang", TargetScope.EnemyRow,    1.6f)
                    : new SkillHitEntry("Đòn Mạnh",        TargetScope.SingleEnemy, 1.8f)
            }
        };

        var ultEntry = new SkillConfigEntry
        {
            skillId  = $"skill_{heroName.ToLower()}_ult",
            skillName = isHitomi ? "Trảm Nguyệt Tam Thức" : "Tuyệt Kỹ",
            rageCost = 100f,
            hits     = isHitomi
                ? new List<SkillHitEntry>
                {
                    new SkillHitEntry("Thức 1: Hoành Trảm",      TargetScope.EnemyRow,    0.5f, 0f),
                    new SkillHitEntry("Thức 2: Tung Trảm",        TargetScope.EnemyColumn, 0.7f, 0f),
                    new SkillHitEntry("Thức 3: Thiên Tuyệt Trảm", TargetScope.AllEnemies,  1.6f, 20f)
                }
                : new List<SkillHitEntry>
                {
                    new SkillHitEntry("Đại Tuyệt", TargetScope.AllEnemies, 2.0f, 10f)
                }
        };

        var passiveEntry = new PassiveConfigEntry
        {
            passiveId   = isHitomi ? "passive_hitomi_bloodblade" : $"passive_{heroName.ToLower()}",
            passiveName = isHitomi ? "Huyết Kiếm" : "Nội Tại"
        };

        HeroSkillConfig skillConfig = HeroSkillConfig.Create(
            heroId:   isHitomi ? "hero_hitomi" : $"hero_{heroName.ToLower()}",
            normal:   normalEntry,
            active:   activeEntry,
            ultimate: ultEntry,
            passive:  passiveEntry);

        HeroStats stats = HeroStats.Create(
            id:          isHitomi ? "hero_hitomi" : $"hero_{heroName.ToLower()}",
            name:        heroName,
            hp:          hp,
            atk:         atk,
            def:         def,
            speed:       speed,
            critRate:    critRate,
            critDamage:  critDamage,
            maxRage:     100f,
            skillConfig: skillConfig);

        GameObject go = new GameObject($"[ALLY] {heroName}_[R{row}_C{col}]");
        _spawnedObjects.Add(go);

        HeroCombatController ctrl = go.AddComponent<HeroCombatController>();
        ctrl.GridRow    = row;
        ctrl.GridColumn = col;
        ctrl.Initialize(stats, null, teamSP);

        return ctrl;
    }

    private HeroCombatController CreateEnemy(
        string enemyName, int row, int col,
        float hp, float atk, float def, float speed)
    {
        HeroStats stats = HeroStats.Create(
            id:    $"enemy_{enemyName.ToLower().Replace(" ", "_")}",
            name:  enemyName,
            hp:    hp,
            atk:   atk,
            def:   def,
            speed: speed);

        GameObject go = new GameObject($"[ENEMY] {enemyName}_[R{row}_C{col}]");
        _spawnedObjects.Add(go);

        HeroCombatController ctrl = go.AddComponent<HeroCombatController>();
        ctrl.GridRow    = row;
        ctrl.GridColumn = col;
        ctrl.Initialize(stats, null, new SkillPointService());

        return ctrl;
    }

    // ── SỰ KIỆN LOG ──────────────────────────────────────────────────────────

    private static void RegisterEvents(
        List<HeroCombatController> allies,
        List<HeroCombatController> enemies)
    {
        // Đồng Minh
        foreach (var ally in allies)
        {
            var a = ally;
            a.OnTakeHit += (dmg, attacker) =>
            {
                string crit = dmg.IsCrit ? " 💥CRITICAL!" : "";
                Debug.Log($"   🩸 {a.name} nhận {dmg.FinalDamage} sát thương từ [{attacker?.name ?? "?"}]{crit}" +
                          $" ➜ HP: {a.RuntimeStats.CurrentHp:F0}/{a.RuntimeStats.MaxHp:F0}" +
                          (a.RuntimeStats.Shield > 0f ? $" | 🛡️Shield: {a.RuntimeStats.Shield:F0}" : ""));
            };
            a.OnDied += dead =>
                Debug.Log($"   💀 {dead.name} ĐÃ BỊ HẠ GỤC!");
            a.OnUltimateReady += () =>
                Debug.Log($"   🌟 {a.name} NỘ ĐẦY — SẴN SÀNG TUYỆT KỸ!");
        }

        // Quái
        foreach (var enemy in enemies)
        {
            var e = enemy;
            e.OnTakeHit += (dmg, attacker) =>
            {
                string crit = dmg.IsCrit ? " 💥CRITICAL!" : "";
                Debug.Log($"   🔴 {e.name} nhận {dmg.FinalDamage} sát thương từ [{attacker?.name ?? "?"}]{crit}" +
                          $" ➜ HP: {e.RuntimeStats.CurrentHp:F0}/{e.RuntimeStats.MaxHp:F0}");
            };
            e.OnDied += dead =>
                Debug.Log($"   ☠️ {dead.name} BỊ TIÊU DIỆT!");
        }
    }

    // ── LOG KẾT QUẢ KỸ NĂNG ──────────────────────────────────────────────────

    private static void LogSkillResult(SkillResult result, HeroCombatController actor)
    {
        if (!result.IsSuccess)
        {
            Debug.Log($"   ❌ Kỹ năng thất bại: {result.Message}");
            return;
        }

        int totalTargets = result.TargetDamages != null ? result.TargetDamages.Count : 0;
        int totalDmg     = 0;
        if (result.TargetDamages != null)
            foreach (var td in result.TargetDamages) totalDmg += td.TotalDamage;

        Debug.Log($"   ✅ Kết quả: {totalTargets} mục tiêu trúng đòn, tổng sát thương = {totalDmg}" +
                  $" | 🔵 Nộ: {actor.RuntimeStats.CurrentRage:F0}/100");
    }

    // ── IN TRẠNG THÁI ─────────────────────────────────────────────────────────

    private static void PrintSideStatus(string label, List<HeroCombatController> team)
    {
        Debug.Log($"\n📊 {label}:");
        foreach (var c in team)
        {
            string dead = c.IsDead ? " [TỬ TRẬN]" : "";
            Debug.Log($"   • {c.name,-35} HP: {c.RuntimeStats.CurrentHp,6:F0}/{c.RuntimeStats.MaxHp:F0}" +
                      $"  ATK: {c.RuntimeStats.Atk:F0}  DEF: {c.RuntimeStats.Def:F0}" +
                      $"  Speed: {c.RuntimeStats.Speed:F0}{dead}");
        }
    }

    private static void PrintRoundSummary(
        List<HeroCombatController> allies,
        List<HeroCombatController> enemies)
    {
        Debug.Log("\n   ─── Tổng Kết Cuối Vòng ───");
        foreach (var c in allies)
        {
            string status = c.IsDead ? "💀 TỬ TRẬN" : $"HP {c.RuntimeStats.CurrentHp:F0}/{c.RuntimeStats.MaxHp:F0} | Nộ {c.RuntimeStats.CurrentRage:F0}";
            Debug.Log($"   🟢 {c.name}: {status}");
        }
        foreach (var c in enemies)
        {
            string status = c.IsDead ? "☠️ ĐÃ DIỆT" : $"HP {c.RuntimeStats.CurrentHp:F0}/{c.RuntimeStats.MaxHp:F0}";
            Debug.Log($"   🔴 {c.name}: {status}");
        }
    }

    private static void PrintBattleResult(
        bool allyWin,
        List<HeroCombatController> enemies,
        List<HeroCombatController> allies,
        int turnsElapsed)
    {
        PrintDivider();
        if (allyWin)
        {
            Debug.Log($"\n🏆 ĐỘI ĐỒNG MINH CHIẾN THẮNG sau {turnsElapsed} lượt! 🏆");
            Debug.Log("   Còn sống:");
            foreach (var a in allies) if (!a.IsDead)
                Debug.Log($"   ✅ {a.name} — HP: {a.RuntimeStats.CurrentHp:F0}/{a.RuntimeStats.MaxHp:F0}");
        }
        else
        {
            Debug.Log($"\n💀 ĐỘI QUÁI CHIẾN THẮNG sau {turnsElapsed} lượt! 💀");
            Debug.Log("   Quái còn sống:");
            foreach (var e in enemies) if (!e.IsDead)
                Debug.Log($"   ☠️ {e.name} — HP: {e.RuntimeStats.CurrentHp:F0}/{e.RuntimeStats.MaxHp:F0}");
        }
        PrintDivider();
    }

    private static void PrintHeader(string title)
    {
        Debug.Log("══════════════════════════════════════════════════════════════════");
        Debug.Log(title);
        Debug.Log("══════════════════════════════════════════════════════════════════");
    }

    private static void PrintDivider() =>
        Debug.Log("──────────────────────────────────────────────────────────────────");

    /// <summary>
    /// In sơ đồ trận hình dạng lưới 3 Hàng × 3 Cột cho cả 2 phe ra Console.
    /// Phe Quái hiển thị bên TRÁI, Phe Đồng Minh bên PHẢI (đối mặt nhau).
    /// </summary>
    private static void PrintBattlefield(
        List<HeroCombatController> allies,
        List<HeroCombatController> enemies)
    {
        const int ROWS = 3;
        const int COLS = 3;

        Debug.Log("\n🗺️  SƠ ĐỒ TRẬN HÌNH (Lưới 3×3)");
        Debug.Log("   ┌──── HÀNG ─────────────────────────────┐");
        Debug.Log("   │  PH QUÁI  ◄──── GIAO TRANH ────►  PH ĐỒNG MINH  │");
        Debug.Log("   │  Cột  0     1     2   ║   2     1     0  │");
        Debug.Log("   ├───────────────────────╫───────────────────┤");

        for (int row = ROWS - 1; row >= 0; row--)
        {
            string rowLabel = row == 0 ? "Hàng Trước" : row == 1 ? "Hàng Giữa " : "Hàng Sau  ";

            // Ô quái (col 0..2)
            string[] enemyCells  = new string[COLS];
            string[] allyCells   = new string[COLS];

            for (int col = 0; col < COLS; col++)
            {
                HeroCombatController foundEnemy = null;
                HeroCombatController foundAlly  = null;

                foreach (var e in enemies)
                    if (e.GridRow == row && e.GridColumn == col) { foundEnemy = e; break; }
                foreach (var a in allies)
                    if (a.GridRow == row && a.GridColumn == col) { foundAlly  = a; break; }

                enemyCells[col] = foundEnemy == null ? "  ·  "
                    : foundEnemy.IsDead ? "  ☠  "
                    : $"👹{foundEnemy.RuntimeStats.CurrentHp,4:F0}";

                allyCells[col]  = foundAlly == null ? "  ·  "
                    : foundAlly.IsDead ? "  💀  "
                    : $"🟢{foundAlly.RuntimeStats.CurrentHp,4:F0}";
            }

            // In theo thứ tự: enemy col2,1,0 ║ ally col0,1,2
            Debug.Log($"   │ {rowLabel} │ {enemyCells[2]}│{enemyCells[1]}│{enemyCells[0]} ║ {allyCells[0]}│{allyCells[1]}│{allyCells[2]} │");
        }

        Debug.Log("   └──────────────────────────────────────────┘");
        Debug.Log("   Chú thích: 👹=Quái (HP)  🟢=Đồng Minh (HP)  ·=Trống  ☠/💀=Tử Trận");
    }

    // ── DỌN DẸP ──────────────────────────────────────────────────────────────

    private void CleanupPrevious()
    {
        foreach (var go in _spawnedObjects)
            if (go != null) DestroyImmediate(go);
        _spawnedObjects.Clear();
    }
}
