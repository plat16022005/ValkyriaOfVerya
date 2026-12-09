using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [Controller / UI] Quản lý Bảng Thống Kê Chi Tiết Sát Thương & Chống Chịu (PanelDameDetail).
/// <para>
/// <b>Tính Năng Cốt Lõi:</b>
/// - Tự động nạp Prefab <see cref="HeroDameDetailItemView"/> vào Scroll View/Viewport/Content.
/// - Theo dõi thời gian thực (Real-time) toàn bộ sát thương gây ra và sát thương chống chịu của từng nhân vật.
/// - <b>Quy tắc Chuẩn 100%:</b> Nhân vật gây dame cao nhất hoặc chống chịu cao nhất sẽ làm mốc 100%,
///   các nhân vật còn lại sẽ fill theo tỷ lệ phần trăm tương ứng so với nhân vật cao nhất đó.
/// - Hỗ trợ mượt mà cả chế độ đánh thường và tính toán tức thì khi Skip trận đấu.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class PanelDameDetailUI : MonoBehaviour
{
    public static PanelDameDetailUI Instance { get; private set; }

    [Header("── Tham Chiếu Prefab & Khung Chứa ──────────────────")]
    [Tooltip("Prefab hiển thị cho mỗi Hero (Assets/Prefabs/UI/HeroDameDetail.prefab)")]
    [SerializeField] private GameObject heroDameDetailPrefab;

    [Tooltip("Transform Content bên trong Scroll View để chứa các HeroDameDetail item")]
    [SerializeField] private Transform contentContainer;

    [Tooltip("Nút đóng panel nếu có (Tùy chọn)")]
    [SerializeField] private Button closeButton;

    [Header("── Cấu Hình Thống Kê ───────────────────────────────")]
    [Tooltip("BẬT: Chỉ thống kê các Tướng phe Ta (Allies).\nTẮT: Thống kê toàn bộ Tướng trên sân (cả Ta lẫn Địch).")]
    [SerializeField] private bool alliesOnly = true;

    [Tooltip("Tự động mở panel khi trận đấu kết thúc (Tùy chọn)")]
    [SerializeField] private bool autoOpenOnBattleEnd = false;

    [SerializeField] private Animator animator;

    [Header("── Nút Đóng Mở Dạng Ngăn Kéo (Drawer Toggle) ───────")]
    [Tooltip("Khung nội dung trượt ra/vào của bảng thống kê (tự tìm node con 'Image')")]
    [SerializeField] private RectTransform drawerRect;

    [Tooltip("Nút hình tam giác gắn ở mép trái để đóng/mở bảng (để trống sẽ tự tìm hoặc tự tạo)")]
    [SerializeField] private Button toggleDrawerButton;

    [SerializeField] private RectTransform triangleIconRect;
    [SerializeField] private Image triangleIconImage;

    [Tooltip("Sprite mũi tên tam giác tùy chỉnh (để trống sẽ tự sinh sprite tam giác sắc nét)")]
    [SerializeField] private Sprite customTriangleSprite;

    [Tooltip("Mở sẵn bảng khi mới vào trận hay thu gọn sát mép phải")]
    [SerializeField] private bool startExpanded = false;

    [SerializeField] private bool useCustomExpandedPosition = true;
    [SerializeField] private Vector2 expandedAnchoredPos = new Vector2(-240f, 0f);

    [Tooltip("Thời gian trượt đóng/mở (giây)")]
    [Range(0.05f, 0.8f)]
    [SerializeField] private float slideDuration = 0.22f;

    [SerializeField] private Vector2 toggleButtonSize = new Vector2(54f, 112f);
    [SerializeField] private Color toggleButtonColor = new Color(0.10f, 0.13f, 0.22f, 0.92f);
    [SerializeField] private Color triangleIconColor = new Color(1f, 0.90f, 0.55f, 1f);
    [SerializeField] private bool autoCreateToggleButtonIfMissing = true;

    public bool IsExpanded => isExpanded;

    // ── LƯU TRỮ DỮ LIỆU THỐNG KÊ TỪNG TƯỚNG ──────────────────
    private class HeroStatsEntry
    {
        public HeroCombatController Hero;
        public long TotalDamageDealt;
        public long TotalDamageTaken;
        public HeroDameDetailItemView ViewItem;
    }

    private readonly Dictionary<HeroCombatController, HeroStatsEntry> heroStatsMap = new Dictionary<HeroCombatController, HeroStatsEntry>();
    private bool hasCapturedExpandedPos;
    private bool hasAppliedInitialDrawerState;
    private bool isExpanded;
    private Coroutine slideCoroutine;
    private static Sprite cachedTriangleSprite;

    private void Awake()
    {
        Instance = this;
        EnsureReferences();
        if (!hasAppliedInitialDrawerState)
        {
            hasAppliedInitialDrawerState = true;
            SetExpanded(startExpanded, immediate: true);
        }
    }

    private void Start()
    {
        EnsureReferences();
        if (!hasAppliedInitialDrawerState)
        {
            hasAppliedInitialDrawerState = true;
            SetExpanded(startExpanded, immediate: true);
        }
        TryConnectToBattle();
    }

    private void OnEnable()
    {
        EnsureReferences();
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Close);
            closeButton.onClick.AddListener(Close);
        }

        if (toggleDrawerButton != null)
        {
            toggleDrawerButton.onClick.RemoveListener(Toggle);
            toggleDrawerButton.onClick.AddListener(Toggle);
        }

        TryConnectToBattle();
        RefreshAllViews(immediate: true);
    }

    private void OnDisable()
    {
        if (slideCoroutine != null)
        {
            StopCoroutine(slideCoroutine);
            slideCoroutine = null;
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Close);
        }

        if (toggleDrawerButton != null)
        {
            toggleDrawerButton.onClick.RemoveListener(Toggle);
        }
    }

    private void OnDestroy()
    {
        UnsubscribeAllHeroes();
        var battleCtrl = CombatBattleController.Instance;
        if (battleCtrl != null)
        {
            battleCtrl.OnBattleStarted -= HandleBattleStarted;
            battleCtrl.OnBattleEnded -= HandleBattleEnded;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Tự động tìm kiếm các thành phần theo đúng cấu trúc GameObject:
    /// PanelDameDetail -> Image -> Scroll View -> Viewport -> Content.
    /// </summary>
    [ContextMenu("🔄 Tự Động Kết Nối Thành Phần")]
    public void EnsureReferences()
    {
        // 1. Tự tìm Content Container
        if (contentContainer == null)
        {
            var contentTf = transform.Find("Image/Scroll View/Viewport/Content")
                         ?? transform.Find("Scroll View/Viewport/Content");

            if (contentTf != null)
            {
                contentContainer = contentTf;
            }
            else
            {
                var scrollRect = GetComponentInChildren<ScrollRect>(true);
                if (scrollRect != null && scrollRect.content != null)
                {
                    contentContainer = scrollRect.content;
                }
            }
        }

        // 2. Tự nạp Prefab HeroDameDetail nếu chưa gán
        if (heroDameDetailPrefab == null)
        {
#if UNITY_EDITOR
            heroDameDetailPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/HeroDameDetail.prefab");
#endif
            if (heroDameDetailPrefab == null)
            {
                heroDameDetailPrefab = CombatResourceCache.GetUiPrefab("UI/HeroDameDetail");
            }
        }

        // 3. Tìm nút đóng nếu có
        if (closeButton == null)
        {
            var btnCloseTf = transform.Find("Image/Btn_Close") 
                          ?? transform.Find("Btn_Close") 
                          ?? transform.Find("CloseButton");
            if (btnCloseTf != null)
            {
                closeButton = btnCloseTf.GetComponent<Button>();
            }
        }

        // 4. Tìm khung Drawer ('Image') & nút tam giác đóng/mở
        if (drawerRect == null)
        {
            drawerRect = (transform.Find("Image") ?? (transform.childCount > 0 ? transform.GetChild(0) : null)) as RectTransform;
        }

        if (drawerRect != null && !useCustomExpandedPosition && !hasCapturedExpandedPos)
        {
            expandedAnchoredPos = drawerRect.anchoredPosition;
            hasCapturedExpandedPos = true;
        }

        EnsureToggleDrawerButton();
    }

    /// <summary>
    /// Tự tìm hoặc dựng nút tam giác đóng/mở bám sát mép trái của khung thống kê.
    /// </summary>
    [ContextMenu("➕ Tạo / Cập Nhật Nút Tam Giác Đóng Mở")]
    public void EnsureToggleDrawerButton()
    {
        if (drawerRect == null)
        {
            drawerRect = (transform.Find("Image") ?? (transform.childCount > 0 ? transform.GetChild(0) : null)) as RectTransform;
        }
        if (drawerRect == null) return;

        if (toggleDrawerButton == null)
        {
            Transform existingBtn = drawerRect.Find("Btn_ToggleDrawer")
                                 ?? drawerRect.Find("ToggleButton")
                                 ?? transform.Find("Btn_ToggleDrawer");
            if (existingBtn != null)
            {
                toggleDrawerButton = existingBtn.GetComponent<Button>();
            }
        }

        if (toggleDrawerButton == null && autoCreateToggleButtonIfMissing)
        {
            var btnGo = new GameObject("Btn_ToggleDrawer", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.layer = drawerRect.gameObject.layer;
            var btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.SetParent(drawerRect, false);
            btnRt.anchorMin = new Vector2(0f, 0.5f);
            btnRt.anchorMax = new Vector2(0f, 0.5f);
            btnRt.pivot = new Vector2(1f, 0.5f);
            btnRt.anchoredPosition = new Vector2(2f, 0f);
            btnRt.sizeDelta = toggleButtonSize;

            var btnImg = btnGo.GetComponent<Image>();
            var parentImg = drawerRect.GetComponent<Image>();
            if (parentImg != null && parentImg.sprite != null)
            {
                btnImg.sprite = parentImg.sprite;
                btnImg.type = parentImg.type;
            }
            btnImg.color = toggleButtonColor;
            btnImg.raycastTarget = true;

            toggleDrawerButton = btnGo.GetComponent<Button>();
            toggleDrawerButton.targetGraphic = btnImg;
        }

        if (toggleDrawerButton != null)
        {
            if (triangleIconRect == null || triangleIconImage == null)
            {
                Transform iconTf = toggleDrawerButton.transform.Find("TriangleIcon");
                if (iconTf == null)
                {
                    var iconGo = new GameObject("TriangleIcon", typeof(RectTransform), typeof(Image));
                    iconGo.layer = toggleDrawerButton.gameObject.layer;
                    iconTf = iconGo.transform;
                    iconTf.SetParent(toggleDrawerButton.transform, false);
                }

                triangleIconRect = iconTf as RectTransform;
                if (triangleIconRect != null)
                {
                    triangleIconRect.anchorMin = new Vector2(0.5f, 0.5f);
                    triangleIconRect.anchorMax = new Vector2(0.5f, 0.5f);
                    triangleIconRect.pivot = new Vector2(0.5f, 0.5f);
                    triangleIconRect.anchoredPosition = Vector2.zero;
                    triangleIconRect.sizeDelta = new Vector2(22f, 22f);
                }

                triangleIconImage = iconTf.GetComponent<Image>();
            }

            if (triangleIconImage != null)
            {
                if (customTriangleSprite != null)
                {
                    triangleIconImage.sprite = customTriangleSprite;
                }
                else if (triangleIconImage.sprite == null)
                {
                    triangleIconImage.sprite = GetOrCreateTriangleSprite();
                }

                triangleIconImage.color = triangleIconColor;
                triangleIconImage.preserveAspect = true;
                triangleIconImage.raycastTarget = false;
            }
        }
    }

    // ── KẾT NỐI VÀ THEO DÕI TRẬN ĐẤU ──────────────────────────

    /// <summary>
    /// Kết nối đến CombatBattleController và đăng ký lắng nghe các Tướng.
    /// </summary>
    public void TryConnectToBattle()
    {
        var battleCtrl = CombatBattleController.Instance;
        if (battleCtrl == null) return;

        battleCtrl.OnBattleStarted -= HandleBattleStarted;
        battleCtrl.OnBattleStarted += HandleBattleStarted;

        battleCtrl.OnBattleEnded -= HandleBattleEnded;
        battleCtrl.OnBattleEnded += HandleBattleEnded;

        // Nếu trận đấu đã spawn tướng thì khởi tạo ngay lập tức
        if (battleCtrl.Allies != null && battleCtrl.Allies.Count > 0)
        {
            SetupHeroes(battleCtrl);
        }
    }

    private void HandleBattleStarted()
    {
        if (!startExpanded)
        {
            SetExpanded(false, immediate: true);
        }

        var battleCtrl = CombatBattleController.Instance;
        if (battleCtrl != null)
        {
            SetupHeroes(battleCtrl);
        }
    }

    private void HandleBattleEnded(BattleState state)
    {
        RefreshAllViews(immediate: true);

        if (autoOpenOnBattleEnd)
        {
            Open();
        }
    }

    private readonly Dictionary<HeroCombatController, System.Action<DamageResult, HeroCombatController>> heroHitHandlers 
        = new Dictionary<HeroCombatController, System.Action<DamageResult, HeroCombatController>>();

    public void SetupHeroes(CombatBattleController battleCtrl)
    {
        EnsureReferences();
        if (battleCtrl == null || contentContainer == null) return;

        // 1. Dọn dẹp đăng ký cũ và dọn sạch các item cũ trên UI Scroll View
        UnsubscribeAllHeroes();
        heroStatsMap.Clear();

        if (contentContainer != null)
        {
            for (int i = contentContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(contentContainer.GetChild(i).gameObject);
            }
        }

        // 2. Xác định danh sách Tướng cần hiển thị lên UI Panel
        List<HeroCombatController> heroesToDisplay = new List<HeroCombatController>();
        if (battleCtrl.Allies != null)
        {
            heroesToDisplay.AddRange(battleCtrl.Allies);
        }

        if (!alliesOnly && battleCtrl.Enemies != null)
        {
            heroesToDisplay.AddRange(battleCtrl.Enemies);
        }

        // Tạo mục thống kê và View Item cho từng Hero trong danh sách hiển thị
        foreach (var hero in heroesToDisplay)
        {
            if (hero == null) continue;
            CreateStatsEntry(hero);
        }

        // 3. ĐĂNG KÝ LẮNG NGHE SÁT THƯƠNG TRÊN TOÀN BỘ CHIẾN TRƯỜNG (CẢ PHE TA LẪN PHE ĐỊCH)
        // Bắt buộc phải lắng nghe phe Địch bị đánh để ghi nhận Sát Thương Gây Ra của phe Ta!
        List<HeroCombatController> allBattlefieldHeroes = new List<HeroCombatController>();
        if (battleCtrl.Allies != null) allBattlefieldHeroes.AddRange(battleCtrl.Allies);
        if (battleCtrl.Enemies != null) allBattlefieldHeroes.AddRange(battleCtrl.Enemies);

        foreach (var hero in allBattlefieldHeroes)
        {
            if (hero == null) continue;

            HeroCombatController currentVictim = hero;
            System.Action<DamageResult, HeroCombatController> handler = (damage, attacker) =>
            {
                int effectiveDmg = damage.EffectiveDamage > 0 
                    ? damage.EffectiveDamage 
                    : (damage.FinalDamage + damage.ShieldAbsorbedDamage);

                RecordCombatDamage(attacker, currentVictim, effectiveDmg);
            };

            currentVictim.OnTakeHit += handler;
            heroHitHandlers[currentVictim] = handler;
        }

        RefreshAllViews(immediate: true);
    }

    public void AddHeroIfMissing(HeroCombatController hero)
    {
        if (hero == null || heroStatsMap.ContainsKey(hero)) return;
        EnsureReferences();
        if (!ShouldTrackHero(hero)) return;

        CreateStatsEntry(hero);

        if (!heroHitHandlers.ContainsKey(hero))
        {
            HeroCombatController currentVictim = hero;
            System.Action<DamageResult, HeroCombatController> handler = (damage, attacker) =>
            {
                int effectiveDmg = damage.EffectiveDamage > 0
                    ? damage.EffectiveDamage
                    : (damage.FinalDamage + damage.ShieldAbsorbedDamage);

                RecordCombatDamage(attacker, currentVictim, effectiveDmg);
            };

            currentVictim.OnTakeHit += handler;
            heroHitHandlers[currentVictim] = handler;
        }

        RefreshAllViews(immediate: true);
    }

    private void UnsubscribeAllHeroes()
    {
        foreach (var pair in heroHitHandlers)
        {
            if (pair.Key != null)
            {
                pair.Key.OnTakeHit -= pair.Value;
            }
        }
        heroHitHandlers.Clear();
    }

    private bool ShouldTrackHero(HeroCombatController hero)
    {
        if (hero == null) return false;
        if (!alliesOnly) return true;
        return hero.Team == TeamSide.Ally;
    }

    /// <summary>
    /// Ghi nhận sát thương gây ra và chống chịu cho 2 bên tham chiến.
    /// </summary>
    public void RecordCombatDamage(HeroCombatController attacker, HeroCombatController victim, int damageAmount)
    {
        if (damageAmount <= 0) return;
        bool hasChanges = false;

        // 1. Cộng dồn Sát Thương Gây Ra cho Attacker
        // Chỉ ghi nhận nếu attacker thuộc phe cần theo dõi (ví dụ: chỉ ghi nhận Ally khi bật alliesOnly)
        if (attacker != null && attacker != victim && ShouldTrackHero(attacker))
        {
            if (heroStatsMap.TryGetValue(attacker, out var atkEntry))
            {
                atkEntry.TotalDamageDealt += damageAmount;
                hasChanges = true;
            }
        }

        // 2. Cộng dồn Chống Chịu cho Victim
        // Chỉ ghi nhận nếu victim thuộc phe cần theo dõi (ví dụ: chỉ ghi nhận Ally khi bật alliesOnly)
        if (victim != null && ShouldTrackHero(victim))
        {
            if (heroStatsMap.TryGetValue(victim, out var defEntry))
            {
                defEntry.TotalDamageTaken += damageAmount;
                hasChanges = true;
            }
        }

        // 3. Cập nhật lại toàn bộ thanh Bar theo mốc Chuẩn 100%
        if (hasChanges)
        {
            RefreshAllViews(immediate: false);
        }
    }

    private HeroStatsEntry CreateStatsEntry(HeroCombatController hero)
    {
        if (hero == null) return null;
        if (heroStatsMap.TryGetValue(hero, out var existing)) return existing;

        var entry = new HeroStatsEntry
        {
            Hero = hero,
            TotalDamageDealt = 0,
            TotalDamageTaken = 0,
            ViewItem = null
        };
        heroStatsMap[hero] = entry;

        if (heroDameDetailPrefab != null && contentContainer != null)
        {
            GameObject itemObj = Instantiate(heroDameDetailPrefab, contentContainer);
            itemObj.name = $"HeroDameDetail_{hero.HeroName}";

            var itemView = itemObj.GetComponent<HeroDameDetailItemView>() 
                           ?? itemObj.AddComponent<HeroDameDetailItemView>();
            itemView.Bind(hero);
            entry.ViewItem = itemView;
        }

        return entry;
    }

    // ── CẬP NHẬT GIAO DIỆN CHUẨN 100% (BENCHMARK 100%) ────────

    /// <summary>
    /// Duyệt qua toàn bộ nhân vật, tìm ra mốc Max Sát Thương và Max Chống Chịu (= 100%),
    /// sau đó fill tỷ lệ tương ứng cho tất cả các nhân vật còn lại.
    /// </summary>
    public void RefreshAllViews(bool immediate = false)
    {
        if (heroStatsMap.Count == 0) return;

        // 1. Tìm chuẩn 100% (Giá trị cao nhất của Atk và Def)
        long maxDamageDealt = 0;
        long maxDamageTaken = 0;

        foreach (var pair in heroStatsMap)
        {
            var entry = pair.Value;
            if (entry.TotalDamageDealt > maxDamageDealt)
            {
                maxDamageDealt = entry.TotalDamageDealt;
            }

            if (entry.TotalDamageTaken > maxDamageTaken)
            {
                maxDamageTaken = entry.TotalDamageTaken;
            }
        }

        // 2. Cập nhật cho từng View Item
        foreach (var pair in heroStatsMap)
        {
            var entry = pair.Value;
            if (entry.ViewItem != null)
            {
                entry.ViewItem.UpdateStats(
                    entry.TotalDamageDealt,
                    maxDamageDealt,
                    entry.TotalDamageTaken,
                    maxDamageTaken,
                    immediate);
            }
        }
    }

    // ── ĐÓNG / MỞ BẢNG THỐNG KÊ ───────────────────────────────

    public void Open()
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }
        EnsureReferences();
        hasAppliedInitialDrawerState = true;
        SetExpanded(true, immediate: false);
        RefreshAllViews(immediate: true);
    }

    public void Close()
    {
        EnsureReferences();
        hasAppliedInitialDrawerState = true;
        SetExpanded(false, immediate: false);
    }

    public void Toggle()
    {
        EnsureReferences();
        hasAppliedInitialDrawerState = true;
        SetExpanded(!isExpanded, immediate: false);
    }

    public void SetExpanded(bool expanded, bool immediate = false)
    {
        isExpanded = expanded;
        if (drawerRect == null) return;

        if (!useCustomExpandedPosition && !hasCapturedExpandedPos)
        {
            expandedAnchoredPos = drawerRect.anchoredPosition;
            hasCapturedExpandedPos = true;
        }

        float width = drawerRect.rect.width > 0f ? drawerRect.rect.width : drawerRect.sizeDelta.x;
        float collapsedX = width * drawerRect.pivot.x;
        Vector2 targetPos = expanded
            ? expandedAnchoredPos
            : new Vector2(collapsedX, expandedAnchoredPos.y);
        float targetAngleZ = expanded ? 0f : 180f;

        if (slideCoroutine != null)
        {
            StopCoroutine(slideCoroutine);
            slideCoroutine = null;
        }

        if (immediate || !gameObject.activeInHierarchy || slideDuration <= 0.01f)
        {
            drawerRect.anchoredPosition = targetPos;
            if (triangleIconRect != null)
            {
                triangleIconRect.localEulerAngles = new Vector3(0f, 0f, targetAngleZ);
            }
            return;
        }

        slideCoroutine = StartCoroutine(SlideDrawerRoutine(targetPos, targetAngleZ));
    }

    private IEnumerator SlideDrawerRoutine(Vector2 targetPos, float targetAngleZ)
    {
        Vector2 startPos = drawerRect.anchoredPosition;
        float startAngleZ = triangleIconRect != null ? triangleIconRect.localEulerAngles.z : targetAngleZ;
        float elapsed = 0f;
        float duration = Mathf.Max(0.05f, slideDuration);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float ease = 1f - Mathf.Pow(1f - t, 3f);

            drawerRect.anchoredPosition = Vector2.LerpUnclamped(startPos, targetPos, ease);
            if (triangleIconRect != null)
            {
                float z = Mathf.LerpAngle(startAngleZ, targetAngleZ, ease);
                triangleIconRect.localEulerAngles = new Vector3(0f, 0f, z);
            }
            yield return null;
        }

        drawerRect.anchoredPosition = targetPos;
        if (triangleIconRect != null)
        {
            triangleIconRect.localEulerAngles = new Vector3(0f, 0f, targetAngleZ);
        }
        slideCoroutine = null;
    }

    private static Sprite GetOrCreateTriangleSprite()
    {
        if (cachedTriangleSprite != null) return cachedTriangleSprite;

        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
        tex.name = "PanelDameDetail_TriangleSprite";
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Vector2 a = new Vector2(14f, 10f);
        Vector2 b = new Vector2(14f, 54f);
        Vector2 c = new Vector2(52f, 32f);

        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float d = SignedDistanceToTriangle(p, a, b, c);
                float alpha = Mathf.Clamp01(0.5f - d / 1.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);

        cachedTriangleSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f);
        cachedTriangleSprite.name = "PanelDameDetail_Triangle";
        return cachedTriangleSprite;
    }

    private static float SignedDistanceToTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
        Vector2 v0 = p - a, v1 = p - b, v2 = p - c;

        Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
        Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
        Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));

        float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
        Vector2 d = Vector2.Min(
            Vector2.Min(
                new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
            new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));

        return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
    }

    /// <summary>
    /// Xóa sạch dữ liệu thống kê để bắt đầu trận mới.
    /// </summary>
    public void ClearStats()
    {
        heroStatsMap.Clear();
        UnsubscribeAllHeroes();

        if (!startExpanded)
        {
            SetExpanded(false, immediate: true);
        }

        if (contentContainer != null)
        {
            for (int i = contentContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(contentContainer.GetChild(i).gameObject);
            }
        }
    }
}
