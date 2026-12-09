using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Một thẻ thông báo nhận vật phẩm / tướng nằm trong stack của <see cref="RewardToastPopup"/>.
/// Tự xây dựng giao diện bo góc bằng mã và chạy vòng đời: Trễ vào -> Trượt/Hiện -> Giữ -> Mờ dần -> Thu gọn chiều cao để các thẻ bên dưới trượt lên mượt mà.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class RewardToastItemView : MonoBehaviour
{
    private const float CardWidth = 660f;
    private const float CardHeight = 112f;

    private RectTransform rootRect;
    private LayoutElement layoutElement;
    private CanvasGroup canvasGroup;
    private RectTransform contentRoot;

    private Image backgroundImage;
    private Image leftAccentBar;
    private Image iconFrameImage;
    private Image iconImage;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI subtitleText;
    private TextMeshProUGUI quantityText;

    private Coroutine lifecycleCoroutine;
    private Action<RewardToastItemView> onFinishedCallback;
    private bool skipToFastFade;
    private bool built;

    private static Sprite cachedRoundedSprite;

    public bool IsPlaying => lifecycleCoroutine != null;

    /// <summary>
    /// Đảm bảo hệ thống phân cấp UI của thẻ đã được khởi tạo đầy đủ.
    /// </summary>
    public void EnsureBuilt()
    {
        if (built) return;
        built = true;

        rootRect = GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(CardWidth, CardHeight);

        layoutElement = GetComponent<LayoutElement>();
        if (layoutElement == null) layoutElement = gameObject.AddComponent<LayoutElement>();
        layoutElement.preferredWidth = CardWidth;
        layoutElement.preferredHeight = CardHeight;
        layoutElement.minHeight = 0f;
        layoutElement.flexibleWidth = 0f;
        layoutElement.flexibleHeight = 0f;

        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.alpha = 0f;

        Sprite roundedSprite = GetOrCreateRoundedSprite();

        // ContentRoot nằm bên trong để trượt ngang / dịch lên mà không phá vỡ LayoutElement của Root
        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        contentGo.transform.SetParent(transform, false);
        contentRoot = contentGo.GetComponent<RectTransform>();
        contentRoot.anchorMin = Vector2.zero;
        contentRoot.anchorMax = Vector2.one;
        contentRoot.offsetMin = Vector2.zero;
        contentRoot.offsetMax = Vector2.zero;

        backgroundImage = contentGo.GetComponent<Image>();
        backgroundImage.sprite = roundedSprite;
        backgroundImage.type = Image.Type.Sliced;
        backgroundImage.color = new Color(0.07f, 0.10f, 0.17f, 0.94f);
        backgroundImage.raycastTarget = false;

        // 1. Vạch màu nhấn bên trái (theo phẩm chất / loại phần thưởng)
        var accentGo = new GameObject("LeftAccentBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        accentGo.transform.SetParent(contentRoot, false);
        var accentRt = accentGo.GetComponent<RectTransform>();
        accentRt.anchorMin = new Vector2(0f, 0.08f);
        accentRt.anchorMax = new Vector2(0f, 0.92f);
        accentRt.pivot = new Vector2(0f, 0.5f);
        accentRt.anchoredPosition = new Vector2(8f, 0f);
        accentRt.sizeDelta = new Vector2(8f, 0f);

        leftAccentBar = accentGo.GetComponent<Image>();
        leftAccentBar.sprite = roundedSprite;
        leftAccentBar.type = Image.Type.Sliced;
        leftAccentBar.raycastTarget = false;

        // 2. Khung Icon bên trái
        var frameGo = new GameObject("IconFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        frameGo.transform.SetParent(contentRoot, false);
        var frameRt = frameGo.GetComponent<RectTransform>();
        frameRt.anchorMin = new Vector2(0f, 0.5f);
        frameRt.anchorMax = new Vector2(0f, 0.5f);
        frameRt.pivot = new Vector2(0f, 0.5f);
        frameRt.anchoredPosition = new Vector2(26f, 0f);
        frameRt.sizeDelta = new Vector2(84f, 84f);

        iconFrameImage = frameGo.GetComponent<Image>();
        iconFrameImage.sprite = roundedSprite;
        iconFrameImage.type = Image.Type.Sliced;
        iconFrameImage.color = new Color(0.15f, 0.20f, 0.30f, 0.96f);
        iconFrameImage.raycastTarget = false;

        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconGo.transform.SetParent(frameRt, false);
        var iconRt = iconGo.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0.5f, 0.5f);
        iconRt.anchorMax = new Vector2(0.5f, 0.5f);
        iconRt.pivot = new Vector2(0.5f, 0.5f);
        iconRt.anchoredPosition = Vector2.zero;
        iconRt.sizeDelta = new Vector2(72f, 72f);

        iconImage = iconGo.GetComponent<Image>();
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;

        // 3. Tên sản phẩm / Tướng + phụ đề (nếu có) ở giữa
        var titleGo = new GameObject("TitleText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        titleGo.transform.SetParent(contentRoot, false);
        var titleRt = titleGo.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0f, 0f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.offsetMin = new Vector2(126f, 10f);
        titleRt.offsetMax = new Vector2(-178f, -10f);

        titleText = titleGo.GetComponent<TextMeshProUGUI>();
        titleText.fontSize = 30f;
        titleText.fontStyle = FontStyles.Bold;
        titleText.color = new Color(0.97f, 0.98f, 1f, 1f);
        titleText.alignment = TextAlignmentOptions.MidlineLeft;
        titleText.overflowMode = TextOverflowModes.Ellipsis;
        titleText.textWrappingMode = TextWrappingModes.NoWrap;
        titleText.raycastTarget = false;

        var subGo = new GameObject("SubtitleText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        subGo.transform.SetParent(contentRoot, false);
        var subRt = subGo.GetComponent<RectTransform>();
        subRt.anchorMin = new Vector2(0f, 0f);
        subRt.anchorMax = new Vector2(1f, 0f);
        subRt.pivot = new Vector2(0f, 0f);
        subRt.offsetMin = new Vector2(126f, 14f);
        subRt.offsetMax = new Vector2(-178f, 44f);

        subtitleText = subGo.GetComponent<TextMeshProUGUI>();
        subtitleText.fontSize = 20f;
        subtitleText.fontStyle = FontStyles.Bold;
        subtitleText.color = new Color(1f, 0.86f, 0.45f, 1f);
        subtitleText.alignment = TextAlignmentOptions.MidlineLeft;
        subtitleText.overflowMode = TextOverflowModes.Ellipsis;
        subtitleText.textWrappingMode = TextWrappingModes.NoWrap;
        subtitleText.raycastTarget = false;

        // 4. Số lượng nhận bên phải
        var qtyGo = new GameObject("QuantityText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        qtyGo.transform.SetParent(contentRoot, false);
        var qtyRt = qtyGo.GetComponent<RectTransform>();
        qtyRt.anchorMin = new Vector2(1f, 0f);
        qtyRt.anchorMax = new Vector2(1f, 1f);
        qtyRt.pivot = new Vector2(1f, 0.5f);
        qtyRt.anchoredPosition = new Vector2(-24f, 0f);
        qtyRt.sizeDelta = new Vector2(150f, 0f);

        quantityText = qtyGo.GetComponent<TextMeshProUGUI>();
        quantityText.fontSize = 32f;
        quantityText.fontStyle = FontStyles.Bold;
        quantityText.color = new Color(1f, 0.88f, 0.42f, 1f);
        quantityText.alignment = TextAlignmentOptions.MidlineRight;
        quantityText.textWrappingMode = TextWrappingModes.NoWrap;
        quantityText.raycastTarget = false;
    }

    /// <summary>
    /// Bắt đầu hiển thị một thẻ phần thưởng với hiệu ứng xuất hiện, giữ và mờ dần.
    /// </summary>
    public void Play(
        RewardToastEntry entry,
        TMP_FontAsset font,
        float enterDelay,
        float holdDuration,
        Action<RewardToastItemView> onFinished)
    {
        EnsureBuilt();
        StopPlaybackImmediate();

        onFinishedCallback = onFinished;
        skipToFastFade = false;

        BindEntry(entry, font);

        layoutElement.preferredHeight = CardHeight;
        canvasGroup.alpha = 0f;
        contentRoot.anchoredPosition = new Vector2(56f, 0f);
        contentRoot.localScale = new Vector3(0.92f, 0.92f, 1f);

        gameObject.SetActive(true);
        lifecycleCoroutine = StartCoroutine(LifecycleRoutine(
            Mathf.Max(0f, enterDelay),
            Mathf.Max(0.4f, holdDuration)));
    }

    /// <summary>
    /// Ép thẻ mờ dần nhanh và thu gọn ngay khi stack vượt quá giới hạn hiển thị tối đa.
    /// </summary>
    public void ForceFastFadeOut()
    {
        skipToFastFade = true;
    }

    public void StopPlaybackImmediate()
    {
        if (lifecycleCoroutine != null)
        {
            StopCoroutine(lifecycleCoroutine);
            lifecycleCoroutine = null;
        }
        skipToFastFade = false;
    }

    private void BindEntry(RewardToastEntry entry, TMP_FontAsset font)
    {
        entry ??= new RewardToastEntry();

        if (font != null)
        {
            if (titleText != null) titleText.font = font;
            if (subtitleText != null) subtitleText.font = font;
            if (quantityText != null) quantityText.font = font;
        }

        Color accent = entry.AccentColor.a > 0.01f
            ? entry.AccentColor
            : new Color(0.95f, 0.78f, 0.30f, 1f);

        if (leftAccentBar != null) leftAccentBar.color = accent;

        if (backgroundImage != null)
        {
            backgroundImage.color = entry.IsHero
                ? new Color(0.11f, 0.09f, 0.19f, 0.96f)
                : new Color(0.07f, 0.10f, 0.17f, 0.94f);
        }

        if (iconFrameImage != null)
        {
            iconFrameImage.color = Color.Lerp(new Color(0.14f, 0.18f, 0.28f, 1f), accent, 0.35f);
        }

        if (iconImage != null)
        {
            if (entry.Icon != null)
            {
                iconImage.sprite = entry.Icon;
                iconImage.color = Color.white;
                iconImage.enabled = true;
            }
            else
            {
                iconImage.sprite = null;
                iconImage.enabled = false;
            }
        }

        bool hasSubtitle = !string.IsNullOrWhiteSpace(entry.Subtitle);
        if (titleText != null)
        {
            titleText.text = string.IsNullOrWhiteSpace(entry.Title) ? "Phần thưởng" : entry.Title.Trim();
            var rt = titleText.rectTransform;
            if (hasSubtitle)
            {
                rt.offsetMin = new Vector2(126f, 44f);
                rt.offsetMax = new Vector2(-178f, -10f);
                titleText.fontSize = 28f;
            }
            else
            {
                rt.offsetMin = new Vector2(126f, 10f);
                rt.offsetMax = new Vector2(-178f, -10f);
                titleText.fontSize = 30f;
            }
        }

        if (subtitleText != null)
        {
            subtitleText.gameObject.SetActive(hasSubtitle);
            if (hasSubtitle)
            {
                subtitleText.text = entry.Subtitle.Trim();
                subtitleText.color = Color.Lerp(accent, Color.white, 0.35f);
            }
        }

        if (quantityText != null)
        {
            if (!string.IsNullOrWhiteSpace(entry.QuantityTextOverride))
            {
                quantityText.text = entry.QuantityTextOverride.Trim();
            }
            else
            {
                long qty = Math.Max(1L, entry.Quantity);
                string formatted = PlayerWalletDocument.FormatCurrency(qty);
                quantityText.text = entry.Kind == RewardToastKind.Currency
                    ? $"+{formatted}"
                    : $"x{formatted}";
            }

            quantityText.color = entry.IsHero
                ? new Color(1f, 0.86f, 0.36f, 1f)
                : new Color(0.55f, 1f, 0.70f, 1f);
        }
    }

    private IEnumerator LifecycleRoutine(float enterDelay, float holdDuration)
    {
        // Phase 0: Chờ độ trễ xếp tầng nhẹ khi hiện nhiều vật phẩm cùng lúc
        float elapsed = 0f;
        while (elapsed < enterDelay && !skipToFastFade)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        // Phase 1: Trượt vào + hiện rõ (0.22s)
        const float enterDuration = 0.22f;
        elapsed = 0f;
        while (elapsed < enterDuration && !skipToFastFade)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / enterDuration);
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);

            canvasGroup.alpha = easeOut;
            contentRoot.anchoredPosition = new Vector2(Mathf.Lerp(56f, 0f, easeOut), 0f);
            float scale = Mathf.Lerp(0.92f, 1f, easeOut);
            contentRoot.localScale = new Vector3(scale, scale, 1f);
            yield return null;
        }

        if (!skipToFastFade)
        {
            canvasGroup.alpha = 1f;
            contentRoot.anchoredPosition = Vector2.zero;
            contentRoot.localScale = Vector3.one;
        }

        // Phase 2: Giữ hiển thị
        elapsed = 0f;
        while (elapsed < holdDuration && !skipToFastFade)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        // Phase 3: Ẩn dần + trôi nhẹ lên trên
        float fadeDuration = skipToFastFade ? 0.20f : 0.50f;
        float startAlpha = canvasGroup.alpha;
        float startPosX = contentRoot.anchoredPosition.x;
        elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            float smooth = t * t * (3f - 2f * t);

            canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, smooth);
            contentRoot.anchoredPosition = new Vector2(startPosX, Mathf.Lerp(0f, 18f, smooth));
            yield return null;
        }

        canvasGroup.alpha = 0f;

        // Phase 4: Thu gọn chiều cao để các thẻ bên dưới trong stack trượt lên mượt mà
        const float collapseDuration = 0.18f;
        elapsed = 0f;
        while (elapsed < collapseDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / collapseDuration);
            float smooth = t * t * (3f - 2f * t);
            layoutElement.preferredHeight = Mathf.Lerp(CardHeight, 0f, smooth);
            yield return null;
        }

        layoutElement.preferredHeight = 0f;
        lifecycleCoroutine = null;

        var cb = onFinishedCallback;
        onFinishedCallback = null;
        cb?.Invoke(this);
    }

    private static Sprite GetOrCreateRoundedSprite()
    {
        if (cachedRoundedSprite != null) return cachedRoundedSprite;

        const int size = 64;
        const int radius = 14;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "RewardToastRoundedRect",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = 0f;
                float dy = 0f;

                if (x < radius) dx = radius - 0.5f - x;
                else if (x >= size - radius) dx = x - (size - radius - 0.5f);

                if (y < radius) dy = radius - 0.5f - y;
                else if (y >= size - radius) dy = y - (size - radius - 0.5f);

                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = dist <= radius ? Mathf.Clamp01(radius + 0.5f - dist) : 0f;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        cachedRoundedSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0u,
            SpriteMeshType.FullRect,
            new Vector4(radius, radius, radius, radius));

        return cachedRoundedSprite;
    }
}
