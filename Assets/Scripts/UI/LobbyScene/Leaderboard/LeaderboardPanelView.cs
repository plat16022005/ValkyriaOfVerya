using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện Bảng Xếp Hạng tổng hợp (<c>PanelLeaderboard</c>) trên <c>LobbyScene</c>.
/// </summary>
public class LeaderboardPanelView : MonoBehaviour
{
    [Serializable]
    public class CategoryTabUI
    {
        public LeaderboardCategory Category;
        public Button Button;
        public Image BackgroundImage;
        public TMP_Text LabelText;
        public Image BorderImage;
    }

    [Serializable]
    public class PodiumSlotUI
    {
        public GameObject Root;
        public Button Button;
        public Image AvatarBorder;
        public Image AvatarIcon;
        public TMP_Text TitleText;
        public TMP_Text SubtitleText;
        public TMP_Text ScoreText;
    }

    private static readonly Color ActiveTabBg = new Color(0.45f, 0.20f, 0.82f, 0.96f);
    private static readonly Color InactiveTabBg = new Color(0.16f, 0.08f, 0.34f, 0.90f);
    private static readonly Color ActiveTabText = new Color(1f, 0.90f, 0.45f, 1f);
    private static readonly Color InactiveTabText = new Color(0.78f, 0.74f, 0.94f, 1f);
    private static readonly Color ActiveTabBorder = new Color(1f, 0.86f, 0.35f, 0.95f);
    private static readonly Color InactiveTabBorder = new Color(0.48f, 0.35f, 0.78f, 0.80f);

    [Header("── Header & Điều Hướng ──────────────────────────")]
    [SerializeField] private Button closeButton;
    [SerializeField] private Button refreshButton;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private GameObject statusBadgeRoot;
    [SerializeField] private TMP_Text statusBadgeText;
    [SerializeField] private List<CategoryTabUI> categoryTabs = new List<CategoryTabUI>();

    [Header("── Bục Top 3 ────────────────────────────────────")]
    [SerializeField] private List<PodiumSlotUI> podiumSlots = new List<PodiumSlotUI>();

    [Header("── Danh Sách Xếp Hạng ───────────────────────────")]
    [SerializeField] private RectTransform listContent;
    [SerializeField] private GameObject rowItemPrefab;
    [SerializeField] private TMP_Text emptyText;

    [Header("── Footer Hạng Của Bản Thân ─────────────────────")]
    [SerializeField] private TMP_Text myRankText;
    [SerializeField] private Image myAvatarBorder;
    [SerializeField] private Image myAvatarIcon;
    [SerializeField] private TMP_Text myTitleText;
    [SerializeField] private TMP_Text mySubtitleText;
    [SerializeField] private TMP_Text myScoreText;
    [SerializeField] private Button myInspectButton;

    [SerializeField] private TMP_FontAsset fallbackFont;
    [SerializeField] private Sprite fallbackBorderSprite;

    public event Action OnCloseClicked;
    public event Action OnRefreshClicked;
    public event Action<LeaderboardCategory> OnCategorySelected;
    public event Action<LeaderboardEntryData> OnInspectEntryClicked;

    private readonly List<LeaderboardRowView> pooledRows = new List<LeaderboardRowView>();
    private readonly LeaderboardEntryData[] podiumBoundEntries = new LeaderboardEntryData[3];
    private LeaderboardEntryData footerBoundEntry;
    private bool isBound;

    public void SetRowItemPrefab(GameObject prefab)
    {
        if (prefab != null) rowItemPrefab = prefab;
    }

    public void SetFallbackAssets(TMP_FontAsset font, Sprite borderSprite)
    {
        if (font != null) fallbackFont = font;
        if (borderSprite != null) fallbackBorderSprite = borderSprite;
    }

    private void Awake()
    {
        AutoFindReferences();
        BindUIEvents();
    }

    public void AutoFindReferences()
    {
        if (rowItemPrefab == null)
        {
            rowItemPrefab = Resources.Load<GameObject>("Prefabs/UI/LeaderboardRowItem");
#if UNITY_EDITOR
            if (rowItemPrefab == null)
            {
                rowItemPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/LeaderboardRowItem.prefab");
            }
#endif
        }

        Transform frame = transform.Find("WindowFrame");
        if (frame == null) return;

        if (closeButton == null) closeButton = frame.Find("CloseButton")?.GetComponent<Button>();

        Transform header = frame.Find("HeaderBar");
        if (header != null)
        {
            if (refreshButton == null) refreshButton = header.Find("RefreshButton")?.GetComponent<Button>();
            if (subtitleText == null) subtitleText = header.Find("SubtitleText")?.GetComponent<TMP_Text>();
            if (statusBadgeRoot == null) statusBadgeRoot = header.Find("StatusBadge")?.gameObject;
            if (statusBadgeText == null) statusBadgeText = header.Find("StatusBadge/Text")?.GetComponent<TMP_Text>();

            Transform tabs = header.Find("CategoryTabs");
            if (tabs != null && (categoryTabs == null || categoryTabs.Count < 5))
            {
                categoryTabs = new List<CategoryTabUI>(5);
                AddTabIfFound(tabs, "TabLevel", LeaderboardCategory.Level);
                AddTabIfFound(tabs, "TabCombatPower", LeaderboardCategory.CombatPower);
                AddTabIfFound(tabs, "TabStory", LeaderboardCategory.Story);
                AddTabIfFound(tabs, "TabArena", LeaderboardCategory.Arena);
                AddTabIfFound(tabs, "TabValkyria", LeaderboardCategory.StrongestValkyria);
            }
        }

        Transform podium = frame.Find("Top3PodiumBar");
        if (podium != null && (podiumSlots == null || podiumSlots.Count < 3))
        {
            podiumSlots = new List<PodiumSlotUI>(3)
            {
                FindPodiumSlot(podium, "PodiumSlot1"),
                FindPodiumSlot(podium, "PodiumSlot2"),
                FindPodiumSlot(podium, "PodiumSlot3"),
            };
        }

        Transform list = frame.Find("ListContainer");
        if (list != null)
        {
            if (listContent == null) listContent = list.Find("LeaderboardScrollView/Viewport/Content")?.GetComponent<RectTransform>();
            if (emptyText == null) emptyText = list.Find("EmptyText")?.GetComponent<TMP_Text>();
        }

        Transform footer = frame.Find("MyRankFooter");
        if (footer != null)
        {
            if (myRankText == null) myRankText = footer.Find("RankBadge/RankText")?.GetComponent<TMP_Text>();
            if (myAvatarBorder == null) myAvatarBorder = footer.Find("AvatarBox/AvatarBorder")?.GetComponent<Image>();
            if (myAvatarIcon == null) myAvatarIcon = footer.Find("AvatarBox/AvatarIcon")?.GetComponent<Image>();
            if (myTitleText == null) myTitleText = footer.Find("TitleText")?.GetComponent<TMP_Text>();
            if (mySubtitleText == null) mySubtitleText = footer.Find("SubtitleText")?.GetComponent<TMP_Text>();
            if (myScoreText == null) myScoreText = footer.Find("ScoreValueText")?.GetComponent<TMP_Text>();
            if (myInspectButton == null) myInspectButton = footer.Find("InspectButton")?.GetComponent<Button>();
        }
    }

    private void AddTabIfFound(Transform tabsParent, string childName, LeaderboardCategory category)
    {
        Transform tr = tabsParent.Find(childName);
        if (tr == null) return;
        categoryTabs.Add(new CategoryTabUI
        {
            Category = category,
            Button = tr.GetComponent<Button>(),
            BackgroundImage = tr.GetComponent<Image>(),
            LabelText = tr.Find("Text")?.GetComponent<TMP_Text>(),
            BorderImage = tr.Find("BorderOutline")?.GetComponent<Image>(),
        });
    }

    private static PodiumSlotUI FindPodiumSlot(Transform podiumParent, string childName)
    {
        Transform tr = podiumParent.Find(childName);
        if (tr == null) return new PodiumSlotUI();
        return new PodiumSlotUI
        {
            Root = tr.gameObject,
            Button = tr.GetComponent<Button>(),
            AvatarBorder = tr.Find("AvatarBox/AvatarBorder")?.GetComponent<Image>(),
            AvatarIcon = tr.Find("AvatarBox/AvatarIcon")?.GetComponent<Image>(),
            TitleText = tr.Find("TitleText")?.GetComponent<TMP_Text>(),
            SubtitleText = tr.Find("SubtitleText")?.GetComponent<TMP_Text>(),
            ScoreText = tr.Find("ScoreText")?.GetComponent<TMP_Text>(),
        };
    }

    public void BindUIEvents()
    {
        if (isBound) return;
        isBound = true;

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(HandleCloseClicked);
            closeButton.onClick.AddListener(HandleCloseClicked);
        }

        if (refreshButton != null)
        {
            refreshButton.onClick.RemoveListener(HandleRefreshClicked);
            refreshButton.onClick.AddListener(HandleRefreshClicked);
        }

        if (myInspectButton != null)
        {
            myInspectButton.onClick.RemoveListener(HandleFooterInspectClicked);
            myInspectButton.onClick.AddListener(HandleFooterInspectClicked);
        }

        if (categoryTabs != null)
        {
            for (int i = 0; i < categoryTabs.Count; i++)
            {
                CategoryTabUI tab = categoryTabs[i];
                if (tab == null || tab.Button == null) continue;
                LeaderboardCategory captured = tab.Category;
                tab.Button.onClick.RemoveAllListeners();
                tab.Button.onClick.AddListener(() => OnCategorySelected?.Invoke(captured));
            }
        }

        if (podiumSlots != null)
        {
            for (int i = 0; i < podiumSlots.Count && i < 3; i++)
            {
                PodiumSlotUI slot = podiumSlots[i];
                if (slot == null || slot.Button == null) continue;
                int capturedIdx = i;
                slot.Button.onClick.RemoveAllListeners();
                slot.Button.onClick.AddListener(() =>
                {
                    LeaderboardEntryData e = podiumBoundEntries[capturedIdx];
                    if (e != null) OnInspectEntryClicked?.Invoke(e);
                });
            }
        }
    }

    private void HandleCloseClicked() => OnCloseClicked?.Invoke();
    private void HandleRefreshClicked() => OnRefreshClicked?.Invoke();

    private void HandleFooterInspectClicked()
    {
        if (footerBoundEntry != null)
        {
            OnInspectEntryClicked?.Invoke(footerBoundEntry);
        }
    }

    public void Show()
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    public void Hide()
    {
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }

    public void RenderCategoryTabs(LeaderboardCategory activeCategory)
    {
        if (subtitleText != null)
        {
            subtitleText.text = LeaderboardCategoryUtil.GetPanelSubtitle(activeCategory);
        }

        if (categoryTabs == null) return;
        for (int i = 0; i < categoryTabs.Count; i++)
        {
            CategoryTabUI tab = categoryTabs[i];
            if (tab == null) continue;
            bool isActive = tab.Category == activeCategory;
            if (tab.BackgroundImage != null) tab.BackgroundImage.color = isActive ? ActiveTabBg : InactiveTabBg;
            if (tab.LabelText != null) tab.LabelText.color = isActive ? ActiveTabText : InactiveTabText;
            if (tab.BorderImage != null) tab.BorderImage.color = isActive ? ActiveTabBorder : InactiveTabBorder;
        }
    }

    public void SetStatusBadge(bool visible, string message = "")
    {
        if (statusBadgeRoot != null) statusBadgeRoot.SetActive(visible);
        if (statusBadgeText != null && !string.IsNullOrEmpty(message)) statusBadgeText.text = message;
    }

    public void SetRefreshingState(bool refreshing)
    {
        if (refreshButton != null) refreshButton.interactable = !refreshing;
    }

    public void RenderLeaderboard(LeaderboardPageData page, Func<LeaderboardEntryData, Sprite> portraitResolver)
    {
        AutoFindReferences();
        BindUIEvents();

        LeaderboardCategory category = page != null ? page.Category : LeaderboardCategory.CombatPower;
        List<LeaderboardEntryData> entries = page != null && page.Entries != null
            ? page.Entries
            : new List<LeaderboardEntryData>();

        RenderTop3Podium(entries, category, portraitResolver);
        RenderListRows(entries, category, portraitResolver);
        RenderMyRankFooter(page != null ? page.MyEntry : null, category, portraitResolver);
    }

    private void RenderTop3Podium(
        List<LeaderboardEntryData> entries,
        LeaderboardCategory category,
        Func<LeaderboardEntryData, Sprite> portraitResolver)
    {
        if (podiumSlots == null) return;

        for (int i = 0; i < podiumSlots.Count && i < 3; i++)
        {
            PodiumSlotUI slot = podiumSlots[i];
            if (slot == null || slot.Root == null) continue;

            LeaderboardEntryData entry = i < entries.Count ? entries[i] : null;
            podiumBoundEntries[i] = entry;

            if (entry == null)
            {
                if (slot.TitleText != null) slot.TitleText.text = "Chưa có";
                if (slot.SubtitleText != null) slot.SubtitleText.text = "Chưa có dữ liệu";
                if (slot.ScoreText != null) slot.ScoreText.text = "--";
                if (slot.AvatarIcon != null) slot.AvatarIcon.enabled = false;
                if (slot.Button != null) slot.Button.interactable = false;
                continue;
            }

            Sprite portrait = portraitResolver != null ? portraitResolver(entry) : null;
            if (slot.AvatarIcon != null)
            {
                slot.AvatarIcon.sprite = portrait;
                slot.AvatarIcon.enabled = portrait != null;
                slot.AvatarIcon.preserveAspect = true;
            }

            if (slot.AvatarBorder != null)
            {
                slot.AvatarBorder.color = category == LeaderboardCategory.StrongestValkyria
                    ? HeroQualityConfig.GetQualityColor(entry.HeroQuality)
                    : LeaderboardRowView.ResolveRankAccent(entry.Rank);
            }

            if (slot.TitleText != null)
            {
                string title = entry.ResolveDisplayTitle(category);
                slot.TitleText.text = entry.IsCurrentUser && category != LeaderboardCategory.StrongestValkyria
                    ? $"{title} (Bạn)"
                    : title;
            }

            if (slot.SubtitleText != null)
            {
                slot.SubtitleText.text = category == LeaderboardCategory.StrongestValkyria
                    ? $"{entry.PlayerName} · ★{Mathf.Max(1, entry.HeroStar)} · Lv.{Mathf.Max(1, entry.HeroLevel)}"
                    : entry.SubtitleText;
            }

            if (slot.ScoreText != null)
            {
                slot.ScoreText.text = string.IsNullOrEmpty(entry.MetricDisplay)
                    ? PlayerWalletDocument.FormatCurrency(entry.PrimaryScore)
                    : entry.MetricDisplay;
            }

            if (slot.Button != null)
            {
                slot.Button.interactable = !string.IsNullOrWhiteSpace(entry.UserId);
            }
        }
    }

    private void RenderListRows(
        List<LeaderboardEntryData> entries,
        LeaderboardCategory category,
        Func<LeaderboardEntryData, Sprite> portraitResolver)
    {
        if (listContent == null) return;

        bool hasEntries = entries != null && entries.Count > 0;
        if (emptyText != null) emptyText.gameObject.SetActive(!hasEntries);

        int count = hasEntries ? entries.Count : 0;
        EnsurePoolSize(count);

        for (int i = 0; i < pooledRows.Count; i++)
        {
            LeaderboardRowView row = pooledRows[i];
            if (row == null) continue;

            if (i < count)
            {
                row.gameObject.SetActive(true);
                LeaderboardEntryData entry = entries[i];
                Sprite portrait = portraitResolver != null ? portraitResolver(entry) : null;
                row.Bind(entry, category, portrait, e => OnInspectEntryClicked?.Invoke(e));
            }
            else
            {
                row.gameObject.SetActive(false);
            }
        }
    }

    private void RenderMyRankFooter(
        LeaderboardEntryData myEntry,
        LeaderboardCategory category,
        Func<LeaderboardEntryData, Sprite> portraitResolver)
    {
        footerBoundEntry = myEntry;

        if (myEntry == null)
        {
            if (myRankText != null) myRankText.text = "#--";
            if (myTitleText != null) myTitleText.text = "Chưa có dữ liệu";
            if (mySubtitleText != null) mySubtitleText.text = "";
            if (myScoreText != null) myScoreText.text = "--";
            if (myAvatarIcon != null) myAvatarIcon.enabled = false;
            if (myInspectButton != null) myInspectButton.interactable = false;
            return;
        }

        if (myRankText != null) myRankText.text = $"#{myEntry.Rank}";
        if (myTitleText != null) myTitleText.text = myEntry.ResolveDisplayTitle(category);
        if (mySubtitleText != null) mySubtitleText.text = myEntry.SubtitleText ?? "";
        if (myScoreText != null)
        {
            myScoreText.text = string.IsNullOrEmpty(myEntry.MetricDisplay)
                ? PlayerWalletDocument.FormatCurrency(myEntry.PrimaryScore)
                : myEntry.MetricDisplay;
        }

        Sprite portrait = portraitResolver != null ? portraitResolver(myEntry) : null;
        if (myAvatarIcon != null)
        {
            myAvatarIcon.sprite = portrait;
            myAvatarIcon.enabled = portrait != null;
            myAvatarIcon.preserveAspect = true;
        }
        if (myAvatarBorder != null && category == LeaderboardCategory.StrongestValkyria)
        {
            myAvatarBorder.color = HeroQualityConfig.GetQualityColor(myEntry.HeroQuality);
        }

        if (myInspectButton != null)
        {
            myInspectButton.interactable = !string.IsNullOrWhiteSpace(myEntry.UserId);
        }
    }

    private void EnsurePoolSize(int needed)
    {
        if (listContent == null) return;

        while (pooledRows.Count < needed)
        {
            GameObject go = rowItemPrefab != null
                ? Instantiate(rowItemPrefab, listContent, false)
                : LeaderboardUiFactory.BuildRowTemplate(listContent, fallbackFont, fallbackBorderSprite);

            LeaderboardRowView row = go.GetComponent<LeaderboardRowView>() ?? go.AddComponent<LeaderboardRowView>();
            row.AutoFindReferences();
            pooledRows.Add(row);
        }
    }
}
