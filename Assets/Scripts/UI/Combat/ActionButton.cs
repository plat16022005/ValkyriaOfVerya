using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Hình dạng khung viền của nút hành động.
/// </summary>
public enum ActionButtonShape
{
    SquareOrRectangle = 0, // Dạng vuông hoặc chữ nhật (Khung viền ActionBar chuẩn)
    Circle = 1              // Dạng tròn
}

/// <summary>
/// [UI Component] Nút Hành Động (Action Button) - Dành riêng cho các nút mới thêm.
/// <para>
/// <b>Cấu Trúc Tối Giản:</b> Nút của bạn chỉ cần 1 Icon (Image) và Text (TextMeshProUGUI hoặc Text).
/// </para>
/// <para>
/// <b>Cơ Chế Hoạt Động (Zero Logic Phức Tạp):</b>
/// <list type="bullet">
///   <item><b>Nhấn vào là ON</b>: Nút và Icon chuyển sang màu VÀNG KIM (#FFE033), kích hoạt hiệu ứng ánh sáng chạy dọc viền như ActionBarUI.</item>
///   <item><b>Nhấn lại lần nữa là OFF</b>: Tắt hiệu ứng viền sáng chạy, hoàn nguyên nút và icon về màu sắc ban đầu.</item>
///   <item><b>Tự sinh viền sáng chạy</b>: Tự động tạo GameObject viền và gán Shader tia sáng chạy mà bạn KHÔNG cần tự tạo viền thủ công!</item>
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
    [Tooltip("Màu khi BẬT (Vàng kim ánh sáng rực rỡ #FFE033)")]
    [SerializeField] private Color onColor = new Color(1.0f, 0.88f, 0.22f, 1.0f);

    [Tooltip("Màu khi TẮT (Mặc định tự động sao lưu màu ban đầu)")]
    [SerializeField] private Color offColor = Color.white;

    [Header("── Thành Phần Nút (Chỉ Cần Icon & Text) ────────────")]
    [Tooltip("Ảnh Icon của nút (Tự động tìm Image nếu để trống)")]
    [SerializeField] private Image iconImage;

    [Tooltip("Text nhãn của nút (TextMeshProUGUI - Tự động tìm nếu để trống)")]
    [SerializeField] private TextMeshProUGUI labelText;

    [Tooltip("Text nhãn legacy (UnityEngine.UI.Text - Tùy chọn nếu dùng UI Text cũ)")]
    [SerializeField] private Text legacyLabelText;

    [Tooltip("Ảnh nền của Button (nếu có riêng ngoài Icon)")]
    [SerializeField] private Image buttonBackgroundImage;

    [Header("── Hiệu Ứng Viền Sáng Chạy (Border Running Light) ───")]
    [Tooltip("Hình dạng của nút: Chữ nhật / Vuông hoặc Tròn")]
    [SerializeField] private ActionButtonShape shape = ActionButtonShape.SquareOrRectangle;

    [Tooltip("Tự động sinh viền ánh sáng chạy khi BẬT nếu chưa có sẵn viền trên nút")]
    [SerializeField] private bool autoGenerateShineBorder = true;

    [Tooltip("Độ dôi ra của viền so với mép nút (Pixel offset)")]
    [SerializeField] private Vector2 borderPadding = new Vector2(2f, 2f);

    [Tooltip("Sprite viền tùy chỉnh (Để trống sẽ tự động lấy khung viền ActionBar chuẩn)")]
    [SerializeField] private Sprite customBorderSprite;

    [Tooltip("Shader ánh sáng chạy (Mặc định tự tìm 'UI/ActionButtonBorder')")]
    [SerializeField] private Shader shineBorderShader;

    [Header("── Phím Tắt & Tùy Chọn Bổ Sung ─────────────────────")]
    [Tooltip("Phím tắt bàn phím kích hoạt nhanh Toggle (Tùy chọn)")]
    [SerializeField] private KeyCode hotkey = KeyCode.None;

    [Tooltip("Hiệu ứng nảy nhẹ (Punch Scale 1.08x) khi nhấn nút")]
    [SerializeField] private bool punchScaleOnToggle = true;

    // Runtime state
    private GameObject shineBorderObj;
    private Image shineBorderImage;
    private Material shineMaterialInstance;
    private Color originalIconColor = Color.white;
    private Color originalTextColor = Color.white;
    private Color originalLegacyTextColor = Color.white;
    private Color originalButtonBgColor = Color.white;
    private bool hasCachedColors = false;
    private Vector3 baseScale = Vector3.one;
    private Coroutine punchCoroutine;
    private Button button;
    private int lastToggleFrame = -1;

    public bool IsOn => isOn;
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
        ApplyVisualState(isOn, animateScale: false);
    }

    private void OnEnable()
    {
        EnsureReferences();
        if (!hasCachedColors)
        {
            CacheOriginalColors();
        }
        ApplyVisualState(isOn, animateScale: false);
    }

    private void Update()
    {
        if (hotkey != KeyCode.None && Input.GetKeyDown(hotkey))
        {
            Toggle();
        }
    }

    /// <summary>
    /// Chuyển đổi qua lại giữa ON và OFF (Toggle).
    /// Nhấn vào là ON (chuyển vàng + viền chạy sáng), nhấn lại lần nữa là OFF (chuyển lại như cũ).
    /// </summary>
    [ContextMenu("🔄 Chuyển Đổi Trạng Thái (Toggle ON / OFF)")]
    public void Toggle()
    {
        // Chống gọi đúp trong cùng 1 frame khi cả Button.onClick và PointerClick cùng kích hoạt
        if (Time.frameCount == lastToggleFrame && Time.frameCount > 0) return;
        lastToggleFrame = Time.frameCount;

        SetOn(!isOn);
    }

    /// <summary>
    /// Thiết lập trạng thái BẬT (ON) hoặc TẮT (OFF) cho nút hành động.
    /// </summary>
    /// <param name="active">True = ON (chuyển vàng + viền chạy sáng), False = OFF (trở về màu cũ)</param>
    public void SetOn(bool active)
    {
        isOn = active;
        ApplyVisualState(isOn, animateScale: punchScaleOnToggle);
        OnToggleChanged?.Invoke(isOn);

        Debug.Log($"🔘 [ActionButton] Nút 【{gameObject.name}】 -> {(isOn ? "<color=yellow>ON (Chuyển Vàng + Viền Chạy Sáng)</color>" : "<color=white>OFF (Chuyển Lại Như Cũ)</color>")}");
    }

    [ContextMenu("🔘 Bật Nút (Toggle ON - Vàng Kim & Viền Sáng Chạy)")]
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
    /// Áp dụng màu sắc và trạng thái viền sáng chạy theo ON / OFF.
    /// </summary>
    private void ApplyVisualState(bool active, bool animateScale)
    {
        EnsureReferences();
        if (!hasCachedColors)
        {
            CacheOriginalColors();
        }
        EnsureShineBorder();

        if (active)
        {
            // ══════════════════════════════════════════════════════════════
            // TRẠNG THÁI ON: CHUYỂN SANG VÀNG KIM & VIỀN ÁNH SÁNG CHẠY
            // ══════════════════════════════════════════════════════════════
            if (iconImage != null)
            {
                iconImage.color = onColor;
            }

            if (labelText != null)
            {
                labelText.color = onColor;
            }

            if (legacyLabelText != null)
            {
                legacyLabelText.color = onColor;
            }

            if (buttonBackgroundImage != null && buttonBackgroundImage != iconImage)
            {
                buttonBackgroundImage.color = Color.Lerp(originalButtonBgColor, onColor, 0.45f);
            }

            // Kích hoạt viền sáng chạy
            if (shineBorderObj != null)
            {
                shineBorderObj.SetActive(true);
            }

            if (shineMaterialInstance != null)
            {
                shineMaterialInstance.SetFloat("_EffectMode", 2.0f); // Mode 2: Chạy tia sáng vàng kim
                shineMaterialInstance.SetFloat("_ButtonType", 1.0f);
                shineMaterialInstance.SetColor("_GoldenOnColor", onColor);
            }
        }
        else
        {
            // ══════════════════════════════════════════════════════════════
            // TRẠNG THÁI OFF: TẮT VIỀN SÁNG & HOÀN NGUYÊN VỀ MÀU CŨ BAN ĐẦU
            // ══════════════════════════════════════════════════════════════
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

            // Tắt viền sáng chạy
            if (shineBorderObj != null)
            {
                shineBorderObj.SetActive(false);
            }

            if (shineMaterialInstance != null)
            {
                shineMaterialInstance.SetFloat("_EffectMode", 0.0f);
            }
        }

        if (animateScale && gameObject.activeInHierarchy)
        {
            if (punchCoroutine != null) StopCoroutine(punchCoroutine);
            punchCoroutine = StartCoroutine(PunchScaleRoutine());
        }
    }

    /// <summary>
    /// Đảm bảo nút có GameObject Viền Sáng Chạy (ShineBorder).
    /// Tự động sinh nếu chưa có sẵn, bạn KHÔNG cần phải tự dựng viền bằng tay!
    /// </summary>
    private void EnsureShineBorder()
    {
        if (shineBorderObj != null && shineMaterialInstance != null) return;

        // 1. Tìm GameObject ShineBorder nếu đã có từ trước
        if (shineBorderObj == null)
        {
            Transform existing = transform.Find("ShineBorder") ?? 
                                 transform.Find("Border_Circle") ?? 
                                 transform.Find("Border") ?? 
                                 transform.Find("Frame");
            if (existing != null)
            {
                shineBorderObj = existing.gameObject;
                shineBorderImage = shineBorderObj.GetComponent<Image>();
            }
        }

        // 2. Nếu chưa có: Tự động sinh GameObject ShineBorder làm con của nút
        if (shineBorderObj == null && autoGenerateShineBorder)
        {
            shineBorderObj = new GameObject("ShineBorder", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            shineBorderObj.transform.SetParent(transform, false);
            shineBorderObj.transform.SetAsLastSibling();

            RectTransform rt = shineBorderObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = -borderPadding;
            rt.offsetMax = borderPadding;

            shineBorderImage = shineBorderObj.GetComponent<Image>();
            shineBorderImage.raycastTarget = false; // Tuyệt đối không cản trở click chuột của nút

            if (customBorderSprite == null)
            {
#if UNITY_EDITOR
                if (shape == ActionButtonShape.Circle)
                {
                    customBorderSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/ui_thin_border_ring-Photoroom.png")
                                        ?? UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/ActionBar_Card_Frame_Hollow.png");
                }
                else
                {
                    customBorderSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/ActionBar_Card_Frame_Hollow.png")
                                        ?? UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/ActionBar_Card_ThinBorder.png")
                                        ?? UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/ActionBar_Card_Ally_Hollow.png");
                }
#endif
            }

            if (customBorderSprite != null)
            {
                shineBorderImage.sprite = customBorderSprite;
                shineBorderImage.type = customBorderSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            }

            shineBorderObj.SetActive(false);
        }

        // 3. Khởi tạo Material riêng với Shader ánh sáng chạy UI/ActionButtonBorder
        if (shineBorderImage != null && shineMaterialInstance == null)
        {
            if (shineBorderShader == null)
            {
                shineBorderShader = Shader.Find("UI/ActionButtonBorder") ?? Shader.Find("UI/UltimateEnergyBorder");
            }

            if (shineBorderShader != null)
            {
                shineMaterialInstance = new Material(shineBorderShader);
                shineBorderImage.material = shineMaterialInstance;
            }
        }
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
                    if (img.gameObject.name == "ShineBorder" || img.gameObject.name.Contains("Border")) continue;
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

    private void OnDestroy()
    {
        if (shineMaterialInstance != null)
        {
            Destroy(shineMaterialInstance);
            shineMaterialInstance = null;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureReferences();
    }
#endif
}
