using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Controller] Hệ thống phát Hội thoại / Cốt truyện độc lập (<c>DontDestroyOnLoad</c>):
/// - Có thể gọi độc lập ở bất kỳ đâu (Cutscene đầu màn, hội thoại NPC, sự kiện, kết thúc ải...) qua <see cref="Play"/> hoặc <see cref="PlayById"/>.
/// - Cũng cung cấp chế độ nhúng không chặn click (<see cref="ShowEmbeddedHint"/>) để Tutorial hoặc hệ thống khác mượn khung thoại khi cần.
/// </summary>
public class DialogueController : MonoBehaviour
{
    private static DialogueController instance;
    public static DialogueController Instance => instance;

    private DialogueView view;
    private DialogueSequenceSO activeSequence;
    private readonly List<DialogueLineData> activeLines = new List<DialogueLineData>();
    private int currentLineIndex = -1;
    private bool activeAllowSkip = true;
    private Action onCompletedCallback;
    private bool isPlayingInteractive;
    private bool isShowingEmbeddedHint;

    public event Action<DialogueSequenceSO> OnDialogueStarted;
    public event Action<DialogueSequenceSO> OnDialogueCompleted;

    public bool IsPlaying => isPlayingInteractive;

    public static DialogueController EnsureInstance()
    {
        if (instance != null) return instance;
        var go = new GameObject("DialogueController");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DialogueController>();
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
        EnsureView();
    }

    private void OnDestroy()
    {
        if (view != null)
        {
            view.OnAdvanceRequested -= HandleAdvanceRequested;
            view.OnSkipClicked -= HandleSkipClicked;
        }
        if (instance == this) instance = null;
    }

    private void EnsureView()
    {
        if (view != null) return;
        view = DialogueView.CreateRuntimeOverlay();
        view.OnAdvanceRequested += HandleAdvanceRequested;
        view.OnSkipClicked += HandleSkipClicked;
    }

    public void Play(DialogueSequenceSO sequence, Action onCompleted = null)
    {
        if (sequence == null || sequence.Lines == null || sequence.Lines.Count == 0)
        {
            onCompleted?.Invoke();
            return;
        }

        StartInteractiveInternal(sequence, sequence.Lines, sequence.AllowSkip, onCompleted);
    }

    public void PlayById(string dialogueIdOrAssetName, Action onCompleted = null)
    {
        if (string.IsNullOrWhiteSpace(dialogueIdOrAssetName))
        {
            onCompleted?.Invoke();
            return;
        }

        string clean = dialogueIdOrAssetName.Trim();
        DialogueSequenceSO found = Resources.Load<DialogueSequenceSO>($"Dialogue/{clean}");
        if (found == null)
        {
            DialogueSequenceSO[] all = Resources.LoadAll<DialogueSequenceSO>("Dialogue");
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null &&
                    !string.IsNullOrWhiteSpace(all[i].DialogueId) &&
                    string.Equals(all[i].DialogueId.Trim(), clean, StringComparison.OrdinalIgnoreCase))
                {
                    found = all[i];
                    break;
                }
            }
        }

        Play(found, onCompleted);
    }

    public void PlayLines(IList<DialogueLineData> lines, bool allowSkip = true, Action onCompleted = null)
    {
        if (lines == null || lines.Count == 0)
        {
            onCompleted?.Invoke();
            return;
        }

        StartInteractiveInternal(null, lines, allowSkip, onCompleted);
    }

    public void PlaySingleLine(DialogueLineData line, bool allowSkip = true, Action onCompleted = null)
    {
        if (line == null || !line.HasContent)
        {
            onCompleted?.Invoke();
            return;
        }

        StartInteractiveInternal(null, new[] { line }, allowSkip, onCompleted);
    }

    public void ShowEmbeddedHint(DialogueLineData line, bool placeAtTop, bool avoidLeftSide = false)
    {
        if (isPlayingInteractive) return;
        if (line == null || !line.HasContent)
        {
            HideEmbeddedHint();
            return;
        }

        EnsureView();
        view.ResetStage();
        isShowingEmbeddedHint = true;
        view.ShowEmbeddedHint(line, placeAtTop, avoidLeftSide);
    }

    public void UpdateEmbeddedHintPlacement(bool placeAtTop, bool avoidLeftSide = false)
    {
        if (!isShowingEmbeddedHint || isPlayingInteractive || view == null) return;
        view.SetDialoguePlacement(placeAtTop, avoidLeftSide);
    }

    public void HideEmbeddedHint()
    {
        if (!isShowingEmbeddedHint) return;
        isShowingEmbeddedHint = false;
        if (!isPlayingInteractive)
        {
            view?.HideAll();
        }
    }

    public void Stop(bool invokeCallback = false)
    {
        if (!isPlayingInteractive && !isShowingEmbeddedHint) return;

        DialogueSequenceSO finishedSeq = activeSequence;
        Action callback = invokeCallback ? onCompletedCallback : null;

        ResetRuntimeState();
        view?.HideAll();

        if (invokeCallback)
        {
            if (finishedSeq != null) OnDialogueCompleted?.Invoke(finishedSeq);
            callback?.Invoke();
        }
    }

    private void StartInteractiveInternal(
        DialogueSequenceSO sequence,
        IList<DialogueLineData> lines,
        bool allowSkip,
        Action onCompleted)
    {
        EnsureView();
        ResetRuntimeState();
        view.ResetStage();

        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i] != null && lines[i].HasContent)
            {
                activeLines.Add(lines[i]);
            }
        }

        if (activeLines.Count == 0)
        {
            view?.HideAll();
            onCompleted?.Invoke();
            return;
        }

        activeSequence = sequence;
        activeAllowSkip = allowSkip;
        onCompletedCallback = onCompleted;
        isPlayingInteractive = true;
        isShowingEmbeddedHint = false;
        currentLineIndex = -1;

        if (activeSequence != null)
        {
            OnDialogueStarted?.Invoke(activeSequence);
        }

        ShowNextLine();
    }

    private void ShowNextLine()
    {
        currentLineIndex++;
        if (currentLineIndex >= activeLines.Count)
        {
            CompleteActiveDialogue();
            return;
        }

        view.ShowInteractiveLine(activeLines[currentLineIndex], activeAllowSkip);
    }

    private void HandleAdvanceRequested()
    {
        if (!isPlayingInteractive) return;
        if (view != null && view.CompleteTypewriterIfActive())
        {
            return;
        }

        ShowNextLine();
    }

    private void HandleSkipClicked()
    {
        if (!isPlayingInteractive) return;
        CompleteActiveDialogue();
    }

    private void CompleteActiveDialogue()
    {
        DialogueSequenceSO finishedSeq = activeSequence;
        Action callback = onCompletedCallback;

        ResetRuntimeState();
        view?.HideAll();

        if (finishedSeq != null)
        {
            OnDialogueCompleted?.Invoke(finishedSeq);
        }
        callback?.Invoke();
    }

    private void ResetRuntimeState()
    {
        activeSequence = null;
        activeLines.Clear();
        currentLineIndex = -1;
        activeAllowSkip = true;
        onCompletedCallback = null;
        isPlayingInteractive = false;
        isShowingEmbeddedHint = false;
    }
}
