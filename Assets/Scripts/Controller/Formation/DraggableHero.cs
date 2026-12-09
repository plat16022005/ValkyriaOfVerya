using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối hành vi kéo thả (Drag & Drop) một Tướng trong giao diện Xếp Đội Hình 3x3.
/// <para>
/// - Tự động hỗ trợ Unity 6 New Input System lẫn Input cũ.
/// - Nhấc bổng tướng lên khỏi mặt đất khi cầm vào (Lift Offset).
/// - Di chuyển mượt mà theo con trỏ chuột/chạm tay trên mặt phẳng sàn 3D.
/// - Thả vào ô để hít vào tâm ô hoặc trượt mượt mà về vị trí cũ nếu hủy kéo.
/// </para>
/// </summary>
[RequireComponent(typeof(Collider))]
public class DraggableHero : MonoBehaviour
{
    [Header("── Dữ Liệu Tướng ─────────────────────────")]
    [Tooltip("Dữ liệu chỉ số của Tướng")]
    [SerializeField] private HeroStats heroStats;

    [Header("── Cấu Hình Kéo Thả ─────────────────────")]
    [Tooltip("Độ cao nhấc lên khi người chơi kéo tướng (tạo cảm giác nhấc bổng)")]
    [SerializeField] private float liftHeight = 0.4f;

    [Tooltip("Tốc độ bám theo con trỏ chuột")]
    [SerializeField] private float followSpeed = 20f;

    [Tooltip("Thời gian trượt mượt mà (Lerp) khi hít vào ô hoặc về chỗ cũ")]
    [SerializeField] private float snapDuration = 0.18f;

    [Header("── Hiệu Ứng Bóng Mờ Khi Kéo (Ghost Effect) ──")]
    [Tooltip("Bật/tắt hiệu ứng biến thành bóng mờ trong suốt khi kéo di chuyển")]
    [SerializeField] private bool enableGhostEffect = true;

    [Tooltip("Độ trong suốt khi kéo rê (0 = vô hình, 1 = đặc)")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float ghostAlpha = 0.45f;

    [Tooltip("Tùy chọn: Gán shader bóng mờ riêng nếu muốn (mặc định tự động nhận diện)")]
    [SerializeField] private Shader customGhostShader;

    [Header("── Cho Phép Kéo Thả (State) ──────────────────────")]
    [Tooltip("Bật/tắt cho phép kéo thả nhân vật. Sẽ tự động bị vô hiệu hóa khi bước vào trận chiến.")]
    [SerializeField] private bool canDrag = true;

    public HeroStats HeroStats
    {
        get => heroStats;
        set => heroStats = value;
    }

    public bool CanDrag
    {
        get => canDrag;
        set
        {
            canDrag = value;
            if (!canDrag && (IsDragging || CurrentlyDraggedHero == this))
            {
                CancelDrag();
            }
        }
    }

    public string HeroId => heroStats != null ? heroStats.HeroId : name;
    public FormationSlotView CurrentSlot { get; set; }
    public Vector3 DefaultBenchPosition { get; set; }
    public bool IsDragging { get; private set; }

    /// <summary>
    /// Tướng duy nhất đang được kéo trên toàn bộ lưới (quản lý tập trung chống tranh chấp).
    /// </summary>
    public static DraggableHero CurrentlyDraggedHero { get; private set; }
    private static int lastInputFrame = -1;

    private Camera mainCamera;
    private FormationGridController gridController;
    private Collider heroCollider;
    private Coroutine currentMoveCoroutine;
    private float groundY;
    private Vector3 dragStartPos;

    private void Awake()
    {
        heroCollider = GetComponent<Collider>();
        if (heroCollider == null)
        {
            // Tự động bổ sung CapsuleCollider nếu model chưa có collider
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.height = 1.8f;
            col.radius = 0.4f;
            col.center = new Vector3(0, 0.9f, 0);
            heroCollider = col;
        }

        DefaultBenchPosition = transform.position;
        groundY = transform.position.y;
    }

    private void Start()
    {
        mainCamera = Camera.main;
        gridController = FindAnyObjectByType<FormationGridController>();
    }

    private void OnDisable()
    {
        CancelDrag();
    }

    /// <summary>
    /// Hủy bỏ toàn bộ trạng thái kéo thả ngay lập tức, khôi phục Collider, Material và dọn dẹp các hiệu ứng ô.
    /// </summary>
    public void CancelDrag(bool returnToPrevious = false)
    {
        bool wasDragging = IsDragging || CurrentlyDraggedHero == this;
        IsDragging = false;
        if (CurrentlyDraggedHero == this)
        {
            CurrentlyDraggedHero = null;
        }

        if (heroCollider != null)
        {
            heroCollider.enabled = true;
        }

        if (enableGhostEffect)
        {
            SetGhostMode(false);
        }

        if (currentMoveCoroutine != null)
        {
            StopCoroutine(currentMoveCoroutine);
            currentMoveCoroutine = null;
        }

        if (wasDragging && gridController != null)
        {
            gridController.ClearAllSlotBlocked();
            gridController.ClearAllSlotHovers();
        }

        if (returnToPrevious && wasDragging)
        {
            ReturnToPreviousPosition(false);
        }
    }

    /// <summary>
    /// Kiểm tra xem nhân vật hoặc bối cảnh hiện tại có đang trong pha chiến đấu hay không.
    /// </summary>
    private bool IsCombatActive()
    {
        // 1. Kiểm tra CombatBattleController toàn cục
        if (CombatBattleController.IsBattleActive)
        {
            return true;
        }

        // 2. Kiểm tra nếu chính nhân vật này đang có HeroCombatController tham chiến
        var combatCtrl = GetComponent<HeroCombatController>();
        if (combatCtrl != null && combatCtrl.IsInCombat)
        {
            return true;
        }

        return false;
    }

    private float dragStartTime;

    private void Update()
    {
        // 1. Nếu bị vô hiệu hóa kéo thả hoặc đang trong trận chiến -> cấm thao tác
        if (!canDrag || IsCombatActive())
        {
            if (CurrentlyDraggedHero == this)
            {
                CancelDrag();
            }
            return;
        }

        // 2. Chỉ cho phép kéo thả khi tồn tại FormationGridController (màn xếp đội hình 3x3)
        if (gridController == null)
        {
            gridController = FindAnyObjectByType<FormationGridController>();
            if (gridController == null)
            {
                if (CurrentlyDraggedHero == this)
                {
                    CancelDrag();
                }
                return;
            }
        }

        if (mainCamera == null || !mainCamera.isActiveAndEnabled)
        {
            mainCamera = Camera.main;
            if (mainCamera == null) return;
        }

        // 3. Nếu ĐANG CÓ TƯỚNG ĐƯỢC KÉO:
        if (CurrentlyDraggedHero != null)
        {
            // Chỉ tướng đang kéo mới bám theo con trỏ và nhận sự kiện nhả chuột
            if (CurrentlyDraggedHero == this)
            {
                FollowPointer();

                if (IsPointerUp())
                {
                    EndDrag();
                }
            }
            return;
        }

        // 4. Nếu CHƯA CÓ TƯỚNG NÀO ĐƯỢC KÉO:
        // Đảm bảo chỉ 1 lần quét input duy nhất trong frame này cho toàn bộ các Hero
        if (Time.frameCount != lastInputFrame && IsPointerDown())
        {
            lastInputFrame = Time.frameCount;

            DraggableHero targetHero = FindHeroUnderPointer();
            if (targetHero != null && FormationGridController.IsTutorialHeroDragAllowed(targetHero.HeroId))
            {
                targetHero.StartDrag();
            }
        }
    }

    /// <summary>
    /// Tìm chính xác Tướng nằm dưới con trỏ chuột dựa trên Raycast và khoảng cách màn hình trực quan.
    /// </summary>
    private static DraggableHero FindHeroUnderPointer()
    {
        Camera cam = Camera.main;
        if (cam == null) return null;

        Vector2 pointerPos = GetPointerScreenPosition();

        // Kiểm tra hợp lệ: Bỏ qua nếu con trỏ đang nằm trên UI (Card / Nút bấm)
        if (UnityEngine.EventSystems.EventSystem.current != null && 
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            return null;
        }

        // Kiểm tra hợp lệ: Bỏ qua nếu tọa độ nằm ngoài kích thước màn hình
        if (pointerPos.x < 0 || pointerPos.x > Screen.width || pointerPos.y < 0 || pointerPos.y > Screen.height)
        {
            return null;
        }

        Ray ray = cam.ScreenPointToRay(pointerPos);

        // 1. RaycastAll để tìm tất cả vật thể bị tia chiếu qua
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f);
        DraggableHero bestHero = null;
        float minScreenDistance = float.MaxValue;
        float maxAllowedScreenDist = Mathf.Max(80f, Screen.height * 0.15f);

        foreach (var hit in hits)
        {
            var hero = hit.collider.GetComponentInParent<DraggableHero>();
            if (hero == null) hero = hit.collider.GetComponent<DraggableHero>();

            if (hero != null && hero.CanDrag && !hero.IsCombatActive())
            {
                // Ưu tiên nhân vật có tâm chiếu trên màn hình gần với con trỏ chuột nhất
                Vector3 heroCenterWorld = hero.transform.position + Vector3.up * 0.9f;
                Vector3 screenPos = cam.WorldToScreenPoint(heroCenterWorld);
                if (screenPos.z > 0)
                {
                    float dist = Vector2.Distance(pointerPos, new Vector2(screenPos.x, screenPos.y));
                    if (dist < minScreenDistance && dist < maxAllowedScreenDist)
                    {
                        minScreenDistance = dist;
                        bestHero = hero;
                    }
                }
            }
        }

        if (bestHero != null)
        {
            return bestHero;
        }

        // 2. Proximity Fallback: Nếu chạm hơi lệch mép Collider (dung sai ~8% chiều cao màn hình)
        DraggableHero[] allHeroes = Object.FindObjectsByType<DraggableHero>(FindObjectsSortMode.None);
        float minNearbyDist = Mathf.Max(60f, Screen.height * 0.08f);

        foreach (var hero in allHeroes)
        {
            if (hero == null || !hero.isActiveAndEnabled || !hero.CanDrag || hero.IsCombatActive()) continue;

            Vector3 heroCenterWorld = hero.transform.position + Vector3.up * 0.9f;
            Vector3 screenPos = cam.WorldToScreenPoint(heroCenterWorld);
            if (screenPos.z > 0)
            {
                float dist = Vector2.Distance(pointerPos, new Vector2(screenPos.x, screenPos.y));
                if (dist < minNearbyDist)
                {
                    minNearbyDist = dist;
                    bestHero = hero;
                }
            }
        }

        return bestHero;
    }

    public void StartDrag(Vector2? screenPos = null)
    {
        if (!canDrag || IsCombatActive() || !FormationGridController.IsTutorialHeroDragAllowed(HeroId))
        {
            return;
        }

        if (gridController == null)
        {
            gridController = FormationGridController.Instance ?? FindAnyObjectByType<FormationGridController>();
            if (gridController == null)
            {
                return;
            }
        }

        if (currentMoveCoroutine != null)
        {
            StopCoroutine(currentMoveCoroutine);
            currentMoveCoroutine = null;
        }

        CurrentlyDraggedHero = this;
        IsDragging = true;
        dragStartTime = Time.time;
        dragStartPos = transform.position;

        // Tạm thời tắt Collider của nhân vật để không che khuất tia Raycast xuống ô bên dưới
        if (heroCollider != null)
        {
            heroCollider.enabled = false;
        }

        // Kích hoạt hiệu ứng bóng mờ trong suốt khi kéo
        if (enableGhostEffect)
        {
            SetGhostMode(true);
        }

        if (screenPos.HasValue)
        {
            FollowPointer(screenPos.Value);
        }

        if (gridController != null)
        {
            gridController.OnHeroDragStart(this);
        }
    }

    public void FollowPointer(Vector2? screenPos = null)
    {
        if (mainCamera == null || !mainCamera.isActiveAndEnabled) mainCamera = Camera.main;
        if (mainCamera == null) return;

        Vector2 pointerPos = screenPos ?? GetPointerScreenPosition();
        Ray ray = mainCamera.ScreenPointToRay(pointerPos);
        Plane groundPlane = new Plane(Vector3.up, new Vector3(0, groundY, 0));

        if (groundPlane.Raycast(ray, out float enterDistance))
        {
            Vector3 hitPoint = ray.GetPoint(enterDistance);
            Vector3 targetPos = hitPoint + Vector3.up * liftHeight;
            transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * followSpeed);

            if (gridController != null)
            {
                gridController.OnHeroDragging(this, ray, hitPoint);
            }
        }
    }

    public void EndDrag(Vector2? screenPos = null)
    {
        if (!IsDragging && CurrentlyDraggedHero != this) return;

        IsDragging = false;
        if (CurrentlyDraggedHero == this)
        {
            CurrentlyDraggedHero = null;
        }

        // Bật lại Collider của nhân vật
        if (heroCollider != null)
        {
            heroCollider.enabled = true;
        }

        // Tắt bóng mờ, khôi phục hiển thị đầy đủ
        if (enableGhostEffect)
        {
            SetGhostMode(false);
        }

        if (mainCamera == null || !mainCamera.isActiveAndEnabled) mainCamera = Camera.main;
        if (mainCamera == null)
        {
            ReturnToPreviousPosition();
            return;
        }

        Vector2 pointerPos = screenPos ?? GetPointerScreenPosition();
        Ray ray = mainCamera.ScreenPointToRay(pointerPos);
        Plane groundPlane = new Plane(Vector3.up, new Vector3(0, groundY, 0));
        Vector3 floorPoint = transform.position;

        if (groundPlane.Raycast(ray, out float enterDistance))
        {
            floorPoint = ray.GetPoint(enterDistance);
        }

        if (gridController != null)
        {
            gridController.OnHeroDragEnd(this, ray, floorPoint);
        }
        else
        {
            ReturnToPreviousPosition();
        }
    }

    /// <summary>
    /// Gán và đưa nhân vật hít vào tâm ô.
    /// </summary>
    public void SnapToSlot(FormationSlotView slot, bool animate = true)
    {
        if (enableGhostEffect) SetGhostMode(false);
        CurrentSlot = slot;
        Vector3 targetPos = slot != null ? slot.GetSnapPosition() : DefaultBenchPosition;

        if (animate && gameObject.activeInHierarchy)
        {
            MoveToPosition(targetPos);
        }
        else
        {
            transform.position = targetPos;
        }
    }

    /// <summary>
    /// Trượt nhân vật về lại vị trí trước khi kéo (hoặc tự động xóa nếu không thuộc ô nào).
    /// </summary>
    public void ReturnToPreviousPosition(bool animate = true)
    {
        if (enableGhostEffect) SetGhostMode(false);

        if (CurrentSlot != null)
        {
            Vector3 target = CurrentSlot.GetSnapPosition();
            if (animate && gameObject.activeInHierarchy)
            {
                MoveToPosition(target);
            }
            else
            {
                transform.position = target;
            }
        }
        else
        {
            // Không thuộc ô nào trên lưới -> Tự động xóa GameObject
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Trượt mượt mà tới vị trí mục tiêu.
    /// </summary>
    public void MoveToPosition(Vector3 targetPos)
    {
        if (currentMoveCoroutine != null)
        {
            StopCoroutine(currentMoveCoroutine);
        }
        currentMoveCoroutine = StartCoroutine(AnimateMoveRoutine(targetPos, snapDuration));
    }

    private IEnumerator AnimateMoveRoutine(Vector3 targetPos, float duration)
    {
        // Tạm thời vô hiệu hóa collider trong lúc trượt để không cản trở thao tác chuột
        if (heroCollider != null)
        {
            heroCollider.enabled = false;
        }

        Vector3 start = transform.position;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            transform.position = Vector3.Lerp(start, targetPos, t);
            yield return null;
        }

        transform.position = targetPos;
        currentMoveCoroutine = null;

        if (heroCollider != null)
        {
            heroCollider.enabled = true;
        }
    }

    private class MaterialBackup
    {
        public Material material;
        public Shader originalShader;
        public int renderQueue;
        public string renderType;

        // URP properties
        public float surface;
        public float blend;
        public int srcBlend;
        public int dstBlend;
        public int zWrite;
        public bool hasSurface;
        public bool hadTransparentKeyword;

        // Textures & Colors
        public Texture baseMap;
        public Texture mainTex;
        public Color baseColor;
        public bool hasBaseColor;
        public Color color;
        public bool hasColor;
        public Color shade1Color;
        public bool hasShade1Color;
        public Color shade2Color;
        public bool hasShade2Color;
        public Color outlineColor;
        public bool hasOutlineColor;
    }

    private List<MaterialBackup> cachedMaterialBackups;
    private static Shader resolvedGhostShader;

    private Shader GetGhostShader()
    {
        if (customGhostShader != null) return customGhostShader;
        if (resolvedGhostShader == null)
        {
            resolvedGhostShader = Shader.Find("Valkyria/FormationGhost");
            if (resolvedGhostShader == null)
            {
                resolvedGhostShader = Shader.Find("Universal Render Pipeline/Unlit");
            }
            if (resolvedGhostShader == null)
            {
                resolvedGhostShader = Shader.Find("Universal Render Pipeline/Lit");
            }
        }
        return resolvedGhostShader;
    }

    /// <summary>
    /// Bật/tắt chế độ bóng mờ trong suốt (Ghost/Translucent) khi nhấc và di chuyển tướng.
    /// Tạm thời chuyển sang Ghost Shader trong lúc kéo để hiển thị xuyên thấu mượt mà bất kể shader gốc là Toon hay Lit,
    /// và khôi phục nguyên trạng 100% khi đặt tướng xuống.
    /// </summary>
    public void SetGhostMode(bool isGhost)
    {
        // 1. Khởi tạo và ghi nhớ trạng thái gốc của từng material ở lần kéo đầu tiên
        if (cachedMaterialBackups == null)
        {
            cachedMaterialBackups = new List<MaterialBackup>();
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                foreach (var mat in r.materials)
                {
                    if (mat == null) continue;
                    var backup = new MaterialBackup
                    {
                        material = mat,
                        originalShader = mat.shader,
                        renderQueue = mat.renderQueue,
                        renderType = mat.GetTag("RenderType", false, "Opaque")
                    };

                    // Ghi nhớ Texture chính (tương thích cả Toon lẫn Standard)
                    if (mat.HasProperty("_BaseMap")) backup.baseMap = mat.GetTexture("_BaseMap");
                    if (mat.HasProperty("_MainTex")) backup.mainTex = mat.GetTexture("_MainTex");
                    if (backup.baseMap == null && mat.HasProperty("_1st_ShadeMap"))
                    {
                        backup.baseMap = mat.GetTexture("_1st_ShadeMap");
                    }

                    // Ghi nhớ URP Properties
                    backup.hasSurface = mat.HasProperty("_Surface");
                    if (backup.hasSurface) backup.surface = mat.GetFloat("_Surface");
                    if (mat.HasProperty("_Blend")) backup.blend = mat.GetFloat("_Blend");
                    if (mat.HasProperty("_SrcBlend")) backup.srcBlend = mat.GetInt("_SrcBlend");
                    if (mat.HasProperty("_DstBlend")) backup.dstBlend = mat.GetInt("_DstBlend");
                    if (mat.HasProperty("_ZWrite")) backup.zWrite = mat.GetInt("_ZWrite");
                    backup.hadTransparentKeyword = mat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT");

                    // Ghi nhớ Màu sắc
                    backup.hasBaseColor = mat.HasProperty("_BaseColor");
                    if (backup.hasBaseColor) backup.baseColor = mat.GetColor("_BaseColor");
                    backup.hasColor = mat.HasProperty("_Color");
                    if (backup.hasColor) backup.color = mat.GetColor("_Color");
                    backup.hasShade1Color = mat.HasProperty("_1st_ShadeColor");
                    if (backup.hasShade1Color) backup.shade1Color = mat.GetColor("_1st_ShadeColor");
                    backup.hasShade2Color = mat.HasProperty("_2nd_ShadeColor");
                    if (backup.hasShade2Color) backup.shade2Color = mat.GetColor("_2nd_ShadeColor");
                    backup.hasOutlineColor = mat.HasProperty("_Outline_Color");
                    if (backup.hasOutlineColor) backup.outlineColor = mat.GetColor("_Outline_Color");

                    cachedMaterialBackups.Add(backup);
                }
            }
        }

        Shader targetShader = GetGhostShader();

        foreach (var backup in cachedMaterialBackups)
        {
            var mat = backup.material;
            if (mat == null) continue;

            if (isGhost)
            {
                // BẬT CHẾ ĐỘ BÓNG MỜ: Chuyển sang Ghost Shader trong suốt
                if (targetShader != null && mat.shader != targetShader)
                {
                    mat.shader = targetShader;
                }

                // Gán đúng Texture nhân vật vào Shader bóng mờ
                Texture texToUse = backup.baseMap != null ? backup.baseMap : backup.mainTex;
                if (texToUse != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texToUse);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", texToUse);
                }

                // Đặt màu và độ mờ xuyên thấu (ghostAlpha)
                Color ghostColor = new Color(1f, 1f, 1f, ghostAlpha);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", ghostColor);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", ghostColor);

                // Cấu hình RenderQueue và Blend Mode trong suốt
                mat.SetFloat("_Surface", 1f); // Transparent
                mat.SetFloat("_Blend", 0f);   // Alpha blend
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            else
            {
                // TẮT CHẾ ĐỘ BÓNG MỜ: Khôi phục chính xác 100% Shader và toàn bộ thông số ban đầu
                if (backup.originalShader != null && mat.shader != backup.originalShader)
                {
                    mat.shader = backup.originalShader;
                }

                if (backup.baseMap != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", backup.baseMap);
                if (backup.mainTex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", backup.mainTex);

                if (backup.hasBaseColor) mat.SetColor("_BaseColor", backup.baseColor);
                if (backup.hasColor) mat.SetColor("_Color", backup.color);
                if (backup.hasShade1Color) mat.SetColor("_1st_ShadeColor", backup.shade1Color);
                if (backup.hasShade2Color) mat.SetColor("_2nd_ShadeColor", backup.shade2Color);
                if (backup.hasOutlineColor) mat.SetColor("_Outline_Color", backup.outlineColor);

                mat.renderQueue = backup.renderQueue;
                mat.SetOverrideTag("RenderType", backup.renderType);

                if (backup.hasSurface) mat.SetFloat("_Surface", backup.surface);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", backup.blend);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", backup.srcBlend);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", backup.dstBlend);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", backup.zWrite);

                if (backup.hadTransparentKeyword) mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                else mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
        }
    }

    // ── Input Helper (Đồng thời hỗ trợ New Input System & Legacy Input) ───────
    private static Vector2 GetPointerScreenPosition()
    {
#if ENABLE_INPUT_SYSTEM
        // 1. Ưu tiên hàng đầu: Màn hình cảm ứng (Mobile thật & Device Simulator)
        if (UnityEngine.InputSystem.Touchscreen.current != null)
        {
            var primary = UnityEngine.InputSystem.Touchscreen.current.primaryTouch;
            if (primary.press.isPressed || primary.press.wasPressedThisFrame || primary.press.wasReleasedThisFrame)
            {
                return primary.position.ReadValue();
            }

            var touches = UnityEngine.InputSystem.Touchscreen.current.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                if (touches[i].press.isPressed || touches[i].press.wasPressedThisFrame)
                {
                    return touches[i].position.ReadValue();
                }
            }
        }

        // 2. Con trỏ chuột trên PC / Desktop (chỉ dùng khi nút chuột trái thực sự được nhấn/giữ)
        if (UnityEngine.InputSystem.Mouse.current != null)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse.leftButton.isPressed || mouse.leftButton.wasPressedThisFrame || mouse.leftButton.wasReleasedThisFrame)
            {
                return mouse.position.ReadValue();
            }
        }
#endif
        // 3. Fallback hệ thống Legacy Touch (Tự động hỗ trợ 100% Android thật & Device Simulator)
        if (Input.touchCount > 0)
        {
            return Input.GetTouch(0).position;
        }

        // 4. Fallback chuột Legacy
        return Input.mousePosition;
    }

    private static bool IsPointerDown()
    {
#if ENABLE_INPUT_SYSTEM
        // 1. Touchscreen (Android thật & Device Simulator)
        if (UnityEngine.InputSystem.Touchscreen.current != null)
        {
            if (UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                return true;
            }

            var touches = UnityEngine.InputSystem.Touchscreen.current.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                if (touches[i].press.wasPressedThisFrame)
                {
                    return true;
                }
            }
        }

        // 2. Chuột PC / Desktop
        if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
        {
            return true;
        }
#endif
        // 3. Fallback Legacy
        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
        {
            return true;
        }

        return Input.GetMouseButtonDown(0);
    }

    private static bool IsPointerHeld()
    {
#if ENABLE_INPUT_SYSTEM
        // 1. Touchscreen (Android thật & Device Simulator)
        if (UnityEngine.InputSystem.Touchscreen.current != null)
        {
            if (UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.isPressed)
            {
                return true;
            }

            var touches = UnityEngine.InputSystem.Touchscreen.current.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                if (touches[i].press.isPressed)
                {
                    return true;
                }
            }
        }

        // 2. Chuột PC / Desktop
        if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed)
        {
            return true;
        }
#endif
        // 3. Fallback Legacy
        if (Input.touchCount > 0 && (Input.GetTouch(0).phase == TouchPhase.Moved || Input.GetTouch(0).phase == TouchPhase.Stationary))
        {
            return true;
        }

        return Input.GetMouseButton(0);
    }

    private static bool IsPointerUp()
    {
#if ENABLE_INPUT_SYSTEM
        // 1. Touchscreen (Android thật & Device Simulator)
        if (UnityEngine.InputSystem.Touchscreen.current != null)
        {
            if (UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.wasReleasedThisFrame)
            {
                return true;
            }

            // Nếu toàn bộ ngón tay đã nhấc khỏi màn hình
            bool anyPressed = false;
            var touches = UnityEngine.InputSystem.Touchscreen.current.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                if (touches[i].press.isPressed)
                {
                    anyPressed = true;
                    break;
                }
            }
            if (!anyPressed && !UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.isPressed)
            {
                return true;
            }
        }

        // 2. Chuột PC / Desktop
        if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasReleasedThisFrame)
        {
            return true;
        }
#endif
        // 3. Fallback Legacy
        if (Input.touchCount > 0 && (Input.GetTouch(0).phase == TouchPhase.Ended || Input.GetTouch(0).phase == TouchPhase.Canceled))
        {
            return true;
        }

        return Input.GetMouseButtonUp(0);
    }
}
