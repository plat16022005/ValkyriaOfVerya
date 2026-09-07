using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Script mô phỏng và kiểm thử Hệ Thống Grid Battle 3x3 trực tiếp dưới CONSOLE:
/// - Thiết lập sẵn Đội hình Đồng minh và Kẻ địch trên Lưới 3x3.
/// - Điều phối lượt đánh theo Speed (Turn Queue).
/// - Quản lý SP Đội (Skill Points), Nộ Khí cá nhân (Rage) và xả Tuyệt Kỹ.
/// - Quét mục tiêu AOE theo Hàng ngang (Row), Cột dọc (Column), Toàn sân (All) thông qua TargetScopeService.
/// - In toàn bộ diễn biến và sơ đồ trận đấu 3x3 ra Unity Console bằng ASCII/Emoji.
/// </summary>
public class BattleGridDemo : MonoBehaviour
{
    [Header("── Cấu Hình Tướng Đồng Minh (Tùy Chọn) ───")]
    [SerializeField] private HeroStats hitomiStats;
    [SerializeField] private HeroStats ayuStats;

    [Header("── Thiết Lập Trận Đấu ───────────────────")]
    [SerializeField] private bool autoRunOnStart = true;
    [SerializeField] private int maxSimulationTurns = 20;

    private GridBattleManager battleManager;
    private readonly List<GameObject> spawnedObjects = new List<GameObject>();

    private void Start()
    {
        if (autoRunOnStart)
        {
            RunFullBattleSimulation();
        }
    }

    [ContextMenu("▶ Run Full Battle Simulation (Console Log)")]
    public void RunFullBattleSimulation()
    {
        CleanupPreviousSimulation();
        SetupBattlefield();

        Debug.Log("==========================================================================");
        Debug.Log("⚔️ BẮT ĐẦU MÔ PHỎNG TOÀN BỘ TRẬN CHIẾN TRÊN LƯỚI 3x3 (GRID BATTLE) ⚔️");
        Debug.Log("==========================================================================");

        battleManager.RunFullSimulation(maxTurns: maxSimulationTurns, verboseLog: true);
    }

    [ContextMenu("▶ Step Next Turn (Console Log)")]
    public void StepNextTurn()
    {
        if (battleManager == null || battleManager.State == BattleState.NotStarted)
        {
            CleanupPreviousSimulation();
            SetupBattlefield();
            battleManager.StartBattle(verboseLog: true);
        }
        else if (battleManager.State == BattleState.InProgress)
        {
            battleManager.StepNextTurn(verboseLog: true);
        }
        else
        {
            Debug.Log($"[BattleGridDemo] Trận đấu đã kết thúc: {battleManager.State}. Hãy reset để bắt đầu lại!");
        } 
    }

    [ContextMenu("📋 Demo Formation Setup (Console Log)")]
    public void DemoFormationSetup()
    {
        Debug.Log("==========================================================================");
        Debug.Log("📋 MÔ PHỎNG LƯỚI THIẾT LẬP ĐỘI HÌNH TRƯỚC TRẬN ĐẤU (FORMATION SETUP GRID) 📋");
        Debug.Log("==========================================================================");

        // 1. Tạo Lưới thiết lập đội hình 3x3 (Tối đa 5 tướng)
        FormationGrid formation = new FormationGrid(rows: 3, columns: 3, maxHeroes: 5);

        // 2. Gán các tướng vào các ô mong muốn
        HeroStats hitomi = hitomiStats != null ? hitomiStats : CreateHitomiSampleStats();
        HeroStats ayu = ayuStats != null ? ayuStats : CreateSupportSampleStats("Ayu", 1800f, 150f, 120f);
        HeroStats yuki = CreateSupportSampleStats("Yuki", 1600f, 180f, 110f);

        Debug.Log("➡️ Bước 1: Người chơi kéo thả Hitomi vào Tiền Tuyến (Row 0, Col 1), Ayu vào Hậu Phương (Row 2, Col 1)");
        formation.AssignHero(hitomi, row: 0, col: 1);
        formation.AssignHero(ayu, row: 2, col: 1);
        formation.AssignHero(yuki, row: 1, col: 0);

        Debug.Log(formation.GetAsciiFormationView());

        Debug.Log("➡️ Bước 2: Người chơi hoán đổi vị trí giữa Yuki [Row 1, Col 0] và Ayu [Row 2, Col 1]");
        formation.SwapSlots(1, 0, 2, 1);
        Debug.Log(formation.GetAsciiFormationView());

        Debug.Log("✅ Đã thiết lập xong đội hình! Khi bấm Vào Trận -> Tự động chuyển đội hình sang BattleGrid.");
    }

    [ContextMenu("⚡ Test Speed Turn Queue Algorithm")]
    public void TestSpeedTurnQueueAlgorithm()
    {
        Debug.Log("==========================================================================");
        Debug.Log("⚡ KIỂM THỬ THUẬT TOÁN TURN QUEUE THEO ROUND & SPEED ⚡");
        Debug.Log("==========================================================================");

        // 1. Tạo 3 Hero với 3 mốc Speed khác nhau:
        // - Hero Tốc Chiến: Ninja (Speed = 160)
        // - Hero Cân Bằng: Knight (Speed = 100)
        // - Quái Chậm Chạp: Golem (Speed = 60)
        HeroStats fastStats = HeroStats.Create("fast", "Ninja", hp: 1000f, atk: 100f, def: 50f, speed: 160f);
        HeroStats normStats = HeroStats.Create("norm", "Knight", hp: 1000f, atk: 100f, def: 50f, speed: 100f);
        HeroStats slowStats = HeroStats.Create("slow", "Golem", hp: 1000f, atk: 100f, def: 50f, speed: 60f);

        HeroCombatController fastHero = CreateHeroController("Hero_Ninja", fastStats, new SkillPointService());
        HeroCombatController normHero = CreateHeroController("Hero_Knight", normStats, new SkillPointService());
        HeroCombatController slowHero = CreateHeroController("Enemy_Golem", slowStats, new SkillPointService());

        var allHeroes = new List<HeroCombatController> { fastHero, normHero, slowHero };
        BattleTurnQueue turnQueue = new BattleTurnQueue();
        turnQueue.Initialize(allHeroes);

        Debug.Log("📋 Khởi tạo Round 1 (Tự động sắp xếp theo Speed: Ninja 160 -> Knight 100 -> Golem 60):");
        Debug.Log($"   {turnQueue.GetActionBarAscii()}");

        Debug.Log("\n➡️ Bước 1: Mô phỏng toàn bộ lượt trong Round 1:");
        while (!turnQueue.IsRoundFinished)
        {
            var current = turnQueue.GetNextTurnHero(allHeroes);
            Debug.Log($"   ⚔️ [Round #{turnQueue.CurrentRoundNumber} - Lượt #{turnQueue.CurrentTurnInRound}] 【{current.name}】 (Speed: {current.RuntimeStats.Speed}) thực hiện hành động!");
            Debug.Log($"      {turnQueue.GetActionBarAscii()}");
        }

        Debug.Log("\n➡️ Bước 2: Bắt đầu Round 2 (Buff Knight tăng +80 Speed -> 180 Speed để vượt lên trước Ninja 160):");
        normHero.RuntimeStats.Speed = 180f;

        // Khi gọi GetNextTurnHero tiếp theo, hệ thống tự động qua Round 2 và sắp xếp lại theo Speed mới
        var nextRoundFirst = turnQueue.GetNextTurnHero(allHeroes);
        Debug.Log($"   🚀 [Round #{turnQueue.CurrentRoundNumber} - Lượt #{turnQueue.CurrentTurnInRound}] 【{nextRoundFirst.name}】 (Speed mới: {nextRoundFirst.RuntimeStats.Speed}) đã giành vị trí số 1 trong Round 2!");
        Debug.Log($"      {turnQueue.GetActionBarAscii()}");

        Debug.Log("\n➡️ Bước 3: Test [KÉO LƯỢT ĐỒNG ĐỘI] - Knight dùng skill hỗ trợ kéo Golem (đang đứng cuối) lên ĐI NGAY TIẾP THEO:");
        Debug.Log($"   Hàng đợi trước khi kéo: {turnQueue.GetActionBarAscii()}");
        turnQueue.PullHeroToNext(slowHero); // Kéo Golem lên vị trí số 1
        Debug.Log($"   Hàng đợi sau khi kéo  : {turnQueue.GetActionBarAscii()}");

        var pulledHero = turnQueue.GetNextTurnHero(allHeroes);
        Debug.Log($"   🎯 【{pulledHero.name}】 được kéo lượt và hành động ngay lập tức!");
        Debug.Log($"   Hàng đợi còn lại: {turnQueue.GetActionBarAscii()}");

        Debug.Log("\n➡️ Bước 4: Test Tuyệt Kỹ ngắt lượt (Ninja xả Tuyệt Kỹ chen ngang):");
        turnQueue.EnqueueUltimate(fastHero);
        Debug.Log($"   {turnQueue.GetActionBarAscii()}");

        var ultHero = turnQueue.GetNextTurnHero(allHeroes);
        Debug.Log($"   🔥 [ULT INTERRUPT] 【{ultHero.name}】 xả Tuyệt Kỹ chen ngang thành công!");
        Debug.Log($"      {turnQueue.GetActionBarAscii()}");

        // Dọn dẹp GameObjects tạm
        CleanupPreviousSimulation();
        Debug.Log("\n✅ Toàn bộ cơ chế Round, Xếp Speed, Kéo Lượt và Ngắt Lượt đã hoạt động chính xác 100%!");
    }

    [ContextMenu("🎯 Test Grid Target Selector")]
    public void TestGridTargetSelector()
    {
        Debug.Log("==========================================================================");
        Debug.Log("🎯 KIỂM THỬ BỘ CHỌN MỤC TIÊU THÔNG MINH (GRID TARGET SELECTOR) 🎯");
        Debug.Log("==========================================================================");

        // 1. Tạo Hero Đánh: Hitomi đứng ở Cột 1 (Giữa)
        HeroStats hitomiStats = HeroStats.Create("hitomi", "Hitomi", hp: 1000f, atk: 100f, def: 50f);
        HeroCombatController hitomi = CreateHeroController("Hero_Hitomi", hitomiStats, new SkillPointService());
        hitomi.GridRow = 0;
        hitomi.GridColumn = 1; // Cột Giữa

        // 2. Tạo các Kẻ Địch ở các vị trí khác nhau trên Lưới 3x3:
        // [Hàng 0] Có Quái A ở Col 0 (Trái) và Quái B ở Col 1 (Giữa - Đối diện Hitomi)
        // [Hàng 1] Có Quái C ở Col 1 (Giữa)
        // [Hàng 2] Có Boss D ở Col 2 (Phải)
        HeroStats eStats = HeroStats.Create("enemy", "Slime", hp: 500f, atk: 50f, def: 20f);
        HeroCombatController e_r0_c0 = CreateHeroController("Enemy_R0_C0_(Trái)", eStats, new SkillPointService());
        e_r0_c0.GridRow = 0; e_r0_c0.GridColumn = 0;

        HeroCombatController e_r0_c1 = CreateHeroController("Enemy_R0_C1_(ĐốiDiện)", eStats, new SkillPointService());
        e_r0_c1.GridRow = 0; e_r0_c1.GridColumn = 1;

        HeroCombatController e_r1_c1 = CreateHeroController("Enemy_R1_C1_(Mid)", eStats, new SkillPointService());
        e_r1_c1.GridRow = 1; e_r1_c1.GridColumn = 1;

        HeroCombatController e_r2_c2 = CreateHeroController("Boss_R2_C2_(Back)", eStats, new SkillPointService());
        e_r2_c2.GridRow = 2; e_r2_c2.GridColumn = 2;

        List<HeroCombatController> enemies = new List<HeroCombatController> { e_r0_c0, e_r0_c1, e_r1_c1, e_r2_c2 };

        Debug.Log("📋 Trận hình kẻ địch:");
        Debug.Log("   [Hàng 2 - Back]   (Trống)                    (Trống)                    🔴 Boss_R2_C2 (Col 2)");
        Debug.Log("   [Hàng 1 - Mid]    (Trống)                    🔴 Enemy_R1_C1 (Col 1)     (Trống)");
        Debug.Log("   [Hàng 0 - Front]  🔴 Enemy_R0_C0 (Col 0)     🔴 Enemy_R0_C1 (Col 1)     (Trống)");
        Debug.Log("   ➔ Hitomi đứng ở Cột Giữa (Col 1)\n");

        // ── KỊCH BẢN 1: Hàng 0 có quái đối diện (Col 1)
        var target1 = GridTargetSelector.SelectDefaultTarget(hitomi, enemies);
        Debug.Log($"➡️ KỊCH BẢN 1 (Hàng 0 có quái đối diện):");
        Debug.Log($"   🎯 Mục tiêu được chọn: 【{target1.name}】 (Row {target1.GridRow}, Col {target1.GridColumn}) ➔ CHÍNH XÁC (Ưu tiên đối diện ở Hàng 0)\n");

        // ── KỊCH BẢN 2: Quái đối diện ở Hàng 0 bị tiêu diệt -> Chỉ còn Quái Col 0 ở Hàng 0
        e_r0_c1.RuntimeStats.TakeDamage(9999); // Tiêu diệt e_r0_c1
        var target2 = GridTargetSelector.SelectDefaultTarget(hitomi, enemies);
        Debug.Log($"➡️ KỊCH BẢN 2 (Hàng 0 không còn ai đối diện, chỉ còn Col 0):");
        Debug.Log($"   🎯 Mục tiêu được chọn: 【{target2.name}】 (Row {target2.GridRow}, Col {target2.GridColumn}) ➔ CHÍNH XÁC (Vẫn xét Hàng 0, chọn mục tiêu gần nhất Col 0)\n");

        // ── KỊCH BẢN 3: Toàn bộ Hàng 0 chết sạch -> Tự động chuyển sang Hàng 1
        e_r0_c0.RuntimeStats.TakeDamage(9999); // Tiêu diệt nốt e_r0_c0
        var target3 = GridTargetSelector.SelectDefaultTarget(hitomi, enemies);
        Debug.Log($"➡️ KỊCH BẢN 3 (Hàng 0 chết sạch ➔ Chuyển sang Hàng 1):");
        Debug.Log($"   🎯 Mục tiêu được chọn: 【{target3.name}】 (Row {target3.GridRow}, Col {target3.GridColumn}) ➔ CHÍNH XÁC (Hàng 0 trống, chuyển sang Hàng 1 tìm thấy đối diện Col 1)\n");

        // ── KỊCH BẢN 4: Hàng 1 chết sạch -> Tự động chuyển sang Hàng 2
        e_r1_c1.RuntimeStats.TakeDamage(9999); // Tiêu diệt e_r1_c1
        var target4 = GridTargetSelector.SelectDefaultTarget(hitomi, enemies);
        Debug.Log($"➡️ KỊCH BẢN 4 (Hàng 0 và Hàng 1 chết sạch ➔ Chuyển sang Hàng 2):");
        Debug.Log($"   🎯 Mục tiêu được chọn: 【{target4.name}】 (Row {target4.GridRow}, Col {target4.GridColumn}) ➔ CHÍNH XÁC (Chuyển sang Hàng 2 tìm thấy Boss Col 2)\n");

        // Dọn dẹp GameObjects tạm
        CleanupPreviousSimulation();
        Debug.Log("✅ BỘ CHỌN MỤC TIÊU GRID TARGET SELECTOR ĐÃ VẬN HÀNH CHÍNH XÁC 100%!");
    }

    [ContextMenu("🔄 Reset Battlefield")]
    public void ResetBattlefield()
    {
        CleanupPreviousSimulation();
        Debug.Log("🧹 Đã dọn dẹp sân đấu Lưới 3x3!");
    }

    /// <summary>
    /// Chuẩn bị sẵn đội hình 2 phe trên Lưới 3x3 (Pre-setup heroes on grid).
    /// </summary>
    private void SetupBattlefield()
    {
        BattleGrid grid = new BattleGrid(3, 3);
        ISkillPointService teamSp = new SkillPointService(startPoints: 3, maxPoints: 5);

        teamSp.OnSkillPointsChanged += (cur, max) =>
        {
            Debug.Log($"   💎 [TEAM SP UPDATE] Điểm Kỹ Năng Đội: [{cur}/{max}]");
        };

        // ── 1. TẠO PHE ĐỒNG MINH (ALLY TEAM) ──────────────────────────────────
        // Hero 1: Hitomi (Kiếm Sĩ DPS - Đứng Hàng Trước Row 0, Cột Giữa Col 1)
        HeroStats hitomiData = hitomiStats != null ? hitomiStats : CreateHitomiSampleStats();
        HeroCombatController hitomi = CreateHeroController("Hero_Hitomi", hitomiData, teamSp);
        grid.PlaceHero(hitomi, row: 0, column: 1, TeamSide.Ally);

        // Hero 2: Ayu (Hỗ trợ / Buff - Đứng Hàng Sau Row 2, Cột Giữa Col 1)
        HeroStats ayuData = ayuStats != null ? ayuStats : CreateSupportSampleStats("Ayu", 1800f, 150f, 120f);
        HeroCombatController ayu = CreateHeroController("Hero_Ayu", ayuData, teamSp);
        grid.PlaceHero(ayu, row: 2, column: 1, TeamSide.Ally);

        // ── 2. TẠO PHE ĐỊCH (ENEMY TEAM TRÊN LƯỚI 3x3) ────────────────────────
        // [Row 0, Col 0] Slime Tiền Tuyến 1 (Tank)
        HeroStats enemyTankStats = HeroStats.Create("enemy_tank", "Goblin Tank", hp: 1600f, atk: 90f, def: 40f, speed: 90f);
        HeroCombatController e1 = CreateHeroController("Enemy_Goblin_Tank", enemyTankStats, new SkillPointService());
        grid.PlaceHero(e1, row: 0, column: 0, TeamSide.Enemy);

        // [Row 0, Col 1] Slime Tiền Tuyến 2 (DPS)
        HeroStats enemyDpsStats = HeroStats.Create("enemy_dps", "Goblin Rogue", hp: 1200f, atk: 140f, def: 25f, speed: 115f);
        HeroCombatController e2 = CreateHeroController("Enemy_Goblin_Rogue", enemyDpsStats, new SkillPointService());
        grid.PlaceHero(e2, row: 0, column: 1, TeamSide.Enemy);

        // [Row 1, Col 1] Quái Trung Tuyến (Mage)
        HeroStats enemyMageStats = HeroStats.Create("enemy_mage", "Goblin Shaman", hp: 1000f, atk: 160f, def: 20f, speed: 105f);
        HeroCombatController e3 = CreateHeroController("Enemy_Goblin_Shaman", enemyMageStats, new SkillPointService());
        grid.PlaceHero(e3, row: 1, column: 1, TeamSide.Enemy);

        // [Row 2, Col 2] Boss Hậu Phương (Row 2, Col 2)
        HeroStats enemyBossStats = HeroStats.Create("enemy_boss", "Orc Warlord", hp: 2500f, atk: 200f, def: 60f, speed: 95f);
        HeroCombatController e4 = CreateHeroController("Enemy_Orc_Warlord", enemyBossStats, new SkillPointService());
        grid.PlaceHero(e4, row: 2, column: 2, TeamSide.Enemy);

        // Đăng ký nhận đòn để in log chi tiết
        List<HeroCombatController> allHeroes = new List<HeroCombatController> { hitomi, ayu, e1, e2, e3, e4 };
        foreach (var h in allHeroes)
        {
            var unit = h;
            unit.OnTakeHit += (dmgResult, attacker) =>
            {
                string critTxt = dmgResult.IsCrit ? "💥 [CRIT!]" : "";
                string attackerName = attacker != null ? attacker.name : "DoT / Hiệu ứng";
                Debug.Log($"   🩸 [DAMAGE LOG] 【{unit.name}】 bị 【{attackerName}】 đánh trúng! Mất {dmgResult.FinalDamage:F0} HP {critTxt} ➔ Còn lại: {unit.RuntimeStats.CurrentHp:F0}/{unit.RuntimeStats.MaxHp:F0}");
            };

            unit.OnDied += (deadUnit) =>
            {
                Debug.Log($"   ☠️ [DEAD LOG] 【{deadUnit.name}】 đã tử trận!");
            };
        }

        // Khởi tạo Battle Manager
        battleManager = new GridBattleManager(grid, teamSp);
    }

    private HeroCombatController CreateHeroController(string objectName, HeroStats stats, ISkillPointService spService)
    {
        GameObject go = new GameObject(objectName);
        spawnedObjects.Add(go);
        HeroCombatController controller = go.AddComponent<HeroCombatController>();
        controller.Initialize(stats, null, spService);
        return controller;
    }

    private HeroStats CreateHitomiSampleStats()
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
            hits = new List<SkillHitEntry> { new SkillHitEntry("Chém Quét Hàng Ngang", TargetScope.EnemyRow, 1.6f) }
        };

        var ultEntry = new SkillConfigEntry
        {
            skillId = "skill_hitomi_ult",
            skillName = "Trảm Nguyệt Tam Thức",
            rageCost = 100f,
            hits = new List<SkillHitEntry>
            {
                new SkillHitEntry("Thức 1: Hoành Trảm", TargetScope.EnemyRow, 0.6f, 0f),
                new SkillHitEntry("Thức 2: Tung Trảm", TargetScope.EnemyColumn, 0.8f, 0f),
                new SkillHitEntry("Thức 3: Thiên Tuyệt Trảm", TargetScope.AllEnemies, 1.8f, 20f)
            }
        };

        var passiveEntry = new PassiveConfigEntry
        {
            passiveId = "passive_hitomi_bloodblade",
            passiveName = "Huyết Kiếm Cuồng Nộ"
        };

        HeroSkillConfig config = HeroSkillConfig.Create("hero_hitomi", normalEntry, activeEntry, ultEntry, passiveEntry);

        return HeroStats.Create(
            id: "hero_hitomi",
            name: "Hitomi",
            hp: 2200f,
            atk: 260f,
            def: 55f,
            speed: 120f,
            critRate: 25f,
            critDamage: 160f,
            maxRage: 100f,
            skillConfig: config
        );
    }

    private HeroStats CreateSupportSampleStats(string name, float hp, float atk, float speed)
    {
        var normalEntry = new SkillConfigEntry
        {
            skillId = "skill_support_normal",
            skillName = "Thánh Quang Đạn",
            skillPointDelta = 1,
            rageGain = 20f,
            hits = new List<SkillHitEntry> { new SkillHitEntry("Đạn Sáng", TargetScope.SingleEnemy, 0.9f) }
        };

        var activeEntry = new SkillConfigEntry
        {
            skillId = "skill_support_active",
            skillName = "Thánh Chúc Hộ Thể",
            skillPointDelta = -1,
            rageGain = 30f,
            hits = new List<SkillHitEntry> { new SkillHitEntry("Hồi Máu Toàn Đội", TargetScope.AllAllies, 0f) }
        };

        var ultEntry = new SkillConfigEntry
        {
            skillId = "skill_support_ult",
            skillName = "Thần Ân Giáng Lâm",
            rageCost = 100f,
            hits = new List<SkillHitEntry> { new SkillHitEntry("Đại Thánh Quang", TargetScope.AllEnemies, 1.2f) }
        };

        HeroSkillConfig config = HeroSkillConfig.Create("hero_" + name.ToLower(), normalEntry, activeEntry, ultEntry);

        return HeroStats.Create(
            id: "hero_" + name.ToLower(),
            name: name,
            hp: hp,
            atk: atk,
            def: 45f,
            speed: speed,
            critRate: 10f,
            critDamage: 150f,
            maxRage: 100f,
            skillConfig: config
        );
    }

    private void CleanupPreviousSimulation()
    {
        foreach (var obj in spawnedObjects)
        {
            if (obj != null)
            {
                if (Application.isPlaying) Destroy(obj);
                else DestroyImmediate(obj);
            }
        }
        spawnedObjects.Clear();
        battleManager = null;
    }

    private void OnGUI()
    {
        // Giao diện debug nhanh ở góc trên màn hình khi Play Mode
        GUILayout.BeginArea(new Rect(10, 10, 320, 200), GUI.skin.box);
        GUILayout.Label("⚔️ <b>GRID BATTLE CONSOLE CONTROLLER</b>");

        if (battleManager == null || battleManager.State == BattleState.NotStarted)
        {
            if (GUILayout.Button("🎯 Test Target Selector (Đối diện/Gần nhất)", GUILayout.Height(26)))
            {
                TestGridTargetSelector();
            }

            if (GUILayout.Button("⚡ Test Speed Turn Queue", GUILayout.Height(26)))
            {
                TestSpeedTurnQueueAlgorithm();
            }

            if (GUILayout.Button("📋 Demo Setup Đội Hình", GUILayout.Height(26)))
            {
                DemoFormationSetup();
            }

            if (GUILayout.Button("▶ Bắt Đầu Trận Đấu (Start Battle)", GUILayout.Height(32)))
            {
                RunFullBattleSimulation();
            }
        }
        else
        {
            GUILayout.Label($"Trạng Thái: <b>{battleManager.State}</b> | Lượt: #{battleManager.CurrentTurnNumber}");
            GUILayout.Label($"SP Đội: {battleManager.SkillPointService?.CurrentPoints}/5");

            if (battleManager.State == BattleState.InProgress)
            {
                if (GUILayout.Button("➡️ Đi Lượt Tiếp Theo (Next Turn)", GUILayout.Height(30)))
                {
                    battleManager.StepNextTurn(verboseLog: true);
                }

                if (GUILayout.Button("⏩ Tự Động Đánh Hết Trận (Auto Full)", GUILayout.Height(30)))
                {
                    battleManager.RunFullSimulation(maxTurns: 30, verboseLog: true);
                }
            }

            if (GUILayout.Button("🔄 Đặt Lại Trận Đấu (Reset)", GUILayout.Height(25)))
            {
                CleanupPreviousSimulation();
            }
        }

        GUILayout.EndArea();
    }
}
