using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện Trang Hồ Sơ Chỉ Huy (<c>PanelAccountProfile</c>) chuẩn MVC:
/// - Hiển thị thông tin chỉ huy, UID, Server, lực chiến, tiến độ chiến dịch, số tướng/trang bị, tài nguyên.
/// - Quản lý hai hộp thoại phụ: Liên kết tài khoản Khách (Email / Google) và Xác nhận Đăng xuất.
/// - Phát C# events thuần lên <see cref="AccountProfileController"/>.
/// </summary>
public class AccountProfileView : MonoBehaviour
{
    public struct ViewModel
    {
        public string InGameName;
        public int Level;
        public string ExpText;
        public float ExpRatio;
        public string UidText;
        public string ServerName;
        public Sprite AvatarSprite;
        public string CombatPowerText;
        public string CampaignProgressText;
        public string HeroCountText;
        public string EquipCountText;
        public string GoldText;
        public string GemsText;
        public string EnergyText;
        public bool IsGuest;
        public string AccountStatusLabel;
        public string AccountEmailLabel;
    }

    [Header("── Identity Panel ──────────────────────────────")]
    [SerializeField] private Image avatarImage;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private Button renameButton;
    [SerializeField] private TextMeshProUGUI expText;
    [SerializeField] private Image expBarFill;
    [SerializeField] private TextMeshProUGUI uidText;
    [SerializeField] private Button copyUidButton;
    [SerializeField] private TextMeshProUGUI serverText;
    [SerializeField] private Image accountStatusBadge;
    [SerializeField] private TextMeshProUGUI accountStatusText;
    [SerializeField] private TextMeshProUGUI accountEmailText;
    [SerializeField] private TextMeshProUGUI guestWarningText;

    [Header("── Stats & Actions ─────────────────────────────")]
    [SerializeField] private TextMeshProUGUI combatPowerValueText;
    [SerializeField] private TextMeshProUGUI campaignProgressValueText;
    [SerializeField] private TextMeshProUGUI heroCountValueText;
    [SerializeField] private TextMeshProUGUI equipCountValueText;
    [SerializeField] private TextMeshProUGUI goldValueText;
    [SerializeField] private TextMeshProUGUI gemsValueText;
    [SerializeField] private TextMeshProUGUI energyValueText;
    [SerializeField] private TextMeshProUGUI statusMessageText;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button inspectLineupButton;
    [SerializeField] private Button linkAccountButton;
    [SerializeField] private Button logoutButton;

    [Header("── Modal: Link Account ─────────────────────────")]
    [SerializeField] private GameObject panelLinkAccount;
    [SerializeField] private TMP_InputField emailInputField;
    [SerializeField] private TMP_InputField passwordInputField;
    [SerializeField] private TMP_InputField confirmPasswordInputField;
    [SerializeField] private TextMeshProUGUI linkErrorText;
    [SerializeField] private Button confirmLinkEmailButton;
    [SerializeField] private Button linkGoogleButton;
    [SerializeField] private Button cancelLinkButton;

    [Header("── Modal: Confirm Logout ───────────────────────")]
    [SerializeField] private GameObject panelConfirmLogout;
    [SerializeField] private TextMeshProUGUI logoutConfirmMessageText;
    [SerializeField] private Button logoutLinkFirstButton;
    [SerializeField] private Button cancelLogoutButton;
    [SerializeField] private Button confirmLogoutButton;

    public event Action OnCloseClicked;
    public event Action OnRenameClicked;
    public event Action OnCopyUidClicked;
    public event Action OnInspectLineupClicked;
    public event Action OnOpenLinkModalClicked;
    public event Action<string, string, string> OnSubmitLinkEmail;
    public event Action OnLinkGoogleClicked;
    public event Action OnCancelLinkClicked;
    public event Action OnOpenLogoutConfirmClicked;
    public event Action OnConfirmLogoutClicked;
    public event Action OnCancelLogoutClicked;

    private bool listenersBound;
    private TextMeshProUGUI confirmLinkEmailLabel;
    private TextMeshProUGUI linkGoogleLabel;

    public void AutoFindReferences()
    {
        if (avatarImage == null) avatarImage = FindComponent<Image>("WindowFrame/Body/LeftIdentityCard/AvatarFrame/AvatarMask/AvatarImage");
        if (levelText == null) levelText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/LeftIdentityCard/AvatarFrame/LevelBadge/LevelText");
        if (playerNameText == null) playerNameText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/LeftIdentityCard/PlayerNameRow/PlayerNameText");
        if (renameButton == null) renameButton = FindComponent<Button>("WindowFrame/Body/LeftIdentityCard/PlayerNameRow/RenameButton");
        if (expText == null) expText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/LeftIdentityCard/ExpSection/ExpText");
        if (expBarFill == null) expBarFill = FindComponent<Image>("WindowFrame/Body/LeftIdentityCard/ExpSection/ExpBarBg/ExpBarFill");
        if (uidText == null) uidText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/LeftIdentityCard/MetaInfoCard/UidText");
        if (copyUidButton == null) copyUidButton = FindComponent<Button>("WindowFrame/Body/LeftIdentityCard/MetaInfoCard/CopyUidButton");
        if (serverText == null) serverText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/LeftIdentityCard/MetaInfoCard/ServerText");
        if (accountStatusBadge == null) accountStatusBadge = FindComponent<Image>("WindowFrame/Body/LeftIdentityCard/AccountSection/AccountStatusBadge");
        if (accountStatusText == null) accountStatusText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/LeftIdentityCard/AccountSection/AccountStatusBadge/AccountStatusText");
        if (accountEmailText == null) accountEmailText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/LeftIdentityCard/AccountSection/AccountEmailText");
        if (guestWarningText == null) guestWarningText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/LeftIdentityCard/AccountSection/GuestWarningText");

        if (combatPowerValueText == null) combatPowerValueText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/RightDetailsColumn/StatsGrid/CombatPowerCard/CombatPowerValueText");
        if (campaignProgressValueText == null) campaignProgressValueText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/RightDetailsColumn/StatsGrid/CampaignCard/CampaignProgressValueText");
        if (heroCountValueText == null) heroCountValueText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/RightDetailsColumn/StatsGrid/HeroCountCard/HeroCountValueText");
        if (equipCountValueText == null) equipCountValueText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/RightDetailsColumn/StatsGrid/EquipCountCard/EquipCountValueText");
        if (goldValueText == null) goldValueText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/RightDetailsColumn/WalletBar/GoldCell/GoldValueText");
        if (gemsValueText == null) gemsValueText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/RightDetailsColumn/WalletBar/GemsCell/GemsValueText");
        if (energyValueText == null) energyValueText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/RightDetailsColumn/WalletBar/EnergyCell/EnergyValueText");
        if (statusMessageText == null) statusMessageText = FindComponent<TextMeshProUGUI>("WindowFrame/Body/RightDetailsColumn/StatusBanner/StatusMessageText");
        if (closeButton == null) closeButton = FindComponent<Button>("WindowFrame/Header/CloseButton");
        if (inspectLineupButton == null) inspectLineupButton = FindComponent<Button>("WindowFrame/Body/RightDetailsColumn/InspectLineupButton");
        if (linkAccountButton == null) linkAccountButton = FindComponent<Button>("WindowFrame/Body/RightDetailsColumn/BottomAccountActionsRow/LinkAccountButton");
        if (logoutButton == null) logoutButton = FindComponent<Button>("WindowFrame/Body/RightDetailsColumn/BottomAccountActionsRow/LogoutButton");

        if (panelLinkAccount == null) panelLinkAccount = transform.Find("PanelLinkAccount")?.gameObject;
        if (emailInputField == null) emailInputField = FindComponent<TMP_InputField>("PanelLinkAccount/LinkCard/EmailInputField");
        if (passwordInputField == null) passwordInputField = FindComponent<TMP_InputField>("PanelLinkAccount/LinkCard/PasswordInputField");
        if (confirmPasswordInputField == null) confirmPasswordInputField = FindComponent<TMP_InputField>("PanelLinkAccount/LinkCard/ConfirmPasswordInputField");
        if (linkErrorText == null) linkErrorText = FindComponent<TextMeshProUGUI>("PanelLinkAccount/LinkCard/LinkErrorText");
        if (confirmLinkEmailButton == null) confirmLinkEmailButton = FindComponent<Button>("PanelLinkAccount/LinkCard/LinkActionsRow/ConfirmLinkEmailButton");
        if (linkGoogleButton == null) linkGoogleButton = FindComponent<Button>("PanelLinkAccount/LinkCard/LinkActionsRow/LinkGoogleButton");
        if (cancelLinkButton == null) cancelLinkButton = FindComponent<Button>("PanelLinkAccount/LinkCard/CancelLinkButton");

        if (panelConfirmLogout == null) panelConfirmLogout = transform.Find("PanelConfirmLogout")?.gameObject;
        if (logoutConfirmMessageText == null) logoutConfirmMessageText = FindComponent<TextMeshProUGUI>("PanelConfirmLogout/LogoutCard/LogoutConfirmMessageText");
        if (logoutLinkFirstButton == null) logoutLinkFirstButton = FindComponent<Button>("PanelConfirmLogout/LogoutCard/LogoutButtonsRow/LogoutLinkFirstButton");
        if (cancelLogoutButton == null) cancelLogoutButton = FindComponent<Button>("PanelConfirmLogout/LogoutCard/LogoutButtonsRow/CancelLogoutButton");
        if (confirmLogoutButton == null) confirmLogoutButton = FindComponent<Button>("PanelConfirmLogout/LogoutCard/LogoutButtonsRow/ConfirmLogoutButton");

        if (confirmLinkEmailButton != null && confirmLinkEmailLabel == null)
        {
            confirmLinkEmailLabel = confirmLinkEmailButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }
        if (linkGoogleButton != null && linkGoogleLabel == null)
        {
            linkGoogleLabel = linkGoogleButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }
    }

    public void BindUIEvents()
    {
        if (listenersBound) return;
        listenersBound = true;

        if (closeButton != null) closeButton.onClick.AddListener(() => OnCloseClicked?.Invoke());
        if (renameButton != null) renameButton.onClick.AddListener(() => OnRenameClicked?.Invoke());
        if (copyUidButton != null) copyUidButton.onClick.AddListener(() => OnCopyUidClicked?.Invoke());
        if (inspectLineupButton != null) inspectLineupButton.onClick.AddListener(() => OnInspectLineupClicked?.Invoke());
        if (linkAccountButton != null) linkAccountButton.onClick.AddListener(() => OnOpenLinkModalClicked?.Invoke());
        if (logoutButton != null) logoutButton.onClick.AddListener(() => OnOpenLogoutConfirmClicked?.Invoke());

        if (confirmLinkEmailButton != null)
        {
            confirmLinkEmailButton.onClick.AddListener(() =>
            {
                string email = emailInputField != null ? emailInputField.text : "";
                string pass = passwordInputField != null ? passwordInputField.text : "";
                string confirm = confirmPasswordInputField != null ? confirmPasswordInputField.text : "";
                OnSubmitLinkEmail?.Invoke(email, pass, confirm);
            });
        }
        if (linkGoogleButton != null) linkGoogleButton.onClick.AddListener(() => OnLinkGoogleClicked?.Invoke());
        if (cancelLinkButton != null) cancelLinkButton.onClick.AddListener(() => OnCancelLinkClicked?.Invoke());

        if (logoutLinkFirstButton != null)
        {
            logoutLinkFirstButton.onClick.AddListener(() =>
            {
                HideLogoutConfirmModal();
                OnOpenLinkModalClicked?.Invoke();
            });
        }
        if (cancelLogoutButton != null) cancelLogoutButton.onClick.AddListener(() => OnCancelLogoutClicked?.Invoke());
        if (confirmLogoutButton != null) confirmLogoutButton.onClick.AddListener(() => OnConfirmLogoutClicked?.Invoke());
    }

    public void Show()
    {
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    public void Hide()
    {
        HideLinkModal();
        HideLogoutConfirmModal();
        gameObject.SetActive(false);
    }

    public void Render(ViewModel vm)
    {
        if (avatarImage != null && vm.AvatarSprite != null)
        {
            avatarImage.sprite = vm.AvatarSprite;
            avatarImage.enabled = true;
        }
        if (levelText != null) levelText.text = $"Lv.{vm.Level}";
        if (playerNameText != null) playerNameText.text = vm.InGameName ?? "Valkyrie";
        if (expText != null) expText.text = vm.ExpText ?? "";
        if (expBarFill != null) expBarFill.fillAmount = Mathf.Clamp01(vm.ExpRatio);
        if (uidText != null) uidText.text = vm.UidText ?? "---";
        if (serverText != null) serverText.text = vm.ServerName ?? "Server 01";

        if (accountStatusBadge != null)
        {
            accountStatusBadge.color = vm.IsGuest
                ? new Color(0.45f, 0.25f, 0.12f, 0.96f)
                : new Color(0.12f, 0.38f, 0.28f, 0.96f);
        }
        if (accountStatusText != null)
        {
            accountStatusText.text = vm.AccountStatusLabel ?? "";
            accountStatusText.color = vm.IsGuest
                ? new Color(1f, 0.84f, 0.38f, 1f)
                : new Color(0.56f, 0.98f, 0.76f, 1f);
        }
        if (accountEmailText != null)
        {
            accountEmailText.text = vm.AccountEmailLabel ?? "";
        }
        if (guestWarningText != null)
        {
            guestWarningText.gameObject.SetActive(vm.IsGuest);
        }
        if (linkAccountButton != null)
        {
            linkAccountButton.gameObject.SetActive(vm.IsGuest);
        }

        if (combatPowerValueText != null) combatPowerValueText.text = vm.CombatPowerText ?? "0";
        if (campaignProgressValueText != null) campaignProgressValueText.text = vm.CampaignProgressText ?? "Ải 1-1";
        if (heroCountValueText != null) heroCountValueText.text = vm.HeroCountText ?? "0";
        if (equipCountValueText != null) equipCountValueText.text = vm.EquipCountText ?? "0";
        if (goldValueText != null) goldValueText.text = vm.GoldText ?? "0";
        if (gemsValueText != null) gemsValueText.text = vm.GemsText ?? "0";
        if (energyValueText != null) energyValueText.text = vm.EnergyText ?? "0/0";
    }

    public void SetStatusMessage(string msg, bool isWarning = false)
    {
        if (statusMessageText == null) return;
        statusMessageText.text = msg ?? "";
        statusMessageText.color = isWarning
            ? new Color(1f, 0.65f, 0.36f, 1f)
            : new Color(0.48f, 0.96f, 0.66f, 1f);
    }

    public void ShowLinkModal()
    {
        if (emailInputField != null) emailInputField.text = "";
        if (passwordInputField != null) passwordInputField.text = "";
        if (confirmPasswordInputField != null) confirmPasswordInputField.text = "";
        SetLinkError("");
        SetLinkSubmitting(false);

        if (panelLinkAccount != null)
        {
            panelLinkAccount.SetActive(true);
            panelLinkAccount.transform.SetAsLastSibling();
        }
    }

    public void HideLinkModal()
    {
        if (panelLinkAccount != null) panelLinkAccount.SetActive(false);
    }

    public void SetLinkError(string message)
    {
        if (linkErrorText == null) return;
        linkErrorText.text = message ?? "";
        linkErrorText.color = new Color(1f, 0.44f, 0.46f, 1f);
    }

    public void SetLinkInfo(string message)
    {
        if (linkErrorText == null) return;
        linkErrorText.text = message ?? "";
        linkErrorText.color = new Color(0.50f, 0.94f, 0.72f, 1f);
    }

    public void SetLinkSubmitting(bool isSubmitting)
    {
        if (confirmLinkEmailButton != null) confirmLinkEmailButton.interactable = !isSubmitting;
        if (linkGoogleButton != null) linkGoogleButton.interactable = !isSubmitting;
        if (cancelLinkButton != null) cancelLinkButton.interactable = !isSubmitting;

        if (confirmLinkEmailLabel != null)
        {
            confirmLinkEmailLabel.text = isSubmitting ? "ĐANG LIÊN KẾT..." : "LIÊN KẾT EMAIL";
        }
        if (linkGoogleLabel != null)
        {
            linkGoogleLabel.text = isSubmitting ? "VUI LÒNG CHỜ..." : "LIÊN KẾT GOOGLE";
        }
    }

    public void ShowLogoutConfirmModal(bool isGuest)
    {
        if (logoutConfirmMessageText != null)
        {
            logoutConfirmMessageText.text = isGuest
                ? "Bạn đang dùng Tài khoản Khách (chưa liên kết).\nNếu đăng xuất bây giờ mà chưa liên kết, bạn có thể mất quyền truy cập tài khoản này nếu xóa dữ liệu hoặc đổi thiết bị.\n\nBạn vẫn muốn đăng xuất?"
                : "Bạn có chắc chắn muốn đăng xuất khỏi tài khoản hiện tại và quay về màn hình Đăng nhập không?";
        }
        if (logoutLinkFirstButton != null)
        {
            logoutLinkFirstButton.gameObject.SetActive(isGuest);
        }
        if (panelConfirmLogout != null)
        {
            panelConfirmLogout.SetActive(true);
            panelConfirmLogout.transform.SetAsLastSibling();
        }
    }

    public void HideLogoutConfirmModal()
    {
        if (panelConfirmLogout != null) panelConfirmLogout.SetActive(false);
    }

    private T FindComponent<T>(string relativePath) where T : Component
    {
        Transform tr = transform.Find(relativePath);
        return tr != null ? tr.GetComponent<T>() : null;
    }
}
