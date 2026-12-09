using System;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối bảng nhập tên người chơi (<c>DontDestroyOnLoad</c>):
/// - Mở qua <see cref="Open"/>, gọi <see cref="PlayerRenameService"/> lưu lên server và báo callback khi xong.
/// </summary>
public class PlayerNameInputController : MonoBehaviour
{
    private static PlayerNameInputController instance;
    public static PlayerNameInputController Instance => instance;

    private PlayerNameInputView view;
    private Action<string> onConfirmedCallback;
    private bool isOpen;
    private bool isSubmitting;

    public bool IsOpen => isOpen;

    public static PlayerNameInputController EnsureInstance()
    {
        if (instance != null) return instance;
        var go = new GameObject("PlayerNameInputController");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PlayerNameInputController>();
        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        EnsureView();
    }

    private void OnDestroy()
    {
        if (view != null)
        {
            view.OnConfirmClicked -= HandleConfirmClicked;
        }
        if (instance == this) instance = null;
    }

    private void EnsureView()
    {
        if (view != null) return;
        view = PlayerNameInputView.CreateRuntimeOverlay();
        view.OnConfirmClicked += HandleConfirmClicked;
    }

    public void Open(Action<string> onConfirmed, string customTitle = null, string customSubtitle = null)
    {
        EnsureView();
        onConfirmedCallback = onConfirmed;
        isOpen = true;
        isSubmitting = false;

        view.Show(customTitle, customSubtitle, "");
    }

    public void CloseWithoutConfirm()
    {
        isOpen = false;
        isSubmitting = false;
        onConfirmedCallback = null;
        view?.Hide();
    }

    private void HandleConfirmClicked(string rawName)
    {
        if (!isOpen || isSubmitting) return;

        if (!PlayerRenameService.Instance.ValidateName(rawName, out _, out string validationError))
        {
            view?.ShowError(validationError);
            return;
        }

        isSubmitting = true;
        view?.SetSubmitting(true);
        view?.ShowError("");

        PlayerRenameService.Instance.SetPlayerInGameName(
            rawName,
            onSuccess: savedName =>
            {
                if (!isOpen) return;
                Action<string> callback = onConfirmedCallback;
                isOpen = false;
                isSubmitting = false;
                onConfirmedCallback = null;

                view?.SetSubmitting(false);
                view?.Hide();
                callback?.Invoke(savedName);
            },
            onFailure: err =>
            {
                isSubmitting = false;
                view?.SetSubmitting(false);
                view?.ShowError(err);
            });
    }
}
