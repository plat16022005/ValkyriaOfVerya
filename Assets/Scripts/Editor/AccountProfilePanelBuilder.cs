#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// [Editor Builder] Công cụ dựng sẵn <c>PanelAccountProfile</c> vào <c>LobbyScene</c>
/// để có thể chỉnh sửa trực tiếp trong Inspector (hoặc để Game tự dựng lúc chạy nếu chưa có).
/// </summary>
public static class AccountProfilePanelBuilder
{
    [MenuItem("Tools/ValkyriaOfVerya/Build PanelAccountProfile in LobbyScene")]
    public static void BuildInOpenLobbyScene()
    {
        var lobbyUi = Object.FindAnyObjectByType<LobbySceneUI>(FindObjectsInactive.Include);
        if (lobbyUi == null)
        {
            EditorUtility.DisplayDialog(
                "Build PanelAccountProfile",
                "Không tìm thấy LobbySceneUI trong Scene đang mở. Hãy mở Assets/Scenes/LobbyScene.unity rồi thử lại.",
                "Đóng");
            return;
        }

        Transform existing = lobbyUi.transform.Find("PanelAccountProfile");
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing.gameObject);
        }

        GameObject panel = AccountProfileUiFactory.BuildPanelHierarchy(lobbyUi.transform);
        if (panel == null)
        {
            Debug.LogError("[AccountProfilePanelBuilder] Không thể dựng PanelAccountProfile.");
            return;
        }

        Undo.RegisterCreatedObjectUndo(panel, "Create PanelAccountProfile");

        var ctrl = panel.GetComponent<AccountProfileController>() ?? panel.AddComponent<AccountProfileController>();
        var view = panel.GetComponent<AccountProfileView>();
        if (view != null)
        {
            view.AutoFindReferences();
            ctrl.SetView(view);
        }

        panel.SetActive(false);

        lobbyUi.AutoFindReferences();
        lobbyUi.SetPanelAccountProfile(panel);
        EditorUtility.SetDirty(lobbyUi);
        EditorSceneManager.MarkSceneDirty(lobbyUi.gameObject.scene);

        Selection.activeGameObject = panel;
        Debug.Log("[AccountProfilePanelBuilder] Đã dựng PanelAccountProfile vào LobbyScene thành công.");
    }
}
#endif
