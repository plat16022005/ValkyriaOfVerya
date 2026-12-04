using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối Popup Xem Thông Tin Người Chơi Khác (<c>PanelViewPlayer</c>) trong <c>LobbyScene</c>.
/// </summary>
public class ArenaPlayerProfileController : MonoBehaviour
{
    [SerializeField] private ArenaPlayerProfileView view;

    public event Action<ArenaPlayerEntry> OnChallengePlayerRequested;
    public event Action OnClosed;

    private ArenaPlayerEntry currentEntry;
    private ArenaPlayerProfileData currentProfile;
    private int selectedSlotIndex = -1;
    private EquipSlot selectedEquipSlot = EquipSlot.None;
    private int activeRequestId;

    private readonly List<ArenaPlayerProfileView.FormationSlotHeroVM> slotVmsBuffer =
        new List<ArenaPlayerProfileView.FormationSlotHeroVM>(9);
    private List<ArenaPlayerProfileView.EquipSlotInspectVM> currentEquipVms =
        new List<ArenaPlayerProfileView.EquipSlotInspectVM>(6);

    private void Awake()
    {
        EnsureView();
        BindEvents();
    }

    private void OnEnable()
    {
        EnsureView();
        BindEvents();
    }

    private void OnDestroy()
    {
        UnbindEvents();
    }

    private void EnsureView()
    {
        if (view == null)
        {
            view = GetComponent<ArenaPlayerProfileView>() ?? gameObject.AddComponent<ArenaPlayerProfileView>();
        }
        view.AutoFindReferences();
        view.BindUIEvents();
    }

    private void BindEvents()
    {
        if (view == null) return;
        UnbindEvents();

        view.OnCloseClicked += HandleCloseClicked;
        view.OnChallengeClicked += HandleChallengeClicked;
        view.OnFormationSlotClicked += HandleFormationSlotClicked;
        view.OnEquipmentSlotClicked += HandleEquipmentSlotClicked;
    }

    private void UnbindEvents()
    {
        if (view == null) return;

        view.OnCloseClicked -= HandleCloseClicked;
        view.OnChallengeClicked -= HandleChallengeClicked;
        view.OnFormationSlotClicked -= HandleFormationSlotClicked;
        view.OnEquipmentSlotClicked -= HandleEquipmentSlotClicked;
    }

    public void OpenForPlayer(ArenaPlayerEntry entry)
    {
        if (entry == null) return;

        EnsureView();
        BindEvents();

        activeRequestId++;
        int reqId = activeRequestId;

        currentEntry = entry;
        currentProfile = ArenaPlayerProfileData.FromEntry(entry);
        selectedEquipSlot = EquipSlot.None;
        selectedSlotIndex = PickInitialSlotIndex(currentProfile);

        view.Show();
        view.HideEquipmentTooltipPopup();
        view.SetLoadingStatus(true, "Đang tải chi tiết...");
        RenderCurrentProfile();

        ArenaService.Instance.GetPlayerProfile(
            entry,
            onSuccess: detailed =>
            {
                if (reqId != activeRequestId || this == null || view == null || !gameObject.activeInHierarchy)
                {
                    return;
                }
                if (detailed != null)
                {
                    currentProfile = detailed;
                    if (!IsSlotOccupied(currentProfile, selectedSlotIndex))
                    {
                        selectedSlotIndex = PickInitialSlotIndex(currentProfile);
                    }
                }
                view.SetLoadingStatus(false);
                RenderCurrentProfile();
            },
            onFailure: err =>
            {
                if (reqId != activeRequestId || this == null || view == null || !gameObject.activeInHierarchy)
                {
                    return;
                }
                Debug.LogWarning($"⚠️ [ArenaPlayerProfileController] Không tải được chi tiết: {err}");
                view.SetLoadingStatus(true, "Chế độ tóm tắt");
            });
    }

    public void ClosePanel()
    {
        activeRequestId++;
        currentEntry = null;
        currentProfile = null;
        selectedSlotIndex = -1;
        selectedEquipSlot = EquipSlot.None;
        view?.Hide();
    }

    private void HandleCloseClicked()
    {
        ClosePanel();
        OnClosed?.Invoke();
    }

    private void HandleChallengeClicked()
    {
        ArenaPlayerEntry target = currentEntry;
        ClosePanel();
        if (target != null && !target.IsSelf)
        {
            OnChallengePlayerRequested?.Invoke(target);
        }
    }

    private void HandleFormationSlotClicked(int slotIndex)
    {
        if (currentProfile == null || !IsSlotOccupied(currentProfile, slotIndex)) return;
        selectedSlotIndex = slotIndex;
        selectedEquipSlot = EquipSlot.None;
        view?.HideEquipmentTooltipPopup();
        RenderFormationAndSelectedHero();
    }

    private void HandleEquipmentSlotClicked(EquipSlot slot)
    {
        selectedEquipSlot = slot;
        RenderFormationAndSelectedHero();

        ArenaPlayerProfileView.EquipSlotInspectVM matched = null;
        for (int i = 0; i < currentEquipVms.Count; i++)
        {
            if (currentEquipVms[i] != null && currentEquipVms[i].Slot == slot)
            {
                matched = currentEquipVms[i];
                break;
            }
        }

        if (matched != null && matched.HasItem && matched.DisplayData != null)
        {
            view?.ShowEquipmentTooltipPopup(matched.DisplayData, slot);
        }
        else
        {
            view?.HideEquipmentTooltipPopup();
        }
    }

    private void RenderCurrentProfile()
    {
        if (view == null || currentProfile == null) return;

        Sprite headerAvatar = ResolveHeroAvatar(currentProfile.AvatarHeroId);
        view.RenderPlayerHeader(currentProfile, headerAvatar);
        RenderFormationAndSelectedHero();
    }

    private void RenderFormationAndSelectedHero()
    {
        if (view == null || currentProfile == null) return;

        BuildFormationSlotVms(currentProfile, slotVmsBuffer);
        view.RenderFormationGrid(slotVmsBuffer, selectedSlotIndex);

        FormationSlotData selectedSlot = FindSlot(currentProfile, selectedSlotIndex);
        if (selectedSlot == null)
        {
            currentEquipVms.Clear();
            view.RenderSelectedHero(null, EquipSlot.None);
            return;
        }

        ArenaPlayerProfileView.HeroInspectVM inspectVm = BuildHeroInspectVm(currentProfile, selectedSlot.HeroId);
        currentEquipVms = inspectVm.EquipmentSlots;
        view.RenderSelectedHero(inspectVm, selectedEquipSlot);

        if (selectedEquipSlot != EquipSlot.None)
        {
            ShowTooltipForSelectedEquipment();
        }
        else
        {
            view.RenderEquipmentTooltip("Nhấn vào ô trang bị phía trên để xem chỉ số chi tiết.");
        }
    }

    private void ShowTooltipForSelectedEquipment()
    {
        if (view == null) return;

        for (int i = 0; i < currentEquipVms.Count; i++)
        {
            var eq = currentEquipVms[i];
            if (eq != null && eq.Slot == selectedEquipSlot)
            {
                view.RenderEquipmentTooltip(eq.TooltipText);
                return;
            }
        }
        view.RenderEquipmentTooltip("Ô trang bị trống.");
    }

    private void BuildFormationSlotVms(
        ArenaPlayerProfileData profile,
        List<ArenaPlayerProfileView.FormationSlotHeroVM> output)
    {
        output.Clear();
        for (int slotIdx = 0; slotIdx < 9; slotIdx++)
        {
            FormationSlotData slot = FindSlot(profile, slotIdx);
            if (slot == null || string.IsNullOrWhiteSpace(slot.HeroId))
            {
                output.Add(new ArenaPlayerProfileView.FormationSlotHeroVM
                {
                    SlotIndex = slotIdx,
                    IsOccupied = false,
                });
                continue;
            }

            HeroStats config = ResolveHeroStats(slot.HeroId);
            UserHeroData userHero = profile.Heroes != null ? profile.Heroes.GetHero(slot.HeroId) : null;
            bool isDetailed = profile.IsDetailedLoaded && userHero != null;

            string heroName = config != null && !string.IsNullOrWhiteSpace(config.HeroName)
                ? config.HeroName
                : FormatHeroFallbackName(slot.HeroId);

            output.Add(new ArenaPlayerProfileView.FormationSlotHeroVM
            {
                SlotIndex = slotIdx,
                IsOccupied = true,
                HeroId = slot.HeroId,
                HeroName = heroName,
                Level = userHero != null ? Mathf.Max(1, userHero.Level) : 1,
                Star = userHero != null ? HeroStarConfig.ClampStar(userHero.Star) : 1,
                Quality = userHero != null ? HeroQualityConfig.ClampQuality(userHero.Quality) : 0,
                RarityLabel = config != null ? config.Rarity.ToString() : "SSR",
                AvatarSprite = config != null ? (config.AvatarImage != null ? config.AvatarImage : config.Avatar) : null,
                IsDetailed = isDetailed,
            });
        }
    }

    private ArenaPlayerProfileView.HeroInspectVM BuildHeroInspectVm(ArenaPlayerProfileData profile, string heroId)
    {
        HeroStats config = ResolveHeroStats(heroId);
        UserHeroData userHero = profile.Heroes != null ? profile.Heroes.GetHero(heroId) : null;
        bool hasDetailed = profile.IsDetailedLoaded && userHero != null;

        UserHeroData effectiveHero = userHero ?? new UserHeroData(heroId, 1, 1, 0, 0);
        int quality = HeroQualityConfig.ClampQuality(effectiveHero.Quality);
        int star = HeroStarConfig.ClampStar(effectiveHero.Star);
        int level = Mathf.Max(1, effectiveHero.Level);
        int maxLevel = HeroQualityConfig.GetMaxLevel(quality);

        string heroName = config != null && !string.IsNullOrWhiteSpace(config.HeroName)
            ? config.HeroName
            : FormatHeroFallbackName(heroId);
        HeroRole roleEnum = config != null ? config.Role : HeroRosterService.DetermineHeroRoleEnum(heroId);
        Sprite portrait = config != null
            ? (config.AvatarImage != null ? config.AvatarImage : config.FullBodyImage)
            : null;

        var equipVms = BuildEquipSlotVms(effectiveHero, profile.Equipments);

        string leftCol;
        string rightCol;
        string cpText;

        if (hasDetailed && config != null)
        {
            HeroRuntimeStats totalStats = HeroStatService.CreateRuntimeStats(config, effectiveHero, profile.Equipments);
            UserHeroData noEquipHero = new UserHeroData(effectiveHero.HeroId, level, star, 0, quality)
            {
                SkillLvs = effectiveHero.SkillLvs != null ? new List<int>(effectiveHero.SkillLvs) : new List<int> { 1, 1, 1 }
            };
            HeroRuntimeStats baseStats = HeroStatService.CreateRuntimeStats(config, noEquipHero, null);

            long heroCp = ComputeHeroCombatPower(effectiveHero, totalStats);
            cpText = $"Lực chiến: {PlayerWalletDocument.FormatCurrency(heroCp)}";

            leftCol = BuildLeftStatsText(totalStats, baseStats);
            rightCol = BuildRightStatsText(totalStats, baseStats);
        }
        else if (hasDetailed)
        {
            cpText = "Lực chiến: --";
            leftCol = "Không tìm thấy cấu hình chỉ số tướng.";
            rightCol = "";
        }
        else
        {
            cpText = "Lực chiến: Đang tải...";
            leftCol = "Đang tải chỉ số chi tiết từ máy chủ...";
            rightCol = "";
        }

        return new ArenaPlayerProfileView.HeroInspectVM
        {
            HeroId = heroId,
            HeroName = heroName,
            RoleName = roleEnum.ToDisplayName(),
            QualityName = HeroQualityConfig.GetQualityName(quality),
            QualityColor = HeroQualityConfig.GetQualityColor(quality),
            LevelText = hasDetailed ? $"Lv.{level}/{maxLevel}" : "Lv.--",
            Star = star,
            CombatPowerText = cpText,
            PortraitSprite = portrait,
            StatsLeftColumnText = leftCol,
            StatsRightColumnText = rightCol,
            EquipmentSlots = equipVms,
            HasDetailedStats = hasDetailed,
        };
    }

    private static List<ArenaPlayerProfileView.EquipSlotInspectVM> BuildEquipSlotVms(
        UserHeroData hero,
        PlayerEquipmentsDocument equipmentsDoc)
    {
        var list = new List<ArenaPlayerProfileView.EquipSlotInspectVM>(EquipSlotUtil.Count);
        for (int i = 0; i < EquipSlotUtil.All.Length; i++)
        {
            EquipSlot slot = EquipSlotUtil.All[i];
            string slotName = EquipSlotUtil.GetDisplayName(slot);
            string equipUid = hero != null ? hero.GetEquippedUid(slot) : "";
            UserEquipmentData eq = !string.IsNullOrEmpty(equipUid) && equipmentsDoc != null
                ? equipmentsDoc.GetByUid(equipUid)
                : null;

            if (eq == null)
            {
                list.Add(new ArenaPlayerProfileView.EquipSlotInspectVM
                {
                    Slot = slot,
                    SlotDisplayName = slotName,
                    HasItem = false,
                    TooltipText = $"{slotName}: Chưa trang bị.",
                });
                continue;
            }

            EquipmentDisplayData disp = EquipmentService.Instance.BuildDisplayData(eq);
            string tooltip = BuildCompactEquipmentTooltip(disp, slotName);
            list.Add(new ArenaPlayerProfileView.EquipSlotInspectVM
            {
                Slot = slot,
                SlotDisplayName = slotName,
                HasItem = true,
                Icon = disp != null ? disp.Icon : null,
                RarityColor = disp != null ? disp.RarityColor : Color.white,
                EnhanceLabel = disp != null && disp.EnhanceLevel > 0 ? $"+{disp.EnhanceLevel}" : "",
                TooltipText = tooltip,
                DisplayData = disp,
            });
        }
        return list;
    }

    private static string BuildCompactEquipmentTooltip(EquipmentDisplayData disp, string slotName)
    {
        if (disp == null) return $"{slotName}: Chưa trang bị.";

        var sb = new StringBuilder(160);
        string colorHex = ColorUtility.ToHtmlStringRGB(disp.RarityColor);
        sb.Append($"<color=#{colorHex}><b>{disp.Name}</b></color> ({disp.RarityName} +{disp.EnhanceLevel})  •  ");

        if (disp.IsDynamic && disp.MainStat != null)
        {
            var mainType = disp.MainStat.TypeEnum;
            sb.Append($"<color=#FFD166>Chính: {EquipStatUtil.GetDisplayName(mainType)} {EquipStatUtil.FormatValue(mainType, disp.MainStatEffectiveValue)}</color>");
            if (disp.SubStats != null && disp.SubStats.Count > 0)
            {
                sb.Append("  |  Phụ: ");
                for (int i = 0; i < disp.SubStats.Count; i++)
                {
                    var sub = disp.SubStats[i];
                    if (sub == null) continue;
                    if (i > 0) sb.Append(", ");
                    var st = sub.TypeEnum;
                    sb.Append($"{EquipStatUtil.GetDisplayName(st)} {EquipStatUtil.FormatValue(st, sub.Value)}");
                }
            }
        }
        else
        {
            sb.Append(disp.FormatStatsSummary());
        }

        return sb.ToString();
    }

    private static string BuildLeftStatsText(HeroRuntimeStats total, HeroRuntimeStats baseStats)
    {
        var sb = new StringBuilder(160);
        AppendIntStat(sb, "Sinh lực (HP)", total.MaxHp, baseStats.MaxHp);
        AppendIntStat(sb, "Tấn công (ATK)", total.Atk, baseStats.Atk);
        AppendIntStat(sb, "Phòng thủ (DEF)", total.Def, baseStats.Def);
        AppendFloatStat(sb, "Tốc độ (SPD)", total.Speed, baseStats.Speed, "", false);
        return sb.ToString().TrimEnd();
    }

    private static string BuildRightStatsText(HeroRuntimeStats total, HeroRuntimeStats baseStats)
    {
        var sb = new StringBuilder(160);
        AppendFloatStat(sb, "Bạo kích", total.CritRate, baseStats.CritRate, "%", true);
        AppendFloatStat(sb, "ST Bạo kích", total.CritDamage, baseStats.CritDamage, "%", true);
        AppendFloatStat(sb, "Né tránh", total.DodgeRate, baseStats.DodgeRate, "%", true);
        AppendFloatStat(sb, "Đỡ đòn", total.ParryRate, baseStats.ParryRate, "%", false);
        return sb.ToString().TrimEnd();
    }

    private static void AppendIntStat(StringBuilder sb, string label, float totalVal, float baseVal)
    {
        int t = Mathf.RoundToInt(totalVal);
        int b = Mathf.RoundToInt(baseVal);
        int diff = t - b;
        string diffTag = diff > 0 ? $" <color=#6BFF8D>(+{diff:N0})</color>" : "";
        sb.AppendLine($"<b>{label}:</b> {t:N0}{diffTag}");
    }

    private static void AppendFloatStat(StringBuilder sb, string label, float totalVal, float baseVal, string unit, bool addNewLine)
    {
        float diff = totalVal - baseVal;
        string diffTag = diff > 0.005f ? $" <color=#6BFF8D>(+{diff:0.##}{unit})</color>" : "";
        string line = $"<b>{label}:</b> {totalVal:0.##}{unit}{diffTag}";
        if (addNewLine) sb.AppendLine(line);
        else sb.Append(line);
    }

    private static long ComputeHeroCombatPower(UserHeroData hero, HeroRuntimeStats stats)
    {
        if (PlayerDataManager.Instance != null)
        {
            return PlayerDataManager.Instance.CalculateHeroCombatPower(
                hero,
                stats.MaxHp,
                stats.Atk,
                stats.Def,
                stats.Speed,
                stats.CritRate,
                stats.CritDamage);
        }

        int starBonus = hero.Star * 500;
        int skillSum = 0;
        if (hero.SkillLvs != null)
        {
            for (int i = 0; i < hero.SkillLvs.Count; i++) skillSum += hero.SkillLvs[i];
        }
        float critDmgBonus = Mathf.Max(0f, stats.CritDamage - 100f) * 15f;
        float baseCp = (stats.MaxHp * 0.2f) + (stats.Atk * 5f) + (stats.Def * 3f) +
                       (stats.Speed * 15f) + (stats.CritRate * 25f) + critDmgBonus;
        return (long)Math.Round(baseCp + starBonus + skillSum * 200);
    }

    private static int PickInitialSlotIndex(ArenaPlayerProfileData profile)
    {
        if (profile == null || profile.ArenaTeam == null || profile.ArenaTeam.Count == 0) return -1;

        if (!string.IsNullOrWhiteSpace(profile.AvatarHeroId))
        {
            for (int i = 0; i < profile.ArenaTeam.Count; i++)
            {
                var s = profile.ArenaTeam[i];
                if (s != null && string.Equals(s.HeroId, profile.AvatarHeroId, StringComparison.OrdinalIgnoreCase))
                {
                    return s.SlotIndex;
                }
            }
        }

        for (int i = 0; i < profile.ArenaTeam.Count; i++)
        {
            var s = profile.ArenaTeam[i];
            if (s != null && !string.IsNullOrWhiteSpace(s.HeroId))
            {
                return s.SlotIndex;
            }
        }

        return -1;
    }

    private static bool IsSlotOccupied(ArenaPlayerProfileData profile, int slotIndex)
    {
        return FindSlot(profile, slotIndex) != null;
    }

    private static FormationSlotData FindSlot(ArenaPlayerProfileData profile, int slotIndex)
    {
        if (profile == null || profile.ArenaTeam == null || slotIndex < 0 || slotIndex > 8) return null;
        for (int i = 0; i < profile.ArenaTeam.Count; i++)
        {
            var s = profile.ArenaTeam[i];
            if (s != null && s.SlotIndex == slotIndex && !string.IsNullOrWhiteSpace(s.HeroId))
            {
                return s;
            }
        }
        return null;
    }

    private static HeroStats ResolveHeroStats(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return null;
        string trimmed = heroId.Trim();

        if (PlayerDataManager.Instance != null)
        {
            HeroStats s = PlayerDataManager.Instance.ResolveHeroStats(trimmed);
            if (s != null) return s;
        }
        if (SystemConfigManager.Instance != null)
        {
            HeroStats s = SystemConfigManager.Instance.GetHeroStats(trimmed);
            if (s != null) return s;
        }
        return null;
    }

    private static Sprite ResolveHeroAvatar(string heroId)
    {
        string targetId = string.IsNullOrWhiteSpace(heroId) ? "hero_hitomi" : heroId.Trim();
        HeroStats stats = ResolveHeroStats(targetId);
        return stats != null ? (stats.AvatarImage != null ? stats.AvatarImage : stats.Avatar) : null;
    }

    private static string FormatHeroFallbackName(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return "Valkyrie";
        string clean = heroId.Replace("hero_", "").Replace("_", " ").Trim();
        if (clean.Length == 0) return "Valkyrie";
        return char.ToUpper(clean[0]) + clean.Substring(1);
    }
}
