using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối màn hình Xem Hồ Sơ Người Chơi Đầy Đủ (<c>PanelPlayerProfile</c>) trên <c>LobbyScene</c>:
/// - Hỗ trợ mở cho bất kỳ <c>userId</c> nào (hoặc chính người chơi hiện tại).
/// - Hiển thị đầy đủ 3 đội hình (Team 1/2/3), toàn bộ tướng đang sở hữu và trang bị đang mặc.
/// - Chuẩn bị sẵn API công khai (<see cref="OpenForUser"/>, <see cref="OpenForCurrentUser"/>, <see cref="OpenWithData"/>)
///   để gắn nút mở từ bất kỳ UI nào sau này.
/// </summary>
public class PlayerProfileInspectController : MonoBehaviour
{
    [SerializeField] private PlayerProfileInspectView view;

    public event Action OnClosed;

    private PlayerFullProfileData currentProfile;
    private PlayerProfileInspectView.MainTab activeMainTab = PlayerProfileInspectView.MainTab.Formations;
    private int selectedTeamIndex = 1;
    private string selectedHeroId = "";
    private EquipSlot selectedEquipSlot = EquipSlot.None;
    private int activeRequestId;

    private readonly List<PlayerProfileInspectView.FormationCellVM> formationBuffer =
        new List<PlayerProfileInspectView.FormationCellVM>(9);
    private readonly List<PlayerProfileInspectView.OwnedHeroCardVM> ownedHeroesBuffer =
        new List<PlayerProfileInspectView.OwnedHeroCardVM>(16);
    private List<PlayerProfileInspectView.EquipSlotInspectVM> currentEquipVms =
        new List<PlayerProfileInspectView.EquipSlotInspectVM>(6);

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
            view = GetComponent<PlayerProfileInspectView>() ?? gameObject.AddComponent<PlayerProfileInspectView>();
        }
        view.AutoFindReferences();
        view.BindUIEvents();
    }

    private void BindEvents()
    {
        if (view == null) return;
        UnbindEvents();

        view.OnCloseClicked += HandleCloseClicked;
        view.OnMainTabSelected += HandleMainTabSelected;
        view.OnTeamTabSelected += HandleTeamTabSelected;
        view.OnFormationSlotClicked += HandleFormationSlotClicked;
        view.OnOwnedHeroClicked += HandleOwnedHeroClicked;
        view.OnEquipmentSlotClicked += HandleEquipmentSlotClicked;
    }

    private void UnbindEvents()
    {
        if (view == null) return;

        view.OnCloseClicked -= HandleCloseClicked;
        view.OnMainTabSelected -= HandleMainTabSelected;
        view.OnTeamTabSelected -= HandleTeamTabSelected;
        view.OnFormationSlotClicked -= HandleFormationSlotClicked;
        view.OnOwnedHeroClicked -= HandleOwnedHeroClicked;
        view.OnEquipmentSlotClicked -= HandleEquipmentSlotClicked;
    }

    public void OpenForCurrentUser()
    {
        string uid = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.CurrentUserId : "";
        string name = PlayerDataManager.Instance?.Profile?.InGameName;
        OpenForUser(uid, name);
    }

    public void OpenForUser(string targetUserId, string previewName = null)
    {
        EnsureView();
        BindEvents();

        activeRequestId++;
        int reqId = activeRequestId;

        activeMainTab = PlayerProfileInspectView.MainTab.Formations;
        selectedTeamIndex = 1;
        selectedHeroId = "";
        selectedEquipSlot = EquipSlot.None;

        currentProfile = PlayerFullProfileData.CreatePlaceholder(targetUserId, previewName, false);
        view.Show();
        view.HideEquipmentTooltipPopup();
        view.SetStatusBadge(true, "Đang tải hồ sơ...");
        RenderAll();

        PlayerProfileInspectService.Instance.GetFullPlayerProfile(
            targetUserId,
            onSuccess: loaded =>
            {
                if (reqId != activeRequestId || this == null || view == null || !gameObject.activeInHierarchy)
                {
                    return;
                }
                if (loaded != null)
                {
                    ApplyLoadedProfile(loaded);
                }
                view.SetStatusBadge(false);
                RenderAll();
            },
            onFailure: err =>
            {
                if (reqId != activeRequestId || this == null || view == null || !gameObject.activeInHierarchy)
                {
                    return;
                }
                Debug.LogWarning($"⚠️ [PlayerProfileInspectController] Lỗi tải hồ sơ: {err}");
                view.SetStatusBadge(true, "Không tải được dữ liệu");
            });
    }

    public void OpenWithData(PlayerFullProfileData profile)
    {
        if (profile == null) return;

        EnsureView();
        BindEvents();

        activeRequestId++;
        activeMainTab = PlayerProfileInspectView.MainTab.Formations;
        ApplyLoadedProfile(profile);
        view.Show();
        view.HideEquipmentTooltipPopup();
        view.SetStatusBadge(false);
        RenderAll();
    }

    public void ClosePanel()
    {
        activeRequestId++;
        currentProfile = null;
        selectedHeroId = "";
        selectedEquipSlot = EquipSlot.None;
        view?.Hide();
    }

    private void ApplyLoadedProfile(PlayerFullProfileData loaded)
    {
        currentProfile = loaded;
        selectedTeamIndex = PlayerFormationDocument.ClampTeamIndex(loaded.ActiveTeamIndex);
        selectedEquipSlot = EquipSlot.None;
        selectedHeroId = PickInitialHeroId(loaded, selectedTeamIndex);
    }

    private void HandleCloseClicked()
    {
        ClosePanel();
        OnClosed?.Invoke();
    }

    private void HandleMainTabSelected(PlayerProfileInspectView.MainTab tab)
    {
        if (activeMainTab == tab) return;
        activeMainTab = tab;
        selectedEquipSlot = EquipSlot.None;
        view?.HideEquipmentTooltipPopup();

        if (string.IsNullOrEmpty(selectedHeroId) && currentProfile != null)
        {
            selectedHeroId = PickInitialHeroId(currentProfile, selectedTeamIndex);
        }

        RenderTabsAndContent();
    }

    private void HandleTeamTabSelected(int teamIndex)
    {
        int clamped = PlayerFormationDocument.ClampTeamIndex(teamIndex);
        if (selectedTeamIndex == clamped) return;

        selectedTeamIndex = clamped;
        selectedEquipSlot = EquipSlot.None;
        view?.HideEquipmentTooltipPopup();

        if (currentProfile != null && !IsHeroInTeam(currentProfile, selectedTeamIndex, selectedHeroId))
        {
            string firstInTeam = GetFirstHeroInTeam(currentProfile, selectedTeamIndex);
            if (!string.IsNullOrEmpty(firstInTeam))
            {
                selectedHeroId = firstInTeam;
            }
        }

        RenderTabsAndContent();
    }

    private void HandleFormationSlotClicked(int slotIndex)
    {
        if (currentProfile == null) return;
        var team = currentProfile.GetTeam(selectedTeamIndex);
        FormationSlotData clicked = null;
        for (int i = 0; i < team.Count; i++)
        {
            if (team[i] != null && team[i].SlotIndex == slotIndex)
            {
                clicked = team[i];
                break;
            }
        }
        if (clicked == null || string.IsNullOrWhiteSpace(clicked.HeroId)) return;

        selectedHeroId = clicked.HeroId;
        selectedEquipSlot = EquipSlot.None;
        view?.HideEquipmentTooltipPopup();
        RenderTabsAndContent();
    }

    private void HandleOwnedHeroClicked(string heroId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return;
        selectedHeroId = heroId.Trim();
        selectedEquipSlot = EquipSlot.None;
        view?.HideEquipmentTooltipPopup();
        RenderTabsAndContent();
    }

    private void HandleEquipmentSlotClicked(EquipSlot slot)
    {
        selectedEquipSlot = slot;
        RenderSelectedHeroDetail();
        ShowTooltipForSelectedEquipment();

        PlayerProfileInspectView.EquipSlotInspectVM matched = null;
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

    private void RenderAll()
    {
        if (view == null || currentProfile == null) return;
        view.RenderHeader(currentProfile, ResolveHeroAvatar(currentProfile.AvatarHeroId));
        RenderTabsAndContent();
    }

    private void RenderTabsAndContent()
    {
        if (view == null || currentProfile == null) return;

        int ownedCount = GetOwnedHeroCount(currentProfile);
        view.SetActiveMainTab(activeMainTab, ownedCount);

        if (activeMainTab == PlayerProfileInspectView.MainTab.Formations)
        {
            var teamSlots = currentProfile.GetTeam(selectedTeamIndex);
            long teamCp = ComputeEffectiveTeamCp(currentProfile, selectedTeamIndex, teamSlots);
            bool isMain = selectedTeamIndex == PlayerFormationDocument.ClampTeamIndex(currentProfile.ActiveTeamIndex);
            string mainTag = isMain ? " ★ (Đội chính)" : "";
            string summary = $"Đội {selectedTeamIndex}{mainTag}   •   {teamSlots.Count}/5 tướng   •   Lực chiến đội: {PlayerWalletDocument.FormatCurrency(teamCp)}";

            view.RenderTeamTabs(selectedTeamIndex, currentProfile.ActiveTeamIndex, summary);
            BuildFormationBuffer(currentProfile, teamSlots, formationBuffer);
            view.RenderFormationGrid(formationBuffer, selectedHeroId);
        }
        else
        {
            BuildOwnedHeroesBuffer(currentProfile, ownedHeroesBuffer);
            view.RenderOwnedHeroesList(ownedHeroesBuffer, selectedHeroId);
        }

        RenderSelectedHeroDetail();
    }

    private void RenderSelectedHeroDetail()
    {
        if (view == null || currentProfile == null) return;

        if (string.IsNullOrWhiteSpace(selectedHeroId))
        {
            currentEquipVms.Clear();
            view.RenderSelectedHero(null, EquipSlot.None);
            return;
        }

        var vm = BuildHeroDetailVm(currentProfile, selectedHeroId);
        currentEquipVms = vm.EquipmentSlots;
        view.RenderSelectedHero(vm, selectedEquipSlot);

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

    private void BuildFormationBuffer(
        PlayerFullProfileData profile,
        List<FormationSlotData> teamSlots,
        List<PlayerProfileInspectView.FormationCellVM> output)
    {
        output.Clear();
        for (int slotIdx = 0; slotIdx < 9; slotIdx++)
        {
            FormationSlotData match = null;
            if (teamSlots != null)
            {
                for (int j = 0; j < teamSlots.Count; j++)
                {
                    if (teamSlots[j] != null && teamSlots[j].SlotIndex == slotIdx && !string.IsNullOrWhiteSpace(teamSlots[j].HeroId))
                    {
                        match = teamSlots[j];
                        break;
                    }
                }
            }

            if (match == null)
            {
                output.Add(new PlayerProfileInspectView.FormationCellVM
                {
                    SlotIndex = slotIdx,
                    IsOccupied = false,
                });
                continue;
            }

            HeroStats config = ResolveHeroStats(match.HeroId);
            UserHeroData userHero = profile.Heroes != null ? profile.Heroes.GetHero(match.HeroId) : null;
            string heroName = config != null && !string.IsNullOrWhiteSpace(config.HeroName)
                ? config.HeroName
                : FormatHeroFallbackName(match.HeroId);

            output.Add(new PlayerProfileInspectView.FormationCellVM
            {
                SlotIndex = slotIdx,
                IsOccupied = true,
                HeroId = match.HeroId,
                HeroName = heroName,
                Level = userHero != null ? Mathf.Max(1, userHero.Level) : 1,
                Star = userHero != null ? HeroStarConfig.ClampStar(userHero.Star) : 1,
                Quality = userHero != null ? HeroQualityConfig.ClampQuality(userHero.Quality) : 0,
                RarityLabel = config != null ? config.Rarity.ToString() : "SSR",
                AvatarSprite = config != null ? (config.AvatarImage != null ? config.AvatarImage : config.Avatar) : null,
            });
        }
    }

    private void BuildOwnedHeroesBuffer(
        PlayerFullProfileData profile,
        List<PlayerProfileInspectView.OwnedHeroCardVM> output)
    {
        output.Clear();
        var dict = profile.Heroes != null ? profile.Heroes.Heroes : null;
        if (dict == null || dict.Count == 0) return;

        var sortable = new List<(PlayerProfileInspectView.OwnedHeroCardVM vm, long cp, int lv, int star)>(dict.Count);

        foreach (var kv in dict)
        {
            UserHeroData hero = kv.Value;
            if (hero == null || string.IsNullOrWhiteSpace(hero.HeroId)) continue;

            HeroStats config = ResolveHeroStats(hero.HeroId);
            long cp = ComputeSingleHeroCp(hero, config, profile.Equipments);
            string heroName = config != null && !string.IsNullOrWhiteSpace(config.HeroName)
                ? config.HeroName
                : FormatHeroFallbackName(hero.HeroId);

            var vm = new PlayerProfileInspectView.OwnedHeroCardVM
            {
                HeroId = hero.HeroId,
                HeroName = heroName,
                Level = Mathf.Max(1, hero.Level),
                Star = HeroStarConfig.ClampStar(hero.Star),
                Quality = HeroQualityConfig.ClampQuality(hero.Quality),
                RarityLabel = config != null ? config.Rarity.ToString() : "SSR",
                CombatPowerText = $"LC: {PlayerWalletDocument.FormatCurrency(cp)}",
                TeamBadgeText = BuildHeroTeamsBadge(profile, hero.HeroId),
                AvatarSprite = config != null ? (config.AvatarImage != null ? config.AvatarImage : config.Avatar) : null,
            };

            sortable.Add((vm, cp, vm.Level, vm.Star));
        }

        sortable.Sort((a, b) =>
        {
            int cmp = b.cp.CompareTo(a.cp);
            if (cmp != 0) return cmp;
            cmp = b.lv.CompareTo(a.lv);
            if (cmp != 0) return cmp;
            return b.star.CompareTo(a.star);
        });

        for (int i = 0; i < sortable.Count; i++)
        {
            output.Add(sortable[i].vm);
        }
    }

    private PlayerProfileInspectView.HeroDetailVM BuildHeroDetailVm(PlayerFullProfileData profile, string heroId)
    {
        HeroStats config = ResolveHeroStats(heroId);
        UserHeroData userHero = profile.Heroes != null ? profile.Heroes.GetHero(heroId) : null;
        UserHeroData effective = userHero ?? new UserHeroData(heroId, 1, 1, 0, 0);

        int quality = HeroQualityConfig.ClampQuality(effective.Quality);
        int star = HeroStarConfig.ClampStar(effective.Star);
        int level = Mathf.Max(1, effective.Level);
        int maxLevel = HeroQualityConfig.GetMaxLevel(quality);

        string heroName = config != null && !string.IsNullOrWhiteSpace(config.HeroName)
            ? config.HeroName
            : FormatHeroFallbackName(heroId);
        HeroRole roleEnum = config != null ? config.Role : HeroRosterService.DetermineHeroRoleEnum(heroId);
        Sprite portrait = config != null
            ? (config.AvatarImage != null ? config.AvatarImage : config.FullBodyImage)
            : null;

        var equipVms = BuildEquipSlotVms(effective, profile.Equipments);

        string leftCol;
        string rightCol;
        string cpText;

        if (config != null)
        {
            HeroRuntimeStats totalStats = HeroStatService.CreateRuntimeStats(config, effective, profile.Equipments);
            UserHeroData noEquip = new UserHeroData(effective.HeroId, level, star, 0, quality)
            {
                SkillLvs = effective.SkillLvs != null ? new List<int>(effective.SkillLvs) : new List<int> { 1, 1, 1 }
            };
            HeroRuntimeStats baseStats = HeroStatService.CreateRuntimeStats(config, noEquip, null);

            long cp = ComputeHeroCombatPower(effective, totalStats);
            cpText = $"Lực chiến: {PlayerWalletDocument.FormatCurrency(cp)}";
            leftCol = BuildLeftStatsText(totalStats, baseStats);
            rightCol = BuildRightStatsText(totalStats, baseStats);
        }
        else
        {
            cpText = "Lực chiến: --";
            leftCol = "Không tìm thấy cấu hình chỉ số tướng.";
            rightCol = "";
        }

        return new PlayerProfileInspectView.HeroDetailVM
        {
            HeroId = heroId,
            HeroName = heroName,
            RoleName = roleEnum.ToDisplayName(),
            QualityName = HeroQualityConfig.GetQualityName(quality),
            QualityColor = HeroQualityConfig.GetQualityColor(quality),
            LevelText = $"Lv.{level}/{maxLevel}",
            Star = star,
            CombatPowerText = cpText,
            PortraitSprite = portrait,
            StatsLeftText = leftCol,
            StatsRightText = rightCol,
            EquipmentSlots = equipVms,
        };
    }

    private static List<PlayerProfileInspectView.EquipSlotInspectVM> BuildEquipSlotVms(
        UserHeroData hero,
        PlayerEquipmentsDocument equipmentsDoc)
    {
        var list = new List<PlayerProfileInspectView.EquipSlotInspectVM>(EquipSlotUtil.Count);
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
                list.Add(new PlayerProfileInspectView.EquipSlotInspectVM
                {
                    Slot = slot,
                    SlotDisplayName = slotName,
                    HasItem = false,
                    TooltipText = $"{slotName}: Chưa trang bị.",
                });
                continue;
            }

            EquipmentDisplayData disp = EquipmentService.Instance.BuildDisplayData(eq);
            list.Add(new PlayerProfileInspectView.EquipSlotInspectVM
            {
                Slot = slot,
                SlotDisplayName = slotName,
                HasItem = true,
                Icon = disp != null ? disp.Icon : null,
                RarityColor = disp != null ? disp.RarityColor : Color.white,
                EnhanceLabel = disp != null && disp.EnhanceLevel > 0 ? $"+{disp.EnhanceLevel}" : "",
                TooltipText = BuildCompactEquipmentTooltip(disp, slotName),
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

    private static long ComputeEffectiveTeamCp(
        PlayerFullProfileData profile,
        int teamIndex,
        List<FormationSlotData> slots)
    {
        long cached = profile.GetTeamCombatPower(teamIndex);
        if (cached > 0) return cached;
        if (slots == null || slots.Count == 0) return 0;

        long total = 0;
        for (int i = 0; i < slots.Count; i++)
        {
            var s = slots[i];
            if (s == null || string.IsNullOrWhiteSpace(s.HeroId)) continue;
            UserHeroData hero = profile.Heroes != null ? profile.Heroes.GetHero(s.HeroId) : null;
            if (hero == null) continue;
            total += ComputeSingleHeroCp(hero, ResolveHeroStats(s.HeroId), profile.Equipments);
        }
        return total;
    }

    private static long ComputeSingleHeroCp(
        UserHeroData hero,
        HeroStats config,
        PlayerEquipmentsDocument equipments)
    {
        if (hero == null || config == null) return 0;
        HeroRuntimeStats runtime = HeroStatService.CreateRuntimeStats(config, hero, equipments);
        return ComputeHeroCombatPower(hero, runtime);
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

    private static string BuildHeroTeamsBadge(PlayerFullProfileData profile, string heroId)
    {
        if (profile == null || string.IsNullOrWhiteSpace(heroId)) return "";
        var badges = new List<string>(3);
        for (int idx = 1; idx <= 3; idx++)
        {
            if (IsHeroInTeam(profile, idx, heroId))
            {
                badges.Add($"Đ{idx}");
            }
        }
        return badges.Count > 0 ? string.Join(",", badges) : "";
    }

    private static string PickInitialHeroId(PlayerFullProfileData profile, int preferredTeamIndex)
    {
        string fromTeam = GetFirstHeroInTeam(profile, preferredTeamIndex);
        if (!string.IsNullOrEmpty(fromTeam)) return fromTeam;

        for (int idx = 1; idx <= 3; idx++)
        {
            string h = GetFirstHeroInTeam(profile, idx);
            if (!string.IsNullOrEmpty(h)) return h;
        }

        if (profile?.Heroes?.Heroes != null)
        {
            foreach (var kv in profile.Heroes.Heroes)
            {
                if (!string.IsNullOrWhiteSpace(kv.Key)) return kv.Key;
            }
        }

        return "";
    }

    private static string GetFirstHeroInTeam(PlayerFullProfileData profile, int teamIndex)
    {
        if (profile == null) return "";
        var team = profile.GetTeam(teamIndex);
        for (int i = 0; i < team.Count; i++)
        {
            if (team[i] != null && !string.IsNullOrWhiteSpace(team[i].HeroId))
            {
                return team[i].HeroId;
            }
        }
        return "";
    }

    private static bool IsHeroInTeam(PlayerFullProfileData profile, int teamIndex, string heroId)
    {
        if (profile == null || string.IsNullOrWhiteSpace(heroId)) return false;
        var team = profile.GetTeam(teamIndex);
        for (int i = 0; i < team.Count; i++)
        {
            if (team[i] != null && string.Equals(team[i].HeroId, heroId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static int GetOwnedHeroCount(PlayerFullProfileData profile)
    {
        if (profile?.Heroes?.Heroes != null && profile.Heroes.Heroes.Count > 0)
        {
            return profile.Heroes.Heroes.Count;
        }
        return Mathf.Max(0, profile != null ? profile.OwnedHeroCount : 0);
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
