using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Component gắn trực tiếp trong Inspector cho các Popup/Panel/Button tương lai
/// để phát sự kiện cho hệ thống Tutorial mà KHÔNG cần viết thêm dòng code nào trong Gameplay/UI.
/// </summary>
[DisallowMultipleComponent]
public class TutorialEventEmitter : MonoBehaviour
{
    public enum EmitTrigger
    {
        ManualOnly = 0,
        OnEnable = 1,
        OnStart = 2,
        OnButtonClick = 3,
        OnDisable = 4
    }

    [Header("── Cấu Hình Sự Kiện Tutorial ───────────────────────")]
    [Tooltip("Mã sự kiện gửi vào TutorialService (ví dụ: panel_shop_opened, popup_upgrade_shown).")]
    [SerializeField] private string eventKey;

    [Tooltip("Thời điểm tự động phát sự kiện. Chọn ManualOnly nếu muốn gọi hàm Emit() từ UnityEvent OnClick.")]
    [SerializeField] private EmitTrigger trigger = EmitTrigger.OnEnable;

    [Tooltip("Nếu bật: ngoài NotifyEvent để qua bước WaitEvent, cũng thử kích hoạt Sequence có TriggerEventKey trùng eventKey.")]
    [SerializeField] private bool tryStartSequenceForEvent = true;

    [Tooltip("Nếu bật: mỗi GameObject chỉ phát tối đa 1 lần trong vòng đời.")]
    [SerializeField] private bool emitOnce = false;

    [Tooltip("Button nguồn khi trigger = OnButtonClick (để trống sẽ tự lấy Button trên cùng GameObject).")]
    [SerializeField] private Button targetButton;

    private bool hasEmitted;
    private Button hookedButton;

    private void Awake()
    {
        HookButtonIfNeeded();
    }

    private void OnEnable()
    {
        HookButtonIfNeeded();
        if (trigger == EmitTrigger.OnEnable)
        {
            Emit();
        }
    }

    private void Start()
    {
        if (trigger == EmitTrigger.OnStart)
        {
            Emit();
        }
    }

    private void OnDisable()
    {
        if (trigger == EmitTrigger.OnDisable)
        {
            Emit();
        }
    }

    private void OnDestroy()
    {
        UnhookButton();
    }

    /// <summary>
    /// Phát sự kiện Tutorial (có thể gọi trực tiếp từ Inspector UnityEvent hoặc tự động theo <see cref="trigger"/>).
    /// </summary>
    public void Emit()
    {
        if (string.IsNullOrWhiteSpace(eventKey)) return;
        if (emitOnce && hasEmitted) return;

        hasEmitted = true;
        string trimmedKey = eventKey.Trim();

        TutorialService.Instance.NotifyEvent(trimmedKey);

        if (tryStartSequenceForEvent)
        {
            TutorialController.EnsureInstance().TryStartTutorialForEvent(trimmedKey, gameObject.scene.name);
        }
    }

    private void HookButtonIfNeeded()
    {
        if (trigger != EmitTrigger.OnButtonClick) return;

        if (targetButton == null)
        {
            targetButton = GetComponent<Button>();
        }

        if (targetButton == null || hookedButton == targetButton) return;

        UnhookButton();
        hookedButton = targetButton;
        hookedButton.onClick.AddListener(Emit);
    }

    private void UnhookButton()
    {
        if (hookedButton != null)
        {
            hookedButton.onClick.RemoveListener(Emit);
            hookedButton = null;
        }
    }
}
