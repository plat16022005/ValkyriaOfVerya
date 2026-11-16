using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Quản lý toàn bộ giao diện Nâng Cấp Tướng (PanelLevelUpHero).
/// <para>
/// Kiến trúc & Luồng hoạt động chuẩn Clean Architecture / MVC:
/// 1. Single Source of Truth: Dữ liệu thật nằm ở Singleton (PlayerDataManager.Instance.Inventory & Heroes)
///    và đồng bộ với Cloud Firestore qua Realtime Listener. View chỉ đọc và render dữ liệu, không tự biến đổi.
/// 2. Pre-Selection & Batch Upgrade: Bấm các thẻ EXP (item_01, item_02, item_03) để chọn số lượng muốn dùng.
/// 3. Simulation Preview: Mô phỏng tức thời cấp độ, EXP và chỉ số dự kiến trước khi bấm Xác Nhận.
/// 4. Confirm Button [ NÂNG CẤP ]: Gửi lệnh batch upgrade xuống Service -> Cloud Function, trừ thẻ 1 lần duy nhất.
/// 5. Smooth EXP Slider Animation: Hiệu ứng thanh EXP chạy mượt ngang (horizontal Lerp/Tween) kèm số đếm EXP.
/// 6. Post-Upgrade Result Panel: Hiển thị PanelLevelUpSuccess với Avatar Tướng, Level và bảng so sánh ATK, DEF, HP.
/// </para>
/// </summary>
public class HeroLevelUpView : MonoBehaviour
{
    [Header("── Chi Tiết Nhân Vật (Detail Display) ──────────")]
    [Tooltip("Nhãn tên Tướng (HeroName)")]
    [SerializeField] private TextMeshProUGUI heroNameText;

    [Tooltip("Nhãn vai trò / chức nghiệp (Role/HeroName (1))")]
    [SerializeField] private TextMeshProUGUI roleText;

    [Tooltip("Ảnh biểu tượng vai trò / chức nghiệp (Role/Image)")]
    [SerializeField] private Image roleIconImage;

    [Tooltip("Nhãn Cấp độ (Level)")]
    [SerializeField] private TextMeshProUGUI levelText;

    [Tooltip("Ảnh hiển thị Phẩm chất / Độ hiếm (Quality)")]
    [SerializeField] private Image qualityImage;

    [Header("── Điều Khiển Panel ────────────────────────────")]
    [Tooltip("Nút quay lại (Back)")]
    [SerializeField] private Button backButton;

    [Tooltip("Root GameObject của PanelLevelUpHero")]
    [SerializeField] private GameObject panelRoot;

    [Header("── Danh Sách Tướng (CharacterSelect ScrollView) ──")]
    [Tooltip("Container chứa các thẻ Tướng (ListCharacters/Scroll View/Viewport/Content)")]
    [SerializeField] private RectTransform contentContainer;

    [Tooltip("Prefab CharacterSelect")]
    [SerializeField] private GameObject characterSelectPrefab;

    [Header("── Các Nút Tab Chức Năng ────────────────────────")]
    [Tooltip("Tab Cấp độ")]
    [SerializeField] private Button tabLevelButton;

    [Tooltip("Tab Phẩm chất")]
    [SerializeField] private Button tabQualityButton;

    [Tooltip("Tab Cấp sao")]
    [SerializeField] private Button tabStarButton;

    [Tooltip("Tab Kỹ năng")]
    [SerializeField] private Button tabSkillButton;

    [Tooltip("Tab Thông tin")]
    [SerializeField] private Button tabInfoButton;

    [Header("── Hệ Thống Thẻ EXP Nâng Cấp Tướng ──────────────")]
    [Tooltip("Thanh tiến trình kinh nghiệm (Slider)")]
    [SerializeField] private Slider expSlider;

    [Tooltip("Nhãn kinh nghiệm hiện tại / tối đa (CurrentExp: VD 104/1000)")]
    [SerializeField] private TextMeshProUGUI currentExpText;

    [Tooltip("Nút thẻ EXP sơ cấp (Exp1 - item_01: +200 XP)")]
    [SerializeField] private Button exp1Button;
    [SerializeField] private TextMeshProUGUI exp1CountText;

    [Tooltip("Nút thẻ EXP trung cấp (Exp2 - item_02: +2,000 XP)")]
    [SerializeField] private Button exp2Button;
    [SerializeField] private TextMeshProUGUI exp2CountText;

    [Tooltip("Nút thẻ EXP cao cấp (Exp3 - item_03: +20,000 XP)")]
    [SerializeField] private Button exp3Button;
    [SerializeField] private TextMeshProUGUI exp3CountText;

    [Header("── Điều Khiển Xác Nhận & Kết Quả ──────────────────")]
    [Tooltip("Nút Xác nhận nâng cấp (Cofirm / Confirm trong scene)")]
    [SerializeField] private Button confirmButton;

    [Tooltip("Nhãn văn bản trên nút xác nhận")]
    [SerializeField] private TextMeshProUGUI confirmButtonText;

    [Tooltip("Bảng thông báo thăng cấp thành công (PanelLevelUpSuccess)")]
    [SerializeField] private GameObject levelUpSuccessPopup;

    [Tooltip("View điều khiển nội dung PanelLevelUpSuccess")]
    [SerializeField] private LevelUpSuccessView levelUpSuccessView;

    [Tooltip("Chỉ hiện bảng LevelUpSuccess khi Tướng thực sự lên cấp (NewLevel > OldLevel)")]
    [SerializeField] private bool showSuccessPopupOnlyOnLevelUp = false;

    [Header("── Hiệu Ứng Nhãn Level Khi Thăng Cấp ───────────")]
    [Tooltip("Tỉ lệ phóng to tối đa của nhãn Level khi đang chạy thanh nâng cấp")]
    [SerializeField] private float levelPulseScale = 1.25f;

    [Tooltip("Thời gian mỗi nhịp phóng to -> về bình thường (giây)")]
    [SerializeField] private float levelPulseCycleDuration = 0.34f;

    // Dữ liệu nội bộ
    private HeroDisplayData currentHeroData;
    private HeroRosterView currentRosterView;
    private readonly List<CharacterSelectView> spawnedItems = new List<CharacterSelectView>();

    // Trạng thái chọn trước thẻ EXP (ItemId -> Số lượng đang chọn để nâng cấp)
    private readonly Dictionary<string, int> pendingSelectedItems = new Dictionary<string, int>();

    // Cờ khóa UI khi đang trong quá trình gửi mạng hoặc chạy animation
    private bool isUpgrading = false;
    private Coroutine popupPunchCoroutine;
    private Coroutine levelPulseCoroutine;
    private bool isLevelPulsing = false;
    private bool hasCachedLevelTextPos = false;
    private Vector2 levelTextBaseAnchoredPos;
    private TextMeshProUGUI cachedLevelTextRef;

    public Button BackButton => backButton;
    public Button ConfirmButton => confirmButton;
    public GameObject PanelRoot => panelRoot != null ? panelRoot : gameObject;

    public event Action OnBackClicked;
    public event Action<HeroDisplayData> OnHeroSelected;

    private void Awake()
    {
        AutoFindReferences();
        BindButtons();
        EnsureSuccessPanelReady(hideOnInit: true);
    }

    private void OnEnable()
    {
        AutoFindReferences();
        BindButtons();

        // Lắng nghe sự kiện từ Service & Singleton DataManager
        if (InventoryService.Instance != null)
        {
            InventoryService.Instance.OnInventoryChanged -= RefreshExpDisplay;
            InventoryService.Instance.OnInventoryChanged += RefreshExpDisplay;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated += HandleHeroesUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated -= HandleInventoryUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated += HandleInventoryUpdated;
        }

        RefreshExpDisplay();
    }

    private void OnDisable()
    {
        if (InventoryService.Instance != null)
        {
            InventoryService.Instance.OnInventoryChanged -= RefreshExpDisplay;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated -= HandleInventoryUpdated;
        }

        pendingSelectedItems.Clear();
        isUpgrading = false;
        StopLevelPulseImmediate();
    }

    private void HandleHeroesUpdated(PlayerHeroesDocument heroesDoc)
    {
        if (currentHeroData == null || heroesDoc == null) return;
        var entry = heroesDoc.GetHero(currentHeroData.HeroId);
        if (entry != null)
        {
            currentHeroData.PlayerEntry = entry;
            currentHeroData.Level = entry.Level;
        }
        if (!isUpgrading)
        {
            RefreshExpDisplay();
        }
    }

    private void HandleInventoryUpdated(PlayerInventoryDocument invDoc)
    {
        if (!isUpgrading)
        {
            RefreshExpDisplay();
        }
    }

    private void BindButtons()
    {
        if (backButton != null)
        {
            backButton.onClick.RemoveListener(HandleBackClicked);
            backButton.onClick.AddListener(HandleBackClicked);
        }

        if (exp1Button != null)
        {
            exp1Button.onClick.RemoveListener(HandleClickExp1);
            exp1Button.onClick.AddListener(HandleClickExp1);
        }
        if (exp2Button != null)
        {
            exp2Button.onClick.RemoveListener(HandleClickExp2);
            exp2Button.onClick.AddListener(HandleClickExp2);
        }
        if (exp3Button != null)
        {
            exp3Button.onClick.RemoveListener(HandleClickExp3);
            exp3Button.onClick.AddListener(HandleClickExp3);
        }

        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(HandleConfirmUpgrade);
            confirmButton.onClick.AddListener(HandleConfirmUpgrade);
        }
    }

    private void HandleBackClicked()
    {
        pendingSelectedItems.Clear();
        OnBackClicked?.Invoke();
    }

    // ── XỬ LÝ CHỌN THẺ EXP (PRE-SELECTION & SIMULATION) ──────────────────────

    private void HandleClickExp1() => HandleToggleSelectExp("item_01");
    private void HandleClickExp2() => HandleToggleSelectExp("item_02");
    private void HandleClickExp3() => HandleToggleSelectExp("item_03");

    /// <summary>
    /// Bấm vào ô thẻ EXP để chọn số lượng muốn sử dụng.
    /// - Click bình thường: +1 thẻ.
    /// - Giữ Shift khi click: +5 thẻ.
    /// - Giữ Ctrl khi click: Chọn Tối đa (Max).
    /// - Giữ Alt khi click (hoặc click khi đã đạt Max): Reset về 0 (Bỏ chọn).
    /// </summary>
    private void HandleToggleSelectExp(string itemId)
    {
        if (isUpgrading || currentHeroData == null) return;

        int owned = InventoryService.Instance.GetItemCount(itemId);
        if (owned <= 0)
        {
            Debug.LogWarning($"[HeroLevelUpView] Bạn không sở hữu thẻ {itemId} trong túi đồ.");
            return;
        }

        int currentSelected = GetPendingSelectedCount(itemId);

        // Hỗ trợ phím tắt tiện lợi khi kiểm thử trong Editor / PC
        if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
        {
            pendingSelectedItems[itemId] = 0;
        }
        else if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
        {
            pendingSelectedItems[itemId] = owned;
        }
        else
        {
            int add = 1;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
            {
                add = 5;
            }

            if (currentSelected < owned)
            {
                pendingSelectedItems[itemId] = Mathf.Min(owned, currentSelected + add);
            }
            else
            {
                // Nếu đã chọn tối đa -> Click lần nữa để reset về 0 (Toggle unselect)
                pendingSelectedItems[itemId] = 0;
            }
        }

        RefreshExpDisplay();
    }

    private int GetPendingSelectedCount(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return 0;
        return pendingSelectedItems.TryGetValue(itemId, out int count) ? count : 0;
    }

    // ── XỬ LÝ BẤM NÚT XÁC NHẬN [ NÂNG CẤP ] ──────────────────────────────────

    private void HandleConfirmUpgrade()
    {
        if (isUpgrading || currentHeroData == null) return;

        int totalSelectedCount = 0;
        foreach (var count in pendingSelectedItems.Values) totalSelectedCount += count;

        if (totalSelectedCount <= 0)
        {
            Debug.LogWarning("[HeroLevelUpView] Chưa chọn thẻ EXP nào. Hãy bấm vào các ô Exp1, Exp2, Exp3 trước!");
            return;
        }

        isUpgrading = true;
        if (confirmButton != null) confirmButton.interactable = false;

        var itemsToUse = new Dictionary<string, int>(pendingSelectedItems);
        pendingSelectedItems.Clear();

        Debug.Log($"<color=cyan>[HeroLevelUpView] Bắt đầu nâng cấp Tướng: {currentHeroData.HeroName} với {totalSelectedCount} thẻ EXP...</color>");

        InventoryService.Instance.UseHeroExpBatch(currentHeroData.HeroId, itemsToUse, (success, result, message) =>
        {
            if (success && result != null)
            {
                Debug.Log($"<color=green><b>[HeroLevelUpView] {message} -> Bắt đầu hiệu ứng thanh EXP!</b></color>");
                StartCoroutine(AnimateExpBarAndShowResult(result));
            }
            else
            {
                isUpgrading = false;
                Debug.LogError($"[HeroLevelUpView] Nâng cấp thất bại: {message}");
                RefreshExpDisplay();
            }
        });
    }

    // ── ANIMATION THANH KINH NGHIỆM CHẠY NGANG (EXP BAR SMOOTH TWEEN) ─────────

    /// <summary>
    /// Coroutine tạo hiệu ứng chuyển động mượt mà cho thanh Slider EXP và chữ số đếm.
    /// Xử lý mượt mà cả trường hợp cùng cấp lẫn thăng nhiều cấp liên tiếp.
    /// </summary>
    private IEnumerator AnimateExpBarAndShowResult(HeroLevelUpResult result)
    {
        isUpgrading = true;

        int oldLevel = result.OldLevel;
        int newLevel = result.NewLevel;
        int oldExp = result.OldExp;
        int newExp = result.NewExp;
        int maxExpForNewLevel = result.MaxExpForNewLevel;

        int oldMaxExp = Mathf.Max(500, oldLevel * 1000);

        if (newLevel == oldLevel)
        {
            // ── Trường hợp 1: Tăng EXP nhưng chưa đủ lên cấp ─────────────────
            float startRatio = Mathf.Clamp01((float)oldExp / oldMaxExp);
            float endRatio = Mathf.Clamp01((float)newExp / maxExpForNewLevel);

            float duration = 0.65f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (expSlider != null)
                {
                    expSlider.value = Mathf.Lerp(startRatio, endRatio, smoothT);
                }

                int currentExpDisplay = (int)Mathf.Lerp(oldExp, newExp, smoothT);
                if (currentExpText != null)
                {
                    currentExpText.text = $"{currentExpDisplay:N0}/{maxExpForNewLevel:N0}";
                }

                yield return null;
            }

            if (expSlider != null) expSlider.value = endRatio;
            if (currentExpText != null) currentExpText.text = $"{newExp:N0}/{maxExpForNewLevel:N0}";
        }
        else
        {
            // ── Trường hợp 2: Thăng Cấp (Có thể lên 1 hoặc nhiều cấp liên tiếp) ──
            float startRatio = Mathf.Clamp01((float)oldExp / oldMaxExp);
            float durationToFull = 0.45f;
            float elapsed = 0f;

            // 1. Chạy từ oldExp đến 1.0 (Đầy cây EXP cũ)
            while (elapsed < durationToFull)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / durationToFull);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (expSlider != null)
                {
                    expSlider.value = Mathf.Lerp(startRatio, 1f, smoothT);
                }

                int currentExpDisplay = (int)Mathf.Lerp(oldExp, oldMaxExp, smoothT);
                if (currentExpText != null)
                {
                    currentExpText.text = $"{currentExpDisplay:N0}/{oldMaxExp:N0}";
                }

                yield return null;
            }

            if (expSlider != null) expSlider.value = 1f;

            // 2. Lần lượt thăng từng cấp độ với hiệu ứng phóng to rồi về bình thường liên tục
            StartLevelPulse();

            for (int lv = oldLevel + 1; lv <= newLevel; lv++)
            {
                if (levelText != null)
                {
                    levelText.text = $"Lv.{lv}";
                    levelText.ForceMeshUpdate();
                }

                yield return new WaitForSecondsRealtime(0.1f);

                // Reset Slider về 0
                if (expSlider != null) expSlider.value = 0f;

                bool isLastLevel = (lv == newLevel);
                int targetMax = Mathf.Max(500, lv * 1000);
                float targetRatio = isLastLevel ? Mathf.Clamp01((float)newExp / targetMax) : 1f;
                int targetExpEnd = isLastLevel ? newExp : targetMax;

                float fillDuration = isLastLevel ? 0.5f : 0.22f;
                float fillElapsed = 0f;

                while (fillElapsed < fillDuration)
                {
                    fillElapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(fillElapsed / fillDuration);
                    float smoothT = Mathf.SmoothStep(0f, 1f, t);

                    if (expSlider != null)
                    {
                        expSlider.value = Mathf.Lerp(0f, targetRatio, smoothT);
                    }

                    int currentExpDisplay = (int)Mathf.Lerp(0, targetExpEnd, smoothT);
                    if (currentExpText != null)
                    {
                        currentExpText.text = $"{currentExpDisplay:N0}/{targetMax:N0}";
                    }

                    yield return null;
                }

                if (expSlider != null) expSlider.value = targetRatio;
            }

            // Chờ nhịp phóng hiện tại thu về đúng kích thước bình thường (1.0)
            yield return FinishLevelPulseRoutine();
        }

        // Cập nhật trạng thái Tướng
        if (currentHeroData != null)
        {
            currentHeroData.Level = newLevel;
            if (currentHeroData.PlayerEntry != null)
            {
                currentHeroData.PlayerEntry.Level = newLevel;
                currentHeroData.PlayerEntry.Exp = newExp;
            }

            if (currentRosterView != null)
            {
                currentRosterView.DisplayHeroDetail(currentHeroData);
            }
        }

        yield return new WaitForSecondsRealtime(0.15f);

        // Hiển thị Popup chúc mừng thăng cấp
        ShowLevelUpSuccessPopup(result);

        isUpgrading = false;
        RefreshExpDisplay();
    }

    private void StartLevelPulse()
    {
        if (levelText == null) return;

        if (!hasCachedLevelTextPos || cachedLevelTextRef != levelText)
        {
            cachedLevelTextRef = levelText;
            levelTextBaseAnchoredPos = levelText.rectTransform.anchoredPosition;
            hasCachedLevelTextPos = true;
        }

        isLevelPulsing = true;
        if (levelPulseCoroutine == null)
        {
            levelPulseCoroutine = StartCoroutine(PulseLevelTextLoop());
        }
    }

    private IEnumerator FinishLevelPulseRoutine()
    {
        isLevelPulsing = false;
        if (levelPulseCoroutine != null)
        {
            yield return levelPulseCoroutine;
            levelPulseCoroutine = null;
        }
        ApplyAnchoredLevelTextScale(1f);
    }

    private void StopLevelPulseImmediate()
    {
        isLevelPulsing = false;
        if (levelPulseCoroutine != null)
        {
            StopCoroutine(levelPulseCoroutine);
            levelPulseCoroutine = null;
        }

        if (levelText != null)
        {
            levelText.rectTransform.localScale = Vector3.one;
            if (hasCachedLevelTextPos && cachedLevelTextRef == levelText)
            {
                levelText.rectTransform.anchoredPosition = levelTextBaseAnchoredPos;
            }
        }
    }

    private IEnumerator PulseLevelTextLoop()
    {
        float cycle = Mathf.Max(0.15f, levelPulseCycleDuration);
        float peak = Mathf.Max(1.05f, levelPulseScale);
        float elapsed = 0f;
        int completedCycles = 0;

        while (true)
        {
            elapsed += Time.unscaledDeltaTime;
            int currentCycle = Mathf.FloorToInt(elapsed / cycle);

            // Chỉ kết thúc khi hoàn thành trọn vẹn nhịp thu về bình thường (scale = 1.0)
            if (!isLevelPulsing && currentCycle > completedCycles)
            {
                break;
            }
            completedCycles = currentCycle;

            float phase = (elapsed % cycle) / cycle;
            float wave = 0.5f * (1f - Mathf.Cos(phase * Mathf.PI * 2f));
            float scale = Mathf.Lerp(1f, peak, wave);
            ApplyAnchoredLevelTextScale(scale);

            yield return null;
        }

        ApplyAnchoredLevelTextScale(1f);
        levelPulseCoroutine = null;
    }

    private void ApplyAnchoredLevelTextScale(float scale)
    {
        if (levelText == null) return;

        RectTransform rt = levelText.rectTransform;
        if (!hasCachedLevelTextPos || cachedLevelTextRef != levelText)
        {
            cachedLevelTextRef = levelText;
            levelTextBaseAnchoredPos = rt.anchoredPosition;
            hasCachedLevelTextPos = true;
        }

        // Bù trừ tọa độ theo tâm chữ đang hiển thị để tránh chữ canh trái bị giật ngang khi phóng to
        float width = rt.rect.width;
        float textCenterLocalX = (0.5f - rt.pivot.x) * width;
        HorizontalAlignmentOptions hAlign = levelText.horizontalAlignment;

        if (hAlign == HorizontalAlignmentOptions.Left)
        {
            float textWidth = Mathf.Clamp(levelText.preferredWidth, 0f, width);
            textCenterLocalX = (-width * rt.pivot.x) + (textWidth * 0.5f);
        }
        else if (hAlign == HorizontalAlignmentOptions.Right)
        {
            float textWidth = Mathf.Clamp(levelText.preferredWidth, 0f, width);
            textCenterLocalX = (width * (1f - rt.pivot.x)) - (textWidth * 0.5f);
        }

        rt.localScale = new Vector3(scale, scale, 1f);
        rt.anchoredPosition = levelTextBaseAnchoredPos + new Vector2(textCenterLocalX * (1f - scale), 0f);
    }

    private IEnumerator PunchScale(Transform target, float scaleMultiplier, float duration)
    {
        if (target == null) yield break;
        Vector3 orig = Vector3.one;
        Vector3 max = orig * scaleMultiplier;
        float half = duration * 0.5f;
        float el = 0f;

        while (el < half)
        {
            el += Time.unscaledDeltaTime;
            target.localScale = Vector3.Lerp(orig, max, Mathf.SmoothStep(0f, 1f, el / half));
            yield return null;
        }

        el = 0f;
        while (el < half)
        {
            el += Time.unscaledDeltaTime;
            target.localScale = Vector3.Lerp(max, orig, Mathf.SmoothStep(0f, 1f, el / half));
            yield return null;
        }
        target.localScale = orig;
    }

    // ── CẬP NHẬT GIAO DIỆN & MÔ PHỎNG (REFRESH & SIMULATION) ──────────────────

    /// <summary>
    /// Làm mới giao diện thẻ EXP, thanh Slider và hiển thị chế độ Mô Phỏng (Preview).
    /// </summary>
    public void RefreshExpDisplay()
    {
        if (currentHeroData == null) return;

        // 1. Cập nhật số lượng hiển thị trên 3 nút thẻ
        int exp1Owned = InventoryService.Instance.GetItemCount("item_01");
        int exp2Owned = InventoryService.Instance.GetItemCount("item_02");
        int exp3Owned = InventoryService.Instance.GetItemCount("item_03");

        int exp1Selected = GetPendingSelectedCount("item_01");
        int exp2Selected = GetPendingSelectedCount("item_02");
        int exp3Selected = GetPendingSelectedCount("item_03");

        UpdateExpSlotDisplay(exp1CountText, exp1Owned, exp1Selected);
        UpdateExpSlotDisplay(exp2CountText, exp2Owned, exp2Selected);
        UpdateExpSlotDisplay(exp3CountText, exp3Owned, exp3Selected);

        // 2. Dữ liệu cấp độ và EXP hiện tại từ Singleton
        int curExp = currentHeroData.PlayerEntry != null ? currentHeroData.PlayerEntry.Exp : 0;
        int level = currentHeroData.PlayerEntry != null ? currentHeroData.PlayerEntry.Level : currentHeroData.Level;
        int maxExp = Mathf.Max(500, level * 1000);

        int totalSelectedCount = exp1Selected + exp2Selected + exp3Selected;

        // Nếu đang trong quá trình chạy Animation thì không can thiệp vào Slider/Text
        if (isUpgrading) return;

        // 3. Chế độ Mô Phỏng (Simulation Preview) khi người chơi đã chọn ít nhất 1 thẻ
        if (totalSelectedCount > 0)
        {
            InventoryService.Instance.SimulateLevelUp(currentHeroData.HeroId, pendingSelectedItems, out int targetLevel, out int targetExp, out int targetMaxExp);

            int totalExpGained = (exp1Selected * 200) + (exp2Selected * 2000) + (exp3Selected * 20000);

            if (levelText != null)
            {
                if (targetLevel > level)
                {
                    int levelsGained = targetLevel - level;
                    levelText.text = $"Lv.{level} <color=#4EFC85>(+{levelsGained})</color>";
                }
                else
                {
                    levelText.text = $"Lv.{level}";
                }
            }

            if (currentExpText != null)
            {
                currentExpText.text = $"<color=#4EFC85>+{totalExpGained:N0} EXP</color>  ({targetExp:N0}/{targetMaxExp:N0})";
            }

            if (expSlider != null)
            {
                expSlider.value = Mathf.Clamp01((float)targetExp / targetMaxExp);
            }

            if (confirmButton != null)
            {
                confirmButton.interactable = true;
            }

            if (confirmButtonText != null)
            {
                confirmButtonText.text = $"NÂNG CẤP (+{totalExpGained:N0})";
            }
        }
        else
        {
            // Trạng thái bình thường khi chưa chọn thẻ nào
            if (levelText != null)
            {
                levelText.text = $"Lv.{level}";
            }

            if (currentExpText != null)
            {
                currentExpText.text = $"{curExp:N0}/{maxExp:N0}";
            }

            if (expSlider != null)
            {
                expSlider.value = Mathf.Clamp01((float)curExp / maxExp);
            }

            if (confirmButton != null)
            {
                confirmButton.interactable = false;
            }

            if (confirmButtonText != null)
            {
                confirmButtonText.text = "XÁC NHẬN";
            }
        }
    }

    private void UpdateExpSlotDisplay(TextMeshProUGUI countText, int owned, int selected)
    {
        if (countText == null) return;
        if (selected > 0)
        {
            int remaining = Mathf.Max(0, owned - selected);
            countText.text = $"{remaining} <color=#4EFC85>(+{selected})</color>";
        }
        else
        {
            countText.text = owned.ToString();
        }
    }

    // ── BẢNG KẾT QUẢ THĂNG CẤP THÀNH CÔNG (PANEL LEVEL UP SUCCESS) ─────────────

    /// <summary>
    /// Hiển thị bảng PanelLevelUpSuccess với Avatar Tướng, Level cũ/mới và chỉ số ATK/DEF/HP.
    /// </summary>
    public void ShowLevelUpSuccessPopup(HeroLevelUpResult result)
    {
        if (result == null) return;
        if (showSuccessPopupOnlyOnLevelUp && !result.DidLevelUp) return;

        EnsureSuccessPanelReady(hideOnInit: false);
        if (levelUpSuccessPopup == null)
        {
            Debug.LogWarning("[HeroLevelUpView] Không tìm thấy PanelLevelUpSuccess trong PanelLevelUpHero.");
            return;
        }

        Sprite heroAvatar = ResolveResultHeroAvatar(result.HeroId);
        Transform punchTarget;

        if (levelUpSuccessView != null)
        {
            levelUpSuccessView.Show(result, heroAvatar);
            punchTarget = levelUpSuccessView.CardContainer;
        }
        else
        {
            levelUpSuccessPopup.SetActive(true);
            punchTarget = levelUpSuccessPopup.transform.Find("Image")
                       ?? levelUpSuccessPopup.transform.Find("CardContainer")
                       ?? levelUpSuccessPopup.transform;
        }

        if (popupPunchCoroutine != null)
        {
            StopCoroutine(popupPunchCoroutine);
        }
        popupPunchCoroutine = StartCoroutine(PunchScale(punchTarget, 1.05f, 0.25f));
    }

    public void CloseLevelUpSuccessPopup()
    {
        if (popupPunchCoroutine != null)
        {
            StopCoroutine(popupPunchCoroutine);
            popupPunchCoroutine = null;
        }

        if (levelUpSuccessView != null)
        {
            levelUpSuccessView.Hide();
            return;
        }

        if (levelUpSuccessPopup != null)
        {
            levelUpSuccessPopup.SetActive(false);
        }
    }

    /// <summary>
    /// Tìm kiếm và khởi tạo View điều khiển cho PanelLevelUpSuccess trong Scene.
    /// </summary>
    private void EnsureSuccessPanelReady(bool hideOnInit)
    {
        FindSuccessPanelReference();
        if (levelUpSuccessPopup == null) return;

        if (levelUpSuccessView == null && Application.isPlaying)
        {
            levelUpSuccessView = levelUpSuccessPopup.GetComponent<LevelUpSuccessView>()
                              ?? levelUpSuccessPopup.AddComponent<LevelUpSuccessView>();
        }

        if (levelUpSuccessView != null)
        {
            levelUpSuccessView.AutoFindReferences();
            levelUpSuccessView.BindButtons();
            levelUpSuccessView.OnConfirmClicked -= HandleSuccessPopupConfirm;
            levelUpSuccessView.OnConfirmClicked += HandleSuccessPopupConfirm;
        }

        if (hideOnInit)
        {
            CloseLevelUpSuccessPopup();
        }
    }

    private void FindSuccessPanelReference()
    {
        if (levelUpSuccessPopup == null)
        {
            var found = FindDeepChildRaw(transform, "PanelLevelUpSuccess")
                     ?? FindDeepChildRaw(transform, "LevelUpSuccessPopup");
            if (found != null)
            {
                levelUpSuccessPopup = found.gameObject;
            }
        }

        if (levelUpSuccessPopup != null && levelUpSuccessView == null)
        {
            levelUpSuccessView = levelUpSuccessPopup.GetComponent<LevelUpSuccessView>();
        }
    }

    private void HandleSuccessPopupConfirm()
    {
        CloseLevelUpSuccessPopup();
    }

    private Sprite ResolveResultHeroAvatar(string heroId)
    {
        if (currentHeroData != null && currentHeroData.Avatar != null)
        {
            return currentHeroData.Avatar;
        }

        if (string.IsNullOrEmpty(heroId)) return null;

        HeroStats stats = PlayerDataManager.Instance != null
            ? PlayerDataManager.Instance.ResolveHeroStats(heroId)
            : (SystemConfigManager.Instance != null ? SystemConfigManager.Instance.GetHeroStats(heroId) : null);

        return stats != null ? (stats.AvatarImage != null ? stats.AvatarImage : stats.Avatar) : null;
    }

    // ── TỰ ĐỘNG TÌM KIẾM THAM CHIẾU (AUTO FIND REFERENCES) ────────────────────

    /// <summary>
    /// Tự động tìm kiếm các component UI theo đúng cấu trúc Hierarchy của PanelLevelUpHero.
    /// </summary>
    public void AutoFindReferences()
    {
        if (panelRoot == null) panelRoot = gameObject;
        FindSuccessPanelReference();

        // 1. Tìm nút Back
        if (backButton == null)
        {
            var b = transform.Find("Back");
            if (b != null) backButton = b.GetComponent<Button>();
            if (backButton == null)
            {
                var found = FindDeepChild(transform, "Back");
                if (found != null) backButton = found.GetComponent<Button>();
            }
        }

        // 2. Tìm HeroName Text
        if (heroNameText == null)
        {
            var t = FindDeepChild(transform, "HeroName");
            if (t != null) heroNameText = t.GetComponent<TextMeshProUGUI>() ?? t.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        // 3. Tìm Role Text & Role Icon Image
        var roleTransform = FindDeepChild(transform, "Role");
        if (roleTransform != null)
        {
            if (roleText == null)
            {
                var rText = roleTransform.Find("HeroName (1)") ?? roleTransform.Find("HeroName") ?? roleTransform.Find("Text (TMP)");
                if (rText != null) roleText = rText.GetComponent<TextMeshProUGUI>();
                if (roleText == null)
                {
                    var tmps = roleTransform.GetComponentsInChildren<TextMeshProUGUI>(true);
                    if (tmps.Length > 0) roleText = tmps[0];
                }
            }

            if (roleIconImage == null)
            {
                var rImg = roleTransform.Find("Image") ?? roleTransform.Find("Icon");
                if (rImg != null) roleIconImage = rImg.GetComponent<Image>();
                if (roleIconImage == null)
                {
                    var imgs = roleTransform.GetComponentsInChildren<Image>(true);
                    for (int i = 0; i < imgs.Length; i++)
                    {
                        if (imgs[i].transform != roleTransform)
                        {
                            roleIconImage = imgs[i];
                            break;
                        }
                    }
                }
            }
        }

        // 4. Tìm Level Text
        if (levelText == null)
        {
            var t = FindDeepChild(transform, "Level");
            if (t != null) levelText = t.GetComponent<TextMeshProUGUI>() ?? t.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        // 5. Tìm Quality Image
        if (qualityImage == null)
        {
            var q = FindDeepChild(transform, "Quality");
            if (q != null) qualityImage = q.GetComponent<Image>();
        }

        // 6. Tìm Content Container trong ListCharacters/Scroll View/Viewport/Content
        if (contentContainer == null)
        {
            var listCharTrans = FindDeepChild(transform, "ListCharacters");
            if (listCharTrans != null)
            {
                var cTrans = listCharTrans.Find("Scroll View/Viewport/Content");
                if (cTrans != null) contentContainer = cTrans as RectTransform;
            }

            if (contentContainer == null)
            {
                var scroll = GetComponentInChildren<ScrollRect>(true);
                if (scroll != null && scroll.content != null) contentContainer = scroll.content;
            }
        }

        // 7. Tìm các nút Tab chức năng
        FindTabButtons();

        // 8. Tự động load Prefab CharacterSelect
        if (characterSelectPrefab == null)
        {
            characterSelectPrefab = Resources.Load<GameObject>("UI/CharacterSelect")
                                 ?? Resources.Load<GameObject>("CharacterSelect");
#if UNITY_EDITOR
            if (characterSelectPrefab == null)
            {
                characterSelectPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/CharacterSelect.prefab");
            }
#endif
        }

        // 9. Tìm thanh tiến trình EXP Slider & CurrentExp Text
        if (expSlider == null)
        {
            var sl = FindDeepChild(transform, "Slider");
            if (sl != null) expSlider = sl.GetComponent<Slider>();
        }

        if (currentExpText == null)
        {
            var ce = FindDeepChild(transform, "CurrentExp");
            if (ce != null) currentExpText = ce.GetComponent<TextMeshProUGUI>() ?? ce.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        // 10. Tìm các ô thẻ EXP (Exp1, Exp2, Exp3)
        AutoFindExpSlot("Exp1", ref exp1Button, ref exp1CountText);
        AutoFindExpSlot("Exp2", ref exp2Button, ref exp2CountText);
        AutoFindExpSlot("Exp3", ref exp3Button, ref exp3CountText);

        // 11. Tìm nút Xác nhận nâng cấp (Cofirm trong scene hoặc Confirm)
        if (confirmButton == null)
        {
            var cb = FindDeepChild(transform, "Cofirm") ?? FindDeepChild(transform, "Confirm") ?? FindDeepChild(transform, "ButtonConfirm");
            if (cb != null)
            {
                confirmButton = cb.GetComponent<Button>();
                if (confirmButtonText == null)
                {
                    confirmButtonText = cb.GetComponentInChildren<TextMeshProUGUI>(true);
                }
            }
        }

        // Dọn dẹp nút test runtime nếu còn sót lại từ trước
        var oldCheatBtn = FindDeepChild(transform, "BtnAddExpTest");
        if (oldCheatBtn != null)
        {
            Destroy(oldCheatBtn.gameObject);
        }
    }

    private void AutoFindExpSlot(string slotName, ref Button btn, ref TextMeshProUGUI countText)
    {
        var t = FindDeepChild(transform, slotName);
        if (t != null)
        {
            if (btn == null) btn = t.GetComponent<Button>();
            if (countText == null)
            {
                var tmps = t.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (tmps != null && tmps.Length > 0)
                {
                    countText = tmps[0];
                }
            }
        }
    }

    private void FindTabButtons()
    {
        var buttons = GetComponentsInChildren<Button>(true);
        foreach (var btn in buttons)
        {
            if (btn == backButton || btn == confirmButton) continue;
            if (levelUpSuccessPopup != null && btn.transform.IsChildOf(levelUpSuccessPopup.transform)) continue;

            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp == null) continue;

            string txt = tmp.text.Trim();
            if (txt.Contains("Cấp độ") && tabLevelButton == null) tabLevelButton = btn;
            else if (txt.Contains("Phẩm chất") && tabQualityButton == null) tabQualityButton = btn;
            else if (txt.Contains("Cấp sao") && tabStarButton == null) tabStarButton = btn;
            else if (txt.Contains("Kỹ năng") && tabSkillButton == null) tabSkillButton = btn;
            else if (txt.Contains("Thông tin") && tabInfoButton == null) tabInfoButton = btn;
        }
    }

    private Transform FindDeepChild(Transform parent, string childName)
    {
        return FindDeepChildInternal(parent, childName, ignoreSuccessPopup: true);
    }

    private Transform FindDeepChildRaw(Transform parent, string childName)
    {
        return FindDeepChildInternal(parent, childName, ignoreSuccessPopup: false);
    }

    private Transform FindDeepChildInternal(Transform parent, string childName, bool ignoreSuccessPopup)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (ignoreSuccessPopup &&
                (child.name.Equals("PanelLevelUpSuccess", StringComparison.OrdinalIgnoreCase) ||
                 child.name.Equals("LevelUpSuccessPopup", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (child.name.Equals(childName, StringComparison.OrdinalIgnoreCase)) return child;
            Transform found = FindDeepChildInternal(child, childName, ignoreSuccessPopup);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>
    /// Hiển thị chi tiết Tướng (Tên, Role, Level, Phẩm chất) lên PanelLevelUpHero.
    /// </summary>
    public void DisplayHeroDetail(HeroDisplayData data, HeroRosterView rosterView = null)
    {
        if (data == null) return;
        AutoFindReferences();
        StopLevelPulseImmediate();
        CloseLevelUpSuccessPopup();

        // Xóa lựa chọn thẻ cũ khi đổi Tướng
        pendingSelectedItems.Clear();

        if (heroNameText != null) heroNameText.text = data.HeroName;
        if (roleText != null) roleText.text = data.Role;
        if (levelText != null) levelText.text = data.FormattedLevel;

        // Cập nhật biểu tượng vai trò (Role Icon)
        if (roleIconImage != null)
        {
            Sprite rSprite = data.RoleSprite != null ? data.RoleSprite : (rosterView != null ? rosterView.GetRoleSprite(data.RoleType) : null);
            if (rSprite != null)
            {
                roleIconImage.sprite = rSprite;
                roleIconImage.preserveAspect = true;
                roleIconImage.enabled = true;
            }
            else
            {
                roleIconImage.enabled = false;
            }
        }

        // Cập nhật biểu tượng phẩm chất (Quality Image)
        if (qualityImage != null)
        {
            Sprite qSprite = data.RaritySprite != null ? data.RaritySprite : (rosterView != null ? rosterView.GetRaritySprite(data.Rarity) : null);
            if (qSprite != null)
            {
                qualityImage.sprite = qSprite;
                qualityImage.preserveAspect = true;
                qualityImage.enabled = true;
            }
            else
            {
                qualityImage.enabled = false;
            }
        }

        currentHeroData = data;
        currentRosterView = rosterView;
        RefreshExpDisplay();
        BindButtons();

        Debug.Log($"[HeroLevelUpView] Đang hiển thị chi tiết Tướng: {data.HeroName} | {data.FormattedLevel} | {data.Role} | Phẩm chất: {data.Rarity}");
    }

    /// <summary>
    /// Nạp danh sách các Tướng sở hữu vào Scroll View của PanelLevelUpHero bằng Prefab CharacterSelect.
    /// </summary>
    public List<CharacterSelectView> PopulateCharacters(List<HeroDisplayData> heroes, Action<HeroDisplayData> onSelect)
    {
        AutoFindReferences();

        if (contentContainer == null)
        {
            Debug.LogError("[HeroLevelUpView] Không tìm thấy contentContainer (ListCharacters/Scroll View/Viewport/Content)!");
            return spawnedItems;
        }

        if (characterSelectPrefab == null)
        {
            Debug.LogError("[HeroLevelUpView] Chưa gán characterSelectPrefab (Assets/Prefabs/UI/CharacterSelect.prefab)!");
            return spawnedItems;
        }

        var existingItems = new List<CharacterSelectView>();
        for (int i = 0; i < contentContainer.childCount; i++)
        {
            var child = contentContainer.GetChild(i);
            var itemView = child.GetComponent<CharacterSelectView>();
            if (itemView != null)
            {
                existingItems.Add(itemView);
            }
        }

        spawnedItems.Clear();

        for (int i = 0; i < heroes.Count; i++)
        {
            var heroData = heroes[i];
            if (heroData == null) continue;

            CharacterSelectView itemView = null;
            if (i < existingItems.Count)
            {
                itemView = existingItems[i];
            }
            else
            {
                GameObject newObj = Instantiate(characterSelectPrefab, contentContainer);
                newObj.transform.localScale = Vector3.one;
                itemView = newObj.GetComponent<CharacterSelectView>() ?? newObj.AddComponent<CharacterSelectView>();
            }

            if (itemView != null)
            {
                itemView.gameObject.SetActive(true);
                itemView.name = $"CharacterSelect_{heroData.HeroName}";
                itemView.Bind(heroData, h =>
                {
                    OnHeroSelected?.Invoke(h);
                    onSelect?.Invoke(h);
                });
                spawnedItems.Add(itemView);
            }
        }

        for (int i = heroes.Count; i < existingItems.Count; i++)
        {
            existingItems[i].gameObject.SetActive(false);
        }

        return spawnedItems;
    }

    /// <summary>
    /// Đánh dấu chọn viền vàng cho nhân vật hiện tại trong ScrollView.
    /// </summary>
    public void SetSelectedCharacter(string heroId)
    {
        if (string.IsNullOrEmpty(heroId)) return;

        for (int i = 0; i < spawnedItems.Count; i++)
        {
            var item = spawnedItems[i];
            if (item != null && item.Data != null)
            {
                bool isThis = item.Data.HeroId.Equals(heroId, StringComparison.OrdinalIgnoreCase);
                item.SetSelected(isThis);
            }
        }
    }

    /// <summary>
    /// Điều khiển hiển thị PanelLevelUpHero.
    /// </summary>
    public void SetPanelVisible(bool visible)
    {
        if (PanelRoot != null)
        {
            PanelRoot.SetActive(visible);
        }
        else
        {
            gameObject.SetActive(visible);
        }

        if (!visible)
        {
            pendingSelectedItems.Clear();
            StopLevelPulseImmediate();
            CloseLevelUpSuccessPopup();
        }
    }

#if UNITY_EDITOR
    private void Reset()
    {
        AutoFindReferences();
    }

    private void OnValidate()
    {
        AutoFindReferences();
        if (characterSelectPrefab == null)
        {
            characterSelectPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/CharacterSelect.prefab");
        }
    }
#endif
}
