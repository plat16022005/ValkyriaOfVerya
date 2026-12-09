using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện kết quả trận đấu (<c>PanelVictory</c> và <c>PanelDefeat</c>) trên <c>BattleScene</c> theo chuẩn MVC 5 lớp.
/// <para>
/// Trách nhiệm thuần View:
/// - Tự động tìm và liên kết các thành phần UI trong <c>PanelVictory</c> và <c>PanelDefeat</c>:
///   + 3 Ngôi sao đánh giá kết quả vượt ải (<c>Star/Image</c>, <c>Image (1)</c>, <c>Image (2)</c>).
///   + Danh sách ô phần thưởng vượt ải (<c>Scroll View/Viewport/Content</c> với mẫu <c>RewardBattle.prefab</c>).
///   + Cấp độ người chơi (<c>Lv.x</c>) và thanh tiến trình kinh nghiệm (<c>Slider</c>).
///   + Cụm 3 nút điều hướng ở <c>PanelVictory</c>: Về Sảnh (<c>Button</c>), Đánh Lại (<c>Button (1)</c>), Ải Tiếp Theo (<c>Button (2)</c>).
///   + Cụm 2 nút điều hướng ở <c>PanelDefeat</c>: Về Sảnh (<c>Button</c>), Thử Lại (<c>Button (2)</c>).
/// - Ẩn các bảng HUD chiến đấu khi bảng kết quả mở để tránh chồng lấp giao diện, và khôi phục lại khi đánh lại / qua ải mới.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class BattleResultPanelView : MonoBehaviour
{
    [Header("── 1. Gốc Bảng Chiến Thắng & Thất Bại ───────────")]
    [Tooltip("GameObject gốc của PanelVictory trong ViewUI")]
    [SerializeField] private GameObject panelVictoryRoot;

    [Tooltip("GameObject gốc của PanelDefeat trong ViewUI")]
    [SerializeField] private GameObject panelDefeatRoot;

    [Header("── 2. Thành Phần Bên Trong PanelVictory ─────────")]
    [Tooltip("Nhóm chứa 3 ngôi sao trên PanelVictory (ẩn trong chế độ Đấu trường)")]
    [SerializeField] private GameObject victoryStarGroup;

    [Tooltip("Text hiển thị thứ hạng Đấu trường trên PanelVictory (VD: Hạng 123 -> Hạng 100)")]
    [SerializeField] private TextMeshProUGUI victoryArenaRankText;

    [Tooltip("Khung Level & thanh EXP trên PanelVictory (ẩn trong chế độ Đấu trường)")]
    [SerializeField] private GameObject victoryLevelSection;

    [Tooltip("Danh sách 3 Image ngôi sao trên PanelVictory (theo thứ tự 1, 2, 3 Sao)")]
    [SerializeField] private List<Image> victoryStarImages = new List<Image>();

    [Tooltip("Transform Content của Scroll View phần thưởng trên PanelVictory")]
    [SerializeField] private Transform victoryRewardContent;

    [Tooltip("Prefab mẫu ô phần thưởng (Assets/Prefabs/UI/RewardBattle.prefab)")]
    [SerializeField] private GameObject rewardBattleTemplate;

    [Tooltip("Text hiển thị cấp độ người chơi (VD: Lv.100) trên PanelVictory")]
    [SerializeField] private TextMeshProUGUI victoryLevelText;

    [Tooltip("Slider thanh kinh nghiệm người chơi trên PanelVictory")]
    [SerializeField] private Slider victoryExpSlider;

    [Tooltip("Nút Về Sảnh (Home - Trái) trên PanelVictory")]
    [SerializeField] private Button victoryHomeButton;

    [Tooltip("Nút Đánh Lại (Replay - Giữa) trên PanelVictory")]
    [SerializeField] private Button victoryReplayButton;

    [Tooltip("Nút Ải Tiếp Theo (Next Stage - Phải) trên PanelVictory")]
    [SerializeField] private Button victoryNextButton;

    [Header("── 3. Thành Phần Bên Trong PanelDefeat ──────────")]
    [Tooltip("Hình trang trí chế độ Chiến dịch bên trong khung phụ của PanelDefeat (ẩn khi Đấu trường)")]
    [SerializeField] private GameObject defeatStoryBannerGraphic;

    [Tooltip("Text hiển thị thứ hạng Đấu trường trên PanelDefeat (VD: Hạng 100)")]
    [SerializeField] private TextMeshProUGUI defeatArenaRankText;

    [Tooltip("Nút Về Sảnh (Home - Trái) trên PanelDefeat")]
    [SerializeField] private Button defeatHomeButton;

    [Tooltip("Nút Thử Lại (Replay - Phải) trên PanelDefeat")]
    [SerializeField] private Button defeatReplayButton;

    // ── Events phát lên BattleResultController ───────────────────────────────
    public event Action OnHomeClicked;
    public event Action OnReplayClicked;
    public event Action OnNextStageClicked;

    private readonly List<GameObject> spawnedRewardSlots = new List<GameObject>();
    private readonly List<GameObject> hiddenCombatHudPanels = new List<GameObject>();
    private Coroutine presentationCoroutine;
    private bool isInitialized;

    private static readonly Color StarEarnedColor = new Color(1f, 0.94f, 0.35f, 1f);
    private static readonly Color StarUnearnedColor = new Color(0.28f, 0.25f, 0.35f, 0.55f);

    public bool IsResultVisible =>
        (panelVictoryRoot != null && panelVictoryRoot.activeSelf) ||
        (panelDefeatRoot != null && panelDefeatRoot.activeSelf);

    public Button VictoryHomeButton => victoryHomeButton;

    private void Awake()
    {
        AutoFindReferences();
        BindUIEvents();
    }

    private void OnDestroy()
    {
        UnbindUIEvents();
    }

    /// <summary>
    /// Tự động dò tìm toàn bộ tham chiếu tới <c>PanelVictory</c>, <c>PanelDefeat</c> và các phần tử con trong Scene.
    /// </summary>
    [ContextMenu("🔄 Tự Động Liên Kết PanelVictory & PanelDefeat")]
    public void AutoFindReferences()
    {
        Transform viewUiRoot = FindViewUiTransform();

        if (panelVictoryRoot == null)
        {
            panelVictoryRoot = FindSceneObjectByName(viewUiRoot, "PanelVictory");
        }

        if (panelDefeatRoot == null)
        {
            panelDefeatRoot = FindSceneObjectByName(viewUiRoot, "PanelDefeat");
        }

        if (panelVictoryRoot != null)
        {
            BindVictoryChildren(panelVictoryRoot.transform);
        }

        if (panelDefeatRoot != null)
        {
            BindDefeatChildren(panelDefeatRoot.transform);
        }

        if (rewardBattleTemplate == null)
        {
#if UNITY_EDITOR
            rewardBattleTemplate = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/RewardBattle.prefab");
#endif
            if (rewardBattleTemplate == null)
            {
                rewardBattleTemplate = CombatResourceCache.GetUiPrefab("UI/RewardBattle")
                                    ?? Resources.Load<GameObject>("UI/RewardBattle");
            }
        }

        isInitialized = true;
    }

    private void BindVictoryChildren(Transform victoryTr)
    {
        Transform bodyRoot = victoryTr.Find("Image") ?? victoryTr;

        // 1. Tìm nhóm 3 ngôi sao trong nhánh Star và text Hạng Đấu trường ngang cấp
        if (victoryStarImages == null) victoryStarImages = new List<Image>();
        victoryStarImages.RemoveAll(img => img == null);
        Transform starGroupTr = victoryStarGroup != null
            ? victoryStarGroup.transform
            : FindDeepChildByName(bodyRoot, "Star");
        if (starGroupTr != null)
        {
            if (victoryStarGroup == null)
            {
                victoryStarGroup = starGroupTr.gameObject;
            }

            if (victoryStarImages.Count == 0)
            {
                for (int i = 0; i < starGroupTr.childCount; i++)
                {
                    var img = starGroupTr.GetChild(i).GetComponent<Image>();
                    if (img != null)
                    {
                        victoryStarImages.Add(img);
                    }
                }
            }

            if (victoryArenaRankText == null && starGroupTr.parent != null)
            {
                var tmps = starGroupTr.parent.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    var tmp = tmps[i];
                    if (tmp != null && !tmp.transform.IsChildOf(starGroupTr))
                    {
                        victoryArenaRankText = tmp;
                        break;
                    }
                }
            }
        }

        // 2. Tìm Scroll View -> Viewport -> Content chứa RewardBattle
        if (victoryRewardContent == null)
        {
            var scrollRect = bodyRoot.GetComponentInChildren<ScrollRect>(true);
            if (scrollRect != null && scrollRect.content != null)
            {
                victoryRewardContent = scrollRect.content;
            }
            else
            {
                victoryRewardContent = FindDeepChildByName(bodyRoot, "Content");
            }
        }

        if (victoryRewardContent != null && rewardBattleTemplate == null && victoryRewardContent.childCount > 0)
        {
            rewardBattleTemplate = victoryRewardContent.GetChild(0).gameObject;
        }

        // 3. Tìm Slider EXP và Text Level (Lv.x)
        if (victoryExpSlider == null)
        {
            victoryExpSlider = bodyRoot.GetComponentInChildren<Slider>(true);
        }

        if (victoryExpSlider != null)
        {
            victoryExpSlider.interactable = false;
            if (victoryLevelText == null && victoryExpSlider.transform.parent != null)
            {
                victoryLevelText = victoryExpSlider.transform.parent.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            if (victoryLevelSection == null)
            {
                Transform sectionTr = victoryExpSlider.transform;
                while (sectionTr.parent != null && sectionTr.parent != bodyRoot)
                {
                    sectionTr = sectionTr.parent;
                }
                victoryLevelSection = sectionTr.gameObject;
            }
        }

        // 4. Tìm 3 nút điều hướng: Button (Home), Button (1) (Replay), Button (2) (Next Stage)
        if (victoryHomeButton == null || victoryReplayButton == null || victoryNextButton == null)
        {
            Transform btnHomeTr = bodyRoot.Find("Button");
            Transform btnReplayTr = bodyRoot.Find("Button (1)");
            Transform btnNextTr = bodyRoot.Find("Button (2)");

            if (btnHomeTr != null && victoryHomeButton == null)
                victoryHomeButton = btnHomeTr.GetComponent<Button>();
            if (btnReplayTr != null && victoryReplayButton == null)
                victoryReplayButton = btnReplayTr.GetComponent<Button>();
            if (btnNextTr != null && victoryNextButton == null)
                victoryNextButton = btnNextTr.GetComponent<Button>();

            // Dự phòng: Sắp xếp các Button theo tọa độ X từ trái qua phải nếu đổi tên
            if (victoryHomeButton == null || victoryReplayButton == null || victoryNextButton == null)
            {
                var allButtons = new List<Button>(bodyRoot.GetComponentsInChildren<Button>(true));
                allButtons.Sort((a, b) =>
                {
                    float ax = (a.transform as RectTransform)?.anchoredPosition.x ?? a.transform.localPosition.x;
                    float bx = (b.transform as RectTransform)?.anchoredPosition.x ?? b.transform.localPosition.x;
                    return ax.CompareTo(bx);
                });

                if (allButtons.Count >= 1 && victoryHomeButton == null) victoryHomeButton = allButtons[0];
                if (allButtons.Count >= 2 && victoryReplayButton == null) victoryReplayButton = allButtons[1];
                if (allButtons.Count >= 3 && victoryNextButton == null) victoryNextButton = allButtons[2];
            }
        }
    }

    private void BindDefeatChildren(Transform defeatTr)
    {
        Transform bodyRoot = defeatTr.Find("Image") ?? defeatTr;

        if (defeatArenaRankText == null)
        {
            var tmps = bodyRoot.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < tmps.Length; i++)
            {
                var tmp = tmps[i];
                if (tmp != null && tmp.GetComponentInParent<Button>(true) == null)
                {
                    defeatArenaRankText = tmp;
                    break;
                }
            }
        }

        if (defeatStoryBannerGraphic == null &&
            defeatArenaRankText != null &&
            defeatArenaRankText.transform.parent != null)
        {
            Transform bannerParent = defeatArenaRankText.transform.parent;
            for (int i = 0; i < bannerParent.childCount; i++)
            {
                Transform child = bannerParent.GetChild(i);
                if (child == null || child == defeatArenaRankText.transform) continue;
                if (child.GetComponent<Image>() != null)
                {
                    defeatStoryBannerGraphic = child.gameObject;
                    break;
                }
            }
        }

        if (defeatHomeButton == null || defeatReplayButton == null)
        {
            Transform btnHomeTr = bodyRoot.Find("Button");
            Transform btnReplayTr = bodyRoot.Find("Button (2)") ?? bodyRoot.Find("Button (1)");

            if (btnHomeTr != null && defeatHomeButton == null)
                defeatHomeButton = btnHomeTr.GetComponent<Button>();
            if (btnReplayTr != null && defeatReplayButton == null)
                defeatReplayButton = btnReplayTr.GetComponent<Button>();

            if (defeatHomeButton == null || defeatReplayButton == null)
            {
                var allButtons = new List<Button>(bodyRoot.GetComponentsInChildren<Button>(true));
                allButtons.Sort((a, b) =>
                {
                    float ax = (a.transform as RectTransform)?.anchoredPosition.x ?? a.transform.localPosition.x;
                    float bx = (b.transform as RectTransform)?.anchoredPosition.x ?? b.transform.localPosition.x;
                    return ax.CompareTo(bx);
                });

                if (allButtons.Count >= 1 && defeatHomeButton == null) defeatHomeButton = allButtons[0];
                if (allButtons.Count >= 2 && defeatReplayButton == null) defeatReplayButton = allButtons[allButtons.Count - 1];
            }
        }
    }

    public void BindUIEvents()
    {
        UnbindUIEvents();

        if (victoryHomeButton != null)
        {
            victoryHomeButton.onClick.AddListener(HandleHomeButtonClicked);
        }

        if (victoryReplayButton != null)
            victoryReplayButton.onClick.AddListener(HandleReplayButtonClicked);

        if (victoryNextButton != null)
            victoryNextButton.onClick.AddListener(HandleNextButtonClicked);

        if (defeatHomeButton != null)
            defeatHomeButton.onClick.AddListener(HandleHomeButtonClicked);

        if (defeatReplayButton != null)
            defeatReplayButton.onClick.AddListener(HandleReplayButtonClicked);
    }

    public void UnbindUIEvents()
    {
        if (victoryHomeButton != null)
            victoryHomeButton.onClick.RemoveListener(HandleHomeButtonClicked);

        if (victoryReplayButton != null)
            victoryReplayButton.onClick.RemoveListener(HandleReplayButtonClicked);

        if (victoryNextButton != null)
            victoryNextButton.onClick.RemoveListener(HandleNextButtonClicked);

        if (defeatHomeButton != null)
            defeatHomeButton.onClick.RemoveListener(HandleHomeButtonClicked);

        if (defeatReplayButton != null)
            defeatReplayButton.onClick.RemoveListener(HandleReplayButtonClicked);
    }

    private void HandleHomeButtonClicked() => OnHomeClicked?.Invoke();
    private void HandleReplayButtonClicked() => OnReplayClicked?.Invoke();
    private void HandleNextButtonClicked() => OnNextStageClicked?.Invoke();

    // ── HIỂN THỊ & ẨN BẢNG KẾT QUẢ ──────────────────────────────────────────

    /// <summary>
    /// Ẩn cả hai bảng <c>PanelVictory</c> và <c>PanelDefeat</c>, đồng thời khôi phục lại HUD chiến đấu nếu cần.
    /// </summary>
    public void HideAllResultPanels(bool restoreCombatHud = true)
    {
        if (!isInitialized) AutoFindReferences();

        if (presentationCoroutine != null)
        {
            StopCoroutine(presentationCoroutine);
            presentationCoroutine = null;
        }

        if (panelVictoryRoot != null && panelVictoryRoot.activeSelf)
        {
            panelVictoryRoot.SetActive(false);
        }

        if (panelDefeatRoot != null && panelDefeatRoot.activeSelf)
        {
            panelDefeatRoot.SetActive(false);
        }

        if (restoreCombatHud)
        {
            RestoreCombatHudPanels();
        }
    }

    /// <summary>
    /// Mở bảng Chiến Thắng (<c>PanelVictory</c>), hiển thị số Sao đạt được (1..3), phần thưởng vượt ải và thanh cấp độ/kinh nghiệm.
    /// </summary>
    public void ShowVictory(
        int earnedStars,
        int playerLevel,
        float expNormalized,
        IReadOnlyList<CampaignRewardDisplayItem> rewardItems,
        bool canGoNextStage)
    {
        if (!isInitialized)
        {
            AutoFindReferences();
            BindUIEvents();
        }

        if (presentationCoroutine != null)
        {
            StopCoroutine(presentationCoroutine);
            presentationCoroutine = null;
        }

        HideCombatHudPanelsForResultScreen();

        if (panelDefeatRoot != null && panelDefeatRoot.activeSelf)
        {
            panelDefeatRoot.SetActive(false);
        }

        if (panelVictoryRoot == null)
        {
            Debug.LogWarning("[BattleResultPanelView] Không tìm thấy PanelVictory trên BattleScene!");
            return;
        }

        panelVictoryRoot.SetActive(true);
        panelVictoryRoot.transform.SetAsLastSibling();

        ApplyVictoryDisplayMode(isArenaMode: false);

        int clampedStars = Mathf.Clamp(earnedStars, 1, 3);
        RenderPlayerLevelAndExpImmediate(playerLevel, 0f);
        RenderRewardItems(rewardItems);
        SetButtonsInteractable(true, canGoNextStage);

        if (gameObject.activeInHierarchy)
        {
            presentationCoroutine = StartCoroutine(
                PlayVictoryPresentationRoutine(clampedStars, Mathf.Clamp01(expNormalized)));
        }
        else
        {
            ApplyStarsImmediate(clampedStars);
            RenderPlayerLevelAndExpImmediate(playerLevel, expNormalized);
        }
    }

    /// <summary>
    /// Mở bảng Chiến Thắng Đấu trường (<c>PanelVictory</c>): ẩn Sao và Level/EXP, hiện Hạng và thưởng Vàng.
    /// </summary>
    public void ShowArenaVictory(
        string arenaRankText,
        IReadOnlyList<CampaignRewardDisplayItem> rewardItems)
    {
        if (!isInitialized)
        {
            AutoFindReferences();
            BindUIEvents();
        }

        if (presentationCoroutine != null)
        {
            StopCoroutine(presentationCoroutine);
            presentationCoroutine = null;
        }

        HideCombatHudPanelsForResultScreen();

        if (panelDefeatRoot != null && panelDefeatRoot.activeSelf)
        {
            panelDefeatRoot.SetActive(false);
        }

        if (panelVictoryRoot == null)
        {
            Debug.LogWarning("[BattleResultPanelView] Không tìm thấy PanelVictory trên BattleScene!");
            return;
        }

        panelVictoryRoot.SetActive(true);
        panelVictoryRoot.transform.SetAsLastSibling();

        ApplyVictoryDisplayMode(isArenaMode: true, arenaRankText);
        RenderRewardItems(rewardItems);
        SetButtonsInteractable(true, canGoNextStage: false);

        if (gameObject.activeInHierarchy)
        {
            presentationCoroutine = StartCoroutine(
                PlayPanelPopInRoutine(panelVictoryRoot.transform.Find("Image") ?? panelVictoryRoot.transform));
        }
    }

    /// <summary>
    /// Cập nhật thứ hạng và phần thưởng Đấu trường trên <c>PanelVictory</c> sau khi nhận phản hồi từ Server.
    /// </summary>
    public void UpdateArenaVictoryServerData(
        string arenaRankText,
        IReadOnlyList<CampaignRewardDisplayItem> rewardItems)
    {
        if (panelVictoryRoot == null || !panelVictoryRoot.activeSelf) return;

        ApplyVictoryDisplayMode(isArenaMode: true, arenaRankText);
        RenderRewardItems(rewardItems);
        SetButtonsInteractable(true, canGoNextStage: false);
    }

    /// <summary>
    /// Cập nhật lại danh sách phần thưởng và cấp độ trên <c>PanelVictory</c> sau khi nhận phản hồi chính thức từ Cloud Function.
    /// </summary>
    public void UpdateVictoryServerData(
        int earnedStars,
        int playerLevel,
        float expNormalized,
        IReadOnlyList<CampaignRewardDisplayItem> rewardItems,
        bool canGoNextStage)
    {
        if (panelVictoryRoot == null || !panelVictoryRoot.activeSelf) return;

        if (victoryLevelText != null)
        {
            victoryLevelText.text = $"Lv.{Mathf.Max(1, playerLevel)}";
        }

        if (victoryExpSlider != null)
        {
            victoryExpSlider.minValue = 0f;
            victoryExpSlider.maxValue = 1f;
            victoryExpSlider.value = Mathf.Clamp01(expNormalized);
        }

        ApplyStarsImmediate(Mathf.Clamp(earnedStars, 1, 3));
        RenderRewardItems(rewardItems);
        SetButtonsInteractable(true, canGoNextStage);
    }

    /// <summary>
    /// Mở bảng Thất Bại (<c>PanelDefeat</c>).
    /// </summary>
    public void ShowDefeat()
    {
        if (!isInitialized)
        {
            AutoFindReferences();
            BindUIEvents();
        }

        if (presentationCoroutine != null)
        {
            StopCoroutine(presentationCoroutine);
            presentationCoroutine = null;
        }

        HideCombatHudPanelsForResultScreen();

        if (panelVictoryRoot != null && panelVictoryRoot.activeSelf)
        {
            panelVictoryRoot.SetActive(false);
        }

        if (panelDefeatRoot == null)
        {
            Debug.LogWarning("[BattleResultPanelView] Không tìm thấy PanelDefeat trên BattleScene!");
            return;
        }

        panelDefeatRoot.SetActive(true);
        panelDefeatRoot.transform.SetAsLastSibling();
        ApplyDefeatDisplayMode(isArenaMode: false);
        SetButtonsInteractable(true, canGoNextStage: false);

        if (gameObject.activeInHierarchy)
        {
            presentationCoroutine = StartCoroutine(PlayPanelPopInRoutine(panelDefeatRoot.transform.Find("Image") ?? panelDefeatRoot.transform));
        }
    }

    /// <summary>
    /// Mở bảng Thất Bại Đấu trường (<c>PanelDefeat</c>): ẩn ảnh Chiến dịch và hiện Hạng hiện tại.
    /// </summary>
    public void ShowArenaDefeat(string arenaRankText)
    {
        if (!isInitialized)
        {
            AutoFindReferences();
            BindUIEvents();
        }

        if (presentationCoroutine != null)
        {
            StopCoroutine(presentationCoroutine);
            presentationCoroutine = null;
        }

        HideCombatHudPanelsForResultScreen();

        if (panelVictoryRoot != null && panelVictoryRoot.activeSelf)
        {
            panelVictoryRoot.SetActive(false);
        }

        if (panelDefeatRoot == null)
        {
            Debug.LogWarning("[BattleResultPanelView] Không tìm thấy PanelDefeat trên BattleScene!");
            return;
        }

        panelDefeatRoot.SetActive(true);
        panelDefeatRoot.transform.SetAsLastSibling();
        ApplyDefeatDisplayMode(isArenaMode: true, arenaRankText);
        SetButtonsInteractable(true, canGoNextStage: false);

        if (gameObject.activeInHierarchy)
        {
            presentationCoroutine = StartCoroutine(PlayPanelPopInRoutine(panelDefeatRoot.transform.Find("Image") ?? panelDefeatRoot.transform));
        }
    }

    /// <summary>
    /// Cập nhật thứ hạng Đấu trường trên <c>PanelDefeat</c> sau khi nhận phản hồi từ Server.
    /// </summary>
    public void UpdateArenaDefeatServerData(string arenaRankText)
    {
        if (panelDefeatRoot == null || !panelDefeatRoot.activeSelf) return;

        ApplyDefeatDisplayMode(isArenaMode: true, arenaRankText);
    }

    private void ApplyVictoryDisplayMode(bool isArenaMode, string arenaRankText = null)
    {
        if (victoryStarGroup != null)
        {
            victoryStarGroup.SetActive(!isArenaMode);
        }

        if (victoryLevelSection != null)
        {
            victoryLevelSection.SetActive(!isArenaMode);
        }

        if (victoryArenaRankText != null)
        {
            victoryArenaRankText.gameObject.SetActive(isArenaMode);
            if (isArenaMode)
            {
                victoryArenaRankText.text = arenaRankText ?? string.Empty;
            }
        }
    }

    private void ApplyDefeatDisplayMode(bool isArenaMode, string arenaRankText = null)
    {
        if (defeatStoryBannerGraphic != null)
        {
            defeatStoryBannerGraphic.SetActive(!isArenaMode);
        }

        if (defeatArenaRankText != null)
        {
            defeatArenaRankText.gameObject.SetActive(isArenaMode);
            if (isArenaMode)
            {
                defeatArenaRankText.text = arenaRankText ?? string.Empty;
            }
        }
    }

    public void SetButtonsInteractable(bool interactable, bool canGoNextStage = true)
    {
        if (victoryHomeButton != null) victoryHomeButton.interactable = interactable;
        if (victoryReplayButton != null) victoryReplayButton.interactable = interactable;
        if (victoryNextButton != null) victoryNextButton.interactable = interactable && canGoNextStage;

        if (defeatHomeButton != null) defeatHomeButton.interactable = interactable;
        if (defeatReplayButton != null) defeatReplayButton.interactable = interactable;
    }

    // ── RENDER CHI TIẾT SAO, PHẦN THƯỞNG, LEVEL/EXP ──────────────────────────

    private void ApplyStarsImmediate(int earnedStars)
    {
        if (victoryStarImages == null) return;
        for (int i = 0; i < victoryStarImages.Count; i++)
        {
            var starImg = victoryStarImages[i];
            if (starImg == null) continue;
            bool earned = (i < earnedStars);
            starImg.color = earned ? StarEarnedColor : StarUnearnedColor;
            starImg.transform.localScale = Vector3.one;
        }
    }

    private void RenderPlayerLevelAndExpImmediate(int playerLevel, float expNormalized)
    {
        if (victoryLevelText != null)
        {
            victoryLevelText.text = $"Lv.{Mathf.Max(1, playerLevel)}";
        }

        if (victoryExpSlider != null)
        {
            victoryExpSlider.minValue = 0f;
            victoryExpSlider.maxValue = 1f;
            victoryExpSlider.value = Mathf.Clamp01(expNormalized);
        }
    }

    private void RenderRewardItems(IReadOnlyList<CampaignRewardDisplayItem> rewardItems)
    {
        if (victoryRewardContent == null) return;

        if (spawnedRewardSlots.Count == 0)
        {
            for (int i = 0; i < victoryRewardContent.childCount; i++)
            {
                var childGo = victoryRewardContent.GetChild(i).gameObject;
                if (childGo != null)
                {
                    spawnedRewardSlots.Add(childGo);
                }
            }
        }

        int count = rewardItems != null ? rewardItems.Count : 0;
        while (spawnedRewardSlots.Count < count && rewardBattleTemplate != null)
        {
            var clone = Instantiate(rewardBattleTemplate, victoryRewardContent);
            clone.name = $"RewardBattle_{spawnedRewardSlots.Count + 1}";
            spawnedRewardSlots.Add(clone);
        }

        for (int i = 0; i < spawnedRewardSlots.Count; i++)
        {
            var slotGo = spawnedRewardSlots[i];
            if (slotGo == null) continue;

            if (i >= count || rewardItems[i] == null || rewardItems[i].Quantity <= 0)
            {
                slotGo.SetActive(false);
                continue;
            }

            slotGo.SetActive(true);
            var item = rewardItems[i];

            // Child 0 trên RewardBattle.prefab là Image hiển thị Icon vật phẩm / tiền tệ
            Transform iconTr = slotGo.transform.childCount > 0 ? slotGo.transform.GetChild(0) : null;
            Image iconImg = iconTr != null ? iconTr.GetComponent<Image>() : null;
            if (iconImg != null)
            {
                if (item.Icon != null)
                {
                    iconImg.sprite = item.Icon;
                }
                iconImg.preserveAspect = true;
                iconImg.color = Color.white;
            }

            // TextMeshProUGUI bên trong thanh nhãn tím hiển thị số lượng
            var qtyTmp = slotGo.GetComponentInChildren<TextMeshProUGUI>(true);
            if (qtyTmp != null)
            {
                qtyTmp.text = PlayerWalletDocument.FormatCurrency(item.Quantity);
                qtyTmp.color = Color.white;
            }
        }
    }

    // ── HIỆU ỨNG DIỄN HOẠT (UNSCALED TIME COROUTINES) ────────────────────────

    private IEnumerator PlayVictoryPresentationRoutine(int earnedStars, float targetExpNormalized)
    {
        Transform bodyTr = panelVictoryRoot.transform.Find("Image") ?? panelVictoryRoot.transform;

        // Đặt trạng thái ban đầu cho 3 ngôi sao trước khi bật sáng lần lượt
        if (victoryStarImages != null)
        {
            for (int i = 0; i < victoryStarImages.Count; i++)
            {
                var starImg = victoryStarImages[i];
                if (starImg == null) continue;
                starImg.color = StarUnearnedColor;
                starImg.transform.localScale = Vector3.one * 0.85f;
            }
        }

        yield return PlayPanelPopInRoutine(bodyTr);

        // Bật sáng từng ngôi sao đạt được (1 -> earnedStars) với hiệu ứng nảy nhẹ
        if (victoryStarImages != null)
        {
            for (int i = 0; i < victoryStarImages.Count; i++)
            {
                var starImg = victoryStarImages[i];
                if (starImg == null) continue;

                if (i < earnedStars)
                {
                    starImg.color = StarEarnedColor;
                    float dur = 0.22f;
                    float elapsed = 0f;
                    while (elapsed < dur)
                    {
                        elapsed += Time.unscaledDeltaTime;
                        float t = Mathf.Clamp01(elapsed / dur);
                        float scale = t < 0.6f
                            ? Mathf.Lerp(0.5f, 1.22f, t / 0.6f)
                            : Mathf.Lerp(1.22f, 1.0f, (t - 0.6f) / 0.4f);
                        starImg.transform.localScale = Vector3.one * scale;
                        yield return null;
                    }
                    starImg.transform.localScale = Vector3.one;
                }
                else
                {
                    starImg.color = StarUnearnedColor;
                    starImg.transform.localScale = Vector3.one;
                }
            }
        }

        // Chạy mượt thanh Slider EXP
        if (victoryExpSlider != null)
        {
            float expDur = 0.45f;
            float expElapsed = 0f;
            float startVal = 0f;
            while (expElapsed < expDur)
            {
                expElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(expElapsed / expDur);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                victoryExpSlider.value = Mathf.Lerp(startVal, targetExpNormalized, eased);
                yield return null;
            }
            victoryExpSlider.value = targetExpNormalized;
        }

        presentationCoroutine = null;
    }

    private static IEnumerator PlayPanelPopInRoutine(Transform targetTr)
    {
        if (targetTr == null) yield break;

        float duration = 0.22f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float scale = t < 0.7f
                ? Mathf.Lerp(0.86f, 1.03f, t / 0.7f)
                : Mathf.Lerp(1.03f, 1.0f, (t - 0.7f) / 0.3f);
            targetTr.localScale = Vector3.one * scale;
            yield return null;
        }
        targetTr.localScale = Vector3.one;
    }

    // ── QUẢN LÝ ẨN/HIỆN CÁC PANEL HUD CHIẾN ĐẤU TRÁNH CHỒNG LẤP ──────────────

    private void HideCombatHudPanelsForResultScreen()
    {
        Transform viewUiRoot = FindViewUiTransform();
        if (viewUiRoot == null) return;

        string[] combatHudNames =
        {
            "PanelHUD",
            "PanelButtonSkill",
            "PanelActionBar",
            "PanelAction",
            "PanelDameDetail",
            "PanelTotalDame",
            "PanelSkillAction",
            "PanelDetailHero"
        };

        for (int i = 0; i < combatHudNames.Length; i++)
        {
            Transform child = viewUiRoot.Find(combatHudNames[i]);
            if (child != null && child.gameObject.activeSelf)
            {
                if (!hiddenCombatHudPanels.Contains(child.gameObject))
                {
                    hiddenCombatHudPanels.Add(child.gameObject);
                }
                child.gameObject.SetActive(false);
            }
        }
    }

    private void RestoreCombatHudPanels()
    {
        for (int i = 0; i < hiddenCombatHudPanels.Count; i++)
        {
            var go = hiddenCombatHudPanels[i];
            if (go != null)
            {
                // Các popup phụ tạm thời (PanelTotalDame, PanelSkillAction, PanelDetailHero) giữ mặc định ẩn
                bool isTransientPopup =
                    go.name.Equals("PanelTotalDame", StringComparison.OrdinalIgnoreCase) ||
                    go.name.Equals("PanelSkillAction", StringComparison.OrdinalIgnoreCase) ||
                    go.name.Equals("PanelDetailHero", StringComparison.OrdinalIgnoreCase);

                if (!isTransientPopup)
                {
                    go.SetActive(true);
                }
            }
        }
        hiddenCombatHudPanels.Clear();
    }

    // ── TIỆN ÍCH TÌM KIẾM TRONG SCENE ────────────────────────────────────────

    private Transform FindViewUiTransform()
    {
        if (panelVictoryRoot != null && panelVictoryRoot.transform.parent != null)
        {
            return panelVictoryRoot.transform.parent;
        }
        if (panelDefeatRoot != null && panelDefeatRoot.transform.parent != null)
        {
            return panelDefeatRoot.transform.parent;
        }

        var viewUiGo = GameObject.Find("ViewUI");
        if (viewUiGo != null) return viewUiGo.transform;

        var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < allTransforms.Length; i++)
        {
            var tr = allTransforms[i];
            if (tr != null && tr.gameObject.scene.isLoaded &&
                tr.name.Equals("ViewUI", StringComparison.OrdinalIgnoreCase))
            {
                return tr;
            }
        }
        return null;
    }

    private static GameObject FindSceneObjectByName(Transform preferredParent, string targetName)
    {
        if (preferredParent != null)
        {
            Transform direct = preferredParent.Find(targetName);
            if (direct != null) return direct.gameObject;
        }

        var allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int i = 0; i < allObjects.Length; i++)
        {
            var go = allObjects[i];
            if (go != null && go.scene.isLoaded &&
                go.name.Equals(targetName, StringComparison.OrdinalIgnoreCase))
            {
                return go;
            }
        }
        return null;
    }

    private static Transform FindDeepChildByName(Transform parent, string targetName)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child == null) continue;
            if (child.name.Equals(targetName, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }
            Transform found = FindDeepChildByName(child, targetName);
            if (found != null) return found;
        }
        return null;
    }
}
