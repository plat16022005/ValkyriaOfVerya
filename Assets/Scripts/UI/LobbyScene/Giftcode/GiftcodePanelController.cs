using System;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối bảng nhập mã quà tặng (PanelGiftcode) trong LobbyScene theo chuẩn MVC 5 lớp:
/// - Lắng nghe sự kiện bấm nút Xác nhận và nút Đóng từ <see cref="GiftcodePanelView"/>.
/// - Gọi <see cref="GiftcodeService"/> để kiểm tra và đổi mã quà tặng trên máy chủ.
/// - Cập nhật trạng thái xử lý và thông báo kết quả thuần chữ (không icon/emoji) lên <see cref="GiftcodePanelView"/>.
/// </summary>
public class GiftcodePanelController : MonoBehaviour
{
    [Tooltip("View hiển thị giao diện nhập mã Giftcode (để trống sẽ tự tìm trên cùng GameObject).")]
    [SerializeField] private GiftcodePanelView view;

    public event Action OnPanelClosed;

    private void Awake()
    {
        EnsureView();
        BindViewEvents();
    }

    private void OnEnable()
    {
        EnsureView();
        BindViewEvents();
        view?.ResetForm();
    }

    private void OnDestroy()
    {
        UnbindViewEvents();
    }

    private void EnsureView()
    {
        if (view == null)
        {
            view = GetComponent<GiftcodePanelView>() ?? gameObject.AddComponent<GiftcodePanelView>();
        }
        view.AutoFindReferences();
        view.BindUIEvents();
    }

    private void BindViewEvents()
    {
        if (view == null) return;
        UnbindViewEvents();

        view.OnConfirmClicked += HandleConfirmClicked;
        view.OnCloseClicked += HandleCloseClicked;
    }

    private void UnbindViewEvents()
    {
        if (view == null) return;

        view.OnConfirmClicked -= HandleConfirmClicked;
        view.OnCloseClicked -= HandleCloseClicked;
    }

    public void OpenPanel()
    {
        EnsureView();
        view.SetPanelVisible(true);
        view.ResetForm();
    }

    public void ClosePanel()
    {
        if (view != null)
        {
            view.SetPanelVisible(false);
        }
        else
        {
            gameObject.SetActive(false);
        }
        OnPanelClosed?.Invoke();
    }

    private void HandleCloseClicked()
    {
        ClosePanel();
    }

    private void HandleConfirmClicked(string rawCode)
    {
        if (view == null) return;

        string normalized = (rawCode ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalized))
        {
            view.ShowStatusMessage("Vui lòng nhập mã Giftcode.", isError: true);
            return;
        }

        view.SetInputCode(normalized);
        view.SetRedeemingState(true);
        view.ShowStatusMessage("Đang kiểm tra mã Giftcode...", isError: false, isInfo: true);

        GiftcodeService.Instance.RedeemGiftcode(
            normalized,
            onSuccess: outcome =>
            {
                if (view == null) return;
                view.SetRedeemingState(false);
                view.SetInputCode("");

                string displayMessage = outcome != null && !string.IsNullOrWhiteSpace(outcome.Message)
                    ? outcome.Message.Trim()
                    : $"Nhập mã {normalized} thành công! Phần thưởng đã được gửi vào Hộp thư của bạn.";

                view.ShowStatusMessage(displayMessage, isError: false);
            },
            onFailure: errorMsg =>
            {
                if (view == null) return;
                view.SetRedeemingState(false);
                view.ShowStatusMessage(errorMsg, isError: true);
            });
    }
}
