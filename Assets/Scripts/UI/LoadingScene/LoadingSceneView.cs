using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Chịu trách nhiệm đưa giao diện màn hình Loading ra màn hình.
/// Quản lý Slider tiến trình và dòng chữ trạng thái TextMeshProUGUI.
/// TUYỆT ĐỐI KHÔNG chứa logic nghiệp vụ, không gọi Service hay Firebase.
/// </summary>
public class LoadingSceneView : MonoBehaviour
{
    [Header("── UI Elements ─────────────────────────────")]
    [Tooltip("Thanh trượt hiển thị tiến độ %")]
    [SerializeField] private Slider progressSlider;

    [Tooltip("Dòng chữ hiển thị nội dung trạng thái và %")]
    [SerializeField] private TextMeshProUGUI statusText;

    [Header("── Visual Settings ─────────────────────────")]
    [Tooltip("Tốc độ chạy mượt của thanh trượt")]
    [SerializeField] private float smoothSpeed = 3f;

    private float targetProgress = 0f;
    private float currentDisplayProgress = 0f;

    private void Awake()
    {
        // Đảm bảo Canvas của LoadingScene luôn nằm ở tầng cao nhất (che phủ BattleScene / LobbyScene khi nạp ngầm)
        Canvas canvas = GetComponent<Canvas>() ?? GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            canvas.sortingOrder = 999;
        }

        // Tự động tìm kiếm nếu chưa được gán trên Inspector
        if (progressSlider == null) progressSlider = FindAnyObjectByType<Slider>();
        if (statusText == null) statusText = FindAnyObjectByType<TextMeshProUGUI>();
    }

    private void Start()
    {
        if (progressSlider != null)
        {
            progressSlider.minValue = 0f;
            progressSlider.maxValue = 1f;
            progressSlider.value = 0f;
        }
    }

    private void Update()
    {
        // Hiệu ứng làm mượt thanh slider tránh việc nhảy số giật cục
        if (progressSlider != null && currentDisplayProgress < targetProgress)
        {
            currentDisplayProgress = Mathf.MoveTowards(currentDisplayProgress, targetProgress, Time.deltaTime * smoothSpeed);
            progressSlider.value = currentDisplayProgress;
        }
    }

    /// <summary>
    /// Đưa thông tin tiến trình và trạng thái ra màn hình.
    /// </summary>
    public void UpdateProgress(float progress, string status)
    {
        targetProgress = Mathf.Clamp01(progress);
        if (statusText != null)
        {
            int percent = Mathf.RoundToInt(targetProgress * 100f);
            statusText.text = $"{status} ({percent}%)";
        }
    }

    /// <summary>
    /// Hiển thị thông báo khi tải xong 100%.
    /// </summary>
    public void ShowComplete(string message)
    {
        targetProgress = 1f;
        if (statusText != null)
        {
            statusText.text = message;
        }
    }

    /// <summary>
    /// Hiển thị thông báo khi xảy ra lỗi.
    /// </summary>
    public void ShowError(string errorMessage)
    {
        if (statusText != null)
        {
            statusText.text = $"<color=#FF4444>{errorMessage}</color>";
        }
    }

    /// <summary>
    /// Kiểm tra xem thanh chạy thị giác đã hoàn tất 100% hay chưa.
    /// </summary>
    public bool IsAnimationComplete => currentDisplayProgress >= 0.99f;
}

