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
    [SerializeField] private TextMeshProUGUI maintenanceTitleText;
    [SerializeField] private Button          maintenanceCloseButton;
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
    [Tooltip("Kéo Toggle hoặc GameObject Toggle xác nhận điều khoản vào đây")]
    [SerializeField] private Toggle          registerTermsToggle;
    [Tooltip("Dự phòng: Kéo trực tiếp GameObject của Toggle vào đây")]
    [SerializeField] private GameObject      registerTermsToggleObject;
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

    [Header("── Select Server Panel ────────────────────")]
    [SerializeField] private Button          openServerListButton;
    [SerializeField] private TextMeshProUGUI selectedServerNameText;
    [Tooltip("Chấm tròn trạng thái trên nút bấm mở panel chọn server")]
    [SerializeField] private Image           selectedServerStatusImage;
    [SerializeField] private GameObject      panelSelectServer;
    [SerializeField] private Button          serverListCloseButton;
    [SerializeField] private Transform       serverListContent;
    [SerializeField] private GameObject      serverItemPrefab;

    [Header("── Server Status Colors (Đồng bộ với Web Admin) ──")]
    [Tooltip("Màu trạng thái Bình thường / Hoạt động (Online / Normal) - Xanh lá Emerald")]
    [SerializeField] private Color normalStatusColor = new Color(0.20f, 0.82f, 0.52f, 1f); // #34d399
    [Tooltip("Màu trạng thái Đang bảo trì (Maintenance) - Chuẩn Web #9b51e0 (Tím) hoặc Đỏ #ef4444")]
    [SerializeField] private Color maintenanceStatusColor = new Color(0.61f, 0.32f, 0.88f, 1f); // #9b51e0
    [Tooltip("Màu trạng thái Tải cao (Busy) - Vàng hổ phách Amber")]
    [SerializeField] private Color busyStatusColor = new Color(0.98f, 0.75f, 0.14f, 1f); // #fbbf24
    [Tooltip("Màu trạng thái Đầy / Quá tải (Crowded / Hot) - Đỏ hồng Rose")]
    [SerializeField] private Color crowdedStatusColor = new Color(0.96f, 0.25f, 0.37f, 1f); // #f43f5e
    [Tooltip("Màu trạng thái Ngoại tuyến (Offline) - Xám")]
    [SerializeField] private Color offlineStatusColor = new Color(0.58f, 0.64f, 0.72f, 1f); // #94a3b8

    private ServerInfo currentSelectedServer;
    private System.Collections.Generic.List<ServerInfo> cachedServerList;
    private readonly System.Collections.Generic.List<GameObject> spawnedServerItems = new System.Collections.Generic.List<GameObject>();

    [Header("── Notice Dialog Popup ───────────────────")]
    [SerializeField] private GameObject      noticeDialogPanel;
    [SerializeField] private TextMeshProUGUI noticeTitleText;
    [SerializeField] private TextMeshProUGUI noticeMessageText;
    [SerializeField] private Button          noticeCloseButton;

    [Header("── Server Maintenance Dialog Panel ─────────")]
    [Tooltip("Panel riêng hiển thị thông báo bảo trì máy chủ")]
    [SerializeField] private GameObject      serverMaintenancePanel;
    [SerializeField] private TextMeshProUGUI serverMaintenanceTitleText;
    [SerializeField] private TextMeshProUGUI serverMaintenanceServerNameText;
    [SerializeField] private TextMeshProUGUI serverMaintenanceMessageText;
    [SerializeField] private TextMeshProUGUI serverMaintenanceReasonText;
    [SerializeField] private TextMeshProUGUI serverMaintenanceTimeText;
    [SerializeField] private Button          serverMaintenanceCloseButton;

    [Header("── Banned Notification Dialog ─────────────")]
    [SerializeField] private GameObject      bannedDialogPanel;
    [SerializeField] private TextMeshProUGUI bannedTitleText;
    [SerializeField] private TextMeshProUGUI bannedUserText;
    [SerializeField] private TextMeshProUGUI bannedReasonText;
    [SerializeField] private TextMeshProUGUI bannedNoteText;
    [SerializeField] private TextMeshProUGUI bannedTimeText;
    [SerializeField] private Button          bannedCloseButton;
    [SerializeField] private Button          bannedViewTermsButton;

    [Header("── Terms & Policy Dialog ─────────────────")]
    [SerializeField] private GameObject      termsPolicyDialogPanel;
    [SerializeField] private TextMeshProUGUI termsDialogTitleText;
    [SerializeField] private TextMeshProUGUI termsContentText;
    [SerializeField] private GameObject      termsLoadingIndicator;
    [SerializeField] private Button          termsTabButton;
    [SerializeField] private Button          policyTabButton;
    [SerializeField] private Button          termsCloseButton;
    [SerializeField] private Button          openTermsButton;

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
    public event Action OnOpenTermsClicked;
    public event Action OnOpenPolicyClicked;
    public event Action OnBannedViewTermsClicked;

    // ─────────────────────────────────────────────────────────────────────────
    private void Awake()
    {
        HideAllPanels();
        HideAuthFormPanels();
        HideNoticeDialog();
        HideBannedDialog();
        HideTermsPolicyPanel();
        HideServerMaintenancePanel();

        if (canvasAnimator != null) canvasAnimator.enabled = false;
        if (logoAnimator != null) logoAnimator.enabled = false;
        if (bgmAudioSource != null && bgmAudioSource.isPlaying) bgmAudioSource.Stop();

        AutoDiscoverServerReferences();
        AutoDiscoverTermsToggle();
        HideServerListPanel();

        // Gán sự kiện click nút bấm UI
        if (openServerListButton != null) openServerListButton.onClick.AddListener(OpenServerListPanel);
        if (serverListCloseButton != null) serverListCloseButton.onClick.AddListener(HideServerListPanel);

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

        if (maintenanceCloseButton == null && maintenancePanel != null)
        {
            maintenanceCloseButton = maintenancePanel.GetComponentInChildren<Button>(true);
        }
        if (maintenanceCloseButton != null)
        {
            var btnText = maintenanceCloseButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (btnText != null) btnText.text = "Xác nhận";
            maintenanceCloseButton.onClick.RemoveAllListeners();
            maintenanceCloseButton.onClick.AddListener(HideMaintenancePanel);
        }

        if (bannedCloseButton != null) bannedCloseButton.onClick.AddListener(HideBannedDialog);
        if (bannedViewTermsButton != null) bannedViewTermsButton.onClick.AddListener(() => OnBannedViewTermsClicked?.Invoke());
        if (termsCloseButton != null) termsCloseButton.onClick.AddListener(HideTermsPolicyPanel);
        if (termsTabButton != null) termsTabButton.onClick.AddListener(() => OnOpenTermsClicked?.Invoke());
        if (policyTabButton != null) policyTabButton.onClick.AddListener(() => OnOpenPolicyClicked?.Invoke());
        if (openTermsButton != null) openTermsButton.onClick.AddListener(() => OnOpenTermsClicked?.Invoke());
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

    /// <summary>
    /// Kiểm tra người chơi đã tick chọn đồng ý Điều khoản & Dịch vụ hay chưa.
    /// </summary>
    public bool IsTermsAccepted
    {
        get
        {
            if (registerTermsToggle != null)
            {
                return registerTermsToggle.isOn;
            }

            if (registerTermsToggleObject != null)
            {
                Toggle toggle = registerTermsToggleObject.GetComponent<Toggle>()
                                ?? registerTermsToggleObject.GetComponentInChildren<Toggle>(true);
                if (toggle != null) return toggle.isOn;

                // Nếu là một GameObject Checkmark tùy biến bật/tắt active
                return registerTermsToggleObject.activeSelf;
            }

            return false;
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

    // ── Server Maintenance Dialog Methods ────────────────────────────────────

    public void ShowServerMaintenancePanel(ServerInfo server)
    {
        if (server == null) return;

        // Tự động tìm kiếm nếu chưa được gán Inspector
        if (serverMaintenancePanel == null)
        {
            Transform pnl = transform.Find("PanelServerMaintenance") ?? transform.Find("PanelMaintenanceServer");
            if (pnl != null)
            {
                serverMaintenancePanel = pnl.gameObject;
                AutoDiscoverServerMaintenanceReferences();
            }
        }

        // Nếu panel riêng đã sẵn sàng
        if (serverMaintenancePanel != null)
        {
            AutoDiscoverServerMaintenanceReferences();

            if (serverMaintenanceTitleText != null)
            {
                serverMaintenanceTitleText.text = "MÁY CHỦ ĐANG BẢO TRÌ";
            }

            if (serverMaintenanceServerNameText != null)
            {
                serverMaintenanceServerNameText.text = $"Máy chủ: {server.Name}";
            }

            if (serverMaintenanceReasonText != null)
            {
                serverMaintenanceReasonText.text = !string.IsNullOrEmpty(server.MaintenanceReason)
                    ? $"Lý do: {server.MaintenanceReason}"
                    : "Lý do: Nâng cấp và bảo trì hệ thống.";
            }

            if (serverMaintenanceTimeText != null)
            {
                string timeStr = "";
                if (!string.IsNullOrEmpty(server.MaintenanceStartTime))
                    timeStr += $"Bắt đầu: {server.MaintenanceStartTime}\n";
                if (!string.IsNullOrEmpty(server.MaintenanceEndTime))
                    timeStr += $"Dự kiến xong: {server.MaintenanceEndTime}";
                if (string.IsNullOrEmpty(timeStr))
                    timeStr = "Thời gian: Sẽ thông báo sau.";
                serverMaintenanceTimeText.text = timeStr.TrimEnd();
            }

            if (serverMaintenanceMessageText != null)
            {
                // Nếu không có các ô phân loại riêng (reason/time) thì gán toàn bộ thông báo tổng hợp
                if (serverMaintenanceReasonText == null && serverMaintenanceTimeText == null)
                {
                    serverMaintenanceMessageText.text = FormatMaintenanceNotice(server);
                }
                else
                {
                    serverMaintenanceMessageText.text = !string.IsNullOrEmpty(server.MaintenanceMessage)
                        ? server.MaintenanceMessage
                        : "Hệ thống đang tiến hành bảo trì máy chủ để nâng cao trải nghiệm.";
                }
            }

            SetPanelActive(serverMaintenancePanel, true);
            return;
        }

        // Fallback: nếu chưa tạo xong panel riêng thì dùng panel bảo trì hệ thống có sẵn
        ShowMaintenancePanel(FormatMaintenanceNotice(server), "MÁY CHỦ ĐANG BẢO TRÌ");
    }

    public void HideServerMaintenancePanel()
    {
        SetPanelActive(serverMaintenancePanel, false);
    }

    private void AutoDiscoverServerMaintenanceReferences()
    {
        if (serverMaintenancePanel == null) return;

        if (serverMaintenanceCloseButton == null)
        {
            serverMaintenanceCloseButton = serverMaintenancePanel.GetComponentInChildren<Button>(true);
        }

        if (serverMaintenanceCloseButton != null)
        {
            serverMaintenanceCloseButton.onClick.RemoveAllListeners();
            serverMaintenanceCloseButton.onClick.AddListener(HideServerMaintenancePanel);
        }

        var tmps = serverMaintenancePanel.GetComponentsInChildren<TextMeshProUGUI>(true);
        foreach (var t in tmps)
        {
            string n = t.gameObject.name.ToLowerInvariant();
            if (serverMaintenanceTitleText == null && (n.Contains("title") || n.Contains("tieude"))) serverMaintenanceTitleText = t;
            else if (serverMaintenanceServerNameText == null && (n.Contains("server") || n.Contains("name") || n.Contains("ten"))) serverMaintenanceServerNameText = t;
            else if (serverMaintenanceReasonText == null && (n.Contains("reason") || n.Contains("lydo"))) serverMaintenanceReasonText = t;
            else if (serverMaintenanceTimeText == null && (n.Contains("time") || n.Contains("thoigian"))) serverMaintenanceTimeText = t;
            else if (serverMaintenanceMessageText == null && (n.Contains("msg") || n.Contains("message") || n.Contains("content") || n.Contains("noidung") || n.Contains("text"))) serverMaintenanceMessageText = t;
        }

        if (serverMaintenanceMessageText == null && tmps.Length > 0)
        {
            serverMaintenanceMessageText = tmps[0];
        }
    }

    // ── Banned Dialog Methods ────────────────────────────────────────────────

    public BanDetailsData CurrentBanDetails { get; private set; }

    public void ShowBannedDialog(UserProfile profile)
    {
        if (profile == null) return;
        ShowBannedDialog(string.IsNullOrEmpty(profile.Username) ? profile.UserId : profile.Username, profile.BanDetails);
    }

    public void ShowBannedDialog(string usernameOrUid, BanDetailsData banDetails)
    {
        CurrentBanDetails = banDetails;

        if (bannedTitleText != null)
            bannedTitleText.text = "TÀI KHOẢN ĐÃ BỊ ĐÌNH CHỈ";

        if (bannedUserText != null)
            bannedUserText.text = $"Chỉ huy: {usernameOrUid}";

        if (bannedReasonText != null)
        {
            bannedReasonText.text = banDetails != null
                ? banDetails.GetFormattedReasonsSummary(true)
                : "Lý do vi phạm:\nVi phạm Điều khoản Dịch vụ.";
        }

        string note = banDetails != null && !string.IsNullOrEmpty(banDetails.note)
            ? banDetails.note
            : "Tài khoản bị khóa bởi Ban Quản Trị.";
        if (bannedNoteText != null)
            bannedNoteText.text = $"Ghi chú: {note}";

        string timeInfo = banDetails != null && !string.IsNullOrEmpty(banDetails.bannedAt)
            ? $"Thời gian: {banDetails.bannedAt}"
            : $"Thời gian: {DateTime.Now:dd/MM/yyyy HH:mm}";
        if (bannedTimeText != null)
            bannedTimeText.text = timeInfo;

        SetPanelActive(bannedDialogPanel, true);
    }

    public void HideBannedDialog()
    {
        SetPanelActive(bannedDialogPanel, false);
    }

    // ── Terms & Policy Dialog Methods ────────────────────────────────────────

    public void ShowTermsPolicyPanel(string title, string content)
    {
        if (termsDialogTitleText != null)
            termsDialogTitleText.text = title;

        if (termsContentText != null)
            termsContentText.text = content;

        SetTermsLoading(false);
        SetPanelActive(termsPolicyDialogPanel, true);
    }

    public void SetTermsLoading(bool isLoading)
    {
        if (termsLoadingIndicator != null)
            termsLoadingIndicator.SetActive(isLoading);
        if (termsContentText != null && isLoading)
            termsContentText.text = "Đang tải dữ liệu từ máy chủ...";
    }

    public void HideTermsPolicyPanel()
    {
        SetPanelActive(termsPolicyDialogPanel, false);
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

    public void ShowMaintenancePanel(string message, string title = "BẢO TRÌ")
    {
        SetSubText("Hệ thống đang bảo trì!");

        if (maintenanceTitleText == null && maintenancePanel != null)
        {
            var tmps = maintenancePanel.GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var t in tmps)
            {
                if (t != maintenanceText && (t.transform.parent == null || t.transform.parent.GetComponent<Button>() == null))
                {
                    maintenanceTitleText = t;
                    break;
                }
            }
        }

        if (maintenanceTitleText != null && !string.IsNullOrEmpty(title))
        {
            maintenanceTitleText.text = title;
        }

        if (maintenanceText != null)
        {
            maintenanceText.enableAutoSizing = true;
            maintenanceText.fontSizeMin = 18;
            maintenanceText.fontSizeMax = 28;
        }

        ActivatePanel(maintenancePanel, maintenanceText, message);
    }

    public void HideMaintenancePanel()
    {
        SetPanelActive(maintenancePanel, false);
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
        SetPanelActive(noNetworkPanel,          false);
        SetPanelActive(maintenancePanel,        false);
        SetPanelActive(updateRequiredPanel,     false);
        SetPanelActive(firebaseErrorPanel,      false);
        SetPanelActive(serverMaintenancePanel,  false);
    }

    public void OpenEnterGame()
    {
        SetPanelActive(loadingPanel, false);
        SetPanelActive(loginButton, false);
        SetPanelActive(panelLogin, false);
        SetPanelActive(EnterGame, true);

        if (currentSelectedServer == null)
        {
            ServerRepository.Instance.GetServerList(
                servers =>
                {
                    PopulateServerList(servers);
                    SyncRemoteServerForCurrentUser();
                },
                err => Debug.LogWarning($"[LoginSceneView] Không thể tải danh sách server: {err}")
            );
        }
        else
        {
            SyncRemoteServerForCurrentUser();
        }
    }

    private void SyncRemoteServerForCurrentUser()
    {
        var currentUser = FirebaseAuthService.Instance?.CurrentUser;
        if (currentUser != null && !string.IsNullOrEmpty(currentUser.UserId))
        {
            UserRepository.Instance.GetUserProfile(currentUser.UserId,
                profile =>
                {
                    if (profile != null && !string.IsNullOrEmpty(profile.LastServerId))
                    {
                        SelectServerById(profile.LastServerId);
                    }
                },
                _ => { }
            );
        }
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

    // ── Server Selection Methods ─────────────────────────────────────────────

    public void OpenServerListPanel()
    {
        if (panelSelectServer != null)
        {
            panelSelectServer.SetActive(true);
        }
    }

    public void HideServerListPanel()
    {
        if (panelSelectServer != null)
        {
            panelSelectServer.SetActive(false);
        }
    }

    /// <summary>
    /// Lấy mã màu tương ứng với trạng thái của máy chủ (đồng bộ tiêu chuẩn Web Admin).
    /// </summary>
    public Color GetStatusColor(string status)
    {
        if (string.IsNullOrEmpty(status)) return normalStatusColor;

        switch (status.Trim().ToLowerInvariant())
        {
            case "normal":
            case "online":
            case "hoatdong":
                return normalStatusColor;

            case "maintenance":
            case "baotri":
                return maintenanceStatusColor;

            case "busy":
            case "taicao":
                return busyStatusColor;

            case "crowded":
            case "hot":
            case "day":
                return crowdedStatusColor;

            case "offline":
            case "ngoaituyen":
                return offlineStatusColor;

            default:
                return normalStatusColor;
        }
    }

    /// <summary>
    /// Đặt server hiện tại được chọn, cập nhật tên và màu chấm tròn trạng thái trên nút SelectServer.
    /// </summary>
    /// <summary>
    /// Tạo thông báo định dạng chi tiết về tình trạng bảo trì của máy chủ cho người chơi.
    /// </summary>
    public string FormatMaintenanceNotice(ServerInfo server)
    {
        if (server == null) return "Máy chủ đang trong quá trình bảo trì nâng cấp.";

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine($"Máy chủ 【{server.Name}】 hiện đang trong trạng thái BẢO TRÌ NÂNG CẤP.");
        sb.AppendLine();

        string message = !string.IsNullOrEmpty(server.MaintenanceMessage)
            ? server.MaintenanceMessage
            : "Hệ thống đang tiến hành bảo trì máy chủ để nâng cấp tính năng và cải thiện chất lượng trải nghiệm.";
        sb.AppendLine(message);

        if (!string.IsNullOrEmpty(server.MaintenanceReason))
        {
            sb.AppendLine();
            sb.AppendLine($"• Lý do: {server.MaintenanceReason}");
        }

        if (!string.IsNullOrEmpty(server.MaintenanceStartTime))
        {
            sb.AppendLine($"• Bắt đầu: {server.MaintenanceStartTime}");
        }

        if (!string.IsNullOrEmpty(server.MaintenanceEndTime))
        {
            sb.AppendLine($"• Dự kiến hoàn tất: {server.MaintenanceEndTime}");
        }

        sb.AppendLine();
        sb.Append("Vui lòng chọn máy chủ khác khả dụng hoặc quay lại sau. Xin cảm ơn sự thông cảm của bạn!");
        return sb.ToString();
    }

    public void SetSelectedServer(ServerInfo server)
    {
        if (server == null) return;
        currentSelectedServer = server;

        if (selectedServerNameText != null)
        {
            selectedServerNameText.text = server.IsMaintenance ? $"{server.Name} (Bảo trì)" : server.Name;
        }

        // Tự động tìm lại reference nếu chưa được gán
        if (selectedServerStatusImage == null)
        {
            AutoDiscoverServerReferences();
        }

        // Cập nhật màu hình tròn trạng thái trên nút bấm
        if (selectedServerStatusImage != null)
        {
            selectedServerStatusImage.color = server.IsMaintenance ? maintenanceStatusColor : GetStatusColor(server.Status);
        }

        PlayerSessionManager.Instance.SetSelectedServer(server);
    }

    /// <summary>
    /// Đồng bộ lại server hiển thị từ dữ liệu tài khoản Firestore (LastServerId).
    /// </summary>
    public void SelectServerById(string serverId)
    {
        if (string.IsNullOrEmpty(serverId)) return;

        if (cachedServerList != null && cachedServerList.Count > 0)
        {
            ServerInfo target = cachedServerList.Find(s => s.ServerId.Equals(serverId, StringComparison.OrdinalIgnoreCase));
            if (target != null)
            {
                SetSelectedServer(target);
                return;
            }
        }

        PlayerSessionManager.Instance.SyncServerFromRemote(serverId, cachedServerList);
        if (selectedServerNameText != null)
        {
            var curServer = PlayerSessionManager.Instance.CurrentServer;
            bool isMaint = curServer != null && curServer.IsMaintenance;
            selectedServerNameText.text = isMaint ? $"{PlayerSessionManager.Instance.CurrentServerName} (Bảo trì)" : PlayerSessionManager.Instance.CurrentServerName;
        }

        if (selectedServerStatusImage != null && PlayerSessionManager.Instance.CurrentServer != null)
        {
            var curServer = PlayerSessionManager.Instance.CurrentServer;
            selectedServerStatusImage.color = curServer.IsMaintenance ? maintenanceStatusColor : GetStatusColor(curServer.Status);
        }
    }

    /// <summary>
    /// Nạp danh sách server vào PanelSelectServer và đăng ký sự kiện click cho từng item.
    /// </summary>
    public void PopulateServerList(System.Collections.Generic.List<ServerInfo> servers, Action<ServerInfo> onSelected = null)
    {
        if (servers == null || servers.Count == 0) return;

        cachedServerList = servers;
        AutoDiscoverServerReferences();

        // Ẩn item mẫu nếu nó đang nằm trực tiếp trong content
        if (serverItemPrefab != null && serverListContent != null && serverItemPrefab.transform.parent == serverListContent)
        {
            serverItemPrefab.SetActive(false);
        }

        // Xóa các item đã sinh ra trước đó
        for (int i = 0; i < spawnedServerItems.Count; i++)
        {
            if (spawnedServerItems[i] != null)
            {
                Destroy(spawnedServerItems[i]);
            }
        }
        spawnedServerItems.Clear();

        // Khôi phục server đã lưu hoặc chọn server đầu tiên
        string savedId = PlayerPrefs.GetString("SelectedServerId", "");
        ServerInfo defaultServer = servers.Find(s => s.ServerId == savedId) ?? servers[0];
        SetSelectedServer(defaultServer);

        if (serverListContent == null || serverItemPrefab == null) return;

        // Sinh danh sách nút server
        foreach (var server in servers)
        {
            GameObject item = Instantiate(serverItemPrefab, serverListContent);
            item.SetActive(true);
            spawnedServerItems.Add(item);

            TextMeshProUGUI label = item.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null)
            {
                label.text = server.IsMaintenance ? $"{server.Name} (Bảo trì)" : server.Name;
            }

            // Đồng bộ màu chấm tròn trạng thái cho từng item trong danh sách
            Transform itemStatusTrans = item.transform.Find("Image") ?? item.transform.Find("StatusImage");
            Image itemStatusImg = itemStatusTrans != null ? itemStatusTrans.GetComponent<Image>() : null;

            // Nếu prefab chưa có sẵn chấm tròn con, tự nhân bản từ chấm tròn của nút mở panel
            if (itemStatusImg == null && selectedServerStatusImage != null)
            {
                GameObject dotObj = Instantiate(selectedServerStatusImage.gameObject, item.transform);
                dotObj.name = "StatusImage";
                itemStatusImg = dotObj.GetComponent<Image>();
                RectTransform dotRect = dotObj.GetComponent<RectTransform>();
                if (dotRect != null)
                {
                    dotRect.anchorMin = new Vector2(1f, 0.5f);
                    dotRect.anchorMax = new Vector2(1f, 0.5f);
                    dotRect.pivot = new Vector2(0.5f, 0.5f);
                    dotRect.anchoredPosition = new Vector2(-40f, 0f);
                    dotRect.sizeDelta = new Vector2(28f, 28f);
                }
            }

            if (itemStatusImg != null)
            {
                itemStatusImg.color = server.IsMaintenance ? maintenanceStatusColor : GetStatusColor(server.Status);
            }

            Button btn = item.GetComponent<Button>();
            if (btn != null)
            {
                ServerInfo s = server;
                btn.onClick.AddListener(() =>
                {
                    SetSelectedServer(s);
                    HideServerListPanel();
                    if (s.IsMaintenance)
                    {
                        ShowServerMaintenancePanel(s);
                    }
                    onSelected?.Invoke(s);
                });
            }
        }
    }

    private void AutoDiscoverServerReferences()
    {
        if (openServerListButton == null && EnterGame != null)
        {
            Transform btnTrans = EnterGame.transform.Find("SelectServer");
            if (btnTrans != null) openServerListButton = btnTrans.GetComponent<Button>();
        }
        if (selectedServerNameText == null && openServerListButton != null)
        {
            selectedServerNameText = openServerListButton.GetComponentInChildren<TextMeshProUGUI>();
        }
        if (selectedServerStatusImage == null && openServerListButton != null)
        {
            Transform imgTrans = openServerListButton.transform.Find("Image") ?? openServerListButton.transform.Find("StatusImage");
            if (imgTrans != null) selectedServerStatusImage = imgTrans.GetComponent<Image>();
        }
        if (panelSelectServer == null)
        {
            Transform pnl = transform.Find("PanelSelectServer");
            if (pnl != null) panelSelectServer = pnl.gameObject;
        }
        if (panelSelectServer != null)
        {
            if (serverListCloseButton == null)
            {
                Transform closeTrans = panelSelectServer.transform.Find("Image/Button");
                if (closeTrans != null) serverListCloseButton = closeTrans.GetComponent<Button>();
            }
            if (serverListContent == null)
            {
                Transform contentTrans = panelSelectServer.transform.Find("Image/Scroll View/Viewport/Content");
                if (contentTrans != null) serverListContent = contentTrans;
            }
            if (serverItemPrefab == null && serverListContent != null && serverListContent.childCount > 0)
            {
                serverItemPrefab = serverListContent.GetChild(0).gameObject;
            }
        }
    }

    private void AutoDiscoverTermsToggle()
    {
        if (registerTermsToggle == null && registerTermsToggleObject != null)
        {
            registerTermsToggle = registerTermsToggleObject.GetComponent<Toggle>()
                                  ?? registerTermsToggleObject.GetComponentInChildren<Toggle>(true);
        }

        if (registerTermsToggle == null && registerTermsToggleObject == null && panelRegister != null)
        {
            registerTermsToggle = panelRegister.GetComponentInChildren<Toggle>(true);
        }
    }

    private bool isCheckingServerBeforeStart = false;

    public void StartGame()
    {
        if (isCheckingServerBeforeStart) return;

        if (currentSelectedServer == null)
        {
            string sId = PlayerSessionManager.Instance.CurrentServerId;
            string sName = PlayerSessionManager.Instance.CurrentServerName;
            Debug.Log($"[LoginSceneView] Bắt đầu vào game với Server: {sId} ({sName})");
            TransitionToGame();
            return;
        }

        isCheckingServerBeforeStart = true;
        Debug.Log($"[LoginSceneView] Đang kiểm tra trạng thái thời gian thực máy chủ '{currentSelectedServer.ServerId}' trước khi vào game...");

        // Kiểm tra realtime trạng thái máy chủ từ ServerConfig/Config trên Firestore
        ServerRepository.Instance.SyncServerMaintenanceStatus(currentSelectedServer, refreshedServer =>
        {
            isCheckingServerBeforeStart = false;

            if (refreshedServer == null)
            {
                refreshedServer = currentSelectedServer;
            }
            else
            {
                currentSelectedServer = refreshedServer;
                SetSelectedServer(refreshedServer);
            }

            // Nếu máy chủ đang trong trạng thái bảo trì
            if (refreshedServer.IsMaintenance)
            {
                // Chỉ kiểm tra Whitelist bằng cách đọc trực tiếp UserProfile mới nhất từ Firestore (không tin bộ nhớ đệm Singleton)
                string currentUid = FirebaseAuthService.Instance != null && FirebaseAuthService.Instance.CurrentUser != null
                    ? FirebaseAuthService.Instance.CurrentUser.UserId
                    : "";

                if (refreshedServer.AllowTesterWhitelist && !string.IsNullOrEmpty(currentUid))
                {
                    isCheckingServerBeforeStart = true;
                    UserRepository.Instance.GetUserProfile(currentUid,
                        freshProfile =>
                        {
                            isCheckingServerBeforeStart = false;
                            bool isWhitelistUser = freshProfile != null && !freshProfile.IsBanned && (
                                string.Equals(freshProfile.Role, "admin", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(freshProfile.Role, "tester", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(freshProfile.Role, "whitelist", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(freshProfile.Role, "developer", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(freshProfile.Role, "manager", StringComparison.OrdinalIgnoreCase)
                            );

                            if (isWhitelistUser)
                            {
                                Debug.Log($"[LoginSceneView] Máy chủ '{refreshedServer.Name}' đang bảo trì, xác thực Firestore cho phép [{freshProfile.Username ?? freshProfile.UserId}] (Role: {freshProfile.Role}) truy cập.");
                                PlayerSessionManager.Instance.SetSelectedServer(refreshedServer);
                                TransitionToGame();
                                return;
                            }

                            Debug.LogWarning($"[LoginSceneView] Máy chủ '{refreshedServer.Name}' đang bảo trì. Chặn vào game.");
                            ShowServerMaintenancePanel(refreshedServer);
                        },
                        err =>
                        {
                            isCheckingServerBeforeStart = false;
                            Debug.LogWarning($"[LoginSceneView] Không thể xác thực Whitelist từ Firestore ({err}). Chặn vào game.");
                            ShowServerMaintenancePanel(refreshedServer);
                        });
                    return;
                }

                // Không được phép vào game: CHẶN VÀ HIỂN THỊ BẢNG THÔNG BÁO BẢO TRÌ
                Debug.LogWarning($"[LoginSceneView] Máy chủ '{refreshedServer.Name}' đang bảo trì. Chặn vào game.");
                ShowServerMaintenancePanel(refreshedServer);
                return;
            }

            // Máy chủ hoạt động bình thường: Cho phép vào game
            PlayerSessionManager.Instance.SetSelectedServer(refreshedServer);
            string activeId = PlayerSessionManager.Instance.CurrentServerId;
            string activeName = PlayerSessionManager.Instance.CurrentServerName;
            Debug.Log($"[LoginSceneView] Bắt đầu vào game thành công với Server: {activeId} ({activeName})");

            TransitionToGame();
        });
    }

    /// <summary>
    /// Điều hướng vào game qua màn hình LoadingScene để nạp 6 Document người chơi.
    /// Nếu LoadingScene chưa có trong Build Settings thì tự động fallback vào LobbyScene.
    /// </summary>
    private void TransitionToGame()
    {
        if (Application.CanStreamedLevelBeLoaded("LoadingScene"))
        {
            SceneManager.LoadScene("LoadingScene");
        }
        else
        {
            SceneManager.LoadScene("LobbyScene");
        }
    }
}

