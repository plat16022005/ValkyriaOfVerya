using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [Editor Utility] Tiện ích tự động cấu hình cơ chế Xếp Đội Hình từ UI Card:
/// 1. Gắn script GridHeroCard vào Prefab GridHeroCard.
/// 2. Thiết lập toàn bộ HeroMappings (8 tướng) cho FormationGridController trong scene SetupGrid.
/// 3. Gắn HeroFormationCardListController vào Content của Scroll View.
/// 4. Dọn dẹp 8 mô hình tướng đứng chờ phía sau sàn đấu.
/// 5. Lưu lại Scene và Prefab hoàn chỉnh.
/// </summary>
public static class SetupFormationUIUtility
{
    private const string SetupGridScenePath = "Assets/Scenes/SetupGrid.unity";
    private const string GridHeroCardPrefabPath = "Assets/Prefabs/UI/GridHeroCard.prefab";

    [InitializeOnLoadMethod]
    private static void AutoRunOnCompile()
    {
        EditorApplication.delayCall += () =>
        {
            if (!SessionState.GetBool("SetupFormationUI_AutoRun_v3", false))
            {
                SessionState.SetBool("SetupFormationUI_AutoRun_v3", true);
                SetupFormationUI();
            }
        };
    }

    [MenuItem("Tools/Formation/⚡ Setup UI Hero Drag & Drop Formation")]
    public static void SetupFormationUI()
    {
        // 1. Cấu hình Prefab GridHeroCard
        SetupCardPrefab();

        // 2. Mở Scene SetupGrid nếu chưa mở
        var activeScene = EditorSceneManager.GetActiveScene();
        if (activeScene.path != SetupGridScenePath)
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                activeScene = EditorSceneManager.OpenScene(SetupGridScenePath, OpenSceneMode.Single);
            }
            else
            {
                Debug.LogWarning("⚠️ [SetupFormationUI] Huỷ thao tác vì chưa lưu scene cũ.");
                return;
            }
        }

        // 3. Tìm và cấu hình FormationGridController
        var gridController = Object.FindAnyObjectByType<FormationGridController>();
        if (gridController == null)
        {
            Debug.LogError("❌ [SetupFormationUI] Không tìm thấy FormationGridController trong scene SetupGrid!");
            return;
        }

        gridController.AutoSetupMappings();
        EditorUtility.SetDirty(gridController);

        // 4. Tìm Scroll View và Content trong Canvas
        ScrollRect scrollRect = Object.FindAnyObjectByType<ScrollRect>();
        RectTransform contentRect = null;
        if (scrollRect != null && scrollRect.content != null)
        {
            contentRect = scrollRect.content;
            // Tắt cuộn ngang, chỉ cuộn dọc
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            EditorUtility.SetDirty(scrollRect);
        }
        else
        {
            var contentObj = GameObject.Find("Content");
            if (contentObj != null) contentRect = contentObj.GetComponent<RectTransform>();
        }

        if (contentRect == null)
        {
            Debug.LogError("❌ [SetupFormationUI] Không tìm thấy Content container trong Canvas!");
            return;
        }

        // 5. Gắn HeroFormationCardListController vào Content
        var listController = contentRect.GetComponent<HeroFormationCardListController>();
        if (listController == null)
        {
            listController = contentRect.gameObject.AddComponent<HeroFormationCardListController>();
        }

        GameObject cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GridHeroCardPrefabPath);
        var serializedListCtrl = new SerializedObject(listController);
        serializedListCtrl.FindProperty("contentContainer").objectReferenceValue = contentRect;
        serializedListCtrl.FindProperty("heroCardPrefab").objectReferenceValue = cardPrefab;
        serializedListCtrl.FindProperty("gridController").objectReferenceValue = gridController;
        serializedListCtrl.ApplyModifiedProperties();

        EditorUtility.SetDirty(listController);

        // 6. Gắn GridHeroCard vào tất cả các Card hiện có trong Content
        var childCards = contentRect.GetComponentsInChildren<Transform>(true);
        foreach (var t in childCards)
        {
            if (t == contentRect) continue;
            if (t.name.StartsWith("GridHeroCard"))
            {
                var cardComp = t.GetComponent<GridHeroCard>();
                if (cardComp == null)
                {
                    cardComp = t.gameObject.AddComponent<GridHeroCard>();
                }
                EditorUtility.SetDirty(t.gameObject);
            }
        }

        // 7. Đồng bộ 8 card với 8 tướng trong Mappings
        listController.InitializeCards();

        // 8. Dọn dẹp đối tượng [PlayerDataManager] sinh nhầm trong Edit Mode, Missing Script và gắn FormationInfoHUDController
        var strayDataManagers = Object.FindObjectsByType<PlayerDataManager>(FindObjectsSortMode.None);
        foreach (var dm in strayDataManagers)
        {
            if (dm != null && dm.gameObject.name == "[PlayerDataManager]")
            {
                Object.DestroyImmediate(dm.gameObject);
            }
        }

        foreach (var rootObj in activeScene.GetRootGameObjects())
        {
            var allTransforms = rootObj.GetComponentsInChildren<Transform>(true);
            foreach (var tr in allTransforms)
            {
                if (tr != null && GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject) > 0)
                {
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(tr.gameObject);
                    EditorUtility.SetDirty(tr.gameObject);
                }
            }
        }

        var panelHeroInfoObj = GameObject.Find("PanelHeroInfoHUD");
        if (panelHeroInfoObj != null)
        {
            var hudCtrl = panelHeroInfoObj.GetComponent<FormationInfoHUDController>();
            if (hudCtrl == null)
            {
                hudCtrl = panelHeroInfoObj.AddComponent<FormationInfoHUDController>();
            }
            hudCtrl.AutoBindReferences();
            EditorUtility.SetDirty(hudCtrl);
            EditorUtility.SetDirty(panelHeroInfoObj);
        }

        // 9. Dọn dẹp các tướng chờ đứng trong scene (không thuộc slot nào)
        var allHeroesInScene = Object.FindObjectsByType<DraggableHero>(FindObjectsSortMode.None);
        int deletedBenchCount = 0;
        foreach (var hero in allHeroesInScene)
        {
            if (hero != null && hero.CurrentSlot == null)
            {
                Undo.DestroyObjectImmediate(hero.gameObject);
                deletedBenchCount++;
            }
        }
        Debug.Log($"🧹 [SetupFormationUI] Đã xóa {deletedBenchCount} mô hình tướng hàng chờ trong scene.");

        // 10. Lưu lại Scene
        EditorSceneManager.MarkSceneDirty(activeScene);
        EditorSceneManager.SaveScene(activeScene);

        Debug.Log("🎉 [SetupFormationUI] Hoàn tất thiết lập hệ thống Xếp Đội Hình UI Drag & Drop!");
    }

    private static void SetupCardPrefab()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GridHeroCardPrefabPath);
        if (prefab == null)
        {
            Debug.LogError($"❌ Không tìm thấy Prefab tại: {GridHeroCardPrefabPath}");
            return;
        }

        bool modified = false;
        var cardComp = prefab.GetComponent<GridHeroCard>();
        if (cardComp == null)
        {
            cardComp = prefab.AddComponent<GridHeroCard>();
            modified = true;
        }

        var canvasGroup = prefab.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            prefab.AddComponent<CanvasGroup>();
            modified = true;
        }

        if (modified)
        {
            PrefabUtility.SavePrefabAsset(prefab);
            Debug.Log("✅ [SetupFormationUI] Đã gắn GridHeroCard vào Prefab thành công!");
        }
    }
}
