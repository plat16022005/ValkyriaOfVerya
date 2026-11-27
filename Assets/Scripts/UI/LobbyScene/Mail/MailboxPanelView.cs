using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Quản lý hiển thị giao diện Hộp Thư (PanelLetter) trong LobbyScene theo chuẩn MVC thuần túy.
/// <para>
/// - Chỉ phụ trách tham chiếu UI, bố cục Layout, sinh/tái sử dụng các thẻ <see cref="MailItemSlotView"/> (LetterUI.prefab)
///   và <see cref="MailRewardSlotView"/> (Reward.prefab), hiển thị nội dung thư và trạng thái nút bấm.
/// - Phát sự kiện (<see cref="OnMailSelected"/>, <see cref="OnClaimClicked"/>, <see cref="OnCloseClicked"/>)
///   để <see cref="MailboxPanelController"/> điều phối gọi <see cref="MailService"/>.
/// </para>
/// </summary>
public class MailboxPanelView : MonoBehaviour
{
    [Header("── Bảng Danh Sách Thư (Left Panel) ──────────────────")]
    [SerializeField] private GameObject leftPanelRoot;
    [SerializeField] private ScrollRect mailListScrollRect;
    [SerializeField] private RectTransform mailListContent;
    [SerializeField] private GameObject letterItemPrefab;
    [SerializeField] private TextMeshProUGUI mailboxTitleText;

    [Header("── Bảng Chi Tiết Thư & Phần Thưởng (Right Panel) ────")]
    [SerializeField] private GameObject rightPanelRoot;
    [SerializeField] private ScrollRect detailScrollRect;
    [SerializeField] private RectTransform detailContentContainer;
    [SerializeField] private TextMeshProUGUI detailBodyText;

    [Header("── Khu Vực Phần Thưởng Đính Kèm ─────────────────────")]
    [SerializeField] private GameObject rewardSectionRoot;
    [SerializeField] private ScrollRect rewardScrollRect;
    [SerializeField] private RectTransform rewardListContent;
    [SerializeField] private GameObject rewardItemPrefab;

    [Header("── Các Nút Tương Tác ────────────────────────────────")]
    [SerializeField] private Button claimButton;
    [SerializeField] private TextMeshProUGUI claimButtonLabel;
    [SerializeField] private Button closeButton;

    // ── Sự kiện UI gửi lên MailboxPanelController ────────────────────────────
    public event Action<SystemMailData> OnMailSelected;
    public event Action OnClaimClicked;
    public event Action OnCloseClicked;

    private readonly List<MailItemSlotView> spawnedMailSlots = new List<MailItemSlotView>();
    private readonly List<MailRewardSlotView> spawnedRewardSlots = new List<MailRewardSlotView>();
    private Sprite defaultRewardIconSprite;

    public Sprite DefaultRewardIconSprite => defaultRewardIconSprite;

    private void Awake()
    {
        AutoFindReferences();
        ConfigureLayoutComponents();
        BindButtons();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        AutoFindReferences();
    }
#endif

    private void OnEnable()
    {
        AutoFindReferences();
        ConfigureLayoutComponents();
        BindButtons();
    }

    private void BindButtons()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(HandleCloseButtonClicked);
            closeButton.onClick.AddListener(HandleCloseButtonClicked);
        }

        if (claimButton != null)
        {
            claimButton.onClick.RemoveListener(HandleClaimButtonClicked);
            claimButton.onClick.AddListener(HandleClaimButtonClicked);
        }
    }

    private void HandleCloseButtonClicked()
    {
        OnCloseClicked?.Invoke();
    }

    private void HandleClaimButtonClicked()
    {
        OnClaimClicked?.Invoke();
    }

    /// <summary>
    /// Tự động dò tìm toàn bộ thành phần con trong PanelLetter nếu chưa được gán trong Inspector.
    /// </summary>
    public void AutoFindReferences()
    {
        // 1. Phân biệt bảng Trái (Danh sách thư) và bảng Phải (Chi tiết thư + Phần thưởng)
        if (leftPanelRoot == null || rightPanelRoot == null || closeButton == null)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null) continue;

                Button directBtn = child.GetComponent<Button>();
                if (directBtn != null && child.GetComponentInChildren<ScrollRect>(true) == null)
                {
                    if (closeButton == null) closeButton = directBtn;
                    continue;
                }

                RectTransform rt = child as RectTransform;
                if (rt == null) continue;

                if (rt.anchoredPosition.x < -10f)
                {
                    if (leftPanelRoot == null) leftPanelRoot = child.gameObject;
                }
                else if (rt.anchoredPosition.x > 10f)
                {
                    if (rightPanelRoot == null) rightPanelRoot = child.gameObject;
                }
            }
        }

        // 2. Liên kết các thành phần trong Bảng Danh Sách Thư (Bên trái)
        if (leftPanelRoot != null)
        {
            if (mailListScrollRect == null)
            {
                mailListScrollRect = leftPanelRoot.GetComponentInChildren<ScrollRect>(true);
            }
            if (mailListContent == null && mailListScrollRect != null)
            {
                mailListContent = mailListScrollRect.content;
            }

            if (letterItemPrefab == null && mailListContent != null)
            {
                Transform existingLetter = mailListContent.Find("LetterUI");
                if (existingLetter == null && mailListContent.childCount > 0)
                {
                    existingLetter = mailListContent.GetChild(0);
                }
                if (existingLetter != null)
                {
                    letterItemPrefab = existingLetter.gameObject;
                }
            }

            if (mailboxTitleText == null)
            {
                var tmps = leftPanelRoot.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    if (tmps[i] == null) continue;
                    if (mailListContent != null && tmps[i].transform.IsChildOf(mailListContent)) continue;
                    mailboxTitleText = tmps[i];
                    break;
                }
            }
        }

        if (letterItemPrefab == null)
        {
            letterItemPrefab = Resources.Load<GameObject>("Prefabs/UI/LetterUI");
#if UNITY_EDITOR
            if (letterItemPrefab == null)
            {
                letterItemPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/LetterUI.prefab");
            }
#endif
        }

        // 3. Liên kết các thành phần trong Bảng Chi Tiết & Phần Thưởng (Bên phải)
        if (rightPanelRoot != null)
        {
            for (int i = 0; i < rightPanelRoot.transform.childCount; i++)
            {
                Transform child = rightPanelRoot.transform.GetChild(i);
                if (child == null) continue;

                ScrollRect directScroll = child.GetComponent<ScrollRect>();
                if (directScroll != null && detailScrollRect == null)
                {
                    detailScrollRect = directScroll;
                    detailContentContainer = directScroll.content;
                    if (detailContentContainer != null)
                    {
                        detailBodyText = detailContentContainer.GetComponentInChildren<TextMeshProUGUI>(true);
                    }
                    continue;
                }

                Button directBtn = child.GetComponent<Button>();
                if (directBtn != null && claimButton == null)
                {
                    claimButton = directBtn;
                    claimButtonLabel = directBtn.GetComponentInChildren<TextMeshProUGUI>(true);
                    continue;
                }

                ScrollRect nestedRewardScroll = child.GetComponentInChildren<ScrollRect>(true);
                if (nestedRewardScroll != null && rewardSectionRoot == null)
                {
                    rewardSectionRoot = child.gameObject;
                    rewardScrollRect = nestedRewardScroll;
                    rewardListContent = nestedRewardScroll.content;
                }
            }

            if (rewardItemPrefab == null && rewardListContent != null)
            {
                Transform existingReward = rewardListContent.Find("Reward");
                if (existingReward == null && rewardListContent.childCount > 0)
                {
                    existingReward = rewardListContent.GetChild(0);
                }
                if (existingReward != null)
                {
                    rewardItemPrefab = existingReward.gameObject;
                }
            }
        }

        if (rewardItemPrefab == null)
        {
            rewardItemPrefab = Resources.Load<GameObject>("Prefabs/UI/Reward");
#if UNITY_EDITOR
            if (rewardItemPrefab == null)
            {
                rewardItemPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Reward.prefab");
            }
#endif
        }

        if (defaultRewardIconSprite == null && rewardItemPrefab != null)
        {
            var slotView = rewardItemPrefab.GetComponent<MailRewardSlotView>()
                        ?? rewardItemPrefab.AddComponent<MailRewardSlotView>();
            slotView.AutoFindReferences();
            defaultRewardIconSprite = slotView.InitialIconSprite;
        }
    }

    /// <summary>
    /// Chuẩn hóa các LayoutGroup và ContentSizeFitter để danh sách thư, nội dung chi tiết và hàng phần thưởng
    /// tự động co giãn mượt mà.
    /// </summary>
    public void ConfigureLayoutComponents()
    {
        if (mailListContent != null)
        {
            var vlg = mailListContent.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.padding = new RectOffset(0, 0, 12, 24);
                vlg.spacing = 16f;
                vlg.childAlignment = TextAnchor.UpperCenter;
                vlg.childControlWidth = false;
                vlg.childControlHeight = false;
                vlg.childForceExpandWidth = false;
                vlg.childForceExpandHeight = false;
            }

            var csf = mailListContent.GetComponent<ContentSizeFitter>();
            if (csf != null)
            {
                csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
        }

        if (detailContentContainer != null)
        {
            var vlg = detailContentContainer.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.padding = new RectOffset(44, 44, 36, 36);
                vlg.spacing = 12f;
                vlg.childAlignment = TextAnchor.UpperLeft;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;
            }

            var csf = detailContentContainer.GetComponent<ContentSizeFitter>();
            if (csf != null)
            {
                csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
        }

        if (detailBodyText != null)
        {
            detailBodyText.richText = true;
            detailBodyText.textWrappingMode = TextWrappingModes.Normal;
            detailBodyText.overflowMode = TextOverflowModes.Overflow;
            detailBodyText.alignment = TextAlignmentOptions.TopLeft;
            detailBodyText.fontSize = 38f;
            detailBodyText.color = new Color(0.92f, 0.95f, 1f, 1f);
        }

        if (rewardListContent != null)
        {
            var hlg = rewardListContent.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null)
            {
                hlg.padding = new RectOffset(24, 24, 0, 0);
                hlg.spacing = 24f;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
            }

            var csf = rewardListContent.GetComponent<ContentSizeFitter>();
            if (csf != null)
            {
                csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            }
        }
    }

    // ── Các hàm Render do MailboxPanelController gọi ─────────────────────────

    public void SetMailboxHeaderCount(int totalCount)
    {
        if (mailboxTitleText != null)
        {
            mailboxTitleText.text = totalCount > 0 ? $"Hộp thư ({totalCount})" : "Hộp thư";
        }
    }

    public void PopulateMailList(IReadOnlyList<SystemMailData> mails, string selectedMailId)
    {
        if (mailListContent == null || letterItemPrefab == null) return;

        if (letterItemPrefab.transform.IsChildOf(mailListContent))
        {
            letterItemPrefab.SetActive(false);
        }

        var reusableSlots = new List<MailItemSlotView>();
        for (int i = 0; i < mailListContent.childCount; i++)
        {
            Transform child = mailListContent.GetChild(i);
            if (child == null || child.gameObject == letterItemPrefab) continue;

            var slot = child.GetComponent<MailItemSlotView>()
                    ?? child.gameObject.AddComponent<MailItemSlotView>();
            reusableSlots.Add(slot);
        }

        spawnedMailSlots.Clear();
        int count = mails != null ? mails.Count : 0;

        for (int i = 0; i < count; i++)
        {
            var mailData = mails[i];
            if (mailData == null) continue;

            MailItemSlotView slotView;
            if (i < reusableSlots.Count)
            {
                slotView = reusableSlots[i];
            }
            else
            {
                GameObject go = Instantiate(letterItemPrefab, mailListContent);
                go.transform.localScale = Vector3.one;
                slotView = go.GetComponent<MailItemSlotView>() ?? go.AddComponent<MailItemSlotView>();
            }

            slotView.gameObject.SetActive(true);
            slotView.name = $"Letter_{mailData.MailId}";
            bool isSelected = !string.IsNullOrEmpty(selectedMailId) &&
                              string.Equals(mailData.MailId, selectedMailId, StringComparison.Ordinal);
            slotView.Bind(mailData, mail => OnMailSelected?.Invoke(mail), isSelected);
            spawnedMailSlots.Add(slotView);
        }

        for (int i = count; i < reusableSlots.Count; i++)
        {
            reusableSlots[i].gameObject.SetActive(false);
        }
    }

    public void ResetDetailScrollToTop()
    {
        if (detailScrollRect != null)
        {
            detailScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    public void DisplayEmptyState(bool isLoading)
    {
        if (detailBodyText != null)
        {
            detailBodyText.text = isLoading
                ? "<color=#0284C7>Đang đồng bộ dữ liệu Hộp thư từ máy chủ...</color>"
                : "<size=44><b><color=#D97706>HỘP THƯ TRỐNG</color></b></size>\n\n" +
                  "<color=#334155>Hiện tại Chỉ Huy chưa có bức thư nào.\n" +
                  "Khi Hội Đồng Veyra gửi thông báo vận hành, quà sự kiện hoặc quà đền bù hỗ trợ, thư sẽ tự động hiển thị tại đây.</color>";
        }

        if (rewardSectionRoot != null) rewardSectionRoot.SetActive(false);
        if (claimButton != null) claimButton.gameObject.SetActive(false);
    }

    public void DisplayMailDetail(
        SystemMailData mail,
        List<MailRewardSlotDisplayData> rewardSlots,
        string statusToastMessage,
        bool isClaiming,
        int totalUnclaimedCount)
    {
        if (mail == null)
        {
            DisplayEmptyState(false);
            return;
        }

        if (detailBodyText != null)
        {
            detailBodyText.text = BuildFormattedMailDetailText(mail, statusToastMessage);
            LayoutRebuilder.ForceRebuildLayoutImmediate(detailBodyText.rectTransform);
            if (detailContentContainer != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(detailContentContainer);
            }
        }

        bool hasRewards = mail.HasRewards && mail.Rewards != null && mail.Rewards.HasAnyReward;
        if (rewardSectionRoot != null)
        {
            rewardSectionRoot.SetActive(hasRewards);
        }

        if (hasRewards)
        {
            PopulateRewardSlots(rewardSlots);
        }

        UpdateClaimButtonState(hasRewards, mail.IsClaimed, isClaiming, totalUnclaimedCount);
    }

    private void UpdateClaimButtonState(
        bool selectedMailHasRewards,
        bool selectedMailIsClaimed,
        bool isClaiming,
        int totalUnclaimedCount)
    {
        if (claimButton == null) return;

        if (selectedMailHasRewards)
        {
            claimButton.gameObject.SetActive(true);
            bool canClaimSelected = !selectedMailIsClaimed && !isClaiming;
            claimButton.interactable = canClaimSelected;

            if (claimButtonLabel != null)
            {
                if (isClaiming)
                {
                    claimButtonLabel.text = "Đang nhận...";
                }
                else if (selectedMailIsClaimed)
                {
                    claimButtonLabel.text = totalUnclaimedCount > 0
                        ? $"Nhận tất cả ({totalUnclaimedCount})"
                        : "Đã nhận";
                    if (totalUnclaimedCount > 0)
                    {
                        claimButton.interactable = true;
                    }
                }
                else
                {
                    claimButtonLabel.text = "Nhận tất cả";
                }
            }
        }
        else if (totalUnclaimedCount > 0)
        {
            claimButton.gameObject.SetActive(true);
            claimButton.interactable = !isClaiming;
            if (claimButtonLabel != null)
            {
                claimButtonLabel.text = isClaiming
                    ? "Đang nhận..."
                    : $"Nhận tất cả ({totalUnclaimedCount})";
            }
        }
        else
        {
            claimButton.gameObject.SetActive(false);
        }
    }

    public void PopulateRewardSlots(List<MailRewardSlotDisplayData> rewardSlots)
    {
        if (rewardListContent == null || rewardItemPrefab == null) return;

        if (rewardItemPrefab.transform.IsChildOf(rewardListContent))
        {
            rewardItemPrefab.SetActive(false);
        }

        var reusable = new List<MailRewardSlotView>();
        for (int i = 0; i < rewardListContent.childCount; i++)
        {
            Transform child = rewardListContent.GetChild(i);
            if (child == null || child.gameObject == rewardItemPrefab) continue;

            var slot = child.GetComponent<MailRewardSlotView>()
                    ?? child.gameObject.AddComponent<MailRewardSlotView>();
            reusable.Add(slot);
        }

        spawnedRewardSlots.Clear();
        int count = rewardSlots != null ? rewardSlots.Count : 0;

        for (int i = 0; i < count; i++)
        {
            var data = rewardSlots[i];
            if (data == null) continue;

            MailRewardSlotView slotView;
            if (i < reusable.Count)
            {
                slotView = reusable[i];
            }
            else
            {
                GameObject go = Instantiate(rewardItemPrefab, rewardListContent);
                go.transform.localScale = Vector3.one;
                slotView = go.GetComponent<MailRewardSlotView>() ?? go.AddComponent<MailRewardSlotView>();
            }

            slotView.gameObject.SetActive(true);
            slotView.name = $"Reward_{data.ItemId}_{i}";
            slotView.Bind(data);
            spawnedRewardSlots.Add(slotView);
        }

        for (int i = count; i < reusable.Count; i++)
        {
            reusable[i].gameObject.SetActive(false);
        }
    }

    private static string BuildFormattedMailDetailText(SystemMailData mail, string toastLine)
    {
        var sb = new StringBuilder(512);

        if (!string.IsNullOrWhiteSpace(toastLine))
        {
            sb.AppendLine($"<size=34><b>{toastLine}</b></size>");
            sb.AppendLine();
        }

        // Tiêu đề thư: Đậm nét, màu tím than / xanh đậm rõ ràng nổi bật trên nền sáng
        sb.AppendLine($"<size=46><b><color=#1E1B4B>{mail.Title}</color></b></size>");

        string categoryLabel = mail.GetCategoryDisplayLabel();
        string scopeLabel = string.Equals(mail.Type, "personal", StringComparison.OrdinalIgnoreCase)
            ? "Thư cá nhân"
            : "Toàn máy chủ";
        string sentTime = FormatIsoTime(mail.CreatedAt);
        string expiryTime = FormatIsoTime(mail.ExpiresAt);

        // Header thông tin phụ (Thẻ phân loại, người gửi, ngày gửi, hạn chót)
        sb.Append($"<size=30><color=#0D9488><b>[{categoryLabel} - {scopeLabel}]</b></color>   ");
        sb.Append($"<color=#334155>Người gửi: <b>{mail.SenderName}</b></color>");
        if (!string.IsNullOrEmpty(sentTime))
        {
            sb.Append($"   <color=#475569>|   Ngày gửi: {sentTime}</color>");
        }
        if (!string.IsNullOrEmpty(expiryTime))
        {
            sb.Append($"   <color=#D97706>|   Hết hạn: {expiryTime}</color>");
        }
        sb.AppendLine("</size>");

        if (!string.IsNullOrWhiteSpace(mail.ReferenceTicketId))
        {
            sb.AppendLine($"<size=28><color=#4338CA>Mã phiếu hỗ trợ: {mail.ReferenceTicketId}</color></size>");
        }

        sb.AppendLine("<color=#94A3B8>----------------------------------------------</color>");
        sb.AppendLine();
        // Nội dung thư: Tông màu Slate/Navy đậm tương phản hoàn hảo trên nền sáng
        sb.Append($"<color=#1E293B>{mail.Content}</color>");

        return sb.ToString();
    }

    private static string FormatIsoTime(string iso)
    {
        if (string.IsNullOrWhiteSpace(iso)) return "";
        if (DateTime.TryParse(
                iso.Trim(),
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal,
                out DateTime dt))
        {
            return dt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
        }
        return "";
    }
}
