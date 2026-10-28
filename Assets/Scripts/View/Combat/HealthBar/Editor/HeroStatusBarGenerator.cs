#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [Editor Tool] Tự động khởi tạo cây phân cấp UI Thanh Máu + Nộ Khí (Health & Rage Bar) 
/// chuẩn thiết kế Anime RPG chỉ với 1 cú click chuột trong Unity Editor.
/// </summary>
public static class HeroStatusBarGenerator
{
    private const string MENU_OVERHEAD_BAR = "GameObject/UI/Valkyria/Overhead Health & Rage Bar (World Space)";
    private const string MENU_CONTEXT_BAR = "CONTEXT/HeroCombatController/➕ Thêm Thanh Máu & Nộ (Overhead Bar)";

    [MenuItem(MENU_OVERHEAD_BAR, false, 10)]
    public static void CreateOverheadBarMenu(MenuCommand menuCommand)
    {
        GameObject parentGo = menuCommand.context as GameObject;
        CreateStatusBarHierarchy(parentGo);
    }

    [MenuItem(MENU_CONTEXT_BAR)]
    public static void CreateOverheadBarContext(MenuCommand menuCommand)
    {
        HeroCombatController controller = menuCommand.context as HeroCombatController;
        if (controller != null)
        {
            CreateStatusBarHierarchy(controller.gameObject);
        }
    }

    public static GameObject CreateStatusBarHierarchy(GameObject parent)
    {
        Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        Sprite customBarSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/White.png");
        Sprite customCoverSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/UI/HealthMana_Cover.png");

        Sprite fillSprite = customBarSprite != null ? customBarSprite : uiSprite;
        Sprite bgSprite = customCoverSprite != null ? customCoverSprite : fillSprite;
        Material alwaysOnTopMat = GetOrCreateAlwaysOnTopMaterial();

        // 1. Tạo Root Canvas (World Space)
        GameObject rootGo = new GameObject("StatusBar_Canvas");
        if (parent != null)
        {
            GameObjectUtility.SetParentAndAlign(rootGo, parent);
            rootGo.transform.localPosition = new Vector3(0f, 2.1f, 0f); // Cao hơn đầu nhân vật
        }

        Undo.RegisterCreatedObjectUndo(rootGo, "Create Status Bar UI");

        Canvas canvas = rootGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 500; // Cao hơn các đối tượng mesh 3D thông thường

        CanvasScaler scaler = rootGo.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 100;

        rootGo.AddComponent<GraphicRaycaster>();
        CanvasGroup rootGroup = rootGo.AddComponent<CanvasGroup>();
        rootGroup.blocksRaycasts = false; // Tránh cản trở click chọn mục tiêu chiến đấu

        RectTransform rootRect = rootGo.GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(140f, 24f);
        rootRect.localScale = new Vector3(0.01f, 0.01f, 0.01f); // Tỉ lệ World Space chuẩn 1.4m

        HeroStatusBarView view = rootGo.AddComponent<HeroStatusBarView>();

        // 2. Container Thanh Máu (HP Bar) - Mỏng và thanh thoát (Height: 10px)
        GameObject hpContainer = CreateRectObject("HpBar_Container", rootGo.transform, new Vector2(0, 3f), new Vector2(130f, 10f));

        // 2.1 HP Background
        Image hpBg = CreateImageObject("Background", hpContainer.transform, bgSprite, new Color(0.12f, 0.12f, 0.12f, 0.95f), alwaysOnTopMat);
        SetStretch(hpBg.rectTransform);

        // 2.2 HP Ghost Fill (Vệt máu trễ)
        Image hpGhost = CreateImageObject("GhostFill", hpContainer.transform, fillSprite, new Color(0.95f, 0.35f, 0.25f, 0.9f), alwaysOnTopMat);
        SetStretch(hpGhost.rectTransform);
        ConfigureFilledImage(hpGhost);

        // 2.3 HP Main Fill (Máu xanh lá ngọc hiện tại)
        Image hpMain = CreateImageObject("MainFill", hpContainer.transform, fillSprite, new Color(0.2f, 0.88f, 0.42f, 1f), alwaysOnTopMat);
        SetStretch(hpMain.rectTransform);
        ConfigureFilledImage(hpMain);

        // 2.4 Shield Fill (Giáp ảo xanh băng - Tùy chọn)
        Image shield = CreateImageObject("ShieldFill", hpContainer.transform, fillSprite, new Color(0.25f, 0.75f, 1f, 0.85f), alwaysOnTopMat);
        SetStretch(shield.rectTransform);
        ConfigureFilledImage(shield);
        shield.fillAmount = 0f;
        shield.gameObject.SetActive(false);

        // 3. Container Thanh Nộ (Rage Bar) - Nhỏ và mảnh mai ngay bên dưới (Height: 4.5px)
        GameObject rageContainer = CreateRectObject("RageBar_Container", rootGo.transform, new Vector2(0, -5f), new Vector2(130f, 4.5f));

        // 3.1 Rage Background
        Image rageBg = CreateImageObject("Background", rageContainer.transform, bgSprite, new Color(0.12f, 0.1f, 0.06f, 0.95f), alwaysOnTopMat);
        SetStretch(rageBg.rectTransform);

        // 3.2 Rage Main Fill (Màu Vàng Cam Ánh Kim)
        Image rageMain = CreateImageObject("MainFill", rageContainer.transform, fillSprite, new Color(1f, 0.78f, 0.12f, 1f), alwaysOnTopMat);
        SetStretch(rageMain.rectTransform);
        ConfigureFilledImage(rageMain);
        rageMain.fillAmount = 0f;

        // 3.3 Rage Ready Glow (Hào quang bừng sáng khi Rage >= 100)
        GameObject glowGo = new GameObject("ReadyGlow");
        glowGo.transform.SetParent(rageContainer.transform, false);
        RectTransform glowRect = glowGo.AddComponent<RectTransform>();
        SetStretch(glowRect);
        glowRect.sizeDelta = new Vector2(4, 4); // Viền hào quang bao quanh thanh nộ
        Image glowImg = glowGo.AddComponent<Image>();
        glowImg.sprite = fillSprite;
        glowImg.material = alwaysOnTopMat;
        glowImg.type = Image.Type.Sliced;
        glowImg.color = new Color(1f, 0.95f, 0.4f, 0.9f);
        glowGo.AddComponent<CanvasGroup>();
        glowGo.SetActive(false);

        // 4. Liên kết Serialized Properties vào HeroStatusBarView
        SerializedObject so = new SerializedObject(view);
        if (parent != null)
        {
            HeroCombatController controller = parent.GetComponent<HeroCombatController>();
            if (controller != null)
            {
                so.FindProperty("combatController").objectReferenceValue = controller;
            }
        }
        so.FindProperty("hpFillImage").objectReferenceValue = hpMain;
        so.FindProperty("hpGhostFillImage").objectReferenceValue = hpGhost;
        so.FindProperty("shieldFillImage").objectReferenceValue = shield;
        so.FindProperty("rageFillImage").objectReferenceValue = rageMain;
        so.FindProperty("rageReadyGlow").objectReferenceValue = glowGo;
        so.FindProperty("customAlwaysOnTopMaterial").objectReferenceValue = alwaysOnTopMat;
        so.FindProperty("alwaysOnTop").boolValue = true;
        so.FindProperty("sortingOrder").intValue = 500;
        so.ApplyModifiedProperties();

        Selection.activeGameObject = rootGo;
        return rootGo;
    }

    private static Material GetOrCreateAlwaysOnTopMaterial()
    {
        string matPath = "Assets/Shaders/UI/M_UI_AlwaysOnTop.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            Shader shader = Shader.Find("UI/AlwaysOnTop");
            if (shader != null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
                AssetDatabase.SaveAssets();
            }
        }
        return mat;
    }

    private static GameObject CreateRectObject(string name, Transform parent, Vector2 anchoredPos, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        return go;
    }

    private static Image CreateImageObject(string name, Transform parent, Sprite sprite, Color color, Material mat = null)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        Image img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = color;
        if (mat != null) img.material = mat;
        return img;
    }

    private static void ConfigureFilledImage(Image img)
    {
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)Image.OriginHorizontal.Left;
        img.fillAmount = 1f;
    }

    private static void SetStretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
#endif
