using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [Observer Bridge] Cầu nối Tutorial hoàn toàn độc lập (Dependency Inversion):
/// - Tự động khởi tạo khi game chạy (<see cref="RuntimeInitializeLoadType.AfterSceneLoad"/>), tồn tại xuyên Scene (<c>DontDestroyOnLoad</c>).
/// - Chủ động lắng nghe vòng đời Scene, tìm các nút UI để đăng ký vào <see cref="TutorialTargetRegistry"/>,
///   và đăng ký lắng nghe các C# event thuần nghiệp vụ từ Gameplay/UI để phát <see cref="TutorialService.NotifyEvent"/>
///   hoặc kích hoạt <see cref="TutorialController"/>.
/// - Gameplay/UI KHÔNG cần biết tới sự tồn tại của lớp này hay hệ thống Tutorial.
/// </summary>
[DisallowMultipleComponent]
public class TutorialEventBridge : MonoBehaviour
{
    private const string SCENE_LOBBY = "LobbyScene";
    private const string SCENE_BATTLE = "BattleScene";
    private const string SCENE_GACHA = "GachaScene";
    private const string SCENE_SETUP_GRID = "SetupGrid";

    private static TutorialEventBridge instance;
    public static TutorialEventBridge Instance => instance;

    private LobbySceneController boundLobbyController;
    private LobbySceneUI boundLobbyView;
    private SelectBattlePanelView boundSelectBattleView;
    private StoryPanelView boundStoryPanelView;
    private InventoryView boundInventoryView;
    private HeroRosterView boundHeroRosterView;
    private HeroLevelUpView boundHeroLevelUpView;
    private EquipmentPanelView boundEquipmentPanelView;

    private CombatBattleController boundCombatController;
    private BattleResultController boundBattleResultController;
    private BattleResultPanelView boundBattleResultView;

    private GachaSceneView boundGachaView;
    private GachaSceneController boundGachaController;

    private FormationInfoHUDController boundFormationHud;
    private FormationGridController boundFormationGrid;
    private Scene lastSetupGridScene;

    private Coroutine deferredSceneBindCoroutine;
    private Coroutine allyTurnNotifyCoroutine;
    private int enemyTurnsCompletedInBattle;
    private bool hasFiredStage15YukiTrigger;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        EnsureInstance();
    }

    public static TutorialEventBridge EnsureInstance()
    {
        if (instance != null) return instance;

        var existing = FindAnyObjectByType<TutorialEventBridge>();
        if (existing != null)
        {
            instance = existing;
            DontDestroyOnLoad(existing.gameObject);
            return existing;
        }

        var go = new GameObject("TutorialEventBridge");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TutorialEventBridge>();
        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        SubscribeGlobalSceneEvents();
    }

    private void Start()
    {
        BindAllCurrentlyLoadedScenes();
    }

    private void OnDestroy()
    {
        UnsubscribeGlobalSceneEvents();
        UnbindAll();
        if (instance == this) instance = null;
    }

    private void SubscribeGlobalSceneEvents()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;

        SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
        SceneManager.activeSceneChanged += HandleActiveSceneChanged;

        LobbySceneController.OnLobbyReady -= HandleLobbyReady;
        LobbySceneController.OnLobbyReady += HandleLobbyReady;

        TutorialController.OnSequenceStarted -= HandleTutorialLifecycleChanged;
        TutorialController.OnSequenceStarted += HandleTutorialLifecycleChanged;

        TutorialController.OnSequenceEnded -= HandleTutorialLifecycleChanged;
        TutorialController.OnSequenceEnded += HandleTutorialLifecycleChanged;

        TutorialController.OnWaitingForEventEntered -= HandleTutorialWaitingForEventEntered;
        TutorialController.OnWaitingForEventEntered += HandleTutorialWaitingForEventEntered;

        PanelDetailHeroUI.OnPanelOpened -= HandleHeroDetailPanelOpened;
        PanelDetailHeroUI.OnPanelOpened += HandleHeroDetailPanelOpened;

        PanelDetailHeroUI.OnPanelClosed -= HandleHeroDetailPanelClosed;
        PanelDetailHeroUI.OnPanelClosed += HandleHeroDetailPanelClosed;

        InventoryController.OnHeroSummonedFromShard -= HandleHeroSummonedFromShard;
        InventoryController.OnHeroSummonedFromShard += HandleHeroSummonedFromShard;

        FormationGridController.OnHeroPlacedInSlot -= HandleHeroPlacedInSlot;
        FormationGridController.OnHeroPlacedInSlot += HandleHeroPlacedInSlot;

        HeroLevelUpView.OnExpItemSelected -= HandleExpItemSelected;
        HeroLevelUpView.OnExpItemSelected += HandleExpItemSelected;

        HeroLevelUpView.OnLevelUpSuccessPopupShown -= HandleLevelUpSuccessPopupShown;
        HeroLevelUpView.OnLevelUpSuccessPopupShown += HandleLevelUpSuccessPopupShown;

        HeroFormationCardListView.OnCardsRendered -= HandleSetupGridCardsRendered;
        HeroFormationCardListView.OnCardsRendered += HandleSetupGridCardsRendered;

        EquipmentDetailPopupView.OnPopupShown -= HandleEquipmentPopupShown;
        EquipmentDetailPopupView.OnPopupShown += HandleEquipmentPopupShown;

        EquipmentEnhancePanelView.OnPanelOpened -= HandleEquipmentEnhancePanelOpened;
        EquipmentEnhancePanelView.OnPanelOpened += HandleEquipmentEnhancePanelOpened;

        EquipmentPanelController.OnEquipmentEquipped -= HandleEquipmentEquipped;
        EquipmentPanelController.OnEquipmentEquipped += HandleEquipmentEquipped;

        EquipmentPanelController.OnEquipmentEnhanced -= HandleEquipmentEnhanced;
        EquipmentPanelController.OnEquipmentEnhanced += HandleEquipmentEnhanced;
    }

    private void UnsubscribeGlobalSceneEvents()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
        LobbySceneController.OnLobbyReady -= HandleLobbyReady;
        TutorialController.OnSequenceStarted -= HandleTutorialLifecycleChanged;
        TutorialController.OnSequenceEnded -= HandleTutorialLifecycleChanged;
        TutorialController.OnWaitingForEventEntered -= HandleTutorialWaitingForEventEntered;
        PanelDetailHeroUI.OnPanelOpened -= HandleHeroDetailPanelOpened;
        PanelDetailHeroUI.OnPanelClosed -= HandleHeroDetailPanelClosed;
        InventoryController.OnHeroSummonedFromShard -= HandleHeroSummonedFromShard;
        FormationGridController.OnHeroPlacedInSlot -= HandleHeroPlacedInSlot;
        HeroLevelUpView.OnExpItemSelected -= HandleExpItemSelected;
        HeroLevelUpView.OnLevelUpSuccessPopupShown -= HandleLevelUpSuccessPopupShown;
        HeroFormationCardListView.OnCardsRendered -= HandleSetupGridCardsRendered;
        EquipmentDetailPopupView.OnPopupShown -= HandleEquipmentPopupShown;
        EquipmentEnhancePanelView.OnPanelOpened -= HandleEquipmentEnhancePanelOpened;
        EquipmentPanelController.OnEquipmentEquipped -= HandleEquipmentEquipped;
        EquipmentPanelController.OnEquipmentEnhanced -= HandleEquipmentEnhanced;
    }

    private void BindAllCurrentlyLoadedScenes()
    {
        int count = SceneManager.sceneCount;
        for (int i = 0; i < count; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded)
            {
                BindSceneImmediate(scene);
            }
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!scene.isLoaded) return;
        BindSceneImmediate(scene);
        ScheduleDeferredSceneBind(scene);
    }

    private void HandleActiveSceneChanged(Scene previousScene, Scene nextScene)
    {
        if (!nextScene.isLoaded) return;
        BindSceneImmediate(nextScene);
        ScheduleDeferredSceneBind(nextScene);
    }

    private void ScheduleDeferredSceneBind(Scene scene)
    {
        if (deferredSceneBindCoroutine != null)
        {
            StopCoroutine(deferredSceneBindCoroutine);
        }
        deferredSceneBindCoroutine = StartCoroutine(BindSceneNextFrameCoroutine(scene));
    }

    private IEnumerator BindSceneNextFrameCoroutine(Scene scene)
    {
        yield return null;
        deferredSceneBindCoroutine = null;
        if (scene.isLoaded)
        {
            BindSceneImmediate(scene);
        }
    }

    private void BindSceneImmediate(Scene scene)
    {
        switch (scene.name)
        {
            case SCENE_LOBBY:
                var lobbyCtrl = FindInScene<LobbySceneController>(scene);
                if (lobbyCtrl != null)
                {
                    BindLobbyScene(lobbyCtrl);
                }
                break;

            case SCENE_BATTLE:
                BindBattleScene(scene);
                break;

            case SCENE_GACHA:
                BindGachaScene(scene);
                break;

            case SCENE_SETUP_GRID:
                BindSetupGridScene(scene);
                break;
        }
    }

    // =========================================================================
    // LOBBY SCENE
    // =========================================================================

    private void HandleLobbyReady(LobbySceneController lobbyCtrl)
    {
        if (lobbyCtrl == null || !lobbyCtrl.IsReadyForOverlay) return;

        BindLobbyScene(lobbyCtrl);

        LobbySceneUI view = lobbyCtrl.View;
        if (view != null && view.HasAnyOpenOverlayPanel() && !view.IsStoryPanelOpen())
        {
            return;
        }

        if (PlayerDataManager.Instance == null || !PlayerDataManager.Instance.IsDataLoaded)
        {
            return;
        }

        TutorialController.EnsureInstance().TryStartPendingTutorialForScene(lobbyCtrl.gameObject.scene.name);
    }

    private void BindLobbyScene(LobbySceneController lobbyCtrl)
    {
        if (lobbyCtrl == null) return;

        if (boundLobbyController != lobbyCtrl)
        {
            UnbindLobbyController();
            boundLobbyController = lobbyCtrl;
            boundLobbyController.OnSubPanelOpened += HandleLobbySubPanelOpened;
        }

        LobbySceneUI lobbyView = lobbyCtrl.View != null
            ? lobbyCtrl.View
            : FindInScene<LobbySceneUI>(lobbyCtrl.gameObject.scene);

        if (lobbyView != null)
        {
            if (boundLobbyView != lobbyView)
            {
                UnbindLobbyView();
                boundLobbyView = lobbyView;
                boundLobbyView.OnGoToBattleRequested += HandleLobbyGoToBattleRequested;
            }

            TutorialTargetRegistry.EnsureTarget(lobbyView.SummonButton, "Lobby.SummonButton");
            TutorialTargetRegistry.EnsureTarget(lobbyView.SetupGridButton, "Lobby.SetupGridButton");
            TutorialTargetRegistry.EnsureTarget(lobbyView.ValkyriaButton, "Lobby.ValkyriaButton");
            TutorialTargetRegistry.EnsureTarget(lobbyView.LeaderboardButton, "Lobby.LeaderboardButton");

            Transform battleBtnTr = lobbyView.BattleButtonTransform;
            if (battleBtnTr != null)
            {
                TutorialTargetRegistry.EnsureTarget(battleBtnTr, "Lobby.BattleButton");
            }
        }

        BindLobbySubPanels(lobbyCtrl.gameObject.scene);
    }

    private void BindLobbySubPanels(Scene lobbyScene)
    {
        if (!lobbyScene.isLoaded) return;

        var selectBattleView = FindInScene<SelectBattlePanelView>(lobbyScene);
        if (selectBattleView != null)
        {
            if (boundSelectBattleView != selectBattleView)
            {
                UnbindSelectBattleView();
                boundSelectBattleView = selectBattleView;
                boundSelectBattleView.OnStoryModeClicked += HandleSelectBattleStoryClicked;
            }

            if (selectBattleView.StoryModeButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(selectBattleView.StoryModeButton, "SelectBattle.StoryButton");
            }
        }

        var storyPanelView = FindInScene<StoryPanelView>(lobbyScene);
        if (storyPanelView != null)
        {
            if (boundStoryPanelView != storyPanelView)
            {
                UnbindStoryPanelView();
                boundStoryPanelView = storyPanelView;
                boundStoryPanelView.OnEnterStageClicked += HandleStoryEnterStageClicked;
                boundStoryPanelView.OnQuickFormationClicked += HandleStoryQuickFormationClicked;
                boundStoryPanelView.OnQuickHeroClicked += HandleStoryQuickHeroClicked;
                boundStoryPanelView.OnQuickEquipmentClicked += HandleStoryQuickEquipmentClicked;
                boundStoryPanelView.OnQuickInventoryClicked += HandleStoryQuickInventoryClicked;
            }

            if (storyPanelView.EnterStageButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(storyPanelView.EnterStageButton, "Story.EnterStageButton");
            }
            if (storyPanelView.QuickInventoryButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(storyPanelView.QuickInventoryButton, "Story.QuickInventoryButton");
            }
            if (storyPanelView.QuickFormationButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(storyPanelView.QuickFormationButton, "Story.QuickFormationButton");
            }
            if (storyPanelView.QuickHeroButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(storyPanelView.QuickHeroButton, "Story.QuickHeroButton");
            }
            if (storyPanelView.QuickEquipmentButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(storyPanelView.QuickEquipmentButton, "Story.QuickEquipmentButton");
            }
        }

        var equipmentPanelView = FindInScene<EquipmentPanelView>(lobbyScene);
        if (equipmentPanelView != null)
        {
            if (boundEquipmentPanelView != equipmentPanelView)
            {
                UnbindEquipmentPanelView();
                boundEquipmentPanelView = equipmentPanelView;
                boundEquipmentPanelView.OnHeroesPopulated += HandleEquipmentHeroesPopulated;
                boundEquipmentPanelView.OnEquipmentsPopulated += HandleEquipmentItemsPopulated;
            }
            RegisterEquipmentPanelTargets(equipmentPanelView);
        }

        var inventoryView = FindInScene<InventoryView>(lobbyScene);
        if (inventoryView != null)
        {
            if (boundInventoryView != inventoryView)
            {
                UnbindInventoryView();
                boundInventoryView = inventoryView;
                boundInventoryView.OnItemsRendered += HandleInventoryItemsRendered;
            }
            RegisterInventoryDynamicTargets(inventoryView);
        }

        var heroRosterView = FindInScene<HeroRosterView>(lobbyScene);
        if (heroRosterView != null)
        {
            if (boundHeroRosterView != heroRosterView)
            {
                UnbindHeroRosterView();
                boundHeroRosterView = heroRosterView;
                boundHeroRosterView.OnCardsPopulated += HandleHeroRosterCardsPopulated;
            }
            RegisterHeroRosterDynamicTargets(heroRosterView);
        }

        var heroLevelUpView = FindInScene<HeroLevelUpView>(lobbyScene);
        if (heroLevelUpView != null)
        {
            boundHeroLevelUpView = heroLevelUpView;
            RegisterHeroLevelUpTargets(heroLevelUpView);
        }
    }

    private void RegisterInventoryDynamicTargets(InventoryView invView)
    {
        if (invView == null) return;
        invView.AutoFindReferences();

        if (invView.CloseButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(invView.CloseButton, "Inventory.CloseButton");
        }
        if (invView.CraftShardButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(invView.CraftShardButton, "Inventory.CraftShardButton");
        }

        var shardTabBtn = invView.GetTabButton(ItemType.Shard);
        if (shardTabBtn != null)
        {
            TutorialTargetRegistry.EnsureTarget(shardTabBtn, "Inventory.ShardTabButton");
        }

        var irinaSlotBtn = invView.GetItemSlotButton("shard_hero_irina");
        if (irinaSlotBtn != null)
        {
            TutorialTargetRegistry.EnsureTarget(irinaSlotBtn, "Inventory.IrinaShardSlot");
        }
    }

    private void HandleInventoryItemsRendered()
    {
        if (boundInventoryView != null)
        {
            RegisterInventoryDynamicTargets(boundInventoryView);
        }
    }

    private void RegisterHeroRosterDynamicTargets(HeroRosterView rosterView)
    {
        if (rosterView == null) return;
        rosterView.AutoFindReferences();

        if (rosterView.HeroDetailButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(rosterView.HeroDetailButton, "HeroRoster.OpenLevelUpButton");
        }
        if (rosterView.OffPanelButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(rosterView.OffPanelButton, "HeroRoster.CloseButton");
        }

        var irinaCardBtn = rosterView.GetHeroCardButton("hero_irina");
        if (irinaCardBtn != null)
        {
            TutorialTargetRegistry.EnsureTarget(irinaCardBtn, "HeroRoster.IrinaCard");
        }
    }

    private void HandleHeroRosterCardsPopulated()
    {
        if (boundHeroRosterView != null)
        {
            RegisterHeroRosterDynamicTargets(boundHeroRosterView);
        }
        if (boundHeroLevelUpView != null)
        {
            RegisterHeroLevelUpTargets(boundHeroLevelUpView);
        }
    }

    private static void RegisterHeroLevelUpTargets(HeroLevelUpView levelUpView)
    {
        if (levelUpView == null) return;
        levelUpView.AutoFindReferences();

        if (levelUpView.Exp1Button != null)
        {
            TutorialTargetRegistry.EnsureTarget(levelUpView.Exp1Button, "HeroLevelUp.Exp1Button");
        }
        if (levelUpView.Exp2Button != null)
        {
            TutorialTargetRegistry.EnsureTarget(levelUpView.Exp2Button, "HeroLevelUp.Exp2Button");
        }
        if (levelUpView.ConfirmButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(levelUpView.ConfirmButton, "HeroLevelUp.ConfirmButton");
        }
        if (levelUpView.BackButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(levelUpView.BackButton, "HeroLevelUp.BackButton");
        }
        if (levelUpView.LevelUpSuccessConfirmButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(levelUpView.LevelUpSuccessConfirmButton, "HeroLevelUp.SuccessCloseButton");
        }
    }

    private void HandleLobbyGoToBattleRequested()
    {
        if (boundLobbyController != null)
        {
            ScheduleDeferredSceneBind(boundLobbyController.gameObject.scene);
        }
    }

    private void HandleSelectBattleStoryClicked()
    {
        TutorialTargetRegistry.NotifyTargetClicked("SelectBattle.StoryButton");
        if (boundLobbyController != null)
        {
            ScheduleDeferredSceneBind(boundLobbyController.gameObject.scene);
        }
    }

    private void HandleStoryEnterStageClicked()
    {
        TutorialTargetRegistry.NotifyTargetClicked("Story.EnterStageButton");
    }

    private void HandleStoryQuickFormationClicked()
    {
        TutorialTargetRegistry.NotifyTargetClicked("Story.QuickFormationButton");
    }

    private void HandleStoryQuickHeroClicked()
    {
        TutorialTargetRegistry.NotifyTargetClicked("Story.QuickHeroButton");
    }

    private void HandleStoryQuickEquipmentClicked()
    {
        TutorialTargetRegistry.NotifyTargetClicked("Story.QuickEquipmentButton");
    }

    private void HandleStoryQuickInventoryClicked()
    {
        TutorialTargetRegistry.NotifyTargetClicked("Story.QuickInventoryButton");
    }

    private void HandleLobbySubPanelOpened(string panelKey)
    {
        if (boundLobbyController != null && boundLobbyController.gameObject.scene.isLoaded)
        {
            BindLobbySubPanels(boundLobbyController.gameObject.scene);
            ScheduleDeferredSceneBind(boundLobbyController.gameObject.scene);
        }

        string sceneName = boundLobbyController != null ? boundLobbyController.gameObject.scene.name : SCENE_LOBBY;
        string eventKey = panelKey switch
        {
            "hero" => "panel_hero_opened",
            "inventory" => "panel_inventory_opened",
            "equipment" => "panel_equipment_opened",
            "shop" => "panel_shop_opened",
            "leaderboard" => "panel_leaderboard_opened",
            _ => null
        };

        if (!string.IsNullOrEmpty(eventKey))
        {
            TutorialController.EnsureInstance().TryStartTutorialForEvent(eventKey, sceneName);
        }
    }

    // =========================================================================
    // BATTLE SCENE
    // =========================================================================

    private void BindBattleScene(Scene battleScene)
    {
        CombatBattleController combatCtrl = CombatBattleController.Instance != null && CombatBattleController.Instance.gameObject.scene == battleScene
            ? CombatBattleController.Instance
            : FindInScene<CombatBattleController>(battleScene);

        if (combatCtrl != null && boundCombatController != combatCtrl)
        {
            UnbindCombatController();
            boundCombatController = combatCtrl;
            boundCombatController.OnBattlefieldPrepared += HandleBattlefieldPrepared;
            boundCombatController.OnBattleStarted += HandleBattleStarted;
            boundCombatController.OnAllyTurnWaitingForInput += HandleBattleAllyTurnWaiting;
            boundCombatController.OnPlayerSkillSubmitted += HandleBattlePlayerSkillSubmitted;
            boundCombatController.OnTurnFinished += HandleBattleTurnFinished;
            boundCombatController.OnTurnVisualCompleted += HandleBattleTurnVisualCompleted;
            boundCombatController.OnUltimateRequested += HandleBattleUltimateRequested;
        }

        BattleResultController resultCtrl = BattleResultController.Instance != null && BattleResultController.Instance.gameObject.scene == battleScene
            ? BattleResultController.Instance
            : FindInScene<BattleResultController>(battleScene);

        if (resultCtrl != null && boundBattleResultController != resultCtrl)
        {
            UnbindBattleResultController();
            boundBattleResultController = resultCtrl;
            boundBattleResultController.OnCampaignVictoryShown += HandleCampaignVictoryShown;
        }

        BindBattleTargets(battleScene);
        SyncBattleControlLocks(battleScene);

        if (combatCtrl != null && combatCtrl.CurrentBattleState == BattleState.InProgress)
        {
            TryStartStageSpecificBattleTutorial(battleScene);
        }
    }

    private void HandleTutorialLifecycleChanged(TutorialSequenceSO _)
    {
        Scene battleScene = SceneManager.GetSceneByName(SCENE_BATTLE);
        if (battleScene.isLoaded)
        {
            SyncBattleControlLocks(battleScene);
        }
    }

    private void SyncBattleControlLocks(Scene battleScene)
    {
        if (!battleScene.isLoaded) return;

        bool isTutorialRunning = TutorialController.Instance != null && TutorialController.Instance.IsRunning;
        bool hasPendingBattleTutorial = TutorialService.Instance.GetNextEligibleSequence(SCENE_BATTLE) != null;
        bool shouldLock = isTutorialRunning || hasPendingBattleTutorial;

        AutoBattleToggleController autoCtrl = AutoBattleToggleController.Instance != null && AutoBattleToggleController.Instance.gameObject.scene == battleScene
            ? AutoBattleToggleController.Instance
            : FindInScene<AutoBattleToggleController>(battleScene);
        if (autoCtrl != null)
        {
            autoCtrl.SetExternalLock(shouldLock, forceAuto: shouldLock ? false : (bool?)null);
        }

        SpeedUpController speedCtrl = FindInScene<SpeedUpController>(battleScene);
        if (speedCtrl != null)
        {
            speedCtrl.SetLocked(shouldLock, forceNormalSpeed: shouldLock);
        }

        BattleSkipController skipCtrl = BattleSkipController.Instance != null && BattleSkipController.Instance.gameObject.scene == battleScene
            ? BattleSkipController.Instance
            : FindInScene<BattleSkipController>(battleScene);
        if (skipCtrl != null)
        {
            skipCtrl.SetLocked(shouldLock);
        }
    }

    private void BindBattleTargets(Scene battleScene)
    {
        if (!battleScene.isLoaded) return;

        var skillPanel = FindInScene<CombatSkillPanelUI>(battleScene);
        if (skillPanel != null)
        {
            TutorialTargetRegistry.EnsureTarget(skillPanel.NormalAttackButton, "Battle.NormalAttackButton");
            TutorialTargetRegistry.EnsureTarget(skillPanel.ActiveSkillButton, "Battle.ActiveSkillButton");
            if (skillPanel.SkillPointBox != null)
            {
                TutorialTargetRegistry.EnsureTarget(skillPanel.SkillPointBox.transform, "Battle.SkillPointBox");
            }
        }

        HeroDetailUI[] heroDetails = FindObjectsByType<HeroDetailUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < heroDetails.Length; i++)
        {
            HeroDetailUI detail = heroDetails[i];
            if (detail == null || detail.gameObject.scene != battleScene) continue;

            string heroId = detail.Stats != null
                ? detail.Stats.HeroId
                : (detail.CombatController != null ? detail.CombatController.HeroId : "");

            if (detail.SkillButton != null)
            {
                bool isHitomi = string.Equals(heroId, "hero_hitomi", StringComparison.OrdinalIgnoreCase);
                if (isHitomi || !TutorialTargetRegistry.TryGet("Battle.UltimateButton", out _))
                {
                    TutorialTargetRegistry.EnsureTarget(detail.SkillButton, "Battle.UltimateButton");
                }
            }

            if (detail.AvatarButton != null)
            {
                bool isMika = string.Equals(heroId, "hero_mika", StringComparison.OrdinalIgnoreCase);
                if (isMika || !TutorialTargetRegistry.TryGet("Battle.HeroDetailAvatarButton", out _))
                {
                    TutorialTargetRegistry.EnsureTarget(detail.AvatarButton, "Battle.HeroDetailAvatarButton");
                }
            }
        }

        PanelDetailHeroUI detailPanel = FindInScene<PanelDetailHeroUI>(battleScene);
        if (detailPanel != null && detailPanel.BackButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(detailPanel.BackButton, "Battle.PanelDetailHeroCloseButton");
        }

        AutoBattleToggleController autoCtrl = AutoBattleToggleController.Instance != null && AutoBattleToggleController.Instance.gameObject.scene == battleScene
            ? AutoBattleToggleController.Instance
            : FindInScene<AutoBattleToggleController>(battleScene);
        if (autoCtrl != null && autoCtrl.TargetButtonComponent != null)
        {
            TutorialTargetRegistry.EnsureTarget(autoCtrl.TargetButtonComponent, "Battle.AutoButton");
        }

        SpeedUpController speedCtrl = FindInScene<SpeedUpController>(battleScene);
        if (speedCtrl != null && speedCtrl.SpeedButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(speedCtrl.SpeedButton, "Battle.SpeedButton");
        }

        BattleResultPanelView resultView = FindInScene<BattleResultPanelView>(battleScene);
        if (resultView != null)
        {
            if (boundBattleResultView != resultView)
            {
                UnbindBattleResultView();
                boundBattleResultView = resultView;
                boundBattleResultView.OnHomeClicked += HandleBattleResultHomeClicked;
            }

            if (resultView.VictoryHomeButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(resultView.VictoryHomeButton, "BattleResult.HomeButton");
            }
        }
    }

    private void HandleBattlefieldPrepared()
    {
        enemyTurnsCompletedInBattle = 0;
        hasFiredStage15YukiTrigger = false;
        if (TutorialController.Instance != null && TutorialController.Instance.IsRunning)
        {
            TutorialController.Instance.AbortActiveSequenceIfForScene(SCENE_BATTLE);
        }
        if (boundCombatController == null) return;
        Scene battleScene = boundCombatController.gameObject.scene;
        BindBattleTargets(battleScene);
        SyncBattleControlLocks(battleScene);
    }

    private void HandleBattleStarted()
    {
        if (boundCombatController == null) return;
        Scene battleScene = boundCombatController.gameObject.scene;
        BindBattleTargets(battleScene);
        SyncBattleControlLocks(battleScene);
        TryStartStageSpecificBattleTutorial(battleScene);
    }

    private void TryStartStageSpecificBattleTutorial(Scene battleScene)
    {
        if (!battleScene.isLoaded) return;
        if (TutorialController.Instance != null && TutorialController.Instance.IsRunning) return;

        TutorialSequenceSO next = TutorialService.Instance.GetNextEligibleSequence(battleScene.name);
        if (next != null && !string.IsNullOrWhiteSpace(next.RequiredBattleStageId))
        {
            TutorialController.EnsureInstance().StartSequence(next);
        }
    }

    private void HandleTutorialWaitingForEventEntered(string eventKey)
    {
        if (string.Equals(eventKey, "battle_1_5_yuki_trigger", StringComparison.OrdinalIgnoreCase))
        {
            CheckStage15YukiTrigger();
        }
    }

    private void HandleBattleAllyTurnWaiting(HeroCombatController allyHero)
    {
        if (boundCombatController == null) return;

        if (allyTurnNotifyCoroutine != null)
        {
            StopCoroutine(allyTurnNotifyCoroutine);
        }
        // Chờ 1 frame để CombatSkillPanelUI bật nút & HeroDetailUI cập nhật thanh nộ trước khi Tutorial spotlight.
        allyTurnNotifyCoroutine = StartCoroutine(NotifyBattleAllyTurnNextFrame(boundCombatController));
    }

    private IEnumerator NotifyBattleAllyTurnNextFrame(CombatBattleController combatCtrl)
    {
        yield return null;
        allyTurnNotifyCoroutine = null;

        if (combatCtrl == null || !combatCtrl.gameObject.scene.isLoaded) yield break;
        if (combatCtrl.CurrentBattleState != BattleState.InProgress) yield break;

        BindBattleTargets(combatCtrl.gameObject.scene);
        TutorialService.Instance.NotifyEvent("battle_ally_turn");
        TutorialController.EnsureInstance().TryStartPendingTutorialForScene(combatCtrl.gameObject.scene.name);
        CheckStage15YukiTrigger();
    }

    private void HandleBattlePlayerSkillSubmitted(HeroCombatController hero, BattleSkillType skillType)
    {
        TutorialService.Instance.NotifyEvent("battle_skill_cast");
    }

    private void HandleBattleTurnFinished(HeroCombatController hero)
    {
        if (hero != null && hero.Team == TeamSide.Ally)
        {
            TutorialService.Instance.NotifyEvent("battle_ally_turn_finished");
        }
    }

    private void HandleBattleTurnVisualCompleted(HeroCombatController hero)
    {
        if (hero != null && hero.Team == TeamSide.Ally)
        {
            TutorialService.Instance.NotifyEvent("battle_ally_action_completed");
        }
        else if (hero != null && hero.Team == TeamSide.Enemy)
        {
            enemyTurnsCompletedInBattle++;
        }

        CheckStage15YukiTrigger();
    }

    private void CheckStage15YukiTrigger()
    {
        if (boundCombatController == null) return;

        string stageId = TutorialService.ResolveActiveBattleStageId();
        if (!string.Equals(CampaignDatabaseSO.NormalizeStageId(stageId), "1-5", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (TutorialController.Instance == null || !TutorialController.Instance.IsWaitingForEvent("battle_1_5_yuki_trigger"))
        {
            return;
        }

        if (hasFiredStage15YukiTrigger) return;

        int deadAllies = 0;
        bool anyAllyLow = false;
        bool anyAllyCritical = false;
        if (boundCombatController.Allies != null)
        {
            for (int i = 0; i < boundCombatController.Allies.Count; i++)
            {
                var ally = boundCombatController.Allies[i];
                if (ally == null) continue;
                if (ally.IsDead)
                {
                    deadAllies++;
                    continue;
                }
                if (ally.RuntimeStats != null)
                {
                    if (ally.RuntimeStats.HpNormalized <= 0.85f) anyAllyLow = true;
                    if (ally.RuntimeStats.HpNormalized <= 0.55f) anyAllyCritical = true;
                }
            }
        }

        bool anyEnemyAlive = false;
        bool bossVeryLow = false;
        bool bossModeratelyLow = false;
        if (boundCombatController.Enemies != null)
        {
            for (int i = 0; i < boundCombatController.Enemies.Count; i++)
            {
                var enemy = boundCombatController.Enemies[i];
                if (enemy == null || enemy.IsDead || enemy.RuntimeStats == null) continue;
                anyEnemyAlive = true;
                if (enemy.RuntimeStats.HpNormalized <= 0.50f) bossVeryLow = true;
                if (enemy.RuntimeStats.HpNormalized <= 0.75f) bossModeratelyLow = true;
            }
        }

        if (!anyEnemyAlive) return;

        bool shouldTrigger = deadAllies > 0 ||
                             anyAllyCritical ||
                             enemyTurnsCompletedInBattle >= 2 ||
                             (enemyTurnsCompletedInBattle >= 1 && (anyAllyLow || bossModeratelyLow)) ||
                             bossVeryLow;
        if (!shouldTrigger) return;

        hasFiredStage15YukiTrigger = true;
        Debug.Log($"[TutorialEventBridge] Kích hoạt Yuki chi viện ải 1-5 (deadAllies={deadAllies}, enemyTurns={enemyTurnsCompletedInBattle}, anyAllyLow={anyAllyLow}, anyAllyCritical={anyAllyCritical}, bossLow={bossModeratelyLow}/{bossVeryLow})");
        TutorialService.Instance.NotifyEvent("battle_1_5_yuki_trigger");
    }

    private void HandleBattleUltimateRequested(HeroCombatController caster)
    {
        if (caster != null && caster.Team == TeamSide.Ally)
        {
            TutorialTargetRegistry.NotifyTargetClicked("Battle.UltimateButton");
        }
    }

    private void HandleCampaignVictoryShown()
    {
        if (boundBattleResultController != null)
        {
            BindBattleTargets(boundBattleResultController.gameObject.scene);
        }
        TutorialService.Instance.NotifyEvent("battle_victory_shown");

        if (boundBattleResultController != null && !string.IsNullOrWhiteSpace(boundBattleResultController.ActiveStageId))
        {
            string stageId = CampaignDatabaseSO.NormalizeStageId(boundBattleResultController.ActiveStageId);
            string stageEventKey = "battle_victory_shown_" + stageId;
            TutorialService.Instance.NotifyEvent(stageEventKey);
            TutorialController.EnsureInstance().TryStartTutorialForEvent(
                stageEventKey,
                boundBattleResultController.gameObject.scene.name);
        }
    }

    private void HandleBattleResultHomeClicked()
    {
        TutorialTargetRegistry.NotifyTargetClicked("BattleResult.HomeButton");
    }

    private void HandleHeroDetailPanelOpened(PanelDetailHeroUI panel)
    {
        if (panel != null && panel.BackButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(panel.BackButton, "Battle.PanelDetailHeroCloseButton");
        }
        TutorialTargetRegistry.NotifyTargetClicked("Battle.HeroDetailAvatarButton");
        TutorialService.Instance.NotifyEvent("battle_hero_detail_opened");
    }

    private void HandleHeroDetailPanelClosed(PanelDetailHeroUI _)
    {
        TutorialTargetRegistry.NotifyTargetClicked("Battle.PanelDetailHeroCloseButton");
        TutorialService.Instance.NotifyEvent("battle_hero_detail_closed");
    }

    // =========================================================================
    // GACHA SCENE
    // =========================================================================

    private void BindGachaScene(Scene gachaScene)
    {
        var gachaView = FindInScene<GachaSceneView>(gachaScene);
        if (gachaView != null)
        {
            if (boundGachaView != gachaView)
            {
                UnbindGachaView();
                boundGachaView = gachaView;
                boundGachaView.OnRewardPanelConfirmed += HandleGachaRewardClosed;
                boundGachaView.OnRewardPanelShown += HandleGachaRewardShown;
            }

            if (gachaView.SingleRollButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(gachaView.SingleRollButton, "Gacha.SingleRoll");
            }
            if (gachaView.MultiRollButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(gachaView.MultiRollButton, "Gacha.MultiRoll");
            }
            if (gachaView.CloseButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(gachaView.CloseButton, "Gacha.CloseButton");
            }
            if (gachaView.RewardConfirmButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(gachaView.RewardConfirmButton, "Gacha.RewardConfirmButton");
            }
        }

        var gachaCtrl = FindInScene<GachaSceneController>(gachaScene);
        if (gachaCtrl != null && boundGachaController != gachaCtrl)
        {
            UnbindGachaController();
            boundGachaController = gachaCtrl;
            boundGachaController.OnRollFailed += HandleGachaRollFailed;
        }
    }

    private void HandleGachaRewardShown()
    {
        if (boundGachaView != null && boundGachaView.RewardConfirmButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(boundGachaView.RewardConfirmButton, "Gacha.RewardConfirmButton");
        }
        TutorialService.Instance.NotifyEvent("gacha_reward_shown");
    }

    private void HandleGachaRewardClosed()
    {
        TutorialService.Instance.NotifyEvent("gacha_reward_closed");
    }

    private void HandleGachaRollFailed(string _)
    {
        TutorialService.Instance.NotifyEvent("gacha_reward_closed");
    }

    // =========================================================================
    // SETUP GRID SCENE
    // =========================================================================

    private void BindSetupGridScene(Scene setupGridScene)
    {
        lastSetupGridScene = setupGridScene;

        var gridCtrl = FindInScene<FormationGridController>(setupGridScene);
        if (gridCtrl != null)
        {
            if (boundFormationGrid != gridCtrl)
            {
                UnbindFormationGrid();
                boundFormationGrid = gridCtrl;
                boundFormationGrid.OnFormationChanged += HandleSetupGridFormationChanged;
            }
            if (FormationGridController.HasTutorialDragLock)
            {
                gridCtrl.ApplyTutorialConstraintVisuals();
            }
        }

        RegisterSetupGridIrinaCard(setupGridScene);

        var hudCtrl = FindInScene<FormationInfoHUDController>(setupGridScene);
        if (hudCtrl == null) return;

        if (boundFormationHud != hudCtrl)
        {
            UnbindFormationHud();
            boundFormationHud = hudCtrl;
            boundFormationHud.OnFormationSaved += HandleFormationSaved;
        }

        hudCtrl.AutoBindReferences();

        if (hudCtrl.AutoDeployButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(hudCtrl.AutoDeployButton, "SetupGrid.AutoDeployButton");
        }
        if (hudCtrl.SaveFormationButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(hudCtrl.SaveFormationButton, "SetupGrid.SaveButton");
        }
        if (hudCtrl.BackButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(hudCtrl.BackButton, "SetupGrid.BackButton");
        }
    }

    private void HandleSetupGridCardsRendered()
    {
        if (lastSetupGridScene.isLoaded)
        {
            RegisterSetupGridIrinaCard(lastSetupGridScene);
        }
        else
        {
            Scene setupScene = SceneManager.GetSceneByName(SCENE_SETUP_GRID);
            if (setupScene.isLoaded) RegisterSetupGridIrinaCard(setupScene);
        }
    }

    private void HandleSetupGridFormationChanged()
    {
        if (lastSetupGridScene.isLoaded)
        {
            RegisterSetupGridIrinaCard(lastSetupGridScene);
        }
    }

    private static void RegisterSetupGridIrinaCard(Scene setupGridScene)
    {
        if (!setupGridScene.isLoaded) return;
        GridHeroCard[] cards = FindObjectsByType<GridHeroCard>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < cards.Length; i++)
        {
            GridHeroCard card = cards[i];
            if (card == null || card.gameObject.scene != setupGridScene || !card.gameObject.activeInHierarchy) continue;

            string id = card.HeroId;
            if (string.Equals(id, "hero_irina", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(id, "irina", StringComparison.OrdinalIgnoreCase))
            {
                TutorialTargetRegistry.EnsureTarget(card, "SetupGrid.IrinaCard");
            }
            else if (string.Equals(id, "hero_ayu", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(id, "ayu", StringComparison.OrdinalIgnoreCase))
            {
                TutorialTargetRegistry.EnsureTarget(card, "SetupGrid.AyuCard");
            }
        }
    }

    private void HandleHeroSummonedFromShard(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return;
        string clean = heroId.Trim().ToLowerInvariant();
        if (clean == "hero_irina" || clean == "irina")
        {
            TutorialService.Instance.NotifyEvent("tutorial_irina_crafted");
        }
    }

    private void HandleHeroPlacedInSlot(string heroId, int row, int col)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return;
        string clean = heroId.Trim().ToLowerInvariant();
        if ((clean == "hero_irina" || clean == "irina") && row == 2 && col == 1)
        {
            TutorialService.Instance.NotifyEvent("tutorial_irina_deployed_slot_7");
        }
        else if ((clean == "hero_ayu" || clean == "ayu") && row >= 0 && col >= 0)
        {
            TutorialService.Instance.NotifyEvent("tutorial_ayu_deployed");
        }
    }

    private void RegisterEquipmentPanelTargets(EquipmentPanelView equipView)
    {
        if (equipView == null) return;
        equipView.AutoFindReferences();

        if (equipView.CloseButton != null)
        {
            TutorialTargetRegistry.EnsureTarget(equipView.CloseButton, "Equipment.CloseButton");
        }

        var ayuBtn = equipView.GetHeroButton("hero_ayu");
        if (ayuBtn != null)
        {
            TutorialTargetRegistry.EnsureTarget(ayuBtn, "Equipment.AyuCard");
        }

        var targetItemBtn = equipView.GetPreferredEquipmentButton("hero_ayu");
        if (targetItemBtn != null)
        {
            TutorialTargetRegistry.EnsureTarget(targetItemBtn, "Equipment.TargetItemSlot");
        }

        if (equipView.DetailPopup != null)
        {
            if (equipView.DetailPopup.EquipOrUnequipButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(equipView.DetailPopup.EquipOrUnequipButton, "Equipment.DetailEquipButton");
            }
            if (equipView.DetailPopup.OpenEnhanceButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(equipView.DetailPopup.OpenEnhanceButton, "Equipment.DetailEnhanceButton");
            }
        }

        if (equipView.EnhancePanel != null)
        {
            if (equipView.EnhancePanel.Enhance1Button != null)
            {
                TutorialTargetRegistry.EnsureTarget(equipView.EnhancePanel.Enhance1Button, "Equipment.Enhance1Button");
            }
            if (equipView.EnhancePanel.BackButton != null)
            {
                TutorialTargetRegistry.EnsureTarget(equipView.EnhancePanel.BackButton, "Equipment.EnhanceBackButton");
            }
        }
    }

    private void HandleEquipmentHeroesPopulated()
    {
        if (boundEquipmentPanelView != null) RegisterEquipmentPanelTargets(boundEquipmentPanelView);
    }

    private void HandleEquipmentItemsPopulated()
    {
        if (boundEquipmentPanelView != null) RegisterEquipmentPanelTargets(boundEquipmentPanelView);
    }

    private void HandleEquipmentPopupShown(EquipmentDisplayData _)
    {
        if (boundEquipmentPanelView != null) RegisterEquipmentPanelTargets(boundEquipmentPanelView);
    }

    private void HandleEquipmentEnhancePanelOpened()
    {
        if (boundEquipmentPanelView != null) RegisterEquipmentPanelTargets(boundEquipmentPanelView);
    }

    private void HandleEquipmentEquipped(string heroId, string _)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return;
        string clean = heroId.Trim().ToLowerInvariant();
        if (clean == "hero_ayu" || clean == "ayu")
        {
            TutorialService.Instance.NotifyEvent("tutorial_ayu_equipped");
        }
    }

    private void HandleEquipmentEnhanced(string _, int newLevel)
    {
        if (newLevel >= 1)
        {
            TutorialService.Instance.NotifyEvent("tutorial_equipment_enhanced");
        }
    }

    private void HandleExpItemSelected(string itemId)
    {
        if (string.Equals(itemId, "item_02", StringComparison.OrdinalIgnoreCase))
        {
            TutorialTargetRegistry.NotifyTargetClicked("HeroLevelUp.Exp2Button");
        }
    }

    private void HandleLevelUpSuccessPopupShown(HeroLevelUpResult _)
    {
        if (boundHeroLevelUpView != null)
        {
            RegisterHeroLevelUpTargets(boundHeroLevelUpView);
        }
        TutorialService.Instance.NotifyEvent("tutorial_hero_levelup_popup_shown");
    }

    private void HandleFormationSaved()
    {
        TutorialService.Instance.NotifyEvent("formation_saved");
    }

    // =========================================================================
    // CLEANUP & HELPERS
    // =========================================================================

    private void UnbindAll()
    {
        UnbindLobbyController();
        UnbindLobbyView();
        UnbindSelectBattleView();
        UnbindStoryPanelView();
        UnbindInventoryView();
        UnbindHeroRosterView();
        UnbindEquipmentPanelView();
        boundHeroLevelUpView = null;
        UnbindCombatController();
        UnbindBattleResultController();
        UnbindBattleResultView();
        UnbindGachaView();
        UnbindGachaController();
        UnbindFormationHud();
        UnbindFormationGrid();
    }

    private void UnbindInventoryView()
    {
        if (boundInventoryView != null)
        {
            boundInventoryView.OnItemsRendered -= HandleInventoryItemsRendered;
            boundInventoryView = null;
        }
    }

    private void UnbindHeroRosterView()
    {
        if (boundHeroRosterView != null)
        {
            boundHeroRosterView.OnCardsPopulated -= HandleHeroRosterCardsPopulated;
            boundHeroRosterView = null;
        }
    }

    private void UnbindEquipmentPanelView()
    {
        if (boundEquipmentPanelView != null)
        {
            boundEquipmentPanelView.OnHeroesPopulated -= HandleEquipmentHeroesPopulated;
            boundEquipmentPanelView.OnEquipmentsPopulated -= HandleEquipmentItemsPopulated;
            boundEquipmentPanelView = null;
        }
    }

    private void UnbindFormationGrid()
    {
        if (boundFormationGrid != null)
        {
            boundFormationGrid.OnFormationChanged -= HandleSetupGridFormationChanged;
            boundFormationGrid = null;
        }
    }

    private void UnbindLobbyController()
    {
        if (boundLobbyController != null)
        {
            boundLobbyController.OnSubPanelOpened -= HandleLobbySubPanelOpened;
            boundLobbyController = null;
        }
    }

    private void UnbindLobbyView()
    {
        if (boundLobbyView != null)
        {
            boundLobbyView.OnGoToBattleRequested -= HandleLobbyGoToBattleRequested;
            boundLobbyView = null;
        }
    }

    private void UnbindSelectBattleView()
    {
        if (boundSelectBattleView != null)
        {
            boundSelectBattleView.OnStoryModeClicked -= HandleSelectBattleStoryClicked;
            boundSelectBattleView = null;
        }
    }

    private void UnbindStoryPanelView()
    {
        if (boundStoryPanelView != null)
        {
            boundStoryPanelView.OnEnterStageClicked -= HandleStoryEnterStageClicked;
            boundStoryPanelView.OnQuickFormationClicked -= HandleStoryQuickFormationClicked;
            boundStoryPanelView.OnQuickHeroClicked -= HandleStoryQuickHeroClicked;
            boundStoryPanelView.OnQuickEquipmentClicked -= HandleStoryQuickEquipmentClicked;
            boundStoryPanelView.OnQuickInventoryClicked -= HandleStoryQuickInventoryClicked;
            boundStoryPanelView = null;
        }
    }

    private void UnbindCombatController()
    {
        if (boundCombatController != null)
        {
            boundCombatController.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
            boundCombatController.OnBattleStarted -= HandleBattleStarted;
            boundCombatController.OnAllyTurnWaitingForInput -= HandleBattleAllyTurnWaiting;
            boundCombatController.OnPlayerSkillSubmitted -= HandleBattlePlayerSkillSubmitted;
            boundCombatController.OnTurnFinished -= HandleBattleTurnFinished;
            boundCombatController.OnTurnVisualCompleted -= HandleBattleTurnVisualCompleted;
            boundCombatController.OnUltimateRequested -= HandleBattleUltimateRequested;
            boundCombatController = null;
        }
    }

    private void UnbindBattleResultController()
    {
        if (boundBattleResultController != null)
        {
            boundBattleResultController.OnCampaignVictoryShown -= HandleCampaignVictoryShown;
            boundBattleResultController = null;
        }
    }

    private void UnbindBattleResultView()
    {
        if (boundBattleResultView != null)
        {
            boundBattleResultView.OnHomeClicked -= HandleBattleResultHomeClicked;
            boundBattleResultView = null;
        }
    }

    private void UnbindGachaView()
    {
        if (boundGachaView != null)
        {
            boundGachaView.OnRewardPanelConfirmed -= HandleGachaRewardClosed;
            boundGachaView.OnRewardPanelShown -= HandleGachaRewardShown;
            boundGachaView = null;
        }
    }

    private void UnbindGachaController()
    {
        if (boundGachaController != null)
        {
            boundGachaController.OnRollFailed -= HandleGachaRollFailed;
            boundGachaController = null;
        }
    }

    private void UnbindFormationHud()
    {
        if (boundFormationHud != null)
        {
            boundFormationHud.OnFormationSaved -= HandleFormationSaved;
            boundFormationHud = null;
        }
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        if (!scene.isLoaded) return null;

        T[] candidates = FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < candidates.Length; i++)
        {
            if (candidates[i] != null && candidates[i].gameObject.scene == scene)
            {
                return candidates[i];
            }
        }

        return null;
    }
}
