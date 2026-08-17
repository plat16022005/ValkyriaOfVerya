using System;
using UnityEngine;
using TMPro;

/// <summary>
/// [View] Quản lý toàn bộ UI references của Login Scene.
/// <para>
/// Chỉ chịu trách nhiệm <b>hiển thị</b> — không chứa bất kỳ logic nghiệp vụ nào.
/// <see cref="LoginFlowController"/> gọi các method của View để cập nhật giao diện.
/// </para>
/// </summary>
public class LoginSceneView : MonoBehaviour
{
    [Header("── Loading ───────────────────────────────")]
    [SerializeField] private GameObject      loadingPanel;
    [SerializeField] private TextMeshProUGUI loadingSubText;

    [Header("── No Network Panel ─────────────────────")]
    [SerializeField] private GameObject      noNetworkPanel;
    [SerializeField] private TextMeshProUGUI noNetworkText;

    [Header("── Maintenance Panel ───────────────────")]
    [SerializeField] private GameObject      maintenancePanel;
    [SerializeField] private TextMeshProUGUI maintenanceText;

    [Header("── Update Required Panel ───────────────")]
    [SerializeField] private GameObject      updateRequiredPanel;
    [SerializeField] private TextMeshProUGUI updateRequiredText;

    [Header("── Firebase Error Panel ────────────────")]
    [SerializeField] private GameObject      firebaseErrorPanel;
    [SerializeField] private TextMeshProUGUI firebaseErrorText;
    [Header("── Character Animation ────────────────")]
    [Tooltip("Animator gắn trên Canvas — sẽ bị disable lúc đầu, enable khi load xong")]
    [SerializeField] private Animator              canvasAnimator;
    [SerializeField] private CharacterLoginSceneUI characterLoginSceneUI;
    [SerializeField] private GameObject            logoGame;
    [Header("── Login Button ───────────────────────")]
    [SerializeField] private GameObject      loginButton;

    [Header("── Audio ───────────────────────────────")]
    [SerializeField] private AudioSource     bgmAudioSource;



    // ── Events (User Input) ──────────────────────────────────────────────────
    /// <summary>
    /// Phát ra khi người dùng nhấn nút Retry trên bất kỳ error panel nào.
    /// Gán <see cref="RetryButtonClicked"/> vào nút Retry trong Inspector.
    /// </summary>
    public event Action OnRetryClicked;

    // ─────────────────────────────────────────────────────────────────────────
    private void Awake()
    {
        HideAllPanels();
        // Ngăn Canvas Animator tự chạy khi game bắt đầu
        if (canvasAnimator != null) canvasAnimator.enabled = false;
        // Đảm bảo BGM chưa phát lúc mới vào scene
        if (bgmAudioSource != null && bgmAudioSource.isPlaying) bgmAudioSource.Stop();
    }

    // ── Display Methods (called by Controller) ──────────────────────────────

    /// <summary>Cập nhật dòng text phụ bên dưới chữ LOADING.</summary>
    public void SetSubText(string text)
    {
        if (loadingSubText != null)
            loadingSubText.text = text;
    }

    /// <summary>Hiện panel thông báo mất mạng.</summary>
    public void ShowNoNetworkPanel(string message)
    {
        SetSubText("Lỗi kết nối mạng!");
        ActivatePanel(noNetworkPanel, noNetworkText, message);
    }

    /// <summary>Hiện panel thông báo bảo trì.</summary>
    public void ShowMaintenancePanel(string message)
    {
        SetSubText("Hệ thống đang bảo trì!");
        ActivatePanel(maintenancePanel, maintenanceText, message);
    }

    /// <summary>Hiện panel yêu cầu cập nhật game.</summary>
    public void ShowUpdateRequiredPanel(string message)
    {
        SetSubText("Cần cập nhật game!");
        ActivatePanel(updateRequiredPanel, updateRequiredText, message);
    }

    /// <summary>Hiện panel thông báo lỗi Firebase.</summary>
    public void ShowFirebaseErrorPanel(string message)
    {
        SetSubText("Lỗi kết nối Firebase!");
        ActivatePanel(firebaseErrorPanel, firebaseErrorText, message);
    }
    /// <summary>
    /// Gọi khi dữ liệu tải thành công:
    /// ẩn loading panel, kích hoạt Canvas Animator, hiện nút login, phát nhạc nền và bắt đầu animation nhân vật.
    /// </summary>
    public void ShowCharacterAndLoginButton()
    {
        SetPanelActive(loadingPanel, false);
        SetPanelActive(loginButton, true);

        // Bật Animator trở lại — animation mặc định của Canvas bắt đầu chạy
        if (canvasAnimator != null) canvasAnimator.enabled = true;

        // Phát nhạc nền BGM nếu có
        if (bgmAudioSource != null && !bgmAudioSource.isPlaying)
        {
            bgmAudioSource.Play();
        }

        // CharacterLoginSceneUI đếm 1.9s rồi đổi trạng thái Animator
        characterLoginSceneUI?.StartAnimation();
    }


    /// <summary>Ẩn tất cả các panel lỗi.</summary>
    public void HideAllPanels()
    {
        SetPanelActive(noNetworkPanel,      false);
        SetPanelActive(maintenancePanel,    false);
        SetPanelActive(updateRequiredPanel, false);
        SetPanelActive(firebaseErrorPanel,  false);
    }

    // ── User Input Relay (wire to Buttons in Inspector) ─────────────────────

    /// <summary>
    /// Gán method này vào sự kiện OnClick() của nút Retry trong Inspector.
    /// </summary>
    public void RetryButtonClicked() => OnRetryClicked?.Invoke();

    // ── Private Helpers ──────────────────────────────────────────────────────

    private void ActivatePanel(GameObject panel, TextMeshProUGUI label, string message)
    {
        if (panel == null)
        {
            Debug.LogError("[LoginSceneView] Một panel chưa được gán trong Inspector!");
            return;
        }
        panel.SetActive(true);
        if (label != null) label.text = message;
    }

    private static void SetPanelActive(GameObject panel, bool active)
    {
        if (panel != null) panel.SetActive(active);
    }
}
