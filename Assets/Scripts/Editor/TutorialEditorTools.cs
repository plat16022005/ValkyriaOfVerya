#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Công cụ Editor tạo <see cref="TutorialSequenceSO"/> trống tại <c>Assets/Resources/Tutorial/</c>,
/// tạo/khôi phục Prefab <c>Assets/Resources/UI/TutorialOverlay.prefab</c>,
/// và xóa tiến độ Tutorial local để test lại từ đầu.
/// </summary>
public static class TutorialEditorTools
{
    private const string OutputFolder = "Assets/Resources/Tutorial";
    private const string UiPrefabFolder = "Assets/Resources/UI";
    private const string PrefabPath = "Assets/Resources/UI/TutorialOverlay.prefab";
    private const string NameInputPrefabPath = "Assets/Resources/UI/PlayerNameInputPanel.prefab";
    private const string DefaultFontPath = "Assets/Font/DelaGothicOne-Regular SDF.asset";

    [MenuItem("Valkyria/Tutorial/Create Empty Tutorial Sequence")]
    public static void CreateEmptyTutorialSequence()
    {
        Directory.CreateDirectory(OutputFolder);

        string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{OutputFolder}/NewTutorialSequence.asset");
        TutorialSequenceSO seq = ScriptableObject.CreateInstance<TutorialSequenceSO>();
        AssetDatabase.CreateAsset(seq, assetPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.FocusProjectWindow();
        Selection.activeObject = seq;
        EditorGUIUtility.PingObject(seq);
        Debug.Log($"[TutorialEditorTools] Đã tạo TutorialSequenceSO trống tại '{assetPath}'.");
    }

    [MenuItem("Valkyria/Tutorial/Create or Reset TutorialOverlay Prefab")]
    public static void CreateOrResetTutorialOverlayPrefab()
    {
        Directory.CreateDirectory(UiPrefabFolder);

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DefaultFontPath);
        if (font == null) font = TMP_Settings.defaultFontAsset;

        var tempGo = new GameObject("TutorialOverlay");
        try
        {
            var view = tempGo.AddComponent<TutorialOverlayView>();
            view.BuildDefaultHierarchy(font);

            // Đặt kích thước mẫu gọn gàng để dễ nhìn khi mở Prefab Mode (lúc chạy game code sẽ tự căn lại)
            SetPreviewBox(tempGo.transform.Find("HighlightGroup/HLTop") as RectTransform, 0f, 63f, 332f, 6f);
            SetPreviewBox(tempGo.transform.Find("HighlightGroup/HLBottom") as RectTransform, 0f, -63f, 332f, 6f);
            SetPreviewBox(tempGo.transform.Find("HighlightGroup/HLLeft") as RectTransform, -163f, 0f, 6f, 120f);
            SetPreviewBox(tempGo.transform.Find("HighlightGroup/HLRight") as RectTransform, 163f, 0f, 6f, 120f);
            SetPreviewBox(tempGo.transform.Find("HighlightGroup/PointerBadge") as RectTransform, 0f, 110f, 88f, 64f);

            var dimmerGroup = tempGo.transform.Find("DimmerGroup");
            if (dimmerGroup != null) dimmerGroup.gameObject.SetActive(false);

            var waitTmp = tempGo.transform.Find("WaitBanner/WaitText")?.GetComponent<TMP_Text>();
            if (waitTmp != null) waitTmp.text = "Đang chờ thao tác...";

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempGo, PrefabPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.FocusProjectWindow();
            Selection.activeObject = savedPrefab;
            EditorGUIUtility.PingObject(savedPrefab);
            Debug.Log($"[TutorialEditorTools] Đã tạo Prefab '{PrefabPath}'.");
        }
        finally
        {
            Object.DestroyImmediate(tempGo);
        }
    }

    [MenuItem("Valkyria/UI/Create or Reset PlayerNameInputPanel Prefab")]
    public static void CreateOrResetPlayerNameInputPrefab()
    {
        Directory.CreateDirectory(UiPrefabFolder);

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DefaultFontPath);
        if (font == null) font = TMP_Settings.defaultFontAsset;

        var tempGo = new GameObject("PlayerNameInputPanel");
        try
        {
            var view = tempGo.AddComponent<PlayerNameInputView>();
            view.BuildDefaultHierarchy(font);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempGo, NameInputPrefabPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.FocusProjectWindow();
            Selection.activeObject = savedPrefab;
            EditorGUIUtility.PingObject(savedPrefab);
            Debug.Log($"[TutorialEditorTools] Đã tạo Prefab '{NameInputPrefabPath}'.");
        }
        finally
        {
            Object.DestroyImmediate(tempGo);
        }
    }

    [MenuItem("Valkyria/Tutorial/Reset Local Tutorial Progress (PlayerPrefs)")]
    public static void ResetLocalTutorialProgress()
    {
        TutorialService.Instance.ResetLocalProgress();
        Debug.Log("[TutorialEditorTools] Đã xóa tiến độ Tutorial cục bộ trong PlayerPrefs.");
    }

    private static void SetPreviewBox(RectTransform rt, float x, float y, float w, float h)
    {
        if (rt == null) return;
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }
}
#endif
