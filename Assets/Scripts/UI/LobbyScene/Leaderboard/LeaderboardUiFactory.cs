using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [Factory] Dựng hoàn chỉnh cấu trúc UI của <c>PanelLeaderboard</c> và <c>LeaderboardRowItem</c>
/// đồng bộ phong cách sci-fi tím/vàng với <c>PanelShop</c> (chạy được cả trong Editor Builder lẫn Runtime fallback).
/// </summary>
public static class LeaderboardUiFactory
{
    public static GameObject BuildRowTemplate(Transform parent, TMP_FontAsset font, Sprite borderSprite)
    {
        var row = new GameObject("LeaderboardRowItem", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        if (parent != null)
        {
            row.transform.SetParent(parent, false);
        }

        var rt = row.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(1920f, 122f);

        var le = row.GetComponent<LayoutElement>();
        le.preferredHeight = 122f;
        le.minHeight = 122f;

        var bg = row.GetComponent<Image>();
        bg.color = new Color(0.11f, 0.08f, 0.21f, 0.94f);

        var rowBtn = row.GetComponent<Button>();
        rowBtn.targetGraphic = bg;
        rowBtn.transition = Selectable.Transition.ColorTint;

        // Border overlay (stretched child, never assigned directly to background mask)
        var borderGo = CreateStretchChild("RowBorder", row.transform, 0f);
        var borderImg = borderGo.AddComponent<Image>();
        ApplyBorderSprite(borderImg, borderSprite);
        borderImg.color = new Color(0.42f, 0.31f, 0.66f, 0.72f);
        borderImg.raycastTarget = false;

        // RankBadge
        var rankBadge = CreateAnchoredBox("RankBadge", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(122f, 82f));
        var rankBg = rankBadge.AddComponent<Image>();
        rankBg.color = new Color(0.18f, 0.14f, 0.30f, 0.95f);
        rankBg.raycastTarget = false;

        var rankTxt = CreateText("RankText", rankBadge.transform, font, "#1", 34f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(rankTxt.rectTransform, 4f);

        // AvatarBox
        var avBox = CreateAnchoredBox("AvatarBox", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(170f, 0f), new Vector2(96f, 96f));
        var avBoxImg = avBox.AddComponent<Image>();
        avBoxImg.color = new Color(0.16f, 0.12f, 0.28f, 1f);
        avBoxImg.raycastTarget = false;

        var avIconGo = CreateStretchChild("AvatarIcon", avBox.transform, 6f);
        var avIcon = avIconGo.AddComponent<Image>();
        avIcon.preserveAspect = true;
        avIcon.raycastTarget = false;

        var avBorderGo = CreateStretchChild("AvatarBorder", avBox.transform, 0f);
        var avBorder = avBorderGo.AddComponent<Image>();
        ApplyBorderSprite(avBorder, borderSprite);
        avBorder.color = new Color(0.65f, 0.55f, 0.92f, 0.95f);
        avBorder.raycastTarget = false;

        // InfoCol
        var infoCol = CreateAnchoredBox("InfoCol", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(286f, 0f), new Vector2(960f, 96f));
        var titleRow = CreateAnchoredBox("TitleRow", infoCol.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(0f, 44f));
        var hlg = titleRow.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 14f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        hlg.childAlignment = TextAnchor.MiddleLeft;

        var titleTmp = CreateText("TitleText", titleRow.transform, font, "Người chơi", 31f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white);
        titleTmp.enableWordWrapping = false;

        var badgeGo = new GameObject("ExtraBadge", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        badgeGo.transform.SetParent(titleRow.transform, false);
        var badgeBg = badgeGo.GetComponent<Image>();
        badgeBg.color = new Color(0.24f, 0.19f, 0.42f, 0.95f);
        badgeBg.raycastTarget = false;
        var badgeLe = badgeGo.GetComponent<LayoutElement>();
        badgeLe.preferredWidth = 158f;
        badgeLe.minWidth = 110f;
        badgeLe.preferredHeight = 36f;
        var badgeTxt = CreateText("Text", badgeGo.transform, font, "BẠN", 20f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.35f, 0.88f, 1f, 1f));
        badgeTxt.enableWordWrapping = false;
        StretchFull(badgeTxt.rectTransform, 6f);
        badgeGo.SetActive(false);

        var subTmp = CreateText("SubtitleText", infoCol.transform, font, "Thông tin chi tiết", 23f, FontStyles.Normal, TextAlignmentOptions.Left, new Color(0.76f, 0.72f, 0.92f, 1f));
        var subRt = subTmp.rectTransform;
        subRt.anchorMin = new Vector2(0f, 0f);
        subRt.anchorMax = new Vector2(1f, 0f);
        subRt.pivot = new Vector2(0.5f, 0f);
        subRt.anchoredPosition = new Vector2(0f, 6f);
        subRt.sizeDelta = new Vector2(0f, 38f);
        subTmp.enableWordWrapping = false;

        // ScoreCol
        var scoreCol = CreateAnchoredBox("ScoreCol", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-232f, 0f), new Vector2(440f, 92f));
        var scoreVal = CreateText("ScoreValueText", scoreCol.transform, font, "125,400", 34f, FontStyles.Bold, TextAlignmentOptions.Right, new Color(1f, 0.90f, 0.45f, 1f));
        var svRt = scoreVal.rectTransform;
        svRt.anchorMin = new Vector2(0f, 1f);
        svRt.anchorMax = new Vector2(1f, 1f);
        svRt.pivot = new Vector2(0.5f, 1f);
        svRt.anchoredPosition = new Vector2(0f, -8f);
        svRt.sizeDelta = new Vector2(0f, 44f);
        scoreVal.enableWordWrapping = false;

        var scoreLbl = CreateText("ScoreLabelText", scoreCol.transform, font, "Lực Chiến", 20f, FontStyles.Normal, TextAlignmentOptions.Right, new Color(0.74f, 0.70f, 0.88f, 1f));
        var slRt = scoreLbl.rectTransform;
        slRt.anchorMin = new Vector2(0f, 0f);
        slRt.anchorMax = new Vector2(1f, 0f);
        slRt.pivot = new Vector2(0.5f, 0f);
        slRt.anchoredPosition = new Vector2(0f, 8f);
        slRt.sizeDelta = new Vector2(0f, 32f);

        // InspectButton
        var inspectBtn = CreateButton("InspectButton", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-26f, 0f), new Vector2(180f, 64f), new Color(0.28f, 0.21f, 0.50f, 1f), borderSprite, new Color(0.62f, 0.50f, 0.95f, 0.9f));
        var inspectTmp = CreateText("Text", inspectBtn.transform, font, "Xem", 25f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(inspectTmp.rectTransform, 4f);

        var rowView = row.AddComponent<LeaderboardRowView>();
        rowView.AutoFindReferences();
        return row;
    }

    public static GameObject BuildPanelHierarchy(
        Transform canvasViewRoot,
        GameObject rowPrefabOrNull,
        TMP_FontAsset font = null,
        Sprite windowSprite = null,
        Sprite borderSprite = null,
        Sprite closeSprite = null)
    {
        if (canvasViewRoot == null) return null;

        Sprite closeIconSprite = null;
        ResolveVisualAssetsFromCanvas(canvasViewRoot, ref font, ref windowSprite, ref borderSprite, ref closeSprite, ref closeIconSprite);

        var panelRoot = new GameObject("PanelLeaderboard", typeof(RectTransform), typeof(Image));
        panelRoot.transform.SetParent(canvasViewRoot, false);
        var rootRt = panelRoot.GetComponent<RectTransform>();
        StretchFull(rootRt, 0f);
        panelRoot.GetComponent<Image>().color = new Color(0.02f, 0.01f, 0.05f, 0.86f);

        // WindowFrame (2480 x 1280 matching PanelShop)
        var frameGo = CreateAnchoredBox("WindowFrame", panelRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2480f, 1280f));
        var frameImg = frameGo.AddComponent<Image>();
        if (windowSprite != null)
        {
            frameImg.sprite = windowSprite;
            frameImg.type = Image.Type.Sliced;
            frameImg.color = Color.white;
        }
        else
        {
            frameImg.color = new Color(0.08f, 0.06f, 0.16f, 0.98f);
            var fb = CreateStretchChild("FrameBorder", frameGo.transform, 0f).AddComponent<Image>();
            ApplyBorderSprite(fb, borderSprite);
            fb.color = new Color(0.62f, 0.45f, 0.95f, 1f);
            fb.raycastTarget = false;
        }

        // Title at top header plate (matching PanelShop/WindowFrame)
        var titleTmp = CreateText("HeaderTitleText", frameGo.transform, font, "BẢNG XẾP HẠNG", 40f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.10f, 0.07f, 0.18f, 1f));
        if (windowSprite == null) titleTmp.color = new Color(1f, 0.90f, 0.48f, 1f);
        var titleRt = titleTmp.rectTransform;
        titleRt.anchorMin = new Vector2(0.5f, 1f);
        titleRt.anchorMax = new Vector2(0.5f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.anchoredPosition = new Vector2(0f, -66f);
        titleRt.sizeDelta = new Vector2(900f, 62f);

        // CloseButton (matching PanelShop/WindowFrame corner + white X icon)
        var closeBtn = CreateButton("CloseButton", frameGo.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-58f, -58f), new Vector2(92f, 92f), closeSprite != null ? Color.white : new Color(0.65f, 0.20f, 0.26f, 1f), null, Color.clear);
        var closeBtnImg = closeBtn.GetComponent<Image>();
        if (closeSprite != null)
        {
            closeBtnImg.sprite = closeSprite;
            closeBtnImg.preserveAspect = true;
            if (closeIconSprite != null)
            {
                var closeIcon = CreateStretchChild("Icon", closeBtn.transform, 24f).AddComponent<Image>();
                closeIcon.sprite = closeIconSprite;
                closeIcon.preserveAspect = true;
                closeIcon.color = Color.white;
                closeIcon.raycastTarget = false;
            }
            else
            {
                var closeTxt = CreateText("Text", closeBtn.transform, font, "X", 34f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
                StretchFull(closeTxt.rectTransform, 0f);
            }
        }
        else
        {
            var closeTxt = CreateText("Text", closeBtn.transform, font, "X", 34f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            StretchFull(closeTxt.rectTransform, 0f);
        }

        // HeaderBar (y = -134, size 1960 x 114 cleanly inside WindowFrame dark area)
        var headerBar = CreateAnchoredBox("HeaderBar", frameGo.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -134f), new Vector2(1960f, 114f));
        var headerBg = headerBar.AddComponent<Image>();
        headerBg.color = new Color(0.08f, 0.05f, 0.16f, 0.92f);

        // CategoryTabs (5 tabs)
        var tabsGo = CreateAnchoredBox("CategoryTabs", headerBar.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -10f), new Vector2(1240f, 62f));
        var tabsLayout = tabsGo.AddComponent<HorizontalLayoutGroup>();
        tabsLayout.spacing = 10f;
        tabsLayout.childControlWidth = false;
        tabsLayout.childControlHeight = false;
        tabsLayout.childAlignment = TextAnchor.MiddleLeft;

        CreateTabButton(tabsGo.transform, "TabLevel", "Cấp Độ", font, borderSprite);
        CreateTabButton(tabsGo.transform, "TabCombatPower", "Lực Chiến", font, borderSprite);
        CreateTabButton(tabsGo.transform, "TabStory", "Cốt Truyện", font, borderSprite);
        CreateTabButton(tabsGo.transform, "TabArena", "Đấu Trường", font, borderSprite);
        CreateTabButton(tabsGo.transform, "TabValkyria", "Valkyria", font, borderSprite);

        // SubtitleText along bottom of HeaderBar
        var subHeaderTmp = CreateText("SubtitleText", headerBar.transform, font, "Xếp hạng theo Tổng Lực Chiến đội hình xuất trận mạnh nhất", 21f, FontStyles.Normal, TextAlignmentOptions.Left, new Color(0.76f, 0.72f, 0.94f, 1f));
        var shRt = subHeaderTmp.rectTransform;
        shRt.anchorMin = new Vector2(0f, 0f);
        shRt.anchorMax = new Vector2(0f, 0f);
        shRt.pivot = new Vector2(0f, 0f);
        shRt.anchoredPosition = new Vector2(22f, 8f);
        shRt.sizeDelta = new Vector2(1260f, 30f);

        // StatusBadge
        var statusGo = CreateAnchoredBox("StatusBadge", headerBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-222f, 0f), new Vector2(320f, 44f));
        statusGo.AddComponent<Image>().color = new Color(0.16f, 0.12f, 0.30f, 0.95f);
        var statusTxt = CreateText("Text", statusGo.transform, font, "Đang đồng bộ...", 20f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.65f, 0.90f, 1f, 1f));
        StretchFull(statusTxt.rectTransform, 6f);
        statusGo.SetActive(false);

        // RefreshButton
        var refreshBtn = CreateButton("RefreshButton", headerBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(186f, 62f), new Color(0.24f, 0.32f, 0.60f, 1f), borderSprite, new Color(0.45f, 0.74f, 1f, 0.95f));
        var refreshTxt = CreateText("Text", refreshBtn.transform, font, "Làm mới", 25f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(refreshTxt.rectTransform, 4f);

        // Top3PodiumBar (y = -260, size 1960 x 206)
        var podiumBar = CreateAnchoredBox("Top3PodiumBar", frameGo.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -260f), new Vector2(1960f, 206f));
        CreatePodiumCard("PodiumSlot2", podiumBar.transform, new Vector2(-660f, -6f), new Vector2(640f, 188f), 2, font, borderSprite);
        CreatePodiumCard("PodiumSlot1", podiumBar.transform, new Vector2(0f, 0f), new Vector2(656f, 204f), 1, font, borderSprite);
        CreatePodiumCard("PodiumSlot3", podiumBar.transform, new Vector2(660f, -6f), new Vector2(640f, 188f), 3, font, borderSprite);

        // ListContainer (y = -478, size 1960 x 500)
        var listContainer = CreateAnchoredBox("ListContainer", frameGo.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -478f), new Vector2(1960f, 500f));
        listContainer.AddComponent<Image>().color = new Color(0.06f, 0.04f, 0.12f, 0.85f);

        var scrollGo = CreateStretchChild("LeaderboardScrollView", listContainer.transform, 10f);
        var scroll = scrollGo.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 32f;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        var viewportGo = CreateStretchChild("Viewport", scrollGo.transform, 4f);
        viewportGo.AddComponent<RectMask2D>();
        var vpImg = viewportGo.AddComponent<Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0.01f);

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(viewportGo.transform, false);
        var contentRt = contentGo.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = new Vector2(0f, 0f);

        var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 12f;
        vlg.padding = new RectOffset(10, 10, 8, 12);
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var csf = contentGo.GetComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewportGo.GetComponent<RectTransform>();
        scroll.content = contentRt;

        var emptyTmp = CreateText("EmptyText", listContainer.transform, font, "Chưa có dữ liệu xếp hạng cho danh mục này.", 28f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.75f, 0.72f, 0.90f, 1f));
        StretchFull(emptyTmp.rectTransform, 40f);
        emptyTmp.gameObject.SetActive(false);

        // MyRankFooter (aligned 1960f wide at y = 152 above WindowFrame bottom bezel, with crisp 3px cyan frame)
        var footer = CreateAnchoredBox("MyRankFooter", frameGo.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 152f), new Vector2(1960f, 118f));
        footer.AddComponent<Image>().color = new Color(0.35f, 0.88f, 1f, 0.92f);
        var footerInner = CreateStretchChild("InnerBg", footer.transform, 3f).AddComponent<Image>();
        footerInner.color = new Color(0.14f, 0.11f, 0.28f, 0.98f);
        footerInner.raycastTarget = false;

        var fTag = CreateText("TagText", footer.transform, font, "HẠNG CỦA BẠN", 20f, FontStyles.Bold, TextAlignmentOptions.Left, new Color(0.35f, 0.88f, 1f, 1f));
        fTag.enableWordWrapping = false;
        var ftRt = fTag.rectTransform;
        ftRt.anchorMin = new Vector2(0f, 0.5f); ftRt.anchorMax = new Vector2(0f, 0.5f); ftRt.pivot = new Vector2(0f, 0.5f);
        ftRt.anchoredPosition = new Vector2(28f, 0f); ftRt.sizeDelta = new Vector2(196f, 44f);

        var fRankBadge = CreateAnchoredBox("RankBadge", footer.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(236f, 0f), new Vector2(114f, 74f));
        fRankBadge.AddComponent<Image>().color = new Color(0.20f, 0.16f, 0.38f, 1f);
        var fRankTmp = CreateText("RankText", fRankBadge.transform, font, "#--", 32f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.90f, 0.45f, 1f));
        StretchFull(fRankTmp.rectTransform, 4f);

        var fAvBox = CreateAnchoredBox("AvatarBox", footer.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(368f, 0f), new Vector2(86f, 86f));
        fAvBox.AddComponent<Image>().color = new Color(0.16f, 0.12f, 0.28f, 1f);
        var fAvIcon = CreateStretchChild("AvatarIcon", fAvBox.transform, 6f).AddComponent<Image>();
        fAvIcon.preserveAspect = true;
        var fAvBorder = CreateStretchChild("AvatarBorder", fAvBox.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(fAvBorder, borderSprite);
        fAvBorder.color = new Color(0.35f, 0.88f, 1f, 0.95f);
        fAvBorder.raycastTarget = false;

        var fTitle = CreateText("TitleText", footer.transform, font, "Tên người chơi", 30f, FontStyles.Bold, TextAlignmentOptions.Left, Color.white);
        var ftiRt = fTitle.rectTransform;
        ftiRt.anchorMin = new Vector2(0f, 0.5f); ftiRt.anchorMax = new Vector2(0f, 0.5f); ftiRt.pivot = new Vector2(0f, 0.5f);
        ftiRt.anchoredPosition = new Vector2(474f, 20f); ftiRt.sizeDelta = new Vector2(760f, 40f);
        fTitle.enableWordWrapping = false;

        var fSub = CreateText("SubtitleText", footer.transform, font, "Đang tải...", 22f, FontStyles.Normal, TextAlignmentOptions.Left, new Color(0.78f, 0.76f, 0.94f, 1f));
        var fsRt = fSub.rectTransform;
        fsRt.anchorMin = new Vector2(0f, 0.5f); fsRt.anchorMax = new Vector2(0f, 0.5f); fsRt.pivot = new Vector2(0f, 0.5f);
        fsRt.anchoredPosition = new Vector2(474f, -20f); fsRt.sizeDelta = new Vector2(760f, 34f);
        fSub.enableWordWrapping = false;

        var fScore = CreateText("ScoreValueText", footer.transform, font, "--", 34f, FontStyles.Bold, TextAlignmentOptions.Right, new Color(1f, 0.90f, 0.45f, 1f));
        var fscRt = fScore.rectTransform;
        fscRt.anchorMin = new Vector2(1f, 0.5f); fscRt.anchorMax = new Vector2(1f, 0.5f); fscRt.pivot = new Vector2(1f, 0.5f);
        fscRt.anchoredPosition = new Vector2(-232f, 0f); fscRt.sizeDelta = new Vector2(420f, 52f);
        fScore.enableWordWrapping = false;

        var fInspectBtn = CreateButton("InspectButton", footer.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(186f, 64f), new Color(0.24f, 0.44f, 0.72f, 1f), borderSprite, new Color(0.45f, 0.85f, 1f, 0.95f));
        var fInspectTxt = CreateText("Text", fInspectBtn.transform, font, "Hồ Sơ", 26f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(fInspectTxt.rectTransform, 4f);

        // Attach View + Controller
        var view = panelRoot.AddComponent<LeaderboardPanelView>();
        view.SetRowItemPrefab(rowPrefabOrNull);
        view.SetFallbackAssets(font, borderSprite);
        view.AutoFindReferences();

        var ctrl = panelRoot.AddComponent<LeaderboardPanelController>();
        ctrl.SetView(view);

        return panelRoot;
    }

    private static void CreateTabButton(Transform parent, string name, string label, TMP_FontAsset font, Sprite borderSprite)
    {
        var tabGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        tabGo.transform.SetParent(parent, false);
        tabGo.GetComponent<RectTransform>().sizeDelta = new Vector2(236f, 60f);

        var le = tabGo.GetComponent<LayoutElement>();
        le.preferredWidth = 236f;
        le.preferredHeight = 60f;

        var bg = tabGo.GetComponent<Image>();
        bg.color = new Color(0.16f, 0.08f, 0.34f, 0.90f);

        var border = CreateStretchChild("BorderOutline", tabGo.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(border, borderSprite);
        border.color = new Color(0.48f, 0.35f, 0.78f, 0.85f);
        border.raycastTarget = false;

        var txt = CreateText("Text", tabGo.transform, font, label, 25f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.78f, 0.74f, 0.94f, 1f));
        StretchFull(txt.rectTransform, 6f);
    }

    private static void CreatePodiumCard(
        string name,
        Transform parent,
        Vector2 anchoredPos,
        Vector2 size,
        int rank,
        TMP_FontAsset font,
        Sprite borderSprite)
    {
        var slot = CreateAnchoredBox(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPos, size);
        var bg = slot.AddComponent<Image>();
        bg.color = rank == 1
            ? new Color(0.19f, 0.14f, 0.32f, 0.98f)
            : new Color(0.12f, 0.09f, 0.23f, 0.96f);

        var btn = slot.AddComponent<Button>();
        btn.targetGraphic = bg;

        Color accent = LeaderboardRowView.ResolveRankAccent(rank);

        var border = CreateStretchChild("BorderOutline", slot.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(border, borderSprite);
        border.color = accent;
        border.raycastTarget = false;

        // RankBadge (top-left)
        var rBadge = CreateAnchoredBox("RankBadge", slot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(128f, 40f));
        rBadge.AddComponent<Image>().color = new Color(accent.r * 0.30f, accent.g * 0.26f, accent.b * 0.22f, 0.96f);
        var rTxt = CreateText("RankText", rBadge.transform, font, $"TOP {rank}", 22f, FontStyles.Bold, TextAlignmentOptions.Center, accent);
        StretchFull(rTxt.rectTransform, 2f);

        // AvatarBox (left)
        var avBox = CreateAnchoredBox("AvatarBox", slot.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, -18f), new Vector2(118f, 118f));
        avBox.AddComponent<Image>().color = new Color(0.17f, 0.13f, 0.30f, 1f);
        var avIcon = CreateStretchChild("AvatarIcon", avBox.transform, 7f).AddComponent<Image>();
        avIcon.preserveAspect = true;
        avIcon.raycastTarget = false;
        var avBorder = CreateStretchChild("AvatarBorder", avBox.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(avBorder, borderSprite);
        avBorder.color = accent;
        avBorder.raycastTarget = false;

        // TitleText
        var titleTmp = CreateText("TitleText", slot.transform, font, "---", 30f, FontStyles.Bold, TextAlignmentOptions.Left, rank == 1 ? accent : Color.white);
        var tRt = titleTmp.rectTransform;
        tRt.anchorMin = new Vector2(0f, 1f); tRt.anchorMax = new Vector2(1f, 1f); tRt.pivot = new Vector2(0.5f, 1f);
        tRt.offsetMin = new Vector2(160f, -66f); tRt.offsetMax = new Vector2(-20f, -20f);
        titleTmp.enableWordWrapping = false;

        // SubtitleText
        var subTmp = CreateText("SubtitleText", slot.transform, font, "Chưa có dữ liệu", 21f, FontStyles.Normal, TextAlignmentOptions.Left, new Color(0.80f, 0.77f, 0.94f, 1f));
        var sRt = subTmp.rectTransform;
        sRt.anchorMin = new Vector2(0f, 1f); sRt.anchorMax = new Vector2(1f, 1f); sRt.pivot = new Vector2(0.5f, 1f);
        sRt.offsetMin = new Vector2(160f, -112f); sRt.offsetMax = new Vector2(-20f, -70f);
        subTmp.enableWordWrapping = false;

        // ScoreText
        var scTmp = CreateText("ScoreText", slot.transform, font, "--", 32f, FontStyles.Bold, TextAlignmentOptions.Left, accent);
        var scRt = scTmp.rectTransform;
        scRt.anchorMin = new Vector2(0f, 0f); scRt.anchorMax = new Vector2(1f, 0f); scRt.pivot = new Vector2(0.5f, 0f);
        scRt.offsetMin = new Vector2(160f, 20f); scRt.offsetMax = new Vector2(-20f, 70f);
        scTmp.enableWordWrapping = false;
    }

    private static void ResolveVisualAssetsFromCanvas(
        Transform viewRoot,
        ref TMP_FontAsset font,
        ref Sprite windowSprite,
        ref Sprite borderSprite,
        ref Sprite closeSprite,
        ref Sprite closeIconSprite)
    {
        if (viewRoot == null) return;

        Transform panelShop = viewRoot.Find("PanelShop");
        if (panelShop != null)
        {
            if (font == null)
            {
                var sampleTmp = panelShop.GetComponentInChildren<TMP_Text>(true);
                if (sampleTmp != null) font = sampleTmp.font;
            }

            Transform shopFrame = panelShop.Find("WindowFrame");
            if (shopFrame != null)
            {
                if (windowSprite == null)
                {
                    var img = shopFrame.GetComponent<Image>();
                    if (img != null) windowSprite = img.sprite;
                }
                Transform shopClose = shopFrame.Find("CloseButton");
                if (shopClose != null)
                {
                    if (closeSprite == null)
                    {
                        var cImg = shopClose.GetComponent<Image>();
                        if (cImg != null) closeSprite = cImg.sprite;
                    }
                    if (closeIconSprite == null)
                    {
                        var ciImg = shopClose.Find("Icon")?.GetComponent<Image>();
                        if (ciImg != null) closeIconSprite = ciImg.sprite;
                    }
                }
            }

            if (borderSprite == null)
            {
                Transform confirmBorder = panelShop.Find("PanelConfirmPurchase/ConfirmCard/BorderOutline");
                if (confirmBorder != null)
                {
                    var bImg = confirmBorder.GetComponent<Image>();
                    if (bImg != null) borderSprite = bImg.sprite;
                }
            }
        }

        if (font == null)
        {
            var anyTmp = viewRoot.GetComponentInChildren<TMP_Text>(true);
            if (anyTmp != null) font = anyTmp.font;
        }
    }

    private static void ApplyBorderSprite(Image img, Sprite borderSprite)
    {
        if (img == null || borderSprite == null) return;
        img.sprite = borderSprite;
        img.type = Image.Type.Sliced;
    }

    private static GameObject CreateAnchoredBox(
        string name,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPos,
        Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        return go;
    }

    private static GameObject CreateStretchChild(string name, Transform parent, float padding)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        StretchFull(go.GetComponent<RectTransform>(), padding);
        return go;
    }

    private static void StretchFull(RectTransform rt, float padding)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padding, padding);
        rt.offsetMax = new Vector2(-padding, -padding);
    }

    private static GameObject CreateButton(
        string name,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPos,
        Vector2 sizeDelta,
        Color bgColor,
        Sprite borderSprite,
        Color borderColor)
    {
        var go = CreateAnchoredBox(name, parent, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
        var img = go.AddComponent<Image>();
        img.color = bgColor;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;

        if (borderSprite != null && borderColor.a > 0f)
        {
            var border = CreateStretchChild("BorderOutline", go.transform, 0f).AddComponent<Image>();
            ApplyBorderSprite(border, borderSprite);
            border.color = borderColor;
            border.raycastTarget = false;
        }

        return go;
    }

    private static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        TMP_FontAsset font,
        string text,
        float fontSize,
        FontStyles style,
        TextAlignmentOptions alignment,
        Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
    }
}
