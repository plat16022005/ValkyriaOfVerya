using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// [View Helper] Gắn lên nút/UI mục tiêu để tự đăng ký <see cref="RectTransform"/> và sự kiện click vào <see cref="TutorialTargetRegistry"/>.
/// Hỗ trợ cả <see cref="Button"/> lẫn thành phần dùng <see cref="IPointerClickHandler"/> (vd: <see cref="ActionButton"/>).
/// </summary>
[DisallowMultipleComponent]
public class TutorialTarget : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private string targetKey = "";

    private RectTransform cachedRectTransform;
    private Button cachedButton;
    private bool isButtonHooked;
    private int lastNotifiedFrame = -1;

    public string TargetKey => targetKey;

    public void Configure(string key)
    {
        string clean = string.IsNullOrWhiteSpace(key) ? "" : key.Trim();
        if (string.Equals(targetKey, clean, System.StringComparison.Ordinal))
        {
            if (isActiveAndEnabled && !string.IsNullOrEmpty(targetKey))
            {
                TutorialTargetRegistry.Register(targetKey, GetRectTransform());
                HookButton();
            }
            return;
        }

        if (!string.IsNullOrEmpty(targetKey))
        {
            TutorialTargetRegistry.Unregister(targetKey, GetRectTransform());
        }

        targetKey = clean;

        if (isActiveAndEnabled && !string.IsNullOrEmpty(targetKey))
        {
            TutorialTargetRegistry.Register(targetKey, GetRectTransform());
            HookButton();
        }
    }

    private RectTransform GetRectTransform()
    {
        if (cachedRectTransform == null)
        {
            cachedRectTransform = GetComponent<RectTransform>();
        }
        return cachedRectTransform;
    }

    private void OnEnable()
    {
        if (!string.IsNullOrEmpty(targetKey))
        {
            TutorialTargetRegistry.Register(targetKey, GetRectTransform());
        }
        HookButton();
    }

    private void OnDisable()
    {
        if (!string.IsNullOrEmpty(targetKey))
        {
            TutorialTargetRegistry.Unregister(targetKey, GetRectTransform());
        }
        UnhookButton();
    }

    private void OnDestroy()
    {
        if (!string.IsNullOrEmpty(targetKey))
        {
            TutorialTargetRegistry.Unregister(targetKey, GetRectTransform());
        }
        UnhookButton();
    }

    private void HookButton()
    {
        if (cachedButton == null)
        {
            cachedButton = GetComponent<Button>();
        }
        if (cachedButton != null)
        {
            cachedButton.onClick.RemoveListener(HandleTargetButtonClicked);
            cachedButton.onClick.AddListener(HandleTargetButtonClicked);
            isButtonHooked = true;
        }
    }

    private void UnhookButton()
    {
        if (cachedButton != null && isButtonHooked)
        {
            cachedButton.onClick.RemoveListener(HandleTargetButtonClicked);
            isButtonHooked = false;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (cachedButton == null || (cachedButton.isActiveAndEnabled && cachedButton.IsInteractable()))
        {
            HandleTargetButtonClicked();
        }
    }

    private void HandleTargetButtonClicked()
    {
        if (string.IsNullOrEmpty(targetKey)) return;
        if (lastNotifiedFrame == Time.frameCount) return;
        lastNotifiedFrame = Time.frameCount;
        TutorialTargetRegistry.NotifyTargetClicked(targetKey);
    }
}
