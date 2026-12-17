#if UNITY_EDITOR
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Editor tool dựng sẵn <c>PanelPause</c> trong <c>BattleScene</c> theo đúng bộ sprite UI của dự án.
/// </summary>
public static class BattlePauseUiBuilderEditor
{
    private const string PanelFramePath = "Assets/Image/UI/Khung giao diện sci-fi tím neon.png";
    private const string ButtonSheetPath = "Assets/Image/UI/Bộ nút giao diện neon tím tương lai.png";
    private const string WideButtonSpriteName = "Bộ nút giao diện neon tím tương lai_0";

    [MenuItem("Valkyria/UI/Build PanelPause In BattleScene")]
    public static void BuildPanelPauseInActiveScene()
    {
        Transform viewUi = FindViewUiTransform();
        if (viewUi == null)
        {
            Debug.LogError("❌ [BattlePauseUiBuilderEditor] Không tìm thấy GameObject 'ViewUI' trong scene hiện tại.");
            return;
        }

        // Xóa PanelPause cũ nếu đã có để dựng lại sạch sẽ
        Transform oldPanel = viewUi.Find("PanelPause");
        if (oldPanel != null)
        {
            Undo.DestroyObjectImmediate(oldPanel.gameObject);
        }

        Sprite frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelFramePath);
        Sprite wideButtonSprite = LoadSubSprite(ButtonSheetPath, WideButtonSpriteName);
        TMP_FontAsset sharedFont = FindSharedFontAsset(viewUi);

        // 1. Root overlay (che toàn màn hình, chặn click phía sau)
        GameObject panelRoot = new GameObject("PanelPause", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        Undo.RegisterCreatedObjectUndo(panelRoot, "Create PanelPause");
        panelRoot.transform.SetParent(viewUi, false);

        RectTransform rootRect = panelRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        Image scrimImg = panelRoot.GetComponent<Image>();
        scrimImg.color = new Color(0.02f, 0.03f, 0.07f, 0.78f);
        scrimImg.raycastTarget = true;

        // 2. Card chính dùng sprite Khung giao diện sci-fi tím neon
        GameObject cardGo = new GameObject("Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        cardGo.transform.SetParent(panelRoot.transform, false);
        RectTransform cardRect = cardGo.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.anchoredPosition = Vector2.zero;
        cardRect.sizeDelta = new Vector2(920f, 580f);

        Image cardImg = cardGo.GetComponent<Image>();
        if (frameSprite != null)
        {
            cardImg.sprite = frameSprite;
            cardImg.type = Image.Type.Simple;
            cardImg.preserveAspect = false;
            cardImg.color = Color.white;
        }
        else
        {
            cardImg.color = new Color(0.08f, 0.07f, 0.16f, 0.96f);
        }

        // 3. Nút đóng (X) ở góc trên phải
        Button closeBtn = CreateCloseButton(cardGo.transform, sharedFont);

        // 4. Tiêu đề & phụ đề
        TextMeshProUGUI titleTmp = CreateText(
            "TitleText",
            cardGo.transform,
            "TẠM DỪNG",
            new Vector2(0f, 198f),
            new Vector2(640f, 64f),
            44f,
            FontStyles.Bold,
            new Color(1f, 0.90f, 0.45f, 1f),
            sharedFont);

        TextMeshProUGUI subtitleTmp = CreateText(
            "SubtitleText",
            cardGo.transform,
            "Chiến dịch - Ải 1-1",
            new Vector2(0f, 144f),
            new Vector2(640f, 38f),
            24f,
            FontStyles.Normal,
            new Color(0.78f, 0.85f, 0.96f, 1f),
            sharedFont);

        // 5. Đường kẻ mảnh trang trí
        GameObject divider = new GameObject("AccentLine", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        divider.transform.SetParent(cardGo.transform, false);
        RectTransform divRect = divider.GetComponent<RectTransform>();
        divRect.anchorMin = new Vector2(0.5f, 0.5f);
        divRect.anchorMax = new Vector2(0.5f, 0.5f);
        divRect.anchoredPosition = new Vector2(0f, 108f);
        divRect.sizeDelta = new Vector2(560f, 3f);
        Image divImg = divider.GetComponent<Image>();
        divImg.color = new Color(0.68f, 0.48f, 1f, 0.50f);
        divImg.raycastTarget = false;

        // 6. Nhóm 3 nút chính
        GameObject buttonsGo = new GameObject("Buttons", typeof(RectTransform), typeof(VerticalLayoutGroup));
        buttonsGo.transform.SetParent(cardGo.transform, false);
        RectTransform buttonsRect = buttonsGo.GetComponent<RectTransform>();
        buttonsRect.anchorMin = new Vector2(0.5f, 0.5f);
        buttonsRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonsRect.anchoredPosition = new Vector2(0f, -68f);
        buttonsRect.sizeDelta = new Vector2(520f, 320f);

        VerticalLayoutGroup vlg = buttonsGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 18f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = false;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;

        Button resumeBtn = CreateStyledButton(
            "ResumeButton",
            buttonsGo.transform,
            "TIẾP TỤC TRẬN ĐẤU",
            wideButtonSprite,
            new Color(0.84f, 1.0f, 0.94f, 1f),
            sharedFont);

        Button restartBtn = CreateStyledButton(
            "RestartButton",
            buttonsGo.transform,
            "ĐÁNH LẠI",
            wideButtonSprite,
            new Color(0.85f, 0.90f, 1.0f, 1f),
            sharedFont);

        Button exitBtn = CreateStyledButton(
            "ExitButton",
            buttonsGo.transform,
            "THOÁT TRẬN ĐẤU",
            wideButtonSprite,
            new Color(1.0f, 0.62f, 0.68f, 1f),
            sharedFont);

        // 7. Gắn tham chiếu vào BattlePausePanelView trên ViewUI
        BattlePausePanelView panelView = viewUi.GetComponent<BattlePausePanelView>()
            ?? Undo.AddComponent<BattlePausePanelView>(viewUi.gameObject);

        SerializedObject so = new SerializedObject(panelView);
        so.FindProperty("panelPauseRoot").objectReferenceValue = panelRoot;
        so.FindProperty("titleText").objectReferenceValue = titleTmp;
        so.FindProperty("subtitleText").objectReferenceValue = subtitleTmp;
        so.FindProperty("resumeButton").objectReferenceValue = resumeBtn;
        so.FindProperty("restartButton").objectReferenceValue = restartBtn;
        so.FindProperty("exitButton").objectReferenceValue = exitBtn;
        so.FindProperty("closeButton").objectReferenceValue = closeBtn;
        so.ApplyModifiedProperties();

        panelRoot.SetActive(false);
        EditorSceneManager.MarkSceneDirty(viewUi.gameObject.scene);
        Debug.Log("✅ [BattlePauseUiBuilderEditor] Đã dựng PanelPause theo bộ UI của dự án và gắn vào BattlePausePanelView.");
    }

    private static Button CreateStyledButton(
        string name,
        Transform parent,
        string label,
        Sprite buttonSprite,
        Color tintColor,
        TMP_FontAsset font)
    {
        GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(parent, false);

        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(480f, 90f);

        Image img = btnGo.GetComponent<Image>();
        if (buttonSprite != null)
        {
            img.sprite = buttonSprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
        }
        img.color = tintColor;

        Button btn = btnGo.GetComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        cb.pressedColor = new Color(0.78f, 0.78f, 0.85f, 1f);
        cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        btn.colors = cb;

        GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(btnGo.transform, false);
        RectTransform txtRect = txtGo.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(32f, 4f);
        txtRect.offsetMax = new Vector2(-32f, -4f);

        TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = label;
        tmp.fontSize = 25f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        return btn;
    }

    private static Button CreateCloseButton(Transform cardTransform, TMP_FontAsset font)
    {
        GameObject btnGo = new GameObject("CloseButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(cardTransform, false);

        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-48f, -46f);
        rt.sizeDelta = new Vector2(46f, 46f);

        Image img = btnGo.GetComponent<Image>();
        img.color = new Color(0.24f, 0.14f, 0.36f, 0.85f);

        GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(btnGo.transform, false);
        RectTransform txtRect = txtGo.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = Vector2.zero;
        txtRect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = "X";
        tmp.fontSize = 24f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = new Color(0.92f, 0.86f, 1f, 1f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        return btnGo.GetComponent<Button>();
    }

    private static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        string content,
        Vector2 anchoredPos,
        Vector2 size,
        float fontSize,
        FontStyles style,
        Color color,
        TMP_FontAsset font)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        return tmp;
    }

    private static Sprite LoadSubSprite(string assetPath, string spriteName)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        return assets?.OfType<Sprite>().FirstOrDefault(s => s.name == spriteName)
            ?? assets?.OfType<Sprite>().FirstOrDefault();
    }

    private static TMP_FontAsset FindSharedFontAsset(Transform root)
    {
        var tmp = root.GetComponentInChildren<TextMeshProUGUI>(true);
        return tmp != null ? tmp.font : null;
    }

    private static Transform FindViewUiTransform()
    {
        var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        foreach (var tf in allTransforms)
        {
            if (tf != null && tf.name.Equals("ViewUI", StringComparison.OrdinalIgnoreCase) && tf.gameObject.scene.isLoaded)
            {
                return tf;
            }
        }
        return null;
    }
}
#endif
