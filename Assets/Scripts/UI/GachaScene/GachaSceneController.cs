using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối hiển thị giao diện GachaScene theo chuẩn MVC:
/// Lắng nghe dữ liệu từ Singleton thông qua <see cref="GachaBannerService"/>, cập nhật <see cref="GachaSceneView"/>
/// và xử lý các thao tác chuyển Banner / xem Tướng / đóng Scene.
/// </summary>
[DisallowMultipleComponent]
public class GachaSceneController : MonoBehaviour
{
    [Header("── View Tham Chiếu ──────────────────────────────")]
    [SerializeField] private GachaSceneView gachaView;
    [SerializeField] private string hostLobbySceneName = AdditiveSceneNavigator.DEFAULT_HOST_SCENE;

    private GachaBannerConfig selectedBanner;
    private bool isSubscribed;

    public static bool TutorialStandardBannerOnly { get; set; }

    public event Action OnRollStarted;
    public event Action<GachaRollOutcome> OnRollSucceeded;
    public event Action<string> OnRollFailed;

    public bool IsRolling => GachaBannerService.Instance.IsRolling;

    private void Awake()
    {
        InitReferences();
    }

    private void OnEnable()
    {
        InitReferences();
        SubscribeEvents();
        EnsureBannersAndRefresh();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    private void InitReferences()
    {
        if (gachaView == null)
        {
            gachaView = GetComponent<GachaSceneView>()
                     ?? GetComponentInChildren<GachaSceneView>(true)
                     ?? gameObject.AddComponent<GachaSceneView>();
        }
        gachaView.AutoFindReferences();
    }

    private void SubscribeEvents()
    {
        if (isSubscribed) return;
        isSubscribed = true;

        if (gachaView != null)
        {
            gachaView.OnBannerSelected += HandleBannerSelected;
            gachaView.OnCloseClicked += HandleCloseClicked;
            gachaView.OnSingleRollClicked += HandleSingleRollClicked;
            gachaView.OnMultiRollClicked += HandleMultiRollClicked;
            gachaView.OnRewardPanelConfirmed += HandleRewardPanelConfirmed;
        }

        if (SystemConfigManager.Instance != null)
        {
            SystemConfigManager.Instance.OnGachaBannersLoaded += HandleBannersOrConfigUpdated;
            SystemConfigManager.Instance.OnConfigsLoaded += HandleBannersOrConfigUpdated;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnWalletUpdated += HandleWalletUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated += HandleInventoryUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated += HandleHeroesUpdated;
            PlayerDataManager.Instance.OnAllDataLoaded += HandleAllPlayerDataLoaded;
        }

        InventoryService.Instance.OnInventoryChanged += RefreshCurrenciesOnly;
        GachaBannerService.Instance.OnGachaStateUpdated += HandleGachaStateUpdated;
    }

    private void UnsubscribeEvents()
    {
        if (!isSubscribed) return;
        isSubscribed = false;

        if (gachaView != null)
        {
            gachaView.OnBannerSelected -= HandleBannerSelected;
            gachaView.OnCloseClicked -= HandleCloseClicked;
            gachaView.OnSingleRollClicked -= HandleSingleRollClicked;
            gachaView.OnMultiRollClicked -= HandleMultiRollClicked;
            gachaView.OnRewardPanelConfirmed -= HandleRewardPanelConfirmed;
        }

        if (SystemConfigManager.Instance != null)
        {
            SystemConfigManager.Instance.OnGachaBannersLoaded -= HandleBannersOrConfigUpdated;
            SystemConfigManager.Instance.OnConfigsLoaded -= HandleBannersOrConfigUpdated;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnWalletUpdated -= HandleWalletUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated -= HandleInventoryUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnAllDataLoaded -= HandleAllPlayerDataLoaded;
        }

        InventoryService.Instance.OnInventoryChanged -= RefreshCurrenciesOnly;
        GachaBannerService.Instance.OnGachaStateUpdated -= HandleGachaStateUpdated;
    }

    private void EnsureBannersAndRefresh()
    {
        RefreshAll();

        // Failsafe khi mở trực tiếp GachaScene trong Editor hoặc preload trước khi Banner kịp tải xong
        if (SystemConfigManager.Instance != null && !SystemConfigManager.Instance.IsGachaBannersLoaded)
        {
            GachaBannerService.Instance.EnsureActiveBannersLoaded(
                forceRefresh: false,
                onComplete: RefreshAll,
                onFailure: err => Debug.LogWarning($"[GachaSceneController] Không thể nạp Banner Gacha: {err}")
            );
        }
    }

    public void RefreshAll()
    {
        if (gachaView == null) return;

        RefreshCurrenciesOnly();
        RefreshBannersAndPool();
        EnsureGachaStateLoadedIfSignedIn();
    }

    private void EnsureGachaStateLoadedIfSignedIn()
    {
        var initService = FirebaseInitService.Instance;
        if (initService != null && !initService.IsInitialized)
        {
            initService.CheckAndFixDependencies(
                onSuccess: () =>
                {
                    if (this != null && isActiveAndEnabled)
                    {
                        EnsureGachaStateLoadedIfSignedIn();
                    }
                },
                onFailure: _ => { }
            );
            return;
        }

        bool isSignedIn = FirebaseAuthService.Instance != null && FirebaseAuthService.Instance.CurrentUser != null;
        if (!isSignedIn) return;

        GachaBannerService.Instance.EnsureGachaStateLoaded(
            forceRefresh: false,
            onComplete: _ =>
            {
                if (this != null && isActiveAndEnabled)
                {
                    RefreshRollButtons();
                }
            },
            onFailure: err => Debug.LogWarning($"[GachaSceneController] Không thể nạp trạng thái Pity Gacha: {err}")
        );
    }

    private void RefreshCurrenciesOnly()
    {
        if (gachaView == null) return;

        var currencies = GachaBannerService.Instance.GetPlayerGachaCurrencies();
        gachaView.UpdateCurrencies(currencies.premiumTickets, currencies.standardTickets, currencies.gems);
        RefreshRollButtons();
    }

    private void RefreshBannersAndPool()
    {
        if (gachaView == null) return;

        IReadOnlyList<GachaBannerConfig> activeBanners = GachaBannerService.Instance.GetActiveBanners();
        if (TutorialStandardBannerOnly && activeBanners != null && activeBanners.Count > 0)
        {
            var standardOnly = new List<GachaBannerConfig>();
            for (int i = 0; i < activeBanners.Count; i++)
            {
                var b = activeBanners[i];
                if (b == null) continue;
                bool isStandardType = !string.IsNullOrEmpty(b.BannerType) &&
                    b.BannerType.IndexOf("standard", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isStandardTicket = b.Cost != null &&
                    string.Equals(b.Cost.TicketItemId, GachaBannerService.ITEM_ID_STANDARD_TICKET, StringComparison.OrdinalIgnoreCase);
                if (isStandardType || isStandardTicket)
                {
                    standardOnly.Add(b);
                }
            }
            if (standardOnly.Count > 0)
            {
                activeBanners = standardOnly;
            }
        }

        if (activeBanners == null || activeBanners.Count == 0)
        {
            selectedBanner = null;
            gachaView.BindBannerTabs(Array.Empty<GachaBannerConfig>(), null);
            gachaView.DisplayMainBanner(null);
            gachaView.DisplaySpotlightHero(null);
            gachaView.BindObtainableHeroes(Array.Empty<HeroDisplayData>());
            gachaView.ClearRollButtons();
            return;
        }

        selectedBanner = ResolveSelectedBanner(activeBanners, selectedBanner);

        gachaView.BindBannerTabs(activeBanners, selectedBanner);
        gachaView.DisplayMainBanner(selectedBanner);
        RenderSelectedBannerDetails();
    }

    private void RenderSelectedBannerDetails()
    {
        if (selectedBanner == null || gachaView == null) return;

        // OwnedHero chỉ hiển thị tướng tiêu điểm chính của Banner đang chọn
        HeroDisplayData spotlightHero = GachaBannerService.Instance.GetSpotlightHero(selectedBanner);

        // Khung ObtainableHeroes chỉ hiển thị danh sách tướng Pool bậc SR lưu trong Singleton (không tương tác)
        List<HeroDisplayData> srPoolHeroes = GachaBannerService.Instance.GetObtainableHeroesByRarity(selectedBanner, "SR");

        gachaView.DisplaySpotlightHero(spotlightHero);
        gachaView.BindObtainableHeroes(srPoolHeroes);
        RefreshRollButtons();
    }

    private void RefreshRollButtons()
    {
        if (gachaView == null) return;

        if (selectedBanner == null)
        {
            gachaView.ClearRollButtons();
            return;
        }

        GachaRollCostDisplay singleCost = GachaBannerService.Instance.GetRollCostDisplay(selectedBanner, false);
        GachaRollCostDisplay multiCost = GachaBannerService.Instance.GetRollCostDisplay(selectedBanner, true);
        gachaView.UpdateRollButtons(singleCost, multiCost);
    }

    private static GachaBannerConfig ResolveSelectedBanner(
        IReadOnlyList<GachaBannerConfig> banners,
        GachaBannerConfig previous)
    {
        if (banners == null || banners.Count == 0) return null;

        if (previous != null)
        {
            for (int i = 0; i < banners.Count; i++)
            {
                if (banners[i] != null &&
                    string.Equals(banners[i].BannerId, previous.BannerId, StringComparison.OrdinalIgnoreCase))
                {
                    return banners[i];
                }
            }
        }

        return banners[0];
    }

    private void HandleBannerSelected(GachaBannerConfig banner)
    {
        if (banner == null || IsRolling) return;

        selectedBanner = banner;

        gachaView.UpdateBannerTabSelection(selectedBanner);
        gachaView.DisplayMainBanner(selectedBanner);
        RenderSelectedBannerDetails();
    }

    private void HandleCloseClicked()
    {
        gachaView?.HideRollRewards();
        string targetLobby = !string.IsNullOrEmpty(hostLobbySceneName)
            ? hostLobbySceneName
            : AdditiveSceneNavigator.DEFAULT_HOST_SCENE;
        AdditiveSceneNavigator.Instance.CloseSubScene(gameObject.scene.name, targetLobby);
    }

    private void HandleRewardPanelConfirmed()
    {
        RefreshCurrenciesOnly();
        RefreshRollButtons();
    }

    private void HandleSingleRollClicked() => HandleRollRequested(false);
    private void HandleMultiRollClicked() => HandleRollRequested(true);

    private void HandleRollRequested(bool isMultiRoll)
    {
        if (selectedBanner == null || GachaBannerService.Instance.IsRolling) return;

        int allowedMultiCount = Math.Max(1, selectedBanner.Cost != null ? selectedBanner.Cost.MultiRollCount : 10);
        int rollCount = isMultiRoll ? allowedMultiCount : 1;

        if (!GachaBannerService.Instance.CanRollCount(selectedBanner, rollCount, out string denyReason))
        {
            Debug.LogWarning($"[GachaSceneController] Không thể quay Gacha: {denyReason}");
            OnRollFailed?.Invoke(denyReason);
            return;
        }

        GachaBannerConfig targetBanner = selectedBanner;
        gachaView?.HideRollRewards();
        gachaView?.SetRollingState(true);
        OnRollStarted?.Invoke();

        GachaBannerService.Instance.ExecuteRoll(
            targetBanner,
            rollCount,
            outcome =>
            {
                if (this == null || !isActiveAndEnabled) return;

                gachaView?.SetRollingState(false);
                RefreshCurrenciesOnly();
                RefreshBannersAndPool();
                LogRollOutcome(outcome);
                ShowRollOutcomeRewards(outcome);
                OnRollSucceeded?.Invoke(outcome);
            },
            err =>
            {
                if (this == null || !isActiveAndEnabled) return;

                gachaView?.SetRollingState(false);
                RefreshRollButtons();
                Debug.LogWarning($"[GachaSceneController] Quay Gacha thất bại: {err}");
                OnRollFailed?.Invoke(err);
            },
            isTutorialRoll: TutorialStandardBannerOnly
        );
    }

    private void ShowRollOutcomeRewards(GachaRollOutcome outcome)
    {
        if (gachaView == null || outcome == null || outcome.Results == null || outcome.Results.Count == 0)
        {
            return;
        }

        for (int i = 0; i < outcome.Results.Count; i++)
        {
            GachaPullResultItem item = outcome.Results[i];
            if (item != null && item.HeroDisplay == null && !string.IsNullOrEmpty(item.HeroId))
            {
                item.HeroDisplay = GachaBannerService.Instance.ResolveHeroDisplayData(item.HeroId, item.Rarity);
            }
        }

        gachaView.ShowRollRewards(outcome);
    }

    private static void LogRollOutcome(GachaRollOutcome outcome)
    {
        if (outcome == null) return;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"[GachaSceneController] Firestore Roll OK | HistoryId={outcome.HistoryId} | Banner={outcome.BannerId} x{outcome.RollCount} | Cost={outcome.CostAmount} ({outcome.CostItemId}) | Gems={outcome.UpdatedGems}");

        if (outcome.Results != null)
        {
            for (int i = 0; i < outcome.Results.Count; i++)
            {
                GachaPullResultItem item = outcome.Results[i];
                if (item == null) continue;

                string status;
                if (item.IsShardDrop)
                {
                    status = $"SHARD (+{item.ConvertedShardAmount} {item.ConvertedShardItemId})";
                }
                else if (item.IsNewHero)
                {
                    status = "NEW HERO";
                }
                else
                {
                    status = $"DUP HERO (+{item.ConvertedShardAmount} {item.ConvertedShardItemId}" +
                             (item.ConvertedBonusQty > 0 ? $", +{item.ConvertedBonusQty} {item.ConvertedBonusItemId}" : "") + ")";
                }
                sb.AppendLine($"  #{i + 1} [{item.RarityKey}] {item.HeroId} {(item.IsRateUp ? "(RateUp) " : "")}-> {status}");
            }
        }

        if (outcome.UpdatedPityState != null)
        {
            sb.Append($"  Pity: SSR={outcome.UpdatedPityState.SsrPityCounter}, SR={outcome.UpdatedPityState.SrPityCounter}, GuaranteedRateUp={outcome.UpdatedPityState.GuaranteedRateUp}, BannerRolls={outcome.BannerTotalRolls}");
        }

        Debug.Log(sb.ToString().TrimEnd());
    }

    private void HandleGachaStateUpdated()
    {
        RefreshRollButtons();
    }

    private void HandleBannersOrConfigUpdated() => RefreshBannersAndPool();
    private void HandleWalletUpdated(PlayerWalletDocument _) => RefreshCurrenciesOnly();
    private void HandleInventoryUpdated(PlayerInventoryDocument _) => RefreshCurrenciesOnly();
    private void HandleHeroesUpdated(PlayerHeroesDocument _) => RefreshBannersAndPool();
    private void HandleAllPlayerDataLoaded() => RefreshAll();
}
