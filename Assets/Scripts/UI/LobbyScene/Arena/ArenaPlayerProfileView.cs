using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện Popup Xem Thông Tin Người Chơi Khác (<c>PanelViewPlayer</c>) trong <c>PanelBattleArena</c>.
/// Hiển thị:
/// - Header thông tin chung (Avatar, Tên, Cấp, Ải cao nhất, Số tướng, Hạng, Lực chiến, Tỉ lệ thắng, nút Khiêu chiến).
/// - Bên trái: Lưới đội hình Đấu trường 3×3 (9 ô). Nhấn vào từng tướng để soi chi tiết.
/// - Bên phải: Chi tiết tướng đang chọn (Chân dung, Tên, Vai trò, Phẩm chất, Cấp, Sao, Lực chiến, 8 chỉ số & 6 ô trang bị).
/// </summary>
public class ArenaPlayerProfileView : MonoBehaviour
{
    public class FormationSlotHeroVM
    {
        public int SlotIndex;
        public bool IsOccupied;
        public string HeroId;
        public string HeroName;
        public int Level;
        public int Star;
        public int Quality;
        public string RarityLabel;
        public Sprite AvatarSprite;
        public bool IsDetailed;
    }

    public class EquipSlotInspectVM
    {
        public EquipSlot Slot;
        public string SlotDisplayName;
        public bool HasItem;
        public Sprite Icon;
        public Color RarityColor = Color.white;
        public string EnhanceLabel;
        public string TooltipText;
        public EquipmentDisplayData DisplayData;
    }

    public class HeroInspectVM
    {
        public string HeroId;
        public string HeroName;
        public string RoleName;
        public string QualityName;
        public Color QualityColor = Color.white;
        public string LevelText;
        public int Star;
        public string CombatPowerText;
        public Sprite PortraitSprite;
        public string StatsLeftColumnText;
        public string StatsRightColumnText;
        public List<EquipSlotInspectVM> EquipmentSlots = new List<EquipSlotInspectVM>();
        public bool HasDetailedStats;
    }

    [Serializable]
    public class FormationSlotCellUI
    {
        public int SlotIndex;
        public Button Button;
        public Image BackgroundImage;
        public GameObject SelectionBorder;
        public GameObject EmptyLabelObject;
        public GameObject OccupiedRoot;
        public Image AvatarImage;
        public TMP_Text LevelText;
        public TMP_Text RarityText;
        public TMP_Text NameText;
        public TMP_Text StarText;
    }

    [Serializable]
    public class EquipmentSlotCellUI
    {
        public EquipSlot Slot;
        public Button Button;
        public Image BorderImage;
        public Image IconImage;
        public GameObject SelectionBorder;
        public TMP_Text EnhanceText;
        public TMP_Text SlotNameText;
    }

    private static readonly Color UnlockedStarColor = new Color(1f, 0.85f, 0.22f, 1f);
    private static readonly Color LockedStarColor = new Color(0.35f, 0.32f, 0.45f, 0.65f);
    private static readonly Color EmptySlotBgColor = new Color(0.14f, 0.08f, 0.28f, 0.72f);
    private static readonly Color EmptyEquipIconTint = new Color(0.42f, 0.38f, 0.56f, 0.45f);
    private static readonly Color EmptyEquipBorderTint = new Color(0.40f, 0.34f, 0.56f, 0.65f);

    [Header("── Header Thông Tin Người Chơi ───────────────────")]
    [SerializeField] private Button closeButton;
    [SerializeField] private Button challengeButton;
    [SerializeField] private Image avatarImage;
    [SerializeField] private TMP_Text playerNameText;
    [SerializeField] private TMP_Text playerMetaText;
    [SerializeField] private TMP_Text rankValueText;
    [SerializeField] private TMP_Text cpValueText;
    [SerializeField] private TMP_Text recordValueText;
    [SerializeField] private GameObject statusBadgeRoot;
    [SerializeField] private TMP_Text statusBadgeText;

    [Header("── Lưới Đội Hình 3×3 (Trái) ──────────────────────")]
    [SerializeField] private List<FormationSlotCellUI> formationSlots = new List<FormationSlotCellUI>();

    [Header("── Chi Tiết Tướng Đang Chọn (Phải) ───────────────")]
    [SerializeField] private Image heroPortraitImage;
    [SerializeField] private Image heroPortraitFrame;
    [SerializeField] private TMP_Text heroNameText;
    [SerializeField] private TMP_Text heroRoleText;
    [SerializeField] private TMP_Text heroQualityText;
    [SerializeField] private TMP_Text heroLevelText;
    [SerializeField] private TMP_Text heroCpText;
    [SerializeField] private Image[] heroStarImages;
    [SerializeField] private TMP_Text heroStatsLeftText;
    [SerializeField] private TMP_Text heroStatsRightText;
    [SerializeField] private List<EquipmentSlotCellUI> equipmentSlots = new List<EquipmentSlotCellUI>();
    [SerializeField] private TMP_Text equipTooltipText;
    [SerializeField] private EquipmentInspectTooltipView equipmentTooltipPopup;

    public event Action OnCloseClicked;
    public event Action OnChallengeClicked;
    public event Action<int> OnFormationSlotClicked;
    public event Action<EquipSlot> OnEquipmentSlotClicked;

    private bool isBound;

    private void Awake()
    {
        AutoFindReferences();
        BindUIEvents();
    }

    public void AutoFindReferences()
    {
        Transform frame = transform.Find("WindowFrame");
        if (frame == null) return;

        if (equipmentTooltipPopup == null)
        {
            equipmentTooltipPopup = transform.Find("EquipmentTooltipPopup")?.GetComponent<EquipmentInspectTooltipView>();
        }

        if (closeButton == null)
        {
            closeButton = frame.Find("CloseButton")?.GetComponent<Button>();
        }

        Transform header = frame.Find("PlayerHeaderCard");
        if (header != null)
        {
            if (avatarImage == null) avatarImage = header.Find("AvatarGroup/AvatarMask/Avatar")?.GetComponent<Image>();
            if (playerNameText == null) playerNameText = header.Find("IdentityGroup/PlayerNameText")?.GetComponent<TMP_Text>();
            if (playerMetaText == null) playerMetaText = header.Find("IdentityGroup/PlayerMetaText")?.GetComponent<TMP_Text>();
            if (rankValueText == null) rankValueText = header.Find("StatPills/RankPill/ValueText")?.GetComponent<TMP_Text>();
            if (cpValueText == null) cpValueText = header.Find("StatPills/CpPill/ValueText")?.GetComponent<TMP_Text>();
            if (recordValueText == null) recordValueText = header.Find("StatPills/RecordPill/ValueText")?.GetComponent<TMP_Text>();
            if (challengeButton == null) challengeButton = header.Find("ChallengeButton")?.GetComponent<Button>();
        }

        Transform body = frame.Find("BodyContainer");
        if (body == null) return;

        Transform formationGrid = body.Find("FormationSection/GridWrapper/FormationGrid");
        if (formationGrid != null && (formationSlots == null || formationSlots.Count < 9))
        {
            formationSlots = new List<FormationSlotCellUI>(9);
            for (int i = 0; i < 9; i++)
            {
                Transform slotTr = formationGrid.Find($"Slot_{i}");
                if (slotTr == null) continue;

                var cell = new FormationSlotCellUI
                {
                    SlotIndex = i,
                    Button = slotTr.GetComponent<Button>(),
                    BackgroundImage = slotTr.Find("Background")?.GetComponent<Image>(),
                    SelectionBorder = slotTr.Find("SelectionBorder")?.gameObject,
                    EmptyLabelObject = slotTr.Find("EmptyLabel")?.gameObject,
                    OccupiedRoot = slotTr.Find("OccupiedRoot")?.gameObject,
                    AvatarImage = slotTr.Find("OccupiedRoot/AvatarMask/Avatar")?.GetComponent<Image>(),
                    LevelText = slotTr.Find("OccupiedRoot/LvBadge/Text")?.GetComponent<TMP_Text>(),
                    RarityText = slotTr.Find("OccupiedRoot/RarityBadge/Text")?.GetComponent<TMP_Text>(),
                    NameText = slotTr.Find("OccupiedRoot/BottomBar/NameText")?.GetComponent<TMP_Text>(),
                    StarText = slotTr.Find("OccupiedRoot/BottomBar/StarText")?.GetComponent<TMP_Text>(),
                };
                formationSlots.Add(cell);
            }
        }

        Transform detail = body.Find("HeroDetailSection");
        if (detail != null)
        {
            Transform idRow = detail.Find("HeroIdentityRow");
            if (idRow != null)
            {
                if (heroPortraitFrame == null) heroPortraitFrame = idRow.Find("HeroPortraitFrame")?.GetComponent<Image>();
                if (heroPortraitImage == null) heroPortraitImage = idRow.Find("HeroPortraitFrame/AvatarMask/HeroPortraitImage")?.GetComponent<Image>();
                if (heroNameText == null) heroNameText = idRow.Find("HeroInfoCol/NameRow/HeroNameText")?.GetComponent<TMP_Text>();
                if (heroRoleText == null) heroRoleText = idRow.Find("HeroInfoCol/NameRow/RoleBadge/Text")?.GetComponent<TMP_Text>();
                if (heroQualityText == null) heroQualityText = idRow.Find("HeroInfoCol/NameRow/QualityBadge/Text")?.GetComponent<TMP_Text>();
                if (heroLevelText == null) heroLevelText = idRow.Find("HeroInfoCol/MetaRow/HeroLevelText")?.GetComponent<TMP_Text>();
                if (heroCpText == null) heroCpText = idRow.Find("HeroInfoCol/HeroCpText")?.GetComponent<TMP_Text>();
                if (statusBadgeRoot == null) statusBadgeRoot = idRow.Find("StatusBadge")?.gameObject;
                if (statusBadgeText == null) statusBadgeText = idRow.Find("StatusBadge/Text")?.GetComponent<TMP_Text>();

                Transform starRow = idRow.Find("HeroInfoCol/MetaRow/StarRow");
                if (starRow != null && (heroStarImages == null || heroStarImages.Length == 0))
                {
                    var list = new List<Image>(5);
                    for (int i = 0; i < starRow.childCount; i++)
                    {
                        var img = starRow.GetChild(i).GetComponent<Image>();
                        if (img != null) list.Add(img);
                    }
                    heroStarImages = list.ToArray();
                }
            }

            Transform statsCard = detail.Find("HeroStatsCard");
            if (statsCard != null)
            {
                if (heroStatsLeftText == null) heroStatsLeftText = statsCard.Find("Columns/StatsLeftText")?.GetComponent<TMP_Text>();
                if (heroStatsRightText == null) heroStatsRightText = statsCard.Find("Columns/StatsRightText")?.GetComponent<TMP_Text>();
            }

            Transform eqSection = detail.Find("EquipmentSection");
            if (eqSection != null)
            {
                if (equipTooltipText == null) equipTooltipText = eqSection.Find("EquipTooltipBar/EquipTooltipText")?.GetComponent<TMP_Text>();

                Transform eqRow = eqSection.Find("EquipmentRow");
                if (eqRow != null && (equipmentSlots == null || equipmentSlots.Count < EquipSlotUtil.Count))
                {
                    equipmentSlots = new List<EquipmentSlotCellUI>(EquipSlotUtil.Count);
                    for (int i = 0; i < EquipSlotUtil.All.Length; i++)
                    {
                        EquipSlot slot = EquipSlotUtil.All[i];
                        Transform eqTr = eqRow.Find($"EquipSlot_{(int)slot}");
                        if (eqTr == null) continue;

                        equipmentSlots.Add(new EquipmentSlotCellUI
                        {
                            Slot = slot,
                            Button = eqTr.GetComponent<Button>(),
                            BorderImage = eqTr.Find("Border")?.GetComponent<Image>(),
                            IconImage = eqTr.Find("Icon")?.GetComponent<Image>(),
                            SelectionBorder = eqTr.Find("SelectionBorder")?.gameObject,
                            EnhanceText = eqTr.Find("EnhanceBadge/Text")?.GetComponent<TMP_Text>(),
                            SlotNameText = eqTr.Find("SlotNameText")?.GetComponent<TMP_Text>(),
                        });
                    }
                }
            }
        }
    }

    public void BindUIEvents()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(HandleCloseClicked);
            closeButton.onClick.AddListener(HandleCloseClicked);
        }

        if (challengeButton != null)
        {
            challengeButton.onClick.RemoveListener(HandleChallengeClicked);
            challengeButton.onClick.AddListener(HandleChallengeClicked);
        }

        if (isBound) return;

        if (formationSlots != null)
        {
            for (int i = 0; i < formationSlots.Count; i++)
            {
                var cell = formationSlots[i];
                if (cell == null || cell.Button == null) continue;
                int capturedSlot = cell.SlotIndex;
                cell.Button.onClick.RemoveAllListeners();
                cell.Button.onClick.AddListener(() => OnFormationSlotClicked?.Invoke(capturedSlot));
            }
        }

        if (equipmentSlots != null)
        {
            for (int i = 0; i < equipmentSlots.Count; i++)
            {
                var cell = equipmentSlots[i];
                if (cell == null || cell.Button == null) continue;
                EquipSlot capturedSlot = cell.Slot;
                cell.Button.onClick.RemoveAllListeners();
                cell.Button.onClick.AddListener(() => OnEquipmentSlotClicked?.Invoke(capturedSlot));
            }
        }

        isBound = true;
    }

    private void HandleCloseClicked() => OnCloseClicked?.Invoke();
    private void HandleChallengeClicked() => OnChallengeClicked?.Invoke();

    public void Show()
    {
        AutoFindReferences();
        BindUIEvents();
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    public void Hide()
    {
        HideEquipmentTooltipPopup();
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    public void ShowEquipmentTooltipPopup(EquipmentDisplayData item, EquipSlot anchorSlot = EquipSlot.None)
    {
        if (equipmentTooltipPopup == null)
        {
            equipmentTooltipPopup = transform.Find("EquipmentTooltipPopup")?.GetComponent<EquipmentInspectTooltipView>();
        }
        if (equipmentTooltipPopup != null && item != null)
        {
            RectTransform anchorRt = FindEquipmentSlotRect(anchorSlot);
            equipmentTooltipPopup.Show(item, anchorRt);
        }
    }

    private RectTransform FindEquipmentSlotRect(EquipSlot slot)
    {
        if (slot == EquipSlot.None || equipmentSlots == null) return null;
        for (int i = 0; i < equipmentSlots.Count; i++)
        {
            var cell = equipmentSlots[i];
            if (cell != null && cell.Slot == slot && cell.Button != null)
            {
                return cell.Button.GetComponent<RectTransform>();
            }
        }
        return null;
    }

    public void HideEquipmentTooltipPopup()
    {
        if (equipmentTooltipPopup != null)
        {
            equipmentTooltipPopup.Hide();
        }
    }

    public void SetLoadingStatus(bool visible, string message = "")
    {
        if (statusBadgeRoot != null)
        {
            statusBadgeRoot.SetActive(visible);
        }
        if (statusBadgeText != null && !string.IsNullOrEmpty(message))
        {
            statusBadgeText.text = message;
        }
    }

    public void RenderPlayerHeader(ArenaPlayerProfileData profile, Sprite avatarSprite)
    {
        if (profile == null) return;

        if (avatarImage != null && avatarSprite != null)
        {
            avatarImage.sprite = avatarSprite;
            avatarImage.enabled = true;
        }

        if (playerNameText != null)
        {
            playerNameText.text = profile.IsSelf ? $"{profile.InGameName} (Bạn)" : profile.InGameName;
        }

        if (playerMetaText != null)
        {
            string stageText = string.IsNullOrWhiteSpace(profile.MaxStage) ? "1-1" : profile.MaxStage;
            string heroCountText = profile.OwnedHeroCount > 0 ? profile.OwnedHeroCount.ToString() : "--";
            playerMetaText.text = $"Lv.{Mathf.Max(1, profile.Level)}   •   Ải cao nhất: {stageText}   •   Sở hữu: {heroCountText} tướng";
        }

        if (rankValueText != null)
        {
            rankValueText.text = profile.Rank > 0 ? $"#{profile.Rank}" : "--";
        }

        if (cpValueText != null)
        {
            cpValueText.text = PlayerWalletDocument.FormatCurrency(Math.Max(0L, profile.ArenaCombatPower));
        }

        if (recordValueText != null)
        {
            recordValueText.text = $"{profile.Wins}T - {profile.Losses}B ({profile.WinRatePercent}%)";
        }

        if (challengeButton != null)
        {
            challengeButton.gameObject.SetActive(!profile.IsSelf);
        }
    }

    public void RenderFormationGrid(IReadOnlyList<FormationSlotHeroVM> slots, int selectedSlotIndex)
    {
        if (formationSlots == null) return;

        for (int i = 0; i < formationSlots.Count; i++)
        {
            var cell = formationSlots[i];
            if (cell == null) continue;

            FormationSlotHeroVM vm = null;
            if (slots != null)
            {
                for (int j = 0; j < slots.Count; j++)
                {
                    if (slots[j] != null && slots[j].SlotIndex == cell.SlotIndex)
                    {
                        vm = slots[j];
                        break;
                    }
                }
            }

            bool occupied = vm != null && vm.IsOccupied;
            bool isSelected = occupied && cell.SlotIndex == selectedSlotIndex;

            if (cell.EmptyLabelObject != null) cell.EmptyLabelObject.SetActive(!occupied);
            if (cell.OccupiedRoot != null) cell.OccupiedRoot.SetActive(occupied);
            if (cell.SelectionBorder != null) cell.SelectionBorder.SetActive(isSelected);
            if (cell.Button != null) cell.Button.interactable = occupied;

            if (cell.BackgroundImage != null)
            {
                cell.BackgroundImage.color = occupied
                    ? HeroQualityConfig.GetQualityColorWithAlpha(vm.Quality, 0.28f)
                    : EmptySlotBgColor;
            }

            if (!occupied) continue;

            if (cell.AvatarImage != null)
            {
                cell.AvatarImage.sprite = vm.AvatarSprite;
                cell.AvatarImage.enabled = vm.AvatarSprite != null;
            }
            if (cell.LevelText != null)
            {
                cell.LevelText.text = vm.IsDetailed ? $"Lv.{vm.Level}" : "Lv.?";
            }
            if (cell.RarityText != null)
            {
                cell.RarityText.text = vm.RarityLabel ?? "";
            }
            if (cell.NameText != null)
            {
                cell.NameText.text = vm.HeroName ?? "";
            }
            if (cell.StarText != null)
            {
                cell.StarText.text = vm.IsDetailed ? $"{vm.Star}★" : "";
            }
        }
    }

    public void RenderSelectedHero(HeroInspectVM vm, EquipSlot selectedEquipSlot)
    {
        if (vm == null)
        {
            if (heroNameText != null) heroNameText.text = "Chưa có tướng";
            if (heroRoleText != null) heroRoleText.text = "--";
            if (heroQualityText != null) heroQualityText.text = "--";
            if (heroLevelText != null) heroLevelText.text = "";
            if (heroCpText != null) heroCpText.text = "Lực chiến: --";
            if (heroStatsLeftText != null) heroStatsLeftText.text = "Không có dữ liệu.";
            if (heroStatsRightText != null) heroStatsRightText.text = "";
            RenderStarImages(0);
            RenderEquipmentSlots(null, EquipSlot.None);
            RenderEquipmentTooltip("Nhấn vào tướng trong đội hình để xem trang bị.");
            return;
        }

        if (heroPortraitImage != null)
        {
            heroPortraitImage.sprite = vm.PortraitSprite;
            heroPortraitImage.enabled = vm.PortraitSprite != null;
        }

        if (heroPortraitFrame != null)
        {
            Color c = vm.QualityColor;
            c.a = 0.95f;
            heroPortraitFrame.color = c;
        }

        if (heroNameText != null) heroNameText.text = vm.HeroName ?? "Valkyrie";
        if (heroRoleText != null) heroRoleText.text = vm.RoleName ?? "--";
        if (heroQualityText != null)
        {
            heroQualityText.text = vm.QualityName ?? "Thường";
            heroQualityText.color = vm.QualityColor;
        }
        if (heroLevelText != null) heroLevelText.text = vm.LevelText ?? "";
        if (heroCpText != null) heroCpText.text = vm.CombatPowerText ?? "";

        RenderStarImages(vm.HasDetailedStats ? vm.Star : 0);

        if (heroStatsLeftText != null) heroStatsLeftText.text = vm.StatsLeftColumnText ?? "";
        if (heroStatsRightText != null) heroStatsRightText.text = vm.StatsRightColumnText ?? "";

        RenderEquipmentSlots(vm.EquipmentSlots, selectedEquipSlot);
    }

    public void RenderEquipmentTooltip(string message)
    {
        if (equipTooltipText != null)
        {
            equipTooltipText.text = message ?? "";
        }
    }

    private void RenderStarImages(int activeStars)
    {
        if (heroStarImages == null) return;
        for (int i = 0; i < heroStarImages.Length; i++)
        {
            if (heroStarImages[i] == null) continue;
            heroStarImages[i].gameObject.SetActive(true);
            heroStarImages[i].color = i < activeStars ? UnlockedStarColor : LockedStarColor;
        }
    }

    private void RenderEquipmentSlots(IReadOnlyList<EquipSlotInspectVM> vms, EquipSlot selectedSlot)
    {
        if (equipmentSlots == null) return;

        for (int i = 0; i < equipmentSlots.Count; i++)
        {
            var cell = equipmentSlots[i];
            if (cell == null) continue;

            EquipSlotInspectVM vm = null;
            if (vms != null)
            {
                for (int j = 0; j < vms.Count; j++)
                {
                    if (vms[j] != null && vms[j].Slot == cell.Slot)
                    {
                        vm = vms[j];
                        break;
                    }
                }
            }

            bool hasItem = vm != null && vm.HasItem;
            bool isSelected = cell.Slot == selectedSlot;

            if (cell.SelectionBorder != null) cell.SelectionBorder.SetActive(isSelected);
            if (cell.SlotNameText != null)
            {
                cell.SlotNameText.text = vm != null ? vm.SlotDisplayName : EquipSlotUtil.GetDisplayName(cell.Slot);
            }

            if (cell.IconImage != null)
            {
                if (hasItem && vm.Icon != null)
                {
                    cell.IconImage.sprite = vm.Icon;
                    cell.IconImage.color = Color.white;
                    cell.IconImage.enabled = true;
                }
                else
                {
                    cell.IconImage.sprite = null;
                    cell.IconImage.color = EmptyEquipIconTint;
                    cell.IconImage.enabled = false;
                }
            }

            if (cell.BorderImage != null)
            {
                cell.BorderImage.color = hasItem ? vm.RarityColor : EmptyEquipBorderTint;
            }

            if (cell.EnhanceText != null)
            {
                bool showEnhance = hasItem && !string.IsNullOrEmpty(vm.EnhanceLabel);
                cell.EnhanceText.gameObject.SetActive(showEnhance);
                if (showEnhance) cell.EnhanceText.text = vm.EnhanceLabel;
            }
        }
    }
}
