using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Controller] Quản lý Lưới Thiết Lập Đội Hình 3x3 và điều phối toàn bộ các Tướng tham gia kéo thả.
/// <para>
/// - Quản lý 9 ô <see cref="FormationSlotView"/> và Model <see cref="FormationGrid"/>.
/// - Tự động tìm ô gần nhất khi thả chuột, hít vào tâm ô.
/// - Xử lý Hoán Đổi Vị Trí (Swap) thông minh khi thả đè lên tướng khác.
/// - Tự động lưu trữ đội hình qua <see cref="FormationStorageService"/> để xuất trận trong CombatSystemDemo.
/// </para>
/// </summary>
public class FormationGridController : MonoBehaviour
{
    [Header("── Danh Sách 9 Ô Trên Lưới 3x3 ──────────────")]
    [Tooltip("Danh sách 9 ô trên lưới (nếu để trống script sẽ tự động quét trong các GameObject con)")]
    [SerializeField] private List<FormationSlotView> slotViews = new List<FormationSlotView>();

    [Header("── Khoảng Cách Hít Vào Ô (Snap Distance) ───")]
    [Tooltip("Khoảng cách tối đa để nhân vật nhận diện và hít vào ô")]
    [SerializeField] private float snapDistance = 3.0f;

    [Header("── Cấu Hình Tướng Có Sẵn Trong Dự Án ───────")]
    [Tooltip("Các asset HeroStats có thể xuất hiện trong game để tra cứu")]
    [SerializeField] private List<HeroStats> availableHeroes = new List<HeroStats>();

    public FormationGrid FormationGrid { get; private set; }

    private FormationSlotView currentlyHoveredSlot;
    private readonly Dictionary<FormationSlotView, DraggableHero> slotOccupantMap = new Dictionary<FormationSlotView, DraggableHero>();

    private void Awake()
    {
        // 1. Tự động thu thập các ô SlotView nếu chưa gán Inspector
        if (slotViews == null || slotViews.Count == 0)
        {
            slotViews = new List<FormationSlotView>(GetComponentsInChildren<FormationSlotView>());
            if (slotViews.Count == 0)
            {
                slotViews = new List<FormationSlotView>(FindObjectsByType<FormationSlotView>());
            }
        }

        // 2. Khởi tạo Model Lưới 3x3
        FormationGrid = new FormationGrid(3, 3, maxHeroes: 5);
    }

    private void Start()
    {
        // 3. Tự động nạp đội hình đã lưu (nếu có)
        LoadSavedFormation();
    }

    // ── KÉO THẢ TỪ DRAGGABLE HERO ────────────────────────────────────────────

    /// <summary>
    /// Bắt đầu nhấc tướng lên kéo.
    /// </summary>
    public void OnHeroDragStart(DraggableHero hero)
    {
        ClearAllSlotHovers();
        UpdateBlockedSlots(hero);
    }

    /// <summary>
    /// Cập nhật trạng thái đỏ (Blocked) cho các ô không hợp lệ:
    /// Nếu kéo một tướng từ ngoài hàng chờ khi đội hình đã đủ 5 tướng, tất cả các ô trống còn lại sẽ hóa đỏ.
    /// </summary>
    public void UpdateBlockedSlots(DraggableHero hero)
    {
        bool isFull = (FormationGrid != null && FormationGrid.IsFull) || slotOccupantMap.Count >= (FormationGrid != null ? FormationGrid.MaxHeroes : 5);
        bool isBenchHero = hero != null && hero.CurrentSlot == null;

        // Nếu là tướng ngoài hàng chờ và đội hình đã đủ 5 tướng -> khóa tất cả các ô trống
        bool shouldBlockEmptySlots = isBenchHero && isFull;

        foreach (var slot in slotViews)
        {
            if (slot == null) continue;

            // "Mấy ô còn lại" (các ô trống chưa có tướng đứng) sẽ hóa đỏ
            if (shouldBlockEmptySlots && !slot.IsOccupied)
            {
                slot.SetBlocked(true);
            }
            else
            {
                slot.SetBlocked(false);
            }
        }
    }

    /// <summary>
    /// Xóa trạng thái đỏ (Blocked) trên tất cả các ô trên lưới.
    /// </summary>
    public void ClearAllSlotBlocked()
    {
        foreach (var slot in slotViews)
        {
            if (slot != null)
            {
                slot.SetBlocked(false);
            }
        }
    }

    /// <summary>
    /// Đang kéo rê tướng trên sàn 3D.
    /// </summary>
    public void OnHeroDragging(DraggableHero hero, Ray ray, Vector3 floorPos)
    {
        FormationSlotView closestSlot = GetSlotUnderPointer(ray, floorPos, snapDistance);

        if (closestSlot != currentlyHoveredSlot)
        {
            if (currentlyHoveredSlot != null)
            {
                currentlyHoveredSlot.SetHovered(false);
            }

            currentlyHoveredSlot = closestSlot;

            if (currentlyHoveredSlot != null)
            {
                currentlyHoveredSlot.SetHovered(true);
            }
        }
    }

    /// <summary>
    /// Khi thả chuột hoặc nhấp đặt tướng.
    /// </summary>
    public void OnHeroDragEnd(DraggableHero hero, Ray ray, Vector3 floorPos)
    {
        ClearAllSlotHovers();

        FormationSlotView targetSlot = GetSlotUnderPointer(ray, floorPos, snapDistance);

        // Trường hợp 1: Thả trúng một ô hợp lệ trên lưới -> Luôn hít vào chính giữa ô
        if (targetSlot != null)
        {
            PlaceHeroToSlot(hero, targetSlot);
        }
        else
        {
            // Trường hợp 2: Thả ra ngoài lưới -> Gỡ khỏi trận hình và đưa về hàng chờ
            RemoveHeroFromFormation(hero);
        }

        ClearAllSlotBlocked();
    }

    /// <summary>
    /// Gỡ Tướng ra khỏi đội hình và trả về vị trí hàng chờ khi ném ra ngoài Lưới.
    /// </summary>
    public void RemoveHeroFromFormation(DraggableHero hero)
    {
        FormationSlotView oldSlot = hero.CurrentSlot;
        if (oldSlot != null)
        {
            slotOccupantMap.Remove(oldSlot);
            oldSlot.SetOccupied(false);
            FormationGrid.RemoveAt(oldSlot.Row, oldSlot.Column);
            hero.CurrentSlot = null;

            Debug.Log($"🗑️ [Formation] Đã gỡ {hero.HeroId} khỏi đội hình (thả ra ngoài ô {oldSlot.Position}).");

            // Tự động lưu lại đội hình đã cập nhật
            SaveCurrentFormation();
        }

        // Trả nhân vật về vị trí hàng chờ ban đầu
        hero.MoveToPosition(hero.DefaultBenchPosition);
    }

    /// <summary>
    /// Gán hoặc hoán đổi vị trí tướng vào ô đích.
    /// </summary>
    public void PlaceHeroToSlot(DraggableHero hero, FormationSlotView targetSlot)
    {
        if (hero == null || targetSlot == null) return;

        FormationSlotView oldSlot = hero.CurrentSlot;

        // Nếu thả lại đúng ô đang đứng
        if (oldSlot == targetSlot)
        {
            hero.SnapToSlot(targetSlot);
            return;
        }

        // Kiểm tra xem ô đích đã có tướng nào khác đang đứng chưa
        slotOccupantMap.TryGetValue(targetSlot, out DraggableHero existingHero);

        // ── CHẶN THÊM TƯỚNG THỨ 6: ĐỘI HÌNH ĐÃ ĐẦY VÀ THẢ VÀO Ô TRỐNG ──
        bool isFull = (FormationGrid != null && FormationGrid.IsFull) || slotOccupantMap.Count >= (FormationGrid != null ? FormationGrid.MaxHeroes : 5);
        if (oldSlot == null && existingHero == null && (targetSlot.IsBlocked || isFull))
        {
            Debug.LogWarning($"⛔ [Formation] Đội hình đã đạt giới hạn tối đa ({FormationGrid?.MaxHeroes ?? 5} tướng). Không thể thêm {hero.HeroId} vào ô {targetSlot.Position}! Tướng tự động trả về hàng chờ.");
            hero.ReturnToPreviousPosition(true);
            return;
        }

        if (existingHero != null && existingHero != hero)
        {
            // ── TRƯỜNG HỢP HOÁN ĐỔI HOẶC THAY THẾ TƯỚNG ──
            if (oldSlot != null)
            {
                // Hero 1 từ oldSlot đổi sang targetSlot, Hero 2 từ targetSlot dời về oldSlot
                slotOccupantMap[oldSlot] = existingHero;
                slotOccupantMap[targetSlot] = hero;

                existingHero.SnapToSlot(oldSlot);
                hero.SnapToSlot(targetSlot);

                oldSlot.SetOccupied(true);
                targetSlot.SetOccupied(true);

                FormationGrid?.SwapSlots(oldSlot.Row, oldSlot.Column, targetSlot.Row, targetSlot.Column);
                Debug.Log($"🔄 [Formation] Hoán đổi vị trí: {hero.HeroId} [{targetSlot.Position}] ⇄ {existingHero.HeroId} [{oldSlot.Position}]");
            }
            else
            {
                // Hero 1 kéo từ ngoài vào ô đã có người -> Đẩy Hero cũ ra ngoài về hàng chờ
                bool assignSuccess = false;
                if (FormationGrid != null)
                {
                    assignSuccess = hero.HeroStats != null
                        ? FormationGrid.AssignHero(hero.HeroStats, targetSlot.Row, targetSlot.Column)
                        : FormationGrid.AssignHero(hero.HeroId, targetSlot.Row, targetSlot.Column);
                }
                else
                {
                    assignSuccess = true;
                }

                if (assignSuccess)
                {
                    slotOccupantMap[targetSlot] = hero;
                    existingHero.CurrentSlot = null;
                    existingHero.MoveToPosition(existingHero.DefaultBenchPosition);

                    hero.SnapToSlot(targetSlot);
                    targetSlot.SetOccupied(true);

                    Debug.Log($"➡️ [Formation] Đặt {hero.HeroId} vào ô {targetSlot.Position} (Đẩy {existingHero.HeroId} về hàng chờ)");
                }
                else
                {
                    Debug.LogWarning($"⛔ [Formation] Không thể thay thế tướng {hero.HeroId} vào ô {targetSlot.Position}. Trả về vị trí cũ.");
                    hero.ReturnToPreviousPosition(true);
                    return;
                }
            }
        }
        else
        {
            // ── TRƯỜNG HỢP Ô TRỐNG ──
            bool assignSuccess = false;
            if (FormationGrid != null)
            {
                assignSuccess = hero.HeroStats != null
                    ? FormationGrid.AssignHero(hero.HeroStats, targetSlot.Row, targetSlot.Column)
                    : FormationGrid.AssignHero(hero.HeroId, targetSlot.Row, targetSlot.Column);
            }
            else
            {
                assignSuccess = true;
            }

            if (!assignSuccess)
            {
                Debug.LogWarning($"⛔ [Formation] Không thể gán {hero.HeroId} vào ô {targetSlot.Position}. Trả về vị trí cũ.");
                hero.ReturnToPreviousPosition(true);
                return;
            }

            if (oldSlot != null)
            {
                slotOccupantMap.Remove(oldSlot);
                oldSlot.SetOccupied(false);
            }

            slotOccupantMap[targetSlot] = hero;
            hero.SnapToSlot(targetSlot);
            targetSlot.SetOccupied(true);

            Debug.Log($"✅ [Formation] Đặt thành công {hero.HeroId} vào {targetSlot.Position}");
        }

        // Tự động lưu cấu hình đội hình mỗi khi có thay đổi
        SaveCurrentFormation();
    }

    /// <summary>
    /// Xác định ô đang trỏ vào bằng Raycast trực tiếp vào Collider của ô (chính xác 100%),
    /// nếu trượt thì tìm ô có tâm gần nhất trên mặt sàn 3D.
    /// </summary>
    public FormationSlotView GetSlotUnderPointer(Ray ray, Vector3 floorPoint, float maxDistance = 3.0f)
    {
        // 1. Ưu tiên: Raycast trực tiếp trúng Collider của FormationSlotView
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f);
        foreach (var hit in hits)
        {
            var slot = hit.collider.GetComponentInParent<FormationSlotView>();
            if (slot == null) slot = hit.collider.GetComponent<FormationSlotView>();
            if (slot != null)
            {
                if (!slotViews.Contains(slot))
                {
                    slotViews.Add(slot);
                }
                return slot;
            }
        }

        // 2. Fallback: Tìm ô gần nhất theo khoảng cách tâm ô trên mặt sàn XZ
        return GetClosestSlot(floorPoint, maxDistance);
    }

    /// <summary>
    /// Tìm ô gần nhất với tọa độ sàn điểm thả.
    /// </summary>
    public FormationSlotView GetClosestSlot(Vector3 floorPoint, float maxDistance)
    {
        FormationSlotView closest = null;
        float minDst = maxDistance;

        foreach (var slot in slotViews)
        {
            if (slot == null) continue;
            Vector3 slotCenter = slot.GetSnapPosition();
            float dst = Vector2.Distance(new Vector2(floorPoint.x, floorPoint.z), new Vector2(slotCenter.x, slotCenter.z));
            if (dst < minDst)
            {
                minDst = dst;
                closest = slot;
            }
        }

        return closest;
    }

    /// <summary>
    /// Tìm FormationSlotView theo tọa độ Row và Column.
    /// </summary>
    public FormationSlotView GetSlotView(int row, int col)
    {
        return slotViews.Find(s => s != null && s.Row == row && s.Column == col);
    }

    public void ClearAllSlotHovers()
    {
        currentlyHoveredSlot = null;
        foreach (var slot in slotViews)
        {
            if (slot != null) slot.SetHovered(false);
        }
    }

    // ── LƯU & NẠP ĐỘI HÌNH ───────────────────────────────────────────────────

    /// <summary>
    /// Lưu sơ đồ đội hình hiện tại xuống PlayerPrefs (Storage Service).
    /// </summary>
    [ContextMenu("💾 Lưu Đội Hình Ngay Lập Tức")]
    public void SaveCurrentFormation()
    {
        if (FormationGrid != null)
        {
            FormationStorageService.SaveFormation(FormationGrid);
        }
    }

    /// <summary>
    /// Nạp cấu hình đội hình đã lưu từ trước và xếp các tướng lên ô tương ứng.
    /// </summary>
    [ContextMenu("📂 Tải Lại Đội Hình Đã Lưu")]
    public void LoadSavedFormation()
    {
        if (!FormationStorageService.HasSavedFormation()) return;

        SavedFormationData savedData = FormationStorageService.LoadFormation();
        if (savedData == null || savedData.slots == null || savedData.slots.Count == 0) return;

        Debug.Log($"📂 [Formation] Đang nạp {savedData.slots.Count} vị trí tướng đã lưu từ trước...");

        // Quét tất cả các DraggableHero đang có trong Scene
        DraggableHero[] heroesInScene = FindObjectsByType<DraggableHero>();

        foreach (var savedSlot in savedData.slots)
        {
            FormationSlotView targetView = GetSlotView(savedSlot.row, savedSlot.column);
            if (targetView == null) continue;

            // Tìm DraggableHero khớp với heroId
            DraggableHero matchingHero = null;
            foreach (var h in heroesInScene)
            {
                if (h.HeroId == savedSlot.heroId || (h.HeroStats != null && h.HeroStats.HeroId == savedSlot.heroId))
                {
                    matchingHero = h;
                    break;
                }
            }

            if (matchingHero != null)
            {
                PlaceHeroToSlot(matchingHero, targetView);
            }
        }
    }

    [ContextMenu("📋 In Sơ Đồ Đội Hình")]
    public void PrintFormationAscii()
    {
        if (FormationGrid != null)
        {
            Debug.Log(FormationGrid.GetAsciiFormationView());
        }
    }

    [ContextMenu("🗑️ Xóa Đội Hình Đã Lưu")]
    public void ClearSavedFormation()
    {
        FormationStorageService.ClearSavedFormation();
        if (FormationGrid != null)
        {
            FormationGrid.ClearFormation();
        }
        slotOccupantMap.Clear();
        foreach (var slot in slotViews)
        {
            if (slot != null)
            {
                slot.SetOccupied(false);
                slot.SetBlocked(false);
            }
        }
    }

#if UNITY_EDITOR
    /// <summary>
    /// Tiện ích tự động tạo nhanh 9 ô mẫu trên Hierarchy để người dùng không cần tạo thủ công từng ô.
    /// </summary>
    [ContextMenu("⚡ Tự Động Tạo 9 Ô Slot Mẫu (3x3)")]
    public void GenerateSampleSlotViews()
    {
        // 1. Xóa các ô cũ nếu có trong danh sách con
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i);
            if (child.GetComponent<FormationSlotView>() != null)
            {
                DestroyImmediate(child.gameObject);
            }
        }
        slotViews.Clear();

        // 2. Tạo 9 ô theo lưới 3x3 (Khoảng cách 2m)
        float spacing = 2.0f;
        string[] rowNames = { "Front", "Mid", "Back" };
        string[] colNames = { "Left", "Mid", "Right" };

        for (int r = 0; r < 3; r++)
        {
            for (int c = 0; c < 3; c++)
            {
                GameObject slotObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slotObj.name = $"Slot_R{r}_{rowNames[r]}_C{c}_{colNames[c]}";
                slotObj.transform.SetParent(transform);

                // Căn chỉnh vị trí tương đối
                float posX = (c - 1) * spacing;
                float posZ = (1 - r) * spacing;
                slotObj.transform.localPosition = new Vector3(posX, 0.02f, posZ);
                slotObj.transform.localScale = new Vector3(1.6f, 0.04f, 1.6f);

                var boxCol = slotObj.GetComponent<BoxCollider>();
                if (boxCol != null) boxCol.isTrigger = true;

                var slotView = slotObj.AddComponent<FormationSlotView>();
                slotView.SetGridPosition(r, c);
                slotViews.Add(slotView);

                UnityEditor.EditorUtility.SetDirty(slotView);
            }
        }

        UnityEditor.EditorUtility.SetDirty(gameObject);
        Debug.Log("⚡ [FormationGridController] Đã tự động tạo thành công 9 ô Slot 3x3 mẫu! Bạn có thể kéo thả căn chỉnh theo mô hình.");
    }
#endif
}
