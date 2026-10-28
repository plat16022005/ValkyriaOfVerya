using UnityEngine;

/// <summary>
/// [View] Đại diện cho 1 ô trực quan trong không gian 3D trên Lưới Thiết Lập Đội Hình (3x3).
/// <para>
/// - Quản lý vị trí Row (0: Hàng Trước, 1: Hàng Giữa, 2: Hàng Sau) và Column (0: Trái, 1: Giữa, 2: Phải).
/// - Cung cấp tọa độ tâm ô (Snap Point) để gắn tướng ngay ngắn.
/// - Hiệu ứng đổi màu viền / ánh sáng khi con trỏ rê tướng qua (Hover).
/// </para>
/// </summary>
[SelectionBase]
public class FormationSlotView : MonoBehaviour
{
    [Header("── Tọa Độ Ô Trên Lưới 3x3 ──────────────────")]
    [Tooltip("Hàng ngang: 0 = Hàng Trước (Front), 1 = Hàng Giữa (Mid), 2 = Hàng Sau (Back)")]
    [Range(0, 2)]
    [SerializeField] private int row = 0;

    [Tooltip("Cột dọc: 0 = Trái (Left), 1 = Giữa (Mid), 2 = Phải (Right)")]
    [Range(0, 2)]
    [SerializeField] private int column = 0;

    [Header("── Căn Chỉnh Vị Trí Snap ───────────────────")]
    [Tooltip("Khoảng lệch Y để nhân vật đứng chuẩn trên mặt sàn")]
    [SerializeField] private Vector3 snapOffset = new Vector3(0, 0.05f, 0);

    [Header("── Hiệu Ứng Trực Quan (Highlight / Hover) ───")]
    [Tooltip("Renderer của ô (nếu để trống, script sẽ tự lấy Renderer trên GameObject hoặc con)")]
    [SerializeField] private Renderer slotRenderer;

    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.2f);
    [SerializeField] private Color hoverColor = new Color(0f, 0.9f, 1f, 0.8f);    // Neon Cyan
    [SerializeField] private Color occupiedColor = new Color(0.2f, 1f, 0.4f, 0.6f); // Neon Green
    [SerializeField] private Color blockedColor = new Color(1f, 0.2f, 0.2f, 0.5f); // Neon Red Cảnh Báo (Đội hình đã đầy)
    [SerializeField] private Color blockedHoverColor = new Color(1f, 0.1f, 0.1f, 0.9f); // Neon Red Sáng Rực (Rê chuột vào ô bị chặn)

    public int Row => row;
    public int Column => column;
    public GridPosition Position => new GridPosition(row, column);
    public bool IsOccupied { get; private set; }
    public bool IsHovered { get; private set; }
    public bool IsBlocked { get; private set; }

    private Material dynamicMaterial;
    private static readonly int BaseColorProperty = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorProperty = Shader.PropertyToID("_Color");

    private void Awake()
    {
        EnsureColorDefaults();

        if (slotRenderer == null)
        {
            slotRenderer = GetComponent<Renderer>();
            if (slotRenderer == null)
            {
                slotRenderer = GetComponentInChildren<Renderer>();
            }
        }

        if (slotRenderer != null)
        {
            // Tạo bản sao material runtime để không làm bẩn file Asset
            dynamicMaterial = slotRenderer.material;
            UpdateVisual();
        }
    }

    private void EnsureColorDefaults()
    {
        if (blockedColor.a <= 0.001f) blockedColor = new Color(1f, 0.2f, 0.2f, 0.5f);
        if (blockedHoverColor.a <= 0.001f) blockedHoverColor = new Color(1f, 0.1f, 0.1f, 0.9f);
    }

    /// <summary>
    /// Thiết lập tọa độ hàng/cột từ code nếu cần.
    /// </summary>
    public void SetGridPosition(int r, int c)
    {
        row = Mathf.Clamp(r, 0, 2);
        column = Mathf.Clamp(c, 0, 2);
    }

    /// <summary>
    /// Lấy tọa độ tâm để tướng hít vào khi thả chuột.
    /// </summary>
    public Vector3 GetSnapPosition()
    {
        return transform.position + snapOffset;
    }

    /// <summary>
    /// Kích hoạt trạng thái đang rê chuột / kéo tướng lướt qua ô.
    /// </summary>
    public void SetHovered(bool hovered)
    {
        if (IsHovered == hovered) return;
        IsHovered = hovered;
        UpdateVisual();
    }

    /// <summary>
    /// Cập nhật trạng thái ô đang có tướng đứng hay đang trống.
    /// </summary>
    public void SetOccupied(bool occupied)
    {
        IsOccupied = occupied;
        UpdateVisual();
    }

    /// <summary>
    /// Kích hoạt trạng thái ô bị khóa / không thể đặt thêm tướng (ví dụ: kéo tướng thứ 6 khi đội hình đã đầy).
    /// </summary>
    public void SetBlocked(bool blocked)
    {
        if (IsBlocked == blocked) return;
        IsBlocked = blocked;
        UpdateVisual();
    }

    private void UpdateVisual()
    {
        EnsureColorDefaults();

        if (dynamicMaterial == null && slotRenderer != null)
        {
            dynamicMaterial = slotRenderer.material;
        }

        if (dynamicMaterial == null) return;

        Color targetColor = normalColor;
        if (IsBlocked)
        {
            targetColor = IsHovered ? blockedHoverColor : blockedColor;
        }
        else if (IsHovered)
        {
            targetColor = hoverColor;
        }
        else if (IsOccupied)
        {
            targetColor = occupiedColor;
        }

        if (dynamicMaterial.HasProperty(BaseColorProperty))
        {
            dynamicMaterial.SetColor(BaseColorProperty, targetColor);
        }
        else if (dynamicMaterial.HasProperty(ColorProperty))
        {
            dynamicMaterial.SetColor(ColorProperty, targetColor);
        }
    }

    private void OnDestroy()
    {
        if (dynamicMaterial != null)
        {
            Destroy(dynamicMaterial);
        }
    }

    private void OnDrawGizmos()
    {
        if (IsBlocked) Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.7f);
        else Gizmos.color = IsOccupied ? new Color(0.2f, 1f, 0.4f, 0.7f) : new Color(0f, 0.8f, 1f, 0.5f);
        Gizmos.DrawWireCube(GetSnapPosition(), new Vector3(0.9f, 0.05f, 0.9f));

#if UNITY_EDITOR
        string rowText = row == 0 ? "Front" : (row == 1 ? "Mid" : "Back");
        string colText = column == 0 ? "Left" : (column == 1 ? "Mid" : "Right");
        UnityEditor.Handles.Label(GetSnapPosition() + Vector3.up * 0.2f, $"[R{row}:{rowText}, C{column}:{colText}]");
#endif
    }
}
