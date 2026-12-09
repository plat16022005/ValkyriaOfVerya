using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện chuyên biệt cho Tutorial (<c>DontDestroyOnLoad</c>, <c>sortingOrder = 999</c>):
/// - Tự ưu tiên nạp Prefab tại <c>Resources/UI/TutorialOverlay</c> để bạn tùy biến màu sắc/sprite viền, mũi tên, thanh chờ, nút Skip.
/// - Nếu chưa có Prefab thì fallback dựng hierarchy mặc định bằng code.
/// </summary>
public class TutorialOverlayView : MonoBehaviour
{
    public const string PrefabResourcePath = "UI/TutorialOverlay";

    private const float ReferenceWidth = 2960f;
    private const float ReferenceHeight = 1440f;

    public event Action OnSkipClicked;

    [Header("── Tùy Chỉnh Spotlight ──────────────────────────")]
    [SerializeField] private Color highlightBorderColor = new Color(1f, 0.85f, 0.28f, 0.96f);
    [SerializeField] private float borderThickness = 6f;
    [SerializeField] private float spotlightPadding = 14f;

    [Header("── Tham Chiếu UI (Tự Gán Khi Tạo Prefab) ────────")]
    [SerializeField] private RectTransform overlayRoot;
    [SerializeField] private GameObject dimmerGroup;
    [SerializeField] private RectTransform dimTop;
    [SerializeField] private RectTransform dimBottom;
    [SerializeField] private RectTransform dimLeft;
    [SerializeField] private RectTransform dimRight;

    [SerializeField] private GameObject highlightGroup;
    [SerializeField] private RectTransform hlTop;
    [SerializeField] private RectTransform hlBottom;
    [SerializeField] private RectTransform hlLeft;
    [SerializeField] private RectTransform hlRight;
    [SerializeField] private Image[] hlBars;
    [SerializeField] private RectTransform pointerRt;
    [SerializeField] private TMP_Text pointerText;

    [SerializeField] private GameObject waitBannerRoot;
    [SerializeField] private TMP_Text waitBannerText;
    [SerializeField] private Button skipButton;

    private TMP_FontAsset resolvedFont;
    private Vector2 pointerBasePos;
    private bool listenersBound;
    private readonly Vector3[] worldCornersBuffer = new Vector3[4];

    public static TutorialOverlayView CreateRuntimeOverlay()
    {
        TutorialOverlayView view;
        TutorialOverlayView prefab = Resources.Load<TutorialOverlayView>(PrefabResourcePath);
        if (prefab != null)
        {
            view = Instantiate(prefab);
            view.name = "TutorialOverlayCanvas";
            if (view.overlayRoot == null)
            {
                view.overlayRoot = view.GetComponent<RectTransform>();
            }
        }
        else
        {
            var rootGo = new GameObject("TutorialOverlayCanvas");
            view = rootGo.AddComponent<TutorialOverlayView>();
            view.BuildDefaultHierarchy(null);
        }

        DontDestroyOnLoad(view.gameObject);
        view.BindButtonListeners();
        view.HideAll();
        return view;
    }

    private void Awake()
    {
        if (overlayRoot == null)
        {
            overlayRoot = GetComponent<RectTransform>();
        }
        BindButtonListeners();
    }

    public void BindButtonListeners()
    {
        if (listenersBound) return;
        listenersBound = true;

        if (skipButton != null)
        {
            skipButton.gameObject.SetActive(false);
            skipButton.onClick.AddListener(HandleSkipButtonClicked);
        }
    }

    public void BuildDefaultHierarchy(TMP_FontAsset overrideFont)
    {
        var overlayCanvas = gameObject.GetComponent<Canvas>();
        if (overlayCanvas == null) overlayCanvas = gameObject.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 999;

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

        overlayRoot = GetComponent<RectTransform>();
        resolvedFont = overrideFont != null ? overrideFont : ResolveGameFont();

        // 1. 4-panel Dimmer group (cho bước HighlightClick)
        var dimGroupGo = CreateRectGo("DimmerGroup", overlayRoot);
        StretchFull(dimGroupGo, 0f);
        dimmerGroup = dimGroupGo.gameObject;

        Color dimColor = new Color(0.02f, 0.01f, 0.06f, 0.76f);
        dimTop = CreateCenteredBox("DimTop", dimGroupGo).AddComponent<Image>().rectTransform;
        dimTop.GetComponent<Image>().color = dimColor;
        dimBottom = CreateCenteredBox("DimBottom", dimGroupGo).AddComponent<Image>().rectTransform;
        dimBottom.GetComponent<Image>().color = dimColor;
        dimLeft = CreateCenteredBox("DimLeft", dimGroupGo).AddComponent<Image>().rectTransform;
        dimLeft.GetComponent<Image>().color = dimColor;
        dimRight = CreateCenteredBox("DimRight", dimGroupGo).AddComponent<Image>().rectTransform;
        dimRight.GetComponent<Image>().color = dimColor;

        // 2. Highlight Border & Pointer
        var hlGo = CreateRectGo("HighlightGroup", overlayRoot);
        StretchFull(hlGo, 0f);
        highlightGroup = hlGo.gameObject;

        hlTop = CreateBorderBar("HLTop", hlGo, highlightBorderColor);
        hlBottom = CreateBorderBar("HLBottom", hlGo, highlightBorderColor);
        hlLeft = CreateBorderBar("HLLeft", hlGo, highlightBorderColor);
        hlRight = CreateBorderBar("HLRight", hlGo, highlightBorderColor);
        hlBars = new[]
        {
            hlTop.GetComponent<Image>(),
            hlBottom.GetComponent<Image>(),
            hlLeft.GetComponent<Image>(),
            hlRight.GetComponent<Image>(),
        };

        var ptrGo = CreateCenteredBox("PointerBadge", hlGo);
        pointerRt = ptrGo.GetComponent<RectTransform>();
        pointerRt.sizeDelta = new Vector2(88f, 64f);
        pointerText = CreateText("Arrow", ptrGo.transform, "▼", 48f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.88f, 0.30f, 1f));
        StretchFull(pointerText.rectTransform, 0f);

        // 3. Status pill nhỏ cho bước WaitEvent / chờ Target xuất hiện (không chắn tương tác)
        var waitGo = CreateRectGo("WaitBanner", overlayRoot);
        waitGo.anchorMin = new Vector2(0.5f, 1f);
        waitGo.anchorMax = new Vector2(0.5f, 1f);
        waitGo.pivot = new Vector2(0.5f, 1f);
        waitGo.anchoredPosition = new Vector2(0f, -34f);
        waitGo.sizeDelta = new Vector2(680f, 64f);
        waitBannerRoot = waitGo.gameObject;
        var waitBg = waitGo.gameObject.AddComponent<Image>();
        waitBg.color = new Color(0.10f, 0.06f, 0.22f, 0.90f);
        waitBg.raycastTarget = false;
        waitBannerText = CreateText("WaitText", waitGo, "", 26f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.90f, 0.45f, 1f));
        StretchFull(waitBannerText.rectTransform, 8f);

        // 4. Nút Bỏ Qua Tutorial (góc trên bên phải)
        var skipGo = CreateRectGo("SkipButton", overlayRoot);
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

        if (highlightGroup != null && highlightGroup.activeSelf)
        {
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5.2f);
            if (hlBars != null)
            {
                for (int i = 0; i < hlBars.Length; i++)
                {
                    if (hlBars[i] != null)
                    {
                        hlBars[i].color = new Color(highlightBorderColor.r, highlightBorderColor.g, highlightBorderColor.b, pulse);
                    }
                }
            }

            if (pointerRt != null)
            {
                float bounce = Mathf.Sin(Time.unscaledTime * 6f) * 10f;
                pointerRt.anchoredPosition = pointerBasePos + new Vector2(0f, bounce);
            }
        }
    }

    public void HideAll()
    {
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    public void ShowHighlightWaiting(string bannerText, bool allowSkip)
    {
        RefreshFontIfNeeded();
        gameObject.SetActive(true);

        if (dimmerGroup != null) dimmerGroup.SetActive(false);
        if (highlightGroup != null) highlightGroup.SetActive(false);
        ApplyWaitBanner(bannerText);
        if (skipButton != null) skipButton.gameObject.SetActive(false);
    }

    public void ShowHighlightSpotlight(RectTransform targetRt, bool allowSkip, out bool targetInLowerHalf)
    {
        ShowHighlightSpotlight(targetRt, allowSkip, out targetInLowerHalf, out _);
    }

    public void ShowHighlightSpotlight(RectTransform targetRt, bool allowSkip, out bool targetInLowerHalf, out bool targetInLeftHalf)
    {
        RefreshFontIfNeeded();
        gameObject.SetActive(true);

        if (dimmerGroup != null) dimmerGroup.SetActive(true);
        if (highlightGroup != null) highlightGroup.SetActive(true);
        if (waitBannerRoot != null) waitBannerRoot.SetActive(false);
        if (skipButton != null) skipButton.gameObject.SetActive(false);

        UpdateSpotlightGeometry(targetRt, out targetInLowerHalf, out targetInLeftHalf, spotlightPadding);
    }

    /// <summary>
    /// Chỉ hiển thị viền sáng &amp; mũi tên chỉ vào mục tiêu mà KHÔNG che màn tối (cho phép người chơi kéo thả tự do sang vùng khác).
    /// </summary>
    public void ShowNonBlockingHighlight(RectTransform targetRt, bool allowSkip, out bool targetInLowerHalf, out bool targetInLeftHalf)
    {
        RefreshFontIfNeeded();
        gameObject.SetActive(true);

        if (dimmerGroup != null) dimmerGroup.SetActive(false);
        if (highlightGroup != null) highlightGroup.SetActive(true);
        if (waitBannerRoot != null) waitBannerRoot.SetActive(false);
        if (skipButton != null) skipButton.gameObject.SetActive(false);

        UpdateSpotlightGeometry(targetRt, out targetInLowerHalf, out targetInLeftHalf, spotlightPadding);
    }

    public void ShowWaitEvent(string bannerText, bool allowSkip)
    {
        RefreshFontIfNeeded();
        gameObject.SetActive(true);

        if (dimmerGroup != null) dimmerGroup.SetActive(false);
        if (highlightGroup != null) highlightGroup.SetActive(false);
        ApplyWaitBanner(bannerText);
        if (skipButton != null) skipButton.gameObject.SetActive(false);
    }

    public void UpdateSpotlightGeometry(RectTransform targetRt, out bool targetInLowerHalf, float padding = -1f)
    {
        UpdateSpotlightGeometry(targetRt, out targetInLowerHalf, out _, padding);
    }

    public void UpdateSpotlightGeometry(RectTransform targetRt, out bool targetInLowerHalf, out bool targetInLeftHalf, float padding = -1f)
    {
        targetInLowerHalf = false;
        targetInLeftHalf = false;
        if (targetRt == null || overlayRoot == null) return;

        float effectivePadding = padding >= 0f ? padding : spotlightPadding;
        float effectiveThickness = borderThickness > 0f ? borderThickness : 6f;

        targetRt.GetWorldCorners(worldCornersBuffer);

        Canvas targetCanvas = targetRt.GetComponentInParent<Canvas>();
        Camera sourceCam = null;
        if (targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            sourceCam = targetCanvas.worldCamera != null ? targetCanvas.worldCamera : Camera.main;
        }

        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;

        for (int i = 0; i < 4; i++)
        {
            Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(sourceCam, worldCornersBuffer[i]);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(overlayRoot, screenPt, null, out Vector2 localPt))
            {
                if (localPt.x < minX) minX = localPt.x;
                if (localPt.y < minY) minY = localPt.y;
                if (localPt.x > maxX) maxX = localPt.x;
                if (localPt.y > maxY) maxY = localPt.y;
            }
        }

        Rect rootRect = overlayRoot.rect;
        float cutMinX = Mathf.Clamp(minX - effectivePadding, rootRect.xMin, rootRect.xMax);
        float cutMinY = Mathf.Clamp(minY - effectivePadding, rootRect.yMin, rootRect.yMax);
        float cutMaxX = Mathf.Clamp(maxX + effectivePadding, rootRect.xMin, rootRect.xMax);
        float cutMaxY = Mathf.Clamp(maxY + effectivePadding, rootRect.yMin, rootRect.yMax);

        SetLocalRect(dimTop, rootRect.xMin, cutMaxY, rootRect.xMax, rootRect.yMax);
        SetLocalRect(dimBottom, rootRect.xMin, rootRect.yMin, rootRect.xMax, cutMinY);
        SetLocalRect(dimLeft, rootRect.xMin, cutMinY, cutMinX, cutMaxY);
        SetLocalRect(dimRight, cutMaxX, cutMinY, rootRect.xMax, cutMaxY);

        SetLocalRect(hlTop, cutMinX - effectiveThickness, cutMaxY, cutMaxX + effectiveThickness, cutMaxY + effectiveThickness);
        SetLocalRect(hlBottom, cutMinX - effectiveThickness, cutMinY - effectiveThickness, cutMaxX + effectiveThickness, cutMinY);
        SetLocalRect(hlLeft, cutMinX - effectiveThickness, cutMinY, cutMinX, cutMaxY);
        SetLocalRect(hlRight, cutMaxX, cutMinY, cutMaxX + effectiveThickness, cutMaxY);

        float centerX = (cutMinX + cutMaxX) * 0.5f;
        float centerY = (cutMinY + cutMaxY) * 0.5f;
        bool placeArrowAbove = (cutMaxY + 86f) <= rootRect.yMax;
        pointerBasePos = placeArrowAbove
            ? new Vector2(centerX, cutMaxY + 46f)
            : new Vector2(centerX, cutMinY - 46f);
        if (pointerText != null) pointerText.text = placeArrowAbove ? "▼" : "▲";
        if (pointerRt != null) pointerRt.anchoredPosition = pointerBasePos;

        targetInLowerHalf = centerY < 40f;
        targetInLeftHalf = centerX < 0f;
    }

    private void HandleSkipButtonClicked()
    {
        // Chức năng Skip chỉ giữ lại cho hội thoại (DialogueView), tắt bỏ qua ở Tutorial Overlay.
    }

    private void ApplyWaitBanner(string bannerText)
    {
        bool show = !string.IsNullOrWhiteSpace(bannerText);
        if (waitBannerRoot != null)
        {
            waitBannerRoot.SetActive(show);
        }
        if (show && waitBannerText != null)
        {
            waitBannerText.text = bannerText.Trim();
        }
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

    private static RectTransform CreateBorderBar(string name, Transform parent, Color color)
    {
        var go = CreateCenteredBox(name, parent);
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return go.GetComponent<RectTransform>();
    }

    private static void StretchFull(RectTransform rt, float padding)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padding, padding);
        rt.offsetMax = new Vector2(-padding, -padding);
    }

    private static void SetLocalRect(RectTransform rt, float xMin, float yMin, float xMax, float yMax)
    {
        if (rt == null) return;
        rt.anchoredPosition = new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
        rt.sizeDelta = new Vector2(Mathf.Max(0f, xMax - xMin), Mathf.Max(0f, yMax - yMin));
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
