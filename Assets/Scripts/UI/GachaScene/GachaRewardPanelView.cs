using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Quản lý bảng hiển thị kết quả vật phẩm / Tướng nhận được sau khi quay Gacha.
/// Thuần túy nhận danh sách <see cref="GachaPullResultItem"/> để sinh thẻ theo Prefab <c>HeroReward</c>,
/// căn chỉnh ScrollView và xử lý nút Xác nhận (Confirm).
/// </summary>
[DisallowMultipleComponent]
public class GachaRewardPanelView : MonoBehaviour
{
    private const string DEFAULT_HERO_REWARD_PREFAB_PATH = "Assets/Prefabs/UI/HeroReward.prefab";

    [Header("── Thành Phần UI Bảng Phần Thưởng ──────────────")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform viewportTransform;
    [SerializeField] private RectTransform contentContainer;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Image headerBannerImage;

    [Header("── Prefab Thẻ Phần Thưởng Tướng ────────────────")]
    [SerializeField] private GameObject heroRewardPrefab;

    public event Action OnConfirmClicked;

    private readonly List<GachaHeroRewardCardView> cardPool = new List<GachaHeroRewardCardView>();
    private GameObject fallbackTemplateInScene;
    private bool referencesInitialized;
    private bool designPlaceholdersCleared;
    private bool loggedInvalidRootError;

    private GameObject ResolvedPanelRoot => panelRoot != null ? panelRoot : gameObject;

    public GameObject TargetPanelRoot => ResolvedPanelRoot;
    public Button ConfirmButton => confirmButton;

    private void Awake()
    {
        AutoFindReferences();
        BindButtons();
    }

    public void InitializeHidden()
    {
        if (HasInvalidTargetRoot(true)) return;

        AutoFindReferences();
        BindButtons();
        ClearDesignPlaceholdersIfNeeded();
        Hide();
    }

    public void SetHeroRewardPrefab(GameObject prefab)
    {
        if (prefab != null)
        {
            heroRewardPrefab = prefab;
        }
    }

    public void AutoFindReferences()
    {
        if (IsMainGachaContainer(transform))
        {
            HasInvalidTargetRoot(Application.isPlaying);
            return;
        }

        if (panelRoot == null || IsMainGachaContainer(panelRoot.transform))
        {
            panelRoot = gameObject;
        }

        if (scrollRect != null && !scrollRect.transform.IsChildOf(transform))
        {
            scrollRect = null;
            viewportTransform = null;
            contentContainer = null;
        }

        if (confirmButton != null && !confirmButton.transform.IsChildOf(transform))
        {
            confirmButton = null;
        }

        if (scrollRect == null)
        {
            scrollRect = GetComponentInChildren<ScrollRect>(true);
        }

        if (scrollRect != null)
        {
            if (viewportTransform == null)
            {
                viewportTransform = scrollRect.viewport != null
                    ? scrollRect.viewport
                    : (scrollRect.transform.Find("Viewport") as RectTransform);
            }

            if (contentContainer == null)
            {
                contentContainer = scrollRect.content != null
                    ? scrollRect.content
                    : (FindDeepChild(scrollRect.transform, "Content") as RectTransform);
            }
        }
        else if (contentContainer == null)
        {
            Transform contentTr = FindDeepChild(transform, "Content");
            if (contentTr != null) contentContainer = contentTr as RectTransform;
        }

        if (confirmButton == null)
        {
            Transform confirmTr = transform.Find("Confirm") ?? FindDeepChild(transform, "Confirm");
            confirmButton = confirmTr != null
                ? confirmTr.GetComponent<Button>()
                : GetComponentInChildren<Button>(true);
        }

        if (headerBannerImage == null)
        {
            Transform innerBackdrop = transform.Find("Image");
            if (innerBackdrop != null)
            {
                for (int i = 0; i < innerBackdrop.childCount; i++)
                {
                    Transform child = innerBackdrop.GetChild(i);
                    if (child == null) continue;
                    if (scrollRect != null && child == scrollRect.transform) continue;
                    if (child.TryGetComponent(out Image img) && img.sprite != null)
                    {
                        headerBannerImage = img;
                        break;
                    }
                }
            }
        }

        if (headerBannerImage != null)
        {
            headerBannerImage.raycastTarget = false;
        }

#if UNITY_EDITOR
        if (heroRewardPrefab == null)
        {
            heroRewardPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(DEFAULT_HERO_REWARD_PREFAB_PATH);
        }
#endif

        referencesInitialized = true;
    }

    public void Show(IReadOnlyList<GachaPullResultItem> results, GachaUiSpriteConfig spriteConfig)
    {
        if (HasInvalidTargetRoot(true)) return;

        if (results == null || results.Count == 0)
        {
            Hide();
            return;
        }

        if (!referencesInitialized) AutoFindReferences();
        BindButtons();
        ClearDesignPlaceholdersIfNeeded();

        if (contentContainer == null)
        {
            Debug.LogWarning("[GachaRewardPanelView] Không tìm thấy Content của Scroll View để hiển thị HeroReward.");
            return;
        }

        GameObject template = ResolveCardTemplate();
        if (template == null)
        {
            Debug.LogWarning("[GachaRewardPanelView] Chưa gán Prefab HeroReward để hiển thị Tướng nhận được.");
            return;
        }

        for (int i = 0; i < results.Count; i++)
        {
            GachaPullResultItem pullItem = results[i];
            GachaHeroRewardCardView cardView = GetOrCreateCard(i, template);
            if (cardView == null) continue;

            cardView.gameObject.SetActive(true);
            cardView.name = $"HeroReward_{i + 1}_{GetSafeCardSuffix(pullItem)}";
            cardView.Bind(pullItem, spriteConfig);
        }

        for (int i = results.Count; i < cardPool.Count; i++)
        {
            if (cardPool[i] != null)
            {
                cardPool[i].gameObject.SetActive(false);
            }
        }

        ResolvedPanelRoot.SetActive(true);
        UpdateScrollAndLayout();
    }

    public void Hide()
    {
        if (HasInvalidTargetRoot(false)) return;

        GameObject targetRoot = ResolvedPanelRoot;
        if (targetRoot == null || IsMainGachaContainer(targetRoot.transform)) return;

        if (targetRoot.activeSelf)
        {
            targetRoot.SetActive(false);
        }
    }

    private void ClearDesignPlaceholdersIfNeeded()
    {
        if (HasInvalidTargetRoot(false)) return;
        if (designPlaceholdersCleared || !Application.isPlaying || contentContainer == null)
        {
            return;
        }

        designPlaceholdersCleared = true;
        bool hasExternalPrefab = heroRewardPrefab != null && !heroRewardPrefab.scene.IsValid();

        for (int i = contentContainer.childCount - 1; i >= 0; i--)
        {
            Transform child = contentContainer.GetChild(i);
            if (child == null) continue;

            if (!hasExternalPrefab && fallbackTemplateInScene == null)
            {
                // Giữ lại duy nhất 1 mẫu dự phòng trong scene nếu Prefab gốc chưa được gán
                if (heroRewardPrefab != null && heroRewardPrefab.scene.IsValid())
                {
                    fallbackTemplateInScene = heroRewardPrefab;
                }
                else if (i == 0)
                {
                    fallbackTemplateInScene = child.gameObject;
                }
            }

            if (fallbackTemplateInScene != null && child.gameObject == fallbackTemplateInScene)
            {
                child.gameObject.SetActive(false);
                continue;
            }

            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        if (fallbackTemplateInScene != null)
        {
            fallbackTemplateInScene.SetActive(false);
        }
    }

    private GameObject ResolveCardTemplate()
    {
        if (heroRewardPrefab != null) return heroRewardPrefab;
        return fallbackTemplateInScene;
    }

    private GachaHeroRewardCardView GetOrCreateCard(int index, GameObject template)
    {
        if (index < cardPool.Count && cardPool[index] != null)
        {
            return cardPool[index];
        }

        GameObject spawned = Instantiate(template, contentContainer);
        spawned.transform.localScale = Vector3.one;
        spawned.transform.localRotation = Quaternion.identity;

        GachaHeroRewardCardView cardView = spawned.GetComponent<GachaHeroRewardCardView>()
                                        ?? spawned.AddComponent<GachaHeroRewardCardView>();
        cardView.AutoFindReferences();

        while (cardPool.Count <= index)
        {
            cardPool.Add(null);
        }
        cardPool[index] = cardView;
        return cardView;
    }

    private void UpdateScrollAndLayout()
    {
        Canvas.ForceUpdateCanvases();
        if (contentContainer != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentContainer);
        }

        if (scrollRect == null || contentContainer == null) return;

        scrollRect.StopMovement();
        scrollRect.horizontal = false;

        RectTransform viewport = viewportTransform != null ? viewportTransform : scrollRect.viewport;
        float viewportHeight = viewport != null ? viewport.rect.height : 0f;
        float contentHeight = contentContainer.rect.height;

        bool needsVerticalScroll = viewportHeight > 0f && contentHeight > viewportHeight + 1f;
        scrollRect.vertical = needsVerticalScroll;

        if (needsVerticalScroll)
        {
            contentContainer.anchoredPosition = Vector2.zero;
            scrollRect.verticalNormalizedPosition = 1f;
        }
        else if (viewportHeight > 0f && Mathf.Approximately(contentContainer.pivot.y, 1f))
        {
            float topOffset = Mathf.Max(0f, (viewportHeight - contentHeight) * 0.5f);
            contentContainer.anchoredPosition = new Vector2(0f, -topOffset);
        }
        else
        {
            contentContainer.anchoredPosition = Vector2.zero;
        }
    }

    private void BindButtons()
    {
        if (HasInvalidTargetRoot(false)) return;

        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(HandleConfirmButtonClicked);
            confirmButton.onClick.AddListener(HandleConfirmButtonClicked);
        }
    }

    private void HandleConfirmButtonClicked()
    {
        Hide();
        OnConfirmClicked?.Invoke();
    }

    private static string GetSafeCardSuffix(GachaPullResultItem pullItem)
    {
        if (pullItem == null) return "Hero";
        if (pullItem.HeroDisplay != null && !string.IsNullOrWhiteSpace(pullItem.HeroDisplay.HeroName))
        {
            return pullItem.HeroDisplay.HeroName.Trim();
        }
        return !string.IsNullOrWhiteSpace(pullItem.HeroId) ? pullItem.HeroId.Trim() : "Hero";
    }

    private void OnDestroy()
    {
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(HandleConfirmButtonClicked);
        }
    }

    private bool HasInvalidTargetRoot(bool logError)
    {
        bool invalidSelf = IsMainGachaContainer(transform);
        bool invalidPanelRoot = panelRoot != null && IsMainGachaContainer(panelRoot.transform);
        if (!invalidSelf && !invalidPanelRoot) return false;

        if (logError && !loggedInvalidRootError)
        {
            loggedInvalidRootError = true;
            Debug.LogError(
                $"[GachaRewardPanelView] Bỏ qua '{name}' vì đang trỏ vào container chính của GachaScene thay vì bảng phần thưởng.",
                this);
        }
        return true;
    }

    private static bool IsMainGachaContainer(Transform target)
    {
        if (target == null) return false;
        if (target.GetComponent<GachaSceneView>() != null) return true;
        if (FindDeepChild(target, "ObtainableHeroes") != null) return true;
        if (FindDeepChild(target, "OwnedHero") != null) return true;
        if (target.parent != null && target.parent.GetComponent<GachaSceneView>() != null && target.Find("Confirm") == null)
        {
            return true;
        }
        return false;
    }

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

#if UNITY_EDITOR
    private void Reset()
    {
        AutoFindReferences();
    }

    private void OnValidate()
    {
        AutoFindReferences();
    }
#endif
}
