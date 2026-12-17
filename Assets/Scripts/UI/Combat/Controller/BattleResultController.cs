using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [Controller] Điều phối toàn bộ luồng Kết Quả Trận Đấu (<c>PanelVictory</c> và <c>PanelDefeat</c>) trên <c>BattleScene</c> theo chuẩn MVC 5 lớp:
/// <para>
/// - Lắng nghe <see cref="CombatBattleController.OnBattleStarted"/> và <see cref="CombatBattleController.OnBattleEnded"/>.
/// - Mặc định ẩn cả <c>PanelVictory</c> và <c>PanelDefeat</c> ngay khi vào trận đấu.
/// - Khi trận đấu kết thúc:
///   1. Tính số Sao đạt được (1..3 Sao) dựa trên số hiệp đấu (<c>totalRounds</c>) và số đồng minh tử trận (<c>fallenAllies</c>).
///   2. Gọi <see cref="CampaignService.HandleBattleCompleted"/> để đồng bộ kết quả và nhận thưởng từ Firebase Cloud Function (<c>claimBattleReward</c>).
///   3. Hiển thị <c>PanelVictory</c> (kèm Sao, Danh sách phần thưởng <c>RewardBattle</c>, Level &amp; thanh EXP) hoặc <c>PanelDefeat</c>.
/// - Xử lý 3 nút hành động của người chơi trên bảng kết quả:
///   + <b>Về Sảnh (Home)</b>: Quay về <c>LobbyScene</c> và tự động mở lại bảng Chiến dịch (<c>PanelStory</c>) ở đúng Chương vừa đánh.
///   + <b>Đánh Lại / Thử Lại (Replay)</b>: Gọi <see cref="CampaignService.EnterStageBattle"/> kiểm tra/trừ Năng lượng và khởi tạo lại trận đấu ngay tại chỗ.
///   + <b>Ải Tiếp Theo (Next Stage)</b>: Tự động tìm ải kế tiếp trong <see cref="CampaignDatabaseSO"/>, gọi <see cref="CampaignService.EnterStageBattle"/> và bắt đầu trận đấu của ải mới.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class BattleResultController : MonoBehaviour
{
    public static BattleResultController Instance { get; private set; }

    [Header("── Tham Chiếu View & Battle Controller ──────────")]
    [Tooltip("View quản lý hiển thị PanelVictory và PanelDefeat (Tự tìm/gắn nếu để trống)")]
    [SerializeField] private BattleResultPanelView view;

    [Tooltip("Thời gian chờ sau đòn kết liễu trước khi mở bảng Victory/Defeat (giây)")]
    [Range(0.1f, 3.0f)]
    [SerializeField] private float resultShowDelaySeconds = 0.85f;

    private int activeChapterNumber = 1;
    private string activeStageId = "1-1";
    private CampaignStageConfig activeStageConfig;
    private bool wasStageClearedBeforeBattle;
    private bool activeIsArenaMatch;
    private ArenaPlayerEntry activeArenaTargetEntry;
    private string pendingArenaRankText = "";
    private List<CampaignRewardDisplayItem> pendingArenaRewards = new List<CampaignRewardDisplayItem>();

    private bool hasHandledCurrentBattleEnd;
    private bool isNavigatingOrRequestingStage;
    private bool hasConfirmedServerVictory;
    private int confirmedServerStars;
    private List<CampaignRewardDisplayItem> confirmedServerRewards;
    private Coroutine showResultCoroutine;

    public bool IsResultPanelOpen => view != null && view.IsResultVisible;
    public string ActiveStageId => activeStageId;

    public event Action OnCampaignVictoryShown;

    private void Awake()
    {
        Instance = this;
        EnsureView();
        BindViewEvents();
        view?.HideAllResultPanels(restoreCombatHud: false);
    }

    private void Start()
    {
        EnsureView();
        BindViewEvents();
        view?.HideAllResultPanels(restoreCombatHud: false);

        CaptureCurrentStageContext();
        ConnectToBattleController(CombatBattleController.Instance);
    }

    private void OnEnable()
    {
        EnsureView();
        BindViewEvents();
        ConnectToBattleController(CombatBattleController.Instance);
    }

    private void OnDisable()
    {
        UnbindViewEvents();
    }

    private void OnDestroy()
    {
        UnbindViewEvents();
        DisconnectFromBattleController(CombatBattleController.Instance);

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void EnsureView()
    {
        if (view == null)
        {
            view = GetComponent<BattleResultPanelView>()
                ?? FindFirstObjectByType<BattleResultPanelView>(FindObjectsInactive.Include);
        }

        if (view == null)
        {
            view = gameObject.AddComponent<BattleResultPanelView>();
        }

        view.AutoFindReferences();
    }

    private void BindViewEvents()
    {
        if (view == null) return;
        UnbindViewEvents();

        view.OnHomeClicked += HandleHomeClicked;
        view.OnReplayClicked += HandleReplayClicked;
        view.OnNextStageClicked += HandleNextStageClicked;
    }

    private void UnbindViewEvents()
    {
        if (view == null) return;

        view.OnHomeClicked -= HandleHomeClicked;
        view.OnReplayClicked -= HandleReplayClicked;
        view.OnNextStageClicked -= HandleNextStageClicked;
    }

    public void ConnectToBattleController(CombatBattleController battleCtrl)
    {
        if (battleCtrl == null) return;

        battleCtrl.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
        battleCtrl.OnBattlefieldPrepared += HandleBattlefieldPrepared;

        battleCtrl.OnBattleStarted -= HandleBattleStarted;
        battleCtrl.OnBattleStarted += HandleBattleStarted;

        battleCtrl.OnBattleEnded -= HandleBattleEnded;
        battleCtrl.OnBattleEnded += HandleBattleEnded;
    }

    private void DisconnectFromBattleController(CombatBattleController battleCtrl)
    {
        if (battleCtrl == null) return;

        battleCtrl.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
        battleCtrl.OnBattleStarted -= HandleBattleStarted;
        battleCtrl.OnBattleEnded -= HandleBattleEnded;
    }

    // ── GHI NHẬN NGỮ CẢNH ẢI CHIẾN DỊCH HIỆN TẠI ────────────────────────────

    private void CaptureCurrentStageContext()
    {
        activeIsArenaMatch = ArenaBattleContext.HasActiveArenaMatch;
        if (activeIsArenaMatch && ArenaBattleContext.Opponent != null)
        {
            var opp = ArenaBattleContext.Opponent;
            activeArenaTargetEntry = new ArenaPlayerEntry
            {
                UserId = opp.UserId,
                InGameName = opp.InGameName,
                Level = opp.Level,
                AvatarHeroId = opp.AvatarHeroId,
                Rank = opp.Rank,
                ArenaCombatPower = opp.ArenaCombatPower,
                ArenaTeam = opp.ArenaTeam != null ? new List<FormationSlotData>(opp.ArenaTeam) : new List<FormationSlotData>(),
            };
            return;
        }

        activeArenaTargetEntry = null;

        if (CampaignBattleContext.HasActiveCampaignStage && CampaignBattleContext.ActiveStageConfig != null)
        {
            activeChapterNumber = Mathf.Max(1, CampaignBattleContext.ActiveChapterNumber);
            activeStageConfig = CampaignBattleContext.ActiveStageConfig;
            activeStageId = CampaignDatabaseSO.NormalizeStageId(activeStageConfig.stageId);
        }
        else
        {
            string candidateId = !string.IsNullOrWhiteSpace(CampaignBattleContext.ActiveStageId)
                ? CampaignBattleContext.ActiveStageId
                : (!string.IsNullOrWhiteSpace(CampaignBattleContext.ReturnStageId)
                    ? CampaignBattleContext.ReturnStageId
                    : "1-1");

            activeStageId = CampaignDatabaseSO.NormalizeStageId(candidateId);
            activeStageConfig = CampaignDatabaseSO.Instance.FindStage(activeStageId, out var ownerChapter);
            activeChapterNumber = ownerChapter != null
                ? ownerChapter.ChapterNumber
                : Mathf.Max(1, CampaignBattleContext.ActiveChapterNumber);
        }

        wasStageClearedBeforeBattle = CampaignService.Instance.IsStageCleared(activeStageId);
    }

    private void HandleBattlefieldPrepared()
    {
        hasHandledCurrentBattleEnd = false;
        isNavigatingOrRequestingStage = false;
        ResetConfirmedServerVictory();

        if (showResultCoroutine != null)
        {
            StopCoroutine(showResultCoroutine);
            showResultCoroutine = null;
        }

        CaptureCurrentStageContext();
        view?.HideAllResultPanels(restoreCombatHud: true);
    }

    private void HandleBattleStarted()
    {
        hasHandledCurrentBattleEnd = false;
        isNavigatingOrRequestingStage = false;
        ResetConfirmedServerVictory();
        CaptureCurrentStageContext();
        view?.HideAllResultPanels(restoreCombatHud: true);
    }

    // ── XỬ LÝ KHI TRẬN ĐẤU KẾT THÚC (VICTORY / DEFEAT) ──────────────────────

    private void HandleBattleEnded(BattleState finalState)
    {
        if (hasHandledCurrentBattleEnd) return;
        if (finalState != BattleState.Victory && finalState != BattleState.Defeat) return;

        hasHandledCurrentBattleEnd = true;
        bool isVictory = (finalState == BattleState.Victory);

        var battleCtrl = CombatBattleController.Instance;
        int totalRounds = battleCtrl != null && battleCtrl.BattleManager != null && battleCtrl.BattleManager.TurnQueue != null
            ? Mathf.Max(1, battleCtrl.BattleManager.TurnQueue.CurrentRoundNumber)
            : 1;

        int fallenAllies = 0;
        if (battleCtrl != null && battleCtrl.Allies != null)
        {
            for (int i = 0; i < battleCtrl.Allies.Count; i++)
            {
                if (battleCtrl.Allies[i] != null && battleCtrl.Allies[i].IsDead)
                {
                    fallenAllies++;
                }
            }
        }

        if (activeIsArenaMatch)
        {
            int previewOldRank = Mathf.Max(1, ArenaBattleContext.MyInitialRank);
            int oppRank = ArenaBattleContext.Opponent != null
                ? Mathf.Max(1, ArenaBattleContext.Opponent.Rank)
                : previewOldRank;
            int previewNewRank = isVictory ? Mathf.Min(previewOldRank, oppRank) : previewOldRank;

            pendingArenaRankText = FormatArenaRankText(isVictory, previewOldRank, previewNewRank);
            pendingArenaRewards = isVictory
                ? BuildArenaVictoryRewards(ArenaService.ArenaVictoryGoldReward)
                : new List<CampaignRewardDisplayItem>();

            ArenaService.Instance.CompleteArenaBattle(
                isVictory,
                onCompleted: outcome =>
                {
                    int finalOldRank = outcome != null && outcome.OldRank > 0
                        ? outcome.OldRank
                        : previewOldRank;
                    int finalNewRank = outcome != null && outcome.NewRank > 0
                        ? outcome.NewRank
                        : previewNewRank;
                    long finalGold = isVictory
                        ? (outcome != null && outcome.GoldReward > 0
                            ? outcome.GoldReward
                            : ArenaService.ArenaVictoryGoldReward)
                        : 0L;

                    pendingArenaRankText = FormatArenaRankText(isVictory, finalOldRank, finalNewRank);
                    pendingArenaRewards = isVictory
                        ? BuildArenaVictoryRewards(finalGold)
                        : new List<CampaignRewardDisplayItem>();

                    if (outcome != null && outcome.Success && outcome.RankClimbed)
                    {
                        ArenaBattleContext.LastArenaSummaryMessage =
                            $"Chúc mừng! Bạn đã thắng và lên Hạng {outcome.NewRank} (từ Hạng {outcome.OldRank})!";
                    }
                    else if (isVictory)
                    {
                        ArenaBattleContext.LastArenaSummaryMessage =
                            $"Chiến thắng Đấu trường! Bạn giữ vững Hạng {finalNewRank}.";
                    }

                    if (view != null && view.IsResultVisible)
                    {
                        if (isVictory)
                        {
                            view.UpdateArenaVictoryServerData(pendingArenaRankText, pendingArenaRewards);
                        }
                        else
                        {
                            view.UpdateArenaDefeatServerData(pendingArenaRankText);
                        }
                    }
                });

            if (showResultCoroutine != null)
            {
                StopCoroutine(showResultCoroutine);
            }
            showResultCoroutine = StartCoroutine(
                ShowResultPanelAfterDelayRoutine(
                    isVictory,
                    0,
                    pendingArenaRewards,
                    canGoNextStage: false));
            return;
        }

        int earnedStars = 0;
        if (isVictory)
        {
            earnedStars = activeStageConfig != null
                ? activeStageConfig.CalculateEarnedStars(true, totalRounds, fallenAllies, out _)
                : 3;
        }

        List<CampaignRewardDisplayItem> previewRewards = isVictory
            ? BuildPreviewRewardsForVictory(activeStageConfig, earnedStars, !wasStageClearedBeforeBattle)
            : new List<CampaignRewardDisplayItem>();

        bool canGoNextStage = HasValidNextStage(activeStageId);

        // 1. Gửi kết quả lên Server qua CampaignService (claimBattleReward)
        CampaignService.Instance.HandleBattleCompleted(
            isVictory,
            totalRounds,
            fallenAllies,
            onCompleted: outcome =>
            {
                if (!isVictory || view == null) return;

                int finalStars = outcome != null && outcome.StarsWon > 0
                    ? Mathf.Clamp(outcome.StarsWon, 1, 3)
                    : earnedStars;

                List<CampaignRewardDisplayItem> confirmedRewards =
                    (outcome != null && outcome.GrantedRewards != null && outcome.GrantedRewards.HasAnyReward)
                        ? BuildDisplayRewardsFromServerOutcome(outcome.GrantedRewards)
                        : previewRewards;

                hasConfirmedServerVictory = true;
                confirmedServerStars = finalStars;
                confirmedServerRewards = confirmedRewards;

                if (view.IsResultVisible)
                {
                    GetPlayerLevelAndExp(out int lv, out float expNorm);
                    view.UpdateVictoryServerData(
                        finalStars,
                        lv,
                        expNorm,
                        confirmedRewards,
                        canGoNextStage);
                }
            });

        // 2. Hiển thị PanelVictory hoặc PanelDefeat sau nhịp trễ kết liễu
        if (showResultCoroutine != null)
        {
            StopCoroutine(showResultCoroutine);
        }
        showResultCoroutine = StartCoroutine(
            ShowResultPanelAfterDelayRoutine(isVictory, earnedStars, previewRewards, canGoNextStage));
    }

    private IEnumerator ShowResultPanelAfterDelayRoutine(
        bool isVictory,
        int earnedStars,
        List<CampaignRewardDisplayItem> rewardItems,
        bool canGoNextStage)
    {
        float delay = resultShowDelaySeconds;
        if ( delay > 0f )
        {
            yield return new WaitForSecondsRealtime(delay);
        }

        // Ẩn các hiệu ứng chỉ báo lượt / tổng sát thương còn sót trên sân
        if (TurnIndicatorManager.Instance != null)
        {
            TurnIndicatorManager.Instance.Hide(immediate: true);
        }

        if (PanelTotalDameUI.Instance != null)
        {
            PanelTotalDameUI.Instance.Hide();
        }

        if (CombatBattleController.Instance != null && CombatBattleController.Instance.SkillPanelUI != null)
        {
            CombatBattleController.Instance.SkillPanelUI.HandleTurnEnded();
        }

        EnsureView();

        if (activeIsArenaMatch)
        {
            if (isVictory)
            {
                view.ShowArenaVictory(pendingArenaRankText, pendingArenaRewards);
            }
            else
            {
                view.ShowArenaDefeat(pendingArenaRankText);
            }
        }
        else
        {
            if (isVictory)
            {
                if (activeStageConfig != null && activeStageConfig.ShouldPlayPostBattleDialogue(wasStageClearedBeforeBattle))
                {
                    showResultCoroutine = null;
                    DialogueController.EnsureInstance().Play(
                        activeStageConfig.postBattleDialogue,
                        () => ShowCampaignVictoryPanel(earnedStars, rewardItems, canGoNextStage));
                    yield break;
                }

                ShowCampaignVictoryPanel(earnedStars, rewardItems, canGoNextStage);
            }
            else
            {
                view.ShowDefeat();
            }
        }

        showResultCoroutine = null;
    }

    private void ShowCampaignVictoryPanel(
        int fallbackStars,
        List<CampaignRewardDisplayItem> fallbackRewards,
        bool canGoNextStage)
    {
        if (this == null || view == null) return;

        GetPlayerLevelAndExp(out int playerLevel, out float expNormalized);
        int finalStars = hasConfirmedServerVictory && confirmedServerStars > 0
            ? confirmedServerStars
            : fallbackStars;
        var finalRewards = hasConfirmedServerVictory && confirmedServerRewards != null
            ? confirmedServerRewards
            : fallbackRewards;

        view.ShowVictory(finalStars, playerLevel, expNormalized, finalRewards, canGoNextStage);
        OnCampaignVictoryShown?.Invoke();
    }

    private void ResetConfirmedServerVictory()
    {
        hasConfirmedServerVictory = false;
        confirmedServerStars = 0;
        confirmedServerRewards = null;
    }

    // ── XỬ LÝ 3 NÚT ĐIỀU HƯỚNG (VỀ SẢNH / ĐÁNH LẠI / ẢI TIẾP THEO) ──────────

    public void ExitBattleToLobbyFromPause()
    {
        HandleHomeClicked();
    }

    public void RequestReplayFromPause()
    {
        HandleReplayClicked();
    }

    private void HandleHomeClicked()
    {
        if (isNavigatingOrRequestingStage) return;
        isNavigatingOrRequestingStage = true;

        view?.SetButtonsInteractable(false);
        Time.timeScale = 1f;

        if (activeIsArenaMatch)
        {
            ArenaBattleContext.ReturnToArenaPanelOnLobbyLoad = true;
            CampaignBattleContext.ReturnToCampaignPanelOnLobbyLoad = false;
            ArenaBattleContext.ClearActiveArenaMatch();

            Debug.Log("🏠 [BattleResultController] Quay về LobbyScene (Mở lại Đấu trường)...");
            SceneManager.LoadScene("LobbyScene");
            return;
        }

        CampaignBattleContext.ReturnToCampaignPanelOnLobbyLoad = true;
        CampaignBattleContext.ReturnChapterNumber = Mathf.Max(1, activeChapterNumber);
        CampaignBattleContext.ReturnStageId = activeStageId;

        Debug.Log($"🏠 [BattleResultController] Quay về LobbyScene (Chương {activeChapterNumber}, Ải {activeStageId})...");
        SceneManager.LoadScene("LobbyScene");
    }

    private void HandleReplayClicked()
    {
        if (isNavigatingOrRequestingStage) return;

        if (activeIsArenaMatch)
        {
            if (activeArenaTargetEntry == null || ArenaService.Instance.RemainingAttempts <= 0)
            {
                HandleHomeClicked();
                return;
            }

            isNavigatingOrRequestingStage = true;
            view?.SetButtonsInteractable(false, false);

            ArenaService.Instance.ChallengePlayer(
                activeArenaTargetEntry,
                onReadyToEnterBattle: () =>
                {
                    isNavigatingOrRequestingStage = false;
                    RestartBattleInPlace(1, null);
                },
                onFailure: err =>
                {
                    isNavigatingOrRequestingStage = false;
                    Debug.LogWarning($"⚠️ [BattleResultController] Không thể tái đấu Đấu trường: {err}");
                    ArenaBattleContext.LastArenaSummaryMessage = err;
                    HandleHomeClicked();
                });
            return;
        }

        if (activeStageConfig == null)
        {
            activeStageConfig = CampaignDatabaseSO.Instance.FindStage(activeStageId, out var ownerCh);
            if (ownerCh != null) activeChapterNumber = ownerCh.ChapterNumber;
        }

        if (activeStageConfig == null)
        {
            RestartBattleInPlace(activeChapterNumber, null);
            return;
        }

        StartStageAndRestartBattle(activeChapterNumber, activeStageConfig);
    }

    private void HandleNextStageClicked()
    {
        if (isNavigatingOrRequestingStage) return;

        if (TutorialService.Instance.GetNextEligibleSequence("LobbyScene") != null)
        {
            Debug.Log("[BattleResultController] Có Tutorial chờ ở LobbyScene -> Quay về LobbyScene trước khi sang ải tiếp theo.");
            HandleHomeClicked();
            return;
        }

        string nextStageId = CampaignService.Instance.GetNextStageId(activeStageId);
        if (string.IsNullOrWhiteSpace(nextStageId) ||
            string.Equals(nextStageId, activeStageId, StringComparison.OrdinalIgnoreCase))
        {
            Debug.Log("[BattleResultController] Đã hoàn thành ải cuối cùng hiện có -> Quay về Sảnh Chiến dịch.");
            HandleHomeClicked();
            return;
        }

        var nextStageConfig = CampaignDatabaseSO.Instance.FindStage(nextStageId, out var nextChapter);
        if (nextStageConfig == null)
        {
            HandleHomeClicked();
            return;
        }

        int nextChapterNum = nextChapter != null ? nextChapter.ChapterNumber : activeChapterNumber;
        StartStageAndRestartBattle(nextChapterNum, nextStageConfig);
    }

    private void StartStageAndRestartBattle(int targetChapterNum, CampaignStageConfig targetStage)
    {
        if (targetStage == null) return;

        // Nếu đang test trực tiếp BattleScene trong Editor mà chưa đăng nhập Firebase Auth, cho phép khởi động lại ngay
        bool hasAuthenticatedUser =
            Firebase.Auth.FirebaseAuth.DefaultInstance != null &&
            Firebase.Auth.FirebaseAuth.DefaultInstance.CurrentUser != null;

        if (!hasAuthenticatedUser)
        {
            CampaignBattleContext.SetActiveStage(targetChapterNum, targetStage, energyDeducted: false);
            RestartBattleInPlace(targetChapterNum, targetStage);
            return;
        }

        bool isTargetCleared = CampaignService.Instance.IsStageCleared(targetStage.stageId);
        isNavigatingOrRequestingStage = true;
        view?.SetButtonsInteractable(false, HasValidNextStage(targetStage.stageId));

        CampaignService.Instance.EnterStageBattle(
            targetChapterNum,
            targetStage,
            onReadyToLoadBattle: () =>
            {
                if (targetStage.ShouldPlayPreBattleDialogue(isTargetCleared))
                {
                    view?.HideAllResultPanels(restoreCombatHud: false);
                    Time.timeScale = 1f;
                    DialogueController.EnsureInstance().Play(targetStage.preBattleDialogue, () =>
                    {
                        if (this == null) return;
                        isNavigatingOrRequestingStage = false;
                        RestartBattleInPlace(targetChapterNum, targetStage);
                    });
                }
                else
                {
                    isNavigatingOrRequestingStage = false;
                    RestartBattleInPlace(targetChapterNum, targetStage);
                }
            },
            onFailure: err =>
            {
                isNavigatingOrRequestingStage = false;
                Debug.LogWarning($"⚠️ [BattleResultController] Không thể vào ải {targetStage.stageId}: {err}");
                view?.SetButtonsInteractable(true, HasValidNextStage(activeStageId));
            });
    }

    private void RestartBattleInPlace(int chapterNum, CampaignStageConfig stageCfg)
    {
        activeChapterNumber = Mathf.Max(1, chapterNum);
        if (stageCfg != null)
        {
            activeStageConfig = stageCfg;
            activeStageId = CampaignDatabaseSO.NormalizeStageId(stageCfg.stageId);
            CampaignBattleContext.SetActiveStage(activeChapterNumber, activeStageConfig, energyDeducted: true);
        }

        wasStageClearedBeforeBattle = CampaignService.Instance.IsStageCleared(activeStageId);
        hasHandledCurrentBattleEnd = false;
        isNavigatingOrRequestingStage = false;
        ResetConfirmedServerVictory();

        view?.HideAllResultPanels(restoreCombatHud: true);

        if (PanelDameDetailUI.Instance != null)
        {
            PanelDameDetailUI.Instance.ClearStats();
        }

        ResetCombatControlButtonsForRestart();

        var battleCtrl = CombatBattleController.Instance;
        if (battleCtrl != null)
        {
            Time.timeScale = SpeedUpController.ResumeTimeScale;
            battleCtrl.SetupBattlefieldFromSavedFormation();
            battleCtrl.StartBattle();
            ResetCombatControlButtonsForRestart();
        }
        else
        {
            Time.timeScale = 1f;
            BattleLoadingPreloadService.Instance.EnterBattleWithLoading(SceneManager.GetActiveScene().name);
        }
    }

    private static void ResetCombatControlButtonsForRestart()
    {
        if (BattlePauseController.Instance != null)
        {
            BattlePauseController.Instance.ResetForNewBattle();
        }

        if (BattleSkipController.Instance != null)
        {
            BattleSkipController.Instance.ResetForNewBattle();
        }

        if (AutoBattleToggleController.Instance != null)
        {
            AutoBattleToggleController.Instance.ApplyInitialState();
        }
    }

    // ── TIỆN ÍCH DỰNG DỮ LIỆU HIỂN THỊ PHẦN THƯỞNG & LEVEL/EXP ───────────────

    private static bool HasValidNextStage(string currentStageId)
    {
        string cleanCurrent = CampaignDatabaseSO.NormalizeStageId(currentStageId);
        string nextId = CampaignService.Instance.GetNextStageId(cleanCurrent);
        if (string.IsNullOrWhiteSpace(nextId) ||
            string.Equals(nextId, cleanCurrent, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        return CampaignDatabaseSO.Instance.FindStage(nextId, out _) != null;
    }

    private static void GetPlayerLevelAndExp(out int level, out float expNormalized)
    {
        level = 1;
        expNormalized = 0.35f;

        var mgr = PlayerDataManager.Instance;
        if (mgr != null && mgr.Profile != null)
        {
            level = Mathf.Max(1, mgr.Profile.Level);
            long requiredExp = Mathf.Max(100, level * 1000);
            long currentExp = Math.Max(0L, mgr.Profile.Exp);
            expNormalized = currentExp > 0
                ? Mathf.Clamp01((float)currentExp / requiredExp)
                : 0.25f;
        }
    }

    private static List<CampaignRewardDisplayItem> BuildPreviewRewardsForVictory(
        CampaignStageConfig stage,
        int earnedStars,
        bool isFirstClear)
    {
        var result = new List<CampaignRewardDisplayItem>();

        if (stage != null && stage.rewards != null && stage.rewards.Count > 0)
        {
            for (int i = 0; i < stage.rewards.Count; i++)
            {
                var r = stage.rewards[i];
                if (r == null || r.quantity <= 0) continue;
                if (r.firstClearOnly && !isFirstClear) continue;

                result.Add(new CampaignRewardDisplayItem
                {
                    Kind = r.rewardKind,
                    ItemId = r.ResolvedItemId,
                    DisplayName = r.GetDisplayName(),
                    Quantity = r.quantity,
                    FirstClearOnly = r.firstClearOnly,
                    AlreadyClaimedFirstClear = false,
                    Icon = CampaignService.Instance.ResolveRewardIcon(r)
                });
            }
        }

        if (result.Count == 0)
        {
            int fallbackGold = Mathf.Clamp(earnedStars, 1, 3) * 200;
            result.Add(new CampaignRewardDisplayItem
            {
                Kind = CampaignRewardKind.Gold,
                ItemId = "GOLD",
                DisplayName = "Vàng",
                Quantity = fallbackGold,
                FirstClearOnly = false,
                AlreadyClaimedFirstClear = false,
                Icon = MailService.Instance != null ? MailService.Instance.ResolveCurrencySprite("GOLD") : null
            });
        }

        return result;
    }

    private static string FormatArenaRankText(bool isVictory, int oldRank, int newRank)
    {
        int safeOld = Mathf.Max(1, oldRank);
        int safeNew = Mathf.Max(1, newRank);
        if (isVictory && safeOld != safeNew)
        {
            return $"Hạng {safeOld} -> Hạng {safeNew}";
        }
        return $"Hạng {safeNew}";
    }

    private static List<CampaignRewardDisplayItem> BuildArenaVictoryRewards(long goldAmount)
    {
        var list = new List<CampaignRewardDisplayItem>();
        if (goldAmount <= 0) return list;

        list.Add(new CampaignRewardDisplayItem
        {
            Kind = CampaignRewardKind.Gold,
            ItemId = "GOLD",
            DisplayName = "Vàng",
            Quantity = (int)Math.Min(int.MaxValue, goldAmount),
            FirstClearOnly = false,
            AlreadyClaimedFirstClear = false,
            Icon = MailService.Instance != null ? MailService.Instance.ResolveCurrencySprite("GOLD") : null
        });
        return list;
    }

    private static List<CampaignRewardDisplayItem> BuildDisplayRewardsFromServerOutcome(SystemMailRewardsData granted)
    {
        var list = new List<CampaignRewardDisplayItem>();
        if (granted == null) return list;

        if (granted.Gold > 0)
        {
            list.Add(new CampaignRewardDisplayItem
            {
                Kind = CampaignRewardKind.Gold,
                ItemId = "GOLD",
                DisplayName = "Vàng",
                Quantity = (int)Math.Min(int.MaxValue, granted.Gold),
                Icon = MailService.Instance != null ? MailService.Instance.ResolveCurrencySprite("GOLD") : null
            });
        }

        if (granted.Gems > 0)
        {
            list.Add(new CampaignRewardDisplayItem
            {
                Kind = CampaignRewardKind.Gems,
                ItemId = "GEMS",
                DisplayName = "Kim Cương",
                Quantity = (int)Math.Min(int.MaxValue, (long)granted.Gems),
                Icon = MailService.Instance != null ? MailService.Instance.ResolveCurrencySprite("GEMS") : null
            });
        }

        if (granted.Energy > 0)
        {
            list.Add(new CampaignRewardDisplayItem
            {
                Kind = CampaignRewardKind.Energy,
                ItemId = "ENERGY",
                DisplayName = "Năng Lượng",
                Quantity = (int)Math.Min(int.MaxValue, (long)granted.Energy),
                Icon = MailService.Instance != null ? MailService.Instance.ResolveCurrencySprite("ENERGY") : null
            });
        }

        if (granted.Items != null)
        {
            for (int i = 0; i < granted.Items.Count; i++)
            {
                var it = granted.Items[i];
                if (it == null || it.Quantity <= 0 || string.IsNullOrWhiteSpace(it.ItemId)) continue;

                Sprite itemIcon = null;
                if (ItemDatabaseSO.Instance != null)
                {
                    var itemSo = ItemDatabaseSO.Instance.GetItem(it.ItemId)
                              ?? ItemDatabaseSO.Instance.GetLocalItemTemplate(it.ItemId);
                    if (itemSo != null) itemIcon = itemSo.Icon;
                }

                list.Add(new CampaignRewardDisplayItem
                {
                    Kind = CampaignRewardKind.Item,
                    ItemId = it.ItemId,
                    DisplayName = string.IsNullOrWhiteSpace(it.ItemName) ? it.ItemId : it.ItemName,
                    Quantity = it.Quantity,
                    Icon = itemIcon
                });
            }
        }

        return list;
    }
}
