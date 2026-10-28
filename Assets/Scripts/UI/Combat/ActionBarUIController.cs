using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hướng cuộn và bố cục của thanh Action Bar.
/// </summary>
public enum TimelineOrientation
{
    [Tooltip("Tự động phát hiện: Nếu dùng VerticalLayoutGroup thì cuộn Dọc, nếu dùng HorizontalLayoutGroup thì cuộn Ngang")]
    AutoDetect,
    [Tooltip("Cuộn Dọc từ trên xuống dưới (Vertical)")]
    Vertical,
    [Tooltip("Cuộn Ngang từ trái sang phải (Horizontal)")]
    Horizontal
}

/// <summary>
/// [UI Controller] Quản lý Thanh Hành Động (ActionBar / Turn Timeline) trong trận đấu.
/// <para>
/// <b>Cơ Chế Hoạt Động & Yêu Cầu Kỹ Thuật:</b>
/// <list type="bullet">
///   <item><b>Đọc Hàng Đợi Hành Động</b>: Tự động lắng nghe <see cref="BattleTurnQueue"/> và <see cref="CombatBattleController"/> để hiển thị thứ tự đi lượt.</item>
///   <item><b>Phân Loại Ally / Enemy</b>: Dựa vào <see cref="TeamSide"/> của nhân vật để sinh đúng Prefab (<see cref="allyCardPrefab"/> hoặc <see cref="enemyCardPrefab"/>).</item>
///   <item><b>Nhãn Ngăn Cách Hiệp (Round Divider)</b>: Tự động chèn Prefab nhãn <see cref="roundDividerPrefab"/> (RoundLabel) ngăn cách giữa các Hiệp đấu (Hiệp 1, Hiệp 2...).</item>
///   <item><b>Phóng To Giữ Nguyên Tỷ Lệ Ban Đầu</b>: Khi đến lượt hành động của nhân vật nào (<see cref="GridBattleManager.CurrentActiveHero"/>), phóng to thẻ đó lên theo tỷ lệ chuẩn ban đầu (Uniform Scale) và đưa lên trên các thẻ khác.</item>
///   <item><b>Khớp Với Content Trên Scene</b>: Tự động định vị và gắn thẻ vào Transform 'Content' trong Scroll View do người dùng cấu hình trên scene. Tự động tương thích với cả VerticalLayoutGroup và GridLayoutGroup.</item>
/// </list>
/// </para>
/// </summary>
public class ActionBarUIController : MonoBehaviour
{
    private enum TimelineItemType
    {
        HeroCard,
        RoundDivider
    }

    private struct TimelineDisplayEntry
    {
        public TimelineItemType Type;
        public HeroCombatController Hero;
        public bool IsCurrentTurn;
        public bool IsUltimate;
        public int RoundNumber;
    }

    [Header("── Tham Chiếu Giao Diện Trên Scene (Scene References) ─")]
    [Tooltip("Container 'Content' trên scene chứa các thẻ Action Bar (Tự động tìm kiếm nếu để trống)")]
    [SerializeField] private RectTransform contentContainer;

    [Tooltip("ScrollRect của thanh Action Bar nếu có (Tự động tìm kiếm nếu để trống)")]
    [SerializeField] private ScrollRect scrollRect;

    [Header("── Vùng Chứa Thanh Tuyệt Kỹ Riêng (Ultimate Horizontal Bar) ──")]
    [Tooltip("Container 'Content' riêng để chứa các thẻ Tuyệt Kỹ ưu tiên (Xài Horizontal/Grid Layout). Tự động tìm kiếm nếu để trống!")]
    [SerializeField] private RectTransform ultimateContentContainer;

    [Tooltip("ScrollRect của thanh Tuyệt Kỹ nếu có (Tự động tìm kiếm nếu để trống)")]
    [SerializeField] private ScrollRect ultimateScrollRect;

    [Header("── Prefabs Thẻ Hành Động (Card Prefabs) ──────────────")]
    [Tooltip("Prefab thẻ đại diện cho Phe Ta (Assets/Prefabs/UI/CardActionBar_Ally.prefab)")]
    [SerializeField] private GameObject allyCardPrefab;

    [Tooltip("Prefab thẻ đại diện cho Phe Địch (Assets/Prefabs/UI/CardActionBar_Enemy.prefab)")]
    [SerializeField] private GameObject enemyCardPrefab;

    [Header("── Nhãn Ngăn Cách Hiệp (Round Divider) ───────────────")]
    [Tooltip("Bật/Tắt nhãn ngăn cách giữa các Hiệp đấu (Round Divider) trên thanh hành động")]
    [SerializeField] private bool showRoundDividers = true;

    [Tooltip("Prefab nhãn hiển thị số Hiệp đấu (Assets/Prefabs/UI/RoundLabel.prefab)")]
    [SerializeField] private GameObject roundDividerPrefab;

    [Tooltip("Định dạng chữ hiển thị trên nhãn (VD: 'Hiệp {0}' hoặc 'Round {0}')")]
    [SerializeField] private string roundTextFormat = "Hiệp {0}";

    [Tooltip("Hiển thị nhãn Hiệp ở ngay đầu danh sách thanh Action Bar (VD: 'Hiệp 1', 'Hiệp 2')")]
    [SerializeField] private bool showCurrentRoundHeader = true;

    [Header("── Phóng To Lượt Hành Động (Active Turn Scale) ─────────")]
    [Tooltip("Hệ số phóng to khi đến lượt hành động (Mặc định: 1.25 = 125% kích thước gốc, GIỮ NGUYÊN TỶ LỆ)")]
    [Range(1.0f, 2.0f)]
    [SerializeField] private float activeScaleMultiplier = 1.25f;

    [Tooltip("Tốc độ chuyển đổi phóng to/thu nhỏ mượt mà")]
    [SerializeField] private float scaleLerpSpeed = 12f;

    [Header("── Cấu Hình Danh Sách Lượt (Timeline Settings) ──────────")]
    [Tooltip("Số lượng thẻ tối đa hiển thị cùng lúc trên thanh hành động")]
    [Range(4, 25)]
    [SerializeField] private int maxDisplayCards = 10;

    [Tooltip("BẬT: Nối tiếp thứ tự của Round sau khi Round hiện tại sắp hết.\nTẮT (Khuyên dùng): Chỉ hiển thị các tướng trong Round hiện tại. Khi hết Round mới tổng kết và vẽ Round kế tiếp.")]
    [SerializeField] private bool previewNextRound = false;

    [Tooltip("Tự động xóa sạch các GameObject con rác/mẫu cũ trong contentContainer khi khởi chạy")]
    [SerializeField] private bool clearExistingChildrenOnAwake = true;

    [Header("── Hướng Cuộn & Bố Cục (Scroll Orientation) ─────────────")]
    [Tooltip("Hướng sắp xếp và cuộn của Action Bar. Mặc định 'AutoDetect' sẽ tự động giữ nguyên thiết lập Vertical hoặc Horizontal trên scene của bạn")]
    [SerializeField] private TimelineOrientation scrollOrientation = TimelineOrientation.AutoDetect;

    [Header("── Khớp Kích Thước Với Content (Content Layout Matching) ─")]
    [Tooltip("Tự động đồng bộ CellSize của GridLayoutGroup trên Content theo kích thước chuẩn của Prefab để không bị méo hình")]
    [SerializeField] private bool autoSyncGridLayout = true;

    [Tooltip("Kích thước ô thẻ chuẩn (Mặc định: 208.39 x 120.99 chuẩn theo prefab người dùng tạo)")]
    [SerializeField] private Vector2 targetCardSize = new Vector2(208.39f, 120.99f);

    [Tooltip("Khoảng cách giữa các thẻ trong hàng (khi dùng GridLayoutGroup)")]
    [SerializeField] private Vector2 cardSpacing = new Vector2(20f, 0f);

    // Danh sách các GameObject hiện đang hiển thị trong container (bao gồm Card và Divider)
    private readonly List<GameObject> activeItemObjects = new List<GameObject>();

    // Danh sách các GameObject thẻ Tuyệt Kỹ trong ultimateContentContainer riêng biệt
    private readonly List<GameObject> activeUltimateCardObjects = new List<GameObject>();

    // Trạng thái theo dõi
    private HeroCombatController lastActiveHero = null;
    private int lastTurnRoundNumber = -1;
    private int lastTurnNumber = -1;
    private bool lastIsExecutingUltimate = false;
    private HeroCombatController lastUltimateCaster = null;
    private int lastQueuedUltimateCount = -1;
    private float lastPeriodicCheckTime = 0f;
    private GridBattleManager subscribedBattleManager = null;
    private BattleTurnQueue subscribedTurnQueue = null;

    public RectTransform ContentContainer => contentContainer;
    public RectTransform UltimateContentContainer => ultimateContentContainer;
    public ScrollRect UltimateScrollRect => ultimateScrollRect;

    public IReadOnlyList<ActionBarCardUI> ActiveCards => activeItemObjects
        .Select(obj => obj != null ? obj.GetComponent<ActionBarCardUI>() : null)
        .Where(c => c != null)
        .ToList();

    public IReadOnlyList<ActionBarCardUI> ActiveUltimateCards => activeUltimateCardObjects
        .Select(obj => obj != null ? obj.GetComponent<ActionBarCardUI>() : null)
        .Where(c => c != null)
        .ToList();

    // Sự kiện khi người chơi click vào thẻ bất kỳ
    public event Action<ActionBarCardUI, HeroCombatController> OnCardClicked;

    private void Awake()
    {
        EnsureReferences();

        if (clearExistingChildrenOnAwake && (contentContainer != null || ultimateContentContainer != null))
        {
            ClearExistingChildren();
        }

        SetupContentLayout();
    }

    private void OnEnable()
    {
        EnsureReferences();
        SubscribeToCombatEvents();
        RefreshActionBar();
    }

    private void OnDisable()
    {
        UnsubscribeFromCombatEvents();
    }

    private void Start()
    {
        EnsureReferences();
        SetupContentLayout();
        RefreshActionBar();
    }

    private void Update()
    {
        // Kiểm tra định kỳ mỗi 0.25s để đảm bảo đồng bộ hoàn hảo với trận đấu
        if (Time.time - lastPeriodicCheckTime > 0.25f)
        {
            lastPeriodicCheckTime = Time.time;
            CheckAndSyncTurnState();
        }
    }

    /// <summary>
    /// Kiểm tra xem lượt đi hiện tại hoặc Round có thay đổi hay không để tự động làm mới giao diện.
    /// </summary>
    private void CheckAndSyncTurnState()
    {
        TrySubscribeBattleManagerAndQueue();

        var battleController = CombatBattleController.Instance;
        if (battleController == null || battleController.BattleManager == null) return;

        var battleManager = battleController.BattleManager;
        var currentHero = battleManager.CurrentActiveHero;
        var turnQueue = battleManager.TurnQueue;

        int roundNum = turnQueue != null ? turnQueue.CurrentRoundNumber : 0;
        int turnNum = turnQueue != null ? turnQueue.CurrentTurnInRound : 0;
        bool isExecutingUlt = battleController.IsExecutingUltimate;
        var ultCaster = battleController.CurrentUltimateCaster;
        int queuedUltCount = battleController.GetQueuedUltimates()?.Count ?? 0;

        if (currentHero != lastActiveHero 
            || roundNum != lastTurnRoundNumber 
            || turnNum != lastTurnNumber
            || isExecutingUlt != lastIsExecutingUltimate
            || ultCaster != lastUltimateCaster
            || queuedUltCount != lastQueuedUltimateCount)
        {
            RefreshActionBar();
        }
    }

    /// <summary>
    /// Làm mới toàn bộ thanh Hành Động theo thứ tự lượt đánh hiện tại (bao gồm cả Thẻ tướng và Nhãn phân chia Hiệp).
    /// </summary>
    [ContextMenu("🔄 Làm Mới Action Bar (Refresh Timeline)")]
    public void RefreshActionBar()
    {
        EnsureReferences();
        if (contentContainer == null) return;

        SetupContentLayout();

        // 1. Thu thập danh sách lượt đánh theo thứ tự thời gian
        var timelineEntries = BuildTurnTimeline();

        var battleController = CombatBattleController.Instance;
        lastActiveHero = battleController?.BattleManager?.CurrentActiveHero;
        lastIsExecutingUltimate = battleController != null && battleController.IsExecutingUltimate;
        lastUltimateCaster = battleController?.CurrentUltimateCaster;
        lastQueuedUltimateCount = battleController?.GetQueuedUltimates()?.Count ?? 0;

        if (battleController?.BattleManager?.TurnQueue != null)
        {
            lastTurnRoundNumber = battleController.BattleManager.TurnQueue.CurrentRoundNumber;
            lastTurnNumber = battleController.BattleManager.TurnQueue.CurrentTurnInRound;
        }

        // 2. Đồng bộ các UI GameObject vào contentContainer
        int targetCount = timelineEntries.Count;

        for (int i = 0; i < targetCount; i++)
        {
            var entry = timelineEntries[i];

            if (entry.Type == TimelineItemType.RoundDivider)
            {
                // XỬ LÝ NHÃN PHÂN CÁCH HIỆP (ROUND DIVIDER)
                ActionBarDividerUI dividerUI = null;

                if (i < activeItemObjects.Count)
                {
                    var existingObj = activeItemObjects[i];
                    dividerUI = existingObj != null ? existingObj.GetComponent<ActionBarDividerUI>() : null;
                    if (dividerUI == null)
                    {
                        if (existingObj != null) Destroy(existingObj);
                        dividerUI = InstantiateRoundDividerPrefab();
                        activeItemObjects[i] = dividerUI != null ? dividerUI.gameObject : null;
                    }
                }
                else
                {
                    dividerUI = InstantiateRoundDividerPrefab();
                    activeItemObjects.Add(dividerUI != null ? dividerUI.gameObject : null);
                }

                if (dividerUI != null)
                {
                    dividerUI.gameObject.SetActive(true);
                    dividerUI.transform.SetSiblingIndex(i);
                    dividerUI.SetRound(entry.RoundNumber, roundTextFormat);
                    dividerUI.name = $"Divider_Round_{entry.RoundNumber}_{i}";
                }
            }
            else
            {
                // XỬ LÝ THẺ TƯỚNG (HERO CARD)
                HeroCombatController hero = entry.Hero;
                bool isCurrentTurn = entry.IsCurrentTurn;
                TeamSide team = hero != null ? hero.Team : TeamSide.Ally;

                ActionBarCardUI cardUI = null;

                if (i < activeItemObjects.Count)
                {
                    var existingObj = activeItemObjects[i];
                    cardUI = existingObj != null ? existingObj.GetComponent<ActionBarCardUI>() : null;

                    if (cardUI != null && cardUI.Team == team)
                    {
                        // Đúng loại thẻ -> Tái sử dụng
                    }
                    else
                    {
                        // Khác phe hoặc không phải thẻ -> Huỷ và sinh đúng prefab
                        if (existingObj != null) Destroy(existingObj);
                        cardUI = InstantiateCardPrefab(team);
                        activeItemObjects[i] = cardUI != null ? cardUI.gameObject : null;
                    }
                }
                else
                {
                    cardUI = InstantiateCardPrefab(team);
                    activeItemObjects.Add(cardUI != null ? cardUI.gameObject : null);
                }

                if (cardUI != null)
                {
                    cardUI.gameObject.SetActive(true);
                    cardUI.transform.SetSiblingIndex(i);
                    cardUI.Initialize(hero, isCurrentTurn, entry.IsUltimate, activeScaleMultiplier, animate: true);
                    string ultTag = entry.IsUltimate ? "_ULT" : "";
                    cardUI.name = $"Card_{(team == TeamSide.Ally ? "Ally" : "Enemy")}_{(hero != null ? hero.HeroName : "Empty")}{ultTag}_{i}";
                }
            }
        }

        // 3. Tắt hoặc huỷ các GameObject dư thừa phía sau
        for (int i = activeItemObjects.Count - 1; i >= targetCount; i--)
        {
            var extraObj = activeItemObjects[i];
            activeItemObjects.RemoveAt(i);
            if (extraObj != null)
            {
                Destroy(extraObj);
            }
        }

        // 4. Cập nhật các thẻ Tuyệt Kỹ ưu tiên trong vùng chứa riêng biệt (Horizontal)
        UpdateUltimateBarUI();
    }

    /// <summary>
    /// Cập nhật các thẻ Tuyệt Kỹ ưu tiên trong vùng chứa riêng biệt (ultimateContentContainer - sử dụng Horizontal Layout).
    /// </summary>
    private void UpdateUltimateBarUI()
    {
        if (ultimateContentContainer == null) return;

        var battleController = CombatBattleController.Instance;
        var battleManager = battleController?.BattleManager;
        var turnQueue = battleManager?.TurnQueue;

        // 1. Thu thập danh sách các Tướng có Tuyệt Kỹ đang chờ hoặc đang thi triển
        var ultimatesToDisplay = new List<(HeroCombatController hero, bool isExecuting)>();

        // Nếu đang thi triển Tuyệt Kỹ: đưa Caster lên đầu tiên
        if (battleController != null && battleController.IsExecutingUltimate && battleController.CurrentUltimateCaster != null)
        {
            var caster = battleController.CurrentUltimateCaster;
            if (!caster.IsDead)
            {
                ultimatesToDisplay.Add((caster, true));
            }
        }

        // Các Tuyệt Kỹ đang chờ trong hàng đợi cắt lượt
        var queued = new List<HeroCombatController>();
        if (turnQueue != null)
        {
            queued.AddRange(turnQueue.GetQueuedUltimates());
        }
        if (battleController != null)
        {
            var controllerUltimates = battleController.GetQueuedUltimates();
            foreach (var u in controllerUltimates)
            {
                if (u != null && !u.IsDead && !queued.Contains(u))
                {
                    queued.Add(u);
                }
            }
        }

        foreach (var u in queued)
        {
            if (u != null && !u.IsDead && !ultimatesToDisplay.Exists(item => item.hero == u))
            {
                ultimatesToDisplay.Add((u, false));
            }
        }

        int targetCount = ultimatesToDisplay.Count;

        // 2. Đồng bộ các card UI trong ultimateContentContainer
        for (int i = 0; i < targetCount; i++)
        {
            var (hero, isExecuting) = ultimatesToDisplay[i];
            TeamSide team = hero != null ? hero.Team : TeamSide.Ally;

            ActionBarCardUI cardUI = null;

            if (i < activeUltimateCardObjects.Count)
            {
                var existingObj = activeUltimateCardObjects[i];
                cardUI = existingObj != null ? existingObj.GetComponent<ActionBarCardUI>() : null;

                if (cardUI != null && cardUI.Team == team)
                {
                    // Tái sử dụng đúng phe
                }
                else
                {
                    if (existingObj != null) Destroy(existingObj);
                    cardUI = InstantiateUltimateCardPrefab(team);
                    activeUltimateCardObjects[i] = cardUI != null ? cardUI.gameObject : null;
                }
            }
            else
            {
                cardUI = InstantiateUltimateCardPrefab(team);
                activeUltimateCardObjects.Add(cardUI != null ? cardUI.gameObject : null);
            }

            if (cardUI != null)
            {
                cardUI.gameObject.SetActive(true);
                cardUI.transform.SetSiblingIndex(i);
                cardUI.Initialize(hero, isExecuting, ultimate: true, scaleMultiplier: 1.0f, animate: true);
                cardUI.name = $"Card_Ult_{(team == TeamSide.Ally ? "Ally" : "Enemy")}_{(hero != null ? hero.HeroName : "Empty")}_{i}";
            }
        }

        // 3. Dọn dẹp thẻ dư thừa phía sau
        for (int i = activeUltimateCardObjects.Count - 1; i >= targetCount; i--)
        {
            var extraObj = activeUltimateCardObjects[i];
            activeUltimateCardObjects.RemoveAt(i);
            if (extraObj != null)
            {
                Destroy(extraObj);
            }
        }

        // 4. Đồng bộ chiều rộng của ultimateContentContainer cho Horizontal Layout / GridLayoutGroup
        var grid = ultimateContentContainer.GetComponent<GridLayoutGroup>();
        if (grid != null)
        {
            float totalWidth = targetCount * grid.cellSize.x + Mathf.Max(0, targetCount - 1) * grid.spacing.x + grid.padding.left + grid.padding.right;
            ultimateContentContainer.sizeDelta = new Vector2(totalWidth, ultimateContentContainer.sizeDelta.y);
        }
    }

    /// <summary>
    /// Sinh GameObject từ Prefab Thẻ Tướng đưa vào ultimateContentContainer.
    /// </summary>
    private ActionBarCardUI InstantiateUltimateCardPrefab(TeamSide team)
    {
        if (ultimateContentContainer == null) return null;

        GameObject prefabToUse = (team == TeamSide.Ally) ? allyCardPrefab : enemyCardPrefab;
        if (prefabToUse == null)
        {
            prefabToUse = allyCardPrefab ?? enemyCardPrefab;
        }

        if (prefabToUse == null)
        {
            Debug.LogError("❌ [ActionBarUIController] Cả allyCardPrefab và enemyCardPrefab đều chưa được gán!");
            return null;
        }

        GameObject cardObj = Instantiate(prefabToUse, ultimateContentContainer);
        cardObj.transform.localScale = Vector3.one;

        ActionBarCardUI cardUI = cardObj.GetComponent<ActionBarCardUI>();
        if (cardUI == null)
        {
            cardUI = cardObj.AddComponent<ActionBarCardUI>();
        }

        cardUI.EnsureReferences();
        cardUI.OnCardClicked += HandleCardClicked;

        return cardUI;
    }

    /// <summary>
    /// Xây dựng danh sách timeline bao gồm cả Thẻ Tướng và Nhãn phân cách Hiệp.
    /// </summary>
    private List<TimelineDisplayEntry> BuildTurnTimeline()
    {
        var result = new List<TimelineDisplayEntry>();

        var battleController = CombatBattleController.Instance;
        if (battleController == null)
        {
            // Chế độ kiểm tra ngoài trận chiến (ví dụ test trong Editor)
            var allHeroesOnScene = FindObjectsByType<HeroCombatController>(FindObjectsSortMode.None);
            foreach (var h in allHeroesOnScene.Take(maxDisplayCards))
            {
                result.Add(new TimelineDisplayEntry
                {
                    Type = TimelineItemType.HeroCard,
                    Hero = h,
                    IsCurrentTurn = (result.Count == 0),
                    RoundNumber = 1
                });
            }
            return result;
        }

        var battleManager = battleController.BattleManager;
        var turnQueue = battleManager?.TurnQueue;

        int currentRound = (turnQueue != null && turnQueue.CurrentRoundNumber > 0) ? turnQueue.CurrentRoundNumber : 1;
        int lastRoundTracked = currentRound;

        // 0. Nhãn Hiệp hiện tại ở ngay đầu (nếu người dùng bật tuỳ chọn)
        if (showCurrentRoundHeader)
        {
            result.Add(new TimelineDisplayEntry
            {
                Type = TimelineItemType.RoundDivider,
                RoundNumber = currentRound
            });
        }

        // 1. Tướng đang trực tiếp hành động (Vị trí số 0 trên thanh hành động)
        HeroCombatController activeHero = null;
        bool isActiveExecutingUlt = false;

        if (battleController != null && battleController.IsExecutingUltimate && battleController.CurrentUltimateCaster != null)
        {
            activeHero = battleController.CurrentUltimateCaster;
            isActiveExecutingUlt = true;
        }
        else
        {
            activeHero = battleManager?.CurrentActiveHero;
        }

        if (activeHero != null && !activeHero.IsDead)
        {
            result.Add(new TimelineDisplayEntry
            {
                Type = TimelineItemType.HeroCard,
                Hero = activeHero,
                IsCurrentTurn = true,
                IsUltimate = isActiveExecutingUlt,
                RoundNumber = currentRound
            });
        }

        // 2. Thu thập danh sách toàn bộ Tướng còn sống trên sân
        var allLiveHeroes = new List<HeroCombatController>();
        if (battleController.Allies != null)
        {
            allLiveHeroes.AddRange(battleController.Allies.Where(h => h != null && !h.IsDead));
        }
        if (battleController.Enemies != null)
        {
            allLiveHeroes.AddRange(battleController.Enemies.Where(h => h != null && !h.IsDead));
        }

        // Nếu trận đấu chưa nạp danh sách phe, tìm tạm các hero trên scene (tiện lợi cho Preview trong Editor)
        if (allLiveHeroes.Count == 0)
        {
            var sceneHeroes = FindObjectsByType<HeroCombatController>(FindObjectsSortMode.None);
            if (sceneHeroes != null && sceneHeroes.Length > 0)
            {
                allLiveHeroes.AddRange(sceneHeroes.Where(h => h != null && !h.IsDead));
            }
        }

        // 3. Tuyệt kỹ chen ngang ưu tiên (Priority Ultimate Interruption)
        // LƯU Ý: Nếu đã có vùng chứa riêng (ultimateContentContainer != null, xài Horizontal) thì sẽ hiển thị riêng ở đó,
        // chỉ đưa vào thanh chính nếu người dùng không thiết lập vùng chứa riêng (fallback).
        if (ultimateContentContainer == null)
        {
            var queuedUltimates = new List<HeroCombatController>();
            if (turnQueue != null)
            {
                queuedUltimates.AddRange(turnQueue.GetQueuedUltimates());
            }
            if (battleController != null)
            {
                var controllerUltimates = battleController.GetQueuedUltimates();
                foreach (var ult in controllerUltimates)
                {
                    if (ult != null && !ult.IsDead && !queuedUltimates.Contains(ult))
                    {
                        queuedUltimates.Add(ult);
                    }
                }
            }

            foreach (var ult in queuedUltimates)
            {
                if (ult == null || ult.IsDead) continue;
                // Nếu ult đang trực tiếp thi triển ngay lúc này, thẻ số 0 đã hiển thị rồi
                if (isActiveExecutingUlt && ult == activeHero) continue;

                result.Add(new TimelineDisplayEntry
                {
                    Type = TimelineItemType.HeroCard,
                    Hero = ult,
                    IsCurrentTurn = false,
                    IsUltimate = true,
                    RoundNumber = currentRound
                });
            }
        }

        // 4. Các lượt trong Round hiện tại
        if (turnQueue != null)
        {
            // B. Các tướng còn lại trong Round hiện tại chưa tới lượt
            var remaining = turnQueue.GetRemainingTurnsInRound();
            if (remaining != null)
            {
                foreach (var hero in remaining)
                {
                    if (hero == null || hero.IsDead) continue;
                    if (hero == activeHero && result.Exists(r => r.Hero == hero)) continue;
                    // Nếu hero là activeHero nhưng vẫn nằm trong remaining (do nhận Extra Turn như Setsuna / Seele),
                    // thì đây là lượt bổ sung hợp lệ -> vẫn hiển thị trên hàng đợi để người chơi thấy mình được đi tiếp!

                    bool isCurrent = (result.Count == 0 || (result.Count == 1 && result[0].Type == TimelineItemType.RoundDivider));

                    result.Add(new TimelineDisplayEntry
                    {
                        Type = TimelineItemType.HeroCard,
                        Hero = hero,
                        IsCurrentTurn = isCurrent,
                        RoundNumber = currentRound
                    });
                }
            }

            // C. Chỉ xem trước Round tiếp theo nếu người dùng BẬT tùy chọn previewNextRound
            if (previewNextRound && result.Count < maxDisplayCards)
            {
                var upcomingWithRounds = turnQueue.GetUpcomingTurnsWithRound(allLiveHeroes, maxDisplayCards);
                if (upcomingWithRounds != null)
                {
                    lastRoundTracked = currentRound;

                    foreach (var item in upcomingWithRounds)
                    {
                        if (item.hero == null || item.hero.IsDead) continue;
                        if (item.roundNumber <= currentRound) continue; // Đã thêm ở trên rồi

                        if (showRoundDividers && item.roundNumber > lastRoundTracked)
                        {
                            result.Add(new TimelineDisplayEntry
                            {
                                Type = TimelineItemType.RoundDivider,
                                RoundNumber = item.roundNumber
                            });
                            lastRoundTracked = item.roundNumber;
                        }

                        result.Add(new TimelineDisplayEntry
                        {
                            Type = TimelineItemType.HeroCard,
                            Hero = item.hero,
                            IsCurrentTurn = false,
                            RoundNumber = item.roundNumber
                        });

                        if (result.Count >= maxDisplayCards + 3) break;
                    }
                }
            }
        }
        else
        {
            // Fallback sắp xếp theo Speed nếu chưa khởi tạo TurnQueue
            allLiveHeroes.Sort((a, b) =>
            {
                float spdA = a.RuntimeStats != null ? a.RuntimeStats.Speed : 100f;
                float spdB = b.RuntimeStats != null ? b.RuntimeStats.Speed : 100f;
                return spdB.CompareTo(spdA);
            });

            foreach (var h in allLiveHeroes)
            {
                if (result.Count == 0 && activeHero == null)
                {
                    result.Add(new TimelineDisplayEntry { Type = TimelineItemType.HeroCard, Hero = h, IsCurrentTurn = true, RoundNumber = currentRound });
                }
                else if (h != activeHero)
                {
                    result.Add(new TimelineDisplayEntry { Type = TimelineItemType.HeroCard, Hero = h, IsCurrentTurn = false, RoundNumber = currentRound });
                }

                if (result.Count >= maxDisplayCards) break;
            }
        }

        return result;
    }

    /// <summary>
    /// Sinh GameObject từ Prefab Thẻ Tướng tương ứng với Phe (Ally hoặc Enemy).
    /// </summary>
    private ActionBarCardUI InstantiateCardPrefab(TeamSide team)
    {
        GameObject prefabToUse = (team == TeamSide.Ally) ? allyCardPrefab : enemyCardPrefab;

        if (prefabToUse == null)
        {
            prefabToUse = allyCardPrefab ?? enemyCardPrefab;
        }

        if (prefabToUse == null)
        {
            Debug.LogError("❌ [ActionBarUIController] Cả allyCardPrefab và enemyCardPrefab đều chưa được gán!");
            return null;
        }

        GameObject cardObj = Instantiate(prefabToUse, contentContainer);
        cardObj.transform.localScale = Vector3.one;

        ActionBarCardUI cardUI = cardObj.GetComponent<ActionBarCardUI>();
        if (cardUI == null)
        {
            cardUI = cardObj.AddComponent<ActionBarCardUI>();
        }

        cardUI.EnsureReferences();
        cardUI.OnCardClicked += HandleCardClicked;

        return cardUI;
    }

    /// <summary>
    /// Sinh GameObject từ Prefab Nhãn Hiệp (RoundLabel).
    /// </summary>
    private ActionBarDividerUI InstantiateRoundDividerPrefab()
    {
        GameObject prefabToUse = roundDividerPrefab;
        if (prefabToUse == null)
        {
#if UNITY_EDITOR
            prefabToUse = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/RoundLabel.prefab");
#endif
        }

        if (prefabToUse == null)
        {
            Debug.LogWarning("⚠️ [ActionBarUIController] roundDividerPrefab chưa được gán!");
            return null;
        }

        GameObject dividerObj = Instantiate(prefabToUse, contentContainer);
        dividerObj.transform.localScale = Vector3.one;

        ActionBarDividerUI dividerUI = dividerObj.GetComponent<ActionBarDividerUI>();
        if (dividerUI == null)
        {
            dividerUI = dividerObj.AddComponent<ActionBarDividerUI>();
        }

        dividerUI.EnsureReferences();
        return dividerUI;
    }

    private void HandleCardClicked(ActionBarCardUI card, HeroCombatController hero)
    {
        Debug.Log($"🖱️ [ActionBar] Người chơi click vào thẻ của Tướng 【{hero?.HeroName ?? "N/A"}】 ({card.Team})!");
        OnCardClicked?.Invoke(card, hero);
    }

    /// <summary>
    /// Đồng bộ kích thước và hướng cuộn của Content Layout trên scene để khớp chuẩn xác với thiết lập của người dùng.
    /// </summary>
    private void SetupContentLayout()
    {
        if (contentContainer == null) return;

        // 1. Xác định hướng cuộn Dọc hay Ngang
        bool isVertical = false;

        if (scrollOrientation == TimelineOrientation.Vertical)
        {
            isVertical = true;
        }
        else if (scrollOrientation == TimelineOrientation.Horizontal)
        {
            isVertical = false;
        }
        else // AutoDetect
        {
            // Tự động nhận diện theo LayoutGroup hoặc theo ScrollRect hiện tại
            if (contentContainer.GetComponent<VerticalLayoutGroup>() != null)
            {
                isVertical = true;
            }
            else if (contentContainer.GetComponent<HorizontalLayoutGroup>() != null)
            {
                isVertical = false;
            }
            else if (scrollRect != null && scrollRect.vertical && !scrollRect.horizontal)
            {
                isVertical = true;
            }
            else
            {
                isVertical = false;
            }
        }

        // 2. Cấu hình ScrollRect theo đúng hướng cuộn (KHÔNG ghi đè sai hướng của người dùng)
        if (scrollRect != null)
        {
            scrollRect.horizontal = !isVertical;
            scrollRect.vertical = isVertical;
        }

        // 3. Nếu có GridLayoutGroup và autoSyncGridLayout được bật
        if (autoSyncGridLayout)
        {
            var grid = contentContainer.GetComponent<GridLayoutGroup>();
            if (grid != null)
            {
                if (targetCardSize.x <= 0 || targetCardSize.y <= 0)
                {
                    if (allyCardPrefab != null)
                    {
                        var rect = allyCardPrefab.GetComponent<RectTransform>();
                        if (rect != null) targetCardSize = rect.sizeDelta;
                    }
                    else
                    {
                        targetCardSize = new Vector2(208.39f, 120.99f);
                    }
                }

                grid.cellSize = targetCardSize;
                grid.spacing = cardSpacing;

                if (isVertical)
                {
                    grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                    grid.constraintCount = 1;
                    grid.startAxis = GridLayoutGroup.Axis.Vertical;
                    grid.childAlignment = TextAnchor.UpperCenter;
                }
                else
                {
                    grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
                    grid.constraintCount = 1;
                    grid.startAxis = GridLayoutGroup.Axis.Horizontal;
                    grid.childAlignment = TextAnchor.MiddleLeft;
                }
            }
        }
    }

    /// <summary>
    /// Dọn sạch các GameObject mẫu thử nghiệm trong container.
    /// </summary>
    private void ClearExistingChildren()
    {
        ClearContainerChildren(contentContainer);
        activeItemObjects.Clear();

        ClearContainerChildren(ultimateContentContainer);
        activeUltimateCardObjects.Clear();
    }

    private void ClearContainerChildren(RectTransform container)
    {
        if (container == null) return;
        for (int i = container.childCount - 1; i >= 0; i--)
        {
            Transform child = container.GetChild(i);
            if (child != null)
            {
                Destroy(child.gameObject);
            }
        }
    }

    /// <summary>
    /// Tự động tìm kiếm các tham chiếu UI trên Scene nếu chưa được gán trong Inspector.
    /// </summary>
    [ContextMenu("⚙️ Tự Động Tìm & Khớp Content Trên Scene")]
    public void EnsureReferences()
    {
        // 1. Tìm Content Container chính
        if (contentContainer == null)
        {
            string[] possiblePaths = new string[]
            {
                "Scroll View/Viewport/Content",
                "Image/Scroll View/Viewport/Content",
                "PanelHUD/Image/Scroll View/Viewport/Content",
                "Viewport/Content"
            };

            foreach (var path in possiblePaths)
            {
                Transform found = transform.Find(path);
                if (found != null)
                {
                    contentContainer = found as RectTransform;
                    break;
                }
            }

            if (contentContainer == null)
            {
                var allRects = GetComponentsInChildren<RectTransform>(true);
                foreach (var r in allRects)
                {
                    if (r.name.Equals("Content", StringComparison.OrdinalIgnoreCase))
                    {
                        if (r.parent != null && r.parent.name.Contains("BorderActiveSkill")) continue;

                        contentContainer = r;
                        break;
                    }
                }
            }
        }

        // 2. Tìm ScrollRect chính
        if (scrollRect == null && contentContainer != null)
        {
            scrollRect = contentContainer.GetComponentInParent<ScrollRect>();
        }

        // 3. Tự động tìm ultimateContentContainer (vùng chứa riêng cho Tuyệt Kỹ xài Horizontal Layout)
        if (ultimateContentContainer == null)
        {
            var allScrollRects = GetComponentsInChildren<ScrollRect>(true);
            foreach (var sr in allScrollRects)
            {
                if (sr != scrollRect && sr.content != null && sr.content != contentContainer)
                {
                    ultimateContentContainer = sr.content;
                    ultimateScrollRect = sr;
                    break;
                }
            }
        }

        // 4. Tự động nạp Prefab từ Assets nếu rỗng
#if UNITY_EDITOR
        if (allyCardPrefab == null)
        {
            allyCardPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/CardActionBar_Ally.prefab");
        }
        if (enemyCardPrefab == null)
        {
            enemyCardPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/CardActionBar_Enemy.prefab");
        }
        if (roundDividerPrefab == null)
        {
            roundDividerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/RoundLabel.prefab");
        }
#endif
    }

    // ── ĐĂNG KÝ SỰ KIỆN CHIẾN ĐẤU (COMBAT EVENTS) ───────────────────────────

    private void SubscribeToCombatEvents()
    {
        var battleController = CombatBattleController.Instance;
        if (battleController != null)
        {
            battleController.OnBattleStarted += HandleCombatQueueChanged;
            battleController.OnTurnStarted += HandleTurnStarted;
            battleController.OnBattleEnded += HandleBattleEnded;
            battleController.OnUltimateRequested += HandleUltimateUpdated;
            battleController.OnUltimateStarted += HandleUltimateUpdated;
            battleController.OnUltimateExecuted += HandleUltimateExecuted;
            battleController.OnUltimateEnded += HandleUltimateExecuted;
            battleController.OnBattlefieldPrepared += HandleCombatQueueChanged;

            TrySubscribeBattleManagerAndQueue();
        }
    }

    private void UnsubscribeFromCombatEvents()
    {
        var battleController = CombatBattleController.Instance;
        if (battleController != null)
        {
            battleController.OnBattleStarted -= HandleCombatQueueChanged;
            battleController.OnTurnStarted -= HandleTurnStarted;
            battleController.OnBattleEnded -= HandleBattleEnded;
            battleController.OnUltimateRequested -= HandleUltimateUpdated;
            battleController.OnUltimateStarted -= HandleUltimateUpdated;
            battleController.OnUltimateExecuted -= HandleUltimateExecuted;
            battleController.OnUltimateEnded -= HandleUltimateExecuted;
            battleController.OnBattlefieldPrepared -= HandleCombatQueueChanged;
        }

        if (subscribedBattleManager != null)
        {
            subscribedBattleManager.OnTurnFinished -= HandleTurnFinished;
            subscribedBattleManager = null;
        }

        if (subscribedTurnQueue != null)
        {
            subscribedTurnQueue.OnQueueUpdated -= HandleCombatQueueChanged;
            subscribedTurnQueue.OnRoundStarted -= HandleRoundStarted;
            subscribedTurnQueue = null;
        }
    }

    /// <summary>
    /// Tự động lắng nghe TurnQueue và BattleManager ngay khi chúng được khởi tạo bởi CombatBattleController.
    /// </summary>
    private void TrySubscribeBattleManagerAndQueue()
    {
        var battleController = CombatBattleController.Instance;
        if (battleController == null) return;

        var battleManager = battleController.BattleManager;
        if (battleManager != null && battleManager != subscribedBattleManager)
        {
            if (subscribedBattleManager != null)
            {
                subscribedBattleManager.OnTurnFinished -= HandleTurnFinished;
            }
            battleManager.OnTurnFinished += HandleTurnFinished;
            subscribedBattleManager = battleManager;
        }

        var turnQueue = battleManager?.TurnQueue;
        if (turnQueue != null && turnQueue != subscribedTurnQueue)
        {
            if (subscribedTurnQueue != null)
            {
                subscribedTurnQueue.OnQueueUpdated -= HandleCombatQueueChanged;
                subscribedTurnQueue.OnRoundStarted -= HandleRoundStarted;
            }
            turnQueue.OnQueueUpdated += HandleCombatQueueChanged;
            turnQueue.OnRoundStarted += HandleRoundStarted;
            subscribedTurnQueue = turnQueue;
        }
    }

    private void HandleUltimateUpdated(HeroCombatController caster)
    {
        RefreshActionBar();
    }

    private void HandleTurnStarted(HeroCombatController activeHero)
    {
        RefreshActionBar();
    }

    private void HandleTurnFinished(HeroCombatController hero)
    {
        RefreshActionBar();
    }

    private void HandleCombatQueueChanged()
    {
        TrySubscribeBattleManagerAndQueue();
        RefreshActionBar();
    }

    private void HandleRoundStarted(int roundNum)
    {
        RefreshActionBar();
    }

    private void HandleUltimateExecuted(HeroCombatController caster)
    {
        RefreshActionBar();
    }

    private void HandleBattleEnded(BattleState state)
    {
        RefreshActionBar();
    }
}
