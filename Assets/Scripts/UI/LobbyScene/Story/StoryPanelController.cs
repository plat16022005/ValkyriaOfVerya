using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [Controller] Điều phối riêng cho Bảng Chiến Dịch Cốt Truyện (<c>PanelStory</c>) theo chuẩn MVC 5 lớp:
/// - Gắn trực tiếp trên <c>PanelStory</c>, độc lập hoàn toàn với bảng chọn chế độ <c>PanelSelectBattle</c>.
/// - Kết nối <see cref="StoryPanelView"/> với <see cref="CampaignService"/> và <see cref="PlayerDataManager"/>.
/// - Xử lý chọn Ải (<c>1-1</c> đến <c>1-5</c>), nhận Rương mốc sao tự do theo <see cref="CampaignChapterSO"/>,
///   trừ 5 Năng lượng khi bấm <c>VÀO ẢI</c> và chuyển sang <c>BattleScene</c>.
/// </summary>
public class StoryPanelController : MonoBehaviour
{
    [Tooltip("View hiển thị giao diện PanelStory (để trống sẽ tự tìm trên cùng GameObject).")]
    [SerializeField] private StoryPanelView view;

    private int currentChapterNumber = 1;
    private int currentStageIndex = 0;
    private bool hasInitializedSelection = false;
    private bool isPlayingPreBattleDialogue = false;

    public event Action OnBackToSelectBattleRequested;
    public event Action OnOpenHeroPanelRequested;
    public event Action OnOpenEquipmentPanelRequested;
    public event Action OnOpenInventoryPanelRequested;
    public event Action OnOpenSetupGridRequested;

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
        isPlayingPreBattleDialogue = false;

        if (!hasInitializedSelection)
        {
            hasInitializedSelection = true;
            SelectHighestUnlockedStageInCurrentChapter();
        }
        RefreshAll();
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
            view = GetComponent<StoryPanelView>() ?? gameObject.AddComponent<StoryPanelView>();
        }
        view.AutoFindReferences();
        view.BindUIEvents();
    }

    private void BindViewEvents()
    {
        if (view == null) return;
        UnbindViewEvents();

        view.OnStageNodeSelected += HandleStageNodeSelected;
        view.OnEnterStageClicked += HandleEnterStageClicked;
        view.OnChestMilestoneClicked += HandleChestMilestoneClicked;
        view.OnBackClicked += HandleBackClicked;
        view.OnQuickHeroClicked += HandleQuickHeroClicked;
        view.OnQuickEquipmentClicked += HandleQuickEquipmentClicked;
        view.OnQuickInventoryClicked += HandleQuickInventoryClicked;
        view.OnQuickFormationClicked += HandleQuickFormationClicked;
    }

    private void UnbindViewEvents()
    {
        if (view == null) return;

        view.OnStageNodeSelected -= HandleStageNodeSelected;
        view.OnEnterStageClicked -= HandleEnterStageClicked;
        view.OnChestMilestoneClicked -= HandleChestMilestoneClicked;
        view.OnBackClicked -= HandleBackClicked;
        view.OnQuickHeroClicked -= HandleQuickHeroClicked;
        view.OnQuickEquipmentClicked -= HandleQuickEquipmentClicked;
        view.OnQuickInventoryClicked -= HandleQuickInventoryClicked;
        view.OnQuickFormationClicked -= HandleQuickFormationClicked;
    }

    private void SubscribeServiceEvents()
    {
        CampaignService.Instance.OnCampaignStateChanged -= RefreshAll;
        CampaignService.Instance.OnCampaignStateChanged += RefreshAll;

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnProgressUpdated -= HandleProgressUpdated;
            PlayerDataManager.Instance.OnProgressUpdated += HandleProgressUpdated;
            PlayerDataManager.Instance.OnWalletUpdated -= HandleWalletUpdated;
            PlayerDataManager.Instance.OnWalletUpdated += HandleWalletUpdated;
            PlayerDataManager.Instance.OnProfileUpdated -= HandleProfileUpdated;
            PlayerDataManager.Instance.OnProfileUpdated += HandleProfileUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated += HandleHeroesUpdated;
            PlayerDataManager.Instance.OnFormationUpdated -= HandleFormationUpdated;
            PlayerDataManager.Instance.OnFormationUpdated += HandleFormationUpdated;
        }
    }

    private void UnsubscribeServiceEvents()
    {
        CampaignService.Instance.OnCampaignStateChanged -= RefreshAll;

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnProgressUpdated -= HandleProgressUpdated;
            PlayerDataManager.Instance.OnWalletUpdated -= HandleWalletUpdated;
            PlayerDataManager.Instance.OnProfileUpdated -= HandleProfileUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnFormationUpdated -= HandleFormationUpdated;
        }
    }

    private void HandleProgressUpdated(PlayerProgressDocument _) => RefreshAll();
    private void HandleWalletUpdated(PlayerWalletDocument _) => RefreshAll();
    private void HandleProfileUpdated(PlayerProfileDocument _) => RefreshAll();
    private void HandleHeroesUpdated(PlayerHeroesDocument _) => RefreshAll();
    private void HandleFormationUpdated(PlayerFormationDocument _) => RefreshAll();

    public void OpenStoryPanel(int chapterNumber = 1, string preferredStageId = null)
    {
        EnsureView();
        view?.CloseAllChestDetailPopups();
        currentChapterNumber = Mathf.Max(1, chapterNumber);
        hasInitializedSelection = true;
        SelectStageOrHighestUnlocked(preferredStageId);
        gameObject.SetActive(true);
        RefreshAll();
    }

    public void CloseStoryPanel()
    {
        isPlayingPreBattleDialogue = false;
        view?.CloseAllChestDetailPopups();
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    private void SelectStageOrHighestUnlocked(string preferredStageId)
    {
        if (!string.IsNullOrWhiteSpace(preferredStageId))
        {
            string normalized = CampaignDatabaseSO.NormalizeStageId(preferredStageId);
            var chapter = CampaignService.Instance.GetChapter(currentChapterNumber)
                       ?? CampaignService.Instance.GetChapter(1);
            if (chapter != null && chapter.Stages != null)
            {
                for (int i = 0; i < chapter.Stages.Count; i++)
                {
                    var st = chapter.Stages[i];
                    if (st != null &&
                        string.Equals(CampaignDatabaseSO.NormalizeStageId(st.stageId), normalized, StringComparison.OrdinalIgnoreCase) &&
                        CampaignService.Instance.IsStageUnlocked(st.stageId))
                    {
                        currentStageIndex = i;
                        return;
                    }
                }
            }
        }

        SelectHighestUnlockedStageInCurrentChapter();
    }

    private void SelectHighestUnlockedStageInCurrentChapter()
    {
        var chapter = CampaignService.Instance.GetChapter(currentChapterNumber)
                   ?? CampaignService.Instance.GetChapter(1);
        if (chapter != null && chapter.Stages != null && chapter.Stages.Count > 0)
        {
            int bestIdx = 0;
            for (int i = 0; i < chapter.Stages.Count; i++)
            {
                var st = chapter.Stages[i];
                if (st != null && CampaignService.Instance.IsStageUnlocked(st.stageId))
                {
                    bestIdx = i;
                }
            }
            currentStageIndex = bestIdx;
        }
        else
        {
            currentStageIndex = 0;
        }
    }

    public void RefreshAll()
    {
        if (view == null) return;

        var chapter = CampaignService.Instance.GetChapter(currentChapterNumber)
                   ?? CampaignService.Instance.GetChapter(1);
        if (chapter == null) return;

        var stages = chapter.Stages;
        if (stages != null && stages.Count > 0)
        {
            currentStageIndex = Mathf.Clamp(currentStageIndex, 0, stages.Count - 1);
        }
        else
        {
            currentStageIndex = 0;
        }

        view.RenderChapterHeader(chapter);

        view.RenderStageNodes(
            stages,
            currentStageIndex,
            stageId => CampaignService.Instance.IsStageUnlocked(stageId),
            stageId => CampaignService.Instance.GetStageStars(stageId));

        var selectedStage = chapter.GetStageByIndex(currentStageIndex);
        if (selectedStage != null)
        {
            bool stageUnlocked = CampaignService.Instance.IsStageUnlocked(selectedStage.stageId);
            int earnedStars = CampaignService.Instance.GetStageStars(selectedStage.stageId);
            long teamCp = PlayerDataManager.Instance != null
                ? PlayerDataManager.Instance.CalculateActiveTeamCombatPower()
                : 0L;
            var rewardDisplayItems = CampaignService.Instance.BuildStageRewardDisplayItems(selectedStage);

            view.RenderStageDetail(
                selectedStage,
                stageUnlocked,
                earnedStars,
                teamCp,
                rewardDisplayItems,
                CampaignService.Instance.IsBusy);
        }

        int chapterEarnedStars = CampaignService.Instance.GetChapterEarnedStars(chapter);
        int chapterMaxStars = chapter.MaxPossibleStars;
        float sliderNormalized = CampaignService.Instance.CalculateChapterSliderNormalizedValue(chapter);
        var chestDisplayItems = CampaignService.Instance.BuildChapterChestDisplayItems(chapter);

        view.RenderChapterStarProgressAndChests(
            chapterEarnedStars,
            chapterMaxStars,
            sliderNormalized,
            chestDisplayItems);
    }

    private void HandleStageNodeSelected(int stageIndex)
    {
        var chapter = CampaignService.Instance.GetChapter(currentChapterNumber);
        if (chapter == null || chapter.Stages == null || stageIndex < 0 || stageIndex >= chapter.Stages.Count)
        {
            return;
        }

        currentStageIndex = stageIndex;
        view?.CloseAllChestDetailPopups();
        RefreshAll();
    }

    private void HandleEnterStageClicked()
    {
        if (isPlayingPreBattleDialogue) return;

        var chapter = CampaignService.Instance.GetChapter(currentChapterNumber);
        var stage = chapter != null ? chapter.GetStageByIndex(currentStageIndex) : null;
        if (stage == null) return;

        bool isStageClearedBefore = CampaignService.Instance.IsStageCleared(stage.stageId);
        RefreshAll();

        CampaignService.Instance.EnterStageBattle(
            currentChapterNumber,
            stage,
            onReadyToLoadBattle: () =>
            {
                if (stage.ShouldPlayPreBattleDialogue(isStageClearedBefore))
                {
                    isPlayingPreBattleDialogue = true;
                    DialogueController.EnsureInstance().Play(stage.preBattleDialogue, () =>
                    {
                        isPlayingPreBattleDialogue = false;
                        BattleLoadingPreloadService.Instance.EnterBattleWithLoading("BattleScene");
                    });
                }
                else
                {
                    BattleLoadingPreloadService.Instance.EnterBattleWithLoading("BattleScene");
                }
            },
            onFailure: err =>
            {
                isPlayingPreBattleDialogue = false;
                Debug.LogWarning($"[StoryPanelController] Không thể vào ải {stage.stageId}: {err}");
                RefreshAll();
            });
    }

    private void HandleChestMilestoneClicked(int chestIndex)
    {
        var chapter = CampaignService.Instance.GetChapter(currentChapterNumber);
        if (chapter == null) return;

        CampaignService.Instance.ClaimChapterChest(
            chapter,
            chestIndex,
            onSuccess: outcome =>
            {
                if (outcome != null && outcome.GrantedRewards != null && outcome.GrantedRewards.HasAnyReward)
                {
                    RewardToastPopup.ShowRewardsBundle(outcome.GrantedRewards);
                }

                string summary = CampaignService.BuildGrantedRewardSummary(outcome?.GrantedRewards);
                Debug.Log($"[StoryPanelController] Nhận thưởng rương mốc sao thành công: {summary}");
                RefreshAll();
            },
            onFailure: infoOrErr =>
            {
                Debug.Log($"[StoryPanelController] Thông tin rương mốc sao: {infoOrErr}");
                RefreshAll();
            });
    }

    private void HandleBackClicked()
    {
        CloseStoryPanel();
        OnBackToSelectBattleRequested?.Invoke();
    }

    private void HandleQuickHeroClicked()
    {
        OnOpenHeroPanelRequested?.Invoke();
    }

    private void HandleQuickEquipmentClicked()
    {
        OnOpenEquipmentPanelRequested?.Invoke();
    }

    private void HandleQuickInventoryClicked()
    {
        OnOpenInventoryPanelRequested?.Invoke();
    }

    private void HandleQuickFormationClicked()
    {
        OnOpenSetupGridRequested?.Invoke();
    }
}
