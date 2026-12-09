using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Bảng nhập tên người chơi toàn cục (<c>DontDestroyOnLoad</c>, <c>sortingOrder = 1005</c>):
/// - Tự ưu tiên nạp Prefab tại <c>Resources/UI/PlayerNameInputPanel</c> để bạn tự chỉnh giao diện trong Inspector.
/// - Nếu chưa có Prefab thì fallback dựng bằng code.
/// </summary>
public class PlayerNameInputView : MonoBehaviour
{
    public const string PrefabResourcePath = "UI/PlayerNameInputPanel";

    private const float ReferenceWidth = 2960f;
    private const float ReferenceHeight = 1440f;

    public event Action<string> OnConfirmClicked;

    [Header("── Chữ Mặc Định ─────────────────────────────────")]
    [SerializeField] private string defaultTitle = "ĐẶT TÊN CHỈ HUY";
    [SerializeField] private string defaultSubtitle = "Hãy nhập tên của bạn (2–16 ký tự)";
    [SerializeField] private string defaultConfirmLabel = "XÁC NHẬN";
    [SerializeField] private string submittingLabel = "ĐANG LƯU...";

    [Header("── Tham Chiếu UI (Tự Gán Khi Tạo Prefab) ────────")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private TMP_InputField nameInputField;
    [SerializeField] private TMP_Text charCountText;
    [SerializeField] private TMP_Text errorText;
    [SerializeField] private Button confirmButton;
    [SerializeField] private TMP_Text confirmButtonText;

    private TMP_FontAsset resolvedFont;
    private bool listenersBound;

    public static PlayerNameInputView CreateRuntimeOverlay()
    {
        PlayerNameInputView view;
        PlayerNameInputView prefab = Resources.Load<PlayerNameInputView>(PrefabResourcePath);
        if (prefab != null)
        {
            view = Instantiate(prefab);
            view.name = "PlayerNameInputOverlayCanvas";
        }
        else
        {
            var rootGo = new GameObject("PlayerNameInputOverlayCanvas");
            view = rootGo.AddComponent<PlayerNameInputView>();
            view.BuildDefaultHierarchy(null);
        }

        DontDestroyOnLoad(view.gameObject);
        view.BindListeners();
        view.Hide();
        return view;
    }

    private void Awake()
    {
        BindListeners();
    }

    public void BindListeners()
    {
        if (listenersBound) return;
        listenersBound = true;

        if (confirmButton != null)
        {
            confirmButton.onClick.AddListener(HandleConfirmClicked);
        }
        if (nameInputField != null)
        {
            nameInputField.onValueChanged.AddListener(HandleInputChanged);
        }
    }

    public void BuildDefaultHierarchy(TMP_FontAsset overrideFont)
    {
        var canvas = gameObject.GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1005;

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

        var overlayRoot = GetComponent<RectTransform>();
        resolvedFont = overrideFont != null ? overrideFont : ResolveGameFont();

        // 1. Nền tối chặn bấm ra ngoài
        var backdropRt = CreateRectGo("BackdropDimmer", overlayRoot);
        StretchFull(backdropRt, 0f);
        var backdropImg = backdropRt.gameObject.AddComponent<Image>();
        backdropImg.color = new Color(0.02f, 0.01f, 0.06f, 0.78f);
        backdropImg.raycastTarget = true;

        // 2. Card nhập tên
        var cardGo = CreateCenteredBox("ModalCard", overlayRoot);
        var cardRt = cardGo.GetComponent<RectTransform>();
        cardRt.sizeDelta = new Vector2(1080f, 560f);
        var outerImg = cardGo.AddComponent<Image>();
        outerImg.color = new Color(0.76f, 0.58f, 0.98f, 0.96f);

        var innerRt = CreateRectGo("InnerBg", cardRt);
        StretchFull(innerRt, 5f);
        var innerImg = innerRt.gameObject.AddComponent<Image>();
        innerImg.color = new Color(0.08f, 0.05f, 0.16f, 0.98f);
        innerImg.raycastTarget = false;

        // Tiêu đề
        var titleRt = CreateRectGo("TitleText", cardRt);
        titleRt.anchorMin = new Vector2(0.5f, 1f);
        titleRt.anchorMax = new Vector2(0.5f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.anchoredPosition = new Vector2(0f, -44f);
        titleRt.sizeDelta = new Vector2(960f, 70f);
        titleText = AttachTmpText(titleRt.gameObject, defaultTitle, 44f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.88f, 0.38f, 1f));

        // Phụ đề
        var subRt = CreateRectGo("SubtitleText", cardRt);
        subRt.anchorMin = new Vector2(0.5f, 1f);
        subRt.anchorMax = new Vector2(0.5f, 1f);
        subRt.pivot = new Vector2(0.5f, 1f);
        subRt.anchoredPosition = new Vector2(0f, -122f);
        subRt.sizeDelta = new Vector2(940f, 52f);
        subtitleText = AttachTmpText(subRt.gameObject, defaultSubtitle, 28f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.86f, 0.84f, 0.95f, 1f));

        // 3. Ô nhập tên TMP_InputField
        var inputOuterRt = CreateRectGo("NameInputField", cardRt);
        inputOuterRt.anchorMin = new Vector2(0.5f, 0.5f);
        inputOuterRt.anchorMax = new Vector2(0.5f, 0.5f);
        inputOuterRt.pivot = new Vector2(0.5f, 0.5f);
        inputOuterRt.anchoredPosition = new Vector2(0f, 14f);
        inputOuterRt.sizeDelta = new Vector2(820f, 96f);

        var inputBorderImg = inputOuterRt.gameObject.AddComponent<Image>();
        inputBorderImg.color = new Color(0.45f, 0.34f, 0.78f, 0.95f);

        var inputFillRt = CreateRectGo("InputFill", inputOuterRt);
        StretchFull(inputFillRt, 3f);
        var inputFillImg = inputFillRt.gameObject.AddComponent<Image>();
        inputFillImg.color = new Color(0.04f, 0.03f, 0.09f, 1f);
        inputFillImg.raycastTarget = false;

        var textAreaRt = CreateRectGo("Text Area", inputOuterRt);
        textAreaRt.anchorMin = Vector2.zero;
        textAreaRt.anchorMax = Vector2.one;
        textAreaRt.offsetMin = new Vector2(28f, 12f);
        textAreaRt.offsetMax = new Vector2(-28f, -12f);
        textAreaRt.gameObject.AddComponent<RectMask2D>();

        var placeholderRt = CreateRectGo("Placeholder", textAreaRt);
        StretchFull(placeholderRt, 0f);
        var placeholderTmp = AttachTmpText(placeholderRt.gameObject, "Nhập tên tại đây...", 34f, FontStyles.Italic, TextAlignmentOptions.MidlineLeft, new Color(0.58f, 0.55f, 0.70f, 0.72f));

        var inputTextRt = CreateRectGo("Text", textAreaRt);
        StretchFull(inputTextRt, 0f);
        var inputTmp = AttachTmpText(inputTextRt.gameObject, "", 36f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Color.white);

        nameInputField = inputOuterRt.gameObject.AddComponent<TMP_InputField>();
        nameInputField.targetGraphic = inputBorderImg;
        nameInputField.textViewport = textAreaRt;
        nameInputField.textComponent = inputTmp;
        nameInputField.placeholder = placeholderTmp;
        if (resolvedFont != null) nameInputField.fontAsset = resolvedFont;
        nameInputField.characterLimit = PlayerRenameService.MaxNameLength;
        nameInputField.lineType = TMP_InputField.LineType.SingleLine;
        nameInputField.caretColor = new Color(1f, 0.88f, 0.38f, 1f);
        nameInputField.selectionColor = new Color(0.48f, 0.34f, 0.86f, 0.55f);

        // Đếm ký tự
        var countRt = CreateRectGo("CharCountText", cardRt);
        countRt.anchorMin = new Vector2(0.5f, 0.5f);
        countRt.anchorMax = new Vector2(0.5f, 0.5f);
        countRt.pivot = new Vector2(0.5f, 0.5f);
        countRt.anchoredPosition = new Vector2(0f, -52f);
        countRt.sizeDelta = new Vector2(820f, 34f);
        charCountText = AttachTmpText(countRt.gameObject, $"0 / {PlayerRenameService.MaxNameLength}", 22f, FontStyles.Normal, TextAlignmentOptions.MidlineRight, new Color(0.68f, 0.66f, 0.82f, 1f));

        // Thông báo lỗi
        var errRt = CreateRectGo("ErrorText", cardRt);
        errRt.anchorMin = new Vector2(0.5f, 0.5f);
        errRt.anchorMax = new Vector2(0.5f, 0.5f);
        errRt.pivot = new Vector2(0.5f, 0.5f);
        errRt.anchoredPosition = new Vector2(0f, -88f);
        errRt.sizeDelta = new Vector2(860f, 44f);
        errorText = AttachTmpText(errRt.gameObject, "", 25f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.42f, 0.46f, 1f));
        errorText.gameObject.SetActive(false);

        // 4. Nút Xác nhận
        var btnGo = CreateCenteredBox("ConfirmButton", cardRt);
        var btnRt = btnGo.GetComponent<RectTransform>();
        btnRt.anchorMin = new Vector2(0.5f, 0f);
        btnRt.anchorMax = new Vector2(0.5f, 0f);
        btnRt.pivot = new Vector2(0.5f, 0f);
        btnRt.anchoredPosition = new Vector2(0f, 44f);
        btnRt.sizeDelta = new Vector2(390f, 92f);

        var btnOuter = btnGo.AddComponent<Image>();
        btnOuter.color = new Color(1f, 0.80f, 0.25f, 1f);

        var btnInner = CreateRectGo("Inner", btnRt);
        StretchFull(btnInner, 4f);
        var btnInnerImg = btnInner.gameObject.AddComponent<Image>();
        btnInnerImg.color = new Color(0.28f, 0.14f, 0.54f, 1f);
        btnInnerImg.raycastTarget = false;

        var btnTextRt = CreateRectGo("ConfirmText", btnRt);
        StretchFull(btnTextRt, 6f);
        confirmButtonText = AttachTmpText(btnTextRt.gameObject, defaultConfirmLabel, 32f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);

        confirmButton = btnGo.AddComponent<Button>();
        confirmButton.targetGraphic = btnOuter;
    }

    public void Show(string customTitle, string customSubtitle, string initialValue = "")
    {
        RefreshFontIfNeeded();
        gameObject.SetActive(true);

        if (titleText != null)
        {
            titleText.text = string.IsNullOrWhiteSpace(customTitle) ? defaultTitle : customTitle.Trim();
        }
        if (subtitleText != null)
        {
            subtitleText.text = string.IsNullOrWhiteSpace(customSubtitle) ? defaultSubtitle : customSubtitle.Trim();
        }
        if (nameInputField != null)
        {
            nameInputField.text = initialValue ?? "";
            nameInputField.ActivateInputField();
        }

        UpdateCharCount(initialValue ?? "");
        ShowError("");
        SetSubmitting(false);
    }

    public void SetSubmitting(bool isSubmitting)
    {
        if (confirmButton != null)
        {
            confirmButton.interactable = !isSubmitting;
        }
        if (nameInputField != null)
        {
            nameInputField.interactable = !isSubmitting;
        }
        if (confirmButtonText != null)
        {
            confirmButtonText.text = isSubmitting ? submittingLabel : defaultConfirmLabel;
        }
    }

    public void ShowError(string message)
    {
        if (errorText == null) return;
        bool hasError = !string.IsNullOrWhiteSpace(message);
        errorText.text = hasError ? message.Trim() : "";
        errorText.gameObject.SetActive(hasError);
    }

    public void Hide()
    {
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    private void HandleConfirmClicked()
    {
        string value = nameInputField != null ? nameInputField.text : "";
        OnConfirmClicked?.Invoke(value);
    }

    private void HandleInputChanged(string current)
    {
        UpdateCharCount(current ?? "");
        ShowError("");
    }

    private void UpdateCharCount(string current)
    {
        if (charCountText == null) return;
        int len = current != null ? current.Length : 0;
        charCountText.text = $"{len} / {PlayerRenameService.MaxNameLength}";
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
        if (nameInputField != null && nameInputField.fontAsset == null)
        {
            nameInputField.fontAsset = resolvedFont;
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

    private TMP_Text AttachTmpText(
        GameObject targetGo,
        string content,
        float fontSize,
        FontStyles style,
        TextAlignmentOptions alignment,
        Color color)
    {
        var tmp = targetGo.GetComponent<TextMeshProUGUI>();
        if (tmp == null) tmp = targetGo.AddComponent<TextMeshProUGUI>();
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
