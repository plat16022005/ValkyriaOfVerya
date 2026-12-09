#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Công cụ Editor tạo <see cref="DialogueSequenceSO"/> trống tại <c>Assets/Resources/Dialogue/</c>
/// và tạo/khôi phục Prefab <c>Assets/Resources/UI/DialogueOverlay.prefab</c>.
/// </summary>
public static class DialogueEditorTools
{
    private const string OutputFolder = "Assets/Resources/Dialogue";
    private const string UiPrefabFolder = "Assets/Resources/UI";
    private const string PrefabPath = "Assets/Resources/UI/DialogueOverlay.prefab";
    private const string DefaultFontPath = "Assets/Font/DelaGothicOne-Regular SDF.asset";

    [MenuItem("Valkyria/Dialogue/Create Empty Dialogue Sequence")]
    public static void CreateEmptyDialogueSequence()
    {
        Directory.CreateDirectory(OutputFolder);

        string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{OutputFolder}/NewDialogueSequence.asset");
        DialogueSequenceSO seq = ScriptableObject.CreateInstance<DialogueSequenceSO>();
        AssetDatabase.CreateAsset(seq, assetPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.FocusProjectWindow();
        Selection.activeObject = seq;
        EditorGUIUtility.PingObject(seq);
        Debug.Log($"[DialogueEditorTools] Đã tạo DialogueSequenceSO trống tại '{assetPath}'.");
    }

    [MenuItem("Valkyria/Dialogue/Create or Reset DialogueOverlay Prefab")]
    public static void CreateOrResetDialogueOverlayPrefab()
    {
        Directory.CreateDirectory(UiPrefabFolder);

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DefaultFontPath);
        if (font == null) font = TMP_Settings.defaultFontAsset;

        var tempGo = new GameObject("DialogueOverlay");
        try
        {
            var view = tempGo.AddComponent<DialogueView>();
            view.BuildDefaultHierarchy(font);

            var speakerTmp = tempGo.transform.Find("DialoguePanel/SpeakerBadge/SpeakerText")?.GetComponent<TMP_Text>();
            if (speakerTmp != null) speakerTmp.text = "Tên Nhân Vật";
            var bodyTmp = tempGo.transform.Find("DialoguePanel/DialogueBody/BodyText")?.GetComponent<TMP_Text>();
            if (bodyTmp != null) bodyTmp.text = "Nội dung lời thoại sẽ hiển thị ở đây...";

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempGo, PrefabPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.FocusProjectWindow();
            Selection.activeObject = savedPrefab;
            EditorGUIUtility.PingObject(savedPrefab);
            Debug.Log($"[DialogueEditorTools] Đã tạo Prefab '{PrefabPath}'.");
        }
        finally
        {
            Object.DestroyImmediate(tempGo);
        }
    }
}
#endif
