using System.Collections;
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

    public HeroStats HeroStats
    {
        get => heroStats;
        set => heroStats = value;
    }

    public string HeroId => heroStats != null ? heroStats.HeroId : name;
    public FormationSlotView CurrentSlot { get; set; }
    public Vector3 DefaultBenchPosition { get; set; }
    public bool IsDragging { get; private set; }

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

    private float dragStartTime;
    private bool isClickToPlaceMode = false;

    private void Update()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null) return;
        }

        // 1. Chế độ Click-To-Place (nhấp vào tướng -> tướng bay theo chuột -> nhấp vào ô để đặt)
        if (isClickToPlaceMode)
        {
            FollowPointer();

            // Nếu người chơi nhấp chuột lần nữa để đặt tướng
            if (IsPointerDown())
            {
                isClickToPlaceMode = false;
                EndDrag();
                return;
            }
        }
        // 2. Chế độ Kéo Rê (Giữ chuột kéo -> Thả chuột ra để đặt)
        else if (IsDragging)
        {
            FollowPointer();

            if (IsPointerUp())
            {
                // Nếu người chơi chỉ click cực nhanh (< 0.22s) mà không di chuyển chuột -> chuyển sang chế độ Click-to-Place
                if (Time.time - dragStartTime < 0.22f && Vector3.Distance(transform.position, dragStartPos) < 0.2f)
                {
                    isClickToPlaceMode = true;
                    return;
                }

                EndDrag();
            }
        }
        // 3. Nhân vật đang đứng yên: Kiểm tra nhấp chuột để bắt đầu cầm tướng
        else
        {
            if (IsPointerDown())
            {
                Ray ray = mainCamera.ScreenPointToRay(GetPointerScreenPosition());
                if (Physics.Raycast(ray, out RaycastHit hit, 100f))
                {
                    if (hit.collider == heroCollider || hit.transform.IsChildOf(transform))
                    {
                        StartDrag();
                    }
                }
            }
        }
    }

    private void StartDrag()
    {
        if (currentMoveCoroutine != null)
        {
            StopCoroutine(currentMoveCoroutine);
            currentMoveCoroutine = null;
        }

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

        if (gridController == null)
        {
            gridController = FindAnyObjectByType<FormationGridController>();
        }

        if (gridController != null)
        {
            gridController.OnHeroDragStart(this);
        }
    }

    private void FollowPointer()
    {
        Ray ray = mainCamera.ScreenPointToRay(GetPointerScreenPosition());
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

    private void EndDrag()
    {
        IsDragging = false;
        isClickToPlaceMode = false;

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

        Ray ray = mainCamera.ScreenPointToRay(GetPointerScreenPosition());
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
    /// Trượt nhân vật về lại vị trí trước khi kéo (hoặc hàng chờ).
    /// </summary>
    public void ReturnToPreviousPosition(bool animate = true)
    {
        if (enableGhostEffect) SetGhostMode(false);
        Vector3 target = CurrentSlot != null ? CurrentSlot.GetSnapPosition() : DefaultBenchPosition;
        if (animate && gameObject.activeInHierarchy)
        {
            MoveToPosition(target);
        }
        else
        {
            transform.position = target;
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
    }

    private Renderer[] cachedRenderers;

    /// <summary>
    /// Bật/tắt chế độ bóng mờ trong suốt (Ghost/Translucent) khi nhấc và di chuyển tướng.
    /// </summary>
    public void SetGhostMode(bool isGhost)
    {
        if (cachedRenderers == null || cachedRenderers.Length == 0)
        {
            cachedRenderers = GetComponentsInChildren<Renderer>();
        }

        foreach (var r in cachedRenderers)
        {
            if (r == null) continue;

            foreach (var mat in r.materials)
            {
                if (mat == null) continue;

                if (isGhost)
                {
                    // Chuyển sang Transparent mode (tương thích cả URP Lit lẫn Standard shader)
                    mat.SetFloat("_Surface", 1f); // URP: 1 = Transparent
                    mat.SetFloat("_Blend", 0f);   // 0 = Alpha blend
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

                    if (mat.HasProperty("_BaseColor"))
                    {
                        Color c = mat.GetColor("_BaseColor");
                        c.a = ghostAlpha;
                        mat.SetColor("_BaseColor", c);
                    }
                    else if (mat.HasProperty("_Color"))
                    {
                        Color c = mat.GetColor("_Color");
                        c.a = ghostAlpha;
                        mat.SetColor("_Color", c);
                    }
                }
                else
                {
                    // Khôi phục về Opaque đặc hoàn chỉnh ban đầu
                    mat.SetFloat("_Surface", 0f); // URP: 0 = Opaque
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                    mat.SetInt("_ZWrite", 1);
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
                    mat.SetOverrideTag("RenderType", "Opaque");
                    mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");

                    if (mat.HasProperty("_BaseColor"))
                    {
                        Color c = mat.GetColor("_BaseColor");
                        c.a = 1.0f;
                        mat.SetColor("_BaseColor", c);
                    }
                    else if (mat.HasProperty("_Color"))
                    {
                        Color c = mat.GetColor("_Color");
                        c.a = 1.0f;
                        mat.SetColor("_Color", c);
                    }
                }
            }
        }
    }

    // ── Input Helper (Đồng thời hỗ trợ New Input System & Legacy Input) ───────
    private Vector2 GetPointerScreenPosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Mouse.current != null)
        {
            return UnityEngine.InputSystem.Mouse.current.position.ReadValue();
        }
        if (UnityEngine.InputSystem.Touchscreen.current != null)
        {
            return UnityEngine.InputSystem.Touchscreen.current.primaryTouch.position.ReadValue();
        }
        return Vector2.zero;
#else
        return Input.mousePosition;
#endif
    }

    private bool IsPointerDown()
    {
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
        {
            return true;
        }
        if (UnityEngine.InputSystem.Touchscreen.current != null && UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            return true;
        }
        return false;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    private bool IsPointerHeld()
    {
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed)
        {
            return true;
        }
        if (UnityEngine.InputSystem.Touchscreen.current != null && UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.isPressed)
        {
            return true;
        }
        return false;
#else
        return Input.GetMouseButton(0);
#endif
    }

    private bool IsPointerUp()
    {
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasReleasedThisFrame)
        {
            return true;
        }
        if (UnityEngine.InputSystem.Touchscreen.current != null && UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.wasReleasedThisFrame)
        {
            return true;
        }
        return false;
#else
        return Input.GetMouseButtonUp(0);
#endif
    }
}
