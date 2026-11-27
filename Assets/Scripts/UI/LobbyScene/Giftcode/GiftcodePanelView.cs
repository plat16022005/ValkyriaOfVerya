using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Giao diện bảng nhập mã quà tặng (PanelGiftcode) trong LobbyScene theo chuẩn MVC 5 lớp.
/// <para>
/// Trách nhiệm thuần View:
/// - Giữ tham chiếu tới các thành phần UI: ô nhập mã (<see cref="TMP_InputField"/>), dòng thông báo trạng thái (<see cref="TextMeshProUGUI"/>),
///   nút Xác nhận (<see cref="Button"/>) và nút Đóng (<see cref="Button"/>).
/// - Cung cấp các hàm cập nhật hiển thị (<see cref="ResetForm"/>, <see cref="SetRedeemingState"/>, <see cref="ShowStatusMessage"/>, <see cref="SetPanelVisible"/>).
/// - Phát sự kiện C# (<see cref="OnConfirmClicked"/>, <see cref="OnCloseClicked"/>) lên <see cref="GiftcodePanelController"/>.
/// - Không gọi trực tiếp Service hay Repository.
/// </para>
/// </summary>
public class GiftcodePanelView : MonoBehaviour
{
    [Header("── UI References (PanelGiftcode) ────────────")]
    [Tooltip("Ô nhập mã Giftcode (InputField (TMP))")]
    [SerializeField] private TMP_InputField codeInputField;

    [Tooltip("Dòng chữ hiển thị trạng thái lỗi hoặc kết quả nhận thưởng (Text (TMP))")]
    [SerializeField] private TextMeshProUGUI statusMessageText;

    [Tooltip("Nút Xác nhận đổi mã Giftcode")]
    [SerializeField] private Button confirmButton;

    [Tooltip("Nhãn chữ bên trong nút Xác nhận")]
    [SerializeField] private TextMeshProUGUI confirmButtonLabel;

    [Tooltip("Nút Đóng (X) ở góc trên phải bảng Giftcode")]
    [SerializeField] private Button closeButton;

    // Màu thông báo dễ đọc trên nền hộp thoại
    private static readonly Color ErrorTextColor = new Color(1f, 0.067f, 0f, 1f);
    private static readonly Color SuccessTextColor = new Color(0.11f, 0.56f, 0.18f, 1f);
    private static readonly Color InfoTextColor = new Color(0.25f, 0.22f, 0.18f, 1f);

    public event Action<string> OnConfirmClicked;
    public event Action OnCloseClicked;

    private void Awake()
    {
        AutoFindReferences();
        BindUIEvents();
    }

    /// <summary>
    /// Tự động tìm các thành phần UI bên trong PanelGiftcode nếu chưa được gán trong Inspector.
    /// </summary>
    public void AutoFindReferences()
    {
        if (codeInputField == null)
        {
            codeInputField = GetComponentInChildren<TMP_InputField>(true);
        }

        if (codeInputField != null)
        {
            codeInputField.characterLimit = 32;
        }

        var buttons = GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            var btn = buttons[i];
            if (btn == null) continue;

            var btnTmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (btnTmp != null)
            {
                if (confirmButton == null)
                {
                    confirmButton = btn;
                }
                if (confirmButtonLabel == null)
                {
                    confirmButtonLabel = btnTmp;
                }
            }
            else if (closeButton == null && btn != confirmButton)
            {
                closeButton = btn;
            }
        }

        if (confirmButton != null && confirmButtonLabel == null)
        {
            confirmButtonLabel = confirmButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (statusMessageText == null)
        {
            var allTexts = GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < allTexts.Length; i++)
            {
                var tmp = allTexts[i];
                if (tmp == null) continue;
                if (tmp == confirmButtonLabel) continue;
                if (codeInputField != null &&
                    (tmp == codeInputField.textComponent || tmp == codeInputField.placeholder))
                {
                    continue;
                }

                statusMessageText = tmp;
                break;
            }
        }
    }

    public void BindUIEvents()
    {
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(HandleConfirmButtonClicked);
            confirmButton.onClick.AddListener(HandleConfirmButtonClicked);
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(HandleCloseButtonClicked);
            closeButton.onClick.AddListener(HandleCloseButtonClicked);
        }

        if (codeInputField != null)
        {
            codeInputField.onValueChanged.RemoveListener(HandleInputValueChanged);
            codeInputField.onValueChanged.AddListener(HandleInputValueChanged);
        }
    }

    private void HandleConfirmButtonClicked()
    {
        string currentCode = codeInputField != null ? codeInputField.text : "";
        OnConfirmClicked?.Invoke(currentCode);
    }

    private void HandleCloseButtonClicked()
    {
        OnCloseClicked?.Invoke();
    }

    private void HandleInputValueChanged(string newValue)
    {
        if (statusMessageText != null && !string.IsNullOrEmpty(statusMessageText.text))
        {
            statusMessageText.text = "";
        }
    }

    // ── Pure View Render Methods (Được gọi từ GiftcodePanelController) ───────

    public string GetInputCode()
    {
        return codeInputField != null ? (codeInputField.text ?? "").Trim().ToUpperInvariant() : "";
    }

    public void SetInputCode(string code)
    {
        if (codeInputField != null)
        {
            codeInputField.SetTextWithoutNotify(code ?? "");
        }
    }

    public void ResetForm()
    {
        if (codeInputField != null)
        {
            codeInputField.SetTextWithoutNotify("");
            codeInputField.interactable = true;
        }

        if (statusMessageText != null)
        {
            statusMessageText.text = "";
        }

        SetRedeemingState(false);
    }

    public void SetRedeemingState(bool isRedeeming)
    {
        if (confirmButton != null)
        {
            confirmButton.interactable = !isRedeeming;
        }

        if (codeInputField != null)
        {
            codeInputField.interactable = !isRedeeming;
        }

        if (confirmButtonLabel != null)
        {
            confirmButtonLabel.text = isRedeeming ? "Đang xử lý..." : "Xác nhận";
        }
    }

    public void ShowStatusMessage(string message, bool isError, bool isInfo = false)
    {
        if (statusMessageText == null) return;

        statusMessageText.enableAutoSizing = true;
        statusMessageText.fontSizeMin = 20f;
        statusMessageText.fontSizeMax = 36f;
        statusMessageText.color = isInfo
            ? InfoTextColor
            : (isError ? ErrorTextColor : SuccessTextColor);
        statusMessageText.text = message ?? "";
    }

    public void SetPanelVisible(bool visible)
    {
        if (gameObject.activeSelf != visible)
        {
            gameObject.SetActive(visible);
        }
    }
}
