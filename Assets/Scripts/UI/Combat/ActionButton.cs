using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Hình dạng khung viền của nút hành động (giữ lại để tương thích serialization cũ).
/// </summary>
public enum ActionButtonShape
{
    SquareOrRectangle = 0,
    Circle = 1
}

/// <summary>
/// [UI Component] Nút Hành Động (Action Button).
/// <para>
/// <b>Cơ Chế Hoạt Động:</b>
/// <list type="bullet">
///   <item><b>Không tự sinh viền</b>: Loại bỏ hoàn toàn việc tự sinh GameObject Border/Shader phức tạp.</item>
///   <item><b>Nhấn vào là ON</b>: Nút/Icon chuyển sang màu VÀNG KIM và nhấp nháy (breathing pulse) êm ái, tốc độ vừa phải không quá nhanh.</item>
///   <item><b>Nhấn lại lần nữa là OFF</b>: Dừng nhấp nháy, hoàn nguyên nút và icon về màu sắc ban đầu.</item>
/// </list>
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class ActionButton : MonoBehaviour, IPointerClickHandler, IPointerDownHandler
{
    [Header("── Trạng Thái Nút (Toggle State) ───────────────────")]
    [Tooltip("Trạng thái hiện tại: Đang BẬT (ON) hay TẮT (OFF)")]
    [SerializeField] private bool isOn = false;

    [Header("── Màu Sắc Chuyển Đổi (State Colors) ───────────────")]
    [Tooltip("Màu khi BẬT (Vàng kim ánh sáng #FFE033)")]
    [SerializeField] private Color onColor = new Color(1.0f, 0.88f, 0.22f, 1.0f);

    [Tooltip("Màu khi TẮT (Mặc định tự động sao lưu màu ban đầu)")]
    [SerializeField] private Color offColor = Color.white;

    [Header("── Hiệu Ứng Nhấp Nháy Vàng (Pulse / Blink) ───────────")]
    [Tooltip("Tốc độ nhấp nháy vàng khi BẬT (ko nhanh quá, radian/giây ~ 3.2 rad/s tương đương ~1.9s một chu kỳ)")]
    [SerializeField] private float blinkSpeed = 3.2f;

    [Tooltip("Độ mờ tối thiểu của màu vàng khi nhấp nháy (0.35 - 0.45 để ánh vàng lên xuống êm dịu)")]
    [SerializeField] [Range(0.1f, 0.9f)] private float minBlinkAlphaRatio = 0.4f;

    [Header("── Thành Phần Nút (Chỉ Cần Icon & Text) ────────────")]
    [Tooltip("Ảnh Icon của nút (Tự động tìm Image nếu để trống)")]
    [SerializeField] private Image iconImage;

    [Tooltip("Text nhãn của nút (TextMeshProUGUI - Tự động tìm nếu để trống)")]
    [SerializeField] private TextMeshProUGUI labelText;

    [Tooltip("Text nhãn legacy (UnityEngine.UI.Text - Tùy chọn nếu dùng UI Text cũ)")]
    [SerializeField] private Text legacyLabelText;

    [Tooltip("Ảnh nền của Button (nếu có riêng ngoài Icon)")]
    [SerializeField] private Image buttonBackgroundImage;

    [Header("── Phím Tắt & Tùy Chọn Bổ Sung ─────────────────────")]
    [Tooltip("Phím tắt bàn phím kích hoạt nhanh Toggle (Tùy chọn)")]
    [SerializeField] private KeyCode hotkey = KeyCode.None;

    [Tooltip("Hiệu ứng nảy nhẹ (Punch Scale 1.08x) khi nhấn nút")]
    [SerializeField] private bool punchScaleOnToggle = true;

    // Runtime state
    private Color originalIconColor = Color.white;
    private Color originalTextColor = Color.white;
    private Color originalLegacyTextColor = Color.white;
    private Color originalButtonBgColor = Color.white;
    private bool hasCachedColors = false;
    private Vector3 baseScale = Vector3.one;
    private Coroutine punchCoroutine;
    private Coroutine blinkCoroutine;
    private Button button;
    private int lastToggleFrame = -1;
    private bool isLocked = false;

    public bool IsOn => isOn;
    public bool IsLocked => isLocked;
    public Color OnColor => onColor;
    public Image IconImage => iconImage;
    public TextMeshProUGUI LabelText => labelText;

    public event Action<bool> OnToggleChanged;

    private void Awake()
    {
        baseScale = transform.localScale;
        EnsureReferences();
        CacheOriginalColors();
        SetupButtonListener();
        CleanUnwantedBorders();
        ApplyVisualState(isOn, animateScale: false);
    }

    private void OnEnable()
    {
        EnsureReferences();
        if (!hasCachedColors)
        {
            CacheOriginalColors();
        }
        CleanUnwantedBorders();
        ApplyVisualState(isOn, animateScale: false);
    }

    private void OnDisable()
    {
        StopBlinking();
        if (punchCoroutine != null)
        {
            StopCoroutine(punchCoroutine);
            punchCoroutine = null;
        }
        transform.localScale = baseScale;
    }

    private void Update()
    {
        if (!isLocked && hotkey != KeyCode.None && Input.GetKeyDown(hotkey))
        {
            Toggle();
        }
    }

    public void SetLocked(bool locked)
    {
        isLocked = locked;
        if (button == null) button = GetComponent<Button>();
        if (button != null)
        {
            button.interactable = !locked;
        }
    }

    /// <summary>
    /// Chuyển đổi qua lại giữa ON và OFF (Toggle).
    /// Nhấn vào là ON (làm vàng nút + nhấp nháy êm ái), nhấn lại lần nữa là OFF (trở lại như cũ).
    /// </summary>
    [ContextMenu("🔄 Chuyển Đổi Trạng Thái (Toggle ON / OFF)")]
    public void Toggle()
    {
        if (isLocked) return;

        // Chống gọi đúp trong cùng 1 frame khi cả Button.onClick và PointerClick cùng kích hoạt
        if (Time.frameCount == lastToggleFrame && Time.frameCount > 0) return;
        lastToggleFrame = Time.frameCount;

        SetOn(!isOn);
    }

    /// <summary>
    /// Thiết lập trạng thái BẬT (ON) hoặc TẮT (OFF) cho nút hành động.
    /// </summary>
    /// <param name="active">True = ON (vàng + nhấp nháy ko nhanh), False = OFF (trở về ban đầu)</param>
    /// <param name="notify">Có bắn sự kiện OnToggleChanged hay không (mặc định true)</param>
    public void SetOn(bool active, bool notify = true)
    {
        if (isOn == active) return;

        isOn = active;
        ApplyVisualState(isOn, animateScale: punchScaleOnToggle);
        if (notify)
        {
            OnToggleChanged?.Invoke(isOn);
        }

        Debug.Log($"🔘 [ActionButton] Nút 【{gameObject.name}】 -> {(isOn ? "<color=yellow>ON (Làm Vàng + Nhấp Nháy)</color>" : "<color=white>OFF (Trở Về Ban Đầu)</color>")}");
    }

    [ContextMenu("🔘 Bật Nút (Toggle ON - Vàng & Nhấp Nháy)")]
    public void TurnOn()
    {
        SetOn(true);
    }

    [ContextMenu("⚪ Tắt Nút (Toggle OFF - Trở Về Ban Đầu)")]
    public void TurnOff()
    {
        SetOn(false);
    }

    /// <summary>
    /// Dọn dẹp triệt để các GameObject viền (ShineBorder / Border_Circle) nếu đã từng tạo trước đây.
    /// </summary>
    private void CleanUnwantedBorders()
    {
        Transform[] potentialBorders = new Transform[]
        {
            transform.Find("ShineBorder"),
            transform.Find("Border_Circle"),
            transform.Find("Border")
        };

        foreach (var borderTf in potentialBorders)
        {
            if (borderTf != null)
            {
                borderTf.gameObject.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(borderTf.gameObject);
                }
            }
        }
    }

    /// <summary>
    /// Áp dụng màu sắc và trạng thái nhấp nháy theo ON / OFF.
    /// </summary>
    private void ApplyVisualState(bool active, bool animateScale)
    {
        EnsureReferences();
        if (!hasCachedColors)
        {
            CacheOriginalColors();
        }

        CleanUnwantedBorders();

        if (active)
        {
            // ══════════════════════════════════════════════════════════════
            // TRẠNG THÁI ON: LÀM VÀNG NÚT & KÍCH HOẠT NHẤP NHÁY (KO NHANH)
            // ══════════════════════════════════════════════════════════════
            SetDirectColor(onColor);
            StartBlinking();
        }
        else
        {
            // ══════════════════════════════════════════════════════════════
            // TRẠNG THÁI OFF: DỪNG NHẤP NHÁY & HOÀN NGUYÊN VỀ MÀU CŨ BAN ĐẦU
            // ══════════════════════════════════════════════════════════════
            StopBlinking();
            RestoreOriginalColors();
        }

        if (animateScale && gameObject.activeInHierarchy)
        {
            if (punchCoroutine != null) StopCoroutine(punchCoroutine);
            punchCoroutine = StartCoroutine(PunchScaleRoutine());
        }
    }

    private void SetDirectColor(Color color)
    {
        if (iconImage != null)
        {
            iconImage.color = color;
        }

        if (labelText != null)
        {
            labelText.color = color;
        }

        if (legacyLabelText != null)
        {
            legacyLabelText.color = color;
        }

        if (buttonBackgroundImage != null && buttonBackgroundImage != iconImage)
        {
            buttonBackgroundImage.color = Color.Lerp(originalButtonBgColor, color, 0.45f);
        }
    }

    private void RestoreOriginalColors()
    {
        if (iconImage != null)
        {
            iconImage.color = originalIconColor;
        }

        if (labelText != null)
        {
            labelText.color = originalTextColor;
        }

        if (legacyLabelText != null)
        {
            legacyLabelText.color = originalLegacyTextColor;
        }

        if (buttonBackgroundImage != null && buttonBackgroundImage != iconImage)
        {
            buttonBackgroundImage.color = originalButtonBgColor;
        }
    }

    private void StartBlinking()
    {
        StopBlinking();
        if (gameObject.activeInHierarchy)
        {
            blinkCoroutine = StartCoroutine(BlinkRoutine());
        }
    }

    private void StopBlinking()
    {
        if (blinkCoroutine != null)
        {
            StopCoroutine(blinkCoroutine);
            blinkCoroutine = null;
        }
    }

    /// <summary>
    /// Coroutine nhấp nháy màu vàng nhịp nhàng, tốc độ vừa phải, không quá nhanh.
    /// </summary>
    private IEnumerator BlinkRoutine()
    {
        while (isOn)
        {
            // Dao động hình sin êm dịu từ 0 tới 1 theo unscaledTime (chu kỳ ~ 1.9 giây)
            float t = (Mathf.Sin(Time.unscaledTime * blinkSpeed) + 1.0f) * 0.5f;

            // Màu dịu (dim) khi nhịp xuống: giữ sắc thái vàng kim ấm, giảm alpha & độ sáng nhẹ
            Color dimColor = new Color(onColor.r * 0.75f, onColor.g * 0.75f, onColor.b * 0.25f, onColor.a * minBlinkAlphaRatio);
            Color currentColor = Color.Lerp(dimColor, onColor, Mathf.SmoothStep(0f, 1f, t));

            if (iconImage != null)
            {
                iconImage.color = currentColor;
            }

            if (labelText != null)
            {
                labelText.color = currentColor;
            }

            if (legacyLabelText != null)
            {
                legacyLabelText.color = currentColor;
            }

            if (buttonBackgroundImage != null && buttonBackgroundImage != iconImage)
            {
                buttonBackgroundImage.color = Color.Lerp(originalButtonBgColor, currentColor, 0.5f);
            }

            yield return null;
        }

        blinkCoroutine = null;
    }

    private IEnumerator PunchScaleRoutine()
    {
        float duration = 0.16f;
        float elapsed = 0f;
        Vector3 targetScale = baseScale * 1.08f;

        while (elapsed < duration * 0.5f)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / (duration * 0.5f);
            transform.localScale = Vector3.Lerp(baseScale, targetScale, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < duration * 0.5f)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / (duration * 0.5f);
            transform.localScale = Vector3.Lerp(targetScale, baseScale, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        transform.localScale = baseScale;
        punchCoroutine = null;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (isLocked) return;

        Toggle();
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
    }

    private void SetupButtonListener()
    {
        if (button == null) button = GetComponent<Button>();
        if (button != null)
        {
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;

            button.onClick.RemoveListener(HandleButtonClick);
            button.onClick.AddListener(HandleButtonClick);
        }
    }

    private void HandleButtonClick()
    {
        if (isLocked) return;

        Toggle();
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private void CacheOriginalColors()
    {
        if (hasCachedColors) return;

        if (iconImage != null)
        {
            originalIconColor = iconImage.color;
            offColor = originalIconColor;
        }

        if (labelText != null)
        {
            originalTextColor = labelText.color;
        }

        if (legacyLabelText != null)
        {
            originalLegacyTextColor = legacyLabelText.color;
        }

        if (buttonBackgroundImage != null)
        {
            originalButtonBgColor = buttonBackgroundImage.color;
        }

        hasCachedColors = true;
    }

    /// <summary>
    /// Tự động tìm kiếm Icon (Image) và Text trên GameObject hoặc các con.
    /// </summary>
    [ContextMenu("🔍 Tự Động Tìm Tham Chiếu (Auto-Find)")]
    public void EnsureReferences()
    {
        if (button == null) button = GetComponent<Button>();

        // 1. Tìm Icon Image
        if (iconImage == null)
        {
            Transform iconTf = transform.Find("Icon") ?? 
                              transform.Find("ImageSkill") ?? 
                              transform.Find("SkillIcon") ?? 
                              transform.Find("Image");
            if (iconTf != null)
            {
                iconImage = iconTf.GetComponent<Image>();
            }

            if (iconImage == null)
            {
                Image[] allImgs = GetComponentsInChildren<Image>(true);
                foreach (var img in allImgs)
                {
                    if (img.gameObject.name.Contains("Border") ||
                        img.gameObject.name.Contains("Shine") ||
                        img.gameObject.name.Contains("Panel") ||
                        img.gameObject.name.Contains("Lock"))
                    {
                        continue;
                    }
                    if (img.transform.parent != null &&
                        (img.transform.parent.name.Contains("Panel") ||
                         img.transform.parent.name.Contains("Lock")))
                    {
                        continue;
                    }
                    if (img.gameObject != gameObject)
                    {
                        iconImage = img;
                        break;
                    }
                }

                if (iconImage == null && allImgs.Length > 0)
                {
                    iconImage = allImgs[0];
                }
            }
        }

        // 2. Tìm Text (TextMeshPro hoặc Legacy Text)
        if (labelText == null)
        {
            labelText = GetComponentInChildren<TextMeshProUGUI>(true);
        }
        if (labelText == null && legacyLabelText == null)
        {
            legacyLabelText = GetComponentInChildren<Text>(true);
        }

        // 3. Tìm Background Image nếu có riêng ngoài Icon
        if (buttonBackgroundImage == null)
        {
            Image rootImg = GetComponent<Image>();
            if (rootImg != null && rootImg != iconImage)
            {
                buttonBackgroundImage = rootImg;
            }
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureReferences();
    }
#endif
}
