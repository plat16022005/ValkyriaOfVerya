using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [DTO] Cấu hình một đơn vị Quái / Kẻ địch xuất hiện trên Lưới 3x3 trong trận đấu.
/// </summary>
[Serializable]
public class EnemySpawnEntry
{
    public string enemyId = "enemy_goblin";
    public string enemyName = "Goblin Warrior";
    [Range(0, 2)] public int row = 0;
    [Range(0, 2)] public int column = 0;
    public HeroStats enemyStats;
    public GameObject enemyPrefab;
    public bool overrideDodgeParry = false;
    public float dodgeRate = 0f;
    public float parryRate = 0f;
    public bool overrideCritRate = false;
    public float critRate = 0f;
}

/// <summary>
/// [Service / Spawner] Đọc dữ liệu đội hình người chơi đã lưu từ <see cref="FormationStorageService"/>
/// và khởi tạo toàn bộ Tướng Đồng Minh lên Lưới Trận Hình Chiến Đấu 3x3 (<see cref="BattleGrid"/>).
/// <para>
/// - Tự động tra cứu <see cref="HeroStats"/> và Prefab 3D qua danh sách ánh xạ <see cref="HeroPrefabMapping"/>.
/// - Tính toán vị trí sàn 3D và góc quay mặt chính xác qua <see cref="CombatBattlefieldLayout"/>.
/// - Tự động gắn <see cref="HeroCombatController"/> và <see cref="HeroCombatAnimationView"/>.
/// - Có cơ chế Fallback thông minh: nếu người chơi chưa vào màn xếp trận hình, tự động tạo đội hình mẫu sẵn có (Hitomi, Ayu) để kiểm thử ngay lập tức.
/// </para>
/// </summary>
public class CombatFormationSpawner : MonoBehaviour
{
    [Header("── Bố Trí Không Gian 3D (Layout) ─────────────────")]
    [SerializeField] private CombatBattlefieldLayout battlefieldLayout;

    [Header("── Danh Sách Ánh Xạ Tướng (Mappings) ─────────────")]
    [Tooltip("Danh sách ánh xạ giữa Hero ID, ScriptableObject chỉ số và Prefab nhân vật 3D")]
    [SerializeField] private List<HeroPrefabMapping> heroMappings = new List<HeroPrefabMapping>();

    [Header("── Danh Sách HeroStats Dự Phòng (Fallback) ────────")]
    [Tooltip("Các ScriptableObject HeroStats có sẵn trong dự án để tìm kiếm dự phòng")]
    [SerializeField] private List<HeroStats> fallbackHeroes = new List<HeroStats>();

    [Header("── Cấu Hình Quái Địch Mẫu (Enemy Formation) ──────")]
    [Tooltip("Danh sách kẻ địch xuất hiện trên sân (để trống sẽ tự động tạo wave chuẩn gồm 4 quái)")]
    [SerializeField] private List<EnemySpawnEntry> customEnemyWave = new List<EnemySpawnEntry>();

    public event Action<HeroCombatController, TeamSide> OnUnitSpawned;
    public event Action<List<HeroCombatController>> OnAllyFormationSpawned;
    public event Action<List<HeroCombatController>> OnEnemyFormationSpawned;

    private readonly List<GameObject> spawnedGameObjects = new List<GameObject>();

    private void Awake()
    {
        if (battlefieldLayout == null)
        {
            battlefieldLayout = GetComponent<CombatBattlefieldLayout>();
            if (battlefieldLayout == null)
            {
                battlefieldLayout = FindFirstObjectByType<CombatBattlefieldLayout>();
            }
        }

        // Đăng ký các ScriptableObject cục bộ vào SystemConfigManager để làm template avatar/skills
        if (fallbackHeroes != null && fallbackHeroes.Count > 0)
        {
            SystemConfigManager.Instance.RegisterLocalTemplates(fallbackHeroes);
        }

        if (heroMappings != null)
        {
            foreach (var m in heroMappings)
            {
                if (m != null && m.heroStats != null)
                {
                    SystemConfigManager.Instance.RegisterLocalTemplate(m.heroStats);
                }
            }
        }
    }

    /// <summary>
    /// Đọc dữ liệu đội hình lưu của người chơi và sinh các tướng lên Lưới Phe Ta (Ally 3x3).
    /// </summary>
    public List<HeroCombatController> SpawnPlayerFormation(
        BattleGrid battleGrid, 
        ISkillPointService teamSpService, 
        Transform parentRoot = null)
    {
        if (battleGrid == null)
        {
            Debug.LogError("[CombatFormationSpawner] BattleGrid null, không thể xếp đội hình!");
            return new List<HeroCombatController>();
        }

        List<HeroCombatController> spawnedAllies = new List<HeroCombatController>();

        // 1. Đọc dữ liệu đã lưu từ ngữ cảnh Đấu trường (nếu đang PvP) hoặc FormationStorageService (Chiến dịch)
        SavedFormationData savedData = null;
        if (ArenaBattleContext.HasActiveArenaMatch)
        {
            savedData = new SavedFormationData();
            var myArenaSlots = ArenaBattleContext.MyArenaTeam;
            if (myArenaSlots != null && myArenaSlots.Count > 0)
            {
                foreach (var s in myArenaSlots)
                {
                    if (s != null && !string.IsNullOrWhiteSpace(s.HeroId))
                    {
                        savedData.slots.Add(new SavedFormationSlot(s.HeroId, s.Row, s.Column));
                    }
                }
            }
            else
            {
                savedData.slots.Add(new SavedFormationSlot("hero_hitomi", 1, 1));
            }
        }
        else if (FormationStorageService.HasSavedFormation())
        {
            savedData = FormationStorageService.LoadFormation();
        }

        bool hasValidSavedSlots = savedData != null && savedData.slots != null && savedData.slots.Count > 0;

        if (hasValidSavedSlots)
        {
            Debug.Log($"📥 [CombatFormationSpawner] Đang đọc đội hình người chơi đã lưu ({savedData.slots.Count} tướng)...");

            foreach (var slot in savedData.slots)
            {
                // Quy chuẩn kiến trúc 3x3 đồng bộ: BattleRow = slot.row (1:1 trực tiếp)
                int battleRow = slot.row;
                var heroCtrl = SpawnSingleHero(slot.heroId, battleRow, slot.column, teamSpService, parentRoot);
                if (heroCtrl != null)
                {
                    battleGrid.PlaceHero(heroCtrl, battleRow, slot.column, TeamSide.Ally);
                    spawnedAllies.Add(heroCtrl);
                }
            }
        }
        else
        {
            Debug.LogWarning("⚠️ [CombatFormationSpawner] Chưa tìm thấy đội hình đã lưu trong PlayerPrefs! Đang kích hoạt đội hình mẫu dự phòng 3x3 (Hitomi Tiền Tuyến [R0, C1] & Ayu Hậu Phương [R2, C1])...");

            // Fallback: Hitomi ở Tiền Tuyến (Row 0, Col 1), Ayu ở Hậu Phương (Row 2, Col 1)
            var hitomi = SpawnSingleHero("hero_hitomi", 0, 1, teamSpService, parentRoot);
            if (hitomi != null)
            {
                battleGrid.PlaceHero(hitomi, 0, 1, TeamSide.Ally);
                spawnedAllies.Add(hitomi);
            }

            var ayu = SpawnSingleHero("hero_ayu", 2, 1, teamSpService, parentRoot);
            if (ayu != null)
            {
                battleGrid.PlaceHero(ayu, 2, 1, TeamSide.Ally);
                spawnedAllies.Add(ayu);
            }
        }

        Debug.Log($"✅ [CombatFormationSpawner] Đã hoàn tất xếp {spawnedAllies.Count} Tướng Đồng Minh lên Lưới Chiến Đấu 3x3!");
        OnAllyFormationSpawned?.Invoke(spawnedAllies);
        return spawnedAllies;
    }

    /// <summary>
    /// Sinh một Tướng cụ thể tại (Row, Column) và đưa vào không gian 3D.
    /// </summary>
    public HeroCombatController SpawnSingleHero(
        string heroId, 
        int row, 
        int column, 
        ISkillPointService teamSp, 
        Transform parentRoot = null)
    {
        // 1. Tìm thông tin ánh xạ Hero Mapping & tra cứu chỉ số (ưu tiên SystemConfigManager / Firebase)
        HeroPrefabMapping mapping = FindMapping(heroId);
        HeroStats stats = GetHeroStats(heroId);

        if (stats == null)
        {
            stats = mapping?.heroStats != null ? mapping.heroStats : ResolveHeroStats(heroId);
        }

        if (stats == null)
        {
            Debug.LogWarning($"[CombatFormationSpawner] Không tìm thấy HeroStats cho ID '{heroId}', tạo chỉ số cơ bản tạm thời.");
            stats = HeroStats.Create(heroId, heroId, hp: 1500f, atk: 180f, def: 50f, speed: 100f);
        }

        // 2. Tính vị trí 3D và góc nhìn
        Vector3 spawnPos = battlefieldLayout != null 
            ? battlefieldLayout.GetSlotWorldPosition(row, column, TeamSide.Ally) 
            : new Vector3(-3f + (1 - row) * 2f, 0f, (1 - column) * 2f);

        Quaternion spawnRot = battlefieldLayout != null 
            ? battlefieldLayout.GetFacingRotation(TeamSide.Ally) 
            : Quaternion.LookRotation(Vector3.right);

        // 3. Khởi tạo GameObject nhân vật
        GameObject heroObj;
        if (mapping != null && mapping.characterPrefab != null)
        {
            heroObj = Instantiate(mapping.characterPrefab, spawnPos, spawnRot, parentRoot);
            heroObj.name = $"Hero_{stats.HeroName}_[R{row}_C{column}]";
        }
        else
        {
            // Fallback tạo visual tạm nếu chưa gắn prefab
            heroObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            heroObj.name = $"Hero_{stats.HeroName}_[R{row}_C{column}]";
            heroObj.transform.position = spawnPos;
            heroObj.transform.rotation = spawnRot;
            if (parentRoot != null) heroObj.transform.SetParent(parentRoot);
        }

        spawnedGameObjects.Add(heroObj);

        // Vô hiệu hóa tính năng kéo thả DraggableHero trên nhân vật chiến đấu
        var draggables = heroObj.GetComponentsInChildren<DraggableHero>(true);
        foreach (var draggable in draggables)
        {
            if (draggable != null)
            {
                draggable.CancelDrag();
                draggable.CanDrag = false;
                draggable.enabled = false;
            }
        }

        // 4. Gắn & Khởi tạo Controller kèm dữ liệu Level/Star từ Singleton PlayerDataManager (Firebase)
        HeroCombatController controller = heroObj.GetComponent<HeroCombatController>();
        if (controller == null)
        {
            controller = heroObj.AddComponent<HeroCombatController>();
        }

        UserHeroData userHeroData = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.GetHero(heroId) : null;

        controller.GridRow = row;
        controller.GridColumn = column;
        controller.Team = TeamSide.Ally;
        controller.Initialize(stats, userHeroData, teamSp);

        // 5. Gắn tầng Animation View & Character Sockets
        if (heroObj.GetComponent<HeroCombatAnimationView>() == null)
        {
            heroObj.AddComponent<HeroCombatAnimationView>();
        }

        var sockets = heroObj.GetComponent<CharacterSockets>();
        if (sockets == null)
        {
            sockets = heroObj.AddComponent<CharacterSockets>();
            sockets.AutoFindSockets();
        }

        Debug.Log($"   🛡️ [Xuất Trận] 【{stats.HeroName}】 vào vị trí [Hàng {row}, Cột {column}] | HP: {stats.BaseHp:F0} | ATK: {stats.BaseAtk:F0} | SPD: {stats.BaseSpeed:F0}");
        OnUnitSpawned?.Invoke(controller, TeamSide.Ally);

        return controller;
    }

    /// <summary>
    /// Sinh một Tướng đồng minh chi viện (Guest / Tutorial Reinforcement) giữa trận mà không đọc PlayerDataManager.
    /// </summary>
    public HeroCombatController SpawnGuestAllyHero(
        string heroId,
        int row,
        int column,
        ISkillPointService teamSp,
        Transform parentRoot = null,
        float hpOverride = 0f,
        float atkOverride = 0f,
        float defOverride = 0f,
        float speedOverride = 0f)
    {
        HeroPrefabMapping mapping = FindMapping(heroId);
        HeroStats templateStats = GetHeroStats(heroId)
                               ?? (mapping != null ? mapping.heroStats : null)
                               ?? ResolveHeroStats(heroId);

        HeroStats stats;
        if (templateStats != null)
        {
            if (hpOverride > 0f || atkOverride > 0f || defOverride > 0f || speedOverride > 0f)
            {
                stats = HeroStats.Create(
                    id: string.IsNullOrWhiteSpace(templateStats.HeroId) ? heroId : templateStats.HeroId,
                    name: string.IsNullOrWhiteSpace(templateStats.HeroName) ? heroId : templateStats.HeroName,
                    hp: hpOverride > 0f ? hpOverride : templateStats.BaseHp,
                    atk: atkOverride > 0f ? atkOverride : templateStats.BaseAtk,
                    def: defOverride > 0f ? defOverride : templateStats.BaseDef,
                    speed: speedOverride > 0f ? speedOverride : templateStats.BaseSpeed,
                    critRate: templateStats.BaseCritRate,
                    critDamage: templateStats.BaseCritDamage,
                    maxRage: templateStats.MaxRage,
                    skillConfig: templateStats.HeroSkillConfig,
                    avatarImage: templateStats.AvatarImage,
                    fullBodyImage: templateStats.FullBodyImage,
                    rarity: templateStats.Rarity,
                    role: templateStats.Role,
                    dodgeRate: templateStats.BaseDodgeRate,
                    parryRate: templateStats.BaseParryRate);
            }
            else
            {
                stats = templateStats;
            }
        }
        else
        {
            stats = HeroStats.Create(
                id: heroId,
                name: heroId,
                hp: hpOverride > 0f ? hpOverride : 1800f,
                atk: atkOverride > 0f ? atkOverride : 220f,
                def: defOverride > 0f ? defOverride : 60f,
                speed: speedOverride > 0f ? speedOverride : 115f);
        }

        Vector3 spawnPos = battlefieldLayout != null
            ? battlefieldLayout.GetSlotWorldPosition(row, column, TeamSide.Ally)
            : new Vector3(-3f + (1 - row) * 2f, 0f, (1 - column) * 2f);

        Quaternion spawnRot = battlefieldLayout != null
            ? battlefieldLayout.GetFacingRotation(TeamSide.Ally)
            : Quaternion.LookRotation(Vector3.right);

        GameObject heroObj;
        if (mapping != null && mapping.characterPrefab != null)
        {
            heroObj = Instantiate(mapping.characterPrefab, spawnPos, spawnRot, parentRoot);
            heroObj.name = $"Hero_{stats.HeroName}_Guest_[R{row}_C{column}]";
        }
        else
        {
            heroObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            heroObj.name = $"Hero_{stats.HeroName}_Guest_[R{row}_C{column}]";
            heroObj.transform.position = spawnPos;
            heroObj.transform.rotation = spawnRot;
            if (parentRoot != null) heroObj.transform.SetParent(parentRoot);
        }

        spawnedGameObjects.Add(heroObj);

        var draggables = heroObj.GetComponentsInChildren<DraggableHero>(true);
        foreach (var draggable in draggables)
        {
            if (draggable != null)
            {
                draggable.CancelDrag();
                draggable.CanDrag = false;
                draggable.enabled = false;
            }
        }

        HeroCombatController controller = heroObj.GetComponent<HeroCombatController>();
        if (controller == null)
        {
            controller = heroObj.AddComponent<HeroCombatController>();
        }

        controller.GridRow = row;
        controller.GridColumn = column;
        controller.Team = TeamSide.Ally;
        controller.Initialize(stats, null, teamSp);

        if (heroObj.GetComponent<HeroCombatAnimationView>() == null)
        {
            heroObj.AddComponent<HeroCombatAnimationView>();
        }

        var sockets = heroObj.GetComponent<CharacterSockets>();
        if (sockets == null)
        {
            sockets = heroObj.AddComponent<CharacterSockets>();
            sockets.AutoFindSockets();
        }

        Debug.Log($"   ✨ [Chi Viện] 【{stats.HeroName}】 gia nhập tại [Hàng {row}, Cột {column}] | HP: {stats.BaseHp:F0} | ATK: {stats.BaseAtk:F0} | SPD: {stats.BaseSpeed:F0}");
        OnUnitSpawned?.Invoke(controller, TeamSide.Ally);

        return controller;
    }

    /// <summary>
    /// Sinh đội hình Kẻ địch lên Lưới Phe Địch (Enemy 3x3) đối diện phe ta.
    /// </summary>
    public List<HeroCombatController> SpawnEnemyFormation(
        BattleGrid battleGrid, 
        Transform parentRoot = null)
    {
        if (battleGrid == null) return new List<HeroCombatController>();

        List<HeroCombatController> spawnedEnemies = new List<HeroCombatController>();
        ISkillPointService enemySp = new SkillPointService(startPoints: 3, maxPoints: 5);

        if (ArenaBattleContext.HasActiveArenaMatch && ArenaBattleContext.Opponent != null)
        {
            return SpawnArenaEnemyFormation(battleGrid, enemySp, parentRoot);
        }

        List<EnemySpawnEntry> waveToSpawn;
        if (CampaignBattleContext.HasActiveCampaignStage &&
            CampaignBattleContext.ActiveStageConfig != null &&
            CampaignBattleContext.ActiveStageConfig.enemyWave != null &&
            CampaignBattleContext.ActiveStageConfig.enemyWave.Count > 0)
        {
            waveToSpawn = BuildCampaignStageEnemyWave(CampaignBattleContext.ActiveStageConfig);
        }
        else if (customEnemyWave != null && customEnemyWave.Count > 0)
        {
            waveToSpawn = customEnemyWave;
        }
        else
        {
            waveToSpawn = CreateDefaultEnemyWave();
        }

        foreach (var entry in waveToSpawn)
        {
            Vector3 spawnPos = battlefieldLayout != null
                ? battlefieldLayout.GetSlotWorldPosition(entry.row, entry.column, TeamSide.Enemy)
                : new Vector3(3f - (1 - entry.row) * 2f, 0f, (1 - entry.column) * 2f);

            Quaternion spawnRot = battlefieldLayout != null
                ? battlefieldLayout.GetFacingRotation(TeamSide.Enemy)
                : Quaternion.LookRotation(Vector3.left);

            GameObject enemyObj;
            if (entry.enemyPrefab != null)
            {
                enemyObj = Instantiate(entry.enemyPrefab, spawnPos, spawnRot, parentRoot);
            }
            else
            {
                enemyObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                enemyObj.transform.position = spawnPos;
                enemyObj.transform.rotation = spawnRot;
                if (parentRoot != null) enemyObj.transform.SetParent(parentRoot);

                // Đổi màu đỏ cho Capsule kẻ địch để dễ phân biệt
                var renderer = enemyObj.GetComponent<Renderer>();
                if (renderer != null)
                {
                    renderer.material.color = new Color(0.9f, 0.2f, 0.2f, 1f);
                }
            }

            enemyObj.name = $"Enemy_{entry.enemyName}_[R{entry.row}_C{entry.column}]";
            spawnedGameObjects.Add(enemyObj);

            // Vô hiệu hóa tính năng kéo thả DraggableHero trên kẻ địch (nếu prefab có gắn)
            var enemyDraggables = enemyObj.GetComponentsInChildren<DraggableHero>(true);
            foreach (var draggable in enemyDraggables)
            {
                if (draggable != null)
                {
                    draggable.CancelDrag();
                    draggable.CanDrag = false;
                    draggable.enabled = false;
                }
            }

            HeroCombatController enemyCtrl = enemyObj.GetComponent<HeroCombatController>();
            if (enemyCtrl == null) enemyCtrl = enemyObj.AddComponent<HeroCombatController>();

            HeroStats eStats = entry.enemyStats != null ? entry.enemyStats : CreateDefaultEnemyStats(entry.enemyId, entry.enemyName);
            enemyCtrl.GridRow = entry.row;
            enemyCtrl.GridColumn = entry.column;
            enemyCtrl.Team = TeamSide.Enemy;
            enemyCtrl.Initialize(eStats, null, enemySp);

            if (entry.overrideDodgeParry && enemyCtrl.RuntimeStats != null)
            {
                enemyCtrl.RuntimeStats.DodgeRate = Mathf.Clamp(entry.dodgeRate, 0f, 100f);
                enemyCtrl.RuntimeStats.ParryRate = Mathf.Clamp(entry.parryRate, 0f, 100f);
            }
            if (entry.overrideCritRate && enemyCtrl.RuntimeStats != null)
            {
                enemyCtrl.RuntimeStats.CritRate = Mathf.Clamp(entry.critRate, 0f, 100f);
            }

            if (enemyObj.GetComponent<HeroCombatAnimationView>() == null)
            {
                enemyObj.AddComponent<HeroCombatAnimationView>();
            }

            var eSockets = enemyObj.GetComponent<CharacterSockets>();
            if (eSockets == null)
            {
                eSockets = enemyObj.AddComponent<CharacterSockets>();
                eSockets.AutoFindSockets();
            }

            battleGrid.PlaceHero(enemyCtrl, entry.row, entry.column, TeamSide.Enemy);
            spawnedEnemies.Add(enemyCtrl);

            Debug.Log($"   🔴 [Kẻ Địch] 【{entry.enemyName}】 xuất hiện tại [Hàng {entry.row}, Cột {entry.column}] | HP: {eStats.BaseHp:F0}");
            OnUnitSpawned?.Invoke(enemyCtrl, TeamSide.Enemy);
        }

        OnEnemyFormationSpawned?.Invoke(spawnedEnemies);
        return spawnedEnemies;
    }

    private List<HeroCombatController> SpawnArenaEnemyFormation(
        BattleGrid battleGrid,
        ISkillPointService enemySp,
        Transform parentRoot)
    {
        var spawnedEnemies = new List<HeroCombatController>();
        var opponent = ArenaBattleContext.Opponent;
        var oppSlots = opponent != null && opponent.ArenaTeam != null && opponent.ArenaTeam.Count > 0
            ? opponent.ArenaTeam
            : new List<FormationSlotData> { new FormationSlotData("hero_hitomi", 4) };

        Debug.Log($"⚔️ [CombatFormationSpawner] Đang sinh đội hình Đấu trường của '{opponent?.InGameName}' (Hạng {opponent?.Rank}, {oppSlots.Count} tướng)...");

        for (int i = 0; i < oppSlots.Count; i++)
        {
            var slot = oppSlots[i];
            if (slot == null || string.IsNullOrWhiteSpace(slot.HeroId)) continue;

            HeroPrefabMapping mapping = FindMapping(slot.HeroId);
            HeroStats eStats = GetHeroStats(slot.HeroId)
                            ?? mapping?.heroStats
                            ?? ResolveHeroStats(slot.HeroId)
                            ?? CreateDefaultEnemyStats(slot.HeroId, slot.HeroId);

            UserHeroData oppHeroData = opponent?.Heroes != null ? opponent.Heroes.GetHero(slot.HeroId) : null;
            PlayerEquipmentsDocument oppEquips = opponent?.Equipments;

            Vector3 spawnPos = battlefieldLayout != null
                ? battlefieldLayout.GetSlotWorldPosition(slot.Row, slot.Column, TeamSide.Enemy)
                : new Vector3(3f - (1 - slot.Row) * 2f, 0f, (1 - slot.Column) * 2f);

            Quaternion spawnRot = battlefieldLayout != null
                ? battlefieldLayout.GetFacingRotation(TeamSide.Enemy)
                : Quaternion.LookRotation(Vector3.left);

            GameObject enemyObj;
            if (mapping != null && mapping.characterPrefab != null)
            {
                enemyObj = Instantiate(mapping.characterPrefab, spawnPos, spawnRot, parentRoot);
            }
            else
            {
                enemyObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                enemyObj.transform.position = spawnPos;
                enemyObj.transform.rotation = spawnRot;
                if (parentRoot != null) enemyObj.transform.SetParent(parentRoot);
                var r = enemyObj.GetComponent<Renderer>();
                if (r != null) r.material.color = new Color(0.9f, 0.2f, 0.2f, 1f);
            }

            enemyObj.name = $"ArenaEnemy_{eStats.HeroName}_[R{slot.Row}_C{slot.Column}]";
            spawnedGameObjects.Add(enemyObj);

            var enemyDraggables = enemyObj.GetComponentsInChildren<DraggableHero>(true);
            foreach (var draggable in enemyDraggables)
            {
                if (draggable != null)
                {
                    draggable.CancelDrag();
                    draggable.CanDrag = false;
                    draggable.enabled = false;
                }
            }

            HeroCombatController enemyCtrl = enemyObj.GetComponent<HeroCombatController>()
                                          ?? enemyObj.AddComponent<HeroCombatController>();
            enemyCtrl.GridRow = slot.Row;
            enemyCtrl.GridColumn = slot.Column;
            enemyCtrl.Team = TeamSide.Enemy;
            enemyCtrl.Initialize(eStats, oppHeroData, enemySp, oppEquips);

            if (enemyObj.GetComponent<HeroCombatAnimationView>() == null)
            {
                enemyObj.AddComponent<HeroCombatAnimationView>();
            }

            var eSockets = enemyObj.GetComponent<CharacterSockets>();
            if (eSockets == null)
            {
                eSockets = enemyObj.AddComponent<CharacterSockets>();
                eSockets.AutoFindSockets();
            }

            battleGrid.PlaceHero(enemyCtrl, slot.Row, slot.Column, TeamSide.Enemy);
            spawnedEnemies.Add(enemyCtrl);

            Debug.Log($"   🔴 [Đối Thủ Đấu Trường] 【{eStats.HeroName}】 Lv.{(oppHeroData != null ? oppHeroData.Level : 1)} tại [Hàng {slot.Row}, Cột {slot.Column}]");
            OnUnitSpawned?.Invoke(enemyCtrl, TeamSide.Enemy);
        }

        OnEnemyFormationSpawned?.Invoke(spawnedEnemies);
        return spawnedEnemies;
    }

    /// <summary>
    /// Dọn dẹp toàn bộ nhân vật 3D đã sinh trong trận đấu.
    /// </summary>
    public void CleanupSpawnedUnits()
    {
        foreach (var obj in spawnedGameObjects)
        {
            if (obj != null)
            {
                if (Application.isPlaying) Destroy(obj);
                else DestroyImmediate(obj);
            }
        }
        spawnedGameObjects.Clear();
    }

    // ── TRA CỨU CONFIG & HELPER ──────────────────────────────────────────────

    /// <summary>
    /// Tra cứu HeroStats từ heroId thông qua SystemConfigManager (Firebase), heroMappings hoặc fallbackHeroes.
    /// </summary>
    public HeroStats GetHeroStats(string heroId)
    {
        // 1. Ưu tiên tra cứu từ SystemConfigManager (chỉ số cập nhật từ Firebase)
        if (SystemConfigManager.Instance != null)
        {
            var systemStat = SystemConfigManager.Instance.GetHeroStats(heroId);
            if (systemStat != null) return systemStat;
        }

        HeroPrefabMapping mapping = FindMapping(heroId);
        return mapping?.heroStats != null ? mapping.heroStats : ResolveHeroStats(heroId);
    }

    private HeroPrefabMapping FindMapping(string heroId)
    {
        if (heroMappings == null || heroMappings.Count == 0) return null;
        return heroMappings.Find(m => m != null && m.IsMatch(heroId));
    }

    private HeroStats ResolveHeroStats(string heroId)
    {
        if (fallbackHeroes == null) return null;

        string cleanId = heroId.Trim().ToLower();
        foreach (var h in fallbackHeroes)
        {
            if (h == null) continue;
            if (h.HeroId.Equals(cleanId, StringComparison.OrdinalIgnoreCase) ||
                h.HeroName.Equals(cleanId, StringComparison.OrdinalIgnoreCase) ||
                h.name.Equals(cleanId, StringComparison.OrdinalIgnoreCase))
            {
                return h;
            }

            // Bỏ tiền tố "hero_"
            string stripped = h.HeroId.StartsWith("hero_") ? h.HeroId.Substring(5) : h.HeroId;
            string queryStripped = cleanId.StartsWith("hero_") ? cleanId.Substring(5) : cleanId;
            if (stripped.Equals(queryStripped, StringComparison.OrdinalIgnoreCase))
            {
                return h;
            }
        }

        return null;
    }

    private List<EnemySpawnEntry> BuildCampaignStageEnemyWave(CampaignStageConfig stageConfig)
    {
        var list = new List<EnemySpawnEntry>();
        if (stageConfig == null || stageConfig.enemyWave == null) return list;

        for (int i = 0; i < stageConfig.enemyWave.Count; i++)
        {
            var slot = stageConfig.enemyWave[i];
            if (slot == null) continue;

            string enemyId = string.IsNullOrWhiteSpace(slot.enemyId) ? $"enemy_{i + 1}" : slot.enemyId.Trim();
            string enemyName = string.IsNullOrWhiteSpace(slot.enemyName) ? enemyId : slot.enemyName.Trim();

            HeroPrefabMapping mapping = FindMapping(enemyId);
            GameObject resolvedPrefab = slot.customPrefab != null
                ? slot.customPrefab
                : (mapping != null ? mapping.characterPrefab : null);

            HeroStats templateStats = slot.enemyStatsTemplate != null
                ? slot.enemyStatsTemplate
                : GetHeroStats(enemyId);

            HeroStats runtimeEnemyStats = HeroStats.Create(
                id: enemyId,
                name: enemyName,
                hp: Mathf.Max(100f, slot.hp),
                atk: Mathf.Max(10f, slot.atk),
                def: Mathf.Max(0f, slot.def),
                speed: Mathf.Max(10f, slot.speed),
                skillConfig: templateStats != null ? templateStats.HeroSkillConfig : null,
                avatarImage: templateStats != null ? templateStats.AvatarImage : null,
                fullBodyImage: templateStats != null ? templateStats.FullBodyImage : null,
                rarity: templateStats != null ? templateStats.Rarity : HeroRarity.R,
                role: templateStats != null ? templateStats.Role : HeroRole.Warrior);

            list.Add(new EnemySpawnEntry
            {
                enemyId = enemyId,
                enemyName = enemyName,
                row = Mathf.Clamp(slot.row, 0, 2),
                column = Mathf.Clamp(slot.column, 0, 2),
                enemyStats = runtimeEnemyStats,
                enemyPrefab = resolvedPrefab,
                overrideDodgeParry = slot.overrideDodgeParry,
                dodgeRate = slot.dodgeRate,
                parryRate = slot.parryRate,
                overrideCritRate = slot.overrideCritRate,
                critRate = slot.critRate
            });
        }

        return list;
    }

    private List<EnemySpawnEntry> CreateDefaultEnemyWave()
    {
        return new List<EnemySpawnEntry>
        {
            new EnemySpawnEntry
            {
                enemyId = "enemy_tank",
                enemyName = "Goblin Tiên Phong (Tank)",
                row = 0, column = 0,
                enemyStats = HeroStats.Create("e_tank", "Goblin Tank", hp: 1800f, atk: 90f, def: 50f, speed: 85f)
            },
            new EnemySpawnEntry
            {
                enemyId = "enemy_rogue",
                enemyName = "Goblin Thích Khách (DPS)",
                row = 0, column = 1,
                enemyStats = HeroStats.Create("e_rogue", "Goblin Rogue", hp: 1200f, atk: 150f, def: 25f, speed: 115f)
            },
            new EnemySpawnEntry
            {
                enemyId = "enemy_mage",
                enemyName = "Phù Thủy Hắc Ám (Mage)",
                row = 1, column = 1,
                enemyStats = HeroStats.Create("e_mage", "Dark Shaman", hp: 1000f, atk: 170f, def: 20f, speed: 105f)
            },
            new EnemySpawnEntry
            {
                enemyId = "enemy_boss",
                enemyName = "Thủ Lĩnh Orc (Boss)",
                row = 2, column = 2,
                enemyStats = HeroStats.Create("e_boss", "Orc Warlord", hp: 2600f, atk: 220f, def: 60f, speed: 95f)
            }
        };
    }

    private HeroStats CreateDefaultEnemyStats(string id, string name)
    {
        return HeroStats.Create(id, name, hp: 1400f, atk: 120f, def: 35f, speed: 95f);
    }

#if UNITY_EDITOR
    /// <summary>
    /// Tiện ích tự động quét toàn bộ HeroStats và Character Prefabs trong dự án để cấu hình sẵn Mappings.
    /// </summary>
    [ContextMenu("⚡ Tự Động Quét & Nạp Mappings (Asset Database)")]
    public void AutoPopulateMappings()
    {
        // 1. Quét tất cả HeroStats trong Assets/DataObject/Hero
        string[] heroGuids = UnityEditor.AssetDatabase.FindAssets("t:HeroStats", new[] { "Assets/DataObject/Hero" });
        List<HeroStats> loadedStats = new List<HeroStats>();
        foreach (var guid in heroGuids)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            HeroStats stat = UnityEditor.AssetDatabase.LoadAssetAtPath<HeroStats>(path);
            if (stat != null && !loadedStats.Contains(stat)) loadedStats.Add(stat);
        }

        fallbackHeroes = new List<HeroStats>(loadedStats);

        // 2. Quét tất cả Prefabs trong Assets/Prefabs/Characters
        string[] prefabGuids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Characters" });
        Dictionary<string, GameObject> prefabMap = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        foreach (var guid in prefabGuids)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
            {
                prefabMap[prefab.name] = prefab;
            }
        }

        // 3. Khởi tạo heroMappings
        heroMappings = new List<HeroPrefabMapping>();
        foreach (var stat in loadedStats)
        {
            HeroPrefabMapping mapping = new HeroPrefabMapping
            {
                heroId = stat.HeroId,
                displayName = stat.HeroName,
                heroStats = stat
            };

            // Tìm prefab khớp tên
            string simpleName = stat.HeroName.Trim();
            if (prefabMap.TryGetValue(simpleName, out GameObject matchedPrefab))
            {
                mapping.characterPrefab = matchedPrefab;
            }
            else if (prefabMap.TryGetValue(stat.name, out GameObject matchedByName))
            {
                mapping.characterPrefab = matchedByName;
            }

            heroMappings.Add(mapping);
        }

        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"⚡ [CombatFormationSpawner] Đã tự động nạp thành công {heroMappings.Count} mappings và {fallbackHeroes.Count} fallback hero stats!");
    }
#endif
}

