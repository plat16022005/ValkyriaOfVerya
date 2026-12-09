using System;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện hội thoại Visual Novel toàn cục (<c>DontDestroyOnLoad</c>, <c>sortingOrder = 1000</c>), độc lập hoàn toàn với Tutorial:
/// - Tự ưu tiên nạp Prefab tại <c>Resources/UI/DialogueOverlay</c> và giữ nguyên bố cục bạn đã chỉnh trên Prefab.
/// - Hỗ trợ đối thoại 1-1 (1 nhân vật + người chơi) lẫn 3 người cùng lúc (Trái + Phải + người chơi), tự sáng người nói / tối nhẹ người nghe.
/// </summary>
public class DialogueView : MonoBehaviour
{
    public const string PrefabResourcePath = "UI/DialogueOverlay";

    private const float ReferenceWidth = 2960f;
    private const float ReferenceHeight = 1440f;
    private const string DefaultPlayerDisplayName = "Chỉ huy";
    private static readonly Regex PlayerTokenRegex = new Regex(@"\{player\}", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public event Action OnAdvanceRequested;
    public event Action OnSkipClicked;

    [Header("── Tùy Chỉnh Hiển Thị ───────────────────────────")]
    [SerializeField] private float typewriterCharsPerSecond = 48f;
    [SerializeField] private Color speakingPortraitColor = Color.white;
    [SerializeField] private Color listeningPortraitColor = new Color(0.52f, 0.52f, 0.58f, 1f);
    [SerializeField] private bool usePrefabBottomPosition = true;
    [SerializeField] private float panelBottomOffsetY = 52f;
    [SerializeField] private float panelTopOffsetY = -110f;
    [SerializeField] private Vector2 embeddedPortraitSize = new Vector2(340f, 340f);
    [SerializeField] private float embeddedPortraitHorizontalOffset = 165f;

    [Header("── Tham Chiếu UI (Tự Gán Khi Tạo Prefab) ────────")]
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Image fullDimmerClickCatcher;
    [SerializeField] private Button fullDimmerButton;
    [SerializeField] private RectTransform dialoguePanelRt;
    [SerializeField] private Image dialogueOuterImage;
    [SerializeField] private Button dialoguePanelButton;
    [SerializeField] private Image portraitLeftImage;
    [SerializeField] private Image portraitRightImage;
    [SerializeField] private GameObject speakerBadgeRoot;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private GameObject continuePromptRoot;
    [SerializeField] private Button skipButton;

    private RectTransform overlayRootRt;
    private TMP_FontAsset resolvedFont;

    // Trạng thái sân khấu xuyên suốt 1 chuỗi hội thoại
    private Sprite currentLeftSprite;
    private Sprite currentRightSprite;
    private Sprite currentBackgroundSprite;
    private bool currentLeftSpeaking;
    private bool currentRightSpeaking;
    private bool embeddedAvoidLeftSide;

    // Bố cục gốc lấy từ Prefab
    private bool hasCapturedPrefabDefaults;
    private Vector2 defaultBottomAnchorMin;
    private Vector2 defaultBottomAnchorMax;
    private Vector2 defaultBottomPivot;
    private Vector2 defaultBottomAnchoredPos;
    private Vector2 defaultLeftPortraitPos;
    private Vector2 defaultRightPortraitPos;
    private Vector2 defaultLeftPortraitSize;
    private Vector2 defaultRightPortraitSize;

    private string fullDialogueText = "";
    private float revealedCharCount;
    private bool isTyping;
    private bool isInteractiveMode;
    private bool listenersBound;

    public bool IsTyping => isTyping;

    public static DialogueView CreateRuntimeOverlay()
    {
        DialogueView view;
        DialogueView prefab = Resources.Load<DialogueView>(PrefabResourcePath);
        if (prefab != null)
        {
            view = Instantiate(prefab);
            view.name = "DialogueOverlayCanvas";
        }
        else
        {
            var rootGo = new GameObject("DialogueOverlayCanvas");
            view = rootGo.AddComponent<DialogueView>();
            view.BuildDefaultHierarchy(null);
        }

        DontDestroyOnLoad(view.gameObject);
        view.CapturePrefabDefaults();
        view.BindButtonListeners();
        view.HideAll();
        return view;
    }

    private void Awake()
    {
        CapturePrefabDefaults();
        BindButtonListeners();
    }

    public void CapturePrefabDefaults()
    {
        if (overlayRootRt == null)
        {
            overlayRootRt = GetComponent<RectTransform>();
        }
        if (hasCapturedPrefabDefaults) return;

        if (dialoguePanelRt != null)
        {
            defaultBottomAnchorMin = dialoguePanelRt.anchorMin;
            defaultBottomAnchorMax = dialoguePanelRt.anchorMax;
            defaultBottomPivot = dialoguePanelRt.pivot;
            defaultBottomAnchoredPos = dialoguePanelRt.anchoredPosition;
        }
        if (portraitLeftImage != null)
        {
            defaultLeftPortraitPos = portraitLeftImage.rectTransform.anchoredPosition;
            defaultLeftPortraitSize = portraitLeftImage.rectTransform.sizeDelta;
        }
        if (portraitRightImage != null)
        {
            defaultRightPortraitPos = portraitRightImage.rectTransform.anchoredPosition;
            defaultRightPortraitSize = portraitRightImage.rectTransform.sizeDelta;
        }
        hasCapturedPrefabDefaults = true;
    }

    public void BindButtonListeners()
    {
        if (listenersBound) return;
        listenersBound = true;

        if (fullDimmerButton == null && fullDimmerClickCatcher != null)
        {
            fullDimmerButton = fullDimmerClickCatcher.GetComponent<Button>();
        }
        if (fullDimmerButton != null)
        {
            fullDimmerButton.onClick.AddListener(HandleAdvanceButtonClicked);
        }

        if (dialoguePanelButton == null && dialoguePanelRt != null)
        {
            dialoguePanelButton = dialoguePanelRt.GetComponent<Button>();
        }
        if (dialoguePanelButton != null)
        {
            dialoguePanelButton.onClick.AddListener(HandleAdvanceButtonClicked);
        }

        if (skipButton != null)
        {
            skipButton.onClick.AddListener(HandleSkipButtonClicked);
        }
    }

    public void BuildDefaultHierarchy(TMP_FontAsset overrideFont)
    {
        var canvas = gameObject.GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        var scaler = gameObject.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (gameObject.GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }

        overlayRootRt = GetComponent<RectTransform>();
        resolvedFont = overrideFont != null ? overrideFont : ResolveGameFont();

        // 1. Ảnh nền cốt truyện (chỉ bật khi có BackgroundOverride ở chế độ Interactive)
        var bgGo = CreateRectGo("BackgroundImage", overlayRootRt);
        StretchFull(bgGo, 0f);
        backgroundImage = bgGo.gameObject.AddComponent<Image>();
        backgroundImage.preserveAspect = false;
        backgroundImage.raycastTarget = false;
        backgroundImage.gameObject.SetActive(false);

        // 2. Fullscreen Click Catcher (chỉ bật ở chế độ Interactive)
        var clickGo = CreateRectGo("FullDimmerClickCatcher", overlayRootRt);
        StretchFull(clickGo, 0f);
        fullDimmerClickCatcher = clickGo.gameObject.AddComponent<Image>();
        fullDimmerClickCatcher.color = new Color(0.02f, 0.01f, 0.06f, 0.72f);
        fullDimmerButton = clickGo.gameObject.AddComponent<Button>();
        fullDimmerButton.transition = Selectable.Transition.None;
        fullDimmerButton.targetGraphic = fullDimmerClickCatcher;

        // 3. Visual Novel Dialogue Panel
        var dlgOuter = CreateCenteredBox("DialoguePanel", overlayRootRt);
        dialoguePanelRt = dlgOuter.GetComponent<RectTransform>();
        dialoguePanelRt.anchorMin = new Vector2(0.5f, 0f);
        dialoguePanelRt.anchorMax = new Vector2(0.5f, 0f);
        dialoguePanelRt.pivot = new Vector2(0.5f, 0f);
        dialoguePanelRt.anchoredPosition = new Vector2(0f, panelBottomOffsetY);
        dialoguePanelRt.sizeDelta = new Vector2(1880f, 320f);

        dialogueOuterImage = dlgOuter.AddComponent<Image>();
        dialogueOuterImage.color = new Color(0.62f, 0.45f, 0.98f, 0.96f);
        dialogueOuterImage.raycastTarget = true;

        var innerGo = CreateRectGo("InnerBg", dialoguePanelRt);
        StretchFull(innerGo, 4f);
        var innerImg = innerGo.gameObject.AddComponent<Image>();
        innerImg.color = new Color(0.08f, 0.05f, 0.16f, 0.95f);
        innerImg.raycastTarget = false;

        // Chân dung bên trái
        var portLeftGo = CreateRectGo("PortraitLeft", dialoguePanelRt);
        portLeftGo.anchorMin = new Vector2(0f, 0f);
        portLeftGo.anchorMax = new Vector2(0f, 0f);
        portLeftGo.pivot = new Vector2(0.5f, 0f);
        portLeftGo.anchoredPosition = new Vector2(190f, 8f);
        portLeftGo.sizeDelta = new Vector2(360f, 430f);
        portraitLeftImage = portLeftGo.gameObject.AddComponent<Image>();
        portraitLeftImage.preserveAspect = true;
        portraitLeftImage.raycastTarget = false;

        // Chân dung bên phải
        var portRightGo = CreateRectGo("PortraitRight", dialoguePanelRt);
        portRightGo.anchorMin = new Vector2(1f, 0f);
        portRightGo.anchorMax = new Vector2(1f, 0f);
        portRightGo.pivot = new Vector2(0.5f, 0f);
        portRightGo.anchoredPosition = new Vector2(-190f, 8f);
        portRightGo.sizeDelta = new Vector2(360f, 430f);
        portraitRightImage = portRightGo.gameObject.AddComponent<Image>();
        portraitRightImage.preserveAspect = true;
        portraitRightImage.raycastTarget = false;

        // Bảng tên nhân vật
        var nameBadge = CreateRectGo("SpeakerBadge", dialoguePanelRt);
        speakerBadgeRoot = nameBadge.gameObject;
        nameBadge.anchorMin = new Vector2(0f, 1f);
        nameBadge.anchorMax = new Vector2(0f, 1f);
        nameBadge.pivot = new Vector2(0f, 0.5f);
        nameBadge.anchoredPosition = new Vector2(360f, 0f);
        nameBadge.sizeDelta = new Vector2(340f, 58f);
        var nameBg = nameBadge.gameObject.AddComponent<Image>();
        nameBg.color = new Color(0.32f, 0.18f, 0.62f, 0.98f);
        nameBg.raycastTarget = false;
        speakerText = CreateText("SpeakerText", nameBadge, "", 30f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.90f, 0.44f, 1f));
        StretchFull(speakerText.rectTransform, 6f);

        // Nội dung lời thoại
        var bodyRt = CreateRectGo("DialogueBody", dialoguePanelRt);
        bodyRt.anchorMin = new Vector2(0f, 0f);
        bodyRt.anchorMax = new Vector2(1f, 1f);
        bodyRt.offsetMin = new Vector2(360f, 54f);
        bodyRt.offsetMax = new Vector2(-360f, -44f);
        bodyText = CreateText("BodyText", bodyRt, "", 32f, FontStyles.Normal, TextAlignmentOptions.TopLeft, Color.white);
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        StretchFull(bodyText.rectTransform, 0f);

        // Nhắc chạm để tiếp tục
        var promptRt = CreateRectGo("ContinuePrompt", dialoguePanelRt);
        promptRt.anchorMin = new Vector2(1f, 0f);
        promptRt.anchorMax = new Vector2(1f, 0f);
        promptRt.pivot = new Vector2(1f, 0f);
        promptRt.anchoredPosition = new Vector2(-36f, 16f);
        promptRt.sizeDelta = new Vector2(340f, 36f);
        continuePromptRoot = promptRt.gameObject;
        var promptTxt = CreateText("PromptText", promptRt, "Chạm để tiếp tục ▼", 22f, FontStyles.Bold, TextAlignmentOptions.Right, new Color(0.50f, 0.90f, 1f, 1f));
        StretchFull(promptTxt.rectTransform, 0f);

        dialoguePanelButton = dlgOuter.AddComponent<Button>();
        dialoguePanelButton.transition = Selectable.Transition.None;
        dialoguePanelButton.targetGraphic = dialogueOuterImage;

        // 4. Nút Bỏ Qua (chỉ hiện ở chế độ Interactive khi allowSkip == true)
        var skipGo = CreateRectGo("SkipButton", overlayRootRt);
        skipGo.anchorMin = new Vector2(1f, 1f);
        skipGo.anchorMax = new Vector2(1f, 1f);
        skipGo.pivot = new Vector2(1f, 1f);
        skipGo.anchoredPosition = new Vector2(-44f, -34f);
        skipGo.sizeDelta = new Vector2(210f, 66f);
        var skipOuter = skipGo.gameObject.AddComponent<Image>();
        skipOuter.color = new Color(0.55f, 0.42f, 0.88f, 0.95f);

        var skipInner = CreateRectGo("Inner", skipGo);
        StretchFull(skipInner, 3f);
        var skipBg = skipInner.gameObject.AddComponent<Image>();
        skipBg.color = new Color(0.14f, 0.09f, 0.26f, 0.96f);
        skipBg.raycastTarget = false;

        var skipTxt = CreateText("Text", skipGo, "Bỏ qua ⏭", 25f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(skipTxt.rectTransform, 4f);

        skipButton = skipGo.gameObject.AddComponent<Button>();
        skipButton.targetGraphic = skipOuter;
    }

    private void Update()
    {
        if (!gameObject.activeSelf) return;

        if (isTyping && bodyText != null)
        {
            float speed = typewriterCharsPerSecond > 0f ? typewriterCharsPerSecond : 48f;
            revealedCharCount += Time.unscaledDeltaTime * speed;
            int maxChars = fullDialogueText.Length;
            int visible = Mathf.Clamp(Mathf.FloorToInt(revealedCharCount), 0, maxChars);
            bodyText.maxVisibleCharacters = visible;
            if (visible >= maxChars)
            {
                isTyping = false;
            }
        }
    }

    public void ResetStage()
    {
        currentLeftSprite = null;
        currentRightSprite = null;
        currentBackgroundSprite = null;
    }

    public void ShowInteractiveLine(DialogueLineData line, bool allowSkip)
    {
        CapturePrefabDefaults();
        RefreshFontIfNeeded();
        gameObject.SetActive(true);
        isInteractiveMode = true;
        embeddedAvoidLeftSide = false;

        if (fullDimmerClickCatcher != null) fullDimmerClickCatcher.gameObject.SetActive(true);
        if (dialogueOuterImage != null) dialogueOuterImage.raycastTarget = true;
        SetDialoguePlacement(placeAtTop: false, avoidLeftSide: false);
        if (dialoguePanelRt != null) dialoguePanelRt.gameObject.SetActive(true);
        if (continuePromptRoot != null) continuePromptRoot.SetActive(true);
        if (skipButton != null) skipButton.gameObject.SetActive(allowSkip);

        ApplyLine(line, allowBackground: true);
    }

    public void ShowEmbeddedHint(DialogueLineData line, bool placeAtTop, bool avoidLeftSide = false)
    {
        CapturePrefabDefaults();
        RefreshFontIfNeeded();
        gameObject.SetActive(true);
        isInteractiveMode = false;
        embeddedAvoidLeftSide = avoidLeftSide;

        if (backgroundImage != null)
        {
            backgroundImage.sprite = null;
            backgroundImage.gameObject.SetActive(false);
        }

        if (fullDimmerClickCatcher != null) fullDimmerClickCatcher.gameObject.SetActive(false);
        if (dialogueOuterImage != null) dialogueOuterImage.raycastTarget = false;
        SetDialoguePlacement(placeAtTop, avoidLeftSide);
        if (dialoguePanelRt != null) dialoguePanelRt.gameObject.SetActive(true);
        if (continuePromptRoot != null) continuePromptRoot.SetActive(false);
        if (skipButton != null) skipButton.gameObject.SetActive(false);

        ApplyLine(line, allowBackground: false);
    }

    public void SetDialoguePlacement(bool placeAtTop)
    {
        SetDialoguePlacement(placeAtTop, embeddedAvoidLeftSide);
    }

    public void SetDialoguePlacement(bool placeAtTop, bool avoidLeftSide)
    {
        if (dialoguePanelRt == null) return;
        CapturePrefabDefaults();
        embeddedAvoidLeftSide = avoidLeftSide;

        if (!placeAtTop)
        {
            if (usePrefabBottomPosition && hasCapturedPrefabDefaults)
            {
                dialoguePanelRt.anchorMin = defaultBottomAnchorMin;
                dialoguePanelRt.anchorMax = defaultBottomAnchorMax;
                dialoguePanelRt.pivot = defaultBottomPivot;
                dialoguePanelRt.anchoredPosition = defaultBottomAnchoredPos;
            }
            else
            {
                dialoguePanelRt.anchorMin = new Vector2(0.5f, 0f);
                dialoguePanelRt.anchorMax = new Vector2(0.5f, 0f);
                dialoguePanelRt.pivot = new Vector2(0.5f, 0f);
                dialoguePanelRt.anchoredPosition = new Vector2(0f, panelBottomOffsetY);
            }

            if (isInteractiveMode)
            {
                RestoreInteractivePortrait(portraitLeftImage, defaultLeftPortraitPos, defaultLeftPortraitSize);
                RestoreInteractivePortrait(portraitRightImage, defaultRightPortraitPos, defaultRightPortraitSize);
            }
            else
            {
                ApplyEmbeddedPortraitRect(portraitLeftImage, isLeft: true);
                ApplyEmbeddedPortraitRect(portraitRightImage, isLeft: false);
            }
        }
        else
        {
            dialoguePanelRt.anchorMin = new Vector2(0.5f, 1f);
            dialoguePanelRt.anchorMax = new Vector2(0.5f, 1f);
            dialoguePanelRt.pivot = new Vector2(0.5f, 1f);
            dialoguePanelRt.anchoredPosition = new Vector2(0f, panelTopOffsetY);

            if (isInteractiveMode)
            {
                RestoreInteractivePortrait(portraitLeftImage, defaultLeftPortraitPos, defaultLeftPortraitSize);
                RestoreInteractivePortrait(portraitRightImage, defaultRightPortraitPos, defaultRightPortraitSize);

                // Nếu chân dung là con của DialoguePanel, bù tọa độ Y để ảnh đứng yên ở đáy màn hình chứ không bị kéo tụt lên quá mép trên
                float overlayHeight = overlayRootRt != null && overlayRootRt.rect.height > 0f
                    ? overlayRootRt.rect.height
                    : ReferenceHeight;
                float panelHeight = dialoguePanelRt.rect.height > 0f
                    ? dialoguePanelRt.rect.height
                    : dialoguePanelRt.sizeDelta.y;
                float topPanelBottomY = overlayHeight + panelTopOffsetY - panelHeight;
                float bottomPanelBottomY = usePrefabBottomPosition && hasCapturedPrefabDefaults
                    ? defaultBottomAnchoredPos.y
                    : panelBottomOffsetY;
                float yShift = -(topPanelBottomY - bottomPanelBottomY);

                ShiftPortraitForTopPanel(portraitLeftImage, defaultLeftPortraitPos, yShift);
                ShiftPortraitForTopPanel(portraitRightImage, defaultRightPortraitPos, yShift);
            }
            else
            {
                ApplyEmbeddedPortraitRect(portraitLeftImage, isLeft: true);
                ApplyEmbeddedPortraitRect(portraitRightImage, isLeft: false);
            }
        }

        if (!isInteractiveMode)
        {
            ApplyCurrentPortraits();
        }
    }

    public bool CompleteTypewriterIfActive()
    {
        if (!isTyping) return false;
        isTyping = false;
        if (bodyText != null)
        {
            bodyText.maxVisibleCharacters = fullDialogueText.Length;
        }
        return true;
    }

    public void HideAll()
    {
        isTyping = false;
        isInteractiveMode = false;
        ResetStage();
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    private void HandleAdvanceButtonClicked()
    {
        if (isInteractiveMode)
        {
            OnAdvanceRequested?.Invoke();
        }
    }

    private void HandleSkipButtonClicked()
    {
        OnSkipClicked?.Invoke();
    }

    private void ApplyLine(DialogueLineData line, bool allowBackground)
    {
        if (line == null) return;

        // 1. Bối cảnh nền
        if (allowBackground && backgroundImage != null)
        {
            if (line.ClearBackground)
            {
                currentBackgroundSprite = null;
            }
            else if (line.BackgroundOverride != null)
            {
                currentBackgroundSprite = line.BackgroundOverride;
            }

            backgroundImage.sprite = currentBackgroundSprite;
            backgroundImage.gameObject.SetActive(currentBackgroundSprite != null);
        }

        // 2. Chân dung Trái & Phải (giữ nguyên từ câu trước nếu slot không đổi hoặc Hide)
        currentLeftSprite = ResolveSlotSprite(line.LeftCharacter, currentLeftSprite);
        currentRightSprite = ResolveSlotSprite(line.RightCharacter, currentRightSprite);

        currentLeftSpeaking = line.ActiveSpeaker == DialogueActiveSpeaker.Left || line.ActiveSpeaker == DialogueActiveSpeaker.Both;
        currentRightSpeaking = line.ActiveSpeaker == DialogueActiveSpeaker.Right || line.ActiveSpeaker == DialogueActiveSpeaker.Both;

        ApplyCurrentPortraits();

        // 3. Tên người nói (hỗ trợ {player})
        string speaker = ReplacePlayerTokens(string.IsNullOrWhiteSpace(line.SpeakerName) ? "" : line.SpeakerName.Trim());
        if (speakerText != null)
        {
            speakerText.text = speaker;
        }
        if (speakerBadgeRoot != null)
        {
            speakerBadgeRoot.SetActive(!string.IsNullOrEmpty(speaker));
        }

        // 4. Lời thoại (hỗ trợ {player} + hiệu ứng gõ chữ)
        if (bodyText != null)
        {
            fullDialogueText = ReplacePlayerTokens(line.DialogueText ?? "");
            bodyText.text = fullDialogueText;
            revealedCharCount = 0f;
            bodyText.maxVisibleCharacters = 0;
            isTyping = fullDialogueText.Length > 0;
        }
    }

    private void ApplyCurrentPortraits()
    {
        if (isInteractiveMode)
        {
            ApplyPortraitImage(portraitLeftImage, currentLeftSprite, currentLeftSpeaking);
            ApplyPortraitImage(portraitRightImage, currentRightSprite, currentRightSpeaking);
            return;
        }

        // Chế độ gợi ý Tutorial: nếu chỉ có 1 nhân vật, tự đổi sang phía đối diện nút đang spotlight để không che nút.
        if (currentLeftSprite != null && currentRightSprite == null && embeddedAvoidLeftSide)
        {
            ApplyPortraitImage(portraitLeftImage, null, false);
            ApplyPortraitImage(portraitRightImage, currentLeftSprite, currentLeftSpeaking);
        }
        else if (currentRightSprite != null && currentLeftSprite == null && !embeddedAvoidLeftSide)
        {
            ApplyPortraitImage(portraitRightImage, null, false);
            ApplyPortraitImage(portraitLeftImage, currentRightSprite, currentRightSpeaking);
        }
        else
        {
            ApplyPortraitImage(portraitLeftImage, currentLeftSprite, currentLeftSpeaking);
            ApplyPortraitImage(portraitRightImage, currentRightSprite, currentRightSpeaking);
        }
    }

    private void ApplyPortraitImage(Image target, Sprite sprite, bool isSpeaking)
    {
        if (target == null) return;
        target.sprite = sprite;
        target.color = isSpeaking ? speakingPortraitColor : listeningPortraitColor;
        target.gameObject.SetActive(sprite != null);
    }

    private Sprite ResolveSlotSprite(DialoguePortraitSlot slot, Sprite previousSprite)
    {
        if (slot == null) return previousSprite;
        if (slot.Mode == DialoguePortraitSlotMode.Hide) return null;

        if (slot.PortraitOverride != null) return slot.PortraitOverride;
        if (SystemConfigManager.Instance != null && !string.IsNullOrWhiteSpace(slot.HeroId))
        {
            var stats = SystemConfigManager.Instance.GetHeroStats(slot.HeroId.Trim());
            if (stats != null)
            {
                return stats.FullBodyImage != null ? stats.FullBodyImage : stats.AvatarImage;
            }
        }

        return previousSprite;
    }

    private void RestoreInteractivePortrait(Image portrait, Vector2 defaultPos, Vector2 defaultSize)
    {
        if (portrait == null || dialoguePanelRt == null) return;
        if (portrait.transform.IsChildOf(dialoguePanelRt))
        {
            portrait.rectTransform.anchoredPosition = defaultPos;
            if (defaultSize.x > 0f && defaultSize.y > 0f)
            {
                portrait.rectTransform.sizeDelta = defaultSize;
            }
        }
    }

    private void ApplyEmbeddedPortraitRect(Image portrait, bool isLeft)
    {
        if (portrait == null || dialoguePanelRt == null) return;

        Vector2 size = new Vector2(
            embeddedPortraitSize.x > 0f ? embeddedPortraitSize.x : 340f,
            embeddedPortraitSize.y > 0f ? embeddedPortraitSize.y : 340f);
        portrait.rectTransform.sizeDelta = size;

        if (!portrait.transform.IsChildOf(dialoguePanelRt)) return;

        float overlayWidth = overlayRootRt != null && overlayRootRt.rect.width > 0f
            ? overlayRootRt.rect.width
            : ReferenceWidth;
        float panelWidth = dialoguePanelRt.rect.width > 0f
            ? dialoguePanelRt.rect.width
            : dialoguePanelRt.sizeDelta.x;
        float maxAllowedOffset = Mathf.Max(0f, (overlayWidth - panelWidth) * 0.5f - size.x * 0.5f - 16f);
        float offsetX = Mathf.Min(Mathf.Max(0f, embeddedPortraitHorizontalOffset), maxAllowedOffset);

        portrait.rectTransform.anchoredPosition = new Vector2(isLeft ? -offsetX : offsetX, 0f);
    }

    private void ShiftPortraitForTopPanel(Image portrait, Vector2 defaultPos, float yShift)
    {
        if (portrait == null || dialoguePanelRt == null) return;
        if (portrait.transform.IsChildOf(dialoguePanelRt))
        {
            portrait.rectTransform.anchoredPosition = new Vector2(defaultPos.x, defaultPos.y + yShift);
        }
    }

    private static string ReplacePlayerTokens(string raw)
    {
        if (string.IsNullOrEmpty(raw) || raw.IndexOf("{player}", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return raw;
        }

        string playerName = DefaultPlayerDisplayName;
        if (PlayerDataManager.Instance != null &&
            PlayerDataManager.Instance.Profile != null &&
            !string.IsNullOrWhiteSpace(PlayerDataManager.Instance.Profile.InGameName))
        {
            playerName = PlayerDataManager.Instance.Profile.InGameName.Trim();
        }

        return PlayerTokenRegex.Replace(raw, playerName);
    }

    private void RefreshFontIfNeeded()
    {
        if (resolvedFont != null) return;
        resolvedFont = ResolveGameFont();
        if (resolvedFont == null) return;

        var texts = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].font == null)
            {
                texts[i].font = resolvedFont;
            }
        }
    }

    private TMP_FontAsset ResolveGameFont()
    {
        var all = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].transform != null && !all[i].transform.IsChildOf(transform) && all[i].font != null)
            {
                return all[i].font;
            }
        }
        return TMP_Settings.defaultFontAsset;
    }

    private static RectTransform CreateRectGo(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static GameObject CreateCenteredBox(string name, Transform parent)
    {
        var rt = CreateRectGo(name, parent);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        return rt.gameObject;
    }

    private static void StretchFull(RectTransform rt, float padding)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padding, padding);
        rt.offsetMax = new Vector2(-padding, -padding);
    }

    private TMP_Text CreateText(
        string name,
        Transform parent,
        string content,
        float fontSize,
        FontStyles style,
        TextAlignmentOptions alignment,
        Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (resolvedFont != null) tmp.font = resolvedFont;
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
    }
}
