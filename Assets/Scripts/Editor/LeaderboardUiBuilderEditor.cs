#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Công cụ Editor 1-click tạo Prefab <c>LeaderboardRowItem.prefab</c> và dựng sẵn <c>PanelLeaderboard</c> trong <c>LobbyScene.unity</c>.
/// </summary>
public static class LeaderboardUiBuilderEditor
{
    private const string RowPrefabPath = "Assets/Prefabs/UI/LeaderboardRowItem.prefab";
    private const string LobbyScenePath = "Assets/Scenes/LobbyScene.unity";

    [MenuItem("Valkyria/UI/Build PanelLeaderboard in LobbyScene")]
    public static void BuildInLobbyScene()
    {
        // 1. Mở LobbyScene trước để lấy chính xác Font và Sprite đang dùng trên sảnh
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.path != LobbyScenePath)
        {
            activeScene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
        }

        GameObject viewGo = GameObject.Find("View");
        if (viewGo == null)
        {
            Debug.LogError("[LeaderboardUiBuilderEditor] Không tìm thấy GameObject 'View' trong LobbyScene.");
            return;
        }

        TMP_FontAsset font = viewGo.GetComponentInChildren<TMP_Text>(true)?.font;
        if (font == null)
        {
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Font/Playfair/Playfair_Display/static/PlayfairDisplay-Bold SDF.asset");
        }
        Sprite borderSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/Khung vuông bo góc màu trắng.png");

        // 2. Tạo / cập nhật LeaderboardRowItem.prefab với đầy đủ font tiếng Việt
        Directory.CreateDirectory(Path.GetDirectoryName(RowPrefabPath));
        GameObject tempRow = LeaderboardUiFactory.BuildRowTemplate(null, font, borderSprite);
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRow, RowPrefabPath);
        Object.DestroyImmediate(tempRow);

        // 3. Xóa PanelLeaderboard cũ nếu tồn tại và dựng lại mới
        Transform oldPanel = viewGo.transform.Find("PanelLeaderboard");
        if (oldPanel != null)
        {
            Object.DestroyImmediate(oldPanel.gameObject);
        }

        GameObject panelGo = LeaderboardUiFactory.BuildPanelHierarchy(viewGo.transform, savedPrefab, font, null, borderSprite, null);
        panelGo.SetActive(false);

        // Serialize rõ ràng các tham chiếu trên LeaderboardPanelView & LeaderboardPanelController
        var lbView = panelGo.GetComponent<LeaderboardPanelView>();
        if (lbView != null)
        {
            var lbViewSo = new SerializedObject(lbView);
            var spRow = lbViewSo.FindProperty("rowItemPrefab");
            if (spRow != null) spRow.objectReferenceValue = savedPrefab;
            var spFont = lbViewSo.FindProperty("fallbackFont");
            if (spFont != null && font != null) spFont.objectReferenceValue = font;
            var spBorder = lbViewSo.FindProperty("fallbackBorderSprite");
            if (spBorder != null && borderSprite != null) spBorder.objectReferenceValue = borderSprite;
            lbViewSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(lbView);
        }

        var lbCtrl = panelGo.GetComponent<LeaderboardPanelController>();
        if (lbCtrl != null && lbView != null)
        {
            var lbCtrlSo = new SerializedObject(lbCtrl);
            var spView = lbCtrlSo.FindProperty("view");
            if (spView != null) spView.objectReferenceValue = lbView;
            lbCtrlSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(lbCtrl);
        }

        // 4. Tạo / cập nhật nút Xếp Hạng (LeaderboardButton) trên HUD sảnh chính
        Button lbBtn = EnsureLeaderboardLobbyButton(viewGo.transform, font);
        LobbySceneUI lobbyUi = viewGo.GetComponent<LobbySceneUI>();
        if (lobbyUi != null)
        {
            var so = new SerializedObject(lobbyUi);
            var spPanel = so.FindProperty("panelLeaderboard");
            if (spPanel != null) spPanel.objectReferenceValue = panelGo;
            if (lbBtn != null)
            {
                var spBtn = so.FindProperty("leaderboardButton");
                if (spBtn != null) spBtn.objectReferenceValue = lbBtn;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(lobbyUi);
        }

        EditorUtility.SetDirty(panelGo);
        EditorSceneManager.MarkSceneDirty(activeScene);
        EditorSceneManager.SaveScene(activeScene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[LeaderboardUiBuilderEditor] Đã dựng thành công PanelLeaderboard & lưu {RowPrefabPath}, nút LeaderboardButton={(lbBtn != null ? lbBtn.name : "chưa thấy")}.");
    }

    private static Button EnsureLeaderboardLobbyButton(Transform viewRoot, TMP_FontAsset font)
    {
        if (viewRoot == null) return null;

        Transform existing = viewRoot.Find("LeaderboardButton");
        if (existing != null)
        {
            Object.DestroyImmediate(existing.gameObject);
        }

        Transform shopBtnTr = viewRoot.Find("ShopButton");
        GameObject lbGo;
        if (shopBtnTr != null)
        {
            lbGo = Object.Instantiate(shopBtnTr.gameObject, viewRoot);
        }
        else
        {
            lbGo = new GameObject("LeaderboardButton", typeof(RectTransform), typeof(Image), typeof(Button));
            lbGo.transform.SetParent(viewRoot, false);
            var fallbackImg = lbGo.GetComponent<Image>();
            fallbackImg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/Huy hiệu lục giác tím phát sáng.png");
            fallbackImg.preserveAspect = true;
        }

        lbGo.name = "LeaderboardButton";
        lbGo.SetActive(true);
        if (shopBtnTr != null)
        {
            lbGo.transform.SetSiblingIndex(shopBtnTr.GetSiblingIndex() + 1);
        }

        var rt = lbGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(255f, 40f);
        rt.sizeDelta = new Vector2(509.3013f, 520.3893f);
        rt.localScale = new Vector3(0.76f, 0.76f, 1f);

        Sprite trophySprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/Biểu tượng cúp phép thuật lấp lánh.png");
        Transform iconTr = lbGo.transform.Find("Image");
        if (iconTr == null)
        {
            var iconGo = new GameObject("Image", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(lbGo.transform, false);
            iconTr = iconGo.transform;
        }
        var iconImg = iconTr.GetComponent<Image>();
        if (iconImg != null)
        {
            if (trophySprite != null) iconImg.sprite = trophySprite;
            iconImg.preserveAspect = true;
            iconImg.color = Color.white;
        }
        var iconRt = iconTr.GetComponent<RectTransform>();
        if (iconRt != null)
        {
            iconRt.anchoredPosition = new Vector2(0f, 70f);
            iconRt.sizeDelta = new Vector2(220f, 220f);
        }

        Transform tmpTr = lbGo.transform.Find("Text (TMP)");
        if (tmpTr == null)
        {
            var txtGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(lbGo.transform, false);
            tmpTr = txtGo.transform;
        }
        var tmp = tmpTr.GetComponent<TMP_Text>();
        if (tmp != null)
        {
            tmp.text = "XẾP HẠNG";
            if (tmp.font == null && font != null) tmp.font = font;
        }
        var tmpRt = tmpTr.GetComponent<RectTransform>();
        if (tmpRt != null)
        {
            tmpRt.anchoredPosition = new Vector2(0f, -74f);
        }

        var rootImg = lbGo.GetComponent<Image>();
        var btn = lbGo.GetComponent<Button>();
        if (btn == null)
        {
            btn = lbGo.AddComponent<Button>();
        }
        btn.interactable = true;
        if (rootImg != null) btn.targetGraphic = rootImg;

        EditorUtility.SetDirty(lbGo);
        return btn;
    }
}
#endif
