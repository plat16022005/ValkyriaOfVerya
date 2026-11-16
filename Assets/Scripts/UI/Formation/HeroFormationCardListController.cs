using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [UI Controller] Quản lý toàn bộ danh sách các thẻ Tướng (GridHeroCard) trong giao diện Xếp Đội Hình.
/// <para>
/// - Tự động đồng bộ các Tướng có sẵn từ <see cref="FormationGridController.HeroMappings"/>.
/// - Tận dụng các thẻ GridHeroCard có sẵn trong Hierarchy hoặc tự động sinh thêm nếu thiếu.
/// - Cập nhật đồng bộ trạng thái triển khai / bỏ chọn của tất cả các thẻ khi có thay đổi.
/// </para>
/// </summary>
public class HeroFormationCardListController : MonoBehaviour
{
    [Header("── Tham Chiếu UI ───────────────────────────────")]
    [Tooltip("Container chứa các thẻ Tướng (mặc định là chính Transform này hoặc Content của Scroll View)")]
    [SerializeField] private RectTransform contentContainer;

    [Tooltip("Prefab GridHeroCard dùng để sinh thêm thẻ nếu số lượng trong scene chưa đủ")]
    [SerializeField] private GameObject heroCardPrefab;

    [Header("── Tham Chiếu Grid Controller ─────────────────")]
    [Tooltip("Bộ điều phối lưới đội hình")]
    [SerializeField] private FormationGridController gridController;

    private readonly List<GridHeroCard> cardList = new List<GridHeroCard>();
    private bool hasStarted = false;

    private void Awake()
    {
        if (contentContainer == null)
        {
            contentContainer = transform as RectTransform;
        }

        if (gridController == null)
        {
            gridController = FormationGridController.Instance ?? FindAnyObjectByType<FormationGridController>();
        }
    }

    private void Start()
    {
        hasStarted = true;
        InitializeCards();
    }

    private void OnEnable()
    {
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnAllDataLoaded += HandleUserDataChanged;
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

    private void HandleUserDataChanged()
    {
        InitializeCards();
    }

    private void HandleHeroesUpdated(PlayerHeroesDocument _)
    {
        InitializeCards();
    }

    /// <summary>
    /// Khởi tạo và liên kết các thẻ UI với danh sách Tướng người chơi đang sở hữu (từ PlayerDataManager / Firebase).
    /// </summary>
    public void InitializeCards()
    {
        if (gridController == null)
        {
            gridController = FormationGridController.Instance ?? FindAnyObjectByType<FormationGridController>();
            if (gridController == null) return;
        }

        var allMappings = gridController.HeroMappings;
        if (allMappings == null || allMappings.Count == 0)
        {
            Debug.LogWarning("[HeroFormationCardListController] Không tìm thấy danh sách HeroMappings trong FormationGridController!");
            return;
        }

        // Lọc theo danh sách Tướng người chơi thực sự sở hữu trong PlayerDataManager (Firebase) khi đang chạy game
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

        if (contentContainer == null) contentContainer = transform as RectTransform;

        // 1. Thu thập các thẻ GridHeroCard hiện có trong contentContainer
        var existingCards = contentContainer.GetComponentsInChildren<GridHeroCard>(true);
        cardList.Clear();
        cardList.AddRange(existingCards);

        // 2. Đồng bộ từng Tướng trong Mappings với một Card UI
        for (int i = 0; i < mappings.Count; i++)
        {
            var mapping = mappings[i];
            if (mapping == null) continue;

            GridHeroCard card = null;

            if (i < cardList.Count)
            {
                card = cardList[i];
            }
            else if (heroCardPrefab != null)
            {
                // Sinh thêm thẻ mới nếu chưa đủ
                GameObject cardObj = Instantiate(heroCardPrefab, contentContainer);
                cardObj.name = $"GridHeroCard_{mapping.displayName}";
                card = cardObj.GetComponent<GridHeroCard>();
                if (card == null) card = cardObj.AddComponent<GridHeroCard>();
                cardList.Add(card);
            }

            if (card != null)
            {
                card.gameObject.SetActive(true);
                card.name = $"GridHeroCard_{mapping.displayName}";
                card.BindHero(mapping.heroStats, mapping.characterPrefab);
            }
        }

        // 3. Ẩn các thẻ thừa nếu có nhiều hơn số lượng mappings
        for (int i = mappings.Count; i < cardList.Count; i++)
        {
            if (cardList[i] != null)
            {
                cardList[i].gameObject.SetActive(false);
            }
        }

        Debug.Log($"✅ [HeroFormationCardListController] Đã khởi tạo thành công {mappings.Count} thẻ Tướng sở hữu lên giao diện!");
    }
}
