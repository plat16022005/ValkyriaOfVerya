using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối toàn bộ luồng Hộp Thư (PanelLetter) theo chuẩn MVC:
/// <para>
/// - Lắng nghe sự kiện tương tác từ <see cref="MailboxPanelView"/> (<see cref="MailboxPanelView.OnMailSelected"/>,
///   <see cref="MailboxPanelView.OnClaimClicked"/>, <see cref="MailboxPanelView.OnCloseClicked"/>).
/// - Gọi <see cref="MailService"/> để tải danh sách thư, đánh dấu đã đọc (<c>markMailRead</c>),
///   nhận thưởng từng thư (<c>claimMailReward</c>) hoặc nhận tất cả (<c>claimAllMailRewards</c>).
/// - Đẩy dữ liệu đã xử lý xuống <see cref="MailboxPanelView"/> để hiển thị lên màn hình.
/// </para>
/// </summary>
public class MailboxPanelController : MonoBehaviour
{
    [Tooltip("Component MailboxPanelView quản lý giao diện trên PanelLetter (để trống sẽ tự gọi GetComponent<MailboxPanelView>() trên cùng GameObject).")]
    [SerializeField] private MailboxPanelView view;

    private string selectedMailId = "";
    private string statusToastMessage = "";
    private float statusToastClearTime = 0f;

    private void Awake()
    {
        EnsureView();
        BindViewEvents();
    }

    private void OnEnable()
    {
        EnsureView();
        BindViewEvents();
        SubscribeServiceEvents();

        statusToastMessage = "";
        RefreshAll();
        if (!MailService.Instance.HasLoadedOnce)
        {
            MailService.Instance.InitializeAndFetch();
        }
    }

    private void OnDisable()
    {
        UnsubscribeServiceEvents();
    }

    private void Update()
    {
        if (!string.IsNullOrEmpty(statusToastMessage) && Time.unscaledTime >= statusToastClearTime)
        {
            statusToastMessage = "";
            RefreshDetailOnly();
        }
    }

    private void EnsureView()
    {
        if (view == null)
        {
            view = GetComponent<MailboxPanelView>()
                ?? GetComponentInChildren<MailboxPanelView>(true)
                ?? gameObject.AddComponent<MailboxPanelView>();
        }
        view.AutoFindReferences();
        view.ConfigureLayoutComponents();
    }

    private void BindViewEvents()
    {
        if (view == null) return;

        view.OnMailSelected -= HandleMailSelected;
        view.OnMailSelected += HandleMailSelected;

        view.OnClaimClicked -= HandleClaimClicked;
        view.OnClaimClicked += HandleClaimClicked;

        view.OnCloseClicked -= HandleCloseClicked;
        view.OnCloseClicked += HandleCloseClicked;
    }

    private void SubscribeServiceEvents()
    {
        MailService.Instance.OnMailboxUpdated -= RefreshAll;
        MailService.Instance.OnMailboxUpdated += RefreshAll;

        if (SystemConfigManager.HasInstance)
        {
            SystemConfigManager.Instance.OnItemConfigsLoaded -= RefreshAll;
            SystemConfigManager.Instance.OnItemConfigsLoaded += RefreshAll;
        }
    }

    private void UnsubscribeServiceEvents()
    {
        if (MailService.Instance != null)
        {
            MailService.Instance.OnMailboxUpdated -= RefreshAll;
        }

        if (SystemConfigManager.HasInstance)
        {
            SystemConfigManager.Instance.OnItemConfigsLoaded -= RefreshAll;
        }
    }

    /// <summary>
    /// Làm mới toàn bộ danh sách thư và chi tiết thư đang chọn thông qua MailService.
    /// </summary>
    public void RefreshAll()
    {
        if (view == null) return;

        IReadOnlyList<SystemMailData> mails = MailService.Instance.Mails;
        int totalCount = mails != null ? mails.Count : 0;
        view.SetMailboxHeaderCount(totalCount);

        SystemMailData selectedMail = MailService.Instance.GetMailById(selectedMailId);
        if (selectedMail == null && totalCount > 0)
        {
            selectedMail = mails[0];
            selectedMailId = selectedMail != null ? selectedMail.MailId : "";
        }

        if (selectedMail != null && !selectedMail.IsRead)
        {
            MailService.Instance.MarkMailAsRead(selectedMail);
        }

        view.PopulateMailList(mails, selectedMailId);
        RefreshDetailOnly();
    }

    private void RefreshDetailOnly()
    {
        if (view == null) return;

        SystemMailData selectedMail = MailService.Instance.GetMailById(selectedMailId);
        if (selectedMail == null)
        {
            view.DisplayEmptyState(MailService.Instance.IsLoading);
            return;
        }

        List<MailRewardSlotDisplayData> rewardSlots =
            MailService.Instance.BuildRewardSlots(selectedMail, view.DefaultRewardIconSprite);

        view.DisplayMailDetail(
            selectedMail,
            rewardSlots,
            statusToastMessage,
            MailService.Instance.IsClaiming,
            MailService.Instance.UnclaimedRewardMailCount);
    }

    private void HandleMailSelected(SystemMailData mail)
    {
        if (mail == null) return;

        bool changed = !string.Equals(selectedMailId, mail.MailId, StringComparison.Ordinal);
        selectedMailId = mail.MailId;
        statusToastMessage = "";

        if (!mail.IsRead)
        {
            MailService.Instance.MarkMailAsRead(mail);
        }

        if (changed && view != null)
        {
            view.ResetDetailScrollToTop();
        }

        RefreshAll();
    }

    private void HandleClaimClicked()
    {
        if (MailService.Instance.IsClaiming) return;

        SystemMailData selectedMail = MailService.Instance.GetMailById(selectedMailId);

        // 1. Nếu bức thư đang mở có phần thưởng chưa nhận -> gọi MailService nhận quà thư đó
        if (selectedMail != null && selectedMail.HasUnclaimedRewards)
        {
            RefreshDetailOnly();
            MailService.Instance.ClaimMailReward(selectedMail, (ok, msg, outcome) =>
            {
                if (ok && outcome != null && outcome.TotalRewards != null && outcome.TotalRewards.HasAnyReward)
                {
                    RewardToastPopup.ShowRewardsBundle(outcome.TotalRewards);
                }

                ShowStatusToast(ok
                    ? $"<color=#6BFF8D>{BuildClaimSummaryMessage(outcome, msg)}</color>"
                    : $"<color=#FF7B7B>{msg}</color>");
                RefreshAll();
            });
            return;
        }

        // 2. Nếu còn các bức thư khác chưa nhận quà -> gọi MailService nhận tất cả
        if (MailService.Instance.UnclaimedRewardMailCount > 0)
        {
            RefreshDetailOnly();
            MailService.Instance.ClaimAllMailRewards((ok, msg, outcome) =>
            {
                if (ok && outcome != null && outcome.TotalRewards != null && outcome.TotalRewards.HasAnyReward)
                {
                    RewardToastPopup.ShowRewardsBundle(outcome.TotalRewards);
                }

                ShowStatusToast(ok
                    ? $"<color=#6BFF8D>{BuildClaimSummaryMessage(outcome, msg)}</color>"
                    : $"<color=#FF7B7B>{msg}</color>");
                RefreshAll();
            });
        }
    }

    private void HandleCloseClicked()
    {
        var lobby = GetComponentInParent<LobbySceneUI>();
        if (lobby != null)
        {
            lobby.CloseLetterPanel();
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    private void ShowStatusToast(string richTextMessage, float duration = 4f)
    {
        statusToastMessage = richTextMessage ?? "";
        statusToastClearTime = Time.unscaledTime + duration;
        RefreshDetailOnly();
    }

    private static string BuildClaimSummaryMessage(MailClaimOutcome outcome, string fallbackMessage)
    {
        if (outcome == null || outcome.TotalRewards == null || !outcome.TotalRewards.HasAnyReward)
        {
            return !string.IsNullOrWhiteSpace(fallbackMessage) ? fallbackMessage : "Nhận phần thưởng thành công!";
        }

        var parts = new List<string>();
        var r = outcome.TotalRewards;
        if (r.Gold > 0) parts.Add($"+{PlayerWalletDocument.FormatCurrency(r.Gold)} Vàng");
        if (r.Gems > 0) parts.Add($"+{PlayerWalletDocument.FormatCurrency(r.Gems)} Ngọc");
        if (r.Energy > 0) parts.Add($"+{PlayerWalletDocument.FormatCurrency(r.Energy)} Thể Lực");

        if (r.Items != null)
        {
            for (int i = 0; i < r.Items.Count; i++)
            {
                var it = r.Items[i];
                if (it != null && it.Quantity > 0)
                {
                    parts.Add($"+{it.Quantity:N0} {it.ItemName}");
                }
            }
        }

        return parts.Count > 0
            ? $"Đã nhận: {string.Join("  •  ", parts)}"
            : (!string.IsNullOrWhiteSpace(fallbackMessage) ? fallbackMessage : "Nhận phần thưởng thành công!");
    }
}
