using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện 1 dòng người chơi / Valkyria trong Bảng Xếp Hạng (<c>LeaderboardRowItem.prefab</c>).
/// </summary>
public class LeaderboardRowView : MonoBehaviour
{
    [Header("── Tham Chiếu Row UI ────────────────────────────")]
    [SerializeField] private Image rowBackground;
    [SerializeField] private Image rowBorder;
    [SerializeField] private Image rankBadgeBackground;
    [SerializeField] private TMP_Text rankText;
    [SerializeField] private Image avatarBorder;
    [SerializeField] private Image avatarImage;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private GameObject extraBadgeRoot;
    [SerializeField] private TMP_Text extraBadgeText;
    [SerializeField] private TMP_Text scoreValueText;
    [SerializeField] private TMP_Text scoreLabelText;
    [SerializeField] private Button rowClickButton;
    [SerializeField] private Button inspectButton;

    private static readonly Color DefaultRowBg = new Color(0.11f, 0.08f, 0.21f, 0.94f);
    private static readonly Color SelfRowBg = new Color(0.17f, 0.14f, 0.34f, 0.98f);
    private static readonly Color GoldColor = new Color(1f, 0.80f, 0.22f, 1f);
    private static readonly Color SilverColor = new Color(0.78f, 0.86f, 0.96f, 1f);
    private static readonly Color BronzeColor = new Color(0.88f, 0.56f, 0.30f, 1f);
    private static readonly Color NormalBorderColor = new Color(0.42f, 0.31f, 0.66f, 0.72f);
    private static readonly Color SelfBorderColor = new Color(0.35f, 0.88f, 1f, 0.95f);

    private LeaderboardEntryData boundEntry;
    private Action<LeaderboardEntryData> onInspectCallback;

    private void Awake()
    {
        AutoFindReferences();
    }

    public void AutoFindReferences()
    {
        if (rowBackground == null) rowBackground = GetComponent<Image>();
        if (rowClickButton == null) rowClickButton = GetComponent<Button>();
        if (rowBorder == null) rowBorder = transform.Find("RowBorder")?.GetComponent<Image>();

        if (rankBadgeBackground == null) rankBadgeBackground = transform.Find("RankBadge")?.GetComponent<Image>();
        if (rankText == null) rankText = transform.Find("RankBadge/RankText")?.GetComponent<TMP_Text>();

        Transform avBox = transform.Find("AvatarBox");
        if (avBox != null)
        {
            if (avatarBorder == null) avatarBorder = avBox.Find("AvatarBorder")?.GetComponent<Image>();
            if (avatarImage == null) avatarImage = avBox.Find("AvatarIcon")?.GetComponent<Image>();
        }

        if (titleText == null) titleText = transform.Find("InfoCol/TitleRow/TitleText")?.GetComponent<TMP_Text>();
        if (extraBadgeRoot == null) extraBadgeRoot = transform.Find("InfoCol/TitleRow/ExtraBadge")?.gameObject;
        if (extraBadgeText == null) extraBadgeText = transform.Find("InfoCol/TitleRow/ExtraBadge/Text")?.GetComponent<TMP_Text>();
        if (subtitleText == null) subtitleText = transform.Find("InfoCol/SubtitleText")?.GetComponent<TMP_Text>();

        if (scoreValueText == null) scoreValueText = transform.Find("ScoreCol/ScoreValueText")?.GetComponent<TMP_Text>();
        if (scoreLabelText == null) scoreLabelText = transform.Find("ScoreCol/ScoreLabelText")?.GetComponent<TMP_Text>();
        if (inspectButton == null) inspectButton = transform.Find("InspectButton")?.GetComponent<Button>();
    }

    public void Bind(
        LeaderboardEntryData entry,
        LeaderboardCategory category,
        Sprite portrait,
        Action<LeaderboardEntryData> onInspect)
    {
        AutoFindReferences();
        boundEntry = entry;
        onInspectCallback = onInspect;

        if (entry == null) return;

        Color accent = ResolveRankAccent(entry.Rank);

        if (rowBackground != null)
        {
            rowBackground.color = entry.IsCurrentUser ? SelfRowBg : DefaultRowBg;
        }

        if (rowBorder != null)
        {
            if (entry.IsCurrentUser)
            {
                rowBorder.color = SelfBorderColor;
            }
            else if (entry.Rank <= 3)
            {
                Color topBorder = accent;
                topBorder.a = 0.90f;
                rowBorder.color = topBorder;
            }
            else
            {
                rowBorder.color = NormalBorderColor;
            }
        }

        if (rankBadgeBackground != null)
        {
            rankBadgeBackground.color = entry.Rank <= 3
                ? new Color(accent.r * 0.35f, accent.g * 0.30f, accent.b * 0.25f, 0.96f)
                : new Color(0.18f, 0.14f, 0.30f, 0.95f);
        }

        if (rankText != null)
        {
            rankText.text = $"#{entry.Rank}";
            rankText.color = entry.Rank <= 3 ? accent : new Color(0.84f, 0.80f, 0.98f, 1f);
        }

        if (avatarImage != null)
        {
            avatarImage.sprite = portrait;
            avatarImage.enabled = portrait != null;
            avatarImage.preserveAspect = true;
        }

        if (avatarBorder != null)
        {
            if (category == LeaderboardCategory.StrongestValkyria)
            {
                avatarBorder.color = HeroQualityConfig.GetQualityColor(entry.HeroQuality);
            }
            else
            {
                avatarBorder.color = entry.Rank <= 3 ? accent : new Color(0.65f, 0.55f, 0.92f, 0.95f);
            }
        }

        if (titleText != null)
        {
            titleText.text = entry.ResolveDisplayTitle(category);
            titleText.color = entry.Rank == 1 ? GoldColor : Color.white;
        }

        if (extraBadgeRoot != null)
        {
            bool showBadge = category == LeaderboardCategory.StrongestValkyria || entry.IsCurrentUser;
            extraBadgeRoot.SetActive(showBadge);
            if (showBadge && extraBadgeText != null)
            {
                if (category == LeaderboardCategory.StrongestValkyria)
                {
                    string qName = HeroQualityConfig.GetQualityName(entry.HeroQuality);
                    extraBadgeText.text = $"{qName} · ★{Mathf.Max(1, entry.HeroStar)}";
                    extraBadgeText.color = HeroQualityConfig.GetQualityColor(entry.HeroQuality);
                }
                else
                {
                    extraBadgeText.text = "BẠN";
                    extraBadgeText.color = SelfBorderColor;
                }
            }
        }

        if (titleText != null && titleText.transform.parent is RectTransform titleRowRt)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(titleRowRt);
        }

        if (subtitleText != null)
        {
            subtitleText.text = entry.SubtitleText ?? "";
        }

        if (scoreValueText != null)
        {
            scoreValueText.text = string.IsNullOrEmpty(entry.MetricDisplay)
                ? PlayerWalletDocument.FormatCurrency(entry.PrimaryScore)
                : entry.MetricDisplay;
            scoreValueText.color = entry.Rank <= 3 ? accent : new Color(1f, 0.90f, 0.48f, 1f);
        }

        if (scoreLabelText != null)
        {
            scoreLabelText.text = LeaderboardCategoryUtil.GetScoreHeaderLabel(category);
        }

        if (rowClickButton != null)
        {
            rowClickButton.onClick.RemoveListener(HandleInspectClicked);
            rowClickButton.onClick.AddListener(HandleInspectClicked);
        }

        if (inspectButton != null)
        {
            inspectButton.onClick.RemoveListener(HandleInspectClicked);
            inspectButton.onClick.AddListener(HandleInspectClicked);
            inspectButton.interactable = !string.IsNullOrWhiteSpace(entry.UserId);
        }
    }

    private void HandleInspectClicked()
    {
        if (boundEntry != null)
        {
            onInspectCallback?.Invoke(boundEntry);
        }
    }

    public static Color ResolveRankAccent(int rank)
    {
        switch (rank)
        {
            case 1: return GoldColor;
            case 2: return SilverColor;
            case 3: return BronzeColor;
            default: return new Color(0.66f, 0.56f, 0.95f, 1f);
        }
    }
}
