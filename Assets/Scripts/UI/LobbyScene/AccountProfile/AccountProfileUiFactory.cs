using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [Factory] Dựng hoàn chỉnh cấu trúc UI của <c>PanelAccountProfile</c> (Hồ sơ chỉ huy,
/// Liên kết tài khoản Khách &amp; Xác nhận Đăng xuất) đồng bộ phong cách sci-fi tím/vàng với <c>PanelShop</c> &amp; <c>PanelLeaderboard</c>.
/// </summary>
public static class AccountProfileUiFactory
{
    public static GameObject BuildPanelHierarchy(
        Transform canvasViewRoot,
        TMP_FontAsset font = null,
        Sprite windowSprite = null,
        Sprite borderSprite = null,
        Sprite closeSprite = null)
    {
        if (canvasViewRoot == null) return null;

        Sprite closeIconSprite = null;
        ResolveVisualAssetsFromCanvas(canvasViewRoot, ref font, ref windowSprite, ref borderSprite, ref closeSprite, ref closeIconSprite);

        var panelRoot = new GameObject("PanelAccountProfile", typeof(RectTransform), typeof(Image));
        panelRoot.transform.SetParent(canvasViewRoot, false);
        StretchFull(panelRoot.GetComponent<RectTransform>(), 0f);
        var rootBg = panelRoot.GetComponent<Image>();
        rootBg.color = new Color(0.02f, 0.01f, 0.05f, 0.86f);
        rootBg.raycastTarget = true;

        // WindowFrame (2480 x 1280 matching PanelShop & PanelLeaderboard)
        var frameGo = CreateAnchoredBox("WindowFrame", panelRoot.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(2480f, 1280f));
        var frameImg = frameGo.AddComponent<Image>();
        if (windowSprite != null)
        {
            frameImg.sprite = windowSprite;
            frameImg.type = Image.Type.Sliced;
            frameImg.color = Color.white;
        }
        else
        {
            frameImg.color = new Color(0.09f, 0.07f, 0.17f, 0.98f);
        }

        var frameBorder = CreateStretchChild("FrameBorder", frameGo.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(frameBorder, borderSprite);
        frameBorder.color = new Color(0.58f, 0.45f, 0.92f, 0.72f);
        frameBorder.raycastTarget = false;

        BuildHeader(frameGo.transform, font, borderSprite, closeSprite, closeIconSprite);
        BuildBody(frameGo.transform, font, borderSprite);
        BuildLinkAccountModal(panelRoot.transform, font, borderSprite);
        BuildConfirmLogoutModal(panelRoot.transform, font, borderSprite);

        var view = panelRoot.AddComponent<AccountProfileView>();
        view.AutoFindReferences();
        return panelRoot;
    }

    private static void BuildHeader(
        Transform frameTransform,
        TMP_FontAsset font,
        Sprite borderSprite,
        Sprite closeSprite,
        Sprite closeIconSprite)
    {
        var headerGo = CreateAnchoredBox("Header", frameTransform,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -18f), new Vector2(-72f, 114f));
        var headerBg = headerGo.AddComponent<Image>();
        headerBg.color = new Color(0.13f, 0.10f, 0.24f, 0.92f);
        headerBg.raycastTarget = false;

        var headerBorder = CreateStretchChild("Border", headerGo.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(headerBorder, borderSprite);
        headerBorder.color = new Color(0.75f, 0.58f, 0.98f, 0.55f);
        headerBorder.raycastTarget = false;

        var titleTmp = CreateText("TitleText", headerGo.transform, font, "HỒ SƠ CHỈ HUY", 44f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, new Color(1f, 0.88f, 0.38f, 1f));
        var titleRt = titleTmp.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 0.5f);
        titleRt.anchorMax = new Vector2(0f, 0.5f);
        titleRt.pivot = new Vector2(0f, 0.5f);
        titleRt.anchoredPosition = new Vector2(36f, 12f);
        titleRt.sizeDelta = new Vector2(820f, 58f);

        var subTmp = CreateText("SubtitleText", headerGo.transform, font, "Thông tin tài khoản, bảo mật & phiên đăng nhập", 23f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, new Color(0.78f, 0.75f, 0.92f, 1f));
        var subRt = subTmp.rectTransform;
        subRt.anchorMin = new Vector2(0f, 0.5f);
        subRt.anchorMax = new Vector2(0f, 0.5f);
        subRt.pivot = new Vector2(0f, 0.5f);
        subRt.anchoredPosition = new Vector2(36f, -26f);
        subRt.sizeDelta = new Vector2(960f, 36f);

        var closeBtnGo = CreateAnchoredBox("CloseButton", headerGo.transform,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-24f, 0f), new Vector2(80f, 80f));
        var closeImg = closeBtnGo.AddComponent<Image>();
        if (closeSprite != null)
        {
            closeImg.sprite = closeSprite;
            closeImg.type = Image.Type.Sliced;
            closeImg.color = Color.white;
        }
        else
        {
            closeImg.color = new Color(0.55f, 0.18f, 0.26f, 1f);
        }
        var closeBtn = closeBtnGo.AddComponent<Button>();
        closeBtn.targetGraphic = closeImg;

        if (closeIconSprite != null)
        {
            var iconGo = CreateStretchChild("Icon", closeBtnGo.transform, 16f);
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = closeIconSprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
        }
        else
        {
            var xTmp = CreateText("IconText", closeBtnGo.transform, font, "✕", 38f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            StretchFull(xTmp.rectTransform, 4f);
        }
    }

    private static void BuildBody(Transform frameTransform, TMP_FontAsset font, Sprite borderSprite)
    {
        var bodyGo = CreateAnchoredBox("Body", frameTransform,
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -56f), new Vector2(-72f, -182f));

        BuildLeftIdentityCard(bodyGo.transform, font, borderSprite);
        BuildRightDetailsColumn(bodyGo.transform, font, borderSprite);
    }

    private static void BuildLeftIdentityCard(Transform bodyTransform, TMP_FontAsset font, Sprite borderSprite)
    {
        var leftCard = CreateAnchoredBox("LeftIdentityCard", bodyTransform,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(930f, 0f));
        var cardBg = leftCard.AddComponent<Image>();
        cardBg.color = new Color(0.11f, 0.08f, 0.21f, 0.94f);
        cardBg.raycastTarget = false;

        var cardBorder = CreateStretchChild("Border", leftCard.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(cardBorder, borderSprite);
        cardBorder.color = new Color(0.52f, 0.39f, 0.85f, 0.72f);
        cardBorder.raycastTarget = false;

        // Avatar Frame
        var avatarFrame = CreateAnchoredBox("AvatarFrame", leftCard.transform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -42f), new Vector2(236f, 236f));
        var avBg = avatarFrame.AddComponent<Image>();
        avBg.color = new Color(0.16f, 0.12f, 0.30f, 1f);
        avBg.raycastTarget = false;

        var avMaskGo = CreateStretchChild("AvatarMask", avatarFrame.transform, 10f);
        var avMaskImg = avMaskGo.AddComponent<Image>();
        avMaskImg.color = Color.white;
        var avMask = avMaskGo.AddComponent<Mask>();
        avMask.showMaskGraphic = false;

        var avIconGo = CreateStretchChild("AvatarImage", avMaskGo.transform, 0f);
        var avIcon = avIconGo.AddComponent<Image>();
        avIcon.preserveAspect = true;
        avIcon.raycastTarget = false;

        var avBorder = CreateStretchChild("AvatarBorder", avatarFrame.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(avBorder, borderSprite);
        avBorder.color = new Color(1f, 0.84f, 0.36f, 0.95f);
        avBorder.raycastTarget = false;

        // Level Badge on bottom of avatar
        var lvBadge = CreateAnchoredBox("LevelBadge", avatarFrame.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -4f), new Vector2(156f, 44f));
        var lvBg = lvBadge.AddComponent<Image>();
        lvBg.color = new Color(0.17f, 0.11f, 0.33f, 0.98f);
        lvBg.raycastTarget = false;
        var lvBorder = CreateStretchChild("Border", lvBadge.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(lvBorder, borderSprite);
        lvBorder.color = new Color(1f, 0.84f, 0.36f, 0.92f);
        lvBorder.raycastTarget = false;
        var lvTmp = CreateText("LevelText", lvBadge.transform, font, "Lv.1", 26f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.90f, 0.48f, 1f));
        StretchFull(lvTmp.rectTransform, 4f);

        // Player Name + Rename Button Row
        var nameRow = CreateAnchoredBox("PlayerNameRow", leftCard.transform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -314f), new Vector2(850f, 68f));
        var nameTmp = CreateText("PlayerNameText", nameRow.transform, font, "Chỉ Huy", 40f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Color.white);
        var nameRt = nameTmp.rectTransform;
        nameRt.anchorMin = new Vector2(0f, 0f);
        nameRt.anchorMax = new Vector2(1f, 1f);
        nameRt.offsetMin = new Vector2(8f, 0f);
        nameRt.offsetMax = new Vector2(-190f, 0f);
        nameTmp.enableWordWrapping = false;
        nameTmp.overflowMode = TextOverflowModes.Ellipsis;

        var renameBtnGo = CreateButton("RenameButton", nameRow.transform,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            Vector2.zero, new Vector2(174f, 56f),
            new Color(0.24f, 0.20f, 0.48f, 1f), borderSprite, new Color(0.68f, 0.56f, 0.98f, 0.9f));
        var renameTmp = CreateText("Text", renameBtnGo.transform, font, "Đổi tên", 24f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(renameTmp.rectTransform, 4f);

        // EXP Section
        var expSection = CreateAnchoredBox("ExpSection", leftCard.transform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -396f), new Vector2(850f, 60f));
        var expTmp = CreateText("ExpText", expSection.transform, font, "EXP: 0 / 1,000", 22f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, new Color(0.80f, 0.78f, 0.94f, 1f));
        var expTxtRt = expTmp.rectTransform;
        expTxtRt.anchorMin = new Vector2(0f, 1f);
        expTxtRt.anchorMax = new Vector2(1f, 1f);
        expTxtRt.pivot = new Vector2(0.5f, 1f);
        expTxtRt.anchoredPosition = Vector2.zero;
        expTxtRt.sizeDelta = new Vector2(0f, 30f);

        var expBarBg = CreateAnchoredBox("ExpBarBg", expSection.transform,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, new Vector2(0f, 20f));
        var expBarBgImg = expBarBg.AddComponent<Image>();
        expBarBgImg.color = new Color(0.05f, 0.04f, 0.11f, 1f);
        expBarBgImg.raycastTarget = false;

        var expFillGo = CreateStretchChild("ExpBarFill", expBarBg.transform, 2f);
        var expFillImg = expFillGo.AddComponent<Image>();
        expFillImg.color = new Color(0.32f, 0.78f, 1f, 1f);
        expFillImg.type = Image.Type.Filled;
        expFillImg.fillMethod = Image.FillMethod.Horizontal;
        expFillImg.fillAmount = 0f;
        expFillImg.raycastTarget = false;

        // Meta Info Card (UID + Server)
        var metaCard = CreateAnchoredBox("MetaInfoCard", leftCard.transform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -478f), new Vector2(850f, 168f));
        var metaBg = metaCard.AddComponent<Image>();
        metaBg.color = new Color(0.07f, 0.05f, 0.15f, 0.92f);
        metaBg.raycastTarget = false;
        var metaBorder = CreateStretchChild("Border", metaCard.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(metaBorder, borderSprite);
        metaBorder.color = new Color(0.38f, 0.30f, 0.65f, 0.65f);
        metaBorder.raycastTarget = false;

        var uidLabel = CreateText("UidLabel", metaCard.transform, font, "UID:", 24f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, new Color(0.70f, 0.67f, 0.86f, 1f));
        uidLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
        uidLabel.rectTransform.anchorMax = new Vector2(0f, 1f);
        uidLabel.rectTransform.pivot = new Vector2(0f, 1f);
        uidLabel.rectTransform.anchoredPosition = new Vector2(24f, -22f);
        uidLabel.rectTransform.sizeDelta = new Vector2(90f, 44f);

        var uidVal = CreateText("UidText", metaCard.transform, font, "---", 24f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, Color.white);
        uidVal.rectTransform.anchorMin = new Vector2(0f, 1f);
        uidVal.rectTransform.anchorMax = new Vector2(1f, 1f);
        uidVal.rectTransform.pivot = new Vector2(0.5f, 1f);
        uidVal.rectTransform.offsetMin = new Vector2(118f, -66f);
        uidVal.rectTransform.offsetMax = new Vector2(-190f, -22f);
        uidVal.enableWordWrapping = false;
        uidVal.overflowMode = TextOverflowModes.Ellipsis;

        var copyUidBtn = CreateButton("CopyUidButton", metaCard.transform,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-20f, -18f), new Vector2(154f, 48f),
            new Color(0.22f, 0.18f, 0.42f, 1f), borderSprite, new Color(0.60f, 0.48f, 0.90f, 0.85f));
        var copyTxt = CreateText("Text", copyUidBtn.transform, font, "Sao chép", 21f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(copyTxt.rectTransform, 4f);

        var serverLabel = CreateText("ServerLabel", metaCard.transform, font, "Máy chủ:", 24f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, new Color(0.70f, 0.67f, 0.86f, 1f));
        serverLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
        serverLabel.rectTransform.anchorMax = new Vector2(0f, 0f);
        serverLabel.rectTransform.pivot = new Vector2(0f, 0f);
        serverLabel.rectTransform.anchoredPosition = new Vector2(24f, 24f);
        serverLabel.rectTransform.sizeDelta = new Vector2(150f, 44f);

        var serverVal = CreateText("ServerText", metaCard.transform, font, "Server 01", 25f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, new Color(0.42f, 0.88f, 1f, 1f));
        serverVal.rectTransform.anchorMin = new Vector2(0f, 0f);
        serverVal.rectTransform.anchorMax = new Vector2(1f, 0f);
        serverVal.rectTransform.pivot = new Vector2(0.5f, 0f);
        serverVal.rectTransform.offsetMin = new Vector2(180f, 24f);
        serverVal.rectTransform.offsetMax = new Vector2(-24f, 68f);

        // Account Security / Provider Card
        var accCard = CreateAnchoredBox("AccountSection", leftCard.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 34f), new Vector2(850f, 348f));
        var accBg = accCard.AddComponent<Image>();
        accBg.color = new Color(0.08f, 0.06f, 0.17f, 0.95f);
        accBg.raycastTarget = false;
        var accBorder = CreateStretchChild("Border", accCard.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(accBorder, borderSprite);
        accBorder.color = new Color(0.45f, 0.35f, 0.74f, 0.7f);
        accBorder.raycastTarget = false;

        var accHeader = CreateText("AccountSectionTitle", accCard.transform, font, "TRẠNG THÁI TÀI KHOẢN", 23f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, new Color(0.84f, 0.80f, 0.96f, 1f));
        accHeader.rectTransform.anchorMin = new Vector2(0f, 1f);
        accHeader.rectTransform.anchorMax = new Vector2(1f, 1f);
        accHeader.rectTransform.pivot = new Vector2(0.5f, 1f);
        accHeader.rectTransform.anchoredPosition = new Vector2(0f, -18f);
        accHeader.rectTransform.offsetMin = new Vector2(24f, -54f);
        accHeader.rectTransform.offsetMax = new Vector2(-24f, -18f);

        var badgeGo = CreateAnchoredBox("AccountStatusBadge", accCard.transform,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -66f), new Vector2(-48f, 54f));
        var badgeImg = badgeGo.AddComponent<Image>();
        badgeImg.color = new Color(0.45f, 0.25f, 0.12f, 0.95f);
        badgeImg.raycastTarget = false;
        var badgeTxt = CreateText("AccountStatusText", badgeGo.transform, font, "Tài khoản Khách (Chưa liên kết)", 25f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.82f, 0.38f, 1f));
        StretchFull(badgeTxt.rectTransform, 10f);

        var emailTmp = CreateText("AccountEmailText", accCard.transform, font, "Chưa liên kết Email / Google", 24f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, new Color(0.88f, 0.88f, 0.98f, 1f));
        emailTmp.rectTransform.anchorMin = new Vector2(0f, 1f);
        emailTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
        emailTmp.rectTransform.pivot = new Vector2(0.5f, 1f);
        emailTmp.rectTransform.offsetMin = new Vector2(24f, -178f);
        emailTmp.rectTransform.offsetMax = new Vector2(-24f, -132f);
        emailTmp.enableWordWrapping = false;
        emailTmp.overflowMode = TextOverflowModes.Ellipsis;

        var warnTmp = CreateText("GuestWarningText", accCard.transform, font,
            "Cảnh báo: Tài khoản Khách chỉ lưu trên thiết bị hiện tại. Hãy liên kết Email hoặc Google để bảo vệ dữ liệu vĩnh viễn!",
            22f, FontStyles.Normal, TextAlignmentOptions.TopLeft, new Color(1f, 0.66f, 0.36f, 1f));
        warnTmp.rectTransform.anchorMin = new Vector2(0f, 0f);
        warnTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
        warnTmp.rectTransform.offsetMin = new Vector2(24f, 20f);
        warnTmp.rectTransform.offsetMax = new Vector2(-24f, -190f);
        warnTmp.enableWordWrapping = true;
    }

    private static void BuildRightDetailsColumn(Transform bodyTransform, TMP_FontAsset font, Sprite borderSprite)
    {
        var rightCol = CreateAnchoredBox("RightDetailsColumn", bodyTransform,
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        var rightRt = rightCol.GetComponent<RectTransform>();
        rightRt.offsetMin = new Vector2(960f, 0f);
        rightRt.offsetMax = Vector2.zero;

        var rightBg = rightCol.AddComponent<Image>();
        rightBg.color = new Color(0.10f, 0.08f, 0.20f, 0.90f);
        rightBg.raycastTarget = false;
        var rightBorder = CreateStretchChild("Border", rightCol.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(rightBorder, borderSprite);
        rightBorder.color = new Color(0.52f, 0.39f, 0.85f, 0.72f);
        rightBorder.raycastTarget = false;

        var statsTitle = CreateText("StatsSectionTitle", rightCol.transform, font, "TỔNG QUAN SỨC MẠNH & TÀI NGUYÊN", 30f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, new Color(1f, 0.88f, 0.42f, 1f));
        statsTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
        statsTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
        statsTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
        statsTitle.rectTransform.offsetMin = new Vector2(36f, -84f);
        statsTitle.rectTransform.offsetMax = new Vector2(-36f, -26f);

        // 2x2 Grid Stats
        var statsGridGo = CreateAnchoredBox("StatsGrid", rightCol.transform,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -104f), new Vector2(-72f, 356f));
        var grid = statsGridGo.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(672f, 164f);
        grid.spacing = new Vector2(28f, 24f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        grid.childAlignment = TextAnchor.UpperCenter;

        BuildStatCard(statsGridGo.transform, "CombatPowerCard", "Lực chiến đội hình", "0", "CombatPowerValueText", font, borderSprite, new Color(1f, 0.84f, 0.32f, 1f));
        BuildStatCard(statsGridGo.transform, "CampaignCard", "Tiến độ chiến dịch", "Ải 1-1", "CampaignProgressValueText", font, borderSprite, new Color(0.42f, 0.88f, 1f, 1f));
        BuildStatCard(statsGridGo.transform, "HeroCountCard", "Tướng sở hữu", "0", "HeroCountValueText", font, borderSprite, new Color(0.76f, 0.58f, 1f, 1f));
        BuildStatCard(statsGridGo.transform, "EquipCountCard", "Trang bị sở hữu", "0", "EquipCountValueText", font, borderSprite, new Color(0.45f, 0.95f, 0.65f, 1f));

        // Wallet / Resource Bar
        var walletBar = CreateAnchoredBox("WalletBar", rightCol.transform,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -488f), new Vector2(-72f, 128f));
        var walletBg = walletBar.AddComponent<Image>();
        walletBg.color = new Color(0.07f, 0.05f, 0.15f, 0.94f);
        walletBg.raycastTarget = false;
        var walletBorder = CreateStretchChild("Border", walletBar.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(walletBorder, borderSprite);
        walletBorder.color = new Color(0.45f, 0.34f, 0.72f, 0.7f);
        walletBorder.raycastTarget = false;

        var walletHlg = walletBar.AddComponent<HorizontalLayoutGroup>();
        walletHlg.padding = new RectOffset(28, 28, 16, 16);
        walletHlg.spacing = 24f;
        walletHlg.childControlWidth = true;
        walletHlg.childControlHeight = true;
        walletHlg.childForceExpandWidth = true;
        walletHlg.childForceExpandHeight = true;

        BuildWalletCell(walletBar.transform, "GoldCell", "VÀNG", "0", "GoldValueText", font, new Color(1f, 0.84f, 0.32f, 1f));
        BuildWalletCell(walletBar.transform, "GemsCell", "KIM CƯƠNG", "0", "GemsValueText", font, new Color(0.45f, 0.88f, 1f, 1f));
        BuildWalletCell(walletBar.transform, "EnergyCell", "THỂ LỰC", "120/120", "EnergyValueText", font, new Color(0.46f, 0.96f, 0.62f, 1f));

        // Status / Feedback Banner
        var statusBanner = CreateAnchoredBox("StatusBanner", rightCol.transform,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 266f), new Vector2(-72f, 52f));
        var statusTmp = CreateText("StatusMessageText", statusBanner.transform, font, "", 24f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.48f, 0.96f, 0.66f, 1f));
        StretchFull(statusTmp.rectTransform, 4f);

        // Inspect Lineup & Roster Button
        var inspectBtnGo = CreateButton("InspectLineupButton", rightCol.transform,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 150f), new Vector2(-72f, 94f),
            new Color(0.22f, 0.18f, 0.44f, 1f), borderSprite, new Color(0.68f, 0.56f, 0.98f, 0.92f));
        var inspectTmp = CreateText("Text", inspectBtnGo.transform, font, "XEM ĐỘI HÌNH, KHO TƯỚNG & TRANG BỊ CHI TIẾT", 28f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(inspectTmp.rectTransform, 12f);

        // Bottom Account Actions Row (Link Account + Logout)
        var actionsRow = CreateAnchoredBox("BottomAccountActionsRow", rightCol.transform,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 34f), new Vector2(-72f, 96f));
        var actHlg = actionsRow.AddComponent<HorizontalLayoutGroup>();
        actHlg.spacing = 28f;
        actHlg.childControlWidth = true;
        actHlg.childControlHeight = true;
        actHlg.childForceExpandWidth = true;
        actHlg.childForceExpandHeight = true;

        var linkBtnGo = CreateButton("LinkAccountButton", actionsRow.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(600f, 96f),
            new Color(0.14f, 0.46f, 0.34f, 1f), borderSprite, new Color(0.45f, 0.94f, 0.72f, 0.95f));
        var linkTmp = CreateText("Text", linkBtnGo.transform, font, "LIÊN KẾT TÀI KHOẢN", 30f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.94f, 1f, 0.96f, 1f));
        StretchFull(linkTmp.rectTransform, 8f);

        var logoutBtnGo = CreateButton("LogoutButton", actionsRow.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(600f, 96f),
            new Color(0.54f, 0.14f, 0.22f, 1f), borderSprite, new Color(1f, 0.48f, 0.54f, 0.95f));
        var logoutTmp = CreateText("Text", logoutBtnGo.transform, font, "ĐĂNG XUẤT", 30f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(logoutTmp.rectTransform, 8f);
    }

    private static void BuildStatCard(
        Transform parent,
        string cardName,
        string labelText,
        string defaultValue,
        string valueObjName,
        TMP_FontAsset font,
        Sprite borderSprite,
        Color valueColor)
    {
        var card = new GameObject(cardName, typeof(RectTransform), typeof(Image));
        card.transform.SetParent(parent, false);
        var bg = card.GetComponent<Image>();
        bg.color = new Color(0.14f, 0.11f, 0.27f, 0.96f);
        bg.raycastTarget = false;

        var border = CreateStretchChild("Border", card.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(border, borderSprite);
        border.color = new Color(0.52f, 0.40f, 0.82f, 0.68f);
        border.raycastTarget = false;

        var lbl = CreateText("LabelText", card.transform, font, labelText, 24f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, new Color(0.78f, 0.75f, 0.92f, 1f));
        lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
        lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
        lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
        lbl.rectTransform.offsetMin = new Vector2(28f, -66f);
        lbl.rectTransform.offsetMax = new Vector2(-24f, -20f);

        var val = CreateText(valueObjName, card.transform, font, defaultValue, 38f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, valueColor);
        val.rectTransform.anchorMin = new Vector2(0f, 0f);
        val.rectTransform.anchorMax = new Vector2(1f, 0f);
        val.rectTransform.pivot = new Vector2(0.5f, 0f);
        val.rectTransform.offsetMin = new Vector2(28f, 22f);
        val.rectTransform.offsetMax = new Vector2(-24f, 84f);
        val.enableWordWrapping = false;
        val.overflowMode = TextOverflowModes.Ellipsis;
    }

    private static void BuildWalletCell(
        Transform parent,
        string cellName,
        string labelText,
        string defaultValue,
        string valueObjName,
        TMP_FontAsset font,
        Color accentColor)
    {
        var cell = new GameObject(cellName, typeof(RectTransform), typeof(Image));
        cell.transform.SetParent(parent, false);
        var bg = cell.GetComponent<Image>();
        bg.color = new Color(0.12f, 0.09f, 0.23f, 0.92f);
        bg.raycastTarget = false;

        var lbl = CreateText("LabelText", cell.transform, font, labelText, 20f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.75f, 0.72f, 0.90f, 1f));
        lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
        lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
        lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
        lbl.rectTransform.offsetMin = new Vector2(10f, -42f);
        lbl.rectTransform.offsetMax = new Vector2(-10f, -10f);

        var val = CreateText(valueObjName, cell.transform, font, defaultValue, 30f, FontStyles.Bold, TextAlignmentOptions.Center, accentColor);
        val.rectTransform.anchorMin = new Vector2(0f, 0f);
        val.rectTransform.anchorMax = new Vector2(1f, 0f);
        val.rectTransform.pivot = new Vector2(0.5f, 0f);
        val.rectTransform.offsetMin = new Vector2(10f, 10f);
        val.rectTransform.offsetMax = new Vector2(-10f, 54f);
    }

    private static void BuildLinkAccountModal(Transform panelRoot, TMP_FontAsset font, Sprite borderSprite)
    {
        var modalRoot = new GameObject("PanelLinkAccount", typeof(RectTransform), typeof(Image));
        modalRoot.transform.SetParent(panelRoot, false);
        StretchFull(modalRoot.GetComponent<RectTransform>(), 0f);
        var dim = modalRoot.GetComponent<Image>();
        dim.color = new Color(0.01f, 0.01f, 0.04f, 0.82f);
        dim.raycastTarget = true;

        var card = CreateAnchoredBox("LinkCard", modalRoot.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(1140f, 820f));
        var cardBg = card.AddComponent<Image>();
        cardBg.color = new Color(0.10f, 0.07f, 0.21f, 0.99f);
        var cardBorder = CreateStretchChild("Border", card.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(cardBorder, borderSprite);
        cardBorder.color = new Color(0.45f, 0.90f, 0.72f, 0.92f);
        cardBorder.raycastTarget = false;

        var title = CreateText("LinkTitleText", card.transform, font, "LIÊN KẾT TÀI KHOẢN KHÁCH", 40f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.88f, 0.38f, 1f));
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.offsetMin = new Vector2(40f, -96f);
        title.rectTransform.offsetMax = new Vector2(-40f, -32f);

        var sub = CreateText("LinkSubtitleText", card.transform, font,
            "Giữ nguyên UID, Tướng, Trang bị & Tiến trình vượt ải hiện tại khi liên kết Email hoặc Google.",
            24f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.84f, 0.82f, 0.95f, 1f));
        sub.rectTransform.anchorMin = new Vector2(0f, 1f);
        sub.rectTransform.anchorMax = new Vector2(1f, 1f);
        sub.rectTransform.pivot = new Vector2(0.5f, 1f);
        sub.rectTransform.offsetMin = new Vector2(56f, -162f);
        sub.rectTransform.offsetMax = new Vector2(-56f, -104f);

        CreateInputField("EmailInputField", card.transform, new Vector2(0f, 178f), new Vector2(960f, 84f),
            "Nhập địa chỉ Email...", TMP_InputField.ContentType.EmailAddress, font, borderSprite);
        CreateInputField("PasswordInputField", card.transform, new Vector2(0f, 74f), new Vector2(960f, 84f),
            "Nhập mật khẩu (tối thiểu 8 ký tự, gồm chữ và số)...", TMP_InputField.ContentType.Password, font, borderSprite);
        CreateInputField("ConfirmPasswordInputField", card.transform, new Vector2(0f, -30f), new Vector2(960f, 84f),
            "Nhập lại mật khẩu...", TMP_InputField.ContentType.Password, font, borderSprite);

        var errTmp = CreateText("LinkErrorText", card.transform, font, "", 24f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.44f, 0.46f, 1f));
        errTmp.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        errTmp.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        errTmp.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        errTmp.rectTransform.anchoredPosition = new Vector2(0f, -110f);
        errTmp.rectTransform.sizeDelta = new Vector2(980f, 52f);

        var row = CreateAnchoredBox("LinkActionsRow", card.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 126f), new Vector2(960f, 88f));
        var hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 24f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        var emailBtn = CreateButton("ConfirmLinkEmailButton", row.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(460f, 88f),
            new Color(0.15f, 0.48f, 0.36f, 1f), borderSprite, new Color(0.45f, 0.94f, 0.72f, 0.95f));
        var emailBtnTxt = CreateText("Text", emailBtn.transform, font, "LIÊN KẾT EMAIL", 28f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(emailBtnTxt.rectTransform, 6f);

        var googleBtn = CreateButton("LinkGoogleButton", row.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(460f, 88f),
            new Color(0.18f, 0.34f, 0.62f, 1f), borderSprite, new Color(0.52f, 0.78f, 1f, 0.95f));
        var googleBtnTxt = CreateText("Text", googleBtn.transform, font, "LIÊN KẾT GOOGLE", 28f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(googleBtnTxt.rectTransform, 6f);

        var cancelBtn = CreateButton("CancelLinkButton", card.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 34f), new Vector2(340f, 68f),
            new Color(0.24f, 0.19f, 0.38f, 1f), borderSprite, new Color(0.60f, 0.50f, 0.85f, 0.85f));
        var cancelTxt = CreateText("Text", cancelBtn.transform, font, "Đóng", 26f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(cancelTxt.rectTransform, 6f);

        modalRoot.SetActive(false);
    }

    private static void BuildConfirmLogoutModal(Transform panelRoot, TMP_FontAsset font, Sprite borderSprite)
    {
        var modalRoot = new GameObject("PanelConfirmLogout", typeof(RectTransform), typeof(Image));
        modalRoot.transform.SetParent(panelRoot, false);
        StretchFull(modalRoot.GetComponent<RectTransform>(), 0f);
        var dim = modalRoot.GetComponent<Image>();
        dim.color = new Color(0.01f, 0.01f, 0.04f, 0.82f);
        dim.raycastTarget = true;

        var card = CreateAnchoredBox("LogoutCard", modalRoot.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(1040f, 490f));
        var cardBg = card.AddComponent<Image>();
        cardBg.color = new Color(0.10f, 0.07f, 0.21f, 0.99f);
        var cardBorder = CreateStretchChild("Border", card.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(cardBorder, borderSprite);
        cardBorder.color = new Color(1f, 0.48f, 0.54f, 0.92f);
        cardBorder.raycastTarget = false;

        var title = CreateText("LogoutTitleText", card.transform, font, "XÁC NHẬN ĐĂNG XUẤT", 40f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.84f, 0.38f, 1f));
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.offsetMin = new Vector2(40f, -98f);
        title.rectTransform.offsetMax = new Vector2(-40f, -32f);

        var msg = CreateText("LogoutConfirmMessageText", card.transform, font,
            "Bạn có chắc chắn muốn đăng xuất và quay về màn hình Đăng nhập không?",
            28f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.92f, 0.90f, 0.98f, 1f));
        msg.rectTransform.anchorMin = new Vector2(0f, 0f);
        msg.rectTransform.anchorMax = new Vector2(1f, 1f);
        msg.rectTransform.offsetMin = new Vector2(56f, 152f);
        msg.rectTransform.offsetMax = new Vector2(-56f, -120f);
        msg.enableWordWrapping = true;

        var row = CreateAnchoredBox("LogoutButtonsRow", card.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 40f), new Vector2(920f, 86f));
        var hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 22f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        var linkFirstBtn = CreateButton("LogoutLinkFirstButton", row.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(290f, 86f),
            new Color(0.15f, 0.48f, 0.36f, 1f), borderSprite, new Color(0.45f, 0.94f, 0.72f, 0.95f));
        var linkFirstTxt = CreateText("Text", linkFirstBtn.transform, font, "Liên kết ngay", 26f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(linkFirstTxt.rectTransform, 6f);

        var cancelBtn = CreateButton("CancelLogoutButton", row.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(290f, 86f),
            new Color(0.24f, 0.20f, 0.42f, 1f), borderSprite, new Color(0.65f, 0.55f, 0.92f, 0.9f));
        var cancelTxt = CreateText("Text", cancelBtn.transform, font, "Hủy", 28f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(cancelTxt.rectTransform, 6f);

        var confirmBtn = CreateButton("ConfirmLogoutButton", row.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(290f, 86f),
            new Color(0.56f, 0.14f, 0.22f, 1f), borderSprite, new Color(1f, 0.48f, 0.54f, 0.95f));
        var confirmTxt = CreateText("Text", confirmBtn.transform, font, "Đăng xuất", 28f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        StretchFull(confirmTxt.rectTransform, 6f);

        modalRoot.SetActive(false);
    }

    private static TMP_InputField CreateInputField(
        string name,
        Transform parent,
        Vector2 anchoredPos,
        Vector2 sizeDelta,
        string placeholderText,
        TMP_InputField.ContentType contentType,
        TMP_FontAsset font,
        Sprite borderSprite)
    {
        var outer = CreateAnchoredBox(name, parent,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            anchoredPos, sizeDelta);
        var outerBg = outer.AddComponent<Image>();
        outerBg.color = new Color(0.04f, 0.03f, 0.10f, 1f);

        var border = CreateStretchChild("Border", outer.transform, 0f).AddComponent<Image>();
        ApplyBorderSprite(border, borderSprite);
        border.color = new Color(0.46f, 0.36f, 0.78f, 0.9f);
        border.raycastTarget = false;

        var textArea = CreateAnchoredBox("Text Area", outer.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        var taRt = textArea.GetComponent<RectTransform>();
        taRt.offsetMin = new Vector2(24f, 10f);
        taRt.offsetMax = new Vector2(-24f, -10f);
        textArea.AddComponent<RectMask2D>();

        var placeholderTmp = CreateText("Placeholder", textArea.transform, font, placeholderText, 28f, FontStyles.Italic, TextAlignmentOptions.MidlineLeft, new Color(0.56f, 0.54f, 0.72f, 0.75f));
        StretchFull(placeholderTmp.rectTransform, 0f);

        var inputTmp = CreateText("Text", textArea.transform, font, "", 30f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, Color.white);
        StretchFull(inputTmp.rectTransform, 0f);

        var field = outer.AddComponent<TMP_InputField>();
        field.targetGraphic = outerBg;
        field.textViewport = taRt;
        field.textComponent = inputTmp;
        field.placeholder = placeholderTmp;
        if (font != null) field.fontAsset = font;
        field.pointSize = 30f;
        field.contentType = contentType;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.caretColor = new Color(1f, 0.88f, 0.38f, 1f);
        field.selectionColor = new Color(0.46f, 0.34f, 0.86f, 0.55f);
        return field;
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
