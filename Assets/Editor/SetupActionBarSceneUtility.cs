using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [Editor Utility] Tự động kiểm tra và cấu hình thanh Action Bar trên BattleScene.
/// </summary>
public static class SetupActionBarSceneUtility
{
    private const string BattleScenePath = "Assets/Scenes/BattleScene.unity";
    private const string AllyPrefabPath = "Assets/Prefabs/UI/CardActionBar_Ally.prefab";
    private const string EnemyPrefabPath = "Assets/Prefabs/UI/CardActionBar_Enemy.prefab";
    private const string RoundLabelPrefabPath = "Assets/Prefabs/UI/RoundLabel.prefab";

    [MenuItem("Tools/Combat/⚔️ Setup Action Bar in BattleScene")]
    public static void SetupActionBarInScene()
    {
        // 1. Mở Scene nếu chưa mở
        var activeScene = EditorSceneManager.GetActiveScene();
        bool openedScene = false;
        if (activeScene.path != BattleScenePath)
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                activeScene = EditorSceneManager.OpenScene(BattleScenePath, OpenSceneMode.Single);
                openedScene = true;
            }
            else
            {
                Debug.LogWarning("⚠️ [SetupActionBar] Huỷ thao tác vì chưa lưu scene cũ.");
                return;
            }
        }

        // 2. Tải Prefabs
        GameObject allyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AllyPrefabPath);
        GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);

        if (allyPrefab == null || enemyPrefab == null)
        {
            Debug.LogError($"❌ Không tìm thấy Prefab! Ally: {allyPrefab != null}, Enemy: {enemyPrefab != null}");
            return;
        }

        // 3. Tìm Scroll View và Content trong Canvas
        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("❌ Không tìm thấy Canvas trong BattleScene!");
            return;
        }

        Transform scrollViewTransform = canvas.transform.Find("PanelHUD/Image/Scroll View");
        if (scrollViewTransform == null)
        {
            scrollViewTransform = canvas.transform.Find("Image/Scroll View");
        }

        if (scrollViewTransform == null)
        {
            Debug.LogError("❌ Không tìm thấy Scroll View dưới PanelHUD/Image!");
            return;
        }

        Transform contentTransform = scrollViewTransform.Find("Viewport/Content");
        if (contentTransform == null)
        {
            Debug.LogError("❌ Không tìm thấy Content dưới Viewport!");
            return;
        }

        RectTransform contentRect = contentTransform as RectTransform;

        // 4. Cấu hình ScrollRect theo đúng bố cục (VerticalLayoutGroup hoặc GridLayout/Horizontal)
        ScrollRect scrollRect = scrollViewTransform.GetComponent<ScrollRect>();
        bool isVertical = contentRect.GetComponent<VerticalLayoutGroup>() != null || (scrollRect != null && scrollRect.vertical && !scrollRect.horizontal);

        if (scrollRect != null)
        {
            Undo.RecordObject(scrollRect, "Setup ScrollRect for ActionBar");
            scrollRect.horizontal = !isVertical;
            scrollRect.vertical = isVertical;
            EditorUtility.SetDirty(scrollRect);
        }

        // 5. Cấu hình GridLayoutGroup nếu có dùng
        GridLayoutGroup grid = contentRect.GetComponent<GridLayoutGroup>();
        if (grid != null)
        {
            Undo.RecordObject(grid, "Setup GridLayoutGroup for ActionBar");
            grid.cellSize = new Vector2(208.39f, 120.99f);
            grid.spacing = isVertical ? new Vector2(0f, 10f) : new Vector2(20f, 0f);
            grid.constraint = isVertical ? GridLayoutGroup.Constraint.FixedColumnCount : GridLayoutGroup.Constraint.FixedRowCount;
            grid.constraintCount = 1;
            grid.startAxis = isVertical ? GridLayoutGroup.Axis.Vertical : GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = isVertical ? TextAnchor.UpperCenter : TextAnchor.MiddleLeft;
            EditorUtility.SetDirty(grid);
        }

        // 6. Gắn ActionBarUIController vào Scroll View
        ActionBarUIController controller = scrollViewTransform.GetComponent<ActionBarUIController>();
        if (controller == null)
        {
            controller = Undo.AddComponent<ActionBarUIController>(scrollViewTransform.gameObject);
        }

        Undo.RecordObject(controller, "Setup ActionBarUIController");

        GameObject roundLabelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoundLabelPrefabPath);

        // Sử dụng SerializedObject để gán biến private an toàn
        SerializedObject serializedController = new SerializedObject(controller);
        serializedController.FindProperty("contentContainer").objectReferenceValue = contentRect;
        serializedController.FindProperty("scrollRect").objectReferenceValue = scrollRect;
        serializedController.FindProperty("allyCardPrefab").objectReferenceValue = allyPrefab;
        serializedController.FindProperty("enemyCardPrefab").objectReferenceValue = enemyPrefab;
        serializedController.FindProperty("roundDividerPrefab").objectReferenceValue = roundLabelPrefab;
        serializedController.FindProperty("showRoundDividers").boolValue = true;
        serializedController.FindProperty("roundTextFormat").stringValue = "Hiệp {0}";
        serializedController.FindProperty("activeScaleMultiplier").floatValue = 1.25f;
        serializedController.FindProperty("scaleLerpSpeed").floatValue = 12f;
        serializedController.FindProperty("maxDisplayCards").intValue = 10;
        serializedController.FindProperty("previewNextRound").boolValue = true;
        serializedController.FindProperty("clearExistingChildrenOnAwake").boolValue = true;
        serializedController.FindProperty("autoSyncGridLayout").boolValue = true;
        serializedController.FindProperty("targetCardSize").vector2Value = new Vector2(208.39f, 120.99f);
        serializedController.FindProperty("cardSpacing").vector2Value = new Vector2(20f, 0f);
        serializedController.ApplyModifiedProperties();

        EditorUtility.SetDirty(controller);

        // 7. Tắt HeroFormationHUDController trên Canvas nếu có (để không xung đột container)
        HeroFormationHUDController hudController = canvas.GetComponent<HeroFormationHUDController>();
        if (hudController != null && hudController.enabled)
        {
            Undo.RecordObject(hudController, "Disable HeroFormationHUDController");
            hudController.enabled = false;
            EditorUtility.SetDirty(hudController);
            Debug.Log("ℹ️ Đã tự động tắt HeroFormationHUDController trên Canvas để nhường chỗ cho ActionBar.");
        }

        // 8. Lưu scene
        EditorSceneManager.MarkSceneDirty(activeScene);
        EditorSceneManager.SaveScene(activeScene);

        Debug.Log("🎉 [SetupActionBar] Hoàn tất cài đặt ActionBarUIController vào BattleScene thành công!");
    }
}
