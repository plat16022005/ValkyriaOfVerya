using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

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

    [Header("── Danh Sách Ánh Xạ Tướng (Hero Mappings) ─────")]
    [Tooltip("Danh sách ánh xạ giữa Hero ID, ScriptableObject chỉ số và Prefab nhân vật 3D")]
    [SerializeField] private List<HeroPrefabMapping> heroMappings = new List<HeroPrefabMapping>();

    [Header("── Cấu Hình Tướng Có Sẵn Trong Dự Án ───────")]
    [Tooltip("Các asset HeroStats có thể xuất hiện trong game để tra cứu")]
    [SerializeField] private List<HeroStats> availableHeroes = new List<HeroStats>();

    public static FormationGridController Instance { get; private set; }
    public FormationGrid FormationGrid { get; private set; }
    public List<HeroPrefabMapping> HeroMappings => heroMappings;
    public int MaxHeroes => FormationGrid != null ? FormationGrid.MaxHeroes : 5;
    public int GetOccupiedCount() => FormationGrid != null ? FormationGrid.OccupiedCount : slotOccupantMap.Count;
    public int SelectedTeamIndex { get; private set; } = 1;
    public int ActiveTeamIndex => FormationStorageService.GetActiveTeamIndex();
    public bool IsSelectedTeamActive => SelectedTeamIndex == ActiveTeamIndex;
    public bool IsArenaMode => ArenaBattleContext.IsEditingArenaFormationInSetupGrid;

    public event System.Action OnFormationChanged;
    public static event System.Action<string, int, int> OnHeroPlacedInSlot;

    private static bool hasTutorialDragLock = false;
    private static string tutorialLockedHeroId = "";
    private static int tutorialLockedTargetRow = -1;
    private static int tutorialLockedTargetCol = -1;

    public static bool HasTutorialDragLock => hasTutorialDragLock;

    public static void SetTutorialDragConstraint(string heroId, int targetRow = -1, int targetCol = -1)
    {
        hasTutorialDragLock = !string.IsNullOrWhiteSpace(heroId);
        tutorialLockedHeroId = hasTutorialDragLock ? heroId.Trim() : "";
        tutorialLockedTargetRow = hasTutorialDragLock ? targetRow : -1;
        tutorialLockedTargetCol = hasTutorialDragLock ? targetCol : -1;

        if (Instance != null)
        {
            if (hasTutorialDragLock) Instance.ApplyTutorialConstraintVisuals();
            else Instance.ClearTutorialConstraintVisuals();
        }
    }

    public static void ClearTutorialDragConstraint()
    {
        if (!hasTutorialDragLock) return;
        hasTutorialDragLock = false;
        tutorialLockedHeroId = "";
        tutorialLockedTargetRow = -1;
        tutorialLockedTargetCol = -1;
        if (Instance != null)
        {
            Instance.ClearTutorialConstraintVisuals();
        }
    }

    public static bool IsTutorialHeroDragAllowed(string heroId)
    {
        if (!hasTutorialDragLock) return true;
        if (string.IsNullOrWhiteSpace(heroId)) return false;
        return string.Equals(NormalizeTutorialHeroKey(heroId), NormalizeTutorialHeroKey(tutorialLockedHeroId), System.StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsTutorialSlotAllowed(int row, int col)
    {
        if (!hasTutorialDragLock) return true;
        if (tutorialLockedTargetRow >= 0 && tutorialLockedTargetCol >= 0)
        {
            return row == tutorialLockedTargetRow && col == tutorialLockedTargetCol;
        }
        if (Instance != null)
        {
            var slotView = Instance.GetSlotView(row, col);
            return slotView != null && !slotView.IsOccupied;
        }
        return true;
    }

    private static string NormalizeTutorialHeroKey(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return string.Empty;
        string trimmed = heroId.Trim().ToLowerInvariant();
        return trimmed.StartsWith("hero_", System.StringComparison.Ordinal)
            ? trimmed.Substring("hero_".Length)
            : trimmed;
    }

    public void ApplyTutorialConstraintVisuals()
    {
        if (!hasTutorialDragLock || slotViews == null) return;
        bool hasExactTarget = tutorialLockedTargetRow >= 0 && tutorialLockedTargetCol >= 0;
        foreach (var slot in slotViews)
        {
            if (slot == null) continue;
            bool isTarget = hasExactTarget
                ? (slot.Row == tutorialLockedTargetRow && slot.Column == tutorialLockedTargetCol)
                : !slot.IsOccupied;
            slot.SetBlocked(!isTarget);
            slot.SetHovered(isTarget);
        }
    }

    public void ClearTutorialConstraintVisuals()
    {
        ClearAllSlotBlocked();
        ClearAllSlotHovers();
    }

    private FormationSlotView currentlyHoveredSlot;
    private readonly Dictionary<FormationSlotView, DraggableHero> slotOccupantMap = new Dictionary<FormationSlotView, DraggableHero>();
    private readonly Dictionary<int, string> savedSlotSnapshot = new Dictionary<int, string>();
    private bool isLoadingFormation = false;
    private bool hasStarted = false;
    private bool hasLoadedInitialTeam = false;

    public void NotifyFormationChanged()
    {
        OnFormationChanged?.Invoke();
    }

    private void Awake()
    {
        Instance = this;

        // 1. Tự động thu thập các ô SlotView nếu chưa gán Inspector
        if (slotViews == null || slotViews.Count == 0)
        {
            slotViews = new List<FormationSlotView>(GetComponentsInChildren<FormationSlotView>());
            if (slotViews.Count == 0)
            {
                slotViews = new List<FormationSlotView>(FindObjectsByType<FormationSlotView>());
            }
        }

        // 2. Đăng ký các ScriptableObject local vào SystemConfigManager để tính lực chiến chuẩn
        if (availableHeroes != null && availableHeroes.Count > 0)
        {
            SystemConfigManager.Instance.RegisterLocalTemplates(availableHeroes);
        }

        if (heroMappings != null)
        {
            foreach (var m in heroMappings)
            {
                if (m != null && m.heroStats != null)
                {
                    SystemConfigManager.Instance.RegisterLocalTemplate(m.heroStats);
                }
            }
        }

        // 3. Khởi tạo Model Lưới 3x3
        FormationGrid = new FormationGrid(3, 3, maxHeroes: 5);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnEnable()
    {
        Instance = this;

        // Khi SetupGrid được mở lại từ trạng thái ẩn trong RAM (từ lần thứ 2 trở đi),
        // tự động đồng bộ lại đội hình mặc định và chỉ số mới nhất từ PlayerDataManager.
        if (hasStarted && PlayerDataManager.Instance != null && PlayerDataManager.Instance.IsDataLoaded)
        {
            SelectedTeamIndex = FormationStorageService.GetActiveTeamIndex();
            LoadSavedFormation();
            CleanupStrayBenchHeroes();
            NotifyFormationChanged();
        }
    }

    private void Start()
    {
        hasStarted = true;
        EnsureFormationInfoHUD();

        // Hỗ trợ trường hợp chạy trực tiếp Scene SetupGrid trong Editor chưa qua LoadingScene
        if (PlayerDataManager.Instance == null || !PlayerDataManager.Instance.IsDataLoaded)
        {
            Debug.Log("[FormationGridController] Chưa có dữ liệu Firebase trong RAM, đang tự động nạp từ Server...");
            PlayerLoadingFlowService.Instance.StartLoadingFlow(
                onProgress: null,
                onSuccess: () =>
                {
                    SelectedTeamIndex = FormationStorageService.GetActiveTeamIndex();
                    LoadSavedFormation();
                    CleanupStrayBenchHeroes();
                    NotifyFormationChanged();
                },
                onFailure: err =>
                {
                    Debug.LogWarning($"[FormationGridController] Không thể nạp từ Server ({err}), dùng dữ liệu hiện có.");
                    SelectedTeamIndex = FormationStorageService.GetActiveTeamIndex();
                    LoadSavedFormation();
                    CleanupStrayBenchHeroes();
                    NotifyFormationChanged();
                }
            );
            return;
        }

        // 4. Tự động nạp đội hình mặc định từ Singleton PlayerDataManager (Firebase)
        SelectedTeamIndex = FormationStorageService.GetActiveTeamIndex();
        LoadSavedFormation();

        // 5. Dọn dẹp bất kỳ tướng chờ nào còn sót lại trên scene mà chưa vào ô
        CleanupStrayBenchHeroes();

        NotifyFormationChanged();
    }

    private void EnsureFormationInfoHUD()
    {
        var sceneRoots = gameObject.scene.GetRootGameObjects();
        for (int i = 0; i < sceneRoots.Length; i++)
        {
            if (sceneRoots[i].GetComponentInChildren<FormationInfoHUDController>(true) != null)
                return;
        }

        GameObject panelObj = null;
        for (int i = 0; i < sceneRoots.Length; i++)
        {
            var transforms = sceneRoots[i].GetComponentsInChildren<Transform>(true);
            for (int t = 0; t < transforms.Length; t++)
            {
                if (transforms[t] != null && transforms[t].name == "PanelHeroInfoHUD")
                {
                    panelObj = transforms[t].gameObject;
                    break;
                }
            }
            if (panelObj != null) break;
        }

        if (panelObj != null)
        {
            panelObj.AddComponent<FormationInfoHUDController>();
        }
        else
        {
            gameObject.AddComponent<FormationInfoHUDController>();
        }
    }

    /// <summary>
    /// Tra cứu dữ liệu cấp độ và bậc sao thực tế của Tướng từ PlayerDataManager (Firebase).
    /// </summary>
    private UserHeroData ResolveUserHeroData(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return null;

        if (PlayerDataManager.Instance != null)
        {
            var hero = PlayerDataManager.Instance.GetHero(heroId);
            if (hero != null) return hero;
        }

        return new UserHeroData(heroId, level: 1, star: 1);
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
        if (hasTutorialDragLock)
        {
            ApplyTutorialConstraintVisuals();
            return;
        }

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
        if (hasTutorialDragLock)
        {
            ApplyTutorialConstraintVisuals();
            return;
        }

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

        if (hasTutorialDragLock)
        {
            if (hero == null || !IsTutorialHeroDragAllowed(hero.HeroId) || targetSlot == null || !IsTutorialSlotAllowed(targetSlot.Row, targetSlot.Column))
            {
                if (hero != null)
                {
                    if (hero.CurrentSlot != null)
                    {
                        hero.SnapToSlot(hero.CurrentSlot);
                    }
                    else
                    {
                        Destroy(hero.gameObject);
                        NotifyFormationChanged();
                    }
                }

                ApplyTutorialConstraintVisuals();
                return;
            }
        }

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

        if (hasTutorialDragLock)
        {
            ApplyTutorialConstraintVisuals();
        }
        else
        {
            ClearAllSlotBlocked();
        }
    }

    /// <summary>
    /// Gỡ Tướng ra khỏi đội hình và xóa bỏ mô hình 3D khỏi Scene khi ném ra ngoài Lưới.
    /// </summary>
    public void RemoveHeroFromFormation(DraggableHero hero)
    {
        if (hero == null) return;

        FormationSlotView oldSlot = hero.CurrentSlot;
        if (oldSlot != null)
        {
            slotOccupantMap.Remove(oldSlot);
            oldSlot.SetOccupied(false);
            FormationGrid?.RemoveAt(oldSlot.Row, oldSlot.Column);
            hero.CurrentSlot = null;

            Debug.Log($"🗑️ [Formation] Đã gỡ {hero.HeroId} khỏi đội hình (thả ra ngoài ô {oldSlot.Position}).");
        }

        // Tự động xóa đối tượng GameObject thay vì đưa về vị trí cũ (do chuyển qua cơ chế UI)
        Debug.Log($"🗑️ [Formation] Xóa tướng {hero.HeroId} khỏi Scene.");
        Destroy(hero.gameObject);

        NotifyFormationChanged();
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
            Debug.LogWarning($"⛔ [Formation] Đội hình đã đạt giới hạn tối đa ({FormationGrid?.MaxHeroes ?? 5} tướng). Không thể thêm {hero.HeroId} vào ô {targetSlot.Position}! Tướng tự động xóa.");
            Destroy(hero.gameObject);
            NotifyFormationChanged();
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
                // Hero 1 kéo từ UI vào ô đã có người -> Thay thế: Xóa tướng cũ trên ô
                bool assignSuccess = false;
                if (FormationGrid != null)
                {
                    UserHeroData userData = ResolveUserHeroData(hero.HeroId);
                    assignSuccess = hero.HeroStats != null
                        ? FormationGrid.AssignHero(hero.HeroStats, targetSlot.Row, targetSlot.Column, userData)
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
                    Destroy(existingHero.gameObject); // Xóa tướng cũ bị thay thế

                    hero.SnapToSlot(targetSlot);
                    targetSlot.SetOccupied(true);

                    Debug.Log($"➡️ [Formation] Đặt {hero.HeroId} vào ô {targetSlot.Position} (Thay thế và xóa tướng cũ {existingHero.HeroId})");
                }
                else
                {
                    Debug.LogWarning($"⛔ [Formation] Không thể thay thế tướng {hero.HeroId} vào ô {targetSlot.Position}. Tự động xóa.");
                    Destroy(hero.gameObject);
                    NotifyFormationChanged();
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
                UserHeroData userData = ResolveUserHeroData(hero.HeroId);
                assignSuccess = hero.HeroStats != null
                    ? FormationGrid.AssignHero(hero.HeroStats, targetSlot.Row, targetSlot.Column, userData)
                    : FormationGrid.AssignHero(hero.HeroId, targetSlot.Row, targetSlot.Column);
            }
            else
            {
                assignSuccess = true;
            }

            if (!assignSuccess)
            {
                Debug.LogWarning($"⛔ [Formation] Không thể gán {hero.HeroId} vào ô {targetSlot.Position}.");
                if (oldSlot != null)
                {
                    hero.SnapToSlot(oldSlot);
                }
                else
                {
                    Destroy(hero.gameObject);
                }
                NotifyFormationChanged();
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

        // Thông báo giao diện cập nhật trạng thái (chỉ lưu lên Firebase khi bấm nút Lưu Đội Hình)
        if (!isLoadingFormation)
        {
            NotifyFormationChanged();
            OnHeroPlacedInSlot?.Invoke(hero.HeroId, targetSlot.Row, targetSlot.Column);
        }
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

    // ── LƯU, SO SÁNH THAY ĐỔI & NẠP ĐỘI HÌNH ─────────────────────────────────

    /// <summary>
    /// Ghi nhận bản chụp (Snapshot) đội hình đã lưu để so sánh xem người chơi có thay đổi gì chưa.
    /// </summary>
    private void CaptureSavedSnapshot()
    {
        savedSlotSnapshot.Clear();
        if (FormationGrid == null) return;

        foreach (var slot in FormationGrid.GetOccupiedSlots())
        {
            string id = slot.HeroStats != null ? slot.HeroStats.HeroId : slot.HeroId;
            if (!string.IsNullOrEmpty(id))
            {
                int slotIndex = slot.Row * 3 + slot.Column;
                savedSlotSnapshot[slotIndex] = id.Trim().ToLowerInvariant();
            }
        }
    }

    /// <summary>
    /// Kiểm tra xem đội hình hiện tại trên bàn cờ 3x3 có khác với bản đã lưu gần nhất hay không.
    /// </summary>
    public bool HasUnsavedChanges()
    {
        if (FormationGrid == null) return false;

        var currentSlots = FormationGrid.GetOccupiedSlots();
        if (currentSlots.Count != savedSlotSnapshot.Count)
        {
            return true;
        }

        foreach (var slot in currentSlots)
        {
            string id = slot.HeroStats != null ? slot.HeroStats.HeroId : slot.HeroId;
            string cleanId = string.IsNullOrEmpty(id) ? string.Empty : id.Trim().ToLowerInvariant();
            int slotIndex = slot.Row * 3 + slot.Column;

            if (!savedSlotSnapshot.TryGetValue(slotIndex, out string savedHeroId) ||
                !string.Equals(savedHeroId, cleanId, System.StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Tính tổng Lực Chiến của các tướng đang đứng trên bàn cờ 3x3 theo thời gian thực.
    /// </summary>
    public long GetCurrentBoardCombatPower()
    {
        if (FormationGrid == null) return 0;

        long totalCp = 0;
        foreach (var slot in FormationGrid.GetOccupiedSlots())
        {
            string id = slot.HeroStats != null ? slot.HeroStats.HeroId : slot.HeroId;
            if (string.IsNullOrEmpty(id)) continue;

            if (PlayerDataManager.Instance != null)
            {
                long cp = PlayerDataManager.Instance.GetHeroCombatPower(id);
                if (cp > 0)
                {
                    totalCp += cp;
                    continue;
                }
            }

            totalCp += CalculateHeroCpFallback(slot.HeroStats);
        }

        return totalCp;
    }

    private long CalculateHeroCpFallback(HeroStats stats)
    {
        if (stats == null) return 1000;
        float critDmgBonus = Mathf.Max(0f, stats.BaseCritDamage - 100f) * 15f;
        float baseCp = (stats.BaseHp * 0.2f) + (stats.BaseAtk * 5f) + (stats.BaseDef * 3f) + (stats.BaseSpeed * 15f) + (stats.BaseCritRate * 25f) + critDmgBonus;
        return (long)System.Math.Round(baseCp + 500 + 600);
    }

    /// <summary>
    /// Lưu sơ đồ đội hình hiện tại lên Singleton PlayerDataManager & Firebase (khi nhấn nút Lưu Đội Hình).
    /// </summary>
    [ContextMenu("💾 Lưu Đội Hình Ngay Lập Tức")]
    public void SaveCurrentFormation()
    {
        SaveCurrentFormation(null, null);
    }

    /// <summary>
    /// Chuyển sang xem và chỉnh sửa đội hình số <paramref name="teamIndex"/> (1..3) trên bàn cờ 3x3.
    /// </summary>
    public void SelectTeam(int teamIndex)
    {
        int clamped = PlayerFormationDocument.ClampTeamIndex(teamIndex);
        if (hasLoadedInitialTeam && clamped == SelectedTeamIndex) return;

        SelectedTeamIndex = clamped;
        LoadSavedFormation();
    }

    /// <summary>
    /// Lưu sơ đồ đội hình hiện tại lên Singleton PlayerDataManager & Firebase kèm callback hoàn tất.
    /// </summary>
    public void SaveCurrentFormation(System.Action onSuccess, System.Action<string> onFailure)
    {
        if (FormationGrid == null)
        {
            onFailure?.Invoke("FormationGrid chưa khởi tạo.");
            return;
        }

        if (GetOccupiedCount() < 1)
        {
            const string msg = "Đội hình phải có ít nhất 1 nhân vật trong trận mới được lưu.";
            Debug.LogWarning($"⚠️ [FormationGridController] {msg}");
            NotifyFormationChanged();
            onFailure?.Invoke(msg);
            return;
        }

        if (IsArenaMode)
        {
            var arenaSlots = new List<FormationSlotData>();
            foreach (var slot in FormationGrid.GetOccupiedSlots())
            {
                string id = slot.HeroStats != null ? slot.HeroStats.HeroId : slot.HeroId;
                if (!string.IsNullOrEmpty(id))
                {
                    arenaSlots.Add(new FormationSlotData(id, slot.Row, slot.Column));
                }
            }

            ArenaService.Instance.SaveArenaFormation(
                arenaSlots,
                onSuccess: () =>
                {
                    CaptureSavedSnapshot();
                    NotifyFormationChanged();
                    onSuccess?.Invoke();
                },
                onFailure: err =>
                {
                    Debug.LogError($"❌ [FormationGridController] Không thể lưu đội hình Đấu trường: {err}");
                    NotifyFormationChanged();
                    onFailure?.Invoke(err);
                }
            );
            return;
        }

        FormationStorageService.SaveFormation(
            FormationGrid,
            SelectedTeamIndex,
            setAsActive: false,
            syncToServer: true,
            onSuccess: () =>
            {
                CaptureSavedSnapshot();
                NotifyFormationChanged();
                onSuccess?.Invoke();
            },
            onFailure: err =>
            {
                Debug.LogError($"❌ [FormationGridController] Không thể lưu đội hình lên Firestore: {err}");
                NotifyFormationChanged();
                onFailure?.Invoke(err);
            }
        );
    }

    /// <summary>
    /// Đặt đội hình đang chọn (<see cref="SelectedTeamIndex"/>) làm đội hình xuất trận mặc định (kèm lưu sơ đồ hiện tại trên bàn cờ lên Firebase).
    /// </summary>
    public void SetSelectedTeamAsDefault(System.Action onSuccess = null, System.Action<string> onFailure = null)
    {
        if (FormationGrid == null)
        {
            onFailure?.Invoke("FormationGrid chưa khởi tạo.");
            return;
        }

        if (GetOccupiedCount() < 1)
        {
            const string msg = "Đội hình phải có ít nhất 1 nhân vật mới có thể đặt làm mặc định!";
            Debug.LogWarning($"⚠️ [FormationGridController] {msg}");
            NotifyFormationChanged();
            onFailure?.Invoke(msg);
            return;
        }

        if (IsSelectedTeamActive && !HasUnsavedChanges())
        {
            onSuccess?.Invoke();
            return;
        }

        FormationStorageService.SaveFormation(
            FormationGrid,
            SelectedTeamIndex,
            setAsActive: true,
            syncToServer: true,
            onSuccess: () =>
            {
                CaptureSavedSnapshot();
                NotifyFormationChanged();
                onSuccess?.Invoke();
            },
            onFailure: err =>
            {
                Debug.LogError($"❌ [FormationGridController] Không thể đặt Đội {SelectedTeamIndex} làm mặc định: {err}");
                NotifyFormationChanged();
                onFailure?.Invoke(err);
            }
        );
    }

    /// <summary>
    /// Xóa toàn bộ tướng đang đứng trên bàn cờ 3x3 (chưa lưu lên Firebase cho tới khi bấm nút Lưu Đội Hình).
    /// </summary>
    public void ClearBoardOnly()
    {
        if (FormationGrid != null)
        {
            FormationGrid.ClearFormation();
        }

        foreach (var kvp in slotOccupantMap)
        {
            if (kvp.Value != null)
            {
                Destroy(kvp.Value.gameObject);
            }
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

        NotifyFormationChanged();
    }

    /// <summary>
    /// Tự động chọn tối đa 5 tướng sở hữu có Lực Chiến cao nhất và xếp lên bàn cờ 3x3.
    /// </summary>
    public void AutoDeployTopHeroes()
    {
        if (heroMappings == null || heroMappings.Count == 0) return;

        bool filterByOwned = PlayerDataManager.Instance != null
            && PlayerDataManager.Instance.IsDataLoaded
            && PlayerDataManager.Instance.Heroes != null
            && PlayerDataManager.Instance.Heroes.Heroes != null
            && PlayerDataManager.Instance.Heroes.Heroes.Count > 0;

        List<HeroPrefabMapping> candidates = new List<HeroPrefabMapping>();
        foreach (var m in heroMappings)
        {
            if (m == null || m.characterPrefab == null) continue;
            string checkId = m.heroStats != null && !string.IsNullOrEmpty(m.heroStats.HeroId)
                ? m.heroStats.HeroId
                : m.heroId;

            if (!filterByOwned || PlayerDataManager.Instance.GetHero(checkId) != null)
            {
                candidates.Add(m);
            }
        }

        if (candidates.Count == 0) return;

        // Sắp xếp giảm dần theo Lực Chiến
        candidates.Sort((a, b) =>
        {
            string idA = a.heroStats != null ? a.heroStats.HeroId : a.heroId;
            string idB = b.heroStats != null ? b.heroStats.HeroId : b.heroId;
            long cpA = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.GetHeroCombatPower(idA) : CalculateHeroCpFallback(a.heroStats);
            long cpB = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.GetHeroCombatPower(idB) : CalculateHeroCpFallback(b.heroStats);
            return cpB.CompareTo(cpA);
        });

        // Thứ tự ô ưu tiên trên lưới 3x3: Tiền tuyến giữa -> Trung tuyến giữa -> Hậu phương giữa -> Tiền tuyến trái/phải
        int[,] preferredCoords = new int[,]
        {
            { 0, 1 },
            { 1, 1 },
            { 2, 1 },
            { 0, 0 },
            { 0, 2 },
            { 1, 0 },
            { 1, 2 },
            { 2, 0 },
            { 2, 2 }
        };

        isLoadingFormation = true;
        try
        {
            ClearBoardOnly();

            int maxCount = Mathf.Min(MaxHeroes, candidates.Count);
            int placed = 0;

            for (int i = 0; i < preferredCoords.GetLength(0) && placed < maxCount; i++)
            {
                int r = preferredCoords[i, 0];
                int c = preferredCoords[i, 1];
                FormationSlotView slotView = GetSlotView(r, c);
                if (slotView == null) continue;

                var mapping = candidates[placed];
                string spawnId = mapping.heroStats != null && !string.IsNullOrEmpty(mapping.heroStats.HeroId)
                    ? mapping.heroStats.HeroId
                    : mapping.heroId;

                DraggableHero spawned = SpawnHero(spawnId);
                if (spawned != null)
                {
                    PlaceHeroToSlot(spawned, slotView);
                    placed++;
                }
            }
        }
        finally
        {
            isLoadingFormation = false;
        }

        CleanupStrayBenchHeroes();
        if (hasTutorialDragLock)
        {
            ApplyTutorialConstraintVisuals();
        }
        NotifyFormationChanged();
    }

    /// <summary>
    /// Nạp cấu hình đội hình <see cref="SelectedTeamIndex"/> từ Singleton PlayerDataManager (Firebase) và xếp các tướng lên ô tương ứng.
    /// Nếu nhân vật chưa có trên Scene, hệ thống tự động sinh (Instantiate) từ Prefab tương ứng.
    /// </summary>
    [ContextMenu("📂 Tải Lại Đội Hình Đã Lưu")]
    public void LoadSavedFormation()
    {
        SavedFormationData savedData;
        if (IsArenaMode)
        {
            savedData = new SavedFormationData();
            var arenaSlots = ArenaService.Instance.GetMyArenaTeamOrDefault();
            if (arenaSlots != null)
            {
                foreach (var s in arenaSlots)
                {
                    if (s != null && !string.IsNullOrWhiteSpace(s.HeroId))
                    {
                        savedData.slots.Add(new SavedFormationSlot(s.HeroId, s.Row, s.Column));
                    }
                }
            }
        }
        else
        {
            savedData = FormationStorageService.LoadFormation(SelectedTeamIndex);
        }

        int slotCount = savedData != null && savedData.slots != null ? savedData.slots.Count : 0;

        Debug.Log($"📂 [Formation] Đang nạp {(IsArenaMode ? "Đội hình Đấu trường" : $"Đội {SelectedTeamIndex}")} ({slotCount} vị trí tướng)...");

        isLoadingFormation = true;
        try
        {
            if (FormationGrid != null)
            {
                FormationGrid.ClearFormation();
            }

            foreach (var kvp in slotOccupantMap)
            {
                if (kvp.Value != null)
                {
                    Destroy(kvp.Value.gameObject);
                }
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

            if (slotCount > 0)
            {
                foreach (var savedSlot in savedData.slots)
                {
                    if (savedSlot == null || string.IsNullOrEmpty(savedSlot.heroId)) continue;

                    FormationSlotView targetView = GetSlotView(savedSlot.row, savedSlot.column);
                    if (targetView == null) continue;

                    DraggableHero matchingHero = SpawnHero(savedSlot.heroId);
                    if (matchingHero != null)
                    {
                        PlaceHeroToSlot(matchingHero, targetView);
                    }
                }
            }
        }
        finally
        {
            isLoadingFormation = false;
        }

        hasLoadedInitialTeam = true;

        // Chụp lại trạng thái đội hình gốc vừa tải để nút Lưu đội hình ở trạng thái Disabled ban đầu
        CaptureSavedSnapshot();

        // Đồng bộ lại Lực Chiến Tổng sau khi nạp đầy đủ HeroStats + UserHeroData
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.CalculateActiveTeamCombatPower();
        }

        CleanupStrayBenchHeroes();
        if (hasTutorialDragLock)
        {
            ApplyTutorialConstraintVisuals();
        }
        NotifyFormationChanged();
    }

    /// <summary>
    /// Dọn dẹp bất kỳ tướng chờ nào còn sót lại trên Scene mà chưa được đặt vào ô.
    /// </summary>
    public void CleanupStrayBenchHeroes()
    {
        DraggableHero[] allHeroes = FindObjectsByType<DraggableHero>(FindObjectsSortMode.None);
        foreach (var h in allHeroes)
        {
            if (h != null && h.gameObject.scene == gameObject.scene && h.CurrentSlot == null)
            {
                Destroy(h.gameObject);
            }
        }
    }

    // ── TRA CỨU & SINH TƯỚNG (HERO LOOKUP & SPAWN) ───────────────────────────

    /// <summary>
    /// Kiểm tra xem một Tướng (theo ID) đã được triển khai lên lưới hay chưa.
    /// </summary>
    public bool IsHeroDeployed(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return false;
        string cleanQuery = heroId.Trim().ToLower();

        foreach (var kvp in slotOccupantMap)
        {
            var hero = kvp.Value;
            if (hero == null) continue;

            if (hero.HeroId.Equals(cleanQuery, System.StringComparison.OrdinalIgnoreCase) ||
                (hero.HeroStats != null && hero.HeroStats.HeroId.Equals(cleanQuery, System.StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Lấy tham chiếu DraggableHero đang đứng trên sân khớp với heroId.
    /// </summary>
    public DraggableHero GetDeployedHero(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return null;
        string cleanQuery = heroId.Trim().ToLower();

        foreach (var kvp in slotOccupantMap)
        {
            var hero = kvp.Value;
            if (hero == null) continue;

            if (hero.HeroId.Equals(cleanQuery, System.StringComparison.OrdinalIgnoreCase) ||
                (hero.HeroStats != null && hero.HeroStats.HeroId.Equals(cleanQuery, System.StringComparison.OrdinalIgnoreCase)))
            {
                return hero;
            }
        }
        return null;
    }

    /// <summary>
    /// Tra cứu cấu hình HeroPrefabMapping theo heroId.
    /// </summary>
    public HeroPrefabMapping FindMapping(string heroId)
    {
        if (heroMappings == null || heroMappings.Count == 0) return null;
        return heroMappings.Find(m => m != null && m.IsMatch(heroId));
    }

    /// <summary>
    /// Sinh một instance mô hình 3D mới của Tướng từ Prefab và đưa vào sàn đấu.
    /// </summary>
    public DraggableHero SpawnHero(string heroId, Vector2? screenPos = null)
    {
        HeroPrefabMapping mapping = FindMapping(heroId);
        if (mapping == null || mapping.characterPrefab == null)
        {
            Debug.LogError($"❌ [FormationGridController] Không tìm thấy mapping/prefab cho Hero ID: '{heroId}'!");
            return null;
        }

        Vector3 spawnPos = Vector3.zero;
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector2 sPos = screenPos ?? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Ray ray = cam.ScreenPointToRay(sPos);
            Plane groundPlane = new Plane(Vector3.up, new Vector3(0, 0, 0));
            if (groundPlane.Raycast(ray, out float enter))
            {
                spawnPos = ray.GetPoint(enter);
            }
        }

        GameObject instance = Instantiate(mapping.characterPrefab, spawnPos, Quaternion.identity);
        instance.name = mapping.characterPrefab.name;

        // Đảm bảo nhân vật sinh ra luôn nằm trong đúng Scene SetupGrid khi mở bằng Additive
        if (gameObject.scene.IsValid() && instance.scene != gameObject.scene)
        {
            SceneManager.MoveGameObjectToScene(instance, gameObject.scene);
        }

        DraggableHero draggable = instance.GetComponent<DraggableHero>();
        if (draggable == null)
        {
            draggable = instance.AddComponent<DraggableHero>();
        }

        if (mapping.heroStats != null)
        {
            draggable.HeroStats = mapping.heroStats;
        }

        return draggable;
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
        ClearBoardOnly();
        CaptureSavedSnapshot();
        NotifyFormationChanged();
    }

#if UNITY_EDITOR
    /// <summary>
    /// Tiện ích tự động quét tất cả các ScriptableObject HeroStats và Character Prefab để thiết lập HeroMappings.
    /// </summary>
    [ContextMenu("⚡ Tự Động Thiết Lập Mappings & Tướng (Auto Setup Mappings)")]
    public void AutoSetupMappings()
    {
        string[] statGuids = UnityEditor.AssetDatabase.FindAssets("t:HeroStats", new[] { "Assets/DataObject/Hero" });
        List<HeroStats> loadedStats = new List<HeroStats>();
        foreach (var guid in statGuids)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            HeroStats stat = UnityEditor.AssetDatabase.LoadAssetAtPath<HeroStats>(path);
            if (stat != null) loadedStats.Add(stat);
        }

        string[] prefabGuids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Characters" });
        Dictionary<string, GameObject> prefabMap = new Dictionary<string, GameObject>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var guid in prefabGuids)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
            {
                prefabMap[prefab.name] = prefab;
            }
        }

        heroMappings = new List<HeroPrefabMapping>();
        foreach (var stat in loadedStats)
        {
            HeroPrefabMapping mapping = new HeroPrefabMapping
            {
                heroId = stat.HeroId,
                displayName = stat.HeroName,
                heroStats = stat
            };

            string simpleName = stat.HeroName.Trim();
            if (prefabMap.TryGetValue(simpleName, out GameObject matchedPrefab))
            {
                mapping.characterPrefab = matchedPrefab;
            }
            else if (prefabMap.TryGetValue(stat.name, out GameObject matchedByName))
            {
                mapping.characterPrefab = matchedByName;
            }

            heroMappings.Add(mapping);
        }

        availableHeroes = new List<HeroStats>(loadedStats);
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"⚡ [FormationGridController] Đã tự động thiết lập thành công {heroMappings.Count} mappings tướng!");
    }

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
