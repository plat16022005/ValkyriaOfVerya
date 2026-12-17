using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện bảng Tạm Dừng Trận Đấu (<c>PanelPause</c>) trên <c>BattleScene</c> theo chuẩn MVC 5 lớp.
/// <para>
/// Trách nhiệm thuần View:
/// - Tự động tìm <c>PanelPause</c> trong <c>ViewUI</c> nếu đã dựng sẵn, hoặc tự khởi tạo giao diện modal đồng bộ phong cách dark fantasy của game.
/// - Hiển thị tiêu đề, thông tin chế độ/ải hiện tại và 3 nút điều hướng: Tiếp tục, Đánh lại, Thoát trận đấu.
/// - Phát các sự kiện <see cref="OnResumeClicked"/>, <see cref="OnRestartClicked"/>, <see cref="OnExitClicked"/> lên <see cref="BattlePauseController"/>.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class BattlePausePanelView : MonoBehaviour
{
    [Header("── Tham Chiếu PanelPause (Tùy chọn nếu dựng sẵn) ─────")]
    [SerializeField] private GameObject panelPauseRoot;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI subtitleText;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button exitButton;
    [SerializeField] private Button closeButton;

    public event Action OnResumeClicked;
    public event Action OnRestartClicked;
    public event Action OnExitClicked;

    public bool IsVisible => panelPauseRoot != null && panelPauseRoot.activeSelf;

    private bool isInitialized;

    private static readonly Color BackdropColor = new Color(0.03f, 0.04f, 0.08f, 0.78f);
    private static readonly Color CardBgColor = new Color(0.09f, 0.10f, 0.16f, 0.97f);
    private static readonly Color CardBorderColor = new Color(0.86f, 0.70f, 0.30f, 0.90f);
    private static readonly Color ResumeBtnColor = new Color(0.16f, 0.56f, 0.42f, 1f);
    private static readonly Color RestartBtnColor = new Color(0.22f, 0.38f, 0.62f, 1f);
    private static readonly Color ExitBtnColor = new Color(0.64f, 0.20f, 0.24f, 1f);
    private static readonly Color TitleColor = new Color(1f, 0.88f, 0.42f, 1f);
    private static readonly Color SubtitleColor = new Color(0.78f, 0.82f, 0.92f, 1f);

    private void Awake()
    {
        EnsurePanelBuilt();
        BindUIEvents();
        Hide();
    }

    private void OnDestroy()
    {
        UnbindUIEvents();
    }

    public void EnsurePanelBuilt()
    {
        if (isInitialized && panelPauseRoot != null) return;

        Transform viewUiRoot = FindViewUiTransform();
        if (panelPauseRoot == null && viewUiRoot != null)
        {
            Transform existing = viewUiRoot.Find("PanelPause");
            if (existing != null)
            {
                panelPauseRoot = existing.gameObject;
                AutoBindExistingChildren(existing);
            }
        }

        if (panelPauseRoot == null)
        {
            BuildRuntimePausePanel(viewUiRoot);
        }

        isInitialized = panelPauseRoot != null;
    }

    public void Show(string subtitle, bool canRestart)
    {
        EnsurePanelBuilt();
        BindUIEvents();

        if (subtitleText != null)
        {
            subtitleText.text = string.IsNullOrWhiteSpace(subtitle) ? "Trận đấu đang tạm dừng" : subtitle;
        }

        if (restartButton != null)
        {
            restartButton.gameObject.SetActive(canRestart);
        }

        if (panelPauseRoot != null)
        {
            panelPauseRoot.transform.SetAsLastSibling();
            panelPauseRoot.SetActive(true);
        }

        SetButtonsInteractable(true);
    }

    public void Hide()
    {
        if (panelPauseRoot != null)
        {
            panelPauseRoot.SetActive(false);
        }
    }

    public void SetButtonsInteractable(bool interactable)
    {
        if (resumeButton != null) resumeButton.interactable = interactable;
        if (restartButton != null) restartButton.interactable = interactable;
        if (exitButton != null) exitButton.interactable = interactable;
    }

    private void BindUIEvents()
    {
        UnbindUIEvents();

        if (resumeButton != null) resumeButton.onClick.AddListener(HandleResumeClicked);
        if (restartButton != null) restartButton.onClick.AddListener(HandleRestartClicked);
        if (exitButton != null) exitButton.onClick.AddListener(HandleExitClicked);
        if (closeButton != null) closeButton.onClick.AddListener(HandleResumeClicked);
    }

    private void UnbindUIEvents()
    {
        if (resumeButton != null) resumeButton.onClick.RemoveListener(HandleResumeClicked);
        if (restartButton != null) restartButton.onClick.RemoveListener(HandleRestartClicked);
        if (exitButton != null) exitButton.onClick.RemoveListener(HandleExitClicked);
        if (closeButton != null) closeButton.onClick.RemoveListener(HandleResumeClicked);
    }

    private void HandleResumeClicked() => OnResumeClicked?.Invoke();
    private void HandleRestartClicked() => OnRestartClicked?.Invoke();
    private void HandleExitClicked() => OnExitClicked?.Invoke();

    private void AutoBindExistingChildren(Transform root)
    {
        if (titleText == null)
        {
            titleText = root.Find("Card/TitleText")?.GetComponent<TextMeshProUGUI>();
        }
        if (subtitleText == null)
        {
            subtitleText = root.Find("Card/SubtitleText")?.GetComponent<TextMeshProUGUI>();
        }
        if (resumeButton == null)
        {
            resumeButton = root.Find("Card/Buttons/ResumeButton")?.GetComponent<Button>();
        }
        if (restartButton == null)
        {
            restartButton = root.Find("Card/Buttons/RestartButton")?.GetComponent<Button>();
        }
        if (exitButton == null)
        {
            exitButton = root.Find("Card/Buttons/ExitButton")?.GetComponent<Button>();
        }
        if (closeButton == null)
        {
            closeButton = root.Find("Card/CloseButton")?.GetComponent<Button>();
        }
    }

    private void BuildRuntimePausePanel(Transform parentTransform)
    {
        if (parentTransform == null)
        {
            var canvas = FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
            parentTransform = canvas != null ? canvas.transform : transform;
        }

        TMP_FontAsset sharedFont = FindSharedFontAsset(parentTransform);

        panelPauseRoot = new GameObject("PanelPause", typeof(RectTransform), typeof(Image));
        panelPauseRoot.transform.SetParent(parentTransform, false);

        RectTransform rootRect = panelPauseRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        Image backdropImg = panelPauseRoot.GetComponent<Image>();
        backdropImg.color = BackdropColor;
        backdropImg.raycastTarget = true;

        // Khung viền ngoài
        GameObject borderGo = new GameObject("CardBorder", typeof(RectTransform), typeof(Image));
        borderGo.transform.SetParent(panelPauseRoot.transform, false);
        RectTransform borderRect = borderGo.GetComponent<RectTransform>();
        borderRect.anchorMin = new Vector2(0.5f, 0.5f);
        borderRect.anchorMax = new Vector2(0.5f, 0.5f);
        borderRect.sizeDelta = new Vector2(526f, 446f);
        borderGo.GetComponent<Image>().color = CardBorderColor;

        // Khung nội dung chính
        GameObject cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image));
        cardGo.transform.SetParent(panelPauseRoot.transform, false);
        RectTransform cardRect = cardGo.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(520f, 440f);
        cardGo.GetComponent<Image>().color = CardBgColor;

        VerticalLayoutGroup cardLayout = cardGo.AddComponent<VerticalLayoutGroup>();
        cardLayout.padding = new RectOffset(36, 36, 32, 32);
        cardLayout.spacing = 14f;
        cardLayout.childAlignment = TextAnchor.UpperCenter;
        cardLayout.childControlWidth = true;
        cardLayout.childControlHeight = false;
        cardLayout.childForceExpandWidth = true;
        cardLayout.childForceExpandHeight = false;

        titleText = CreateLabel("TitleText", cardGo.transform, "TẠM DỪNG", 34f, FontStyles.Bold, TitleColor, 48f, sharedFont);
        subtitleText = CreateLabel("SubtitleText", cardGo.transform, "Trận đấu đang tạm dừng", 20f, FontStyles.Normal, SubtitleColor, 32f, sharedFont);

        // Đường kẻ phân cách
        GameObject divider = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        divider.transform.SetParent(cardGo.transform, false);
        divider.GetComponent<Image>().color = new Color(CardBorderColor.r, CardBorderColor.g, CardBorderColor.b, 0.45f);
        LayoutElement divLayout = divider.GetComponent<LayoutElement>();
        divLayout.preferredHeight = 2f;
        divLayout.minHeight = 2f;

        // Nhóm nút
        GameObject buttonsGo = new GameObject("Buttons", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        buttonsGo.transform.SetParent(cardGo.transform, false);
        VerticalLayoutGroup btnLayout = buttonsGo.GetComponent<VerticalLayoutGroup>();
        btnLayout.spacing = 14f;
        btnLayout.padding = new RectOffset(12, 12, 10, 0);
        btnLayout.childAlignment = TextAnchor.MiddleCenter;
        btnLayout.childControlWidth = true;
        btnLayout.childControlHeight = false;
        btnLayout.childForceExpandWidth = true;
        btnLayout.childForceExpandHeight = false;

        resumeButton = CreateButton("ResumeButton", buttonsGo.transform, "Tiếp tục trận đấu", ResumeBtnColor, sharedFont);
        restartButton = CreateButton("RestartButton", buttonsGo.transform, "Đánh lại", RestartBtnColor, sharedFont);
        exitButton = CreateButton("ExitButton", buttonsGo.transform, "Thoát trận đấu", ExitBtnColor, sharedFont);
    }

    private static TextMeshProUGUI CreateLabel(
        string name,
        Transform parent,
        string content,
        float fontSize,
        FontStyles style,
        Color color,
        float height,
        TMP_FontAsset font)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        LayoutElement le = go.GetComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;

        return tmp;
    }

    private static Button CreateButton(string name, Transform parent, string label, Color bgColor, TMP_FontAsset font)
    {
        GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        btnGo.transform.SetParent(parent, false);

        Image bg = btnGo.GetComponent<Image>();
        bg.color = bgColor;

        Button btn = btnGo.GetComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        btn.colors = colors;

        LayoutElement le = btnGo.GetComponent<LayoutElement>();
        le.preferredHeight = 62f;
        le.minHeight = 62f;

        GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(btnGo.transform, false);
        RectTransform txtRect = txtGo.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = Vector2.zero;
        txtRect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = label;
        tmp.fontSize = 24f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        return btn;
    }

    private static TMP_FontAsset FindSharedFontAsset(Transform root)
    {
        if (root != null)
        {
            var localTmp = root.GetComponentInChildren<TextMeshProUGUI>(true);
            if (localTmp != null && localTmp.font != null) return localTmp.font;
        }

        var anyTmp = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        return anyTmp != null ? anyTmp.font : null;
    }

    private static Transform FindViewUiTransform()
    {
        var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        foreach (var tf in allTransforms)
        {
            if (tf != null && tf.name.Equals("ViewUI", StringComparison.OrdinalIgnoreCase) && tf.gameObject.scene.isLoaded)
            {
                return tf;
            }
        }
        return null;
    }
}
