using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;

/// <summary>
/// [View] Quản lý toàn bộ UI references của Login Scene bao gồm các panel Đăng nhập, Đăng ký và Quên mật khẩu.
/// Chỉ chịu trách nhiệm <b>hiển thị</b> — không chứa bất kỳ logic nghiệp vụ nào.
/// </summary>
public class LoginSceneView : MonoBehaviour
{
    [Header("── Loading ───────────────────────────────")]
    [SerializeField] private GameObject      loadingPanel;
    [SerializeField] private TextMeshProUGUI loadingSubText;

    [Header("── Error Panels ─────────────────────────")]
    [SerializeField] private GameObject      noNetworkPanel;
    [SerializeField] private TextMeshProUGUI noNetworkText;
    [SerializeField] private GameObject      maintenancePanel;
    [SerializeField] private TextMeshProUGUI maintenanceText;
    [SerializeField] private GameObject      updateRequiredPanel;
    [SerializeField] private TextMeshProUGUI updateRequiredText;
    [SerializeField] private GameObject      firebaseErrorPanel;
    [SerializeField] private TextMeshProUGUI firebaseErrorText;

    [Header("── Character Animation & BGM ────────────")]
    [Tooltip("Animator gắn trên Canvas — sẽ bị disable lúc đầu, enable khi load xong")]
    [SerializeField] private Animator              canvasAnimator;
    [SerializeField] private Animator              logoAnimator;
    [SerializeField] private CharacterLoginSceneUI characterLoginSceneUI;
    [SerializeField] private LogoLoginSceneUI      logoLoginSceneUI;
    [SerializeField] private GameObject            logoGame;
    [SerializeField] private GameObject            loginButton;
    [SerializeField] private Button                guestLoginButton;
    [SerializeField] private AudioSource     bgmAudioSource;

    [Header("── Login Form Panel ──────────────────────")]
    [SerializeField] private GameObject      panelLogin;
    [SerializeField] private TMP_InputField  loginEmailInput;
    [SerializeField] private TMP_InputField  loginPasswordInput;
    [SerializeField] private TextMeshProUGUI loginErrorText;
    [SerializeField] private GameObject      loginLoadingIndicator;
    [SerializeField] private Button          submitLoginButton;
    [SerializeField] private Button          googleLoginButton;
    [SerializeField] private Button          backButton;
    [SerializeField] private Button          openRegisterButton;
    [SerializeField] private Button          openForgotPasswordButton;

    [Header("── Register Form Panel ───────────────────")]
    [SerializeField] private GameObject      panelRegister;
    [SerializeField] private TMP_InputField  registerUsernameInput;
    [SerializeField] private TMP_InputField  registerEmailInput;
    [SerializeField] private TMP_InputField  registerPasswordInput;
    [SerializeField] private TMP_InputField  registerRePasswordInput;
    [SerializeField] private TextMeshProUGUI registerErrorText;
    [SerializeField] private GameObject      registerLoadingIndicator;
    [SerializeField] private Button          submitRegisterButton;
    [SerializeField] private Button          registerBackToLoginButton;

    [Header("── Forgot Password Form Panel ───────────")]
    [SerializeField] private GameObject      panelForgotPassword;
    [SerializeField] private TMP_InputField  forgotEmailInput;
    [SerializeField] private TextMeshProUGUI forgotStatusText;
    [SerializeField] private GameObject      forgotLoadingIndicator;
    [SerializeField] private Button          submitForgotButton;
    [SerializeField] private Button          forgotBackToLoginButton;

    [Header("── Enter Game Panel ────────────────────")]
    [SerializeField] private GameObject EnterGame;
    [SerializeField] private Button     logoutButton;

    [Header("── Notice Dialog Popup ───────────────────")]
    [SerializeField] private GameObject      noticeDialogPanel;
    [SerializeField] private TextMeshProUGUI noticeTitleText;
    [SerializeField] private TextMeshProUGUI noticeMessageText;
    [SerializeField] private Button          noticeCloseButton;

    // ── Events (User Action Relay to Controller) ─────────────────────────────
    public event Action OnRetryClicked;
    public event Action<string, string> OnSubmitLogin;
    public event Action OnSubmitGoogleLogin;
    public event Action<string, string, string, string> OnSubmitRegister;
    public event Action<string> OnSubmitForgotPassword;
    public event Action OnOpenRegisterClicked;
    public event Action OnOpenForgotPasswordClicked;
    public event Action OnBackToLoginClicked;
    public event Action OnLogoutClicked;
    public event Action OnSubmitGuestLogin;

    // ─────────────────────────────────────────────────────────────────────────
    private void Awake()
    {
        HideAllPanels();
        HideAuthFormPanels();
        HideNoticeDialog();

        if (canvasAnimator != null) canvasAnimator.enabled = false;
        if (logoAnimator != null) logoAnimator.enabled = false;
        if (bgmAudioSource != null && bgmAudioSource.isPlaying) bgmAudioSource.Stop();

        // Gán sự kiện click nút bấm UI
        if (submitLoginButton != null) submitLoginButton.onClick.AddListener(OnLoginClick);
        if (googleLoginButton != null)  googleLoginButton.onClick.AddListener(() => OnSubmitGoogleLogin?.Invoke());
        if (guestLoginButton != null)   guestLoginButton.onClick.AddListener(() => OnSubmitGuestLogin?.Invoke());
        if (backButton != null) backButton.onClick.AddListener(CloseAuthFormPanels);
        if (openRegisterButton != null) openRegisterButton.onClick.AddListener(() => OnOpenRegisterClicked?.Invoke());
        if (openForgotPasswordButton != null) openForgotPasswordButton.onClick.AddListener(() => OnOpenForgotPasswordClicked?.Invoke());

        if (submitRegisterButton != null) submitRegisterButton.onClick.AddListener(OnRegisterClick);
        if (registerBackToLoginButton != null) registerBackToLoginButton.onClick.AddListener(() => OnBackToLoginClicked?.Invoke());

        if (submitForgotButton != null) submitForgotButton.onClick.AddListener(OnForgotPasswordClick);
        if (forgotBackToLoginButton != null) forgotBackToLoginButton.onClick.AddListener(() => OnBackToLoginClicked?.Invoke());

        if (logoutButton != null) logoutButton.onClick.AddListener(() => OnLogoutClicked?.Invoke());
        if (noticeCloseButton != null) noticeCloseButton.onClick.AddListener(HideNoticeDialog);
    }

    // ── Navigation Methods ───────────────────────────────────────────────────

    public void ShowLoginPanel()
    {
        SwitchToPanel(panelLogin, ClearLoginError);
    }

    public void ShowRegisterPanel()
    {
        SwitchToPanel(panelRegister, ClearRegisterError);
    }

    public void ShowForgotPasswordPanel()
    {
        SwitchToPanel(panelForgotPassword, ClearForgotStatus);
    }

    public void CloseAuthFormPanels()
    {
        SwitchToPanel(null);
    }

    public void HideAuthFormPanels()
    {
        SetPanelActive(panelLogin, false);
        SetPanelActive(panelRegister, false);
        SetPanelActive(panelForgotPassword, false);
    }

    private void SwitchToPanel(GameObject targetPanel, Action onOpened = null)
    {
        GameObject currentPanel = GetActiveAuthPanel();

        if (currentPanel == null || currentPanel == targetPanel)
        {
            HideAuthFormPanels();
            if (targetPanel != null) SetPanelActive(targetPanel, true);
            onOpened?.Invoke();
            return;
        }

        InputFormLoginSceneUI currentFormUI = currentPanel.GetComponent<InputFormLoginSceneUI>();
        if (currentFormUI != null)
        {
            currentFormUI.HideFormWithAnimation(() =>
            {
                HideAuthFormPanels();
                if (targetPanel != null) SetPanelActive(targetPanel, true);
                onOpened?.Invoke();
            });
        }
        else
        {
            HideAuthFormPanels();
            if (targetPanel != null) SetPanelActive(targetPanel, true);
            onOpened?.Invoke();
        }
    }

    private GameObject GetActiveAuthPanel()
    {
        if (panelLogin != null && panelLogin.activeSelf) return panelLogin;
        if (panelRegister != null && panelRegister.activeSelf) return panelRegister;
        if (panelForgotPassword != null && panelForgotPassword.activeSelf) return panelForgotPassword;
        return null;
    }

    // ── Form Input & Status Methods ──────────────────────────────────────────

    public void SetLoginLoading(bool isLoading)
    {
        if (loginLoadingIndicator != null) loginLoadingIndicator.SetActive(isLoading);
        if (submitLoginButton != null) submitLoginButton.interactable = !isLoading;
    }

    public void ShowLoginError(string message)
    {
        if (loginErrorText != null)
        {
            loginErrorText.text = message;
            loginErrorText.gameObject.SetActive(true);
        }
    }

    public void ClearLoginError()
    {
        if (loginErrorText != null)
        {
            loginErrorText.text = string.Empty;
            loginErrorText.gameObject.SetActive(false);
        }
    }

    public void SetRegisterLoading(bool isLoading)
    {
        if (registerLoadingIndicator != null) registerLoadingIndicator.SetActive(isLoading);
        if (submitRegisterButton != null) submitRegisterButton.interactable = !isLoading;
    }

    public void ShowRegisterError(string message)
    {
        if (registerErrorText != null)
        {
            registerErrorText.text = message;
            registerErrorText.gameObject.SetActive(true);
        }
    }

    public void ClearRegisterError()
    {
        if (registerErrorText != null)
        {
            registerErrorText.text = string.Empty;
            registerErrorText.gameObject.SetActive(false);
        }
    }

    public void SetForgotLoading(bool isLoading)
    {
        if (forgotLoadingIndicator != null) forgotLoadingIndicator.SetActive(isLoading);
        if (submitForgotButton != null) submitForgotButton.interactable = !isLoading;
    }

    public void ShowForgotStatus(string message, bool isError = true)
    {
        if (forgotStatusText != null)
        {
            forgotStatusText.text = message;
            forgotStatusText.color = isError ? Color.red : Color.green;
            forgotStatusText.gameObject.SetActive(true);
        }
    }

    public void ClearForgotStatus()
    {
        if (forgotStatusText != null)
        {
            forgotStatusText.text = string.Empty;
            forgotStatusText.gameObject.SetActive(false);
        }
    }

    public void ShowNoticeDialog(string title, string message)
    {
        if (noticeTitleText != null) noticeTitleText.text = title;
        if (noticeMessageText != null) noticeMessageText.text = message;
        SetPanelActive(noticeDialogPanel, true);
    }

    public void HideNoticeDialog()
    {
        SetPanelActive(noticeDialogPanel, false);
    }

    // ── Display Methods (System Flow) ────────────────────────────────────────

    public void SetSubText(string text)
    {
        if (loadingSubText != null)
            loadingSubText.text = text;
    }

    public void ShowNoNetworkPanel(string message)
    {
        SetSubText("Lỗi kết nối mạng!");
        ActivatePanel(noNetworkPanel, noNetworkText, message);
    }

    public void ShowMaintenancePanel(string message)
    {
        SetSubText("Hệ thống đang bảo trì!");
        ActivatePanel(maintenancePanel, maintenanceText, message);
    }

    public void ShowUpdateRequiredPanel(string message)
    {
        SetSubText("Cần cập nhật game!");
        ActivatePanel(updateRequiredPanel, updateRequiredText, message);
    }

    public void ShowFirebaseErrorPanel(string message)
    {
        SetSubText("Lỗi kết nối Firebase!");
        ActivatePanel(firebaseErrorPanel, firebaseErrorText, message);
    }

    public void ShowCharacterAndLoginButton()
    {
        SetPanelActive(loadingPanel, false);
        SetPanelActive(loginButton, true);

        if (canvasAnimator != null) canvasAnimator.enabled = true;
        if (logoAnimator != null) logoAnimator.enabled = true;
        if (bgmAudioSource != null && !bgmAudioSource.isPlaying) bgmAudioSource.Play();

        characterLoginSceneUI?.StartAnimation();
        logoLoginSceneUI?.StartAnimation();
    }

    public void HideAllPanels()
    {
        SetPanelActive(noNetworkPanel,      false);
        SetPanelActive(maintenancePanel,    false);
        SetPanelActive(updateRequiredPanel, false);
        SetPanelActive(firebaseErrorPanel,  false);
    }

    public void OpenEnterGame()
    {
        SetPanelActive(loadingPanel, false);
        SetPanelActive(loginButton, false);
        SetPanelActive(panelLogin, false);
        SetPanelActive(EnterGame, true);
    }

    public void ShowLoginStateAfterLogout()
    {
        SetPanelActive(EnterGame, false);
        HideAuthFormPanels();
        SetPanelActive(loginButton, true);
    }




    // ── Event Handlers ───────────────────────────────────────────────────────

    public void RetryButtonClicked() => OnRetryClicked?.Invoke();

    private void OnLoginClick()
    {
        string email = loginEmailInput != null ? loginEmailInput.text.Trim() : string.Empty;
        string password = loginPasswordInput != null ? loginPasswordInput.text : string.Empty;
        OnSubmitLogin?.Invoke(email, password);
    }

    private void OnRegisterClick()
    {
        string username = registerUsernameInput != null ? registerUsernameInput.text.Trim() : string.Empty;
        string email = registerEmailInput != null ? registerEmailInput.text.Trim() : string.Empty;
        string password = registerPasswordInput != null ? registerPasswordInput.text : string.Empty;
        string rePassword = registerRePasswordInput != null ? registerRePasswordInput.text : string.Empty;
        OnSubmitRegister?.Invoke(username, email, password, rePassword);
    }

    private void OnForgotPasswordClick()
    {
        string email = forgotEmailInput != null ? forgotEmailInput.text.Trim() : string.Empty;
        OnSubmitForgotPassword?.Invoke(email);
    }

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
    public void StartGame()
    {
        SceneManager.LoadScene("LobbyScene");
    }
}
