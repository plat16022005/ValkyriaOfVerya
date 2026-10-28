using UnityEngine;
using UnityEngine.UI;
using UnityEditor;

public static class CreateActionButtonBorderUtility
{
    private const string NormalAttackSpritePath = "Assets/Image/UI/ui_thin_border_ring-Photoroom.png";
    private const string ActiveSkillSpritePath = "Assets/Image/UI/ui_thin_border_ring-Photoroom.png";
    private const string FallbackCardFramePath = "Assets/Image/UI/ActionBar_Card_Frame_Hollow.png";
    private const string ActionIconPath = "Assets/Image/UI/Biểu tượng ngôi sao ma thuật trắng.png";

    [MenuItem("Tools/Valkyria/UI/🔘 Tạo Nút Hành Động Toggle (Action Button Toggle)", false, 0)]
    public static void CreateToggleActionButtonMenu()
    {
        CreateToggleActionButton("Btn_ActionButton_Toggle");
    }

    [MenuItem("GameObject/UI/Valkyria/🔘 Action Button Toggle (Nút Hành Động)", false, 0)]
    public static void CreateToggleActionButtonContext(MenuCommand menuCommand)
    {
        CreateToggleActionButton("Btn_ActionButton_Toggle", menuCommand.context as GameObject);
    }

    [MenuItem("Tools/Valkyria/UI/1. Tạo Nút Đánh Thường (Normal Attack Button)", false, 10)]
    public static void CreateNormalAttackButton()
    {
        CreateActionButton(CombatActionButtonType.NormalAttack, "Btn_NormalAttack");
    }

    [MenuItem("Tools/Valkyria/UI/2. Tạo Nút Active Skill (Active Skill Button)", false, 11)]
    public static void CreateActiveSkillButton()
    {
        CreateActionButton(CombatActionButtonType.ActiveSkill, "Btn_ActiveSkill");
    }

    [MenuItem("GameObject/UI/Valkyria/Action Button - Đánh Thường (Normal Attack)", false, 10)]
    public static void CreateNormalAttackButtonContext(MenuCommand menuCommand)
    {
        CreateActionButton(CombatActionButtonType.NormalAttack, "Btn_NormalAttack", menuCommand.context as GameObject);
    }

    [MenuItem("GameObject/UI/Valkyria/Action Button - Active Skill", false, 11)]
    public static void CreateActiveSkillButtonContext(MenuCommand menuCommand)
    {
        CreateActionButton(CombatActionButtonType.ActiveSkill, "Btn_ActiveSkill", menuCommand.context as GameObject);
    }

    public static GameObject CreateToggleActionButton(string defaultName, GameObject contextParent = null)
    {
        Transform parentTransform = GetCanvasParent(contextParent);

        // 1. Tạo Root Button GameObject
        GameObject buttonGo = new GameObject(defaultName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(ActionButton));
        GameObjectUtility.SetParentAndAlign(buttonGo, parentTransform.gameObject);
        Undo.RegisterCreatedObjectUndo(buttonGo, "Create " + defaultName);

        RectTransform buttonRt = buttonGo.GetComponent<RectTransform>();
        buttonRt.sizeDelta = new Vector2(120f, 120f);

        Image baseImage = buttonGo.GetComponent<Image>();
        baseImage.color = new Color(0.12f, 0.14f, 0.18f, 0.95f);

        // 2. Tạo Icon bên trong
        GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        GameObjectUtility.SetParentAndAlign(iconGo, buttonGo);
        RectTransform iconRt = iconGo.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0.22f, 0.22f);
        iconRt.anchorMax = new Vector2(0.78f, 0.78f);
        iconRt.offsetMin = Vector2.zero;
        iconRt.offsetMax = Vector2.zero;
        Image iconImage = iconGo.GetComponent<Image>();
        iconImage.raycastTarget = false;
        iconImage.color = new Color(1f, 1f, 1f, 0.9f);

        Sprite starIcon = AssetDatabase.LoadAssetAtPath<Sprite>(ActionIconPath);
        if (starIcon != null)
        {
            iconImage.sprite = starIcon;
        }

        // 3. Tạo Text nhãn bên trong nút
        GameObject textGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI));
        GameObjectUtility.SetParentAndAlign(textGo, buttonGo);
        RectTransform textRt = textGo.GetComponent<RectTransform>();
        textRt.anchorMin = new Vector2(0f, 0.04f);
        textRt.anchorMax = new Vector2(1f, 0.28f);
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;
        TMPro.TextMeshProUGUI tmpText = textGo.GetComponent<TMPro.TextMeshProUGUI>();
        tmpText.text = "Action";
        tmpText.alignment = TMPro.TextAlignmentOptions.Center;
        tmpText.fontSize = 18f;
        tmpText.color = Color.white;
        tmpText.raycastTarget = false;

        // 4. Cấu hình ActionButton
        ActionButton actionBtn = buttonGo.GetComponent<ActionButton>();
        actionBtn.EnsureReferences();

        Selection.activeGameObject = buttonGo;
        Debug.Log($"🎉 [Valkyria UI] Đã tạo thành công Nút Hành Động Toggle: 【{defaultName}】! (Nhấn vào là ON chuyển vàng + viền chạy sáng, nhấn lại là OFF chuyển lại như cũ)");
        return buttonGo;
    }

    private static Transform GetCanvasParent(GameObject contextParent)
    {
        Transform parentTransform = null;
        if (contextParent != null)
        {
            parentTransform = contextParent.transform;
        }
        else if (Selection.activeTransform != null)
        {
            parentTransform = Selection.activeTransform;
        }

        if (parentTransform == null)
        {
            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                parentTransform = canvas.transform;
            }
            else
            {
                parentTransform = canvas.transform;
            }
        }

        return parentTransform;
    }

    private static void CreateActionButton(CombatActionButtonType type, string defaultName, GameObject contextParent = null)
    {
        Transform parentTransform = GetCanvasParent(contextParent);

        // 2. Tạo Root Button GameObject
        GameObject buttonGo = new GameObject(defaultName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        GameObjectUtility.SetParentAndAlign(buttonGo, parentTransform.gameObject);
        Undo.RegisterCreatedObjectUndo(buttonGo, "Create " + defaultName);

        RectTransform buttonRt = buttonGo.GetComponent<RectTransform>();
        buttonRt.sizeDelta = new Vector2(120f, 120f);

        Image baseImage = buttonGo.GetComponent<Image>();
        baseImage.color = new Color(0.12f, 0.12f, 0.15f, 0.9f);

        // 3. Tạo Icon rỗng bên trong
        GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        GameObjectUtility.SetParentAndAlign(iconGo, buttonGo);
        RectTransform iconRt = iconGo.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0.18f, 0.18f);
        iconRt.anchorMax = new Vector2(0.82f, 0.82f);
        iconRt.offsetMin = Vector2.zero;
        iconRt.offsetMax = Vector2.zero;
        Image iconImage = iconGo.GetComponent<Image>();
        iconImage.raycastTarget = false;
        iconImage.color = Color.white;

        // 4. Tạo Viền Tròn (Border)
        GameObject borderGo = new GameObject("Border_Circle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ActionButtonBorderUI));
        GameObjectUtility.SetParentAndAlign(borderGo, buttonGo);
        RectTransform borderRt = borderGo.GetComponent<RectTransform>();
        borderRt.anchorMin = Vector2.zero;
        borderRt.anchorMax = Vector2.one;
        borderRt.offsetMin = new Vector2(-6f, -6f);
        borderRt.offsetMax = new Vector2(6f, 6f);

        Image borderImage = borderGo.GetComponent<Image>();
        borderImage.raycastTarget = false;

        string spritePath = type == CombatActionButtonType.NormalAttack ? NormalAttackSpritePath : ActiveSkillSpritePath;
        Sprite borderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (borderSprite != null)
        {
            borderImage.sprite = borderSprite;
        }

        ActionButtonBorderUI borderUI = borderGo.GetComponent<ActionButtonBorderUI>();
        borderUI.SetButtonType(type);

        Selection.activeGameObject = buttonGo;
        Debug.Log($"✅ [Valkyria UI] Đã tạo thành công Nút tròn: 【{defaultName}】 (Type: {type})");
    }
}
