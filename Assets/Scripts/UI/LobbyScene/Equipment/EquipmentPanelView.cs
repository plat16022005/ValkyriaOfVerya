using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Quản lý hiển thị thuần túy cho PanelEquipment trong LobbyScene:
/// - Danh sách chọn Tướng (trái)
/// - Ảnh Tướng + 6 ô trang bị xung quanh (giữa)
/// - Thanh 6 Tab lọc ô + Lưới kho trang bị (phải)
/// - Popup chi tiết / cường hóa / phân giải (trên nền)
/// - Nút Back đóng PanelEquipment
/// TUYỆT ĐỐI không gọi Service hay Firebase trực tiếp — chỉ nhận dữ liệu và phát Event lên Controller.
/// </summary>
public class EquipmentPanelView : MonoBehaviour
{
    [Serializable]
    public class HeroSlotUI
    {
        [Tooltip("Loại ô trang bị tương ứng trên người tướng (Weapon, Helmet, Armor, Boots, Accessory, Gloves).")]
        public EquipSlot Slot;
        [Tooltip("GameObject gốc của ô trang bị trên sân khấu giữa (vd: RawImage/Weapon).")]
        public GameObject Root;
        [Tooltip("Component Button để bấm vào ô trang bị đang mặc (vd: Weapon/Button).")]
        public Button Button;
        [Tooltip("Image hiển thị icon món trang bị đang mặc (vd: Weapon/Button).")]
        public Image IconImage;
        [Tooltip("Image khung viền đổi màu theo phẩm chất trang bị (vd: Weapon/Border).")]
        public Image BorderImage;
        [Tooltip("TextMeshProUGUI hiển thị cấp cường hóa +Level trên ô (vd: Weapon/Text (TMP)).")]
        public TextMeshProUGUI LevelText;
        [Tooltip("Sprite icon mờ mặc định khi ô chưa mặc trang bị (thường lấy từ icon của tab lọc tương ứng).")]
        public Sprite EmptyPlaceholderSprite;
    }

    [Serializable]
    public class FilterTabUI
    {
        [Tooltip("Loại ô cần lọc trong kho (None = tất cả, hoặc Weapon..Gloves).")]
        public EquipSlot Slot;
        [Tooltip("Component Button của tab lọc (vd: child Weapon, Armor... trong thanh lọc).")]
        public Button Button;
        [Tooltip("Image nền của tab lọc để đổi màu highlight khi đang chọn.")]
        public Image BackgroundImage;
        [Tooltip("Màu nền gốc của tab lọc khi chưa được chọn.")]
        public Color BaseColor = Color.white;
    }

    [Header("── Danh Sách Tướng (Trái) ────────────────────────")]
    [Tooltip("RectTransform Content chứa danh sách tướng bên trái (PanelEquipment/Image (1)/Scroll View/Viewport/Content có VerticalLayoutGroup). Để trống sẽ tự tìm theo ScrollView.")]
    [SerializeField] private RectTransform heroListContent;
    [Tooltip("Prefab nút chọn tướng CharacterSelect (Assets/Prefabs/UI/CharacterSelect.prefab). Để trống sẽ tự tải từ Resources/UI/CharacterSelect.")]
    [SerializeField] private GameObject characterSelectPrefab;

    [Header("── Nhân Vật & 6 Ô Trang Bị (Giữa) ────────────────")]
    [Tooltip("Transform vùng sân khấu giữa (PanelEquipment/RawImage), nơi chứa ảnh tướng và 6 ô trang bị. Để trống sẽ tự tìm RawImage.")]
    [SerializeField] private Transform centerStageRoot;
    [Tooltip("Image hiển thị ảnh toàn thân tướng đang chọn (RawImage/Hero). Để trống sẽ tự tìm child tên Hero.")]
    [SerializeField] private Image heroFullBodyImage;
    [Tooltip("Danh sách 6 ô trang bị trên người tướng (Weapon, Helmet, Armor, Boots, Accessory, Gloves). Có thể để trống để script tự dò theo tên child trong RawImage.")]
    [SerializeField] private List<HeroSlotUI> heroEquipSlots = new List<HeroSlotUI>();
    [Tooltip("Text hiển thị tên nhân vật đang chọn. Để trống sẽ tự tạo banner HeroSummaryBanner trên sân khấu giữa.")]
    [SerializeField] private TextMeshProUGUI heroSummaryText;
    [Tooltip("Nút bấm mở/đóng bảng chi tiết sức mạnh tướng (Detail trong RawImage). Để trống sẽ tự tìm child Detail.")]
    [SerializeField] private Button heroDetailToggleButton;
    [Tooltip("Icon mũi tên trên nút Detail (Detail/Image) để xoay 180 độ khi mở/đóng bảng chi tiết.")]
    [SerializeField] private RectTransform heroDetailArrowIcon;
    [Tooltip("GameObject bảng hiển thị chi tiết chỉ số sức mạnh tướng (RawImage/Image chứa Text (TMP)). Để trống sẽ tự tìm.")]
    [SerializeField] private GameObject heroStatsPanelRoot;
    [Tooltip("Text hiển thị chi tiết chỉ số sức mạnh tướng bên trong bảng chi tiết.")]
    [SerializeField] private TextMeshProUGUI heroStatsDetailText;
    [Tooltip("Nút Trang bị nhanh (Auto Equip). Để trống sẽ tự tạo thanh QuickActionsBar ở góc dưới sân khấu giữa.")]
    [SerializeField] private Button autoEquipButton;
    [Tooltip("Nút Tháo hết (Unequip All). Để trống sẽ tự tạo thanh QuickActionsBar ở góc dưới sân khấu giữa.")]
    [SerializeField] private Button unequipAllButton;

    [Header("── Kho Trang Bị & Bộ Lọc (Phải) ──────────────────")]
    [Tooltip("RectTransform Content có GridLayoutGroup chứa lưới trang bị bên phải (PanelEquipment/Image/Scroll View/Viewport/Content). Để trống sẽ tự tìm theo GridLayoutGroup.")]
    [SerializeField] private RectTransform equipmentGridContent;
    [Tooltip("Prefab ô trang bị trong kho (Assets/Prefabs/UI/ItemEquipment.prefab). Nên kéo trực tiếp Prefab vào đây để không phải tạo fallback bằng code.")]
    [SerializeField] private GameObject itemEquipmentPrefab;
    [Tooltip("Danh sách các tab nút lọc bên trên kho (Weapon, Armor, Helmet, Boots, Accessory, Gloves). Để trống sẽ tự tìm trong HorizontalLayoutGroup phía trên kho.")]
    [SerializeField] private List<FilterTabUI> filterTabs = new List<FilterTabUI>();

    [Header("── Popup Chi Tiết, Trang Cường Hóa & Đóng Panel ──")]
    [Tooltip("Component EquipmentDetailPopupView trên GameObject popup chi tiết (child Image chứa Mask và Button trong PanelEquipment). Để trống sẽ tự tìm và tự gắn component.")]
    [SerializeField] private EquipmentDetailPopupView detailPopup;
    [Tooltip("Component EquipmentEnhancePanelView trên sub-panel Trang Cường Hóa (vd: PanelEnhanceEquipment con của PanelEquipment). Để trống sẽ tự tìm hoặc tự tạo bản mặc định khi chạy.")]
    [SerializeField] private EquipmentEnhancePanelView enhancePanel;
    [Tooltip("GameObject chứa phần giao diện chính của PanelEquipment nếu bạn muốn ẩn đi khi mở Trang Cường Hóa (tùy chọn). Để trống thì Trang Cường Hóa sẽ mở phủ lên phía trên.")]
    [SerializeField] private GameObject mainContentRoot = null;
    [Tooltip("Nút đóng PanelEquipment (Button con trực tiếp của PanelEquipment). Để trống sẽ tự tìm Button con trực tiếp.")]
    [SerializeField] private Button closeButton;
    [Tooltip("Text hiển thị thông báo nổi tạm thời (cường hóa, mặc đồ, tách đồ...). Để trống sẽ tự tạo StatusToast ở phía trên.")]
    [SerializeField] private TextMeshProUGUI statusToastText;
    [Tooltip("Text hiển thị khi kho trang bị đang lọc bị trống. Để trống sẽ tự tạo EmptyEquipmentText giữa lưới kho.")]
    [SerializeField] private TextMeshProUGUI emptyInventoryText;

    private readonly List<CharacterSelectView> spawnedHeroes = new List<CharacterSelectView>();
    private readonly List<EquipmentSlotItemView> spawnedItems = new List<EquipmentSlotItemView>();
    private readonly Dictionary<EquipSlot, Sprite> slotPlaceholderSprites = new Dictionary<EquipSlot, Sprite>();
    private bool referencesReady;

    public EquipmentDetailPopupView DetailPopup => detailPopup;
    public EquipmentEnhancePanelView EnhancePanel => enhancePanel;
    public Button CloseButton => closeButton;
    public bool IsEnhancePanelOpen => enhancePanel != null && enhancePanel.IsVisible;
    public bool IsHeroStatsVisible => heroStatsPanelRoot != null && heroStatsPanelRoot.activeSelf;

    public event Action OnCloseClicked;
    public event Action<HeroDisplayData> OnHeroSelected;
    public event Action<EquipSlot> OnHeroSlotClicked;
    public event Action<EquipSlot> OnFilterTabClicked;
    public event Action<EquipmentDisplayData> OnInventoryItemClicked;
    public event Action OnAutoEquipClicked;
    public event Action OnUnequipAllClicked;
    public event Action OnHeroDetailClicked;
    public event Action OnHeroesPopulated;
    public event Action OnEquipmentsPopulated;

    public Button GetHeroButton(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return null;
        string clean = heroId.Trim();
        for (int i = 0; i < spawnedHeroes.Count; i++)
        {
            var h = spawnedHeroes[i];
            if (h != null &&
                h.gameObject.activeInHierarchy &&
                h.Data != null &&
                string.Equals(h.Data.HeroId, clean, StringComparison.OrdinalIgnoreCase))
            {
                return h.SelectButton != null ? h.SelectButton : h.GetComponentInChildren<Button>(true);
            }
        }
        return null;
    }

    public Button GetPreferredEquipmentButton(string preferredHeroId)
    {
        EquipmentSlotItemView equippedOnHero = null;
        EquipmentSlotItemView unequippedCommon = null;
        EquipmentSlotItemView firstUnequipped = null;
        EquipmentSlotItemView fallbackFirst = null;

        for (int i = 0; i < spawnedItems.Count; i++)
        {
            var slot = spawnedItems[i];
            if (slot == null || !slot.gameObject.activeInHierarchy || slot.Data == null) continue;
            if (fallbackFirst == null) fallbackFirst = slot;

            if (!string.IsNullOrWhiteSpace(preferredHeroId) &&
                slot.Data.IsEquipped &&
                string.Equals(slot.Data.EquippedHeroId, preferredHeroId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                if (equippedOnHero == null) equippedOnHero = slot;
            }
            else if (!slot.Data.IsEquipped)
            {
                if (firstUnequipped == null) firstUnequipped = slot;
                if (unequippedCommon == null && slot.Data.Rarity == 0)
                {
                    unequippedCommon = slot;
                }
            }
        }

        var chosen = equippedOnHero ?? unequippedCommon ?? firstUnequipped ?? fallbackFirst;
        return chosen != null
            ? (chosen.ClickButton != null ? chosen.ClickButton : chosen.GetComponentInChildren<Button>(true))
            : null;
    }

    private void Awake()
    {
        AutoFindReferences();
        BindButtons();
    }

    public void AutoFindReferences()
    {
        if (referencesReady && heroListContent != null && equipmentGridContent != null) return;

        // 1. Nút Back/Đóng PanelEquipment (child Button trực tiếp)
        if (closeButton == null)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                var btn = transform.GetChild(i).GetComponent<Button>();
                if (btn != null)
                {
                    closeButton = btn;
                    break;
                }
            }
        }

        // 2. Danh sách tướng (ScrollRect có VerticalLayoutGroup) & Lưới kho (GridLayoutGroup)
        var scrolls = GetComponentsInChildren<ScrollRect>(true);
        foreach (var sr in scrolls)
        {
            if (sr == null || sr.content == null) continue;
            if (IsInsideEnhancePanel(sr.transform)) continue;
            if (heroListContent == null && sr.content.GetComponent<VerticalLayoutGroup>() != null)
            {
                heroListContent = sr.content;
            }
            else if (equipmentGridContent == null && sr.content.GetComponent<GridLayoutGroup>() != null)
            {
                equipmentGridContent = sr.content;
            }
        }

        // 3. Prefab CharacterSelect & ItemEquipment
        if (characterSelectPrefab == null)
        {
            characterSelectPrefab = Resources.Load<GameObject>("UI/CharacterSelect");
#if UNITY_EDITOR
            if (characterSelectPrefab == null)
                characterSelectPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/CharacterSelect.prefab");
#endif
        }

        if (itemEquipmentPrefab == null)
        {
            itemEquipmentPrefab = EquipmentUiHelper.ResolveItemEquipmentPrefab(null);
        }

        // 4. Thanh 6 nút Tab lọc (HorizontalLayoutGroup có chứa Weapon/Armor/...)
        if (filterTabs.Count == 0)
        {
            var hlgs = GetComponentsInChildren<HorizontalLayoutGroup>(true);
            foreach (var hlg in hlgs)
            {
                if (hlg == null || hlg.transform.Find("Weapon") == null) continue;
                foreach (var slot in EquipSlotUtil.All)
                {
                    var t = hlg.transform.Find(slot.ToString());
                    if (t == null) continue;
                    var btn = t.GetComponent<Button>();
                    var bg = t.GetComponent<Image>();
                    var iconImg = t.Find("Image")?.GetComponent<Image>();
                    if (iconImg != null && iconImg.sprite != null)
                    {
                        slotPlaceholderSprites[slot] = iconImg.sprite;
                    }
                    filterTabs.Add(new FilterTabUI
                    {
                        Slot = slot,
                        Button = btn,
                        BackgroundImage = bg,
                        BaseColor = bg != null ? bg.color : Color.white
                    });
                }
                break;
            }
        }

        // 5. Khu vực giữa (RawImage chứa Hero + 6 ô trang bị)
        if (centerStageRoot == null)
        {
            var raws = GetComponentsInChildren<RawImage>(true);
            foreach (var r in raws)
            {
                if (r != null && r.transform.Find("Hero") != null)
                {
                    centerStageRoot = r.transform;
                    break;
                }
            }
        }

        if (centerStageRoot != null)
        {
            if (heroFullBodyImage == null)
            {
                heroFullBodyImage = centerStageRoot.Find("Hero")?.GetComponent<Image>();
            }
            if (heroFullBodyImage != null)
            {
                heroFullBodyImage.raycastTarget = false;
            }

            if (heroEquipSlots.Count == 0)
            {
                foreach (var slot in EquipSlotUtil.All)
                {
                    var slotRoot = centerStageRoot.Find(slot.ToString());
                    if (slotRoot == null) continue;

                    var btn = slotRoot.GetComponentInChildren<Button>(true);
                    var border = slotRoot.Find("Border")?.GetComponent<Image>();
                    var tmp = slotRoot.GetComponentInChildren<TextMeshProUGUI>(true);
                    var iconImg = btn != null ? btn.GetComponent<Image>() : null;

                    slotPlaceholderSprites.TryGetValue(slot, out var placeholder);
                    heroEquipSlots.Add(new HeroSlotUI
                    {
                        Slot = slot,
                        Root = slotRoot.gameObject,
                        Button = btn,
                        IconImage = iconImg,
                        BorderImage = border,
                        LevelText = tmp,
                        EmptyPlaceholderSprite = placeholder
                    });
                }
            }

            EnsureHeroDetailPanelReferences();
            EnsureCenterQuickControls();
        }

        // 6. Popup chi tiết (child chứa "Mask")
        if (detailPopup == null)
        {
            detailPopup = GetComponentInChildren<EquipmentDetailPopupView>(true);
            if (detailPopup == null)
            {
                for (int i = 0; i < transform.childCount; i++)
                {
                    var child = transform.GetChild(i);
                    if (IsInsideEnhancePanel(child)) continue;
                    if (child.Find("Mask") != null)
                    {
                        detailPopup = child.gameObject.AddComponent<EquipmentDetailPopupView>();
                        break;
                    }
                }
            }
        }

        var fallbackFont = EquipmentUiHelper.ResolveFallbackFont(transform);

        if (detailPopup != null)
        {
            detailPopup.Initialize(fallbackFont);
        }

        // 7. Trang Cường Hóa riêng (sub-panel trong PanelEquipment)
        if (enhancePanel == null)
        {
            enhancePanel = GetComponentInChildren<EquipmentEnhancePanelView>(true);
            if (enhancePanel == null)
            {
                var existingT = transform.Find("PanelEnhanceEquipment") ?? transform.Find("EnhancePanel");
                if (existingT != null)
                {
                    enhancePanel = existingT.GetComponent<EquipmentEnhancePanelView>()
                                ?? existingT.gameObject.AddComponent<EquipmentEnhancePanelView>();
                }
                else if (Application.isPlaying)
                {
                    var go = new GameObject("PanelEnhanceEquipment", typeof(RectTransform));
                    go.transform.SetParent(transform, false);
                    var rt = go.GetComponent<RectTransform>();
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    enhancePanel = go.AddComponent<EquipmentEnhancePanelView>();
                    go.SetActive(false);
                }
            }
        }

        if (enhancePanel != null)
        {
            enhancePanel.Initialize(itemEquipmentPrefab, fallbackFont);
        }

        referencesReady = true;
    }

    public void SetEnhancePanelVisible(bool visible)
    {
        AutoFindReferences();
        if (visible)
        {
            detailPopup?.Hide();
            SetHeroStatsPanelState(false);
        }
        if (enhancePanel != null)
        {
            if (visible) enhancePanel.transform.SetAsLastSibling();
            enhancePanel.SetPanelVisible(visible);
        }
        if (mainContentRoot != null)
        {
            mainContentRoot.SetActive(!visible);
        }
    }

    public void SetHeroStatsVisible(bool visible)
    {
        AutoFindReferences();
        SetHeroStatsPanelState(visible);
    }

    public void DisplayHeroStatsDetail(string detailText)
    {
        AutoFindReferences();
        if (heroStatsDetailText != null)
        {
            heroStatsDetailText.text = detailText ?? "";
        }
    }

    private void SetHeroStatsPanelState(bool visible)
    {
        if (heroStatsPanelRoot != null)
        {
            if (visible) heroStatsPanelRoot.transform.SetAsLastSibling();
            heroStatsPanelRoot.SetActive(visible);
        }
        if (heroDetailArrowIcon != null)
        {
            heroDetailArrowIcon.localRotation = visible
                ? Quaternion.Euler(0f, 0f, 180f)
                : Quaternion.identity;
        }
    }

    private void EnsureHeroDetailPanelReferences()
    {
        if (centerStageRoot == null) return;

        var detailT = centerStageRoot.Find("Detail");
        if (detailT != null)
        {
            if (heroDetailToggleButton == null)
            {
                heroDetailToggleButton = detailT.GetComponent<Button>();
            }
            if (heroDetailArrowIcon == null)
            {
                var arrowT = detailT.Find("Image");
                if (arrowT != null)
                {
                    heroDetailArrowIcon = arrowT.GetComponent<RectTransform>();
                }
            }
        }

        if (heroStatsPanelRoot == null)
        {
            Transform panelT = centerStageRoot.Find("HeroStatsPanel")
                            ?? centerStageRoot.Find("DetailPanel");
            if (panelT == null)
            {
                for (int i = 0; i < centerStageRoot.childCount; i++)
                {
                    var child = centerStageRoot.GetChild(i);
                    if (child.name == "Image" && child.GetComponentInChildren<TextMeshProUGUI>(true) != null)
                    {
                        panelT = child;
                        break;
                    }
                }
            }
            if (panelT != null)
            {
                heroStatsPanelRoot = panelT.gameObject;
            }
        }

        if (heroStatsPanelRoot != null)
        {
            if (heroStatsDetailText == null)
            {
                heroStatsDetailText = heroStatsPanelRoot.GetComponentInChildren<TextMeshProUGUI>(true);
            }
            if (heroStatsDetailText != null)
            {
                heroStatsDetailText.richText = true;
                heroStatsDetailText.raycastTarget = false;
            }
            if (!referencesReady && heroStatsPanelRoot.activeSelf)
            {
                SetHeroStatsPanelState(false);
            }
        }
    }

    private bool IsInsideEnhancePanel(Transform target)
    {
        if (target == null) return false;
        if (enhancePanel != null && target.IsChildOf(enhancePanel.transform)) return true;
        if (target.GetComponentInParent<EquipmentEnhancePanelView>(true) != null) return true;
        for (Transform t = target; t != null && t != transform; t = t.parent)
        {
            if (t.name.Equals("PanelEnhanceEquipment", StringComparison.OrdinalIgnoreCase) ||
                t.name.Equals("EnhancePanel", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private void BindButtons()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(() => OnCloseClicked?.Invoke());
        }

        if (heroDetailToggleButton != null)
        {
            heroDetailToggleButton.onClick.RemoveAllListeners();
            heroDetailToggleButton.onClick.AddListener(() => OnHeroDetailClicked?.Invoke());
        }

        foreach (var s in heroEquipSlots)
        {
            if (s?.Button == null) continue;
            EquipSlot captured = s.Slot;
            s.Button.onClick.RemoveAllListeners();
            s.Button.onClick.AddListener(() => OnHeroSlotClicked?.Invoke(captured));
        }

        foreach (var tab in filterTabs)
        {
            if (tab?.Button == null) continue;
            EquipSlot captured = tab.Slot;
            tab.Button.onClick.RemoveAllListeners();
            tab.Button.onClick.AddListener(() => OnFilterTabClicked?.Invoke(captured));
        }

        if (autoEquipButton != null)
        {
            autoEquipButton.onClick.RemoveAllListeners();
            autoEquipButton.onClick.AddListener(() => OnAutoEquipClicked?.Invoke());
        }

        if (unequipAllButton != null)
        {
            unequipAllButton.onClick.RemoveAllListeners();
            unequipAllButton.onClick.AddListener(() => OnUnequipAllClicked?.Invoke());
        }
    }

    public void PopulateHeroes(List<HeroDisplayData> heroes, string selectedHeroId)
    {
        AutoFindReferences();
        if (heroListContent == null || characterSelectPrefab == null) return;

        var existing = new List<CharacterSelectView>();
        for (int i = 0; i < heroListContent.childCount; i++)
        {
            var v = heroListContent.GetChild(i).GetComponent<CharacterSelectView>();
            if (v != null) existing.Add(v);
        }

        spawnedHeroes.Clear();
        int count = heroes != null ? heroes.Count : 0;
        for (int i = 0; i < count; i++)
        {
            var hero = heroes[i];
            if (hero == null) continue;

            CharacterSelectView view = i < existing.Count
                ? existing[i]
                : Instantiate(characterSelectPrefab, heroListContent).GetComponent<CharacterSelectView>();

            if (view == null) continue;
            view.gameObject.SetActive(true);
            view.transform.localScale = Vector3.one;
            view.name = $"CharacterSelect_{hero.HeroName}";
            view.Bind(hero, h => OnHeroSelected?.Invoke(h));
            view.SetSelected(string.Equals(hero.HeroId, selectedHeroId, StringComparison.OrdinalIgnoreCase));
            spawnedHeroes.Add(view);
        }

        for (int i = count; i < existing.Count; i++)
        {
            existing[i].gameObject.SetActive(false);
        }

        OnHeroesPopulated?.Invoke();
    }

    public void DisplaySelectedHero(
        HeroDisplayData hero,
        Dictionary<EquipSlot, EquipmentDisplayData> equippedSlots,
        EquipSlot activeFilter)
    {
        AutoFindReferences();

        foreach (var hv in spawnedHeroes)
        {
            if (hv?.Data != null)
            {
                hv.SetSelected(hero != null && string.Equals(hv.Data.HeroId, hero.HeroId, StringComparison.OrdinalIgnoreCase));
            }
        }

        if (heroFullBodyImage != null)
        {
            Sprite sp = hero != null ? (hero.FullBodyImage != null ? hero.FullBodyImage : hero.Avatar) : null;
            if (sp != null)
            {
                heroFullBodyImage.sprite = sp;
                heroFullBodyImage.preserveAspect = true;
                heroFullBodyImage.enabled = true;
            }
            else
            {
                heroFullBodyImage.enabled = false;
            }
        }

        if (heroSummaryText != null)
        {
            heroSummaryText.text = hero != null ? hero.HeroName : "";
        }

        foreach (var slotUi in heroEquipSlots)
        {
            if (slotUi == null) continue;
            EquipmentDisplayData eq = null;
            if (equippedSlots != null) equippedSlots.TryGetValue(slotUi.Slot, out eq);

            bool isHighlighted = activeFilter == slotUi.Slot;
            if (eq != null)
            {
                if (slotUi.IconImage != null)
                {
                    slotUi.IconImage.sprite = eq.Icon != null ? eq.Icon : slotUi.EmptyPlaceholderSprite;
                    slotUi.IconImage.preserveAspect = true;
                    slotUi.IconImage.color = eq.Icon != null ? Color.white : new Color(1f, 1f, 1f, 0.55f);
                    slotUi.IconImage.enabled = slotUi.IconImage.sprite != null;
                }
                if (slotUi.LevelText != null)
                {
                    slotUi.LevelText.text = eq.EnhanceLevel > 0 ? eq.FormattedLevel : "";
                    slotUi.LevelText.gameObject.SetActive(eq.EnhanceLevel > 0);
                }
                if (slotUi.BorderImage != null)
                {
                    slotUi.BorderImage.color = eq.RarityColor;
                }
            }
            else
            {
                if (slotUi.IconImage != null)
                {
                    slotUi.IconImage.sprite = slotUi.EmptyPlaceholderSprite;
                    slotUi.IconImage.preserveAspect = true;
                    slotUi.IconImage.color = new Color(1f, 1f, 1f, 0.28f);
                    slotUi.IconImage.enabled = slotUi.EmptyPlaceholderSprite != null;
                }
                if (slotUi.LevelText != null)
                {
                    slotUi.LevelText.text = "";
                    slotUi.LevelText.gameObject.SetActive(false);
                }
                if (slotUi.BorderImage != null)
                {
                    slotUi.BorderImage.color = isHighlighted
                        ? new Color(0.55f, 0.85f, 1f, 1f)
                        : new Color(0.55f, 0.58f, 0.68f, 0.7f);
                }
            }
        }
    }

    public void UpdateFilterTabs(EquipSlot activeFilter)
    {
        foreach (var tab in filterTabs)
        {
            if (tab?.BackgroundImage == null) continue;
            bool selected = activeFilter == tab.Slot;
            Color c = tab.BaseColor;
            if (activeFilter == EquipSlot.None)
            {
                tab.BackgroundImage.color = c;
                tab.Button.transform.localScale = Vector3.one;
            }
            else
            {
                tab.BackgroundImage.color = selected
                    ? c
                    : new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, c.a * 0.85f);
                tab.Button.transform.localScale = selected ? new Vector3(1.08f, 1.08f, 1f) : Vector3.one;
            }
        }
    }

    public void PopulateEquipments(List<EquipmentDisplayData> items, string selectedEquipUid)
    {
        AutoFindReferences();
        itemEquipmentPrefab = EquipmentUiHelper.ResolveItemEquipmentPrefab(itemEquipmentPrefab);
        int count = EquipmentUiHelper.PopulateEquipmentGrid(
            equipmentGridContent,
            itemEquipmentPrefab,
            items,
            selectedEquipUid,
            spawnedItems,
            d => OnInventoryItemClicked?.Invoke(d));

        EnsureEmptyInventoryText();
        if (emptyInventoryText != null)
        {
            emptyInventoryText.gameObject.SetActive(count == 0);
        }

        OnEquipmentsPopulated?.Invoke();
    }

    private void EnsureEmptyInventoryText()
    {
        if (emptyInventoryText != null || equipmentGridContent == null) return;
        var parent = equipmentGridContent.parent != null && equipmentGridContent.parent.parent != null
            ? equipmentGridContent.parent.parent
            : equipmentGridContent.parent;
        if (parent == null) return;

        var existing = parent.Find("EmptyEquipmentText");
        if (existing != null)
        {
            emptyInventoryText = existing.GetComponent<TextMeshProUGUI>();
            return;
        }

        var go = new GameObject("EmptyEquipmentText", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(24f, 24f);
        rt.offsetMax = new Vector2(-24f, -24f);

        var anyTmp = GetComponentInChildren<TextMeshProUGUI>(true);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (anyTmp != null && anyTmp.font != null) tmp.font = anyTmp.font;
        tmp.text = "Chưa có trang bị nào";
        tmp.fontSize = 32f;
        tmp.fontStyle = FontStyles.Italic;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.8f, 0.82f, 0.9f, 0.7f);
        tmp.raycastTarget = false;
        emptyInventoryText = tmp;
        go.SetActive(false);
    }

    public void ShowStatusToast(string msg, bool isError = false)
    {
        if (statusToastText == null) return;
        statusToastText.color = isError ? new Color(1f, 0.45f, 0.45f, 1f) : new Color(0.65f, 1f, 0.72f, 1f);
        statusToastText.text = msg ?? "";
        statusToastText.gameObject.SetActive(!string.IsNullOrEmpty(msg));
    }

    private void EnsureCenterQuickControls()
    {
        if (centerStageRoot == null) return;
        var anyTmp = GetComponentInChildren<TextMeshProUGUI>(true);
        var font = anyTmp != null ? anyTmp.font : null;

        if (heroSummaryText == null)
        {
            var sumGo = new GameObject("HeroSummaryBanner", typeof(RectTransform), typeof(Image));
            sumGo.transform.SetParent(centerStageRoot, false);
            var rt = sumGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -18f);
            rt.sizeDelta = new Vector2(420f, 60f);
            sumGo.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.16f, 0.72f);

            var txtGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(sumGo.transform, false);
            var trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(12f, 4f);
            trt.offsetMax = new Vector2(-12f, -4f);

            var tmp = txtGo.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = 32f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            heroSummaryText = tmp;
        }

        if (autoEquipButton == null || unequipAllButton == null)
        {
            var bar = new GameObject("QuickActionsBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            bar.transform.SetParent(centerStageRoot, false);
            var rt = bar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 24f);
            rt.sizeDelta = new Vector2(540f, 68f);

            var hlg = bar.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            if (autoEquipButton == null)
                autoEquipButton = CreateQuickButton(bar.transform, "AutoEquipBtn", "Mặc nhanh", new Color(0.24f, 0.58f, 0.92f, 0.95f), font);
            if (unequipAllButton == null)
                unequipAllButton = CreateQuickButton(bar.transform, "UnequipAllBtn", "Tháo tất cả", new Color(0.55f, 0.28f, 0.36f, 0.95f), font);
        }

        if (statusToastText == null)
        {
            var toastGo = new GameObject("StatusToast", typeof(RectTransform), typeof(TextMeshProUGUI));
            toastGo.transform.SetParent(centerStageRoot, false);
            var rt = toastGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 100f);
            rt.sizeDelta = new Vector2(720f, 44f);

            var tmp = toastGo.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = 24f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            statusToastText = tmp;
            toastGo.SetActive(false);
        }
    }

    private static Button CreateQuickButton(Transform parent, string name, string label, Color color, TMP_FontAsset font)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        var btn = go.GetComponent<Button>();

        var lblGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        lblGo.transform.SetParent(go.transform, false);
        var rt = lblGo.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var tmp = lblGo.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = label;
        tmp.fontSize = 26f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        return btn;
    }
}
