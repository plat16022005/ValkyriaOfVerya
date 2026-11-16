using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor shortcut giúp mở nhanh hoặc tạo mới ScriptableObject GachaUiSpriteConfig
/// từ menu Tools -> Valkyria -> UI.
/// </summary>
public static class GachaUiSpriteConfigUtility
{
    private const string ASSET_PATH = "Assets/Resources/Configs/GachaUiSpriteConfig.asset";

    [MenuItem("Tools/Valkyria/UI/Open or Create Gacha UI Sprite Config")]
    public static void OpenOrCreateGachaUiSpriteConfig()
    {
        GachaUiSpriteConfig config = AssetDatabase.LoadAssetAtPath<GachaUiSpriteConfig>(ASSET_PATH);
        if (config == null)
        {
            EnsureFolderExists("Assets/Resources/Configs");
            config = ScriptableObject.CreateInstance<GachaUiSpriteConfig>();
            config.AutoPopulateSprites();
            AssetDatabase.CreateAsset(config, ASSET_PATH);
            AssetDatabase.SaveAssets();
            Debug.Log($"[GachaUiSpriteConfigUtility] Đã tạo mới {ASSET_PATH} và tự động gán sprite mặc định.");
        }
        else
        {
            config.AutoPopulateSprites();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            Debug.Log($"[GachaUiSpriteConfigUtility] Đã mở config sẵn có tại {ASSET_PATH}.");
        }

        EditorUtility.FocusProjectWindow();
        Selection.activeObject = config;
        EditorGUIUtility.PingObject(config);
    }

    private static void EnsureFolderExists(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;

        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}

