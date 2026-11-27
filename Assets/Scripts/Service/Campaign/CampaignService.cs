using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// [Service] Tầng nghiệp vụ xử lý toàn bộ logic Chiến dịch / Cốt truyện (Campaign):
/// - Đọc cấu hình Chương, Ải, Đội hình Quái, Phần thưởng và Rương mốc sao từ <see cref="CampaignDatabaseSO"/>.
/// - Kiểm tra điều kiện mở khóa Chương / Ải, tính tổng sao đạt được và trạng thái Rương mốc sao trên từng Server Shard.
/// - Xử lý tiêu hao 5 Năng lượng khi bấm VÀO ẢI, chuẩn bị <see cref="CampaignBattleContext"/>, chấm 1-3 Sao khi thắng trận và nhận Rương mốc sao.
/// </summary>
public class CampaignService
{
    private static CampaignService instance;
    public static CampaignService Instance => instance ?? (instance = new CampaignService());

    private readonly ICampaignRepository repository;
    private bool isBusy;

    public bool IsBusy => isBusy;

    public event Action OnCampaignStateChanged;

    public CampaignService() : this(CampaignRepository.Instance)
    {
    }

    public CampaignService(ICampaignRepository customRepository)
    {
        repository = customRepository ?? CampaignRepository.Instance;
    }

    public IReadOnlyList<CampaignChapterSO> GetChapters()
    {
        return CampaignDatabaseSO.Instance.Chapters;
    }

    public CampaignChapterSO GetChapter(int chapterNumber)
    {
        return CampaignDatabaseSO.Instance.GetChapterByNumber(chapterNumber);
    }

    public PlayerProgressDocument GetProgress()
    {
        return PlayerDataManager.Instance != null && PlayerDataManager.Instance.Progress != null
            ? PlayerDataManager.Instance.Progress
            : new PlayerProgressDocument();
    }

    public int GetStageStars(string stageId)
    {
        return GetProgress().GetStarsForStage(stageId);
    }

    public bool IsStageCleared(string stageId)
    {
        return GetStageStars(stageId) > 0;
    }

    /// <summary>
    /// Kiểm tra một ải đã được mở khóa hay chưa:
    /// - Ải đầu tiên (1-1) luôn mở khóa.
    /// - Ải đã từng vượt (StarsWon > 0) hoặc trùng với MaxStage trên Server -> Mở khóa.
    /// - Ải có ải liền trước trong danh sách thứ tự SO đã đạt ít nhất 1 Sao -> Mở khóa.
    /// </summary>
    public bool IsStageUnlocked(string stageId)
    {
        if (string.IsNullOrWhiteSpace(stageId)) return false;
        string target = CampaignDatabaseSO.NormalizeStageId(stageId);
        if (target == "1-1") return true;

        var progress = GetProgress();
        if (progress.GetStarsForStage(target) > 0) return true;

        string maxStage = CampaignDatabaseSO.NormalizeStageId(progress.MaxStage);
        if (string.Equals(target, maxStage, StringComparison.OrdinalIgnoreCase)) return true;

        var ordered = CampaignDatabaseSO.Instance.GetAllOrderedStageIds();
        int idx = ordered.FindIndex(s => string.Equals(CampaignDatabaseSO.NormalizeStageId(s), target, StringComparison.OrdinalIgnoreCase));
        if (idx <= 0) return idx == 0;

        string prevStageId = ordered[idx - 1];
        if (progress.GetStarsForStage(prevStageId) > 0) return true;

        int maxIdx = ordered.FindIndex(s => string.Equals(CampaignDatabaseSO.NormalizeStageId(s), maxStage, StringComparison.OrdinalIgnoreCase));
        return maxIdx >= idx;
    }

    /// <summary>
    /// Kiểm tra Chương đã mở khóa hay chưa (Chương 1 luôn mở; Chương N mở khi ải đầu của Chương N đã mở khóa).
    /// </summary>
    public bool IsChapterUnlocked(int chapterNumber)
    {
        if (chapterNumber <= 1) return true;
        var chapter = GetChapter(chapterNumber);
        if (chapter == null || chapter.Stages == null || chapter.Stages.Count == 0)
        {
            var prevChapter = GetChapter(chapterNumber - 1);
            if (prevChapter == null || prevChapter.Stages == null || prevChapter.Stages.Count == 0) return false;
            var lastPrevStage = prevChapter.Stages[prevChapter.Stages.Count - 1];
            return lastPrevStage != null && IsStageCleared(lastPrevStage.stageId);
        }

        var firstStage = chapter.Stages[0];
        return firstStage != null && IsStageUnlocked(firstStage.stageId);
    }

    /// <summary>
    /// Tính tổng số sao người chơi đã đạt được trong một Chương.
    /// </summary>
    public int GetChapterEarnedStars(CampaignChapterSO chapter)
    {
        if (chapter == null || chapter.Stages == null) return 0;
        int sum = 0;
        for (int i = 0; i < chapter.Stages.Count; i++)
        {
            var st = chapter.Stages[i];
            if (st != null)
            {
                sum += GetStageStars(st.stageId);
            }
        }
        return sum;
    }

    /// <summary>
    /// Tính tổng số sao người chơi đã đạt được trên toàn bộ Chiến dịch.
    /// </summary>
    public int GetTotalCampaignEarnedStars()
    {
        var progress = GetProgress();
        if (progress.StarsWon == null) return 0;
        int sum = 0;
        foreach (var kv in progress.StarsWon)
        {
            sum += Mathf.Clamp(kv.Value, 0, 3);
        }
        return sum;
    }

    public int GetHighestUnlockedChapterNumber()
    {
        var chapters = GetChapters();
        int best = 1;
        for (int i = 0; i < chapters.Count; i++)
        {
            var ch = chapters[i];
            if (ch != null && IsChapterUnlocked(ch.ChapterNumber))
            {
                best = Mathf.Max(best, ch.ChapterNumber);
            }
        }
        return best;
    }

    public CampaignStageConfig GetDefaultSelectedStage(CampaignChapterSO chapter)
    {
        if (chapter == null || chapter.Stages == null || chapter.Stages.Count == 0) return null;

        CampaignStageConfig highestUnlocked = chapter.Stages[0];
        for (int i = 0; i < chapter.Stages.Count; i++)
        {
            var st = chapter.Stages[i];
            if (st != null && IsStageUnlocked(st.stageId))
            {
                highestUnlocked = st;
            }
        }
        return highestUnlocked;
    }

    public string GetNextStageId(string currentStageId)
    {
        string clean = CampaignDatabaseSO.NormalizeStageId(currentStageId);
        var ordered = CampaignDatabaseSO.Instance.GetAllOrderedStageIds();
        int idx = ordered.FindIndex(s => string.Equals(CampaignDatabaseSO.NormalizeStageId(s), clean, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0 && idx + 1 < ordered.Count)
        {
            return CampaignDatabaseSO.NormalizeStageId(ordered[idx + 1]);
        }
        return clean;
    }

    /// <summary>
    /// Chuẩn bị danh sách hiển thị phần thưởng vượt ải cho khung chi tiết bên phải (RewardStory.prefab).
    /// </summary>
    public List<CampaignRewardDisplayItem> BuildStageRewardDisplayItems(CampaignStageConfig stage)
    {
        var result = new List<CampaignRewardDisplayItem>();
        if (stage == null || stage.rewards == null) return result;

        bool alreadyCleared = IsStageCleared(stage.stageId);
        for (int i = 0; i < stage.rewards.Count; i++)
        {
            var r = stage.rewards[i];
            if (r == null || r.quantity <= 0) continue;

            result.Add(new CampaignRewardDisplayItem
            {
                Kind = r.rewardKind,
                ItemId = r.ResolvedItemId,
                DisplayName = r.GetDisplayName(),
                Quantity = r.quantity,
                FirstClearOnly = r.firstClearOnly,
                AlreadyClaimedFirstClear = r.firstClearOnly && alreadyCleared,
                Icon = ResolveRewardIcon(r)
            });
        }

        return result;
    }

    /// <summary>
    /// Chuẩn bị danh sách Rương mốc sao của Chương theo đúng cấu hình tự do trong CampaignChapterSO.
    /// </summary>
    public List<CampaignChestDisplayItem> BuildChapterChestDisplayItems(CampaignChapterSO chapter)
    {
        var list = new List<CampaignChestDisplayItem>();
        if (chapter == null || chapter.ChestMilestones == null) return list;

        int earnedStars = GetChapterEarnedStars(chapter);
        var progress = GetProgress();

        for (int i = 0; i < chapter.ChestMilestones.Count; i++)
        {
            var chest = chapter.ChestMilestones[i];
            if (chest == null) continue;

            string chestId = chest.GetResolvedChestId(chapter.ChapterNumber, i);
            int reqStars = Mathf.Max(1, chest.requiredStars);
            bool isClaimed = progress.IsChestClaimed(chestId);

            var displayRewards = new List<CampaignRewardDisplayItem>();
            if (chest.rewards != null)
            {
                for (int rIdx = 0; rIdx < chest.rewards.Count; rIdx++)
                {
                    var r = chest.rewards[rIdx];
                    if (r == null || r.quantity <= 0) continue;

                    displayRewards.Add(new CampaignRewardDisplayItem
                    {
                        Kind = r.rewardKind,
                        ItemId = r.ResolvedItemId,
                        DisplayName = r.GetDisplayName(),
                        Quantity = r.quantity,
                        FirstClearOnly = false,
                        AlreadyClaimedFirstClear = isClaimed,
                        Icon = ResolveRewardIcon(r)
                    });
                }
            }

            int visualTier = CampaignDatabaseSO.ResolveChestVisualTierByRequiredStars(reqStars);
            Sprite resolvedChestSprite = chest.customChestSprite != null
                ? chest.customChestSprite
                : CampaignDatabaseSO.Instance.ResolveChestSpriteByTier(visualTier);

            list.Add(new CampaignChestDisplayItem
            {
                ChestId = chestId,
                ChapterNumber = chapter.ChapterNumber,
                RequiredStars = reqStars,
                CurrentChapterStars = earnedStars,
                IsUnlocked = earnedStars >= reqStars,
                IsClaimed = isClaimed,
                ChestVisualTier = visualTier,
                ChestSprite = resolvedChestSprite,
                Rewards = chest.rewards != null ? new List<CampaignRewardEntry>(chest.rewards) : new List<CampaignRewardEntry>(),
                RewardDisplayItems = displayRewards
            });
        }

        return list;
    }

    /// <summary>
    /// Tính giá trị tiến trình (0..1) của thanh Slider sao Chương sao cho khớp chính xác với vị trí của từng Rương mốc sao.
    /// </summary>
    public float CalculateChapterSliderNormalizedValue(CampaignChapterSO chapter)
    {
        if (chapter == null) return 0f;
        int earned = GetChapterEarnedStars(chapter);
        if (earned <= 0) return 0f;

        var chests = chapter.ChestMilestones;
        if (chests == null || chests.Count == 0)
        {
            return Mathf.Clamp01((float)earned / Mathf.Max(1, chapter.MaxPossibleStars));
        }

        int n = chests.Count;
        int prevMilestone = 0;
        for (int i = 0; i < n; i++)
        {
            int curMilestone = Mathf.Max(prevMilestone + 1, chests[i] != null ? chests[i].requiredStars : (i + 1) * 3);
            if (earned <= curMilestone)
            {
                float segmentProgress = (float)(earned - prevMilestone) / Mathf.Max(1, curMilestone - prevMilestone);
                return Mathf.Clamp01(((float)i + segmentProgress) / n);
            }
            prevMilestone = curMilestone;
        }

        return 1f;
    }

    public Sprite ResolveRewardIcon(CampaignRewardEntry entry)
    {
        if (entry == null) return null;
        if (entry.customIcon != null) return entry.customIcon;

        switch (entry.rewardKind)
        {
            case CampaignRewardKind.Gold:
                return MailService.Instance != null ? MailService.Instance.ResolveCurrencySprite("GOLD") : null;
            case CampaignRewardKind.Gems:
                return MailService.Instance != null ? MailService.Instance.ResolveCurrencySprite("GEMS") : null;
            case CampaignRewardKind.Energy:
                return MailService.Instance != null ? MailService.Instance.ResolveCurrencySprite("ENERGY") : null;
            case CampaignRewardKind.Item:
                if (entry.itemConfig != null && entry.itemConfig.Icon != null)
                {
                    return entry.itemConfig.Icon;
                }
                string id = entry.ResolvedItemId;
                if (!string.IsNullOrEmpty(id) && ItemDatabaseSO.Instance != null)
                {
                    var itemSo = ItemDatabaseSO.Instance.GetItem(id) ?? ItemDatabaseSO.Instance.GetLocalItemTemplate(id);
                    if (itemSo != null && itemSo.Icon != null) return itemSo.Icon;
                }
                return null;
            default:
                return null;
        }
    }

    /// <summary>
    /// Kiểm tra điều kiện vào ải, gọi Cloud Function startCampaignStage để trừ 5 Năng lượng và chuẩn bị CampaignBattleContext.
    /// </summary>
    public void EnterStageBattle(
        int chapterNumber,
        CampaignStageConfig stage,
        Action onReadyToLoadBattle,
        Action<string> onFailure)
    {
        if (isBusy)
        {
            onFailure?.Invoke("Hệ thống đang xử lý yêu cầu, vui lòng chờ giây lát.");
            return;
        }

        if (stage == null)
        {
            onFailure?.Invoke("Chưa chọn ải Chiến dịch.");
            return;
        }

        if (!IsStageUnlocked(stage.stageId))
        {
            onFailure?.Invoke($"Ải {stage.stageId} chưa được mở khóa. Hãy vượt ải trước đó trước.");
            return;
        }

        int energyCost = stage.energyCost > 0
            ? stage.energyCost
            : CampaignDatabaseSO.Instance.DefaultEnergyCostPerBattle;

        var mgr = PlayerDataManager.Instance;
        if (mgr != null && mgr.Wallet != null && mgr.Wallet.Energy < energyCost)
        {
            onFailure?.Invoke($"Không đủ Năng lượng để vào ải (Hiện có: {mgr.Wallet.Energy}, cần: {energyCost}).");
            return;
        }

        string serverId = GetCurrentServerId();
        isBusy = true;

        repository.StartCampaignStage(
            serverId,
            stage.stageId,
            energyCost,
            onSuccess: _ =>
            {
                isBusy = false;
                CampaignBattleContext.SetActiveStage(chapterNumber, stage, energyDeducted: true);
                OnCampaignStateChanged?.Invoke();
                onReadyToLoadBattle?.Invoke();
            },
            onFailure: err =>
            {
                isBusy = false;
                string friendly = NormalizeError(err);
                onFailure?.Invoke(friendly);
            });
    }

    /// <summary>
    /// Được gọi từ BattleScene khi trận đấu kết thúc:
    /// - Nếu thắng (Victory): Tính số sao (1..3) theo 3 điều kiện của ải, gọi Cloud Function claimBattleReward để lưu sao và cộng thưởng.
    /// - Nếu thua (Defeat): Ghi nhận kết quả và chuẩn bị quay về bảng Chiến dịch tại LobbyScene.
    /// </summary>
    public void HandleBattleCompleted(
        bool isVictory,
        int totalRounds,
        int fallenAlliesCount,
        Action<CampaignOperationOutcome> onCompleted)
    {
        var stage = CampaignBattleContext.ActiveStageConfig;
        string stageId = CampaignBattleContext.HasActiveCampaignStage
            ? CampaignBattleContext.ActiveStageId
            : "1-1";

        if (stage == null)
        {
            stage = CampaignDatabaseSO.Instance.FindStage(stageId, out var ownerCh);
            if (ownerCh != null)
            {
                CampaignBattleContext.SetActiveStage(ownerCh.ChapterNumber, stage, CampaignBattleContext.EnergyAlreadyDeducted);
            }
        }

        if (!isVictory)
        {
            string defeatMsg = $"Thất bại tại ải {stageId}. Hãy nâng cấp Tướng hoặc Trang bị rồi thử lại.";
            CampaignBattleContext.ClearActiveStageAndPrepareLobbyReturn(defeatMsg);
            onCompleted?.Invoke(new CampaignOperationOutcome
            {
                Success = false,
                StageId = stageId,
                StarsWon = 0,
                Message = defeatMsg
            });
            return;
        }

        int earnedStars = stage != null
            ? stage.CalculateEarnedStars(true, totalRounds, fallenAlliesCount, out _)
            : 3;

        string nextStageId = GetNextStageId(stageId);
        int energyCost = stage != null ? stage.energyCost : CampaignDatabaseSO.Instance.DefaultEnergyCostPerBattle;
        bool energyPaid = CampaignBattleContext.EnergyAlreadyDeducted;
        IReadOnlyList<CampaignRewardEntry> rewards = stage != null ? stage.rewards : null;

        repository.ClaimBattleReward(
            GetCurrentServerId(),
            stageId,
            earnedStars,
            nextStageId,
            energyCost,
            energyPaid,
            rewards,
            onSuccess: outcome =>
            {
                string rewardSummary = BuildGrantedRewardSummary(outcome?.GrantedRewards);
                string victoryMsg = string.IsNullOrWhiteSpace(rewardSummary)
                    ? $"Vượt ải {stageId} thành công ({earnedStars} Sao)!"
                    : $"Vượt ải {stageId} thành công ({earnedStars} Sao)! Nhận được: {rewardSummary}";

                CampaignBattleContext.ClearActiveStageAndPrepareLobbyReturn(victoryMsg);
                OnCampaignStateChanged?.Invoke();
                onCompleted?.Invoke(outcome);
            },
            onFailure: err =>
            {
                // Cập nhật tạm vào bộ nhớ cục bộ nếu mất kết nối tạm thời rồi vẫn cho quay về LobbyScene
                var prog = GetProgress();
                int prev = prog.GetStarsForStage(stageId);
                prog.StarsWon[CampaignDatabaseSO.NormalizeStageId(stageId)] = Mathf.Max(prev, earnedStars);
                prog.MaxStage = nextStageId;

                string fallbackMsg = $"Vượt ải {stageId} ({earnedStars} Sao).";
                CampaignBattleContext.ClearActiveStageAndPrepareLobbyReturn(fallbackMsg);
                OnCampaignStateChanged?.Invoke();
                onCompleted?.Invoke(new CampaignOperationOutcome
                {
                    Success = true,
                    StageId = stageId,
                    StarsWon = earnedStars,
                    Message = fallbackMsg
                });
            });
    }

    /// <summary>
    /// Nhận phần thưởng từ một Rương mốc sao của Chương.
    /// </summary>
    public void ClaimChapterChest(
        CampaignChapterSO chapter,
        int chestIndex,
        Action<CampaignOperationOutcome> onSuccess,
        Action<string> onFailure)
    {
        if (isBusy)
        {
            onFailure?.Invoke("Đang xử lý yêu cầu trước đó, vui lòng chờ giây lát.");
            return;
        }

        if (chapter == null || chapter.ChestMilestones == null || chestIndex < 0 || chestIndex >= chapter.ChestMilestones.Count)
        {
            onFailure?.Invoke("Cấu hình rương mốc sao không hợp lệ.");
            return;
        }

        var chest = chapter.ChestMilestones[chestIndex];
        string chestId = chest.GetResolvedChestId(chapter.ChapterNumber, chestIndex);
        var progress = GetProgress();

        if (progress.IsChestClaimed(chestId))
        {
            onFailure?.Invoke("Bạn đã nhận rương mốc sao này rồi.");
            return;
        }

        int earnedStars = GetChapterEarnedStars(chapter);
        if (earnedStars < chest.requiredStars)
        {
            onFailure?.Invoke($"Cần đạt {chest.requiredStars} Sao tại {chapter.ChapterLabel} để mở rương này (Hiện có: {earnedStars}/{chest.requiredStars} Sao). {BuildRewardEntriesPreview(chest.rewards)}");
            return;
        }

        var stageIds = new List<string>();
        if (chapter.Stages != null)
        {
            for (int i = 0; i < chapter.Stages.Count; i++)
            {
                if (chapter.Stages[i] != null && !string.IsNullOrWhiteSpace(chapter.Stages[i].stageId))
                {
                    stageIds.Add(chapter.Stages[i].stageId.Trim());
                }
            }
        }

        isBusy = true;
        repository.ClaimCampaignChest(
            GetCurrentServerId(),
            chapter.ChapterNumber,
            chestId,
            chest.requiredStars,
            stageIds,
            chest.rewards,
            onSuccess: outcome =>
            {
                isBusy = false;
                OnCampaignStateChanged?.Invoke();
                onSuccess?.Invoke(outcome);
            },
            onFailure: err =>
            {
                isBusy = false;
                onFailure?.Invoke(NormalizeError(err));
            });
    }

    public static string BuildGrantedRewardSummary(SystemMailRewardsData rewards)
    {
        if (rewards == null || !rewards.HasAnyReward) return "";
        var parts = new List<string>();
        if (rewards.Gold > 0) parts.Add($"Vàng x{PlayerWalletDocument.FormatCurrency(rewards.Gold)}");
        if (rewards.Gems > 0) parts.Add($"Kim Cương x{PlayerWalletDocument.FormatCurrency(rewards.Gems)}");
        if (rewards.Energy > 0) parts.Add($"Năng Lượng x{rewards.Energy}");
        if (rewards.Items != null)
        {
            for (int i = 0; i < rewards.Items.Count; i++)
            {
                var it = rewards.Items[i];
                if (it == null || string.IsNullOrWhiteSpace(it.ItemId)) continue;
                string name = string.IsNullOrWhiteSpace(it.ItemName) ? it.ItemId : it.ItemName;
                parts.Add($"{name} x{it.Quantity}");
            }
        }
        return string.Join(", ", parts);
    }

    public static string BuildRewardEntriesPreview(IReadOnlyList<CampaignRewardEntry> entries)
    {
        if (entries == null || entries.Count == 0) return "";
        var parts = new List<string>();
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (e == null || e.quantity <= 0) continue;
            parts.Add($"{e.GetDisplayName()} x{PlayerWalletDocument.FormatCurrency(e.quantity)}");
        }
        return parts.Count > 0 ? $"Phần thưởng gồm: {string.Join(", ", parts)}." : "";
    }

    private static string GetCurrentServerId()
    {
        return PlayerSessionManager.Instance != null &&
               !string.IsNullOrWhiteSpace(PlayerSessionManager.Instance.CurrentServerId)
            ? PlayerSessionManager.Instance.CurrentServerId.Trim().ToLowerInvariant()
            : "server-1";
    }

    private static string NormalizeError(string rawError)
    {
        if (string.IsNullOrWhiteSpace(rawError))
        {
            return "Không thể kết nối máy chủ Chiến dịch lúc này.";
        }
        string msg = rawError.Trim();
        int colonIdx = msg.IndexOf(':');
        if (colonIdx > 0 && colonIdx < 32)
        {
            string prefix = msg.Substring(0, colonIdx).Trim().ToUpperInvariant();
            if (prefix == "NOT_FOUND" ||
                prefix == "ALREADY_EXISTS" ||
                prefix == "FAILED_PRECONDITION" ||
                prefix == "INVALID_ARGUMENT" ||
                prefix == "UNAUTHENTICATED" ||
                prefix == "PERMISSION_DENIED" ||
                prefix == "INTERNAL")
            {
                msg = msg.Substring(colonIdx + 1).Trim();
            }
        }
        return msg;
    }
}
