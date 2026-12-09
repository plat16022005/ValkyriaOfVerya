using System;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối toàn bộ màn hình Bảng Xếp Hạng (<c>PanelLeaderboard</c>) trên <c>LobbyScene</c> theo chuẩn MVC 5 lớp.
/// </summary>
public class LeaderboardPanelController : MonoBehaviour
{
    [SerializeField] private LeaderboardPanelView view;

    public event Action OnCloseRequested;
    public event Action<string, string> OnInspectPlayerRequested;

    private LeaderboardCategory activeCategory = LeaderboardCategory.CombatPower;
    private bool isSubscribedToService;

    public void SetView(LeaderboardPanelView targetView)
    {
        if (targetView != null) view = targetView;
    }

    private void Awake()
    {
        EnsureView();
        BindViewEvents();
    }

    private void OnEnable()
    {
        EnsureView();
        BindViewEvents();
        SubscribeServiceEvents();
    }

    private void OnDisable()
    {
        UnsubscribeServiceEvents();
    }

    private void OnDestroy()
    {
        UnsubscribeServiceEvents();
        UnbindViewEvents();
    }

    private void EnsureView()
    {
        if (view == null)
        {
            view = GetComponent<LeaderboardPanelView>() ?? gameObject.AddComponent<LeaderboardPanelView>();
        }
        view.AutoFindReferences();
        view.BindUIEvents();
    }

    private void BindViewEvents()
    {
        if (view == null) return;
        UnbindViewEvents();

        view.OnCloseClicked += HandleCloseClicked;
        view.OnRefreshClicked += HandleRefreshClicked;
        view.OnCategorySelected += HandleCategorySelected;
        view.OnInspectEntryClicked += HandleInspectEntryClicked;
    }

    private void UnbindViewEvents()
    {
        if (view == null) return;
        view.OnCloseClicked -= HandleCloseClicked;
        view.OnRefreshClicked -= HandleRefreshClicked;
        view.OnCategorySelected -= HandleCategorySelected;
        view.OnInspectEntryClicked -= HandleInspectEntryClicked;
    }

    private void SubscribeServiceEvents()
    {
        if (isSubscribedToService) return;
        isSubscribedToService = true;

        LeaderboardService.Instance.OnLeaderboardUpdated += HandleLeaderboardUpdated;
        LeaderboardService.Instance.OnBusyStateChanged += HandleBusyStateChanged;
        LeaderboardService.Instance.OnStatusMessage += HandleStatusMessage;
    }

    private void UnsubscribeServiceEvents()
    {
        if (!isSubscribedToService) return;
        isSubscribedToService = false;

        LeaderboardService.Instance.OnLeaderboardUpdated -= HandleLeaderboardUpdated;
        LeaderboardService.Instance.OnBusyStateChanged -= HandleBusyStateChanged;
        LeaderboardService.Instance.OnStatusMessage -= HandleStatusMessage;
    }

    public void OpenLeaderboard(LeaderboardCategory initialCategory = LeaderboardCategory.CombatPower)
    {
        EnsureView();
        BindViewEvents();
        SubscribeServiceEvents();

        activeCategory = initialCategory;
        view.Show();
        SelectCategory(initialCategory, forceRefresh: false);
    }

    public void CloseLeaderboard()
    {
        if (view != null)
        {
            view.Hide();
        }
    }

    private void SelectCategory(LeaderboardCategory category, bool forceRefresh)
    {
        activeCategory = category;
        view.RenderCategoryTabs(activeCategory);

        LeaderboardPageData immediate = LeaderboardService.Instance.GetCachedOrFallback(activeCategory);
        view.RenderLeaderboard(immediate, ResolvePortraitSprite);
        view.SetStatusBadge(true, immediate != null && immediate.IsFromServer ? $"Top {immediate.Entries.Count}" : "Đang tải...");

        LeaderboardService.Instance.FetchLeaderboard(activeCategory, forceRefresh: forceRefresh);
    }

    private void HandleCloseClicked()
    {
        CloseLeaderboard();
        OnCloseRequested?.Invoke();
    }

    private void HandleRefreshClicked()
    {
        SelectCategory(activeCategory, forceRefresh: true);
    }

    private void HandleCategorySelected(LeaderboardCategory category)
    {
        if (category == activeCategory) return;
        SelectCategory(category, forceRefresh: false);
    }

    private void HandleInspectEntryClicked(LeaderboardEntryData entry)
    {
        if (entry == null || string.IsNullOrWhiteSpace(entry.UserId)) return;
        OnInspectPlayerRequested?.Invoke(entry.UserId, entry.PlayerName);
    }

    private void HandleLeaderboardUpdated(LeaderboardCategory category, LeaderboardPageData page)
    {
        if (view == null || !gameObject.activeInHierarchy) return;
        if (category != activeCategory) return;

        view.RenderLeaderboard(page, ResolvePortraitSprite);
        if (page != null && page.IsFromServer)
        {
            view.SetStatusBadge(true, $"Tổng {page.TotalPlayers} người chơi");
        }
        else
        {
            view.SetStatusBadge(true, "Chế độ cục bộ");
        }
    }

    private void HandleBusyStateChanged(bool isBusy)
    {
        if (view == null || !gameObject.activeInHierarchy) return;
        view.SetRefreshingState(isBusy);
        if (isBusy)
        {
            view.SetStatusBadge(true, "Đang đồng bộ...");
        }
    }

    private void HandleStatusMessage(string message)
    {
        if (view == null || !gameObject.activeInHierarchy) return;
        if (!string.IsNullOrWhiteSpace(message))
        {
            view.SetStatusBadge(true, "Dữ liệu cục bộ");
        }
    }

    private Sprite ResolvePortraitSprite(LeaderboardEntryData entry)
    {
        if (entry == null) return null;
        string heroId = entry.ResolveAvatarHeroId(activeCategory);

        if (SystemConfigManager.HasInstance)
        {
            HeroStats stats = SystemConfigManager.Instance.GetHeroStats(heroId);
            if (stats != null)
            {
                if (stats.AvatarImage != null) return stats.AvatarImage;
                if (stats.Avatar != null) return stats.Avatar;
            }
        }

        if (PlayerDataManager.Instance != null)
        {
            HeroStats local = PlayerDataManager.Instance.ResolveHeroStats(heroId);
            if (local != null)
            {
                if (local.AvatarImage != null) return local.AvatarImage;
                if (local.Avatar != null) return local.Avatar;
            }
        }

        return null;
    }
}
