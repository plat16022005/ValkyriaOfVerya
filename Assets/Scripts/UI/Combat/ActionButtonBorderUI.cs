using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Loại nút hành động chiến đấu.
/// </summary>
public enum CombatActionButtonType
{
    NormalAttack = 0, // Đánh Thường (Viền bạc kim loại sắc sảo, năng lượng lam thanh thoát)
    ActiveSkill = 1   // Kỹ Năng Kích Hoạt / Chiến Kỹ (Viền vàng kim hổ phách, phù văn ma pháp rực lửa)
}

/// <summary>
/// Trạng thái viền của nút bấm.
/// </summary>
public enum CombatActionButtonState
{
    Normal = 0,      // Bình thường
    Ready = 1,       // Sẵn sàng dùng (Đầy đủ điều kiện / Có SP)
    Selected = 2,    // Đang được chọn / Nhấn giữ
    Disabled = 3     // Không khả dụng (Hết SP hoặc bị câm lặng/choáng)
}

/// <summary>
/// [UI Component] Điều khiển hiệu ứng phát sáng và trạng thái cho Viền Nút Kỹ Năng.
/// <para>
/// - GIỮ NGUYÊN 100% SPRITE VIỀN DO BẠN TỰ THIẾT KẾ trên Image (Không tự ý thay đổi Sprite).
/// - Khởi tạo Material riêng chạy shader <c>UI/ActionButtonBorder</c> để tạo hiệu ứng quét tia năng lượng và hào quang khi sẵn sàng.
/// - Tự động nhả trạng thái Click/Selected, không bao giờ bị kẹt màu hoặc chớp trắng sau khi bấm.
/// </para>
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
public class ActionButtonBorderUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    [Header("── Cấu Hình Nút (Button Setup) ─────────────────────")]
    [Tooltip("Chọn loại nút: Đánh Thường (NormalAttack) hoặc Kỹ Năng Kích Hoạt (ActiveSkill)")]
    [SerializeField] private CombatActionButtonType buttonType = CombatActionButtonType.NormalAttack;

    [Tooltip("Trạng thái hiện tại của nút")]
    [SerializeField] private CombatActionButtonState currentState = CombatActionButtonState.Ready;

    [Header("── Màu Sắc Trạng Thái (State Colors) ────────────────")]
    [Tooltip("Màu viền khi không đủ điểm kỹ năng / Không khả dụng (giữ viền sắc nét 100%, không bị mờ/ẩn, tĩnh lặng hoàn toàn)")]
    [SerializeField] private Color disabledColor = new Color(0.50f, 0.53f, 0.60f, 1f);

    [Header("── Tùy Chọn Shader & Hiệu Ứng (Visual Effects) ────────")]
    [Tooltip("Sử dụng Shader phát sáng hào quang UI/ActionButtonBorder (nếu tắt sẽ dùng Material mặc định của bạn)")]
    [SerializeField] private bool useCustomGlowShader = true;

    [Tooltip("Tự động xoay viền quanh tâm khi ở trạng thái ActiveSkill (Chỉ bật nếu viền dạng tròn đồng tâm)")]
    [SerializeField] private bool rotateWhenActive = false;

    [Tooltip("Tốc độ tự xoay quanh tâm (độ/giây)")]
    [SerializeField] private float rotationSpeed = 25f;

    [Tooltip("Tự động bắt sự kiện hover/press từ chuột hoặc cảm ứng")]
    [SerializeField] private bool autoHandlePointerEvents = true;

    private Image borderImage;
    private Material borderMaterialInstance;
    private Coroutine flashCoroutine;

    // Shader property IDs
    private static readonly int Prop_ButtonType = Shader.PropertyToID("_ButtonType");
    private static readonly int Prop_EffectMode = Shader.PropertyToID("_EffectMode");
    private static readonly int Prop_FlashIntensity = Shader.PropertyToID("_FlashIntensity");
    private static readonly int Prop_DisabledTint = Shader.PropertyToID("_DisabledTint");

    public CombatActionButtonType ButtonType => buttonType;
    public CombatActionButtonState CurrentState => currentState;

    public Color DisabledColor
    {
        get => disabledColor;
        set
        {
            disabledColor = value;
            UpdateVisuals();
        }
    }

    private void Awake()
    {
        borderImage = GetComponent<Image>();
        if (borderImage != null)
        {
            borderImage.raycastTarget = false; // Tránh cản trở Raycast của nút bấm bên dưới
        }

        NeutralizeAssociatedButton();
        EnsureMaterial();
        UpdateVisuals();
    }

    private void OnEnable()
    {
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }

        NeutralizeAssociatedButton();
        EnsureMaterial();

        if (borderMaterialInstance != null)
        {
            borderMaterialInstance.SetFloat(Prop_FlashIntensity, 0f);
        }

        if (currentState == CombatActionButtonState.Selected)
        {
            currentState = CombatActionButtonState.Ready;
        }

        UpdateVisuals();
    }

    private void OnDisable()
    {
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }

        if (borderMaterialInstance != null)
        {
            borderMaterialInstance.SetFloat(Prop_FlashIntensity, 0f);
        }

        if (currentState == CombatActionButtonState.Selected)
        {
            currentState = CombatActionButtonState.Ready;
        }
    }

    /// <summary>
    /// Tự động cấu hình Button liên kết (cùng GameObject, trên Cha hoặc dưới Con)
    /// để không bao giờ bị kẹt màu Selected hoặc chớp trắng sau khi nhấn chuột.
    /// </summary>
    private void NeutralizeAssociatedButton()
    {
        var btn = GetComponent<Button>() ?? GetComponentInParent<Button>() ?? GetComponentInChildren<Button>();
        if (btn != null)
        {
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            if (btn.transition == Selectable.Transition.ColorTint)
            {
                var cb = btn.colors;
                cb.selectedColor = cb.normalColor;
                btn.colors = cb;
            }
        }
    }

    private void OnDestroy()
    {
        if (borderMaterialInstance != null)
        {
            Destroy(borderMaterialInstance);
            borderMaterialInstance = null;
        }
    }

    private void Update()
    {
        // Hiệu ứng tự xoay (chỉ chạy nếu người dùng bật và là viền tròn)
        if (rotateWhenActive && buttonType == CombatActionButtonType.ActiveSkill && 
            (currentState == CombatActionButtonState.Ready || currentState == CombatActionButtonState.Selected))
        {
            transform.Rotate(0f, 0f, -rotationSpeed * Time.deltaTime);
        }
    }

    /// <summary>
    /// Đổi loại nút: Đánh thường (NormalAttack) hoặc Active Skill.
    /// Giữ nguyên hoàn toàn Sprite viền ban đầu của bạn.
    /// </summary>
    public void SetButtonType(CombatActionButtonType type)
    {
        buttonType = type;
        UpdateVisuals();
    }

    /// <summary>
    /// Cập nhật trạng thái viền: Normal, Ready, Selected, Disabled.
    /// </summary>
    public void SetState(CombatActionButtonState state)
    {
        currentState = state;
        if (currentState == CombatActionButtonState.Disabled)
        {
            if (flashCoroutine != null)
            {
                StopCoroutine(flashCoroutine);
                flashCoroutine = null;
            }
            if (borderMaterialInstance != null)
            {
                borderMaterialInstance.SetFloat(Prop_FlashIntensity, 0f);
            }
        }
        UpdateVisuals();
    }

    /// <summary>
    /// Kích hoạt hiệu ứng chớp sáng trắng tức thì (Flash) khi người chơi click nút.
    /// Tự động trả về 0 sau khi hoàn tất.
    /// </summary>
    public void TriggerClickFlash(float duration = 0.15f)
    {
        // Khi không đủ điều kiện (Disabled) thì tuyệt đối không chớp sáng
        if (currentState == CombatActionButtonState.Disabled) return;
        if (!gameObject.activeInHierarchy) return;
        if (flashCoroutine != null) StopCoroutine(flashCoroutine);
        flashCoroutine = StartCoroutine(ClickFlashRoutine(duration));
    }

    private IEnumerator ClickFlashRoutine(float duration)
    {
        float timer = duration;
        while (timer > 0f)
        {
            timer -= Time.deltaTime;
            float ratio = Mathf.Clamp01(timer / duration);
            if (borderMaterialInstance != null)
            {
                borderMaterialInstance.SetFloat(Prop_FlashIntensity, ratio);
            }
            yield return null;
        }

        if (borderMaterialInstance != null)
        {
            borderMaterialInstance.SetFloat(Prop_FlashIntensity, 0f);
        }
        flashCoroutine = null;
    }

    private void EnsureMaterial()
    {
        if (borderImage == null) borderImage = GetComponent<Image>();

        if (!useCustomGlowShader)
        {
            return;
        }

        if (borderMaterialInstance == null)
        {
            Shader shader = Shader.Find("UI/ActionButtonBorder");
            if (shader != null)
            {
                borderMaterialInstance = new Material(shader);
                borderImage.material = borderMaterialInstance;
            }
        }
        else
        {
            borderImage.material = borderMaterialInstance;
        }
    }

    private void UpdateVisuals()
    {
        if (borderImage == null) borderImage = GetComponent<Image>();
        if (borderImage == null) return;

        if (useCustomGlowShader)
        {
            if (borderMaterialInstance == null) EnsureMaterial();
            if (borderMaterialInstance != null)
            {
                borderMaterialInstance.SetFloat(Prop_ButtonType, (float)buttonType);
                borderMaterialInstance.SetFloat(Prop_EffectMode, (float)currentState);
                borderMaterialInstance.SetColor(Prop_DisabledTint, disabledColor);

                // Đảm bảo ở trạng thái Disabled hoặc khi hết flash thì cường độ nháy sáng luôn = 0
                if (currentState == CombatActionButtonState.Disabled || flashCoroutine == null)
                {
                    borderMaterialInstance.SetFloat(Prop_FlashIntensity, 0f);
                }
            }
        }

        // Đổi màu sắc theo trạng thái:
        if (currentState == CombatActionButtonState.Disabled)
        {
            borderImage.color = (useCustomGlowShader && borderMaterialInstance != null) ? Color.white : disabledColor;
        }
        else
        {
            borderImage.color = Color.white;
        }
    }

    // ── XỬ LÝ SỰ KIỆN CON TRỎ / CHUỘT ──────────────────────────

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!autoHandlePointerEvents || currentState == CombatActionButtonState.Disabled) return;
        if (borderMaterialInstance != null)
        {
            borderMaterialInstance.SetFloat("_GlowIntensity", 2.2f);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!autoHandlePointerEvents || currentState == CombatActionButtonState.Disabled) return;
        if (borderMaterialInstance != null)
        {
            borderMaterialInstance.SetFloat("_GlowIntensity", 1.6f);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!autoHandlePointerEvents || currentState == CombatActionButtonState.Disabled) return;
        TriggerClickFlash(0.12f);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        // Ngay khi nhả chuột: Tự động deselect để Unity EventSystem không giữ trạng thái Selected/Clicked
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (borderImage == null) borderImage = GetComponent<Image>();
        EnsureMaterial();
        UpdateVisuals();
    }

    [ContextMenu("⚔️ Chuyển Sang Nút Đánh Thường (Normal Attack)")]
    private void SetToNormalAttackMenu()
    {
        SetButtonType(CombatActionButtonType.NormalAttack);
    }

    [ContextMenu("🔥 Chuyển Sang Nút Active Skill")]
    private void SetToActiveSkillMenu()
    {
        SetButtonType(CombatActionButtonType.ActiveSkill);
    }
#endif
}
