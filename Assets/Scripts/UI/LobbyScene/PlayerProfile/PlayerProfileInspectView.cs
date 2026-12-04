using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện Popup Hồ Sơ Người Chơi Đầy Đủ (<c>PanelPlayerProfile</c>) trên <c>LobbyScene</c>:
/// - Hiển thị thông tin chung (Tên, Cấp, Ải, Sao chiến dịch, Số tướng, Lực chiến tổng, Hạng Đấu trường).
/// - Tab 1: Xem đủ 3 Đội hình (Đội 1 / Đội 2 / Đội 3) trên lưới 3×3.
/// - Tab 2: Xem toàn bộ Tướng đang sở hữu kèm huy hiệu đội hình đang tham gia (Đ1, Đ2, Đ3).
/// - Cột phải: Soi chi tiết Tướng đang chọn (Chân dung, Vai trò, Phẩm chất, Cấp, 5 Sao, Lực chiến, 8 chỉ số, 6 ô Trang bị).
/// </summary>
public class PlayerProfileInspectView : MonoBehaviour
{
    public enum MainTab
    {
        Formations = 0,
        OwnedHeroes = 1,
    }

    public class FormationCellVM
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
    }

    public class OwnedHeroCardVM
    {
        public string HeroId;
        public string HeroName;
        public int Level;
        public int Star;
        public int Quality;
        public string RarityLabel;
        public string CombatPowerText;
        public string TeamBadgeText;
        public Sprite AvatarSprite;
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

    public class HeroDetailVM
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
        public string StatsLeftText;
        public string StatsRightText;
        public List<EquipSlotInspectVM> EquipmentSlots = new List<EquipSlotInspectVM>();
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

    [Serializable]
    public class TeamTabButtonUI
    {
        public int TeamIndex;
        public Button Button;
        public Image BackgroundImage;
        public TMP_Text LabelText;
    }

    private class PooledHeroCardUI
    {
        public GameObject Root;
        public Button Button;
        public Image BackgroundImage;
        public GameObject SelectionBorder;
        public Image AvatarImage;
        public TMP_Text LevelText;
        public TMP_Text RarityText;
        public GameObject TeamBadgeRoot;
        public TMP_Text TeamBadgeText;
        public TMP_Text NameText;
        public TMP_Text StarText;
        public TMP_Text CpText;
        public string BoundHeroId;
    }

    private static readonly Color UnlockedStarColor = new Color(1f, 0.85f, 0.22f, 1f);
    private static readonly Color LockedStarColor = new Color(0.35f, 0.32f, 0.45f, 0.65f);
    private static readonly Color EmptySlotBgColor = new Color(0.14f, 0.08f, 0.28f, 0.78f);
    private static readonly Color EmptyEquipIconTint = new Color(0.42f, 0.38f, 0.56f, 0.45f);
    private static readonly Color EmptyEquipBorderTint = new Color(0.40f, 0.34f, 0.56f, 0.65f);
    private static readonly Color ActiveTabBgColor = new Color(0.45f, 0.20f, 0.82f, 0.96f);
    private static readonly Color InactiveTabBgColor = new Color(0.16f, 0.08f, 0.34f, 0.90f);
    private static readonly Color ActiveTabTextColor = new Color(1f, 0.90f, 0.45f, 1f);
    private static readonly Color InactiveTabTextColor = new Color(0.78f, 0.74f, 0.94f, 1f);

    [Header("── Header Hồ Sơ ──────────────────────────────────")]
    [SerializeField] private Button closeButton;
    [SerializeField] private Image avatarImage;
    [SerializeField] private TMP_Text playerNameText;
    [SerializeField] private TMP_Text playerMetaText;
    [SerializeField] private TMP_Text totalCpValueText;
    [SerializeField] private TMP_Text arenaRankValueText;
    [SerializeField] private TMP_Text ownedHeroCountValueText;
    [SerializeField] private GameObject statusBadgeRoot;
    [SerializeField] private TMP_Text statusBadgeText;

    [Header("── Tab Chính (Đội hình / Tướng sở hữu) ───────────")]
    [SerializeField] private Button tabFormationsButton;
    [SerializeField] private Image tabFormationsBg;
    [SerializeField] private TMP_Text tabFormationsLabel;
    [SerializeField] private Button tabHeroesButton;
    [SerializeField] private Image tabHeroesBg;
    [SerializeField] private TMP_Text tabHeroesLabel;

    [Header("── Trang Đội Hình (3 Đội 3×3) ────────────────────")]
    [SerializeField] private GameObject formationsPageRoot;
    [SerializeField] private List<TeamTabButtonUI> teamTabButtons = new List<TeamTabButtonUI>();
    [SerializeField] private TMP_Text teamSummaryText;
    [SerializeField] private List<FormationSlotCellUI> formationSlots = new List<FormationSlotCellUI>();

    [Header("── Trang Danh Sách Tướng Sở Hữu ──────────────────")]
    [SerializeField] private GameObject ownedHeroesPageRoot;
    [SerializeField] private RectTransform ownedHeroesContent;
    [SerializeField] private GameObject ownedHeroCardTemplate;
    [SerializeField] private TMP_Text ownedHeroesEmptyText;

    [Header("── Chi Tiết Tướng Đang Chọn (Phải) ───────────────")]
    [SerializeField] private Image heroPortraitFrame;
    [SerializeField] private Image heroPortraitImage;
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
    public event Action<MainTab> OnMainTabSelected;
    public event Action<int> OnTeamTabSelected;
    public event Action<int> OnFormationSlotClicked;
    public event Action<string> OnOwnedHeroClicked;
    public event Action<EquipSlot> OnEquipmentSlotClicked;

    private readonly List<PooledHeroCardUI> pooledHeroCards = new List<PooledHeroCardUI>();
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
            if (totalCpValueText == null) totalCpValueText = header.Find("StatPills/TotalCpPill/ValueText")?.GetComponent<TMP_Text>();
            if (arenaRankValueText == null) arenaRankValueText = header.Find("StatPills/ArenaRankPill/ValueText")?.GetComponent<TMP_Text>();
            if (ownedHeroCountValueText == null) ownedHeroCountValueText = header.Find("StatPills/HeroCountPill/ValueText")?.GetComponent<TMP_Text>();
            if (statusBadgeRoot == null) statusBadgeRoot = header.Find("StatusBadge")?.gameObject;
            if (statusBadgeText == null) statusBadgeText = header.Find("StatusBadge/Text")?.GetComponent<TMP_Text>();
        }

        Transform body = frame.Find("BodyContainer");
        if (body == null) return;

        Transform left = body.Find("LeftContentSection");
        if (left != null)
        {
            Transform tabBar = left.Find("MainTabBar");
            if (tabBar != null)
            {
                if (tabFormationsButton == null) tabFormationsButton = tabBar.Find("TabFormationsButton")?.GetComponent<Button>();
                if (tabFormationsBg == null) tabFormationsBg = tabBar.Find("TabFormationsButton")?.GetComponent<Image>();
                if (tabFormationsLabel == null) tabFormationsLabel = tabBar.Find("TabFormationsButton/Text")?.GetComponent<TMP_Text>();
                if (tabHeroesButton == null) tabHeroesButton = tabBar.Find("TabHeroesButton")?.GetComponent<Button>();
                if (tabHeroesBg == null) tabHeroesBg = tabBar.Find("TabHeroesButton")?.GetComponent<Image>();
                if (tabHeroesLabel == null) tabHeroesLabel = tabBar.Find("TabHeroesButton/Text")?.GetComponent<TMP_Text>();
            }

            Transform fPage = left.Find("FormationsPage");
            if (fPage != null)
            {
                if (formationsPageRoot == null) formationsPageRoot = fPage.gameObject;
                if (teamSummaryText == null) teamSummaryText = fPage.Find("TeamSummaryBar/TeamSummaryText")?.GetComponent<TMP_Text>();

                Transform tRow = fPage.Find("TeamTabsRow");
                if (tRow != null && (teamTabButtons == null || teamTabButtons.Count < 3))
                {
                    teamTabButtons = new List<TeamTabButtonUI>(3);
                    for (int t = 1; t <= 3; t++)
                    {
                        Transform tBtnTr = tRow.Find($"Team{t}Button");
                        if (tBtnTr == null) continue;
                        teamTabButtons.Add(new TeamTabButtonUI
                        {
                            TeamIndex = t,
                            Button = tBtnTr.GetComponent<Button>(),
                            BackgroundImage = tBtnTr.GetComponent<Image>(),
                            LabelText = tBtnTr.Find("Text")?.GetComponent<TMP_Text>(),
                        });
                    }
                }

                Transform grid = fPage.Find("GridWrapper/FormationGrid");
                if (grid != null && (formationSlots == null || formationSlots.Count < 9))
                {
                    formationSlots = new List<FormationSlotCellUI>(9);
                    for (int i = 0; i < 9; i++)
                    {
                        Transform sTr = grid.Find($"Slot_{i}");
                        if (sTr == null) continue;
                        formationSlots.Add(new FormationSlotCellUI
                        {
                            SlotIndex = i,
                            Button = sTr.GetComponent<Button>(),
                            BackgroundImage = sTr.Find("Background")?.GetComponent<Image>(),
                            SelectionBorder = sTr.Find("SelectionBorder")?.gameObject,
                            EmptyLabelObject = sTr.Find("EmptyLabel")?.gameObject,
                            OccupiedRoot = sTr.Find("OccupiedRoot")?.gameObject,
                            AvatarImage = sTr.Find("OccupiedRoot/AvatarMask/Avatar")?.GetComponent<Image>(),
                            LevelText = sTr.Find("OccupiedRoot/LvBadge/Text")?.GetComponent<TMP_Text>(),
                            RarityText = sTr.Find("OccupiedRoot/RarityBadge/Text")?.GetComponent<TMP_Text>(),
                            NameText = sTr.Find("OccupiedRoot/BottomBar/NameText")?.GetComponent<TMP_Text>(),
                            StarText = sTr.Find("OccupiedRoot/BottomBar/StarText")?.GetComponent<TMP_Text>(),
                        });
                    }
                }
            }

            Transform hPage = left.Find("OwnedHeroesPage");
            if (hPage != null)
            {
                if (ownedHeroesPageRoot == null) ownedHeroesPageRoot = hPage.gameObject;
                if (ownedHeroesContent == null) ownedHeroesContent = hPage.Find("OwnedHeroesScrollView/Viewport/Content")?.GetComponent<RectTransform>();
                if (ownedHeroCardTemplate == null && ownedHeroesContent != null)
                {
                    ownedHeroCardTemplate = ownedHeroesContent.Find("OwnedHeroCardTemplate")?.gameObject;
                }
                if (ownedHeroesEmptyText == null) ownedHeroesEmptyText = hPage.Find("EmptyText")?.GetComponent<TMP_Text>();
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

        if (ownedHeroCardTemplate != null && ownedHeroCardTemplate.activeSelf)
        {
            ownedHeroCardTemplate.SetActive(false);
        }
    }

    public void BindUIEvents()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(HandleCloseClicked);
            closeButton.onClick.AddListener(HandleCloseClicked);
        }

        if (tabFormationsButton != null)
        {
            tabFormationsButton.onClick.RemoveListener(HandleFormationsTabClicked);
            tabFormationsButton.onClick.AddListener(HandleFormationsTabClicked);
        }

        if (tabHeroesButton != null)
        {
            tabHeroesButton.onClick.RemoveListener(HandleHeroesTabClicked);
            tabHeroesButton.onClick.AddListener(HandleHeroesTabClicked);
        }

        if (isBound) return;

        if (teamTabButtons != null)
        {
            for (int i = 0; i < teamTabButtons.Count; i++)
            {
                var btnUi = teamTabButtons[i];
                if (btnUi == null || btnUi.Button == null) continue;
                int capturedIdx = btnUi.TeamIndex;
                btnUi.Button.onClick.RemoveAllListeners();
                btnUi.Button.onClick.AddListener(() => OnTeamTabSelected?.Invoke(capturedIdx));
            }
        }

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
    private void HandleFormationsTabClicked() => OnMainTabSelected?.Invoke(MainTab.Formations);
    private void HandleHeroesTabClicked() => OnMainTabSelected?.Invoke(MainTab.OwnedHeroes);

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

    public void SetStatusBadge(bool visible, string message = "")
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

    public void RenderHeader(PlayerFullProfileData profile, Sprite avatarSprite)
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
            playerMetaText.text = $"Lv.{Mathf.Max(1, profile.Level)}   •   Ải cao nhất: {stageText}   •   Sao chiến dịch: {profile.TotalCampaignStars}★";
        }

        if (totalCpValueText != null)
        {
            totalCpValueText.text = PlayerWalletDocument.FormatCurrency(Math.Max(0L, profile.TotalCombatPower));
        }

        if (arenaRankValueText != null)
        {
            arenaRankValueText.text = profile.ArenaRank > 0 ? $"#{profile.ArenaRank}" : "Chưa xếp hạng";
        }

        if (ownedHeroCountValueText != null)
        {
            ownedHeroCountValueText.text = profile.OwnedHeroCount > 0 ? $"{profile.OwnedHeroCount} tướng" : "--";
        }
    }

    public void SetActiveMainTab(MainTab activeTab, int ownedHeroCount)
    {
        bool isFormations = activeTab == MainTab.Formations;

        if (formationsPageRoot != null) formationsPageRoot.SetActive(isFormations);
        if (ownedHeroesPageRoot != null) ownedHeroesPageRoot.SetActive(!isFormations);

        if (tabFormationsBg != null) tabFormationsBg.color = isFormations ? ActiveTabBgColor : InactiveTabBgColor;
        if (tabFormationsLabel != null)
        {
            tabFormationsLabel.text = "ĐỘI HÌNH (3)";
            tabFormationsLabel.color = isFormations ? ActiveTabTextColor : InactiveTabTextColor;
        }

        if (tabHeroesBg != null) tabHeroesBg.color = !isFormations ? ActiveTabBgColor : InactiveTabBgColor;
        if (tabHeroesLabel != null)
        {
            tabHeroesLabel.text = $"TƯỚNG SỞ HỮU ({Mathf.Max(0, ownedHeroCount)})";
            tabHeroesLabel.color = !isFormations ? ActiveTabTextColor : InactiveTabTextColor;
        }
    }

    public void RenderTeamTabs(int selectedTeamIndex, int activeMainTeamIndex, string summaryText)
    {
        if (teamTabButtons != null)
        {
            for (int i = 0; i < teamTabButtons.Count; i++)
            {
                var btnUi = teamTabButtons[i];
                if (btnUi == null) continue;
                bool isSel = btnUi.TeamIndex == selectedTeamIndex;
                bool isMain = btnUi.TeamIndex == activeMainTeamIndex;

                if (btnUi.BackgroundImage != null)
                {
                    btnUi.BackgroundImage.color = isSel ? ActiveTabBgColor : InactiveTabBgColor;
                }
                if (btnUi.LabelText != null)
                {
                    btnUi.LabelText.text = isMain ? $"Đội {btnUi.TeamIndex} ★" : $"Đội {btnUi.TeamIndex}";
                    btnUi.LabelText.color = isSel ? ActiveTabTextColor : InactiveTabTextColor;
                }
            }
        }

        if (teamSummaryText != null)
        {
            teamSummaryText.text = summaryText ?? "";
        }
    }

    public void RenderFormationGrid(IReadOnlyList<FormationCellVM> cells, string selectedHeroId)
    {
        if (formationSlots == null) return;

        for (int i = 0; i < formationSlots.Count; i++)
        {
            var cell = formationSlots[i];
            if (cell == null) continue;

            FormationCellVM vm = null;
            if (cells != null)
            {
                for (int j = 0; j < cells.Count; j++)
                {
                    if (cells[j] != null && cells[j].SlotIndex == cell.SlotIndex)
                    {
                        vm = cells[j];
                        break;
                    }
                }
            }

            bool occupied = vm != null && vm.IsOccupied;
            bool isSelected = occupied &&
                              !string.IsNullOrEmpty(selectedHeroId) &&
                              string.Equals(vm.HeroId, selectedHeroId, StringComparison.OrdinalIgnoreCase);

            if (cell.EmptyLabelObject != null) cell.EmptyLabelObject.SetActive(!occupied);
            if (cell.OccupiedRoot != null) cell.OccupiedRoot.SetActive(occupied);
            if (cell.SelectionBorder != null) cell.SelectionBorder.SetActive(isSelected);
            if (cell.Button != null) cell.Button.interactable = occupied;

            if (cell.BackgroundImage != null)
            {
                cell.BackgroundImage.color = occupied
                    ? HeroQualityConfig.GetQualityColorWithAlpha(vm.Quality, 0.30f)
                    : EmptySlotBgColor;
            }

            if (!occupied) continue;

            if (cell.AvatarImage != null)
            {
                cell.AvatarImage.sprite = vm.AvatarSprite;
                cell.AvatarImage.enabled = vm.AvatarSprite != null;
            }
            if (cell.LevelText != null) cell.LevelText.text = $"Lv.{vm.Level}";
            if (cell.RarityText != null) cell.RarityText.text = vm.RarityLabel ?? "";
            if (cell.NameText != null) cell.NameText.text = vm.HeroName ?? "";
            if (cell.StarText != null) cell.StarText.text = $"{vm.Star}★";
        }
    }

    public void RenderOwnedHeroesList(IReadOnlyList<OwnedHeroCardVM> heroes, string selectedHeroId)
    {
        if (ownedHeroesContent == null || ownedHeroCardTemplate == null) return;
        ownedHeroCardTemplate.SetActive(false);

        int count = heroes != null ? heroes.Count : 0;
        if (ownedHeroesEmptyText != null)
        {
            ownedHeroesEmptyText.gameObject.SetActive(count == 0);
        }

        EnsurePooledCardCount(count);

        for (int i = 0; i < pooledHeroCards.Count; i++)
        {
            var card = pooledHeroCards[i];
            if (card == null || card.Root == null) continue;

            if (i >= count || heroes[i] == null)
            {
                card.Root.SetActive(false);
                continue;
            }

            OwnedHeroCardVM vm = heroes[i];
            card.Root.SetActive(true);
            card.Root.name = $"OwnedHero_{vm.HeroId}";
            card.BoundHeroId = vm.HeroId;

            bool isSelected = !string.IsNullOrEmpty(selectedHeroId) &&
                              string.Equals(vm.HeroId, selectedHeroId, StringComparison.OrdinalIgnoreCase);

            if (card.SelectionBorder != null) card.SelectionBorder.SetActive(isSelected);
            if (card.BackgroundImage != null)
            {
                card.BackgroundImage.color = HeroQualityConfig.GetQualityColorWithAlpha(vm.Quality, 0.30f);
            }
            if (card.AvatarImage != null)
            {
                card.AvatarImage.sprite = vm.AvatarSprite;
                card.AvatarImage.enabled = vm.AvatarSprite != null;
            }
            if (card.LevelText != null) card.LevelText.text = $"Lv.{vm.Level}";
            if (card.RarityText != null) card.RarityText.text = vm.RarityLabel ?? "";
            if (card.NameText != null) card.NameText.text = vm.HeroName ?? "";
            if (card.StarText != null) card.StarText.text = $"{vm.Star}★";
            if (card.CpText != null) card.CpText.text = vm.CombatPowerText ?? "";

            bool hasTeam = !string.IsNullOrWhiteSpace(vm.TeamBadgeText);
            if (card.TeamBadgeRoot != null) card.TeamBadgeRoot.SetActive(hasTeam);
            if (card.TeamBadgeText != null && hasTeam) card.TeamBadgeText.text = vm.TeamBadgeText;
        }
    }

    public void ClearOwnedHeroesRuntimeCards()
    {
        for (int i = pooledHeroCards.Count - 1; i >= 0; i--)
        {
            var c = pooledHeroCards[i];
            if (c != null && c.Root != null)
            {
                if (Application.isPlaying) Destroy(c.Root);
                else DestroyImmediate(c.Root);
            }
        }
        pooledHeroCards.Clear();

        if (ownedHeroesContent != null)
        {
            for (int i = ownedHeroesContent.childCount - 1; i >= 0; i--)
            {
                GameObject child = ownedHeroesContent.GetChild(i).gameObject;
                if (child != ownedHeroCardTemplate)
                {
                    if (Application.isPlaying) Destroy(child);
                    else DestroyImmediate(child);
                }
            }
        }
    }

    public void RenderSelectedHero(HeroDetailVM vm, EquipSlot selectedEquipSlot)
    {
        if (vm == null)
        {
            if (heroPortraitImage != null) heroPortraitImage.enabled = false;
            if (heroNameText != null) heroNameText.text = "Chưa chọn tướng";
            if (heroRoleText != null) heroRoleText.text = "--";
            if (heroQualityText != null) heroQualityText.text = "--";
            if (heroLevelText != null) heroLevelText.text = "";
            if (heroCpText != null) heroCpText.text = "Lực chiến: --";
            if (heroStatsLeftText != null) heroStatsLeftText.text = "Không có dữ liệu.";
            if (heroStatsRightText != null) heroStatsRightText.text = "";
            RenderStarImages(0);
            RenderEquipmentSlots(null, EquipSlot.None);
            RenderEquipmentTooltip("Nhấn vào tướng để xem trang bị và chỉ số.");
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

        RenderStarImages(vm.Star);

        if (heroStatsLeftText != null) heroStatsLeftText.text = vm.StatsLeftText ?? "";
        if (heroStatsRightText != null) heroStatsRightText.text = vm.StatsRightText ?? "";

        RenderEquipmentSlots(vm.EquipmentSlots, selectedEquipSlot);
    }

    public void RenderEquipmentTooltip(string message)
    {
        if (equipTooltipText != null)
        {
            equipTooltipText.text = message ?? "";
        }
    }

    private void EnsurePooledCardCount(int required)
    {
        if (ownedHeroesContent == null || ownedHeroCardTemplate == null) return;

        while (pooledHeroCards.Count < required)
        {
            GameObject go = Instantiate(ownedHeroCardTemplate, ownedHeroesContent);
            go.transform.localScale = Vector3.one;
            var pooled = new PooledHeroCardUI
            {
                Root = go,
                Button = go.GetComponent<Button>(),
                BackgroundImage = go.transform.Find("Background")?.GetComponent<Image>(),
                SelectionBorder = go.transform.Find("SelectionBorder")?.gameObject,
                AvatarImage = go.transform.Find("AvatarMask/Avatar")?.GetComponent<Image>(),
                LevelText = go.transform.Find("LvBadge/Text")?.GetComponent<TMP_Text>(),
                RarityText = go.transform.Find("RarityBadge/Text")?.GetComponent<TMP_Text>(),
                TeamBadgeRoot = go.transform.Find("TeamBadge")?.gameObject,
                TeamBadgeText = go.transform.Find("TeamBadge/Text")?.GetComponent<TMP_Text>(),
                NameText = go.transform.Find("BottomBar/NameText")?.GetComponent<TMP_Text>(),
                StarText = go.transform.Find("BottomBar/StarText")?.GetComponent<TMP_Text>(),
                CpText = go.transform.Find("CpText")?.GetComponent<TMP_Text>(),
            };

            if (pooled.Button != null)
            {
                PooledHeroCardUI capturedCard = pooled;
                pooled.Button.onClick.RemoveAllListeners();
                pooled.Button.onClick.AddListener(() =>
                {
                    if (!string.IsNullOrEmpty(capturedCard.BoundHeroId))
                    {
                        OnOwnedHeroClicked?.Invoke(capturedCard.BoundHeroId);
                    }
                });
            }

            pooledHeroCards.Add(pooled);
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
