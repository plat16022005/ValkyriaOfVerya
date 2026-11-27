using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối danh sách các thẻ Tướng (<see cref="GridHeroCard"/>) trong giao diện Xếp Đội Hình (SetupGrid) theo chuẩn MVC 5 lớp:
/// - Lọc danh sách Tướng người chơi sở hữu thông qua <see cref="PlayerDataManager"/> và <see cref="FormationGridController"/>.
/// - Ra lệnh cho <see cref="HeroFormationCardListView"/> sinh và cập nhật các thẻ UI.
/// </summary>
public class HeroFormationCardListController : MonoBehaviour
{
    [Header("── Tham Chiếu View & UI (Bảo toàn Scene Serialization) ──")]
    [SerializeField] private HeroFormationCardListView view;
    [SerializeField] private RectTransform contentContainer;
    [SerializeField] private GameObject heroCardPrefab;

    [Header("── Tham Chiếu Grid Controller ─────────────────")]
    [SerializeField] private FormationGridController gridController;

    private bool hasStarted = false;

    private void Awake()
    {
        EnsureViewAndReferences();
    }

    private void Start()
    {
        hasStarted = true;
        InitializeCards();
    }

    private void OnEnable()
    {
        EnsureViewAndReferences();

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnAllDataLoaded -= HandleUserDataChanged;
            PlayerDataManager.Instance.OnAllDataLoaded += HandleUserDataChanged;
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated += HandleHeroesUpdated;
        }

        if (hasStarted && PlayerDataManager.Instance != null && PlayerDataManager.Instance.IsDataLoaded)
        {
            InitializeCards();
        }
    }

    private void OnDisable()
    {
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnAllDataLoaded -= HandleUserDataChanged;
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
        }
    }

    private void EnsureViewAndReferences()
    {
        if (contentContainer == null)
        {
            contentContainer = transform as RectTransform;
        }

        if (gridController == null)
        {
            gridController = FormationGridController.Instance ?? FindAnyObjectByType<FormationGridController>();
        }

        if (view == null)
        {
            view = GetComponent<HeroFormationCardListView>() ?? gameObject.AddComponent<HeroFormationCardListView>();
        }

        view.SyncReferencesFromController(contentContainer, heroCardPrefab);
    }

    private void HandleUserDataChanged() => InitializeCards();
    private void HandleHeroesUpdated(PlayerHeroesDocument _) => InitializeCards();

    public void InitializeCards()
    {
        EnsureViewAndReferences();
        if (gridController == null || view == null) return;

        var allMappings = gridController.HeroMappings;
        if (allMappings == null || allMappings.Count == 0)
        {
            Debug.LogWarning("[HeroFormationCardListController] Không tìm thấy danh sách HeroMappings trong FormationGridController!");
            return;
        }

        List<HeroPrefabMapping> mappings = new List<HeroPrefabMapping>();
        bool filterByOwnedHeroes = Application.isPlaying
            && PlayerDataManager.Instance != null
            && PlayerDataManager.Instance.IsDataLoaded
            && PlayerDataManager.Instance.Heroes != null
            && PlayerDataManager.Instance.Heroes.Heroes != null
            && PlayerDataManager.Instance.Heroes.Heroes.Count > 0;

        foreach (var m in allMappings)
        {
            if (m == null) continue;
            string checkId = m.heroStats != null && !string.IsNullOrEmpty(m.heroStats.HeroId)
                ? m.heroStats.HeroId
                : m.heroId;

            if (!filterByOwnedHeroes || PlayerDataManager.Instance.GetHero(checkId) != null)
            {
                mappings.Add(m);
            }
        }

        view.RenderCards(mappings);
        Debug.Log($"✅ [HeroFormationCardListController] Đã khởi tạo thành công {mappings.Count} thẻ Tướng sở hữu lên giao diện!");
    }
}
