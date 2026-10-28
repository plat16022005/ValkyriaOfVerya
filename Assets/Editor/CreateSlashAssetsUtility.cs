using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Editor Utility] Công cụ tự động khởi tạo Asset mẫu cho hệ thống Universal Sword Slash:
/// 1. Sinh Texture dải kiếm khí Grayscale chuẩn Nhóm 3 (Tex_UniversalSlash_Mask.png) với Wrap Mode Clamp.
/// 2. Khởi tạo Material URP mẫu (Mat_UniversalSlash_Default.mat) với Shader Valkyria/VFX/UniversalSlashTrail.
/// </summary>
public static class CreateSlashAssetsUtility
{
    private const string TexturePath = "Assets/Image/Tex_UniversalSlash_Mask.png";
    private const string MaterialPath = "Assets/Material/VFX/Mat_UniversalSlash_Default.mat";
    private const string ShaderName = "Valkyria/VFX/UniversalSlashTrail";

    [MenuItem("Tools/Valkyria/VFX/⚡ Generate Universal Slash Assets", false, 10)]
    public static void GenerateAllAssets()
    {
        GenerateSlashMaskTexture();
        GenerateSlashMaterial();
        Debug.Log("✅ [Valkyria VFX] Đã sinh thành công Texture và Material mẫu cho Universal Sword Slash!");
    }

    /// <summary>
    /// Sinh Texture Grayscale theo chuẩn toán học:
    /// - U: 0 (Đuôi mờ dần) -> 1 (Mũi nhọn sắc lẹm).
    /// - V: 0 (Gốc kiếm mờ mềm) -> 1 (Mép lưỡi kiếm sáng bén rực rỡ).
    /// </summary>
    public static void GenerateSlashMaskTexture()
    {
        int width = 512;
        int height = 128;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);

        for (int y = 0; y < height; y++)
        {
            float v = (float)y / (height - 1); // 0 = Base, 1 = Tip
            for (int x = 0; x < width; x++)
            {
                float u = (float)x / (width - 1); // 0 = Old tail, 1 = New head

                // 1. Độ dốc theo trục ngang (U): đuôi mờ dần, đầu bén
                float horizontalGradient = Mathf.Pow(u, 1.3f);

                // 2. Độ dốc theo trục dọc (V): mép trên (mũi kiếm) bén nhọn, mép dưới mềm
                float verticalGradient = Mathf.Pow(v, 2.0f);

                // 3. Đường gân kiếm khí vi mô (subtle speed lines)
                float streaks = 0.85f + 0.15f * Mathf.Sin(v * 25f + u * 10f);

                // 4. Kết hợp tạo độ sáng Grayscale (0 - 1)
                float intensity = Mathf.Clamp01(horizontalGradient * verticalGradient * streaks);

                tex.SetPixel(x, y, new Color(intensity, intensity, intensity, intensity));
            }
        }

        tex.Apply();

        string dir = Path.GetDirectoryName(TexturePath);
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        byte[] pngData = tex.EncodeToPNG();
        File.WriteAllBytes(TexturePath, pngData);
        AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);

        // Cấu hình Texture Importer theo chuẩn Nhóm 3 (Wrap Mode: Clamp)
        TextureImporter importer = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = TextureWrapMode.Clamp; // BẮT BUỘC CLAMP
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
        }

        Object.DestroyImmediate(tex);
    }

    /// <summary>
    /// Khởi tạo Material URP và gán Texture + Shader
    /// </summary>
    public static void GenerateSlashMaterial()
    {
        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError($"❌ Không tìm thấy Shader: {ShaderName}");
            return;
        }

        string dir = Path.GetDirectoryName(MaterialPath);
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }
        else
        {
            mat.shader = shader;
        }

        // Gán Texture mask
        Texture2D maskTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (maskTex != null)
        {
            mat.SetTexture("_MainTex", maskTex);
        }

        // Cấu hình màu HDR mặc định (Xanh ngọc băng / Lôi điện rực rỡ)
        mat.SetColor("_BaseColor", new Color(0.1f, 0.75f, 1.2f, 1.0f));
        mat.SetColor("_CoreColor", new Color(2.0f, 2.0f, 2.0f, 1.0f));
        mat.SetFloat("_CoreSharpness", 2.8f);
        mat.SetFloat("_EmissionBoost", 1.8f);

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
    }
}
