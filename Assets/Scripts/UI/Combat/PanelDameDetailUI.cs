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

    // ── LƯU TRỮ DỮ LIỆU THỐNG KÊ TỪNG TƯỚNG ──────────────────
    private class HeroStatsEntry
    {
        public HeroCombatController Hero;
        public long TotalDamageDealt;
        public long TotalDamageTaken;
        public HeroDameDetailItemView ViewItem;
    }

    private readonly Dictionary<HeroCombatController, HeroStatsEntry> heroStatsMap = new Dictionary<HeroCombatController, HeroStatsEntry>();

    private void Awake()
    {
        Instance = this;
        EnsureReferences();
    }

    private void Start()
    {
        EnsureReferences();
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

        TryConnectToBattle();
        RefreshAllViews(immediate: true);
    }

    private void OnDisable()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Close);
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
        gameObject.SetActive(true);
        RefreshAllViews(immediate: true);
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    public void Toggle()
    {
        if (gameObject.activeSelf)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    /// <summary>
    /// Xóa sạch dữ liệu thống kê để bắt đầu trận mới.
    /// </summary>
    public void ClearStats()
    {
        heroStatsMap.Clear();
        UnsubscribeAllHeroes();

        if (contentContainer != null)
        {
            for (int i = contentContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(contentContainer.GetChild(i).gameObject);
            }
        }
    }
}
