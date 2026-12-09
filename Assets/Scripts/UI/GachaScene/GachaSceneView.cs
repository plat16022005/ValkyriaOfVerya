using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Quản lý toàn bộ hiển thị UI của GachaScene theo mô hình MVC thuần túy.
/// Không truy cập trực tiếp Singleton/Service; chỉ nhận dữ liệu đã chuẩn hóa từ Controller và phát Event UI.
/// </summary>
[DisallowMultipleComponent]
public class GachaSceneView : MonoBehaviour
{
    [Header("── Cấu Hình Sprite UI ──────────────────────────")]
    [SerializeField] private GachaUiSpriteConfig spriteConfig;

    [Header("── Khung Chính & Showcase Banner (3D Plane / UI)")]
    [SerializeField] private RectTransform panelRoot;
    [SerializeField] private RectTransform leftPanelRoot;
    [SerializeField] private RectTransform rightPanelFrame;
    [SerializeField] private Renderer bannerPlaneRenderer;
    [Tooltip("Tùy chọn: chỉ gắn nếu muốn vẽ thêm lên 2D UI Image. Không tự tạo runtime để tránh che model 3D Gashapon.")]
    [SerializeField] private Image rightBannerArtworkImage;

    [Header("── Danh Sách Tab Banner (ScrollView) ───────────")]
    [SerializeField] private RectTransform bannerListContent;
    [SerializeField] private GameObject bannerTabTemplate;

    [Header("── Khung Tướng Tiêu Điểm (OwnedHero) ───────────")]
    [SerializeField] private RectTransform ownedHeroRoot;
    [SerializeField] private Image spotlightAvatarImage;
    [SerializeField] private TextMeshProUGUI spotlightNameText;
    [SerializeField] private Image spotlightRoleIconImage;
    [SerializeField] private TextMeshProUGUI spotlightRoleText;

    [Header("── 3 Slot Tướng Trong Pool (ObtainableHeroes) ───")]
    [SerializeField] private RectTransform obtainableHeroesContainer;

    [Header("── Thanh Tiền Tệ & Nút Đóng (Top-Right Bar) ────")]
    [SerializeField] private Button closeButton;
    [SerializeField] private TextMeshProUGUI premiumTicketText;
    [SerializeField] private TextMeshProUGUI standardTicketText;
    [SerializeField] private TextMeshProUGUI gemsText;

    [Header("── Nút Quay Gacha (Single & Multi Roll) ────────")]
    [SerializeField] private Button singleRollButton;
    [SerializeField] private Image singleRollCostIcon;
    [SerializeField] private TextMeshProUGUI singleRollCostText;
    [SerializeField] private TextMeshProUGUI singleRollLabelText;
    [Space(4)]
    [SerializeField] private Button multiRollButton;
    [SerializeField] private Image multiRollCostIcon;
    [SerializeField] private TextMeshProUGUI multiRollCostText;
    [SerializeField] private TextMeshProUGUI multiRollLabelText;

    [Header("── Bảng Kết Quả Quay Gacha (Reward Panel) ───────")]
    [SerializeField] private GachaRewardPanelView rewardPanelView;
    [SerializeField] private GameObject heroRewardPrefab = null;

    public event Action<GachaBannerConfig> OnBannerSelected;
    public event Action OnCloseClicked;
    public event Action OnSingleRollClicked;
    public event Action OnMultiRollClicked;
    public event Action OnRewardPanelConfirmed;
    public event Action OnRewardPanelShown;

    public Button SingleRollButton => singleRollButton;
    public Button MultiRollButton => multiRollButton;
    public Button CloseButton => closeButton;
    public Button RewardConfirmButton => rewardPanelView != null ? rewardPanelView.ConfirmButton : null;

    private static readonly int BaseMapPropertyId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexPropertyId = Shader.PropertyToID("_MainTex");

    private readonly List<GachaBannerTabView> bannerTabPool = new List<GachaBannerTabView>();
    private readonly List<GachaObtainableHeroCardView> heroCardPool = new List<GachaObtainableHeroCardView>();
    private Transform topBarTransform;
    private Sprite topBarPremiumTicketIcon;
    private Sprite topBarStandardTicketIcon;
    private Sprite topBarGemIcon;
    private Material runtimeBannerMaterial;
    private bool defaultPlaneMaterialCaptured;
    private Texture defaultBaseTexture;
    private Vector2 defaultBaseScale = Vector2.one;
    private Vector2 defaultBaseOffset = Vector2.zero;
    private Texture defaultMainTexture;
    private Vector2 defaultMainScale = Vector2.one;
    private Vector2 defaultMainOffset = Vector2.zero;
    private bool referencesInitialized;
    private bool isRollingLocked;

    private void Awake()
    {
        AutoFindReferences();
        BindStaticButtons();
        InitializeRewardPanel();
    }

    private void OnDisable()
    {
        HideRollRewards();
    }

    public void AutoFindReferences()
    {
        if (spriteConfig == null)
        {
            spriteConfig = GachaUiSpriteConfig.LoadOrCached();
        }

#if UNITY_EDITOR
        if (heroRewardPrefab == null)
        {
            heroRewardPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/HeroReward.prefab");
        }
#endif

        FindPanels();
        FindRewardPanelReferences();
        FindBannerListReferences();
        FindSpotlightReferences();
        FindObtainableHeroesReferences();
        FindTopCurrencyBarReferences();
        FindRollButtonReferences();
        FindBannerPlaneRenderer();

        referencesInitialized = true;
    }

    private void FindPanels()
    {
        if (panelRoot == null)
        {
            Transform directPanel = transform.Find("Panel");
            if (directPanel != null)
            {
                panelRoot = directPanel as RectTransform;
            }
            else if (gameObject.name.Equals("Panel", StringComparison.OrdinalIgnoreCase))
            {
                panelRoot = transform as RectTransform;
            }
            else
            {
                var found = FindDeepChild(transform, "Panel");
                if (found != null) panelRoot = found as RectTransform;
            }
        }

        if (panelRoot == null) return;

        // Trong GachaScene, Panel có 2 child cùng tên "Image": bên trái chứa Scroll View/OwnedHero, bên phải chứa Top Bar
        if (leftPanelRoot == null || rightPanelFrame == null)
        {
            for (int i = 0; i < panelRoot.childCount; i++)
            {
                RectTransform child = panelRoot.GetChild(i) as RectTransform;
                if (child == null) continue;
                if (IsRewardPanelCandidate(child)) continue;

                bool isLeft = FindDeepChild(child, "ObtainableHeroes") != null
                           || FindDeepChild(child, "OwnedHero") != null
                           || FindDeepChild(child, "Scroll View") != null;

                if (isLeft)
                {
                    if (leftPanelRoot == null) leftPanelRoot = child;
                }
                else
                {
                    if (rightPanelFrame == null) rightPanelFrame = child;
                }
            }
        }
    }

    private bool IsRewardPanelCandidate(Transform candidate)
    {
        if (candidate == null) return false;
        if (candidate == transform || (panelRoot != null && candidate == panelRoot)) return false;
        if (candidate.GetComponent<GachaSceneView>() != null) return false;
        if (FindDeepChild(candidate, "ObtainableHeroes") != null || FindDeepChild(candidate, "OwnedHero") != null) return false;

        if (candidate.GetComponent<GachaRewardPanelView>() != null) return true;
        return candidate.Find("Confirm") != null
            && candidate.GetComponentInChildren<ScrollRect>(true) != null;
    }

    private bool IsValidRewardPanel(GachaRewardPanelView candidateView)
    {
        if (candidateView == null) return false;

        Transform candidateTransform = candidateView.transform;
        if (candidateTransform == transform) return false;
        if (panelRoot != null && candidateTransform == panelRoot) return false;
        if (leftPanelRoot != null && candidateTransform == leftPanelRoot) return false;
        if (rightPanelFrame != null && candidateTransform == rightPanelFrame) return false;
        if (candidateView.GetComponent<GachaSceneView>() != null) return false;
        if (FindDeepChild(candidateTransform, "ObtainableHeroes") != null || FindDeepChild(candidateTransform, "OwnedHero") != null) return false;

        GameObject targetRoot = candidateView.TargetPanelRoot;
        if (targetRoot != null)
        {
            Transform targetTransform = targetRoot.transform;
            if (targetTransform == transform) return false;
            if (panelRoot != null && targetTransform == panelRoot) return false;
            if (leftPanelRoot != null && targetTransform == leftPanelRoot) return false;
            if (rightPanelFrame != null && targetTransform == rightPanelFrame) return false;
        }

        return true;
    }

    private void FindRewardPanelReferences()
    {
        if (!IsValidRewardPanel(rewardPanelView))
        {
            rewardPanelView = null;
        }

        if (rewardPanelView == null)
        {
            Transform searchScope = panelRoot != null ? panelRoot : transform;
            GachaRewardPanelView[] existingViews = searchScope.GetComponentsInChildren<GachaRewardPanelView>(true);
            for (int i = 0; i < existingViews.Length; i++)
            {
                if (IsValidRewardPanel(existingViews[i]))
                {
                    rewardPanelView = existingViews[i];
                    break;
                }
            }

            if (rewardPanelView == null && panelRoot != null)
            {
                for (int i = 0; i < panelRoot.childCount; i++)
                {
                    Transform child = panelRoot.GetChild(i);
                    if (child == null || child == leftPanelRoot || child == rightPanelFrame || child == panelRoot) continue;
                    if (FindDeepChild(child, "ObtainableHeroes") != null || FindDeepChild(child, "OwnedHero") != null) continue;

                    if (IsRewardPanelCandidate(child) || child.name.Equals("Panel", StringComparison.OrdinalIgnoreCase))
                    {
                        rewardPanelView = child.GetComponent<GachaRewardPanelView>()
                                       ?? child.gameObject.AddComponent<GachaRewardPanelView>();
                        break;
                    }
                }
            }

            if (rewardPanelView == null)
            {
                Transform confirmTr = FindDeepChild(searchScope, "Confirm");
                if (confirmTr != null
                    && confirmTr.parent != null
                    && confirmTr.parent != transform
                    && confirmTr.parent != panelRoot
                    && confirmTr.parent != leftPanelRoot
                    && confirmTr.parent != rightPanelFrame
                    && FindDeepChild(confirmTr.parent, "ObtainableHeroes") == null
                    && FindDeepChild(confirmTr.parent, "OwnedHero") == null)
                {
                    Transform panelTr = confirmTr.parent;
                    rewardPanelView = panelTr.GetComponent<GachaRewardPanelView>()
                                   ?? panelTr.gameObject.AddComponent<GachaRewardPanelView>();
                }
            }
        }

        if (IsValidRewardPanel(rewardPanelView))
        {
            if (heroRewardPrefab != null)
            {
                rewardPanelView.SetHeroRewardPrefab(heroRewardPrefab);
            }
            rewardPanelView.AutoFindReferences();
        }
        else
        {
            rewardPanelView = null;
        }
    }

    private void FindBannerListReferences()
    {
        Transform searchScope = leftPanelRoot != null ? leftPanelRoot : transform;

        if (bannerListContent == null)
        {
            Transform scrollTr = FindDeepChild(searchScope, "Scroll View");
            Transform contentTr = scrollTr != null
                ? (scrollTr.Find("Viewport/Content") ?? FindDeepChild(scrollTr, "Content"))
                : FindDeepChild(searchScope, "Content");

            if (contentTr != null) bannerListContent = contentTr as RectTransform;
        }

        if (bannerListContent == null) return;

        // Gom toàn bộ tab mẫu có sẵn trong Content và ghi nhớ tab đầu tiên làm Template
        if (bannerTabPool.Count == 0)
        {
            for (int i = 0; i < bannerListContent.childCount; i++)
            {
                Transform child = bannerListContent.GetChild(i);
                if (child == null) continue;

                if (bannerTabTemplate == null) bannerTabTemplate = child.gameObject;

                var tabView = child.GetComponent<GachaBannerTabView>() ?? child.gameObject.AddComponent<GachaBannerTabView>();
                tabView.AutoFindReferences();
                bannerTabPool.Add(tabView);
            }
        }
        else if (bannerTabTemplate == null && bannerTabPool.Count > 0 && bannerTabPool[0] != null)
        {
            bannerTabTemplate = bannerTabPool[0].gameObject;
        }
    }

    private void FindSpotlightReferences()
    {
        Transform searchScope = leftPanelRoot != null ? leftPanelRoot : transform;

        if (ownedHeroRoot == null)
        {
            Transform found = FindDeepChild(searchScope, "OwnedHero");
            if (found != null) ownedHeroRoot = found as RectTransform;
        }

        if (ownedHeroRoot == null) return;

        if (spotlightAvatarImage == null)
        {
            Transform avatarTr = ownedHeroRoot.Find("Mask/Avatar") ?? FindDeepChild(ownedHeroRoot, "Avatar");
            if (avatarTr != null) spotlightAvatarImage = avatarTr.GetComponent<Image>();
        }

        Transform borderTr = ownedHeroRoot.Find("Border");
        if (borderTr != null)
        {
            if (spotlightNameText == null)
            {
                Transform nameTr = borderTr.Find("Text (TMP)");
                if (nameTr != null) spotlightNameText = nameTr.GetComponent<TextMeshProUGUI>();
            }

            Transform roleTr = borderTr.Find("Image");
            if (roleTr != null)
            {
                if (spotlightRoleIconImage == null) spotlightRoleIconImage = roleTr.GetComponent<Image>();
                if (spotlightRoleText == null) spotlightRoleText = roleTr.GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }
    }

    private void FindObtainableHeroesReferences()
    {
        Transform searchScope = leftPanelRoot != null ? leftPanelRoot : transform;

        if (obtainableHeroesContainer == null)
        {
            Transform found = FindDeepChild(searchScope, "ObtainableHeroes");
            if (found != null) obtainableHeroesContainer = found as RectTransform;
        }

        if (obtainableHeroesContainer == null) return;

        // Giữ nguyên các slot Hero có sẵn trực tiếp dưới ObtainableHeroes (không tự tạo PoolContent hay ScrollRect)
        if (heroCardPool.Count == 0)
        {
            for (int i = 0; i < obtainableHeroesContainer.childCount; i++)
            {
                Transform child = obtainableHeroesContainer.GetChild(i);
                if (child == null) continue;

                var cardView = child.GetComponent<GachaObtainableHeroCardView>()
                            ?? child.gameObject.AddComponent<GachaObtainableHeroCardView>();
                cardView.AutoFindReferences();
                heroCardPool.Add(cardView);
            }
        }
    }

    private void FindTopCurrencyBarReferences()
    {
        if (rightPanelFrame == null) return;

        Transform topBar = topBarTransform;
        if (topBar == null)
        {
            for (int i = 0; i < rightPanelFrame.childCount; i++)
            {
                Transform child = rightPanelFrame.GetChild(i);
                if (child == null) continue;

                if (child.GetComponentInChildren<Button>(true) != null && child.GetComponentsInChildren<TextMeshProUGUI>(true).Length >= 2)
                {
                    topBar = child;
                    break;
                }
            }
        }

        if (topBar == null) return;
        topBarTransform = topBar;

        if (closeButton == null)
        {
            closeButton = topBar.GetComponentInChildren<Button>(true);
        }

        var pills = new List<(float posX, string spriteName, Sprite iconSprite, TextMeshProUGUI tmp)>();
        for (int i = 0; i < topBar.childCount; i++)
        {
            Transform child = topBar.GetChild(i);
            if (child == null) continue;
            if (closeButton != null && child == closeButton.transform) continue;

            TextMeshProUGUI tmp = child.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp == null) continue;

            string iconName = "";
            Sprite iconSprite = null;
            var images = child.GetComponentsInChildren<Image>(true);
            for (int j = 0; j < images.Length; j++)
            {
                if (images[j] != null && images[j].transform != child && images[j].sprite != null)
                {
                    iconSprite = images[j].sprite;
                    iconName = iconSprite.name ?? "";
                    break;
                }
            }

            float xPos = child is RectTransform rt ? rt.anchoredPosition.x : i;
            pills.Add((xPos, iconName, iconSprite, tmp));
        }

        pills.Sort((a, b) => a.posX.CompareTo(b.posX));

        bool hasPremiumSlot = false;
        bool hasStandardSlot = false;
        var remaining = new List<(Sprite iconSprite, TextMeshProUGUI tmp)>();

        // 1. Nhận diện theo tham chiếu đã gán sẵn hoặc theo tên Sprite Icon (item_05 / item_04)
        for (int i = 0; i < pills.Count; i++)
        {
            var pill = pills[i];
            string sName = pill.spriteName;

            if (pill.tmp == premiumTicketText ||
                (!hasPremiumSlot && (sName.IndexOf("cao", StringComparison.OrdinalIgnoreCase) >= 0 || sName.IndexOf("item_05", StringComparison.OrdinalIgnoreCase) >= 0)))
            {
                if (premiumTicketText == null) premiumTicketText = pill.tmp;
                if (topBarPremiumTicketIcon == null && pill.iconSprite != null) topBarPremiumTicketIcon = pill.iconSprite;
                hasPremiumSlot = true;
            }
            else if (pill.tmp == standardTicketText ||
                (!hasStandardSlot && (sName.IndexOf("sơ", StringComparison.OrdinalIgnoreCase) >= 0 || sName.IndexOf("so", StringComparison.OrdinalIgnoreCase) >= 0 || sName.IndexOf("item_04", StringComparison.OrdinalIgnoreCase) >= 0)))
            {
                if (standardTicketText == null) standardTicketText = pill.tmp;
                if (topBarStandardTicketIcon == null && pill.iconSprite != null) topBarStandardTicketIcon = pill.iconSprite;
                hasStandardSlot = true;
            }
            else if (pill.tmp == gemsText)
            {
                if (topBarGemIcon == null && pill.iconSprite != null) topBarGemIcon = pill.iconSprite;
            }
            else
            {
                remaining.Add((pill.iconSprite, pill.tmp));
            }
        }

        // 2. Fallback theo thứ tự trái -> phải: [item_05 | item_04 | Gems]
        for (int i = 0; i < remaining.Count; i++)
        {
            var item = remaining[i];
            if (!hasPremiumSlot)
            {
                if (premiumTicketText == null) premiumTicketText = item.tmp;
                if (topBarPremiumTicketIcon == null && item.iconSprite != null) topBarPremiumTicketIcon = item.iconSprite;
                hasPremiumSlot = true;
            }
            else if (!hasStandardSlot)
            {
                if (standardTicketText == null) standardTicketText = item.tmp;
                if (topBarStandardTicketIcon == null && item.iconSprite != null) topBarStandardTicketIcon = item.iconSprite;
                hasStandardSlot = true;
            }
            else
            {
                if (gemsText == null) gemsText = item.tmp;
                if (topBarGemIcon == null && item.iconSprite != null) topBarGemIcon = item.iconSprite;
            }
        }
    }

    private struct RollButtonCandidate
    {
        public Button Button;
        public bool HasSummonKeyword;
        public bool IsMulti;
        public bool IsSingle;
        public int TextCount;
        public float WorldX;
    }

    private void FindRollButtonReferences()
    {
        if (singleRollButton == null || multiRollButton == null)
        {
            var candidates = CollectRollButtonCandidates();

            if (multiRollButton == null)
            {
                multiRollButton = PickRollButtonCandidate(candidates, excludeButton: singleRollButton, matchMulti: true);
            }

            if (singleRollButton == null)
            {
                singleRollButton = PickRollButtonCandidate(candidates, excludeButton: multiRollButton, matchMulti: false);
            }

            // Fallback theo vị trí trái -> phải nếu người dùng đặt tên tùy chỉnh
            if (singleRollButton == null || multiRollButton == null)
            {
                var remaining = new List<RollButtonCandidate>();
                for (int i = 0; i < candidates.Count; i++)
                {
                    Button btn = candidates[i].Button;
                    if (btn == singleRollButton || btn == multiRollButton) continue;
                    if (candidates[i].HasSummonKeyword || candidates[i].TextCount >= 2)
                    {
                        remaining.Add(candidates[i]);
                    }
                }

                if (remaining.Count == 0)
                {
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        Button btn = candidates[i].Button;
                        if (btn != singleRollButton && btn != multiRollButton)
                        {
                            remaining.Add(candidates[i]);
                        }
                    }
                }

                remaining.Sort((a, b) => a.WorldX.CompareTo(b.WorldX));
                int idx = 0;
                if (singleRollButton == null && idx < remaining.Count) singleRollButton = remaining[idx++].Button;
                if (multiRollButton == null && idx < remaining.Count) multiRollButton = remaining[idx].Button;
            }
        }

        ResolveRollButtonChildren(singleRollButton, ref singleRollCostIcon, ref singleRollCostText, ref singleRollLabelText);
        ResolveRollButtonChildren(multiRollButton, ref multiRollCostIcon, ref multiRollCostText, ref multiRollLabelText);
    }

    private List<RollButtonCandidate> CollectRollButtonCandidates()
    {
        var results = new List<RollButtonCandidate>();
        var seen = new HashSet<Button>();

        Transform primaryRoot = panelRoot != null ? panelRoot : transform;
        AppendRollButtonCandidates(primaryRoot, seen, results);

        if (results.Count < 2 && transform.root != null && transform.root != primaryRoot)
        {
            AppendRollButtonCandidates(transform.root, seen, results);
        }

        if (results.Count < 2 && gameObject.scene.IsValid())
        {
            GameObject[] roots = gameObject.scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null)
                {
                    AppendRollButtonCandidates(roots[i].transform, seen, results);
                }
            }
        }

        return results;
    }

    private void AppendRollButtonCandidates(Transform root, HashSet<Button> seen, List<RollButtonCandidate> results)
    {
        if (root == null) return;

        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (!seen.Add(btn) || IsExcludedFromRollButtons(btn)) continue;

            results.Add(InspectRollButtonCandidate(btn));
        }
    }

    private bool IsExcludedFromRollButtons(Button btn)
    {
        if (btn == null || btn == closeButton) return true;
        if (btn.GetComponent<GachaBannerTabView>() != null) return true;

        Transform t = btn.transform;
        if (topBarTransform != null && t.IsChildOf(topBarTransform)) return true;
        if (leftPanelRoot != null && t.IsChildOf(leftPanelRoot)) return true;
        if (rewardPanelView != null && t.IsChildOf(rewardPanelView.transform)) return true;
        if (btn.name.Equals("Confirm", StringComparison.OrdinalIgnoreCase)) return true;
        if (bannerListContent != null && t.IsChildOf(bannerListContent)) return true;
        if (ownedHeroRoot != null && t.IsChildOf(ownedHeroRoot)) return true;
        if (obtainableHeroesContainer != null && t.IsChildOf(obtainableHeroesContainer)) return true;
        return false;
    }

    private static RollButtonCandidate InspectRollButtonCandidate(Button btn)
    {
        string btnName = (btn.name ?? "").ToLowerInvariant();
        bool hasKeyword = ContainsAny(btnName, "quay", "roll", "summon");
        bool has10 = ContainsAny(btnName, "multi", "x10", "ten", "10");
        bool has1 = !has10 && ContainsAny(btnName, "single", "x1", "one");

        TextMeshProUGUI[] tmps = btn.GetComponentsInChildren<TextMeshProUGUI>(true);
        for (int i = 0; i < tmps.Length; i++)
        {
            if (tmps[i] == null) continue;
            string txt = (tmps[i].text ?? "").ToLowerInvariant();
            if (ContainsAny(txt, "quay", "roll", "summon")) hasKeyword = true;
            if (txt.Contains("10")) has10 = true;
            else if (txt.Contains("x1") || txt.Trim() == "1") has1 = true;
        }

        if (has10) has1 = false;

        return new RollButtonCandidate
        {
            Button = btn,
            HasSummonKeyword = hasKeyword,
            IsMulti = has10,
            IsSingle = has1,
            TextCount = tmps.Length,
            WorldX = btn.transform.position.x
        };
    }

    private static Button PickRollButtonCandidate(List<RollButtonCandidate> candidates, Button excludeButton, bool matchMulti)
    {
        Button best = null;
        int bestScore = int.MinValue;

        for (int i = 0; i < candidates.Count; i++)
        {
            RollButtonCandidate c = candidates[i];
            if (c.Button == excludeButton) continue;
            bool kindMatch = matchMulti ? c.IsMulti : c.IsSingle;
            if (!kindMatch) continue;

            int score = (c.HasSummonKeyword ? 20 : 0) + (c.TextCount >= 2 ? 10 : 0);
            if (score > bestScore)
            {
                bestScore = score;
                best = c.Button;
            }
        }

        return best;
    }

    private static void ResolveRollButtonChildren(
        Button btn,
        ref Image costIcon,
        ref TextMeshProUGUI costText,
        ref TextMeshProUGUI labelText)
    {
        if (btn == null) return;

        if (costIcon == null)
        {
            Image[] images = btn.GetComponentsInChildren<Image>(true);
            Image bestIcon = null;
            int bestScore = int.MinValue;
            float bestWorldX = float.MaxValue;
            Image rootTarget = btn.targetGraphic as Image;

            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null || img.transform == btn.transform || img == rootTarget) continue;

                int score = ScoreRollCostIconCandidate(img);
                float worldX = img.transform.position.x;
                if (score > bestScore || (score == bestScore && worldX < bestWorldX))
                {
                    bestScore = score;
                    bestIcon = img;
                    bestWorldX = worldX;
                }
            }

            costIcon = bestIcon;
        }

        if (costText == null || labelText == null)
        {
            TextMeshProUGUI[] tmps = btn.GetComponentsInChildren<TextMeshProUGUI>(true);
            var remaining = new List<TextMeshProUGUI>();

            for (int i = 0; i < tmps.Length; i++)
            {
                TextMeshProUGUI tmp = tmps[i];
                if (tmp == null) continue;

                string lowerName = (tmp.name ?? "").ToLowerInvariant();
                string lowerTxt = (tmp.text ?? "").ToLowerInvariant();

                if (labelText == null && tmp != costText &&
                    (ContainsAny(lowerTxt, "quay", "roll", "summon") || ContainsAny(lowerName, "label", "title", "action", "quay", "roll")))
                {
                    labelText = tmp;
                }
                else if (costText == null && tmp != labelText &&
                    (ContainsAny(lowerName, "cost", "price", "qty", "amount", "count", "item", "ticket") ||
                     (!ContainsAny(lowerTxt, "quay", "roll", "summon") && lowerTxt.Contains("x"))))
                {
                    costText = tmp;
                }
                else if (tmp != labelText && tmp != costText)
                {
                    remaining.Add(tmp);
                }
            }

            if (remaining.Count > 0)
            {
                remaining.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
                for (int i = 0; i < remaining.Count; i++)
                {
                    if (costText == null) costText = remaining[i];
                    else if (labelText == null) labelText = remaining[i];
                }
            }
        }
    }

    private static int ScoreRollCostIconCandidate(Image img)
    {
        int score = 0;
        string lowerName = (img.name ?? "").ToLowerInvariant();
        string spriteName = img.sprite != null ? (img.sprite.name ?? "").ToLowerInvariant() : "";

        if (ContainsAny(lowerName, "icon", "item", "ticket", "cost", "currency", "gem", "orb", "vatpham"))
        {
            score += 100;
        }

        if (ContainsAny(lowerName, "bg", "back", "frame", "border", "line", "divider", "sep", "glow", "mask", "panel"))
        {
            score -= 100;
        }

        if (ContainsAny(spriteName, "tinh", "lõi", "loi", "biểu", "bieu", "item", "gem", "diamond", "ticket", "core", "icon"))
        {
            score += 80;
        }

        if (img.transform.childCount == 0)
        {
            score += 30;
        }
        else if (img.GetComponentsInChildren<TextMeshProUGUI>(true).Length > 0)
        {
            score -= 60;
        }

        Rect rect = img.rectTransform != null ? img.rectTransform.rect : default;
        if (rect.width > 0f && rect.height > 0f)
        {
            float maxDim = Mathf.Max(rect.width, rect.height);
            float minDim = Mathf.Min(rect.width, rect.height);
            float aspect = minDim > 0.01f ? maxDim / minDim : 99f;

            if (minDim < 10f || aspect > 3f) score -= 80;
            else if (aspect <= 1.8f && maxDim <= 160f) score += 40;
        }

        if (img.sprite == null) score -= 20;
        return score;
    }

    private static bool ContainsAny(string text, params string[] tokens)
    {
        if (string.IsNullOrEmpty(text) || tokens == null) return false;
        for (int i = 0; i < tokens.Length; i++)
        {
            if (text.Contains(tokens[i])) return true;
        }
        return false;
    }

    private void FindBannerPlaneRenderer()
    {
        if (bannerPlaneRenderer == null && gameObject.scene.IsValid())
        {
            GameObject[] roots = gameObject.scene.GetRootGameObjects();

            // Ưu tiên tìm Plane con bên trong model Gashapon
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null) continue;
                Transform gashaponTr = roots[i].name.Equals("Gashapon", StringComparison.OrdinalIgnoreCase)
                    ? roots[i].transform
                    : FindDeepChild(roots[i].transform, "Gashapon");

                if (gashaponTr == null) continue;

                Transform planeTr = FindDeepChild(gashaponTr, "Plane");
                if (planeTr != null && planeTr.TryGetComponent(out Renderer found))
                {
                    bannerPlaneRenderer = found;
                    break;
                }
            }

            // Fallback nếu model Gashapon bị đổi tên
            if (bannerPlaneRenderer == null)
            {
                for (int i = 0; i < roots.Length; i++)
                {
                    if (roots[i] == null) continue;
                    Transform planeTr = FindDeepChild(roots[i].transform, "Plane");
                    if (planeTr != null && planeTr.TryGetComponent(out Renderer found))
                    {
                        bannerPlaneRenderer = found;
                        break;
                    }
                }
            }
        }

        CaptureDefaultPlaneMaterialIfNeeded();
    }

    private void CaptureDefaultPlaneMaterialIfNeeded()
    {
        if (defaultPlaneMaterialCaptured || bannerPlaneRenderer == null) return;

        Material sourceMat = bannerPlaneRenderer.sharedMaterial;
        if (sourceMat == null) return;

        if (sourceMat.HasProperty(BaseMapPropertyId))
        {
            defaultBaseTexture = sourceMat.GetTexture(BaseMapPropertyId);
            defaultBaseScale = sourceMat.GetTextureScale(BaseMapPropertyId);
            defaultBaseOffset = sourceMat.GetTextureOffset(BaseMapPropertyId);
        }

        if (sourceMat.HasProperty(MainTexPropertyId))
        {
            defaultMainTexture = sourceMat.GetTexture(MainTexPropertyId);
            defaultMainScale = sourceMat.GetTextureScale(MainTexPropertyId);
            defaultMainOffset = sourceMat.GetTextureOffset(MainTexPropertyId);
        }

        defaultPlaneMaterialCaptured = true;
    }

    private void BindStaticButtons()
    {
        RebindButton(closeButton, HandleCloseClicked, true);
        RebindButton(singleRollButton, HandleSingleRollClicked, true);
        RebindButton(multiRollButton, HandleMultiRollClicked, true);
    }

    private void InitializeRewardPanel()
    {
        if (!IsValidRewardPanel(rewardPanelView)) return;

        rewardPanelView.OnConfirmClicked -= HandleRewardPanelConfirmed;
        rewardPanelView.OnConfirmClicked += HandleRewardPanelConfirmed;

        if (heroRewardPrefab != null)
        {
            rewardPanelView.SetHeroRewardPrefab(heroRewardPrefab);
        }

        rewardPanelView.InitializeHidden();
    }

    private static void RebindButton(Button button, UnityEngine.Events.UnityAction action, bool subscribe)
    {
        if (button == null || action == null) return;
        button.onClick.RemoveListener(action);
        if (subscribe) button.onClick.AddListener(action);
    }

    public void BindBannerTabs(IReadOnlyList<GachaBannerConfig> banners, GachaBannerConfig selectedBanner)
    {
        if (!referencesInitialized) AutoFindReferences();
        if (bannerListContent == null) return;

        int count = banners != null ? banners.Count : 0;

        for (int i = 0; i < count; i++)
        {
            GachaBannerConfig banner = banners[i];
            if (banner == null) continue;

            GachaBannerTabView tabView;
            if (i < bannerTabPool.Count)
            {
                tabView = bannerTabPool[i];
            }
            else if (bannerTabTemplate != null)
            {
                GameObject cloned = Instantiate(bannerTabTemplate, bannerListContent);
                cloned.transform.localScale = Vector3.one;
                tabView = cloned.GetComponent<GachaBannerTabView>() ?? cloned.AddComponent<GachaBannerTabView>();
                bannerTabPool.Add(tabView);
            }
            else
            {
                break;
            }

            if (tabView != null)
            {
                tabView.gameObject.SetActive(true);
                tabView.name = $"BannerTab_{banner.BannerId}";
                tabView.Bind(banner, spriteConfig, HandleBannerTabClicked);

                bool isSelected = selectedBanner != null &&
                                  string.Equals(selectedBanner.BannerId, banner.BannerId, StringComparison.OrdinalIgnoreCase);
                tabView.SetSelected(isSelected);
            }
        }

        for (int i = count; i < bannerTabPool.Count; i++)
        {
            if (bannerTabPool[i] != null) bannerTabPool[i].gameObject.SetActive(false);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(bannerListContent);
    }

    public void DisplayMainBanner(GachaBannerConfig banner)
    {
        if (!referencesInitialized) AutoFindReferences();

        Sprite showcase = banner != null ? banner.BannerSprite : null;
        ApplyBannerToPlaneRenderer(showcase);

        if (rightBannerArtworkImage != null)
        {
            if (showcase != null)
            {
                rightBannerArtworkImage.sprite = showcase;
                rightBannerArtworkImage.color = Color.white;
                rightBannerArtworkImage.gameObject.SetActive(true);
            }
            else
            {
                rightBannerArtworkImage.gameObject.SetActive(false);
            }
        }
    }

    private void ApplyBannerToPlaneRenderer(Sprite showcase)
    {
        if (!Application.isPlaying || bannerPlaneRenderer == null) return;

        CaptureDefaultPlaneMaterialIfNeeded();
        if (runtimeBannerMaterial == null)
        {
            runtimeBannerMaterial = bannerPlaneRenderer.material;
        }

        if (runtimeBannerMaterial == null) return;

        if (showcase != null && showcase.texture != null)
        {
            Texture2D tex = showcase.texture;
            ResolveSpriteUvTransform(showcase, tex, defaultBaseScale, defaultBaseOffset, out Vector2 baseScale, out Vector2 baseOffset);
            ResolveSpriteUvTransform(showcase, tex, defaultMainScale, defaultMainOffset, out Vector2 mainScale, out Vector2 mainOffset);

            ApplyTextureProperty(runtimeBannerMaterial, BaseMapPropertyId, tex, baseScale, baseOffset);
            ApplyTextureProperty(runtimeBannerMaterial, MainTexPropertyId, tex, mainScale, mainOffset);
        }
        else
        {
            ApplyTextureProperty(runtimeBannerMaterial, BaseMapPropertyId, defaultBaseTexture, defaultBaseScale, defaultBaseOffset);
            ApplyTextureProperty(runtimeBannerMaterial, MainTexPropertyId, defaultMainTexture, defaultMainScale, defaultMainOffset);
        }
    }

    private static void ApplyTextureProperty(Material mat, int propertyId, Texture tex, Vector2 scale, Vector2 offset)
    {
        if (mat == null || !mat.HasProperty(propertyId)) return;

        mat.SetTexture(propertyId, tex);
        mat.SetTextureScale(propertyId, scale);
        mat.SetTextureOffset(propertyId, offset);
    }

    private static void ResolveSpriteUvTransform(
        Sprite sprite,
        Texture tex,
        Vector2 fallbackScale,
        Vector2 fallbackOffset,
        out Vector2 scale,
        out Vector2 offset)
    {
        if (sprite != null && tex != null && tex.width > 0 && tex.height > 0)
        {
            Rect rect = sprite.textureRect;
            if (rect.width > 0f && rect.height > 0f &&
                (Mathf.Abs(rect.width - tex.width) > 0.5f || Mathf.Abs(rect.height - tex.height) > 0.5f))
            {
                scale = new Vector2(rect.width / tex.width, rect.height / tex.height);
                offset = new Vector2(rect.x / tex.width, rect.y / tex.height);
                return;
            }
        }

        scale = fallbackScale;
        offset = fallbackOffset;
    }

    public void DisplaySpotlightHero(HeroDisplayData hero)
    {
        if (!referencesInitialized) AutoFindReferences();
        if (ownedHeroRoot == null) return;

        if (hero == null)
        {
            ownedHeroRoot.gameObject.SetActive(false);
            return;
        }

        ownedHeroRoot.gameObject.SetActive(true);

        if (spotlightAvatarImage != null)
        {
            Sprite avatar = hero.Avatar != null ? hero.Avatar : hero.FullBodyImage;
            spotlightAvatarImage.sprite = avatar;
            spotlightAvatarImage.enabled = avatar != null;
            spotlightAvatarImage.color = Color.white;
        }

        if (spotlightNameText != null)
        {
            spriteConfig?.EnsureFontSupportsText(spotlightNameText, hero.HeroName);
            spotlightNameText.text = hero.HeroName;
            spotlightNameText.overflowMode = TextOverflowModes.Ellipsis;
        }

        if (spotlightRoleIconImage != null && spriteConfig != null)
        {
            Sprite roleSp = spriteConfig.GetRoleSprite(hero.RoleType);
            if (roleSp != null)
            {
                spotlightRoleIconImage.sprite = roleSp;
                spotlightRoleIconImage.enabled = true;
            }
        }

        if (spotlightRoleText != null)
        {
            spriteConfig?.EnsureFontSupportsText(spotlightRoleText, hero.Role);
            spotlightRoleText.text = hero.Role;
            spotlightRoleText.overflowMode = TextOverflowModes.Ellipsis;
        }
    }

    public void UpdateBannerTabSelection(GachaBannerConfig selectedBanner)
    {
        for (int i = 0; i < bannerTabPool.Count; i++)
        {
            GachaBannerTabView tabView = bannerTabPool[i];
            if (tabView == null || !tabView.gameObject.activeSelf || tabView.Data == null) continue;

            bool isSelected = selectedBanner != null &&
                              string.Equals(tabView.Data.BannerId, selectedBanner.BannerId, StringComparison.OrdinalIgnoreCase);
            tabView.SetSelected(isSelected);
        }
    }

    public void BindObtainableHeroes(IReadOnlyList<HeroDisplayData> heroes)
    {
        if (!referencesInitialized) AutoFindReferences();
        if (obtainableHeroesContainer == null) return;

        int slotIndex = 0;
        if (heroes != null)
        {
            for (int i = 0; i < heroes.Count && slotIndex < heroCardPool.Count; i++)
            {
                HeroDisplayData hero = heroes[i];
                if (hero == null) continue;

                GachaObtainableHeroCardView cardView = heroCardPool[slotIndex];
                if (cardView != null)
                {
                    cardView.gameObject.SetActive(true);
                    cardView.Bind(hero, spriteConfig);
                }

                slotIndex++;
            }
        }

        for (int i = slotIndex; i < heroCardPool.Count; i++)
        {
            if (heroCardPool[i] != null) heroCardPool[i].gameObject.SetActive(false);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(obtainableHeroesContainer);
    }

    public void UpdateCurrencies(int premiumTickets, int standardTickets, int gems)
    {
        if (!referencesInitialized) AutoFindReferences();

        if (premiumTicketText != null)
            premiumTicketText.text = PlayerWalletDocument.FormatCurrency(premiumTickets);
        if (standardTicketText != null)
            standardTicketText.text = PlayerWalletDocument.FormatCurrency(standardTickets);
        if (gemsText != null)
            gemsText.text = PlayerWalletDocument.FormatCurrency(gems);
    }

    public void UpdateRollButtons(GachaRollCostDisplay singleCost, GachaRollCostDisplay multiCost)
    {
        if (!referencesInitialized) AutoFindReferences();

        ApplyRollButton(singleRollButton, singleRollCostIcon, singleRollCostText, singleRollLabelText, singleCost);
        ApplyRollButton(multiRollButton, multiRollCostIcon, multiRollCostText, multiRollLabelText, multiCost);
    }

    public void ClearRollButtons()
    {
        if (!referencesInitialized) AutoFindReferences();

        ApplyRollButton(singleRollButton, singleRollCostIcon, singleRollCostText, singleRollLabelText, default);
        ApplyRollButton(multiRollButton, multiRollCostIcon, multiRollCostText, multiRollLabelText, default);
    }

    private void ApplyRollButton(
        Button button,
        Image costIcon,
        TextMeshProUGUI costText,
        TextMeshProUGUI labelText,
        GachaRollCostDisplay cost)
    {
        bool isValid = cost.IsValid;
        if (button != null)
        {
            button.interactable = isValid && !isRollingLocked;
        }

        if (!isValid)
        {
            if (costText != null) costText.text = "x0";
            return;
        }

        if (costText != null)
        {
            costText.text = $"x{PlayerWalletDocument.FormatCurrency(cost.CostAmount)}";
        }

        if (labelText != null)
        {
            labelText.text = $"Quay x{cost.RollCount}";
        }

        if (costIcon != null)
        {
            Sprite resolvedIcon = cost.CostIcon != null ? cost.CostIcon : ResolveFallbackCostSprite(cost);
            if (resolvedIcon != null)
            {
                costIcon.sprite = resolvedIcon;
            }
            costIcon.enabled = costIcon.sprite != null;
        }
    }

    private Sprite ResolveFallbackCostSprite(GachaRollCostDisplay cost)
    {
        if (cost.UseGems) return topBarGemIcon;

        if (string.Equals(cost.CostItemId, GachaBannerService.ITEM_ID_STANDARD_TICKET, StringComparison.OrdinalIgnoreCase))
        {
            return topBarStandardTicketIcon;
        }

        if (string.Equals(cost.CostItemId, GachaBannerService.ITEM_ID_PREMIUM_TICKET, StringComparison.OrdinalIgnoreCase))
        {
            return topBarPremiumTicketIcon;
        }

        return null;
    }

    private void HandleBannerTabClicked(GachaBannerConfig banner)
    {
        OnBannerSelected?.Invoke(banner);
    }

    private void HandleCloseClicked()
    {
        OnCloseClicked?.Invoke();
    }

    private void HandleSingleRollClicked()
    {
        OnSingleRollClicked?.Invoke();
    }

    private void HandleMultiRollClicked()
    {
        OnMultiRollClicked?.Invoke();
    }

    private void HandleRewardPanelConfirmed()
    {
        OnRewardPanelConfirmed?.Invoke();
    }

    public void ShowRollRewards(GachaRollOutcome outcome)
    {
        if (!referencesInitialized) AutoFindReferences();
        if (!IsValidRewardPanel(rewardPanelView) || outcome == null || outcome.Results == null || outcome.Results.Count == 0)
        {
            return;
        }

        if (heroRewardPrefab != null)
        {
            rewardPanelView.SetHeroRewardPrefab(heroRewardPrefab);
        }

        rewardPanelView.OnConfirmClicked -= HandleRewardPanelConfirmed;
        rewardPanelView.OnConfirmClicked += HandleRewardPanelConfirmed;
        rewardPanelView.Show(outcome.Results, spriteConfig);
        OnRewardPanelShown?.Invoke();
    }

    public void HideRollRewards()
    {
        if (IsValidRewardPanel(rewardPanelView))
        {
            rewardPanelView.Hide();
        }
    }

    public void SetRollingState(bool isRolling)
    {
        if (!referencesInitialized) AutoFindReferences();

        isRollingLocked = isRolling;

        if (isRolling)
        {
            if (singleRollButton != null) singleRollButton.interactable = false;
            if (multiRollButton != null) multiRollButton.interactable = false;
        }
    }

    private void OnDestroy()
    {
        RebindButton(closeButton, HandleCloseClicked, false);
        RebindButton(singleRollButton, HandleSingleRollClicked, false);
        RebindButton(multiRollButton, HandleMultiRollClicked, false);

        if (rewardPanelView != null)
        {
            rewardPanelView.OnConfirmClicked -= HandleRewardPanelConfirmed;
        }

        if (runtimeBannerMaterial != null)
        {
            Destroy(runtimeBannerMaterial);
            runtimeBannerMaterial = null;
        }
    }

#if UNITY_EDITOR
    private void Reset()
    {
        AutoFindReferences();
    }

    private void OnValidate()
    {
        if (!Application.isPlaying && heroRewardPrefab == null)
        {
            heroRewardPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/HeroReward.prefab");
        }
    }
#endif

    private static Transform FindDeepChild(Transform parent, string exactName)
    {
        if (parent == null || string.IsNullOrEmpty(exactName)) return null;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name.Equals(exactName, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }

            Transform nested = FindDeepChild(child, exactName);
            if (nested != null) return nested;
        }
        return null;
    }
}
