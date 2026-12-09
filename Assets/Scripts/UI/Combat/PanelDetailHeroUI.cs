using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [UI Controller] Quản lý Bảng Thông Tin Chi Tiết Tướng Trong Trận (PanelDetailHero).
/// <para>
/// - Hiển thị ảnh Full Body, Tên tướng, Thanh Máu (HP), Giáp Ảo (Shield), Thanh Nộ (Rage).
/// - Hiển thị chi tiết toàn bộ chỉ số chiến đấu hiện tại (HP, DEF, ATK, SPD, CRIT RATE, CRIT DMG).
/// - Liệt kê toàn bộ các hiệu ứng trạng thái đang có trên người (Buff / Debuff) sử dụng Prefab EffectDetail.
/// - Tự động cập nhật thời gian thực khi chỉ số hoặc hiệu ứng trên tướng biến động.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class PanelDetailHeroUI : MonoBehaviour
{
    public static PanelDetailHeroUI Instance { get; private set; }

    [Header("── Khung Giao Diện & Điều Khiển ────────────────────")]
    [Tooltip("Gốc hiển thị của Panel (Mặc định tự trỏ tới GameObject này)")]
    [SerializeField] private GameObject panelRoot;

    [Tooltip("Ảnh toàn thân nhân vật (FullBody)")]
    [SerializeField] private Image fullBodyImage;

    [Tooltip("Nút đóng bảng (Back)")]
    [SerializeField] private Button backButton;

    [Header("── Thông Tin Tướng & Thanh Trạng Thái ─────────────")]
    [Tooltip("Tên hiển thị của Tướng (Content/HeroName)")]
    [SerializeField] private TextMeshProUGUI heroNameText;

    [Tooltip("Fill thanh máu (Content/HpBar/ImageFill_Hp)")]
    [SerializeField] private Image hpBarFill;

    [Tooltip("Text giá trị máu (Content/HpBar/Value)")]
    [SerializeField] private TextMeshProUGUI hpValueText;

    [Tooltip("Text giá trị khiên ảo (Content/Shield/Value)")]
    [SerializeField] private TextMeshProUGUI shieldValueText;

    [Tooltip("Fill thanh nộ (Content/RageBar/ImageFill_Rage nếu có)")]
    [SerializeField] private Image rageBarFill;

    [Tooltip("Text giá trị nộ khí (Content/RageBar/Value)")]
    [SerializeField] private TextMeshProUGUI rageValueText;

    [Header("── Bảng Chỉ Số Chiến Đấu (Stats) ───────────────────")]
    [Tooltip("Chỉ số Máu tối đa (Content/Stats/Stats_HP/HP)")]
    [SerializeField] private TextMeshProUGUI hpStatText;

    [Tooltip("Chỉ số Phòng thủ (Content/Stats/Stats_DEF/DEF)")]
    [SerializeField] private TextMeshProUGUI defStatText;

    [Tooltip("Chỉ số Tấn công (Content/Stats/Stats_ATK/ATK)")]
    [SerializeField] private TextMeshProUGUI atkStatText;

    [Tooltip("Chỉ số Tốc độ (Content/Stats/Stats_SPD/SPD)")]
    [SerializeField] private TextMeshProUGUI spdStatText;

    [Tooltip("Chỉ số Tỷ lệ bạo kích (Content/Stats/Stats_CRIT RATE/CRIT RATE)")]
    [SerializeField] private TextMeshProUGUI critRateStatText;

    [Tooltip("Chỉ số Sát thương bạo kích (Content/Stats/Stats_CRIT/CRIT)")]
    [SerializeField] private TextMeshProUGUI critDmgStatText;

    [Header("── Danh Sách Hiệu Ứng (Effects) ───────────────────")]
    [Tooltip("Vùng chứa các thẻ EffectDetail (Mặc định là Content của Scroll View)")]
    [SerializeField] private Transform effectsContainer;

    [Tooltip("Tiêu đề phần hiệu ứng (Content/Text (TMP) (1))")]
    [SerializeField] private Transform effectSectionHeading;

    [Tooltip("Prefab của từng hiệu ứng (Prefabs/UI/EffectDetail.prefab)")]
    [SerializeField] private GameObject effectDetailPrefab;

    // Runtime state
    public HeroCombatController CurrentCombatController { get; private set; }
    public HeroStats CurrentStats { get; private set; }

    public static event Action<PanelDetailHeroUI> OnPanelOpened;
    public static event Action<PanelDetailHeroUI> OnPanelClosed;

    public Button BackButton => backButton;

    private readonly List<GameObject> spawnedEffectCards = new List<GameObject>();

    private void Awake()
    {
        Instance = this;
        if (panelRoot == null) panelRoot = gameObject;
        AutoFindBindings();
        SetupButtonListeners();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        UnsubscribeFromCombatEvents();
    }

    /// <summary>
    /// Phương thức tĩnh để mở PanelDetailHero từ bất kỳ đâu trên scene.
    /// Tự động tìm kiếm nếu Panel đang bị ẩn / Inactive.
    /// </summary>
    public static void OpenPanel(HeroCombatController combatController, HeroStats stats = null)
    {
        var panel = Instance;
        if (panel == null)
        {
            panel = FindAnyObjectByType<PanelDetailHeroUI>(FindObjectsInactive.Include);
        }

        if (panel == null)
        {
            // Tìm kiếm GameObject "PanelDetailHero" trên toàn scene
            var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
            foreach (var t in allTransforms)
            {
                if (t != null && t.gameObject.name == "PanelDetailHero" && t.gameObject.scene.isLoaded)
                {
                    panel = t.GetComponent<PanelDetailHeroUI>() ?? t.gameObject.AddComponent<PanelDetailHeroUI>();
                    break;
                }
            }
        }

        if (panel != null)
        {
            panel.Open(combatController, stats);
        }
        else
        {
            Debug.LogWarning("⚠️ [PanelDetailHeroUI] Không tìm thấy GameObject 'PanelDetailHero' trong scene BattleScene!");
        }
    }

    /// <summary>
    /// Mở Panel và nạp toàn bộ trạng thái hiện tại của Tướng.
    /// </summary>
    public void Open(HeroCombatController combatController, HeroStats stats = null)
    {
        UnsubscribeFromCombatEvents();

        CurrentCombatController = combatController;
        CurrentStats = stats ?? combatController?.BaseStats;

        if (panelRoot == null) panelRoot = gameObject;
        panelRoot.SetActive(true);

        AutoFindBindings();
        SetupButtonListeners();
        RefreshUI();
        SubscribeToCombatEvents();
        OnPanelOpened?.Invoke(this);
    }

    /// <summary>
    /// Đóng Panel.
    /// </summary>
    public void Close()
    {
        UnsubscribeFromCombatEvents();
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
        OnPanelClosed?.Invoke(this);
    }

    /// <summary>
    /// Cập nhật toàn bộ các mục hiển thị của Panel.
    /// </summary>
    public void RefreshUI()
    {
        UpdateHeroInfo();
        UpdateBars();
        UpdateStats();
        UpdateEffects();
    }

    private void UpdateHeroInfo()
    {
        // 1. Ảnh FullBody (Fallback về AvatarImage nếu chưa gán FullBodyImage)
        if (fullBodyImage != null)
        {
            Sprite spriteToUse = CurrentStats?.FullBodyImage ?? CurrentStats?.AvatarImage;
            if (spriteToUse != null)
            {
                fullBodyImage.sprite = spriteToUse;
                fullBodyImage.color = Color.white;
                fullBodyImage.enabled = true;
            }
            else
            {
                fullBodyImage.enabled = false;
            }
        }

        // 2. Tên hiển thị
        if (heroNameText != null)
        {
            heroNameText.text = CurrentStats?.HeroName ?? CurrentCombatController?.HeroName ?? "Hero Name";
        }
    }

    private void UpdateBars()
    {
        float currentHp = CurrentCombatController?.RuntimeStats != null 
            ? CurrentCombatController.RuntimeStats.CurrentHp 
            : (CurrentStats != null ? CurrentStats.BaseHp : 1000f);

        float maxHp = CurrentCombatController?.RuntimeStats != null 
            ? CurrentCombatController.RuntimeStats.MaxHp 
            : (CurrentStats != null ? CurrentStats.BaseHp : 1000f);

        float currentShield = CurrentCombatController?.RuntimeStats != null 
            ? CurrentCombatController.RuntimeStats.Shield 
            : 0f;

        float currentRage = CurrentCombatController?.RuntimeStats != null 
            ? CurrentCombatController.RuntimeStats.CurrentRage 
            : 0f;

        float maxRage = CurrentCombatController?.RuntimeStats != null 
            ? CurrentCombatController.RuntimeStats.MaxRage 
            : (CurrentStats != null ? CurrentStats.MaxRage : 100f);

        // HP Bar Fill & Value
        if (hpBarFill != null)
        {
            hpBarFill.fillAmount = maxHp > 0f ? Mathf.Clamp01(currentHp / maxHp) : 0f;
        }
        if (hpValueText != null)
        {
            hpValueText.text = $"{Mathf.CeilToInt(currentHp)} / {Mathf.CeilToInt(maxHp)}";
        }

        // Shield Value
        if (shieldValueText != null)
        {
            shieldValueText.text = Mathf.CeilToInt(currentShield).ToString();
        }

        // Rage Bar Fill & Value
        if (rageBarFill != null)
        {
            rageBarFill.fillAmount = maxRage > 0f ? Mathf.Clamp01(currentRage / maxRage) : 0f;
        }
        if (rageValueText != null)
        {
            rageValueText.text = $"{Mathf.FloorToInt(currentRage)} / {Mathf.FloorToInt(maxRage)}";
        }
    }

    private void UpdateStats()
    {
        var r = CurrentCombatController?.RuntimeStats;
        var b = CurrentStats;

        float hp = r != null ? r.MaxHp : (b != null ? b.BaseHp : 0f);
        float def = r != null ? r.Def : (b != null ? b.BaseDef : 0f);
        float atk = r != null ? r.Atk : (b != null ? b.BaseAtk : 0f);
        float spd = r != null ? r.Speed : (b != null ? b.BaseSpeed : 0f);
        float critRate = r != null ? r.CritRate : (b != null ? b.BaseCritRate : 5f);
        float critDmg = r != null ? r.CritDamage : (b != null ? b.BaseCritDamage : 150f);

        if (hpStatText != null) hpStatText.text = $"HP: {Mathf.CeilToInt(hp)}";
        if (defStatText != null) defStatText.text = $"DEF: {Mathf.CeilToInt(def)}";
        if (atkStatText != null) atkStatText.text = $"ATK: {Mathf.CeilToInt(atk)}";
        if (spdStatText != null) spdStatText.text = $"SPD: {Mathf.CeilToInt(spd)}";
        if (critRateStatText != null) critRateStatText.text = $"CRIT RATE: {critRate:0.#}%";
        if (critDmgStatText != null) critDmgStatText.text = $"CRIT: {critDmg:0.#}";
    }

    private void UpdateEffects()
    {
        // 1. Dọn dẹp danh sách card hiệu ứng cũ
        foreach (var card in spawnedEffectCards)
        {
            if (card != null) Destroy(card);
        }
        spawnedEffectCards.Clear();

        if (CurrentCombatController == null || CurrentCombatController.EffectService == null) return;
        var activeEffects = CurrentCombatController.EffectService.ActiveEffects;
        if (activeEffects == null || activeEffects.Count == 0) return;

        EnsureEffectPrefab();
        if (effectDetailPrefab == null || effectsContainer == null) return;

        // 2. Sinh các thẻ EffectDetail tương ứng
        int targetSiblingIndex = effectSectionHeading != null ? effectSectionHeading.GetSiblingIndex() + 1 : -1;

        for (int i = 0; i < activeEffects.Count; i++)
        {
            var effect = activeEffects[i];
            if (effect == null) continue;

            GameObject cardObj = Instantiate(effectDetailPrefab, effectsContainer);
            cardObj.name = $"EffectDetail_{effect.EffectName}_{i}";

            if (targetSiblingIndex >= 0 && effectsContainer == effectSectionHeading.parent)
            {
                cardObj.transform.SetSiblingIndex(targetSiblingIndex + i);
            }

            EffectDetailUI ui = cardObj.GetComponent<EffectDetailUI>();
            if (ui == null) ui = cardObj.AddComponent<EffectDetailUI>();
            ui.Setup(effect);

            spawnedEffectCards.Add(cardObj);
        }
    }

    private void SubscribeToCombatEvents()
    {
        if (CurrentCombatController == null) return;

        CurrentCombatController.OnHpChanged += HandleHpChanged;
        CurrentCombatController.OnShieldChanged += HandleShieldChanged;
        CurrentCombatController.OnRageChanged += HandleRageChanged;
        CurrentCombatController.OnEffectApplied += HandleEffectApplied;
        CurrentCombatController.OnEffectRemoved += HandleEffectRemoved;
    }

    private void UnsubscribeFromCombatEvents()
    {
        if (CurrentCombatController == null) return;

        CurrentCombatController.OnHpChanged -= HandleHpChanged;
        CurrentCombatController.OnShieldChanged -= HandleShieldChanged;
        CurrentCombatController.OnRageChanged -= HandleRageChanged;
        CurrentCombatController.OnEffectApplied -= HandleEffectApplied;
        CurrentCombatController.OnEffectRemoved -= HandleEffectRemoved;
    }

    private void HandleHpChanged(float current, float max) => UpdateBars();
    private void HandleShieldChanged(float shield) => UpdateBars();
    private void HandleRageChanged(float current, float max) => UpdateBars();
    private void HandleEffectApplied(BaseStatusEffect effect, HeroCombatController caster) => UpdateEffects();
    private void HandleEffectRemoved(BaseStatusEffect effect) => UpdateEffects();

    private void SetupButtonListeners()
    {
        if (backButton != null)
        {
            backButton.onClick.RemoveAllListeners();
            backButton.onClick.AddListener(Close);
        }
    }

    private void EnsureEffectPrefab()
    {
        if (effectDetailPrefab == null)
        {
#if UNITY_EDITOR
            effectDetailPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/EffectDetail.prefab");
#endif
        }
    }

    /// <summary>
    /// Tự động tìm kiếm và gắn kết toàn bộ các trường theo đúng phân cấp GameObject trong hierarchy của PanelDetailHero.
    /// </summary>
    [ContextMenu("⚙️ Tự Động Tìm Tham Chiếu PanelDetailHero")]
    public void AutoFindBindings()
    {
        if (panelRoot == null) panelRoot = gameObject;

        // 1. FullBody & Back
        if (fullBodyImage == null)
        {
            Transform t = transform.Find("FullBody");
            if (t != null) fullBodyImage = t.GetComponent<Image>();
        }

        if (backButton == null)
        {
            Transform t = transform.Find("Back") ?? transform.Find("Image/Back");
            if (t != null) backButton = t.GetComponent<Button>();
        }

        // 2. Tìm Content container trong Scroll View
        Transform contentTransform = transform.Find("Image/Scroll View/Viewport/Content")
                                  ?? transform.Find("Scroll View/Viewport/Content");

        if (contentTransform != null)
        {
            if (effectsContainer == null) effectsContainer = contentTransform;

            // 3. HeroName
            if (heroNameText == null)
            {
                Transform t = contentTransform.Find("HeroName");
                if (t != null) heroNameText = t.GetComponent<TextMeshProUGUI>();
            }

            // 4. HpBar
            if (hpBarFill == null)
            {
                Transform t = contentTransform.Find("HpBar/ImageFill_Hp");
                if (t != null) hpBarFill = t.GetComponent<Image>();
            }
            if (hpValueText == null)
            {
                Transform t = contentTransform.Find("HpBar/Value");
                if (t != null) hpValueText = t.GetComponent<TextMeshProUGUI>();
            }

            // 5. Shield
            if (shieldValueText == null)
            {
                Transform t = contentTransform.Find("Shield/Value");
                if (t != null) shieldValueText = t.GetComponent<TextMeshProUGUI>();
            }

            // 6. RageBar
            if (rageBarFill == null)
            {
                Transform t = contentTransform.Find("RageBar/ImageFill_Rage")
                           ?? contentTransform.Find("RageBar/Image");
                if (t != null) rageBarFill = t.GetComponent<Image>();
            }
            if (rageValueText == null)
            {
                Transform t = contentTransform.Find("RageBar/Value");
                if (t != null) rageValueText = t.GetComponent<TextMeshProUGUI>();
            }

            // 7. Stats
            Transform statsRoot = contentTransform.Find("Stats");
            if (statsRoot != null)
            {
                if (hpStatText == null) hpStatText = FindStatText(statsRoot, "Stats_HP", "HP");
                if (defStatText == null) defStatText = FindStatText(statsRoot, "Stats_DEF", "DEF");
                if (atkStatText == null) atkStatText = FindStatText(statsRoot, "Stats_ATK", "ATK");
                if (spdStatText == null) spdStatText = FindStatText(statsRoot, "Stats_SPD", "SPD");
                if (critRateStatText == null) critRateStatText = FindStatText(statsRoot, "Stats_CRIT RATE", "CRIT RATE");
                if (critDmgStatText == null) critDmgStatText = FindStatText(statsRoot, "Stats_CRIT", "CRIT");
            }

            // 8. Effect Heading
            if (effectSectionHeading == null)
            {
                effectSectionHeading = contentTransform.Find("Text (TMP) (1)");
            }
        }

        EnsureEffectPrefab();
        SetupButtonListeners();
    }

    private TextMeshProUGUI FindStatText(Transform statsRoot, string groupName, string childValueName)
    {
        Transform group = statsRoot.Find(groupName);
        if (group == null)
        {
            foreach (Transform child in statsRoot)
            {
                if (child.name.Equals(groupName, StringComparison.OrdinalIgnoreCase) ||
                    child.name.Replace(" ", "").Equals(groupName.Replace(" ", ""), StringComparison.OrdinalIgnoreCase))
                {
                    group = child;
                    break;
                }
            }
        }
        if (group == null) return null;

        Transform val = group.Find(childValueName) 
                     ?? group.Find("Value") 
                     ?? group.Find("Text (TMP)") 
                     ?? group.Find("Text");

        if (val != null)
        {
            var tmp = val.GetComponent<TextMeshProUGUI>();
            if (tmp != null) return tmp;
        }

        var selfTmp = group.GetComponent<TextMeshProUGUI>();
        if (selfTmp != null) return selfTmp;

        var allTexts = group.GetComponentsInChildren<TextMeshProUGUI>(true);
        if (allTexts.Length > 0)
        {
            return allTexts[allTexts.Length - 1];
        }
        return null;
    }
}
