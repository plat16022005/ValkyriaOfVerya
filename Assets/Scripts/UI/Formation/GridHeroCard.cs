using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [UI Controller] Điều phối hành vi của thẻ Tướng trong danh sách xếp đội hình (GridHeroCard).
/// <para>
/// - Nhận diện sự kiện giữ và kéo (Drag & Drop) từ thẻ UI ra sàn đấu 3D.
/// - Tự động tạo mới (Spawn) mô hình 3D của Tướng tương ứng khi kéo ra lưới trận hình.
/// - Nếu Tướng đã xuất hiện trên lưới, kéo thẻ sẽ tự động nhấc tướng đó lên để di chuyển hoặc xóa.
/// - Thả ngoài lưới sẽ tự động hủy / xóa tướng khỏi Scene.
/// - Hỗ trợ phân luồng cuộn danh sách (ScrollRect) mượt mà khi người chơi vuốt dọc.
/// </para>
/// </summary>
public class GridHeroCard : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("── Tham Chiếu UI ───────────────────────────────")]
    [Tooltip("Ảnh Avatar đại diện của Tướng trên thẻ")]
    [SerializeField] private Image avatarImage;

    [Tooltip("Khung viền của thẻ")]
    [SerializeField] private Image borderImage;

    [Tooltip("Hiệu ứng / Nhãn hiển thị khi Tướng đã được xếp lên lưới")]
    [SerializeField] private GameObject deployedIndicator;

    [Tooltip("CanvasGroup điều khiển độ trong suốt khi tướng đã được triển khai")]
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("── Cấu Hình Tướng (Hero Config) ────────────────")]
    [Tooltip("ScriptableObject chỉ số và dữ liệu Tướng")]
    [SerializeField] private HeroStats heroStats;

    [Tooltip("Prefab mô hình 3D của nhân vật")]
    [SerializeField] private GameObject characterPrefab;

    [Header("── Tinh Chỉnh Kéo Thả (Drag Settings) ───────────")]
    [Tooltip("Khoảng cách kéo tối thiểu (pixels) trước khi kích hoạt kéo")]
    [SerializeField] private float dragThreshold = 10f;

    [Tooltip("Độ trong suốt của thẻ khi Tướng đang được triển khai trên lưới")]
    [Range(0.1f, 1f)]
    [SerializeField] private float deployedAlpha = 0.45f;

    public HeroStats HeroStats => heroStats;
    public GameObject CharacterPrefab => characterPrefab;
    public string HeroId => heroStats != null ? heroStats.HeroId : name;

    private FormationGridController gridController;
    private ScrollRect parentScrollRect;
    private RectTransform rectTransform;

    private Vector2 pointerDownPos;
    private bool isDraggingHero = false;
    private bool isScrollingParent = false;
    private DraggableHero activeDraggedHero;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();

        if (avatarImage == null)
        {
            Transform avatarT = transform.Find("BG/Avatar");
            if (avatarT != null) avatarImage = avatarT.GetComponent<Image>();
            if (avatarImage == null)
            {
                var images = GetComponentsInChildren<Image>(true);
                foreach (var img in images)
                {
                    if (img.gameObject.name.Equals("Avatar", StringComparison.OrdinalIgnoreCase))
                    {
                        avatarImage = img;
                        break;
                    }
                }
            }
        }

        if (borderImage == null)
        {
            Transform borderT = transform.Find("Border");
            if (borderT != null) borderImage = borderT.GetComponent<Image>();
        }

        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        parentScrollRect = GetComponentInParent<ScrollRect>();
    }

    private void Start()
    {
        gridController = FormationGridController.Instance;
        if (gridController == null)
        {
            gridController = FindAnyObjectByType<FormationGridController>();
        }

        if (gridController != null)
        {
            gridController.OnFormationChanged += UpdateDeployedVisual;
        }

        UpdateVisuals();
        UpdateDeployedVisual();
    }

    private void OnDestroy()
    {
        if (gridController != null)
        {
            gridController.OnFormationChanged -= UpdateDeployedVisual;
        }
    }

    /// <summary>
    /// Gán cấu hình dữ liệu Tướng và mô hình 3D cho thẻ UI.
    /// </summary>
    public void BindHero(HeroStats stats, GameObject prefab)
    {
        heroStats = stats;
        characterPrefab = prefab;

        UpdateVisuals();
        UpdateDeployedVisual();
    }

    /// <summary>
    /// Cập nhật hiển thị Avatar và tên Tướng.
    /// </summary>
    public void UpdateVisuals()
    {
        if (heroStats != null)
        {
            if (avatarImage != null && heroStats.AvatarImage != null)
            {
                avatarImage.sprite = heroStats.AvatarImage;
            }
        }
    }

    /// <summary>
    /// Cập nhật trạng thái hiển thị đã xuất trận / chưa xuất trận.
    /// </summary>
    public void UpdateDeployedVisual()
    {
        if (gridController == null)
        {
            gridController = FormationGridController.Instance ?? FindAnyObjectByType<FormationGridController>();
        }

        bool isDeployed = gridController != null && gridController.IsHeroDeployed(HeroId);

        if (deployedIndicator != null)
        {
            deployedIndicator.SetActive(isDeployed);
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = isDeployed ? deployedAlpha : 1.0f;
        }
    }

    // ── XỬ LÝ SỰ KIỆN KÉO THẢ (DRAG & DROP) ──────────────────────────────────

    public void OnPointerDown(PointerEventData eventData)
    {
        pointerDownPos = eventData.position;
        isDraggingHero = false;
        isScrollingParent = false;
        activeDraggedHero = null;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        Vector2 delta = eventData.delta;

        // Nếu kéo theo chiều dọc chủ yếu và có ScrollRect cha -> Nhường cho ScrollRect cuộn
        if (parentScrollRect != null && Mathf.Abs(delta.y) > Mathf.Abs(delta.x) * 1.3f && Mathf.Abs(delta.x) < 20f)
        {
            isScrollingParent = true;
            parentScrollRect.OnBeginDrag(eventData);
            return;
        }

        // Ngược lại: Kéo ngang hoặc kéo hướng ra ngoài sàn 3D -> Kích hoạt kéo Tướng
        isScrollingParent = false;
        StartHeroDrag(eventData.position);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (isScrollingParent)
        {
            if (parentScrollRect != null)
            {
                parentScrollRect.OnDrag(eventData);

                // Nếu trong lúc cuộn dọc mà kéo hẳn sang trái ra ngoài khung Scroll View -> Chuyển sang kéo tướng
                float leftEdge = GetScrollRectLeftEdge();
                if (eventData.position.x < leftEdge - 15f)
                {
                    parentScrollRect.OnEndDrag(eventData);
                    isScrollingParent = false;
                    StartHeroDrag(eventData.position);
                }
            }
            return;
        }

        if (isDraggingHero && activeDraggedHero != null)
        {
            activeDraggedHero.FollowPointer(eventData.position);
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (isScrollingParent)
        {
            if (parentScrollRect != null)
            {
                parentScrollRect.OnEndDrag(eventData);
            }
            isScrollingParent = false;
            return;
        }

        if (isDraggingHero && activeDraggedHero != null)
        {
            activeDraggedHero.EndDrag(eventData.position);
            activeDraggedHero = null;
            isDraggingHero = false;
        }

        if (gridController != null)
        {
            gridController.NotifyFormationChanged();
        }
    }

    /// <summary>
    /// Bắt đầu tạo mới hoặc nhấc Tướng lên để kéo trên sàn 3D.
    /// </summary>
    private void StartHeroDrag(Vector2 screenPos)
    {
        if (gridController == null)
        {
            gridController = FormationGridController.Instance ?? FindAnyObjectByType<FormationGridController>();
        }

        if (gridController == null)
        {
            Debug.LogWarning("[GridHeroCard] Không tìm thấy FormationGridController trong Scene!");
            return;
        }

        string id = HeroId;
        if (string.IsNullOrEmpty(id) && heroStats != null) id = heroStats.HeroId;
        if (string.IsNullOrEmpty(id)) return;
        if (!FormationGridController.IsTutorialHeroDragAllowed(id)) return;

        // 1. Nếu tướng này đã có trên sân đấu: nhấc trực tiếp tướng đó lên để di chuyển hoặc xóa
        DraggableHero deployedHero = gridController.GetDeployedHero(id);
        if (deployedHero != null)
        {
            activeDraggedHero = deployedHero;
            isDraggingHero = true;
            deployedHero.StartDrag(screenPos);
            return;
        }

        // 2. Nếu tướng chưa có trên sân: sinh một instance mới từ Prefab
        DraggableHero newHero = gridController.SpawnHero(id, screenPos);
        if (newHero == null && characterPrefab != null)
        {
            GameObject obj = Instantiate(characterPrefab);
            obj.name = characterPrefab.name;
            if (gameObject.scene.IsValid() && obj.scene != gameObject.scene)
            {
                SceneManager.MoveGameObjectToScene(obj, gameObject.scene);
            }
            newHero = obj.GetComponent<DraggableHero>();
            if (newHero == null) newHero = obj.AddComponent<DraggableHero>();
            if (heroStats != null) newHero.HeroStats = heroStats;
        }

        if (newHero != null)
        {
            activeDraggedHero = newHero;
            isDraggingHero = true;
            newHero.StartDrag(screenPos);
        }
        else
        {
            Debug.LogError($"❌ [GridHeroCard] Không thể sinh nhân vật cho Tướng: '{id}'! Vui lòng kiểm tra characterPrefab hoặc HeroMappings.");
        }
    }

    private float GetScrollRectLeftEdge()
    {
        if (parentScrollRect == null) return 0f;
        RectTransform rt = parentScrollRect.transform as RectTransform;
        if (rt == null) return 0f;

        Vector3[] corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        return corners[0].x;
    }
}
