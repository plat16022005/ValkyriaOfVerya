using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [Controller] Điều phối toàn bộ luồng Sảnh chính (LobbyScene) theo chuẩn MVC 5 lớp:
/// - Lắng nghe sự kiện điều hướng từ <see cref="LobbySceneUI"/> (View).
/// - Kết nối với <see cref="PlayerDataManager"/>, <see cref="PlayerLoadingFlowService"/>, <see cref="MailService"/>, và <see cref="AdditiveSceneNavigator"/>.
/// - Tự động đảm bảo các Panel con (`PanelHero`, `PanelInventory`, `PanelEquipment`, `PanelLetter`) đều gắn đủ cặp View + Controller.
/// </summary>
public class LobbySceneController : MonoBehaviour
{
    [Tooltip("View hiển thị giao diện Sảnh chính (để trống sẽ tự tìm trên cùng GameObject).")]
    [SerializeField] private LobbySceneUI view;

    private bool hasAutoOpenedNewPlayerStory;
    private bool hasCompletedStart;
    private bool subPanelsConfigured;

    public static event Action<LobbySceneController> OnLobbyReady;
    public event Action<string> OnSubPanelOpened;

    public LobbySceneUI View => view;
    public bool IsReadyForOverlay => IsLobbyVisibleAndReady();

    private void Awake()
    {
        EnsureView();
        BindViewEvents();
    }

    private void Start()
    {
        EnsureView();
        BindViewEvents();
        EnsureSubPanelsConfigured();
        hasCompletedStart = true;

        string serverId = PlayerSessionManager.Instance != null ? PlayerSessionManager.Instance.CurrentServerId : "server-1";
        string serverName = PlayerSessionManager.Instance != null ? PlayerSessionManager.Instance.CurrentServerName : "Server 01";
        Debug.Log($"[LobbySceneController] Chào mừng vào Lobby! Server hiện tại: {serverId} ({serverName})");

        if (PlayerDataManager.Instance != null && PlayerDataManager.Instance.IsDataLoaded)
        {
            RefreshLobbyDisplay();
            MailService.Instance.InitializeAndFetch();
            AdditiveSceneNavigator.Instance.EnsureSubScenesPreloaded(
                gameObject.scene.name,
                onCompleted: NotifyLobbyReadyIfVisible);
        }
        else
        {
            Debug.Log("[LobbySceneController] Dữ liệu chưa nạp sẵn. Đang khởi chạy luồng tải tự động...");
            PlayerLoadingFlowService.Instance.StartLoadingFlow(
                onProgress: (p, msg) => { },
                onSuccess: () =>
                {
                    Debug.Log("[LobbySceneController] Tải dữ liệu bổ sung thành công.");
                    RefreshLobbyDisplay();
                    MailService.Instance.InitializeAndFetch();
                    AdditiveSceneNavigator.Instance.EnsureSubScenesPreloaded(
                        gameObject.scene.name,
                        onCompleted: NotifyLobbyReadyIfVisible);
                },
                onFailure: err =>
                {
                    Debug.LogWarning($"[LobbySceneController] Không thể nạp dữ liệu: {err}");
                    RefreshLobbyDisplay();
                    MailService.Instance.InitializeAndFetch();
                    AdditiveSceneNavigator.Instance.EnsureSubScenesPreloaded(gameObject.scene.name);
                }
            );
        }

        SubscribeServiceEvents();
    }

    private void OnEnable()
    {
        EnsureView();
        BindViewEvents();
        if (PlayerDataManager.Instance != null && PlayerDataManager.Instance.IsDataLoaded)
        {
            RefreshLobbyDisplay();
            if (hasCompletedStart && IsLobbyVisibleAndReady())
            {
                TryOpenStoryFirstForNewPlayer();
                OnLobbyReady?.Invoke(this);
            }
        }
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
            view = GetComponent<LobbySceneUI>() ?? gameObject.AddComponent<LobbySceneUI>();
        }
        view.AutoFindReferences();
        view.BindNavigationButtons();
    }

    private void BindViewEvents()
    {
        if (view == null) return;

        UnbindViewEvents();

        view.OnOpenHeroRequested += HandleOpenHeroPanel;
        view.OnCloseHeroRequested += HandleCloseHeroPanel;
        view.OnOpenInventoryRequested += HandleOpenInventoryPanel;
        view.OnCloseInventoryRequested += HandleCloseInventoryPanel;
        view.OnOpenEquipmentRequested += HandleOpenEquipmentPanel;
        view.OnCloseEquipmentRequested += HandleCloseEquipmentPanel;
        view.OnOpenLetterRequested += HandleOpenLetterPanel;
        view.OnCloseLetterRequested += HandleCloseLetterPanel;
        view.OnOpenGiftcodeRequested += HandleOpenGiftcodePanel;
        view.OnCloseGiftcodeRequested += HandleCloseGiftcodePanel;
        view.OnGoToGachaRequested += HandleGoToGachaScene;
        view.OnGoToSetupGridRequested += HandleGoToSetupGrid;
        view.OnGoToBattleRequested += HandleGoToBattleScene;
        view.OnOpenShopRequested += HandleOpenShopPanel;
        view.OnCloseShopRequested += HandleCloseShopPanel;
        view.OnOpenLeaderboardRequested += HandleOpenLeaderboardPanel;
        view.OnCloseLeaderboardRequested += HandleCloseLeaderboardPanel;
        view.OnOpenAccountProfileRequested += HandleOpenAccountProfilePanel;
        view.OnCloseAccountProfileRequested += HandleCloseAccountProfilePanel;
    }

    private void UnbindViewEvents()
    {
        if (view == null) return;

        view.OnOpenHeroRequested -= HandleOpenHeroPanel;
        view.OnCloseHeroRequested -= HandleCloseHeroPanel;
        view.OnOpenInventoryRequested -= HandleOpenInventoryPanel;
        view.OnCloseInventoryRequested -= HandleCloseInventoryPanel;
        view.OnOpenEquipmentRequested -= HandleOpenEquipmentPanel;
        view.OnCloseEquipmentRequested -= HandleCloseEquipmentPanel;
        view.OnOpenLetterRequested -= HandleOpenLetterPanel;
        view.OnCloseLetterRequested -= HandleCloseLetterPanel;
        view.OnOpenGiftcodeRequested -= HandleOpenGiftcodePanel;
        view.OnCloseGiftcodeRequested -= HandleCloseGiftcodePanel;
        view.OnGoToGachaRequested -= HandleGoToGachaScene;
        view.OnGoToSetupGridRequested -= HandleGoToSetupGrid;
        view.OnGoToBattleRequested -= HandleGoToBattleScene;
        view.OnOpenShopRequested -= HandleOpenShopPanel;
        view.OnCloseShopRequested -= HandleCloseShopPanel;
        view.OnOpenLeaderboardRequested -= HandleOpenLeaderboardPanel;
        view.OnCloseLeaderboardRequested -= HandleCloseLeaderboardPanel;
        view.OnOpenAccountProfileRequested -= HandleOpenAccountProfilePanel;
        view.OnCloseAccountProfileRequested -= HandleCloseAccountProfilePanel;
    }

    private void SubscribeServiceEvents()
    {
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnWalletUpdated -= HandleWalletUpdated;
            PlayerDataManager.Instance.OnWalletUpdated += HandleWalletUpdated;
            PlayerDataManager.Instance.OnProfileUpdated -= HandleProfileUpdated;
            PlayerDataManager.Instance.OnProfileUpdated += HandleProfileUpdated;
            PlayerDataManager.Instance.OnFormationUpdated -= HandleFormationUpdated;
            PlayerDataManager.Instance.OnFormationUpdated += HandleFormationUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated += HandleHeroesUpdated;
            PlayerDataManager.Instance.OnEquipmentsUpdated -= HandleEquipmentsUpdated;
            PlayerDataManager.Instance.OnEquipmentsUpdated += HandleEquipmentsUpdated;
            PlayerDataManager.Instance.OnProgressUpdated -= HandleProgressUpdated;
            PlayerDataManager.Instance.OnProgressUpdated += HandleProgressUpdated;
        }

        if (MailService.Instance != null)
        {
            MailService.Instance.OnMailboxUpdated -= HandleMailboxUpdated;
            MailService.Instance.OnMailboxUpdated += HandleMailboxUpdated;
        }
    }

    private void UnsubscribeServiceEvents()
    {
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnWalletUpdated -= HandleWalletUpdated;
            PlayerDataManager.Instance.OnProfileUpdated -= HandleProfileUpdated;
            PlayerDataManager.Instance.OnFormationUpdated -= HandleFormationUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnEquipmentsUpdated -= HandleEquipmentsUpdated;
            PlayerDataManager.Instance.OnProgressUpdated -= HandleProgressUpdated;
        }

        if (MailService.Instance != null)
        {
            MailService.Instance.OnMailboxUpdated -= HandleMailboxUpdated;
        }
    }

    /// <summary>
    /// Đảm bảo cả 4 Panel con tại sảnh chính đều đã được gắn đầy đủ cặp View + Controller chuẩn MVC.
    /// </summary>
    private void EnsureSubPanelsConfigured()
    {
        if (view == null || subPanelsConfigured) return;
        subPanelsConfigured = true;

        // 1. PanelHero
        if (view.PanelHero != null)
        {
            var rosterCtrl = view.PanelHero.GetComponent<HeroRosterController>()
                          ?? view.PanelHero.GetComponentInChildren<HeroRosterController>(true);
            if (rosterCtrl == null)
            {
                view.PanelHero.AddComponent<HeroRosterController>();
            }
        }

        // 2. PanelInventory (InventoryView + InventoryController)
        if (view.PanelInventory != null)
        {
            if (view.PanelInventory.GetComponent<InventoryView>() == null &&
                view.PanelInventory.GetComponentInChildren<InventoryView>(true) == null)
            {
                view.PanelInventory.AddComponent<InventoryView>();
            }
            if (view.PanelInventory.GetComponent<InventoryController>() == null &&
                view.PanelInventory.GetComponentInChildren<InventoryController>(true) == null)
            {
                view.PanelInventory.AddComponent<InventoryController>();
            }
        }

        // 3. PanelEquipment (EquipmentPanelView + EquipmentPanelController)
        if (view.PanelEquipment != null)
        {
            var leftoverInv = view.PanelEquipment.GetComponent<InventoryView>();
            if (leftoverInv != null)
            {
                leftoverInv.enabled = false;
                Destroy(leftoverInv);
            }
            var leftoverInvCtrl = view.PanelEquipment.GetComponent<InventoryController>();
            if (leftoverInvCtrl != null)
            {
                leftoverInvCtrl.enabled = false;
                Destroy(leftoverInvCtrl);
            }

            if (view.PanelEquipment.GetComponent<EquipmentPanelView>() == null)
            {
                view.PanelEquipment.AddComponent<EquipmentPanelView>();
            }
            if (view.PanelEquipment.GetComponent<EquipmentPanelController>() == null &&
                view.PanelEquipment.GetComponentInChildren<EquipmentPanelController>(true) == null)
            {
                view.PanelEquipment.AddComponent<EquipmentPanelController>();
            }

            if (view.PanelEquipment.activeSelf)
            {
                view.PanelEquipment.SetActive(false);
            }
        }

        // 4. PanelLetter (MailboxPanelView + MailboxPanelController)
        if (view.PanelLetter != null)
        {
            if (view.PanelLetter.GetComponent<MailboxPanelView>() == null &&
                view.PanelLetter.GetComponentInChildren<MailboxPanelView>(true) == null)
            {
                view.PanelLetter.AddComponent<MailboxPanelView>();
            }
            if (view.PanelLetter.GetComponent<MailboxPanelController>() == null &&
                view.PanelLetter.GetComponentInChildren<MailboxPanelController>(true) == null)
            {
                view.PanelLetter.AddComponent<MailboxPanelController>();
            }

            if (view.PanelLetter.activeSelf)
            {
                view.PanelLetter.SetActive(false);
            }
        }

        // 5. PanelGiftcode (GiftcodePanelView + GiftcodePanelController)
        if (view.PanelGiftcode != null)
        {
            if (view.PanelGiftcode.GetComponent<GiftcodePanelView>() == null &&
                view.PanelGiftcode.GetComponentInChildren<GiftcodePanelView>(true) == null)
            {
                view.PanelGiftcode.AddComponent<GiftcodePanelView>();
            }
            if (view.PanelGiftcode.GetComponent<GiftcodePanelController>() == null &&
                view.PanelGiftcode.GetComponentInChildren<GiftcodePanelController>(true) == null)
            {
                view.PanelGiftcode.AddComponent<GiftcodePanelController>();
            }

            if (view.PanelGiftcode.activeSelf)
            {
                view.PanelGiftcode.SetActive(false);
            }
        }

        // 6. PanelSelectBattle (SelectBattlePanelView + SelectBattlePanelController) & PanelStory (StoryPanelView + StoryPanelController)
        if (view.PanelSelectBattle != null)
        {
            if (view.PanelSelectBattle.GetComponent<SelectBattlePanelView>() == null)
            {
                view.PanelSelectBattle.AddComponent<SelectBattlePanelView>();
            }
            var selectBattleCtrl = view.PanelSelectBattle.GetComponent<SelectBattlePanelController>();
            if (selectBattleCtrl == null)
            {
                selectBattleCtrl = view.PanelSelectBattle.AddComponent<SelectBattlePanelController>();
            }

            selectBattleCtrl.OnClosePanelRequested -= HandleCloseSelectBattlePanel;
            selectBattleCtrl.OnClosePanelRequested += HandleCloseSelectBattlePanel;
            selectBattleCtrl.OnOpenHeroPanelRequested -= HandleOpenHeroPanelOverlay;
            selectBattleCtrl.OnOpenHeroPanelRequested += HandleOpenHeroPanelOverlay;
            selectBattleCtrl.OnOpenEquipmentPanelRequested -= HandleOpenEquipmentPanelOverlay;
            selectBattleCtrl.OnOpenEquipmentPanelRequested += HandleOpenEquipmentPanelOverlay;
            selectBattleCtrl.OnOpenInventoryPanelRequested -= HandleOpenInventoryPanelOverlay;
            selectBattleCtrl.OnOpenInventoryPanelRequested += HandleOpenInventoryPanelOverlay;
            selectBattleCtrl.OnOpenSetupGridRequested -= HandleGoToSetupGrid;
            selectBattleCtrl.OnOpenSetupGridRequested += HandleGoToSetupGrid;
            selectBattleCtrl.OnOpenArenaSetupGridRequested -= HandleGoToArenaSetupGrid;
            selectBattleCtrl.OnOpenArenaSetupGridRequested += HandleGoToArenaSetupGrid;

            if (ArenaBattleContext.ReturnToArenaPanelOnLobbyLoad)
            {
                ArenaBattleContext.ReturnToArenaPanelOnLobbyLoad = false;
                view.HideOtherSubPanels(view.PanelSelectBattle);
                selectBattleCtrl.OpenPanelForArena();
            }
            else if (CampaignBattleContext.ReturnToCampaignPanelOnLobbyLoad)
            {
                int returnChapter = CampaignBattleContext.ReturnChapterNumber;
                CampaignBattleContext.ReturnToCampaignPanelOnLobbyLoad = false;
                view.HideOtherSubPanels(view.PanelSelectBattle);
                selectBattleCtrl.OpenPanel(openStoryDirectly: true, chapterNumber: returnChapter);
            }
            else if (view.PanelSelectBattle.activeSelf)
            {
                view.PanelSelectBattle.SetActive(false);
            }
        }

        // 7. PanelPlayerProfile (PlayerProfileInspectView + PlayerProfileInspectController)
        if (view.PanelPlayerProfile != null)
        {
            if (view.PanelPlayerProfile.GetComponent<PlayerProfileInspectView>() == null)
            {
                view.PanelPlayerProfile.AddComponent<PlayerProfileInspectView>();
            }
            if (view.PanelPlayerProfile.GetComponent<PlayerProfileInspectController>() == null &&
                view.PanelPlayerProfile.GetComponentInChildren<PlayerProfileInspectController>(true) == null)
            {
                view.PanelPlayerProfile.AddComponent<PlayerProfileInspectController>();
            }

            if (view.PanelPlayerProfile.activeSelf)
            {
                view.PanelPlayerProfile.SetActive(false);
            }
        }

        // 8. PanelShop (ShopPanelView + ShopPanelController)
        if (view.PanelShop != null)
        {
            if (view.PanelShop.GetComponent<ShopPanelView>() == null)
            {
                view.PanelShop.AddComponent<ShopPanelView>();
            }
            var shopCtrl = view.PanelShop.GetComponent<ShopPanelController>()
                        ?? view.PanelShop.GetComponentInChildren<ShopPanelController>(true);
            if (shopCtrl == null)
            {
                shopCtrl = view.PanelShop.AddComponent<ShopPanelController>();
            }

            shopCtrl.OnCloseRequested -= HandleCloseShopPanel;
            shopCtrl.OnCloseRequested += HandleCloseShopPanel;

            if (view.PanelShop.activeSelf)
            {
                view.PanelShop.SetActive(false);
            }
        }

        // 9. PanelLeaderboard (LeaderboardPanelView + LeaderboardPanelController)
        ConfigureLeaderboardPanel(hideIfInactive: true);

        // 10. PanelAccountProfile (AccountProfileView + AccountProfileController)
        ConfigureAccountProfilePanel(hideIfInactive: true);

        UpdateLetterNotificationBadge();
    }

    public void RefreshLobbyDisplay()
    {
        if (view == null) return;
        var mgr = PlayerDataManager.Instance;
        if (mgr == null) return;

        var profile = mgr.Profile;
        var wallet = mgr.Wallet;
        long teamCp = mgr.CalculateActiveTeamCombatPower();

        if (profile != null)
        {
            view.RenderProfile(profile.InGameName, profile.Level, PlayerWalletDocument.FormatCurrency(teamCp));
        }

        if (wallet != null)
        {
            view.RenderWallet(wallet.FormattedGold, wallet.FormattedGems, wallet.Energy, wallet.MaxEnergy);
        }

        // 7. PanelPlayerProfile (PlayerProfileInspectView + PlayerProfileInspectController)
        if (view.PanelPlayerProfile != null)
        {
            if (view.PanelPlayerProfile.GetComponent<PlayerProfileInspectView>() == null)
            {
                view.PanelPlayerProfile.AddComponent<PlayerProfileInspectView>();
            }
            if (view.PanelPlayerProfile.GetComponent<PlayerProfileInspectController>() == null &&
                view.PanelPlayerProfile.GetComponentInChildren<PlayerProfileInspectController>(true) == null)
            {
                view.PanelPlayerProfile.AddComponent<PlayerProfileInspectController>();
            }

            if (view.PanelPlayerProfile.activeSelf)
            {
                view.PanelPlayerProfile.SetActive(false);
            }
        }

        // 8. PanelShop (ShopPanelView + ShopPanelController)
        if (view.PanelShop != null)
        {
            if (view.PanelShop.GetComponent<ShopPanelView>() == null)
            {
                view.PanelShop.AddComponent<ShopPanelView>();
            }
            var shopCtrl = view.PanelShop.GetComponent<ShopPanelController>()
                        ?? view.PanelShop.GetComponentInChildren<ShopPanelController>(true);
            if (shopCtrl == null)
            {
                shopCtrl = view.PanelShop.AddComponent<ShopPanelController>();
            }

            shopCtrl.OnCloseRequested -= HandleCloseShopPanel;
            shopCtrl.OnCloseRequested += HandleCloseShopPanel;

            if (view.PanelShop.activeSelf)
            {
                view.PanelShop.SetActive(false);
            }
        }

        // 9. PanelLeaderboard (LeaderboardPanelView + LeaderboardPanelController)
        ConfigureLeaderboardPanel(hideIfInactive: true);

        // 10. PanelAccountProfile (AccountProfileView + AccountProfileController)
        ConfigureAccountProfilePanel(hideIfInactive: true);

        UpdateLetterNotificationBadge();
    }

    private void HandleWalletUpdated(PlayerWalletDocument wallet)
    {
        if (view == null || wallet == null) return;
        view.RenderWallet(wallet.FormattedGold, wallet.FormattedGems, wallet.Energy, wallet.MaxEnergy);
    }

    private void HandleProfileUpdated(PlayerProfileDocument profile)
    {
        if (view == null || profile == null) return;
        view.RenderProfile(profile.InGameName, profile.Level, PlayerWalletDocument.FormatCurrency(profile.TotalCombatPower));
        if (IsLobbyVisibleAndReady())
        {
            OnLobbyReady?.Invoke(this);
        }
    }

    private void HandleFormationUpdated(PlayerFormationDocument _) => RefreshLobbyDisplay();
    private void HandleHeroesUpdated(PlayerHeroesDocument _) => RefreshLobbyDisplay();
    private void HandleEquipmentsUpdated(PlayerEquipmentsDocument _) => RefreshLobbyDisplay();
    private void HandleProgressUpdated(PlayerProgressDocument _) => NotifyLobbyReadyIfVisible();
    private void HandleMailboxUpdated() => UpdateLetterNotificationBadge();

    private void UpdateLetterNotificationBadge()
    {
        if (view == null) return;
        bool hasAttention = MailService.Instance != null && MailService.Instance.HasUnreadOrUnclaimedMail;
        view.SetLetterNotificationVisible(hasAttention);
    }

    // ── Điều phối chuyển Scene & Mở/Đóng các Panel ──────────────────────────

    private void HandleGoToBattleScene()
    {
        if (view != null && view.PanelSelectBattle != null)
        {
            view.HideOtherSubPanels(view.PanelSelectBattle);
            var selectBattleCtrl = view.PanelSelectBattle.GetComponent<SelectBattlePanelController>()
                                ?? view.PanelSelectBattle.GetComponentInChildren<SelectBattlePanelController>(true);
            if (selectBattleCtrl != null)
            {
                selectBattleCtrl.OpenPanel(openStoryDirectly: false);
            }
            else
            {
                view.PanelSelectBattle.SetActive(true);
            }
            return;
        }

        BattleLoadingPreloadService.Instance.EnterBattleWithLoading("BattleScene");
    }

    private void HandleCloseSelectBattlePanel()
    {
        if (view != null && view.PanelSelectBattle != null)
        {
            view.PanelSelectBattle.SetActive(false);
        }
        RefreshLobbyDisplay();
    }

    private void HandleGoToSetupGrid()
    {
        ArenaBattleContext.IsEditingArenaFormationInSetupGrid = false;
        AdditiveSceneNavigator.Instance.OpenSubScene("SetupGrid", gameObject.scene.name);
    }

    private void HandleGoToArenaSetupGrid()
    {
        ArenaBattleContext.IsEditingArenaFormationInSetupGrid = true;
        AdditiveSceneNavigator.Instance.OpenSubScene("SetupGrid", gameObject.scene.name);
    }

    private void HandleGoToGachaScene()
    {
        AdditiveSceneNavigator.Instance.OpenSubScene("GachaScene", gameObject.scene.name);
    }

    private void HandleOpenHeroPanel()
    {
        if (view == null || view.PanelHero == null) return;
        view.HideOtherSubPanels(view.PanelHero);
        OpenHeroPanelInternal();
        OnSubPanelOpened?.Invoke("hero");
    }

    private void HandleOpenHeroPanelOverlay()
    {
        if (view == null || view.PanelHero == null) return;
        // Giữ nguyên Panel hiện tại (như PanelSelectBattle / PanelStory), chỉ đưa PanelHero lên lớp trên cùng
        view.PanelHero.transform.SetAsLastSibling();
        OpenHeroPanelInternal();
    }

    private void OpenHeroPanelInternal()
    {
        bool wasActive = view.PanelHero.activeSelf;
        view.PanelHero.SetActive(true);
        if (wasActive)
        {
            var controller = view.PanelHero.GetComponent<HeroRosterController>()
                          ?? view.PanelHero.GetComponentInChildren<HeroRosterController>(true);
            controller?.RefreshRoster();
        }
    }

    private void HandleCloseHeroPanel()
    {
        if (view == null || view.PanelHero == null) return;
        view.PanelHero.SetActive(false);
        RefreshLobbyDisplay();
    }

    private void HandleOpenInventoryPanel()
    {
        if (view == null || view.PanelInventory == null) return;
        view.HideOtherSubPanels(view.PanelInventory);
        OpenInventoryPanelInternal();
        OnSubPanelOpened?.Invoke("inventory");
    }

    private void HandleOpenInventoryPanelOverlay()
    {
        if (view == null || view.PanelInventory == null) return;
        // Giữ nguyên Panel hiện tại (như PanelSelectBattle / PanelStory / PanelBattleArena), chỉ đưa PanelInventory lên lớp trên cùng
        view.PanelInventory.transform.SetAsLastSibling();
        OpenInventoryPanelInternal();
    }

    private void OpenInventoryPanelInternal()
    {
        bool wasActive = view.PanelInventory.activeSelf;
        view.PanelInventory.SetActive(true);
        if (wasActive)
        {
            var controller = view.PanelInventory.GetComponent<InventoryController>()
                          ?? view.PanelInventory.GetComponentInChildren<InventoryController>(true);
            controller?.RefreshInventory();
        }
    }

    private void HandleCloseInventoryPanel()
    {
        if (view == null || view.PanelInventory == null) return;
        view.PanelInventory.SetActive(false);
        RefreshLobbyDisplay();
    }

    private void HandleOpenEquipmentPanel()
    {
        if (view == null || view.PanelEquipment == null) return;
        view.HideOtherSubPanels(view.PanelEquipment);
        OpenEquipmentPanelInternal();
        OnSubPanelOpened?.Invoke("equipment");
    }

    private void HandleOpenEquipmentPanelOverlay()
    {
        if (view == null || view.PanelEquipment == null) return;
        // Giữ nguyên Panel hiện tại (như PanelSelectBattle / PanelStory), chỉ đưa PanelEquipment lên lớp trên cùng
        view.PanelEquipment.transform.SetAsLastSibling();
        OpenEquipmentPanelInternal();
    }

    private void OpenEquipmentPanelInternal()
    {
        bool wasActive = view.PanelEquipment.activeSelf;
        view.PanelEquipment.SetActive(true);
        if (wasActive)
        {
            var controller = view.PanelEquipment.GetComponent<EquipmentPanelController>()
                          ?? view.PanelEquipment.GetComponentInChildren<EquipmentPanelController>(true);
            controller?.RefreshAll();
        }
    }

    private void HandleCloseEquipmentPanel()
    {
        if (view == null || view.PanelEquipment == null) return;
        view.PanelEquipment.SetActive(false);
        RefreshLobbyDisplay();
    }

    private void HandleOpenLetterPanel()
    {
        if (view == null || view.PanelLetter == null) return;
        view.HideOtherSubPanels(view.PanelLetter);

        bool wasActive = view.PanelLetter.activeSelf;
        view.PanelLetter.SetActive(true);
        if (wasActive)
        {
            var controller = view.PanelLetter.GetComponent<MailboxPanelController>()
                          ?? view.PanelLetter.GetComponentInChildren<MailboxPanelController>(true);
            controller?.RefreshAll();
        }
    }

    private void HandleCloseLetterPanel()
    {
        if (view == null || view.PanelLetter == null) return;
        view.PanelLetter.SetActive(false);
        RefreshLobbyDisplay();
    }

    private void HandleOpenGiftcodePanel()
    {
        if (view == null || view.PanelGiftcode == null) return;
        view.HideOtherSubPanels(view.PanelGiftcode);

        var controller = view.PanelGiftcode.GetComponent<GiftcodePanelController>()
                      ?? view.PanelGiftcode.GetComponentInChildren<GiftcodePanelController>(true);
        if (controller != null)
        {
            controller.OpenPanel();
        }
        else
        {
            view.PanelGiftcode.SetActive(true);
        }
    }

    private void HandleCloseGiftcodePanel()
    {
        if (view == null || view.PanelGiftcode == null) return;
        view.PanelGiftcode.SetActive(false);
        RefreshLobbyDisplay();
    }

    private void HandleOpenShopPanel()
    {
        if (view == null || view.PanelShop == null) return;
        view.HideOtherSubPanels(view.PanelShop);

        var controller = view.PanelShop.GetComponent<ShopPanelController>()
                      ?? view.PanelShop.GetComponentInChildren<ShopPanelController>(true);
        if (controller != null)
        {
            controller.OpenShopPanel(ShopCategory.Daily);
        }
        else
        {
            view.PanelShop.SetActive(true);
        }
        OnSubPanelOpened?.Invoke("shop");
    }

    private void HandleCloseShopPanel()
    {
        if (view == null || view.PanelShop == null) return;
        var controller = view.PanelShop.GetComponent<ShopPanelController>()
                      ?? view.PanelShop.GetComponentInChildren<ShopPanelController>(true);
        if (controller != null)
        {
            controller.CloseShopPanel();
        }
        else
        {
            view.PanelShop.SetActive(false);
        }
        RefreshLobbyDisplay();
    }

    private LeaderboardPanelController ConfigureLeaderboardPanel(bool hideIfInactive)
    {
        if (view == null || view.PanelLeaderboard == null) return null;

        var lbView = view.PanelLeaderboard.GetComponent<LeaderboardPanelView>()
                  ?? view.PanelLeaderboard.AddComponent<LeaderboardPanelView>();
        var lbCtrl = view.PanelLeaderboard.GetComponent<LeaderboardPanelController>()
                  ?? view.PanelLeaderboard.GetComponentInChildren<LeaderboardPanelController>(true)
                  ?? view.PanelLeaderboard.AddComponent<LeaderboardPanelController>();

        lbCtrl.SetView(lbView);
        lbCtrl.OnCloseRequested -= HandleCloseLeaderboardPanel;
        lbCtrl.OnCloseRequested += HandleCloseLeaderboardPanel;
        lbCtrl.OnInspectPlayerRequested -= HandleInspectLeaderboardPlayer;
        lbCtrl.OnInspectPlayerRequested += HandleInspectLeaderboardPlayer;

        if (hideIfInactive && view.PanelLeaderboard.activeSelf)
        {
            view.PanelLeaderboard.SetActive(false);
        }

        return lbCtrl;
    }

    private void HandleOpenLeaderboardPanel()
    {
        if (view == null) return;

        if (view.PanelLeaderboard == null)
        {
            GameObject built = LeaderboardUiFactory.BuildPanelHierarchy(view.transform, null);
            if (built != null)
            {
                view.SetPanelLeaderboard(built);
            }
        }

        if (view.PanelLeaderboard == null) return;

        view.HideOtherSubPanels(view.PanelLeaderboard);
        var controller = ConfigureLeaderboardPanel(hideIfInactive: false);
        if (controller != null)
        {
            controller.OpenLeaderboard(LeaderboardCategory.CombatPower);
        }
        else
        {
            view.PanelLeaderboard.SetActive(true);
        }
        OnSubPanelOpened?.Invoke("leaderboard");
    }

    private void HandleCloseLeaderboardPanel()
    {
        if (view == null || view.PanelLeaderboard == null) return;
        var controller = view.PanelLeaderboard.GetComponent<LeaderboardPanelController>()
                      ?? view.PanelLeaderboard.GetComponentInChildren<LeaderboardPanelController>(true);
        if (controller != null)
        {
            controller.CloseLeaderboard();
        }
        else
        {
            view.PanelLeaderboard.SetActive(false);
        }
        RefreshLobbyDisplay();
    }

    private void HandleInspectLeaderboardPlayer(string targetUserId, string playerName)
    {
        if (string.IsNullOrWhiteSpace(targetUserId)) return;

        string myUid = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.CurrentUserId : "";
        if (!string.IsNullOrEmpty(myUid) && string.Equals(targetUserId, myUid, System.StringComparison.Ordinal))
        {
            OpenCurrentPlayerProfile();
        }
        else
        {
            OpenPlayerProfile(targetUserId, playerName);
        }
    }

    private AccountProfileController ConfigureAccountProfilePanel(bool hideIfInactive)
    {
        if (view == null || view.PanelAccountProfile == null) return null;

        var accView = view.PanelAccountProfile.GetComponent<AccountProfileView>()
                   ?? view.PanelAccountProfile.AddComponent<AccountProfileView>();
        var accCtrl = view.PanelAccountProfile.GetComponent<AccountProfileController>()
                   ?? view.PanelAccountProfile.GetComponentInChildren<AccountProfileController>(true)
                   ?? view.PanelAccountProfile.AddComponent<AccountProfileController>();

        accCtrl.SetView(accView);
        accCtrl.SetFallbackAvatarSprite(view.GetLobbyAvatarSprite());
        accCtrl.OnCloseRequested -= HandleCloseAccountProfilePanel;
        accCtrl.OnCloseRequested += HandleCloseAccountProfilePanel;
        accCtrl.OnOpenFullInspectRequested -= HandleOpenFullInspectFromAccountProfile;
        accCtrl.OnOpenFullInspectRequested += HandleOpenFullInspectFromAccountProfile;

        if (hideIfInactive && view.PanelAccountProfile.activeSelf)
        {
            view.PanelAccountProfile.SetActive(false);
        }

        return accCtrl;
    }

    private void HandleOpenAccountProfilePanel()
    {
        if (view == null) return;

        if (view.PanelAccountProfile == null)
        {
            GameObject built = AccountProfileUiFactory.BuildPanelHierarchy(view.transform);
            if (built != null)
            {
                view.SetPanelAccountProfile(built);
            }
        }

        if (view.PanelAccountProfile == null) return;

        view.HideOtherSubPanels(view.PanelAccountProfile);
        var controller = ConfigureAccountProfilePanel(hideIfInactive: false);
        if (controller != null)
        {
            controller.OpenPanel(view.GetLobbyAvatarSprite());
        }
        else
        {
            view.PanelAccountProfile.SetActive(true);
        }
        OnSubPanelOpened?.Invoke("account_profile");
    }

    private void HandleCloseAccountProfilePanel()
    {
        if (view == null || view.PanelAccountProfile == null) return;
        var controller = view.PanelAccountProfile.GetComponent<AccountProfileController>()
                      ?? view.PanelAccountProfile.GetComponentInChildren<AccountProfileController>(true);
        if (controller != null)
        {
            controller.ClosePanel();
        }
        else
        {
            view.PanelAccountProfile.SetActive(false);
        }
        RefreshLobbyDisplay();
    }

    private void HandleOpenFullInspectFromAccountProfile()
    {
        OpenCurrentPlayerProfile();
    }

    // ── API Mở Hồ Sơ Người Chơi Tổng Quát (Chờ gắn nút điều hướng sau) ──

    public void OpenPlayerProfile(string targetUserId, string previewName = null)
    {
        if (view == null || view.PanelPlayerProfile == null) return;
        EnsureSubPanelsConfigured();

        view.PanelPlayerProfile.transform.SetAsLastSibling();
        var controller = view.PanelPlayerProfile.GetComponent<PlayerProfileInspectController>()
                      ?? view.PanelPlayerProfile.GetComponentInChildren<PlayerProfileInspectController>(true);
        if (controller != null)
        {
            controller.OpenForUser(targetUserId, previewName);
        }
    }

    public void OpenCurrentPlayerProfile()
    {
        if (view == null || view.PanelPlayerProfile == null) return;
        EnsureSubPanelsConfigured();

        view.PanelPlayerProfile.transform.SetAsLastSibling();
        var controller = view.PanelPlayerProfile.GetComponent<PlayerProfileInspectController>()
                      ?? view.PanelPlayerProfile.GetComponentInChildren<PlayerProfileInspectController>(true);
        if (controller != null)
        {
            controller.OpenForCurrentUser();
        }
    }

    public void ClosePlayerProfile()
    {
        if (view == null || view.PanelPlayerProfile == null) return;
        var controller = view.PanelPlayerProfile.GetComponent<PlayerProfileInspectController>()
                      ?? view.PanelPlayerProfile.GetComponentInChildren<PlayerProfileInspectController>(true);
        if (controller != null)
        {
            controller.ClosePanel();
        }
        else
        {
            view.PanelPlayerProfile.SetActive(false);
        }
    }

    private void NotifyLobbyReadyIfVisible()
    {
        if (this == null) return;
        if (IsLobbyVisibleAndReady())
        {
            TryOpenStoryFirstForNewPlayer();
            OnLobbyReady?.Invoke(this);
        }
    }

    public void CloseAllOverlayPanels()
    {
        EnsureView();
        if (view == null) return;
        view.HideOtherSubPanels(null);
        RefreshLobbyDisplay();
    }

    private bool IsLobbyVisibleAndReady()
    {
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy) return false;
        if (AdditiveSceneNavigator.Instance != null && AdditiveSceneNavigator.Instance.IsPreloading) return false;

        Scene loadingScene = SceneManager.GetSceneByName("LoadingScene");
        if (loadingScene.isLoaded && SceneManager.GetActiveScene() == loadingScene)
        {
            return false;
        }

        return true;
    }

    public bool OpenStoryPanelDirect(int chapterNumber = 1, string preferredStageId = null)
    {
        EnsureView();
        EnsureSubPanelsConfigured();
        if (view == null || view.PanelSelectBattle == null) return false;

        view.HideOtherSubPanels(view.PanelSelectBattle);

        var selectBattleCtrl = view.PanelSelectBattle.GetComponent<SelectBattlePanelController>()
                            ?? view.PanelSelectBattle.GetComponentInChildren<SelectBattlePanelController>(true);
        if (selectBattleCtrl != null)
        {
            selectBattleCtrl.OpenPanel(openStoryDirectly: true, chapterNumber: Mathf.Max(1, chapterNumber), preferredStageId: preferredStageId);
        }
        else
        {
            view.PanelSelectBattle.SetActive(true);
        }

        return true;
    }

    private void TryOpenStoryFirstForNewPlayer()
    {
        if (hasAutoOpenedNewPlayerStory) return;
        if (!IsLobbyVisibleAndReady()) return;
        if (view == null || view.PanelSelectBattle == null || view.HasAnyOpenOverlayPanel()) return;

        var mgr = PlayerDataManager.Instance;
        if (mgr == null || !mgr.IsDataLoaded || mgr.Profile == null) return;
        if (mgr.Profile.RenameCount > 0) return;

        hasAutoOpenedNewPlayerStory = OpenStoryPanelDirect(1);
    }
}
