using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [Controller] Bộ điều phối Tutorial xuyên Scene (<c>DontDestroyOnLoad</c>):
/// - Tự kích hoạt chuỗi hướng dẫn kế tiếp khi vào Scene phù hợp (vd: <c>LobbyScene</c>).
/// - Điều phối Spotlight (<see cref="TutorialStepType.HighlightClick"/>), chờ sự kiện (<see cref="TutorialStepType.WaitEvent"/>),
///   và gọi sang hệ thống Hội thoại độc lập (<see cref="DialogueController"/>) khi bước có <see cref="TutorialStepType.PlayDialogue"/> hoặc kèm <c>HintDialogue</c>.
/// </summary>
public class TutorialController : MonoBehaviour
{
    private static TutorialController instance;
    public static TutorialController Instance => instance;

    public static event Action<TutorialSequenceSO> OnSequenceStarted;
    public static event Action<TutorialSequenceSO> OnSequenceEnded;
    public static event Action<string> OnWaitingForEventEntered;

    private TutorialOverlayView overlayView;
    private TutorialSequenceSO activeSequence;
    private int currentStepIndex = -1;
    private string waitingForTargetKey = "";
    private string waitingForEventKey = "";
    private float targetWaitElapsed;
    private bool isShowingSpotlightForCurrentTarget;
    private bool waitingForDialogue;
    private int dialogueCallbackToken;
    private bool waitingForPlayerName;
    private int nameInputCallbackToken;
    private bool hasPausedTimeScale;
    private bool lastStepWasSkipped;
    private bool isShowingNonBlockingHighlight;
    private Coroutine delayedNextCheckCoroutine;

    public bool IsRunning => activeSequence != null;

    public bool IsWaitingForEvent(string eventKey)
    {
        return activeSequence != null &&
               !string.IsNullOrEmpty(waitingForEventKey) &&
               !string.IsNullOrWhiteSpace(eventKey) &&
               string.Equals(waitingForEventKey, eventKey.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public void AbortActiveSequenceIfForScene(string sceneName)
    {
        if (activeSequence == null || string.IsNullOrWhiteSpace(sceneName)) return;
        if (string.Equals((activeSequence.TriggerSceneName ?? "").Trim(), sceneName.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            AbortCurrentSequenceWithoutCompleting();
        }
    }

    public void ResetForLogout()
    {
        if (delayedNextCheckCoroutine != null)
        {
            StopCoroutine(delayedNextCheckCoroutine);
            delayedNextCheckCoroutine = null;
        }
        ClearRuntimeStateAndHide();
        if (DialogueController.Instance != null)
        {
            DialogueController.Instance.Stop(invokeCallback: false);
        }
    }

    public static TutorialController EnsureInstance()
    {
        if (instance != null) return instance;
        var go = new GameObject("TutorialController");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TutorialController>();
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

        EnsureOverlay();
        SubscribeGlobalEvents();
    }

    private void OnDestroy()
    {
        TutorialSequenceSO endedSeq = activeSequence != null ? ClearRuntimeStateAndHide() : null;
        UnsubscribeGlobalEvents();
        if (instance == this) instance = null;
        if (endedSeq != null) OnSequenceEnded?.Invoke(endedSeq);
    }

    private void EnsureOverlay()
    {
        if (overlayView != null) return;
        overlayView = TutorialOverlayView.CreateRuntimeOverlay();
        overlayView.OnSkipClicked += HandleSkipClicked;
    }

    private void SubscribeGlobalEvents()
    {
        TutorialTargetRegistry.OnTargetClicked -= HandleTargetClicked;
        TutorialTargetRegistry.OnTargetClicked += HandleTargetClicked;

        TutorialService.Instance.OnGameEvent -= HandleGameEvent;
        TutorialService.Instance.OnGameEvent += HandleGameEvent;

        SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
        SceneManager.activeSceneChanged += HandleActiveSceneChanged;
    }

    private void UnsubscribeGlobalEvents()
    {
        TutorialTargetRegistry.OnTargetClicked -= HandleTargetClicked;
        TutorialService.Instance.OnGameEvent -= HandleGameEvent;
        SceneManager.activeSceneChanged -= HandleActiveSceneChanged;

        if (overlayView != null)
        {
            overlayView.OnSkipClicked -= HandleSkipClicked;
        }
    }

    private void HandleActiveSceneChanged(Scene _, Scene nextScene)
    {
        if (activeSequence == null || !nextScene.isLoaded) return;
        if (string.Equals(nextScene.name, "LoadingScene", StringComparison.OrdinalIgnoreCase)) return;

        if (!IsSceneAllowedForSequence(activeSequence, nextScene.name))
        {
            AbortCurrentSequenceWithoutCompleting();
        }
    }

    private static bool IsSceneAllowedForSequence(TutorialSequenceSO seq, string sceneName)
    {
        if (seq == null || string.IsNullOrWhiteSpace(sceneName)) return false;

        string requiredScene = string.IsNullOrWhiteSpace(seq.TriggerSceneName)
            ? ""
            : seq.TriggerSceneName.Trim();
        if (string.IsNullOrEmpty(requiredScene) ||
            string.Equals(requiredScene, sceneName, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (seq.AllowedSceneNames != null)
        {
            for (int i = 0; i < seq.AllowedSceneNames.Count; i++)
            {
                string allowed = seq.AllowedSceneNames[i];
                if (!string.IsNullOrWhiteSpace(allowed) &&
                    string.Equals(allowed.Trim(), sceneName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public void TryStartPendingTutorialForScene(string sceneName)
    {
        if (IsRunning) return;
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            sceneName = SceneManager.GetActiveScene().name;
        }

        TutorialSequenceSO next = TutorialService.Instance.GetNextEligibleSequence(sceneName);
        if (next != null)
        {
            StartSequence(next);
        }
    }

    public void TryStartTutorialForEvent(string eventKey, string sceneName = null)
    {
        if (IsRunning || string.IsNullOrWhiteSpace(eventKey)) return;
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            sceneName = SceneManager.GetActiveScene().name;
        }

        TutorialSequenceSO next = TutorialService.Instance.GetNextEligibleSequenceForEvent(eventKey, sceneName);
        if (next != null)
        {
            StartSequence(next);
        }
    }

    public void StartSequence(TutorialSequenceSO seq)
    {
        if (seq == null || seq.Steps == null || seq.Steps.Count == 0)
        {
            return;
        }

        EnsureOverlay();
        SubscribeGlobalEvents();

        if (delayedNextCheckCoroutine != null)
        {
            StopCoroutine(delayedNextCheckCoroutine);
            delayedNextCheckCoroutine = null;
        }

        if (seq.CloseAllPanelsOnStart)
        {
            var lobbyCtrl = FindAnyObjectByType<LobbySceneController>();
            lobbyCtrl?.CloseAllOverlayPanels();
        }
        else if (seq.OpenStoryPanelOnStart)
        {
            var lobbyCtrl = FindAnyObjectByType<LobbySceneController>();
            lobbyCtrl?.OpenStoryPanelDirect(1, seq.SelectStoryStageIdOnStart);
        }

        activeSequence = seq;
        currentStepIndex = -1;
        OnSequenceStarted?.Invoke(activeSequence);
        AdvanceToNextStep();
    }

    private void LateUpdate()
    {
        if (activeSequence == null || overlayView == null) return;
        TutorialStepData step = GetCurrentStep();
        if (step == null) return;

        if (step.StepType == TutorialStepType.HighlightClick && !string.IsNullOrEmpty(waitingForTargetKey))
        {
            if (TutorialTargetRegistry.TryGet(waitingForTargetKey, out RectTransform targetRt))
            {
                targetWaitElapsed = 0f;
                if (!isShowingSpotlightForCurrentTarget)
                {
                    isShowingSpotlightForCurrentTarget = true;
                    overlayView.ShowHighlightSpotlight(targetRt, activeSequence.AllowSkip, out bool targetInLowerHalf, out bool targetInLeftHalf);
                    ApplyHighlightHint(step, targetInLowerHalf, targetInLeftHalf);
                }
                else
                {
                    overlayView.UpdateSpotlightGeometry(targetRt, out bool targetInLowerHalf, out bool targetInLeftHalf, 14f);
                    DialogueController.Instance?.UpdateEmbeddedHintPlacement(targetInLowerHalf, targetInLeftHalf);
                }
            }
            else
            {
                if (isShowingSpotlightForCurrentTarget)
                {
                    isShowingSpotlightForCurrentTarget = false;
                    DialogueController.Instance?.HideEmbeddedHint();
                    overlayView.ShowHighlightWaiting(step.WaitBannerText, activeSequence.AllowSkip);
                }

                targetWaitElapsed += Time.unscaledDeltaTime;
                float timeout = step.TargetWaitTimeoutSeconds > 0f ? step.TargetWaitTimeoutSeconds : 8f;
                if (targetWaitElapsed >= timeout)
                {
                    Debug.LogWarning($"[TutorialController] Quá thời gian chờ Target '{waitingForTargetKey}' ({timeout}s).");
                    if (step.AllowAutoSkipOnTimeout)
                    {
                        AdvanceToNextStep();
                    }
                    else
                    {
                        AbortCurrentSequenceWithoutCompleting();
                    }
                }
            }
        }
        else if (step.StepType == TutorialStepType.WaitEvent && !string.IsNullOrEmpty(waitingForEventKey))
        {
            if (step.NonBlockingSpotlight && !string.IsNullOrEmpty(waitingForTargetKey))
            {
                if (TutorialTargetRegistry.TryGet(waitingForTargetKey, out RectTransform targetRt))
                {
                    if (!isShowingNonBlockingHighlight)
                    {
                        isShowingNonBlockingHighlight = true;
                        overlayView.ShowNonBlockingHighlight(targetRt, activeSequence.AllowSkip, out bool lower, out bool left);
                        ApplyHighlightHint(step, lower, left);
                    }
                    else
                    {
                        overlayView.UpdateSpotlightGeometry(targetRt, out bool lower, out bool left, 14f);
                        DialogueController.Instance?.UpdateEmbeddedHintPlacement(lower, left);
                    }
                }
                else if (isShowingNonBlockingHighlight)
                {
                    isShowingNonBlockingHighlight = false;
                    overlayView.ShowWaitEvent(step.WaitBannerText, activeSequence.AllowSkip);
                }
            }

            if (step.TargetWaitTimeoutSeconds < 0f) return;

            float timeout = step.TargetWaitTimeoutSeconds > 0f ? step.TargetWaitTimeoutSeconds : 20f;
            targetWaitElapsed += Time.unscaledDeltaTime;
            if (targetWaitElapsed >= timeout)
            {
                Debug.LogWarning($"[TutorialController] Quá thời gian chờ sự kiện '{waitingForEventKey}' ({timeout}s).");
                if (step.AllowAutoSkipOnTimeout)
                {
                    AdvanceToNextStep();
                }
                else
                {
                    AbortCurrentSequenceWithoutCompleting();
                }
            }
        }
    }

    private TutorialStepData GetCurrentStep()
    {
        if (activeSequence == null || activeSequence.Steps == null) return null;
        if (currentStepIndex < 0 || currentStepIndex >= activeSequence.Steps.Count) return null;
        return activeSequence.Steps[currentStepIndex];
    }

    private void AdvanceToNextStep()
    {
        if (activeSequence == null) return;

        waitingForDialogue = false;
        dialogueCallbackToken++;
        waitingForPlayerName = false;
        nameInputCallbackToken++;

        currentStepIndex++;
        if (activeSequence.Steps == null || currentStepIndex >= activeSequence.Steps.Count)
        {
            CompleteActiveSequence();
            return;
        }

        TutorialStepData step = activeSequence.Steps[currentStepIndex];
        if (step == null)
        {
            AdvanceToNextStep();
            return;
        }

        FormationGridController.ClearTutorialDragConstraint();

        if (ShouldSkipStep(step))
        {
            lastStepWasSkipped = true;
            AdvanceToNextStep();
            return;
        }
        lastStepWasSkipped = false;

        GachaSceneController.TutorialStandardBannerOnly = step.EnableGachaStandardOnly;

        targetWaitElapsed = 0f;
        isShowingSpotlightForCurrentTarget = false;
        isShowingNonBlockingHighlight = false;
        waitingForTargetKey = "";
        waitingForEventKey = "";

        if (!string.IsNullOrWhiteSpace(step.DragLockHeroId))
        {
            FormationGridController.SetTutorialDragConstraint(step.DragLockHeroId.Trim(), step.DragLockRow, step.DragLockCol);
        }

        if (step.EnsureAllyFullRage)
        {
            EnsureAliveAlliesFullRage();
        }
        else if (step.EnsureAllyMinRage > 0f)
        {
            EnsureAliveAlliesMinRage(step.EnsureAllyMinRage);
        }

        SyncTimeScaleForCurrentStep(step.StepType);

        if (step.StepType == TutorialStepType.PlayDialogue)
        {
            overlayView.HideAll();

            int token = dialogueCallbackToken;
            Action onDialogueDone = () =>
            {
                if (token != dialogueCallbackToken || activeSequence == null) return;
                waitingForDialogue = false;
                AdvanceToNextStep();
            };

            if (step.DialogueSequence != null && step.DialogueSequence.Lines != null && step.DialogueSequence.Lines.Count > 0)
            {
                waitingForDialogue = true;
                DialogueController.EnsureInstance().Play(step.DialogueSequence, onDialogueDone);
            }
            else if (step.HintDialogue != null && step.HintDialogue.HasContent)
            {
                waitingForDialogue = true;
                DialogueController.EnsureInstance().PlaySingleLine(step.HintDialogue, true, onDialogueDone);
            }
            else
            {
                AdvanceToNextStep();
            }
        }
        else if (step.StepType == TutorialStepType.HighlightClick)
        {
            waitingForTargetKey = (step.TargetKey ?? "").Trim();
            if (TutorialTargetRegistry.TryGet(waitingForTargetKey, out RectTransform targetRt))
            {
                isShowingSpotlightForCurrentTarget = true;
                overlayView.ShowHighlightSpotlight(targetRt, activeSequence.AllowSkip, out bool targetInLowerHalf, out bool targetInLeftHalf);
                ApplyHighlightHint(step, targetInLowerHalf, targetInLeftHalf);
            }
            else
            {
                DialogueController.Instance?.HideEmbeddedHint();
                overlayView.ShowHighlightWaiting(step.WaitBannerText, activeSequence.AllowSkip);
            }
        }
        else if (step.StepType == TutorialStepType.WaitEvent)
        {
            waitingForEventKey = (step.WaitEventKey ?? "").Trim();
            waitingForTargetKey = step.NonBlockingSpotlight ? (step.TargetKey ?? "").Trim() : "";

            if (step.NonBlockingSpotlight &&
                !string.IsNullOrEmpty(waitingForTargetKey) &&
                TutorialTargetRegistry.TryGet(waitingForTargetKey, out RectTransform nonBlockRt))
            {
                isShowingNonBlockingHighlight = true;
                overlayView.ShowNonBlockingHighlight(nonBlockRt, activeSequence.AllowSkip, out bool lower, out bool left);
                ApplyHighlightHint(step, lower, left);
            }
            else
            {
                overlayView.ShowWaitEvent(step.WaitBannerText, activeSequence.AllowSkip);
                if (step.HintDialogue != null && step.HintDialogue.HasContent)
                {
                    DialogueController.EnsureInstance().ShowEmbeddedHint(step.HintDialogue, placeAtTop: true, avoidLeftSide: false);
                }
                else
                {
                    DialogueController.Instance?.HideEmbeddedHint();
                }
            }

            if (!string.IsNullOrEmpty(waitingForEventKey))
            {
                OnWaitingForEventEntered?.Invoke(waitingForEventKey);
            }
        }
        else if (step.StepType == TutorialStepType.InputPlayerName)
        {
            overlayView.HideAll();
            DialogueController.Instance?.HideEmbeddedHint();

            if (step.SkipIfAlreadyRenamed &&
                PlayerDataManager.Instance != null &&
                PlayerDataManager.Instance.Profile != null &&
                PlayerDataManager.Instance.Profile.RenameCount > 0)
            {
                AdvanceToNextStep();
                return;
            }

            int token = nameInputCallbackToken;
            waitingForPlayerName = true;
            PlayerNameInputController.EnsureInstance().Open(
                _ =>
                {
                    if (token != nameInputCallbackToken || activeSequence == null) return;
                    waitingForPlayerName = false;
                    AdvanceToNextStep();
                },
                step.NamePromptTitle,
                step.NamePromptSubtitle);
        }
        else if (step.StepType == TutorialStepType.GrantAndDeployHero)
        {
            TutorialService.Instance.GrantAndDeployTutorialHero(
                step.GrantHeroId,
                step.AutoDeployToFormation,
                step.PreferredFormationSlotIndex);
            AdvanceToNextStep();
        }
        else if (step.StepType == TutorialStepType.GrantTutorialItems)
        {
            TutorialService.Instance.GrantTutorialItemReward(step.GrantRewardKey);
            AdvanceToNextStep();
        }
        else if (step.StepType == TutorialStepType.OpenStoryPanel)
        {
            var lobbyCtrl = FindAnyObjectByType<LobbySceneController>();
            lobbyCtrl?.OpenStoryPanelDirect(1, step.OpenStoryStageId);
            AdvanceToNextStep();
        }
        else if (step.StepType == TutorialStepType.OpenGachaScene)
        {
            var lobbyCtrl = FindAnyObjectByType<LobbySceneController>();
            string hostScene = lobbyCtrl != null
                ? lobbyCtrl.gameObject.scene.name
                : AdditiveSceneNavigator.DEFAULT_HOST_SCENE;
            AdditiveSceneNavigator.Instance.OpenSubScene("GachaScene", hostScene);
            AdvanceToNextStep();
        }
        else if (step.StepType == TutorialStepType.SpawnBattleAlly)
        {
            if (CombatBattleController.Instance != null)
            {
                CombatBattleController.Instance.SpawnAllyReinforcement(
                    step.GrantHeroId,
                    step.PreferredFormationSlotIndex,
                    step.AllyHpOverride,
                    step.AllyAtkOverride,
                    step.AllyDefOverride,
                    step.AllySpeedOverride,
                    grantFullRage: true,
                    pullToNextTurn: true,
                    rallyHealPercent: 0.30f);
            }
            AdvanceToNextStep();
        }
    }

    private bool ShouldSkipStep(TutorialStepData step)
    {
        if (step == null) return true;

        if (step.SkipIfPreviousStepSkipped && lastStepWasSkipped)
        {
            return true;
        }

        switch (step.SkipCondition)
        {
            case TutorialStepSkipCondition.IfHeroOwned:
                if (InventoryService.Instance != null && InventoryService.Instance.IsHeroOwned(step.ConditionHeroId))
                {
                    return true;
                }
                break;

            case TutorialStepSkipCondition.IfHeroDeployedAtSlot:
                if (IsHeroDeployedAtExactSlot(step.ConditionHeroId, step.ConditionIntValue))
                {
                    return true;
                }
                break;

            case TutorialStepSkipCondition.IfHeroLevelAtLeast:
                if (IsHeroAtLeastLevel(step.ConditionHeroId, step.ConditionIntValue))
                {
                    return true;
                }
                break;

            case TutorialStepSkipCondition.IfHeroDeployedAnywhere:
                if (IsHeroDeployedAnywhere(step.ConditionHeroId))
                {
                    return true;
                }
                break;

            case TutorialStepSkipCondition.IfHeroHasAnyEquipment:
                if (IsHeroHasAnyEquipment(step.ConditionHeroId))
                {
                    return true;
                }
                break;

            case TutorialStepSkipCondition.IfHeroHasEnhancedEquipment:
                if (IsHeroHasEnhancedEquipment(step.ConditionHeroId, Mathf.Max(1, step.ConditionIntValue)))
                {
                    return true;
                }
                break;

            case TutorialStepSkipCondition.IfStoryPanelOpen:
                var lobbyUi = FindAnyObjectByType<LobbySceneUI>();
                if (lobbyUi != null && lobbyUi.IsStoryPanelOpen())
                {
                    return true;
                }
                break;
        }

        if (step.StepType == TutorialStepType.HighlightClick &&
            step.SkipIfTargetNotVisible &&
            !string.IsNullOrWhiteSpace(step.TargetKey) &&
            !TutorialTargetRegistry.TryGet(step.TargetKey.Trim(), out _))
        {
            return true;
        }

        return false;
    }

    private static bool IsHeroDeployedAtExactSlot(string heroId, int slotIndex)
    {
        if (string.IsNullOrWhiteSpace(heroId) || slotIndex < 0 || slotIndex > 8) return false;
        var mgr = PlayerDataManager.Instance;
        if (mgr == null || mgr.Formation == null) return false;

        var activeTeam = mgr.Formation.GetActiveTeam();
        if (activeTeam == null) return false;

        string targetBare = NormalizeHeroKey(heroId);
        for (int i = 0; i < activeTeam.Count; i++)
        {
            var slot = activeTeam[i];
            if (slot != null &&
                slot.SlotIndex == slotIndex &&
                string.Equals(NormalizeHeroKey(slot.HeroId), targetBare, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsHeroAtLeastLevel(string heroId, int minLevel)
    {
        if (string.IsNullOrWhiteSpace(heroId) || minLevel <= 0) return false;
        UserHeroData hero = ResolveUserHeroCaseInsensitive(heroId);
        return hero != null && hero.Level >= minLevel;
    }

    private static bool IsHeroDeployedAnywhere(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return false;
        var mgr = PlayerDataManager.Instance;
        if (mgr == null || mgr.Formation == null) return false;

        var activeTeam = mgr.Formation.GetActiveTeam();
        if (activeTeam == null) return false;

        string targetBare = NormalizeHeroKey(heroId);
        for (int i = 0; i < activeTeam.Count; i++)
        {
            var slot = activeTeam[i];
            if (slot != null && string.Equals(NormalizeHeroKey(slot.HeroId), targetBare, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsHeroHasAnyEquipment(string heroId)
    {
        UserHeroData hero = ResolveUserHeroCaseInsensitive(heroId);
        if (hero == null || hero.EquippedSlots == null) return false;

        foreach (var kv in hero.EquippedSlots)
        {
            if (!string.IsNullOrWhiteSpace(kv.Value)) return true;
        }
        return false;
    }

    private static bool IsHeroHasEnhancedEquipment(string heroId, int minEnhanceLevel)
    {
        var mgr = PlayerDataManager.Instance;
        if (mgr == null) return false;

        UserHeroData hero = ResolveUserHeroCaseInsensitive(heroId);
        if (hero != null && hero.EquippedSlots != null)
        {
            foreach (var kv in hero.EquippedSlots)
            {
                if (string.IsNullOrWhiteSpace(kv.Value)) continue;
                var eq = mgr.GetEquipment(kv.Value);
                if (eq != null && eq.EnhanceLevel >= minEnhanceLevel) return true;
            }
        }
        return false;
    }

    private static UserHeroData ResolveUserHeroCaseInsensitive(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return null;
        var mgr = PlayerDataManager.Instance;
        if (mgr == null) return null;

        UserHeroData hero = mgr.GetHero(heroId.Trim());
        if (hero == null && mgr.Heroes != null && mgr.Heroes.Heroes != null)
        {
            string targetBare = NormalizeHeroKey(heroId);
            foreach (var kv in mgr.Heroes.Heroes)
            {
                if (string.Equals(NormalizeHeroKey(kv.Key), targetBare, StringComparison.OrdinalIgnoreCase))
                {
                    hero = kv.Value;
                    break;
                }
            }
        }
        return hero;
    }

    private static string NormalizeHeroKey(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return string.Empty;
        string trimmed = heroId.Trim().ToLowerInvariant();
        return trimmed.StartsWith("hero_", StringComparison.Ordinal)
            ? trimmed.Substring("hero_".Length)
            : trimmed;
    }

    private void ApplyHighlightHint(TutorialStepData step, bool targetInLowerHalf, bool targetInLeftHalf)
    {
        if (step != null && step.HintDialogue != null && step.HintDialogue.HasContent)
        {
            DialogueController.EnsureInstance().ShowEmbeddedHint(step.HintDialogue, placeAtTop: targetInLowerHalf, avoidLeftSide: targetInLeftHalf);
        }
        else
        {
            DialogueController.Instance?.HideEmbeddedHint();
        }
    }

    private void HandleTargetClicked(string clickedKey)
    {
        TutorialStepData step = GetCurrentStep();
        if (activeSequence == null || step == null || step.StepType != TutorialStepType.HighlightClick || string.IsNullOrEmpty(waitingForTargetKey)) return;
        if (string.Equals(clickedKey, waitingForTargetKey, StringComparison.OrdinalIgnoreCase))
        {
            AdvanceToNextStep();
        }
    }

    private void HandleGameEvent(string eventKey)
    {
        if (activeSequence == null || string.IsNullOrEmpty(waitingForEventKey)) return;
        if (string.Equals(eventKey, waitingForEventKey, StringComparison.OrdinalIgnoreCase))
        {
            AdvanceToNextStep();
        }
    }

    private void HandleSkipClicked()
    {
        if (activeSequence == null) return;

        if (activeSequence.Steps != null)
        {
            int startIdx = Mathf.Max(0, currentStepIndex);
            for (int i = startIdx; i < activeSequence.Steps.Count; i++)
            {
                var pendingStep = activeSequence.Steps[i];
                if (pendingStep == null) continue;
                if (pendingStep.StepType == TutorialStepType.GrantAndDeployHero)
                {
                    TutorialService.Instance.GrantAndDeployTutorialHero(
                        pendingStep.GrantHeroId,
                        pendingStep.AutoDeployToFormation,
                        pendingStep.PreferredFormationSlotIndex);
                }
                else if (pendingStep.StepType == TutorialStepType.GrantTutorialItems)
                {
                    TutorialService.Instance.GrantTutorialItemReward(pendingStep.GrantRewardKey);
                }
            }
        }

        CompleteActiveSequence();
    }

    private void CompleteActiveSequence()
    {
        TutorialSequenceSO completedSeq = activeSequence;
        TutorialSequenceSO endedSeq = ClearRuntimeStateAndHide();

        if (completedSeq != null)
        {
            TutorialService.Instance.MarkSequenceCompleted(completedSeq);
        }

        if (endedSeq != null)
        {
            OnSequenceEnded?.Invoke(endedSeq);
        }

        if (delayedNextCheckCoroutine != null)
        {
            StopCoroutine(delayedNextCheckCoroutine);
        }
        delayedNextCheckCoroutine = StartCoroutine(TryStartFollowUpAfterDelay());
    }

    private void AbortCurrentSequenceWithoutCompleting()
    {
        TutorialSequenceSO endedSeq = ClearRuntimeStateAndHide();
        if (endedSeq != null && !string.IsNullOrWhiteSpace(endedSeq.TutorialId))
        {
            TutorialService.Instance.ClearDeferredSessionCompletionsFor(endedSeq.TutorialId);
        }
        if (endedSeq != null)
        {
            OnSequenceEnded?.Invoke(endedSeq);
        }
    }

    private TutorialSequenceSO ClearRuntimeStateAndHide()
    {
        TutorialSequenceSO endedSeq = activeSequence;
        dialogueCallbackToken++;
        if (waitingForDialogue)
        {
            waitingForDialogue = false;
            if (DialogueController.Instance != null)
            {
                DialogueController.Instance.Stop(invokeCallback: false);
            }
        }
        else
        {
            if (DialogueController.Instance != null)
            {
                DialogueController.Instance.HideEmbeddedHint();
            }
        }

        nameInputCallbackToken++;
        if (waitingForPlayerName)
        {
            waitingForPlayerName = false;
            if (PlayerNameInputController.Instance != null)
            {
                PlayerNameInputController.Instance.CloseWithoutConfirm();
            }
        }

        activeSequence = null;
        currentStepIndex = -1;
        waitingForTargetKey = "";
        waitingForEventKey = "";
        targetWaitElapsed = 0f;
        isShowingSpotlightForCurrentTarget = false;
        isShowingNonBlockingHighlight = false;
        lastStepWasSkipped = false;
        GachaSceneController.TutorialStandardBannerOnly = false;
        FormationGridController.ClearTutorialDragConstraint();
        if (overlayView != null)
        {
            overlayView.HideAll();
        }
        RestorePausedTimeScaleIfNeeded();
        return endedSeq;
    }

    private void RestorePausedTimeScaleIfNeeded()
    {
        if (!hasPausedTimeScale) return;
        hasPausedTimeScale = false;
        Time.timeScale = SpeedUpController.ResumeTimeScale;
    }

    private void SyncTimeScaleForCurrentStep(TutorialStepType stepType)
    {
        if (activeSequence == null || !activeSequence.PauseGameTimeWhileRunning) return;

        // Ở bước WaitEvent (chờ animation đánh, lượt địch, bảng Victory...) tạm nhả TimeScale để trận chạy bình thường
        if (stepType == TutorialStepType.WaitEvent)
        {
            RestorePausedTimeScaleIfNeeded();
        }
        else if (!hasPausedTimeScale)
        {
            Time.timeScale = 0f;
            hasPausedTimeScale = true;
        }
    }

    private static void EnsureAliveAlliesFullRage()
    {
        var battleCtrl = CombatBattleController.Instance;
        if (battleCtrl == null || battleCtrl.Allies == null) return;

        for (int i = 0; i < battleCtrl.Allies.Count; i++)
        {
            var ally = battleCtrl.Allies[i];
            if (ally != null && !ally.IsDead && ally.RuntimeStats != null && ally.RuntimeStats.CurrentRage < ally.RuntimeStats.MaxRage)
            {
                ally.RuntimeStats.SetRage(ally.RuntimeStats.MaxRage);
                ally.NotifyRageChanged();
            }
        }
    }

    private static void EnsureAliveAlliesMinRage(float minRage)
    {
        var battleCtrl = CombatBattleController.Instance;
        if (battleCtrl == null || battleCtrl.Allies == null) return;

        for (int i = 0; i < battleCtrl.Allies.Count; i++)
        {
            var ally = battleCtrl.Allies[i];
            if (ally == null || ally.IsDead || ally.RuntimeStats == null) continue;

            float targetRage = Mathf.Clamp(minRage, 0f, ally.RuntimeStats.MaxRage);
            if (ally.RuntimeStats.CurrentRage < targetRage)
            {
                ally.RuntimeStats.SetRage(targetRage);
                ally.NotifyRageChanged();
            }
        }
    }

    private IEnumerator TryStartFollowUpAfterDelay()
    {
        yield return new WaitForSecondsRealtime(0.4f);
        delayedNextCheckCoroutine = null;

        string activeSceneName = SceneManager.GetActiveScene().name;
        if (string.Equals(activeSceneName, "LobbyScene", StringComparison.OrdinalIgnoreCase))
        {
            var lobbyUi = FindAnyObjectByType<LobbySceneUI>();
            if (lobbyUi != null && lobbyUi.HasAnyOpenOverlayPanel() && !lobbyUi.IsStoryPanelOpen())
            {
                yield break;
            }

            TryStartPendingTutorialForScene(activeSceneName);
        }
        else if (string.Equals(activeSceneName, "BattleScene", StringComparison.OrdinalIgnoreCase))
        {
            TryStartPendingTutorialForScene(activeSceneName);
        }
    }
}
