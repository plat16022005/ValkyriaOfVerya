using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [UI Item] Đại diện cho một thẻ nhân vật trên thanh Hành Động (ActionBar / Turn Timeline).
/// <para>
/// <b>Tính Năng Chính:</b>
/// <list type="bullet">
///   <item>Tự động nhận diện khung hình nền của Card và ảnh Avatar của nhân vật.</item>
///   <item>Hỗ trợ đầy đủ cho cả Phe Ta (Ally) và Phe Địch (Enemy).</item>
///   <item><b>PHÓNG TO GIỮ NGUYÊN TỶ LỆ GỐC (Uniform Aspect Ratio Scale)</b>: Khi đến lượt hành động của nhân vật (<see cref="IsCurrentTurn"/> = true), thẻ sẽ được phóng to mượt mà theo đúng tỷ lệ ban đầu.</item>
///   <item><b>ĐÈ LÊN CÁC THẺ XUNG QUANH (Top Sorting)</b>: Tự động đưa thẻ đang đến lượt lên lớp hiển thị trên cùng (Sorting Order cao hơn) để không bị che khuất mà không phá vỡ thứ tự sắp xếp trong LayoutGroup.</item>
///   <item><b>HIỂN THỊ TUYỆT KỸ ƯU TIÊN (Ultimate Interrupt Badge)</b>: Hiển thị huy hiệu 'ULT' và viền vàng kim ánh lửa khi thẻ là lượt Tuyệt Kỹ chen ngang ưu tiên.</item>
/// </list>
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class ActionBarCardUI : MonoBehaviour
{
    [Header("── Thành Phần Giao Diện (UI Components) ─────────────────")]
    [Tooltip("Khung viền / hình nền của Card (Mặc định tự tìm Image trên root)")]
    [SerializeField] private Image cardFrameImage;

    [Tooltip("Ảnh đại diện của Tướng (Mặc định tự tìm Image trên GameObject con 'Avatar')")]
    [SerializeField] private Image avatarImage;

    [Tooltip("RectTransform của Card")]
    [SerializeField] private RectTransform rectTransform;

    [Header("── Trạng Thái Lượt Đi (Turn State) ─────────────────────")]
    [Tooltip("Cho biết thẻ này có đang là lượt hành động hiện tại hay không")]
    [SerializeField] private bool isCurrentTurn = false;

    [Tooltip("Phe của nhân vật trên thẻ")]
    [SerializeField] private TeamSide team = TeamSide.Ally;

    [Header("── Trạng Thái Tuyệt Kỹ / Ưu Tiên (Ultimate Action) ───────")]
    [Tooltip("Thẻ này có đang là lượt Tuyệt Kỹ chen ngang ưu tiên (Ultimate Interrupt) hay không")]
    [SerializeField] private bool isUltimate = false;

    [Tooltip("Huy hiệu hiển thị 'ULT' trên thẻ khi kích hoạt Tuyệt Kỹ ưu tiên")]
    [SerializeField] private GameObject ultimateBadgeObj;

    [Tooltip("Text của huy hiệu 'ULT'")]
    [SerializeField] private TextMeshProUGUI ultimateBadgeText;

    [Tooltip("Màu viền thẻ khi là lượt Tuyệt Kỹ (Vàng kim ánh lửa rực rỡ)")]
    [SerializeField] private Color ultimateFrameColor = new Color(1f, 0.88f, 0.35f, 1f);

    private Color defaultFrameColor = Color.white;
    private bool hasSavedDefaultColor = false;

    [Header("── Cấu Hình Phóng To (Scale Animation) ──────────────────")]
    [Tooltip("Hệ số phóng to khi đến lượt (Mặc định: 1.25x = tăng 25% kích thước, giữ nguyên tỷ lệ)")]
    [SerializeField] private float activeScaleMultiplier = 1.25f;

    [Tooltip("Tốc độ phóng to / thu nhỏ mượt mà")]
    [SerializeField] private float scaleLerpSpeed = 12f;

    // Quản lý tỷ lệ & Sorting
    private Vector3 originalBaseScale = Vector3.one;
    private Vector3 targetScale = Vector3.one;
    private Canvas overrideCanvas;
    private GraphicRaycaster graphicRaycaster;

    public HeroCombatController TargetHero { get; private set; }
    public TeamSide Team => team;
    public bool IsCurrentTurn => isCurrentTurn;
    public Image AvatarImage => avatarImage;
    public Image CardFrameImage => cardFrameImage;

    public bool IsUltimate => isUltimate;

    // Sự kiện khi người chơi nhấp vào thẻ trên thanh hành động
    public event Action<ActionBarCardUI, HeroCombatController> OnCardClicked;

    private void Awake()
    {
        EnsureReferences();
    }

    private void Update()
    {
        // Chuyển đổi kích thước mượt mà sang targetScale
        if (transform.localScale != targetScale)
        {
            transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.deltaTime * scaleLerpSpeed);

            // Gần tới đích thì gán chính xác để tối ưu hiệu năng
            if (Vector3.Distance(transform.localScale, targetScale) < 0.001f)
            {
                transform.localScale = targetScale;
            }
        }
    }

    /// <summary>
    /// Khởi tạo dữ liệu hiển thị cho Thẻ Action Bar.
    /// </summary>
    /// <param name="hero">Tướng cần hiển thị</param>
    /// <param name="currentTurn">Có phải đang là lượt hành động của tướng này không</param>
    /// <param name="ultimate">Có phải lượt Tuyệt Kỹ ưu tiên chen ngang hay không</param>
    /// <param name="scaleMultiplier">Hệ số phóng to khi là lượt hiện tại</param>
    /// <param name="animate">Có chạy hiệu ứng phóng to mượt mà hay áp dụng ngay lập tức</param>
    public void Initialize(HeroCombatController hero, bool currentTurn, bool ultimate = false, float scaleMultiplier = 1.25f, bool animate = true)
    {
        EnsureReferences();

        TargetHero = hero;
        activeScaleMultiplier = Mathf.Max(1.0f, scaleMultiplier);
        team = hero != null ? hero.Team : TeamSide.Ally;

        // 1. Cập nhật Avatar của Tướng
        UpdateAvatarDisplay();

        // 2. Cập nhật trạng thái Tuyệt Kỹ ưu tiên (ULT Badge & Viền Vàng Ánh Lửa)
        SetUltimateState(ultimate);

        // 3. Cập nhật trạng thái phóng to lượt đi
        SetCurrentTurn(currentTurn, animate);
    }

    /// <summary>
    /// Thiết lập trạng thái Tuyệt Kỹ ưu tiên (Hiển thị nhãn ULT & viền ánh lửa).
    /// </summary>
    public void SetUltimateState(bool ultimate)
    {
        isUltimate = ultimate;

        if (isUltimate)
        {
            EnsureUltimateBadge();
            if (ultimateBadgeObj != null)
            {
                ultimateBadgeObj.SetActive(true);
            }

            if (cardFrameImage != null)
            {
                cardFrameImage.color = ultimateFrameColor;
            }
        }
        else
        {
            if (ultimateBadgeObj != null)
            {
                ultimateBadgeObj.SetActive(false);
            }

            if (cardFrameImage != null)
            {
                cardFrameImage.color = defaultFrameColor;
            }
        }
    }

    /// <summary>
    /// Thiết lập trạng thái lượt hành động (Phóng to / Thu nhỏ).
    /// </summary>
    public void SetCurrentTurn(bool currentTurn, bool animate = true)
    {
        isCurrentTurn = currentTurn;

        if (isCurrentTurn)
        {
            // Phóng to đồng đều cả 3 trục (Uniform Scaling) -> ĐÚNG TỶ LỆ BAN ĐẦU 100%
            targetScale = originalBaseScale * activeScaleMultiplier;

            // Đưa lên lớp Sorting cao hơn để đè lên các thẻ xung quanh
            if (overrideCanvas != null)
            {
                overrideCanvas.overrideSorting = true;
                overrideCanvas.sortingOrder = 25;
            }
        }
        else
        {
            // Trở về tỷ lệ gốc ban đầu
            targetScale = originalBaseScale;

            // Trả lại Sorting Order bình thường
            if (overrideCanvas != null)
            {
                overrideCanvas.overrideSorting = false;
                overrideCanvas.sortingOrder = 0;
            }
        }

        if (!animate)
        {
            transform.localScale = targetScale;
        }
    }

    /// <summary>
    /// Cập nhật ảnh đại diện của nhân vật từ BaseStats.
    /// </summary>
    public void UpdateAvatarDisplay()
    {
        if (avatarImage == null) return;

        Sprite avatarSprite = null;

        if (TargetHero != null)
        {
            if (TargetHero.BaseStats != null && TargetHero.BaseStats.AvatarImage != null)
            {
                avatarSprite = TargetHero.BaseStats.AvatarImage;
            }
            else
            {
                // Fallback nếu có component HeroCombatController khác hoặc stats runtime
                var stats = TargetHero.GetComponent<HeroCombatController>()?.BaseStats;
                if (stats != null && stats.AvatarImage != null)
                {
                    avatarSprite = stats.AvatarImage;
                }
            }
        }

        if (avatarSprite != null)
        {
            avatarImage.sprite = avatarSprite;
            avatarImage.enabled = true;
            avatarImage.color = Color.white;
        }
    }

    /// <summary>
    /// Tự động tìm và gán các thành phần UI cần thiết nếu chưa được kéo vào Inspector.
    /// </summary>
    public void EnsureReferences()
    {
        if (rectTransform == null)
        {
            rectTransform = GetComponent<RectTransform>();
        }

        if (cardFrameImage == null)
        {
            cardFrameImage = GetComponent<Image>();
        }

        if (cardFrameImage != null && !hasSavedDefaultColor && !isUltimate)
        {
            defaultFrameColor = cardFrameImage.color;
            hasSavedDefaultColor = true;
        }

        if (ultimateBadgeObj == null)
        {
            Transform existingBadge = transform.Find("UltimateBadge");
            if (existingBadge != null)
            {
                ultimateBadgeObj = existingBadge.gameObject;
                ultimateBadgeText = existingBadge.GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }

        if (avatarImage == null)
        {
            Transform avatarTransform = transform.Find("Avatar");
            if (avatarTransform != null)
            {
                avatarImage = avatarTransform.GetComponent<Image>();
            }
            else
            {
                // Thử tìm trong tất cả con
                avatarImage = GetComponentInChildren<Image>(true);
                if (avatarImage == cardFrameImage && transform.childCount > 0)
                {
                    // Lấy Image của con đầu tiên nếu có
                    avatarImage = transform.GetChild(0).GetComponent<Image>();
                }
            }
        }

        // Đảm bảo có Canvas phụ để xử lý Sorting Order đè lên các thẻ khác khi phóng to
        if (overrideCanvas == null)
        {
            overrideCanvas = GetComponent<Canvas>();
            if (overrideCanvas == null)
            {
                overrideCanvas = gameObject.AddComponent<Canvas>();
            }
        }

        if (graphicRaycaster == null)
        {
            graphicRaycaster = GetComponent<GraphicRaycaster>();
            if (graphicRaycaster == null)
            {
                graphicRaycaster = gameObject.AddComponent<GraphicRaycaster>();
            }
        }

        // Gán Button click nếu người chơi muốn click chọn thẻ
        Button btn = GetComponent<Button>();
        if (btn != null)
        {
            btn.onClick.RemoveListener(HandleClick);
            btn.onClick.AddListener(HandleClick);
        }
    }

    /// <summary>
    /// Đảm bảo thẻ có GameObject huy hiệu 'ULT'. Nếu prefab chưa có sẵn thì tự động tạo một badge gọn gàng.
    /// </summary>
    public void EnsureUltimateBadge()
    {
        if (ultimateBadgeObj != null) return;

        Transform existingBadge = transform.Find("UltimateBadge");
        if (existingBadge != null)
        {
            ultimateBadgeObj = existingBadge.gameObject;
            ultimateBadgeText = existingBadge.GetComponentInChildren<TextMeshProUGUI>(true);
            return;
        }

        // Tạo Badge UI động (Pill shape với nền cam rực lửa và chữ 'ULT')
        GameObject badgeObj = new GameObject("UltimateBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        badgeObj.transform.SetParent(transform, false);

        RectTransform rt = badgeObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-4f, -4f);
        rt.sizeDelta = new Vector2(48f, 20f);

        Image bg = badgeObj.GetComponent<Image>();
        bg.color = new Color(0.96f, 0.35f, 0.05f, 0.95f); // Cam ánh lửa rực rỡ
        bg.raycastTarget = false;

        GameObject textObj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(badgeObj.transform, false);

        RectTransform textRt = textObj.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.sizeDelta = Vector2.zero;

        TextMeshProUGUI label = textObj.GetComponent<TextMeshProUGUI>();
        label.text = "ULT";
        label.fontSize = 12f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;

        ultimateBadgeObj = badgeObj;
        ultimateBadgeText = label;
    }

    private void HandleClick()
    {
        OnCardClicked?.Invoke(this, TargetHero);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureReferences();
    }
#endif
}
