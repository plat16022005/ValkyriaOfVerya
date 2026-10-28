using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Editor Utility] Tự động tạo Sprite Card chứa Avatar nhân vật cho Action Bar (Timeline / Thứ tự lượt).
/// <para>
/// 1. Sinh các Sprite 9-Slice vector chuẩn toán học (SDF Anti-Aliasing):
///    - ActionBar_Card_ThinBorder.png (Card nền kính tối + Viền mỏng sắc sảo)
///    - ActionBar_Card_Frame_Hollow.png (Khung viền mỏng rỗng ruột để lồng đè lên Avatar)
///    - ActionBar_Card_Square_SciFi.png (Card vuông phong cách Anime Sci-Fi hiện đại)
/// 2. Tự động cấu hình Sprite 9-slice border (border = 32, 32, 32, 32) giúp co giãn mọi kích cỡ trong RectTransform mà không bị méo viền.
/// 3. Chuyển đổi và xử lý các bản vẽ Rendered AI sang Sprite PNG trong suốt.
/// </para>
/// </summary>
public static class CreateActionBarAvatarCardUtility
{
    private static string UIDirectory => Path.Combine(Application.dataPath, "Image/UI");
    private const string ArtifactDir = "C:/Users/HP/.gemini/antigravity-ide/brain/5f17a39f-3d9b-4c30-bc5b-30fff8b2c9ac";

    [InitializeOnLoadMethod]
    private static void AutoGenerateOnLoad()
    {
        string testFile = Path.Combine(UIDirectory, "ActionBar_Card_Ally.png");
        if (!File.Exists(testFile))
        {
            GenerateAllActionBarCardSprites();
        }
    }

    [MenuItem("Tools/Valkyria/UI/🎴 Sinh Sprite Card Avatar Action Bar (Ally & Enemy)", false, 20)]
    public static void GenerateAllActionBarCardSprites()
    {
        EnsureDirectory();

        // ── 1. PHÂN HỆ PHE TA (ALLY) ───────────────────────────────────
        // Card nền kính lam + viền mỏng ánh xanh cyan
        GenerateProceduralCard(
            fileName: "ActionBar_Card_Ally.png",
            width: 256,
            height: 256,
            cornerRadius: 28f,
            borderWidth: 2.5f,
            borderColor: new Color(0.35f, 0.78f, 1.0f, 1f),       // Cyan neon thanh thoát
            innerColor: new Color(0.06f, 0.10f, 0.16f, 0.85f),     // Kính tối ánh lam sâu
            border9Slice: new Vector4(36, 36, 36, 36)
        );

        // Khung viền mỏng rỗng Phe Ta (Hollow)
        GenerateProceduralCard(
            fileName: "ActionBar_Card_Ally_Hollow.png",
            width: 256,
            height: 256,
            cornerRadius: 28f,
            borderWidth: 2.5f,
            borderColor: new Color(0.45f, 0.85f, 1.0f, 1f),
            innerColor: Color.clear,
            border9Slice: new Vector4(36, 36, 36, 36)
        );

        // ── 2. PHÂN HỆ KẺ ĐỊCH (ENEMY) ──────────────────────────────────
        // Card nền kính thẫm + viền mỏng ánh đỏ crimson / huyết sắc
        GenerateProceduralCard(
            fileName: "ActionBar_Card_Enemy.png",
            width: 256,
            height: 256,
            cornerRadius: 28f,
            borderWidth: 2.5f,
            borderColor: new Color(1.0f, 0.28f, 0.32f, 1f),       // Đỏ crimson sắc bén
            innerColor: new Color(0.16f, 0.06f, 0.08f, 0.85f),     // Kính tối ánh đỏ huyết
            border9Slice: new Vector4(36, 36, 36, 36)
        );

        // Khung viền mỏng rỗng Kẻ Địch (Hollow)
        GenerateProceduralCard(
            fileName: "ActionBar_Card_Enemy_Hollow.png",
            width: 256,
            height: 256,
            cornerRadius: 28f,
            borderWidth: 2.5f,
            borderColor: new Color(1.0f, 0.32f, 0.38f, 1f),
            innerColor: Color.clear,
            border9Slice: new Vector4(36, 36, 36, 36)
        );

        // ── 3. CARD MẶC ĐỊNH / TRUNG TÍNH (NEUTRAL / METALLIC) ─────────
        GenerateProceduralCard(
            fileName: "ActionBar_Card_ThinBorder.png",
            width: 256,
            height: 256,
            cornerRadius: 28f,
            borderWidth: 2.5f,
            borderColor: new Color(0.82f, 0.90f, 0.98f, 1f),       // Bạc kim loại
            innerColor: new Color(0.08f, 0.10f, 0.14f, 0.82f),      // Kính tối trung tính
            border9Slice: new Vector4(36, 36, 36, 36)
        );

        GenerateProceduralCard(
            fileName: "ActionBar_Card_Frame_Hollow.png",
            width: 256,
            height: 256,
            cornerRadius: 28f,
            borderWidth: 2.5f,
            borderColor: new Color(0.85f, 0.92f, 1f, 1f),
            innerColor: Color.clear,
            border9Slice: new Vector4(36, 36, 36, 36)
        );

        GenerateTechCard(
            fileName: "ActionBar_Card_Tech_Frame.png",
            width: 256,
            height: 256,
            borderWidth: 2.0f,
            borderColor: new Color(0.35f, 0.75f, 1.0f, 1f),
            innerColor: new Color(0.07f, 0.09f, 0.13f, 0.85f),
            border9Slice: new Vector4(36, 36, 36, 36)
        );

        // ── 4. XỬ LÝ ẢNH RENDER AI THÀNH SPRITE PNG TRONG SUỐT ───────────
        ProcessArtifactRenders();

        AssetDatabase.Refresh();
        Debug.Log("✅ [Valkyria UI] Đã sinh thành công bộ Sprite Card Avatar Ally & Enemy cho Action Bar!");
    }

    private static void EnsureDirectory()
    {
        if (!Directory.Exists(UIDirectory))
        {
            Directory.CreateDirectory(UIDirectory);
        }
    }

    /// <summary>
    /// Thuật toán SDF (Signed Distance Field) tạo hình chữ nhật bo góc với viền mỏng khử răng cưa chuẩn pixel.
    /// </summary>
    private static void GenerateProceduralCard(
        string fileName, 
        int width, 
        int height, 
        float cornerRadius, 
        float borderWidth, 
        Color borderColor, 
        Color innerColor, 
        Vector4 border9Slice)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        float halfW = width * 0.5f - 4f; // Margin 4px tránh tràn biên
        float halfH = height * 0.5f - 4f;
        Vector2 center = new Vector2(width * 0.5f, height * 0.5f);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // Vector khoảng cách từ tâm
                Vector2 p = new Vector2(Mathf.Abs(x - center.x), Mathf.Abs(y - center.y));
                Vector2 q = p - new Vector2(halfW - cornerRadius, halfH - cornerRadius);
                float dist = Mathf.Max(q.x, q.y) > 0f 
                    ? new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude - cornerRadius 
                    : Mathf.Max(q.x, q.y) - cornerRadius;

                // dist < 0: Bên trong card
                // dist > 0: Bên ngoài card
                // dist nằm giữa [-borderWidth, 0]: Viền mỏng
                if (dist > 1.0f)
                {
                    tex.SetPixel(x, y, Color.clear);
                }
                else
                {
                    // Khử răng cưa mép ngoài (Outer Anti-Aliasing)
                    float outerAlpha = Mathf.Clamp01(0.5f - dist);

                    if (dist >= -borderWidth)
                    {
                        // Điểm nằm trên viền
                        float innerAlpha = Mathf.Clamp01((dist + borderWidth) + 0.5f);
                        Color c = Color.Lerp(innerColor, borderColor, innerAlpha);
                        c.a *= outerAlpha;
                        tex.SetPixel(x, y, c);
                    }
                    else
                    {
                        // Điểm nằm trong lòng card
                        Color c = innerColor;
                        c.a *= outerAlpha;
                        tex.SetPixel(x, y, c);
                    }
                }
            }
        }

        tex.Apply();
        SaveAndImportSprite(tex, Path.Combine(UIDirectory, fileName), border9Slice);
        Object.DestroyImmediate(tex);
    }

    /// <summary>
    /// Sinh Card góc vát (Chamfered Corner) phong cách Sci-Fi Turn Queue với viền mỏng sắc bén.
    /// </summary>
    private static void GenerateTechCard(
        string fileName, 
        int width, 
        int height, 
        float borderWidth, 
        Color borderColor, 
        Color innerColor, 
        Vector4 border9Slice)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        float halfW = width * 0.5f - 4f;
        float halfH = height * 0.5f - 4f;
        float chamfer = 22f; // Độ dài vát góc
        Vector2 center = new Vector2(width * 0.5f, height * 0.5f);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float dx = Mathf.Abs(x - center.x);
                float dy = Mathf.Abs(y - center.y);

                // Kiểm tra hộp chữ nhật và đường chéo góc vát
                float boxDist = Mathf.Max(dx - halfW, dy - halfH);
                float chamferDist = (dx + dy) - (halfW + halfH - chamfer);
                float dist = Mathf.Max(boxDist, chamferDist * 0.7071f);

                if (dist > 1.0f)
                {
                    tex.SetPixel(x, y, Color.clear);
                }
                else
                {
                    float outerAlpha = Mathf.Clamp01(0.5f - dist);

                    if (dist >= -borderWidth)
                    {
                        float innerAlpha = Mathf.Clamp01((dist + borderWidth) + 0.5f);
                        Color c = Color.Lerp(innerColor, borderColor, innerAlpha);
                        c.a *= outerAlpha;
                        tex.SetPixel(x, y, c);
                    }
                    else
                    {
                        Color c = innerColor;
                        c.a *= outerAlpha;
                        tex.SetPixel(x, y, c);
                    }
                }
            }
        }

        tex.Apply();
        SaveAndImportSprite(tex, Path.Combine(UIDirectory, fileName), border9Slice);
        Object.DestroyImmediate(tex);
    }

    /// <summary>
    /// Xử lý các ảnh Render từ AI: Tự động tách nền đen thành suốt và xuất thành Sprite PNG.
    /// </summary>
    private static void ProcessArtifactRenders()
    {
        if (!Directory.Exists(ArtifactDir)) return;

        string[] jpgFiles = Directory.GetFiles(ArtifactDir, "*.jpg");
        foreach (var file in jpgFiles)
        {
            string name = Path.GetFileNameWithoutExtension(file).ToLower();
            if (!name.Contains("action_bar")) continue;

            byte[] data = File.ReadAllBytes(file);
            Texture2D srcTex = new Texture2D(2, 2);
            if (!srcTex.LoadImage(data))
            {
                Object.DestroyImmediate(srcTex);
                continue;
            }

            int w = srcTex.width;
            int h = srcTex.height;
            Texture2D outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);

            Color[] pixels = srcTex.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color c = pixels[i];
                float lum = Mathf.Max(c.r, Mathf.Max(c.g, c.b));

                // Nền đen ngoài rìa (lum thấp): chuyển sang trong suốt mượt mà
                if (lum < 0.05f)
                {
                    pixels[i] = Color.clear;
                }
                else if (lum < 0.15f)
                {
                    float a = Mathf.InverseLerp(0.05f, 0.15f, lum);
                    pixels[i] = new Color(c.r, c.g, c.b, a);
                }
            }

            outTex.SetPixels(pixels);
            outTex.Apply();

            string targetName;
            if (name.Contains("ally")) targetName = "ActionBar_Card_Ally_Rendered.png";
            else if (name.Contains("enemy")) targetName = "ActionBar_Card_Enemy_Rendered.png";
            else if (name.Contains("portrait")) targetName = "ActionBar_Card_Portrait_Rendered.png";
            else if (name.Contains("square")) targetName = "ActionBar_Card_Square_Rendered.png";
            else targetName = "ActionBar_Card_Frame_Rendered.png";

            string targetPath = Path.Combine(UIDirectory, targetName);
            SaveAndImportSprite(outTex, targetPath, new Vector4(36, 36, 36, 36));

            Object.DestroyImmediate(srcTex);
            Object.DestroyImmediate(outTex);
            Debug.Log($"🖼️ [Valkyria UI] Đã chuyển đổi thành công Sprite Render: {targetName}");
        }
    }

    private static void SaveAndImportSprite(Texture2D tex, string fullPath, Vector4 border9Slice)
    {
        byte[] pngData = tex.EncodeToPNG();
        File.WriteAllBytes(fullPath, pngData);

        string normFullPath = fullPath.Replace("\\", "/");
        string dataPath = Application.dataPath.Replace("\\", "/");
        string relativePath = normFullPath;
        if (normFullPath.StartsWith(dataPath, System.StringComparison.OrdinalIgnoreCase))
        {
            relativePath = "Assets" + normFullPath.Substring(dataPath.Length);
        }

        AssetDatabase.ImportAsset(relativePath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(relativePath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.spriteBorder = border9Slice;
            importer.SaveAndReimport();
        }
    }
}
