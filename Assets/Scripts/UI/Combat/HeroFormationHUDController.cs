using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Controller / HUD] Tự động nạp toàn bộ Tướng trong đội hình người chơi khi game bắt đầu (OnEnable) 
/// và vẽ ra giao diện HUD UI bằng Prefab HeroDetail.
/// <para>
/// 1. Tự động tìm Container (Content của Scroll View) và nạp Prefab HeroDetail.
/// 2. Đọc đội hình lưu trữ từ <see cref="FormationStorageService"/> hoặc các Tướng đang xuất trận từ <see cref="CombatBattleController"/>.
/// 3. Khởi tạo từng thẻ <see cref="HeroDetailUI"/> hiển thị Avatar, Tên, Kỹ năng và thanh Máu/Nộ.
/// 4. Tự động đồng bộ máu và nộ khí thời gian thực khi trận chiến diễn ra.
/// </para>
/// </summary>
public class HeroFormationHUDController : MonoBehaviour
{
    [Header("── Tham Chiếu UI (UI References) ────────────────")]
    [Tooltip("Container chứa các thẻ HeroDetail (Mặc định tự tìm 'Content' trong cây thư mục con)")]
    [SerializeField] private RectTransform contentContainer;

    [Tooltip("Prefab HeroDetail dùng để vẽ từng Tướng lên HUD")]
    [SerializeField] private GameObject heroDetailPrefab;

    [Tooltip("Dọn dẹp các GameObject con cũ/mẫu trong container khi nạp")]
    [SerializeField] private bool clearExistingChildrenOnLoad = true;

    [Header("── Cấu Hình Nạp Tướng (Load Settings) ───────────")]
    [Tooltip("Tự động nạp và vẽ đội hình khi GameObject được bật (OnEnable)")]
    [SerializeField] private bool loadOnEnable = true;

    [Tooltip("Danh sách ScriptableObject HeroStats có sẵn trong dự án để tra cứu theo heroId")]
    [SerializeField] private List<HeroStats> availableHeroes = new List<HeroStats>();

    [Header("── Đồng Bộ Chiến Đấu Thời Gian Thực ─────────────")]
    [Tooltip("Tự động kết nối với CombatBattleController để liên kết thanh HP/Rage thời gian thực")]
    [SerializeField] private bool bindLiveCombatUnits = true;

    // Events
    public event Action<HeroDetailUI, HeroStats, HeroCombatController> OnHeroAvatarClicked;
    public event Action<HeroDetailUI, HeroStats, HeroCombatController> OnHeroSkillClicked;

    // Danh sách các thẻ UI đang được hiển thị
    private readonly List<HeroDetailUI> activeHeroDetails = new List<HeroDetailUI>();

    private void Awake()
    {
        EnsureReferences();
    }

    private void OnEnable()
    {
        EnsureReferences();

        // 1. Đăng ký sự kiện từ CombatBattleController và CombatFormationSpawner nếu có
        SubscribeToCombatEvents();

        // 2. Tự động nạp và vẽ đội hình khi enable
        if (loadOnEnable)
        {
            LoadAndRenderFormationHUD();
        }
    }

    private void OnDisable()
    {
        UnsubscribeFromCombatEvents();
    }

    private float lastBindCheckTime = 0f;

    private void Start()
    {
        CheckAndBindLiveCombatUnits();
    }

    private void Update()
    {
        if (bindLiveCombatUnits && Time.time - lastBindCheckTime > 0.5f)
        {
            lastBindCheckTime = Time.time;
            CheckAndBindLiveCombatUnits();
        }
    }

    private void CheckAndBindLiveCombatUnits()
    {
        if (!bindLiveCombatUnits) return;

        if (CombatBattleController.Instance != null && 
            CombatBattleController.Instance.Allies != null && 
            CombatBattleController.Instance.Allies.Count > 0)
        {
            var liveAllies = CombatBattleController.Instance.Allies;
            bool needsBinding = activeHeroDetails.Count != liveAllies.Count || activeHeroDetails.Exists(c => c == null || c.CombatController == null);
            if (needsBinding)
            {
                BindLiveCombatUnits(liveAllies);
            }
        }
    }

    /// <summary>
    /// Đảm bảo các tham chiếu UI cơ bản không bị rỗng.
    /// </summary>
    private void EnsureReferences()
    {
        // 1. Tự động tìm Content Container
        if (contentContainer == null)
        {
            Transform foundContent = transform.Find("Panel/Image/Scroll View/Viewport/Content");
            if (foundContent == null)
            {
                // Thử tìm bất kỳ GameObject nào tên là Content trong con
                var allChildren = GetComponentsInChildren<RectTransform>(true);
                foreach (var child in allChildren)
                {
                    if (child.name.Equals("Content", StringComparison.OrdinalIgnoreCase))
                    {
                        foundContent = child;
                        break;
                    }
                }
            }

            if (foundContent != null)
            {
                contentContainer = foundContent as RectTransform;
            }
            else if (GetComponent<RectTransform>() != null)
            {
                // Nếu bản thân script được gắn thẳng vào Content
                contentContainer = GetComponent<RectTransform>();
            }
        }

        // 2. Tìm danh sách HeroStats từ scene nếu availableHeroes rỗng
        if (availableHeroes == null || availableHeroes.Count == 0)
        {
            var spawner = FindFirstObjectByType<CombatFormationSpawner>();
            if (spawner != null)
            {
                // Lấy thông qua FindObjectsByType hoặc Resources nếu cần
            }
        }
    }

    private void SubscribeToCombatEvents()
    {
        if (!bindLiveCombatUnits) return;

        if (CombatBattleController.Instance != null)
        {
            CombatBattleController.Instance.OnBattlefieldPrepared += HandleBattlefieldPrepared;
        }

        var spawner = FindFirstObjectByType<CombatFormationSpawner>();
        if (spawner != null)
        {
            spawner.OnAllyFormationSpawned += HandleAllyFormationSpawned;
        }
    }

    private void UnsubscribeFromCombatEvents()
    {
        if (CombatBattleController.Instance != null)
        {
            CombatBattleController.Instance.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
        }

        var spawner = FindFirstObjectByType<CombatFormationSpawner>();
        if (spawner != null)
        {
            spawner.OnAllyFormationSpawned -= HandleAllyFormationSpawned;
        }
    }

    private void HandleBattlefieldPrepared()
    {
        // Khi chiến trường được xếp xong, nạp lại hoặc liên kết live controller cho các thẻ
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.Allies != null)
        {
            BindLiveCombatUnits(CombatBattleController.Instance.Allies);
        }
    }

    private void HandleAllyFormationSpawned(List<HeroCombatController> spawnedAllies)
    {
        if (spawnedAllies != null && spawnedAllies.Count > 0)
        {
            BindLiveCombatUnits(spawnedAllies);
        }
    }

    /// <summary>
    /// Đọc toàn bộ Tướng trong đội hình người chơi và vẽ lên giao diện HUD UI.
    /// </summary>
    [ContextMenu("🔄 Nạp Lại Đội Hình HUD (Reload HUD)")]
    public void LoadAndRenderFormationHUD()
    {
        EnsureReferences();

        if (contentContainer == null)
        {
            Debug.LogError("❌ [HeroFormationHUDController] contentContainer null! Không tìm thấy nơi để vẽ các thẻ HeroDetail.");
            return;
        }

        // Nếu container này đang được dùng cho ActionBar (ActionBarUIController) -> Bỏ qua để không ghi đè
        var actionBar = FindFirstObjectByType<ActionBarUIController>();
        if (actionBar != null && (actionBar.ContentContainer == contentContainer || actionBar.transform == contentContainer))
        {
            Debug.Log("ℹ️ [HeroFormationHUDController] Container đang được dùng cho ActionBarUIController -> Bỏ qua việc vẽ HeroDetail lên ActionBar.");
            return;
        }

        if (heroDetailPrefab == null)
        {
            Debug.LogError("❌ [HeroFormationHUDController] heroDetailPrefab chưa được gán! Vui lòng kéo Prefabs/UI/HeroDetail vào Inspector.");
            return;
        }

        // 1. Dọn dẹp các thẻ cũ hoặc mẫu thử nghiệm trong Content Container
        if (clearExistingChildrenOnLoad)
        {
            ClearExistingCards();
        }

        activeHeroDetails.Clear();

        // 2. Xác định danh sách Tướng của Phe Ta
        // Ưu tiên 1: Tướng đang có sẵn trong trận chiến (CombatBattleController Allies)
        if (CombatBattleController.Instance != null && 
            CombatBattleController.Instance.Allies != null && 
            CombatBattleController.Instance.Allies.Count > 0)
        {
            var liveAllies = CombatBattleController.Instance.Allies;
            Debug.Log($"🎮 [HUD] Đang vẽ {liveAllies.Count} Tướng từ trận chiến trực tiếp lên HUD...");

            foreach (var ally in liveAllies)
            {
                if (ally == null) continue;
                CreateAndBindHeroCard(ally.BaseStats, ally);
            }
            return;
        }

        // Ưu tiên 2: Đọc dữ liệu đội hình đã lưu từ FormationStorageService
        SavedFormationData savedData = FormationStorageService.LoadFormation();
        if (savedData != null && savedData.slots != null && savedData.slots.Count > 0)
        {
            Debug.Log($"🎮 [HUD] Đọc đội hình lưu từ FormationStorageService ({savedData.slots.Count} Tướng)...");

            foreach (var slot in savedData.slots)
            {
                if (string.IsNullOrEmpty(slot.heroId)) continue;
                HeroStats stats = ResolveHeroStats(slot.heroId);
                if (stats != null)
                {
                    CreateAndBindHeroCard(stats, null);
                }
                else
                {
                    Debug.LogWarning($"⚠️ [HUD] Không tìm thấy HeroStats cho ID: {slot.heroId}");
                }
            }

            if (activeHeroDetails.Count > 0) return;
        }

        // Ưu tiên 3: Dự phòng (Fallback) nếu chưa từng lưu đội hình
        Debug.LogWarning("⚠️ [HUD] Chưa có đội hình lưu! Sử dụng danh sách Tướng mẫu dự phòng...");
        List<HeroStats> fallbackList = GetFallbackHeroes();
        foreach (var stats in fallbackList)
        {
            if (stats != null)
            {
                CreateAndBindHeroCard(stats, null);
            }
        }

        Debug.Log($"✅ [HeroFormationHUDController] Đã hoàn tất vẽ {activeHeroDetails.Count} Tướng lên HUD UI!");
    }

    /// <summary>
    /// Tạo mới một thẻ HeroDetail từ Prefab và đưa vào Container.
    /// </summary>
    private void CreateAndBindHeroCard(HeroStats stats, HeroCombatController combatController)
    {
        GameObject cardObj = Instantiate(heroDetailPrefab, contentContainer);
        cardObj.name = $"HeroDetail_{stats?.HeroName ?? combatController?.HeroName ?? "Card"}";
        cardObj.SetActive(true);

        // Đảm bảo card có script HeroDetailUI
        HeroDetailUI detailUI = cardObj.GetComponent<HeroDetailUI>();
        if (detailUI == null)
        {
            detailUI = cardObj.AddComponent<HeroDetailUI>();
        }

        detailUI.Setup(stats, combatController);
        detailUI.OnAvatarClicked += (ui, s, c) => OnHeroAvatarClicked?.Invoke(ui, s, c);
        detailUI.OnSkillClicked += (ui, s, c) => OnHeroSkillClicked?.Invoke(ui, s, c);
        activeHeroDetails.Add(detailUI);
    }

    /// <summary>
    /// Liên kết danh sách HeroCombatController sống trên sân đấu vào các thẻ UI tương ứng.
    /// </summary>
    public void BindLiveCombatUnits(List<HeroCombatController> allies)
    {
        if (allies == null || allies.Count == 0) return;

        // Nếu số lượng thẻ khác số lượng tướng, vẽ lại toàn bộ cho khớp 100%
        if (activeHeroDetails.Count != allies.Count)
        {
            if (clearExistingChildrenOnLoad) ClearExistingCards();
            activeHeroDetails.Clear();

            foreach (var ally in allies)
            {
                if (ally != null) CreateAndBindHeroCard(ally.BaseStats, ally);
            }
            return;
        }

        // Nếu số lượng khớp, bind lần lượt theo ID
        for (int i = 0; i < allies.Count; i++)
        {
            var ally = allies[i];
            if (ally == null) continue;

            // Tìm thẻ khớp HeroId
            HeroDetailUI matchedCard = activeHeroDetails.Find(c => 
                c != null && c.Stats != null && 
                c.Stats.HeroId.Equals(ally.HeroId, StringComparison.OrdinalIgnoreCase));

            if (matchedCard != null)
            {
                matchedCard.Setup(matchedCard.Stats, ally);
            }
            else if (i < activeHeroDetails.Count && activeHeroDetails[i] != null)
            {
                activeHeroDetails[i].Setup(ally.BaseStats, ally);
            }
        }

        Debug.Log($"🔗 [HeroFormationHUDController] Đã đồng bộ {allies.Count} Tướng chiến đấu vào HUD!");
    }

    /// <summary>
    /// Dọn dẹp các thẻ con đang có trong container.
    /// </summary>
    private void ClearExistingCards()
    {
        if (contentContainer == null) return;

        int childCount = contentContainer.childCount;
        for (int i = childCount - 1; i >= 0; i--)
        {
            Transform child = contentContainer.GetChild(i);
            if (child != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
                }
            }
        }
    }

    /// <summary>
    /// Tra cứu ScriptableObject HeroStats từ ID hoặc tên thông qua SystemConfigManager (Firebase) hoặc local list.
    /// </summary>
    public HeroStats ResolveHeroStats(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return null;

        // 1. Ưu tiên tra cứu từ SystemConfigManager (Dữ liệu Firebase đã nạp vào Cache)
        if (SystemConfigManager.Instance != null)
        {
            var systemStat = SystemConfigManager.Instance.GetHeroStats(heroId);
            if (systemStat != null) return systemStat;
        }

        string cleanId = heroId.Trim().ToLower();

        // 2. Tra cứu trong danh sách availableHeroes
        if (availableHeroes != null)
        {
            foreach (var h in availableHeroes)
            {
                if (h == null) continue;
                if (h.HeroId.Equals(cleanId, StringComparison.OrdinalIgnoreCase) ||
                    h.HeroName.Equals(cleanId, StringComparison.OrdinalIgnoreCase) ||
                    h.name.Equals(cleanId, StringComparison.OrdinalIgnoreCase))
                {
                    return h;
                }

                string strippedH = h.HeroId.StartsWith("hero_") ? h.HeroId.Substring(5) : h.HeroId;
                string strippedQ = cleanId.StartsWith("hero_") ? cleanId.Substring(5) : cleanId;
                if (strippedH.Equals(strippedQ, StringComparison.OrdinalIgnoreCase))
                {
                    return h;
                }
            }
        }

        // 2. Tra cứu từ CombatFormationSpawner nếu có trên scene
        var spawner = FindFirstObjectByType<CombatFormationSpawner>();
        if (spawner != null)
        {
            var stats = spawner.GetHeroStats(cleanId);
            if (stats != null) return stats;
        }

        return null;
    }

    /// <summary>
    /// Danh sách Tướng dự phòng nếu chưa có đội hình lưu.
    /// </summary>
    private List<HeroStats> GetFallbackHeroes()
    {
        List<HeroStats> result = new List<HeroStats>();
        if (availableHeroes != null && availableHeroes.Count > 0)
        {
            // Lấy tối đa 5 tướng đầu tiên
            for (int i = 0; i < Mathf.Min(5, availableHeroes.Count); i++)
            {
                if (availableHeroes[i] != null) result.Add(availableHeroes[i]);
            }
            if (result.Count > 0) return result;
        }

        // Thử tìm Hitomi và Ayu từ spawner hoặc availableHeroes
        var hitomi = ResolveHeroStats("hero_hitomi");
        if (hitomi != null) result.Add(hitomi);

        var ayu = ResolveHeroStats("hero_ayu");
        if (ayu != null) result.Add(ayu);

        return result;
    }
}
