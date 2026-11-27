#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tự động gắn và đồng bộ các cặp Component <c>View</c> + <c>Controller</c> trên các Scene đang mở và Prefab UI
/// ngay sau khi Unity Editor biên dịch xong script, giúp người dùng không cần gắn lại component hay kéo lại tham chiếu thủ công.
/// </summary>
[InitializeOnLoad]
public static class MvcSceneAutoSetupEditor
{
    static MvcSceneAutoSetupEditor()
    {
        EditorApplication.delayCall += RunAutoSetup;
        EditorSceneManager.sceneOpened += OnSceneOpened;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (Application.isPlaying) return;
        AutoSetupScene(scene);
    }

    [MenuItem("Tools/Valkyria/Auto-Wire MVC UI Components")]
    public static void RunAutoSetup()
    {
        if (Application.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            return;
        }

        EnsureMailPrefabsConfigured();

        int sceneCount = SceneManager.sceneCount;
        for (int i = 0; i < sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.IsValid() && scene.isLoaded)
            {
                AutoSetupScene(scene);
            }
        }
    }

    private static void EnsureMailPrefabsConfigured()
    {
        // 1. LetterUI.prefab -> MailItemSlotView
        const string letterPrefabPath = "Assets/Prefabs/UI/LetterUI.prefab";
        GameObject letterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(letterPrefabPath);
        if (letterPrefab != null && letterPrefab.GetComponent<MailItemSlotView>() == null)
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(letterPrefabPath))
            {
                var root = scope.prefabContentsRoot;
                if (root != null && root.GetComponent<MailItemSlotView>() == null)
                {
                    var slotView = root.AddComponent<MailItemSlotView>();
                    slotView.AutoFindReferences();
                }
            }
        }

        // 2. Reward.prefab -> MailRewardSlotView
        const string rewardPrefabPath = "Assets/Prefabs/UI/Reward.prefab";
        GameObject rewardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(rewardPrefabPath);
        if (rewardPrefab != null && rewardPrefab.GetComponent<MailRewardSlotView>() == null)
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(rewardPrefabPath))
            {
                var root = scope.prefabContentsRoot;
                if (root != null && root.GetComponent<MailRewardSlotView>() == null)
                {
                    var rewardView = root.AddComponent<MailRewardSlotView>();
                    rewardView.AutoFindReferences();
                }
            }
        }
    }

    private static void AutoSetupScene(Scene scene)
    {
        bool changed = false;
        var roots = scene.GetRootGameObjects();

        for (int i = 0; i < roots.Length; i++)
        {
            var root = roots[i];
            if (root == null) continue;

            // 1. LobbySceneUI <-> LobbySceneController
            var lobbyViews = root.GetComponentsInChildren<LobbySceneUI>(true);
            foreach (var lv in lobbyViews)
            {
                if (lv == null) continue;
                lv.AutoFindReferences();
                if (lv.GetComponent<LobbySceneController>() == null)
                {
                    lv.gameObject.AddComponent<LobbySceneController>();
                    EditorUtility.SetDirty(lv.gameObject);
                    changed = true;
                }
            }

            // 2. InventoryView <-> InventoryController
            var invViews = root.GetComponentsInChildren<InventoryView>(true);
            foreach (var iv in invViews)
            {
                if (iv == null) continue;
                // Tránh gắn nhầm trên PanelEquipment nếu từng copy từ PanelInventory
                if (iv.gameObject.name.Equals("PanelEquipment", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                iv.AutoFindReferences();
                if (iv.GetComponent<InventoryController>() == null)
                {
                    iv.gameObject.AddComponent<InventoryController>();
                    EditorUtility.SetDirty(iv.gameObject);
                    changed = true;
                }
            }

            // 3. HeroLevelUpView <-> HeroLevelUpController
            var levelUpViews = root.GetComponentsInChildren<HeroLevelUpView>(true);
            foreach (var luv in levelUpViews)
            {
                if (luv == null) continue;
                luv.AutoFindReferences();
                if (luv.GetComponent<HeroLevelUpController>() == null)
                {
                    luv.gameObject.AddComponent<HeroLevelUpController>();
                    EditorUtility.SetDirty(luv.gameObject);
                    changed = true;
                }
            }

            // 4. PanelLetter -> MailboxPanelView + MailboxPanelController
            var allTransforms = root.GetComponentsInChildren<Transform>(true);
            foreach (var t in allTransforms)
            {
                if (t == null) continue;
                if (t.gameObject.name.Equals("PanelLetter", StringComparison.OrdinalIgnoreCase))
                {
                    var mv = t.GetComponent<MailboxPanelView>();
                    if (mv == null)
                    {
                        mv = t.gameObject.AddComponent<MailboxPanelView>();
                        changed = true;
                    }
                    mv.AutoFindReferences();

                    if (t.GetComponent<MailboxPanelController>() == null)
                    {
                        t.gameObject.AddComponent<MailboxPanelController>();
                        changed = true;
                    }
                    if (changed) EditorUtility.SetDirty(t.gameObject);
                }
            }

            // 5. FormationInfoHUDController <-> FormationInfoHUDView
            var formHudCtrls = root.GetComponentsInChildren<FormationInfoHUDController>(true);
            foreach (var fc in formHudCtrls)
            {
                if (fc == null) continue;
                if (fc.GetComponent<FormationInfoHUDView>() == null)
                {
                    fc.gameObject.AddComponent<FormationInfoHUDView>();
                    fc.AutoBindReferences();
                    EditorUtility.SetDirty(fc.gameObject);
                    changed = true;
                }
            }

            // 6. HeroFormationCardListController <-> HeroFormationCardListView
            var cardListCtrls = root.GetComponentsInChildren<HeroFormationCardListController>(true);
            foreach (var clc in cardListCtrls)
            {
                if (clc == null) continue;
                if (clc.GetComponent<HeroFormationCardListView>() == null)
                {
                    clc.gameObject.AddComponent<HeroFormationCardListView>();
                    EditorUtility.SetDirty(clc.gameObject);
                    changed = true;
                }
            }

            // 7. RoundTripTimeController <-> RoundTripTimeView
            var rttCtrls = root.GetComponentsInChildren<RoundTripTimeController>(true);
            foreach (var rc in rttCtrls)
            {
                if (rc == null) continue;
                if (rc.GetComponent<RoundTripTimeView>() == null)
                {
                    rc.gameObject.AddComponent<RoundTripTimeView>();
                    EditorUtility.SetDirty(rc.gameObject);
                    changed = true;
                }
            }
        }

        if (changed && !scene.isDirty)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}
#endif
