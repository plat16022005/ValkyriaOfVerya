using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối toàn bộ nghiệp vụ Nâng Cấp Tướng (PanelLevelUpHero) theo chuẩn MVC 5 lớp:
/// - Lắng nghe sự kiện thao tác người dùng từ <see cref="HeroLevelUpView"/> (chọn thẻ EXP, bấm xác nhận nâng cấp Cấp độ / Phẩm chất / Cấp sao, chuyển tab).
/// - Giao tiếp với <see cref="InventoryService"/>, <see cref="HeroRosterService"/>, <see cref="PlayerDataManager"/> và <see cref="SystemConfigManager"/>.
/// - Tính toán mô phỏng cấp độ (Simulation Preview), nguyên liệu thăng phẩm/thăng sao, kỹ năng và hồ sơ nhân vật, sau đó đẩy dữ liệu sạch xuống <see cref="HeroLevelUpView"/> để hiển thị.
/// </summary>
public class HeroLevelUpController : MonoBehaviour
{
    [Tooltip("View hiển thị giao diện nâng cấp tướng trên PanelLevelUpHero (để trống sẽ tự tìm trên cùng GameObject).")]
    [SerializeField] private HeroLevelUpView view;

    private void Awake()
    {
        EnsureView();
        BindViewEvents();
    }

    private void OnEnable()
    {
        EnsureView();
        BindViewEvents();
        SubscribeServiceEvents();
        RefreshAllViewStates(resetScroll: false);
    }

    private void OnDisable()
    {
        UnsubscribeServiceEvents();
    }

    private void OnDestroy()
    {
        UnsubscribeServiceEvents();
        UnbindViewEvents();
    }

    private void EnsureView()
    {
        if (view == null)
        {
            view = GetComponent<HeroLevelUpView>() ?? gameObject.AddComponent<HeroLevelUpView>();
        }
        view.AutoFindReferences();
    }

    private void BindViewEvents()
    {
        if (view == null) return;

        UnbindViewEvents();

        view.OnRefreshDataRequested += HandleRefreshDataRequested;
        view.OnConfirmExpUpgradeRequested += HandleConfirmExpUpgradeRequested;
        view.OnConfirmQualityPromoteRequested += HandleConfirmQualityPromoteRequested;
        view.OnConfirmStarPromoteRequested += HandleConfirmStarPromoteRequested;
    }

    private void UnbindViewEvents()
    {
        if (view == null) return;

        view.OnRefreshDataRequested -= HandleRefreshDataRequested;
        view.OnConfirmExpUpgradeRequested -= HandleConfirmExpUpgradeRequested;
        view.OnConfirmQualityPromoteRequested -= HandleConfirmQualityPromoteRequested;
        view.OnConfirmStarPromoteRequested -= HandleConfirmStarPromoteRequested;
    }

    private void SubscribeServiceEvents()
    {
        if (InventoryService.Instance != null)
        {
            InventoryService.Instance.OnInventoryChanged -= HandleInventoryChanged;
            InventoryService.Instance.OnInventoryChanged += HandleInventoryChanged;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated += HandleHeroesUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated -= HandlePlayerInventoryUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated += HandlePlayerInventoryUpdated;
        }

        if (SystemConfigManager.HasInstance)
        {
            SystemConfigManager.Instance.OnSkillConfigsLoaded -= HandleSkillConfigsLoaded;
            SystemConfigManager.Instance.OnSkillConfigsLoaded += HandleSkillConfigsLoaded;
            SystemConfigManager.Instance.OnConfigsLoaded -= HandleSkillConfigsLoaded;
            SystemConfigManager.Instance.OnConfigsLoaded += HandleSkillConfigsLoaded;
        }
    }

    private void UnsubscribeServiceEvents()
    {
        if (InventoryService.Instance != null)
        {
            InventoryService.Instance.OnInventoryChanged -= HandleInventoryChanged;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated -= HandlePlayerInventoryUpdated;
        }

        if (SystemConfigManager.HasInstance)
        {
            SystemConfigManager.Instance.OnSkillConfigsLoaded -= HandleSkillConfigsLoaded;
            SystemConfigManager.Instance.OnConfigsLoaded -= HandleSkillConfigsLoaded;
        }
    }

    private void HandleInventoryChanged()
    {
        if (view != null && !view.IsUpgrading)
        {
            RefreshExpState();
            RefreshQualityState();
            RefreshStarState();
        }
    }

    private void HandlePlayerInventoryUpdated(PlayerInventoryDocument _)
    {
        if (view != null && !view.IsUpgrading)
        {
            RefreshAllViewStates(resetScroll: false);
        }
    }

    private void HandleHeroesUpdated(PlayerHeroesDocument heroesDoc)
    {
        if (view == null || view.CurrentHeroData == null || heroesDoc == null) return;
        var heroData = view.CurrentHeroData;
        var entry = heroesDoc.GetHero(heroData.HeroId);
        if (entry != null)
        {
            heroData.PlayerEntry = entry;
            heroData.Level = entry.Level;
            heroData.Star = Mathf.Max(1, entry.Star);
            heroData.Quality = HeroQualityConfig.ClampQuality(entry.Quality);
        }

        if (!view.IsUpgrading)
        {
            view.RefreshQualityFrameColor();
            RefreshAllViewStates(resetScroll: false);
        }
    }

    private void HandleSkillConfigsLoaded()
    {
        if (view != null && !view.IsUpgrading)
        {
            RefreshSkillState(resetScroll: false);
            RefreshInformationState(resetScroll: false);
        }
    }

    private void HandleRefreshDataRequested(bool resetScroll)
    {
        RefreshAllViewStates(resetScroll);
    }

    public void RefreshAllViewStates(bool resetScroll = false)
    {
        if (view == null || view.CurrentHeroData == null) return;

        RefreshExpState();
        RefreshQualityState();
        RefreshStarState();
        RefreshSkillState(resetScroll);
        RefreshInformationState(resetScroll);
    }

    // ── 1. Tab Cấp độ (EXP & Simulation) ─────────────────────────────────────

    public void RefreshExpState()
    {
        if (view == null || view.CurrentHeroData == null) return;
        var heroData = view.CurrentHeroData;

        int exp1Owned = InventoryService.Instance != null ? InventoryService.Instance.GetItemCount("item_01") : 0;
        int exp2Owned = InventoryService.Instance != null ? InventoryService.Instance.GetItemCount("item_02") : 0;
        int exp3Owned = InventoryService.Instance != null ? InventoryService.Instance.GetItemCount("item_03") : 0;

        int curLevel = heroData.PlayerEntry != null ? heroData.PlayerEntry.Level : heroData.Level;
        int curExp = heroData.PlayerEntry != null ? heroData.PlayerEntry.Exp : 0;
        int targetLevel = curLevel;
        int targetExp = curExp;
        int targetMaxExp = Mathf.Max(500, curLevel * 1000);

        var pending = view.GetPendingSelectedItemsSnapshot();
        int totalSelected = 0;
        foreach (var c in pending.Values) totalSelected += c;

        if (totalSelected > 0 && InventoryService.Instance != null)
        {
            InventoryService.Instance.SimulateLevelUp(
                heroData.HeroId,
                pending,
                out targetLevel,
                out targetExp,
                out targetMaxExp);
        }

        view.RenderExpState(exp1Owned, exp2Owned, exp3Owned, targetLevel, targetExp, targetMaxExp);
    }

    private void HandleConfirmExpUpgradeRequested(string heroId, Dictionary<string, int> itemsToUse)
    {
        if (view == null || string.IsNullOrEmpty(heroId) || itemsToUse == null || itemsToUse.Count == 0)
        {
            return;
        }

        InventoryService.Instance.UseHeroExpBatch(heroId, itemsToUse, (success, result, message) =>
        {
            if (view == null) return;
            if (success && result != null)
            {
                Debug.Log($"<color=green><b>[HeroLevelUpController] {message} -> Bắt đầu hiệu ứng thanh EXP!</b></color>");
                view.PlayExpUpgradeSuccess(result);
            }
            else
            {
                Debug.LogError($"[HeroLevelUpController] Nâng cấp thất bại: {message}");
                view.HandleExpUpgradeFailed();
                RefreshExpState();
            }
        });
    }

    // ── 2. Tab Phẩm chất (Quality Promotion) ─────────────────────────────────

    public void RefreshQualityState()
    {
        if (view == null || view.CurrentHeroData == null) return;
        var heroData = view.CurrentHeroData;

        int quality = heroData.PlayerEntry != null
            ? HeroQualityConfig.ClampQuality(heroData.PlayerEntry.Quality)
            : HeroQualityConfig.ClampQuality(heroData.Quality);

        int ownedCores = InventoryService.Instance != null
            ? InventoryService.Instance.GetItemCount(HeroQualityConfig.QUALITY_CORE_ITEM_ID)
            : 0;
        ItemConfigSO coreConfig = ItemDatabaseSO.Instance != null
            ? ItemDatabaseSO.Instance.GetItem(HeroQualityConfig.QUALITY_CORE_ITEM_ID)
            : null;
        Sprite icon = coreConfig != null ? coreConfig.Icon : null;
        bool isMaxed = quality >= HeroQualityConfig.MAX_QUALITY;
        int requiredCores = isMaxed ? 0 : HeroQualityConfig.GetCoreCostToNext(quality);

        view.RenderQualityState(icon, ownedCores, requiredCores, isMaxed);
    }

    private void HandleConfirmQualityPromoteRequested(string heroId)
    {
        if (view == null || view.CurrentHeroData == null || string.IsNullOrEmpty(heroId)) return;
        var heroData = view.CurrentHeroData;

        int quality = heroData.PlayerEntry != null
            ? HeroQualityConfig.ClampQuality(heroData.PlayerEntry.Quality)
            : HeroQualityConfig.ClampQuality(heroData.Quality);

        if (quality >= HeroQualityConfig.MAX_QUALITY)
        {
            view.HandlePromoteComplete();
            RefreshQualityState();
            return;
        }

        int required = HeroQualityConfig.GetCoreCostToNext(quality);
        int owned = InventoryService.Instance != null
            ? InventoryService.Instance.GetItemCount(HeroQualityConfig.QUALITY_CORE_ITEM_ID)
            : 0;
        if (owned < required)
        {
            Debug.LogWarning($"[HeroLevelUpController] Không đủ Lõi thăng hoa ({owned}/{required}).");
            view.HandlePromoteComplete();
            RefreshQualityState();
            return;
        }

        InventoryService.Instance.PromoteHeroQuality(heroId, (success, result, message) =>
        {
            if (view == null) return;
            if (success && result != null)
            {
                view.ApplyQualityPromoteSuccess(result);
            }
            else
            {
                Debug.LogError($"[HeroLevelUpController] Tăng phẩm thất bại: {message}");
                view.HandlePromoteComplete();
            }
            RefreshAllViewStates(resetScroll: false);
        });
    }

    // ── 3. Tab Cấp sao (Star Promotion) ──────────────────────────────────────

    public void RefreshStarState()
    {
        if (view == null || view.CurrentHeroData == null) return;
        var heroData = view.CurrentHeroData;

        int star = heroData.PlayerEntry != null
            ? HeroStarConfig.ClampStar(heroData.PlayerEntry.Star)
            : HeroStarConfig.ClampStar(heroData.Star);

        HeroStats baseConfig = ResolveHeroStats(heroData);
        ItemConfigSO shardConfig = HeroStarConfig.FindShardConfigForHero(heroData.HeroId);
        string shardItemId = HeroStarConfig.ResolveShardItemId(heroData.HeroId, shardConfig);
        int ownedShards = (!string.IsNullOrEmpty(shardItemId) && InventoryService.Instance != null)
            ? InventoryService.Instance.GetItemCount(shardItemId)
            : 0;
        Sprite icon = (shardConfig != null && shardConfig.Icon != null)
            ? shardConfig.Icon
            : heroData.Avatar;

        bool isMaxed = star >= HeroStarConfig.MAX_STAR;
        int requiredShards = isMaxed
            ? 0
            : HeroStarConfig.GetShardCostToNext(star, baseConfig, shardConfig);

        view.RenderStarState(icon, ownedShards, requiredShards, isMaxed);
    }

    private void HandleConfirmStarPromoteRequested(string heroId)
    {
        if (view == null || view.CurrentHeroData == null || string.IsNullOrEmpty(heroId)) return;
        var heroData = view.CurrentHeroData;

        int star = heroData.PlayerEntry != null
            ? HeroStarConfig.ClampStar(heroData.PlayerEntry.Star)
            : HeroStarConfig.ClampStar(heroData.Star);

        if (star >= HeroStarConfig.MAX_STAR)
        {
            view.HandlePromoteComplete();
            RefreshStarState();
            return;
        }

        HeroStats baseConfig = ResolveHeroStats(heroData);
        ItemConfigSO shardConfig = HeroStarConfig.FindShardConfigForHero(heroData.HeroId);
        string shardItemId = HeroStarConfig.ResolveShardItemId(heroData.HeroId, shardConfig);
        int required = HeroStarConfig.GetShardCostToNext(star, baseConfig, shardConfig);
        int owned = (!string.IsNullOrEmpty(shardItemId) && InventoryService.Instance != null)
            ? InventoryService.Instance.GetItemCount(shardItemId)
            : 0;

        if (owned < required)
        {
            Debug.LogWarning($"[HeroLevelUpController] Không đủ Mảnh Tướng ({owned}/{required}).");
            view.HandlePromoteComplete();
            RefreshStarState();
            return;
        }

        InventoryService.Instance.PromoteHeroStar(heroId, (success, result, message) =>
        {
            if (view == null) return;
            if (success && result != null)
            {
                view.ApplyStarPromoteSuccess(result);
            }
            else
            {
                Debug.LogError($"[HeroLevelUpController] Tăng sao thất bại: {message}");
                view.HandlePromoteComplete();
            }
            RefreshAllViewStates(resetScroll: false);
        });
    }

    // ── 4. Tab Kỹ năng (Skill) & 5. Tab Thông tin (Information) ─────────────

    public void RefreshSkillState(bool resetScroll = false)
    {
        if (view == null || view.CurrentHeroData == null) return;
        var heroData = view.CurrentHeroData;

        if (SystemConfigManager.HasInstance)
        {
            SystemConfigManager.Instance.EnsureHeroProfileLoaded(heroData.HeroId);
        }

        HeroSkillConfig skillConfig = ResolveHeroSkillConfig(heroData);
        HeroSkillConfigData remoteProfileInfo = SystemConfigManager.HasInstance
            ? SystemConfigManager.Instance.GetRawHeroSkillConfig(heroData.HeroId)
            : null;

        view.RenderSkillState(skillConfig, remoteProfileInfo, resetScroll);
    }

    public void RefreshInformationState(bool resetScroll = false)
    {
        if (view == null || view.CurrentHeroData == null) return;
        var heroData = view.CurrentHeroData;

        if (SystemConfigManager.HasInstance)
        {
            SystemConfigManager.Instance.EnsureHeroProfileLoaded(heroData.HeroId);
        }

        HeroSkillConfigData remoteProfile = SystemConfigManager.HasInstance
            ? SystemConfigManager.Instance.GetRawHeroSkillConfig(heroData.HeroId)
            : null;

        string formattedInfo = BuildHeroInformationText(heroData, remoteProfile);
        view.RenderInformationState(formattedInfo, resetScroll);
    }

    private HeroSkillConfig ResolveHeroSkillConfig(HeroDisplayData data)
    {
        if (data == null) return null;
        string heroId = data.HeroId;

        if (!string.IsNullOrEmpty(heroId) && SystemConfigManager.HasInstance)
        {
            var syncedSkill = SystemConfigManager.Instance.GetHeroSkillConfig(heroId);
            if (syncedSkill != null) return syncedSkill;
        }

        if (data.ConfigStats != null && data.ConfigStats.HeroSkillConfig != null)
        {
            return data.ConfigStats.HeroSkillConfig;
        }

        if (string.IsNullOrEmpty(heroId)) return null;

        if (PlayerDataManager.Instance != null)
        {
            var resolvedStats = PlayerDataManager.Instance.ResolveHeroStats(heroId);
            if (resolvedStats != null && resolvedStats.HeroSkillConfig != null)
            {
                return resolvedStats.HeroSkillConfig;
            }
        }

        string cleanName = heroId.Replace("hero_", "").Trim();
        if (string.IsNullOrEmpty(cleanName)) return null;
        string capName = char.ToUpper(cleanName[0]) + cleanName.Substring(1);

        var resSkill = Resources.Load<HeroSkillConfig>($"Skill/{capName}Skill")
                    ?? Resources.Load<HeroSkillConfig>($"Skill/{cleanName}Skill");
        if (resSkill != null) return resSkill;

#if UNITY_EDITOR
        var editorSkill = UnityEditor.AssetDatabase.LoadAssetAtPath<HeroSkillConfig>($"Assets/DataObject/Skill/{capName}Skill.asset")
                       ?? UnityEditor.AssetDatabase.LoadAssetAtPath<HeroSkillConfig>($"Assets/DataObject/Skill/{cleanName}Skill.asset");
        if (editorSkill != null) return editorSkill;
#endif

        return null;
    }

    private HeroStats ResolveHeroStats(HeroDisplayData data)
    {
        if (data == null) return null;
        if (data.ConfigStats != null) return data.ConfigStats;

        string heroId = data.HeroId;
        if (string.IsNullOrEmpty(heroId)) return null;

        if (PlayerDataManager.Instance != null)
        {
            var resolved = PlayerDataManager.Instance.ResolveHeroStats(heroId);
            if (resolved != null) return resolved;
        }

        if (SystemConfigManager.HasInstance)
        {
            var cached = SystemConfigManager.Instance.GetHeroStats(heroId);
            if (cached != null) return cached;
        }

        string cleanName = heroId.Replace("hero_", "").Trim();
        if (string.IsNullOrEmpty(cleanName)) return null;
        return Resources.Load<HeroStats>($"Hero/{cleanName}") ?? Resources.Load<HeroStats>($"Hero/{heroId}");
    }

    private string BuildHeroInformationText(HeroDisplayData data, HeroSkillConfigData remoteProfile)
    {
        int level = data.PlayerEntry != null ? Mathf.Max(1, data.PlayerEntry.Level) : Mathf.Max(1, data.Level);
        int star = data.PlayerEntry != null ? HeroStarConfig.ClampStar(data.PlayerEntry.Star) : HeroStarConfig.ClampStar(data.Star);
        int quality = data.PlayerEntry != null ? HeroQualityConfig.ClampQuality(data.PlayerEntry.Quality) : HeroQualityConfig.ClampQuality(data.Quality);
        int maxLevel = HeroQualityConfig.GetMaxLevel(quality);
        string qualityName = HeroQualityConfig.GetQualityName(quality);

        HeroStats baseStats = ResolveHeroStats(data);
        HeroRuntimeStats runtime = null;
        if (baseStats != null)
        {
            UserHeroData effectiveEntry = data.PlayerEntry ?? new UserHeroData(data.HeroId, level, star, 0, quality);
            runtime = HeroStatService.CreateRuntimeStats(baseStats, effectiveEntry);
        }

        long combatPower = data.CombatPower;
        if (PlayerDataManager.Instance != null && data.PlayerEntry != null)
        {
            combatPower = PlayerDataManager.Instance.GetHeroCombatPower(data.HeroId);
        }
        else if (runtime != null)
        {
            combatPower = (long)(runtime.MaxHp * 0.2f + runtime.Atk * 5f + runtime.Def * 3f + runtime.Speed * 15f);
        }

        var sb = new StringBuilder(512);

        sb.AppendLine("<color=#FFD76A><b>THÔNG TIN CHIẾN BINH</b></color>");
        if (remoteProfile != null && !string.IsNullOrWhiteSpace(remoteProfile.Title))
        {
            sb.AppendLine($"<b>Danh hiệu:</b> {remoteProfile.Title.Trim()}");
        }
        sb.AppendLine($"<b>Chức nghiệp:</b> {data.Role}   |   <b>Độ hiếm:</b> {data.Rarity}");
        sb.AppendLine($"<b>Cấp độ:</b> Lv.{level}/{maxLevel}   |   <b>Phẩm chất:</b> {qualityName}   |   <b>Sao:</b> {star}/5");
        sb.AppendLine($"<b>Lực chiến:</b> <color=#FFD76A>{combatPower:N0}</color>");
        sb.AppendLine();

        sb.AppendLine("<color=#FFD76A><b>HỒ SƠ NHÂN VẬT</b></color>");
        string birthday = FormatProfileField(remoteProfile != null ? remoteProfile.Birthday : null);
        string height = FormatProfileField(remoteProfile != null ? remoteProfile.GetFormattedHeight() : null);
        string weight = FormatProfileField(remoteProfile != null ? remoteProfile.GetFormattedWeight() : null);
        string releaseVer = FormatProfileField(remoteProfile != null ? remoteProfile.ReleaseVersion : null);
        string status = remoteProfile != null && !string.IsNullOrWhiteSpace(remoteProfile.Status) ? remoteProfile.Status.Trim() : "";

        sb.AppendLine($"<b>Ngày sinh:</b> {birthday}");
        sb.AppendLine($"<b>Chiều cao:</b> {height}   |   <b>Cân nặng:</b> {weight}");
        if (!string.IsNullOrEmpty(status))
        {
            sb.AppendLine($"<b>Phiên bản:</b> {releaseVer}   |   <b>Trạng thái:</b> {status}");
        }
        else
        {
            sb.AppendLine($"<b>Phiên bản:</b> {releaseVer}");
        }

        if (remoteProfile != null && !string.IsNullOrWhiteSpace(remoteProfile.Quote))
        {
            sb.AppendLine($"<b>Châm ngôn:</b> <i>\"{remoteProfile.Quote.Trim()}\"</i>");
        }

        string lore = remoteProfile != null && !string.IsNullOrWhiteSpace(remoteProfile.Lore)
            ? remoteProfile.Lore.Trim()
            : "Chưa cập nhật tiểu sử nhân vật.";
        sb.AppendLine($"<b>Tiểu sử:</b> {lore}");

        if (runtime != null && baseStats != null)
        {
            sb.AppendLine();
            sb.AppendLine("<color=#FFD76A><b>CHỈ SỐ CHIẾN ĐẤU</b></color>");
            sb.AppendLine($"<b>Sinh lực (HP):</b> {Mathf.RoundToInt(runtime.MaxHp):N0}  <color=#B8C4D0>(Gốc: {baseStats.BaseHp:N0}, +{baseStats.HpGrowthPerLevel:0.#}/cấp)</color>");
            sb.AppendLine($"<b>Tấn công (ATK):</b> {Mathf.RoundToInt(runtime.Atk):N0}  <color=#B8C4D0>(Gốc: {baseStats.BaseAtk:N0}, +{baseStats.AtkGrowthPerLevel:0.#}/cấp)</color>");
            sb.AppendLine($"<b>Phòng thủ (DEF):</b> {Mathf.RoundToInt(runtime.Def):N0}  <color=#B8C4D0>(Gốc: {baseStats.BaseDef:N0}, +{baseStats.DefGrowthPerLevel:0.#}/cấp)</color>");
            sb.AppendLine($"<b>Tốc độ (SPD):</b> {runtime.Speed:0.#}   |   <b>Nộ tối đa:</b> {runtime.MaxRage:0.#}");
            sb.AppendLine($"<b>Bạo kích:</b> {runtime.CritRate:0.#}%   |   <b>ST Bạo kích:</b> {runtime.CritDamage:0.#}%");
            sb.AppendLine($"<b>Né đòn:</b> {runtime.DodgeRate:0.#}%   |   <b>Đỡ đòn:</b> {runtime.ParryRate:0.#}%");
        }

        return sb.ToString().TrimEnd();
    }

    private static string FormatProfileField(string raw)
    {
        return string.IsNullOrWhiteSpace(raw) ? "Chưa cập nhật" : raw.Trim();
    }
}
