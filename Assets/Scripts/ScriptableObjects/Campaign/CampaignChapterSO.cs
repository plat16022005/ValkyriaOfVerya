using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phân loại phần thưởng trong màn chơi Chiến dịch hoặc Rương mốc sao Chương.
/// </summary>
public enum CampaignRewardKind
{
    Gold = 0,
    Gems = 1,
    Energy = 2,
    Item = 3
}

/// <summary>
/// Phân loại điều kiện đánh giá 3 Sao của mỗi ải Chiến dịch.
/// </summary>
public enum CampaignStarConditionType
{
    WinBattle = 0,
    MaxRounds = 1,
    MaxFallenAllies = 2
}

/// <summary>
/// [Serializable] Cấu hình một phần thưởng hiển thị trên ô RewardStory hoặc trong Rương mốc sao Chương.
/// </summary>
[Serializable]
public class CampaignRewardEntry
{
    [Tooltip("Loại phần thưởng: Vàng, Kim Cương, Năng Lượng hoặc Vật phẩm (Item)")]
    public CampaignRewardKind rewardKind = CampaignRewardKind.Gold;

    [Tooltip("Kéo trực tiếp ItemConfigSO vào đây nếu là Vật phẩm (tự động lấy ItemId và Icon)")]
    public ItemConfigSO itemConfig;

    [Tooltip("Mã ItemId trên Firestore (dùng khi không kéo trực tiếp ItemConfigSO, VD: item_01, item_04)")]
    public string itemId = "";

    [Tooltip("Số lượng phần thưởng nhận được")]
    [Min(1)]
    public int quantity = 100;

    [Tooltip("Chỉ nhận 1 lần duy nhất khi vượt ải lần đầu tiên (VD: Kim Cương thưởng vượt ải đầu)")]
    public bool firstClearOnly = false;

    [Tooltip("Icon tùy chỉnh (để trống sẽ tự động lấy từ ItemConfigSO hoặc icon Vàng/Kim Cương/Năng lượng)")]
    public Sprite customIcon;

    public string ResolvedItemId
    {
        get
        {
            if (itemConfig != null && !string.IsNullOrWhiteSpace(itemConfig.ItemId))
            {
                return itemConfig.ItemId.Trim();
            }
            return (itemId ?? "").Trim();
        }
    }

    public string GetDisplayName()
    {
        switch (rewardKind)
        {
            case CampaignRewardKind.Gold:
                return "Vàng";
            case CampaignRewardKind.Gems:
                return "Kim Cương";
            case CampaignRewardKind.Energy:
                return "Năng Lượng";
            case CampaignRewardKind.Item:
                if (itemConfig != null && !string.IsNullOrWhiteSpace(itemConfig.ItemName))
                {
                    return itemConfig.ItemName.Trim();
                }
                string id = ResolvedItemId;
                if (!string.IsNullOrEmpty(id) && ItemDatabaseSO.Instance != null)
                {
                    var found = ItemDatabaseSO.Instance.GetItem(id);
                    if (found != null && !string.IsNullOrWhiteSpace(found.ItemName))
                    {
                        return found.ItemName.Trim();
                    }
                }
                return string.IsNullOrEmpty(id) ? "Vật phẩm" : id;
            default:
                return "Phần thưởng";
        }
    }
}

/// <summary>
/// [Serializable] Cấu hình một điều kiện đạt Sao của ải (Mỗi ải gồm 3 điều kiện tương ứng 3 Sao).
/// </summary>
[Serializable]
public class CampaignStarConditionConfig
{
    [Tooltip("Loại điều kiện đạt sao")]
    public CampaignStarConditionType conditionType = CampaignStarConditionType.WinBattle;

    [Tooltip("Tham số điều kiện (VD: số lượt tối đa khi chọn MaxRounds, hoặc số đồng minh tử trận tối đa khi chọn MaxFallenAllies)")]
    public int parameterValue = 0;

    [Tooltip("Chuỗi mô tả tùy chỉnh (để trống hệ thống sẽ tự sinh câu mô tả chuẩn tiếng Việt)")]
    public string customDescription = "";

    public string GetDescription()
    {
        if (!string.IsNullOrWhiteSpace(customDescription))
        {
            return customDescription.Trim();
        }

        switch (conditionType)
        {
            case CampaignStarConditionType.WinBattle:
                return "Chiến thắng trận đấu";
            case CampaignStarConditionType.MaxRounds:
                int maxR = Mathf.Max(1, parameterValue);
                return $"Chiến thắng trong {maxR} hiệp";
            case CampaignStarConditionType.MaxFallenAllies:
                if (parameterValue <= 0)
                {
                    return "Không có đồng minh tử trận";
                }
                return $"Không quá {parameterValue} đồng minh tử trận";
            default:
                return "Hoàn thành điều kiện ải";
        }
    }

    public bool Evaluate(bool isVictory, int totalRounds, int fallenAlliesCount)
    {
        if (!isVictory) return false;

        switch (conditionType)
        {
            case CampaignStarConditionType.WinBattle:
                return true;
            case CampaignStarConditionType.MaxRounds:
                return totalRounds <= Mathf.Max(1, parameterValue);
            case CampaignStarConditionType.MaxFallenAllies:
                return fallenAlliesCount <= Mathf.Max(0, parameterValue);
            default:
                return true;
        }
    }
}

/// <summary>
/// [Serializable] Cấu hình một đơn vị Kẻ Địch trên bàn cờ 3x3 của ải Chiến dịch.
/// </summary>
[Serializable]
public class CampaignEnemySlotConfig
{
    [Tooltip("Mã định danh kẻ địch hoặc mã tướng (VD: hero_neve, enemy_goblin)")]
    public string enemyId = "enemy_goblin";

    [Tooltip("Tên hiển thị của kẻ địch trong trận")]
    public string enemyName = "Hộ Vệ Hắc Ám";

    [Tooltip("Hàng trên lưới 3x3 (0 = Tiền tuyến, 1 = Trung quân, 2 = Hậu phương)")]
    [Range(0, 2)]
    public int row = 0;

    [Tooltip("Cột trên lưới 3x3 (0 = Trái, 1 = Giữa, 2 = Phải)")]
    [Range(0, 2)]
    public int column = 1;

    [Tooltip("Chỉ số Máu (HP) của kẻ địch tại ải này")]
    [Min(100f)]
    public float hp = 1500f;

    [Tooltip("Chỉ số Tấn công (ATK) của kẻ địch tại ải này")]
    [Min(10f)]
    public float atk = 130f;

    [Tooltip("Chỉ số Phòng thủ (DEF) của kẻ địch tại ải này")]
    [Min(0f)]
    public float def = 40f;

    [Tooltip("Chỉ số Tốc độ (SPD) của kẻ địch tại ải này")]
    [Min(10f)]
    public float speed = 95f;

    [Tooltip("Bật để ghi đè Tỷ lệ Né tránh (Dodge) và Đỡ đòn (Parry) của kẻ địch thay vì dùng mặc định 5%")]
    public bool overrideDodgeParry = false;

    [Tooltip("Tỷ lệ Né tránh (%) khi bật overrideDodgeParry")]
    [Range(0f, 100f)]
    public float dodgeRate = 0f;

    [Tooltip("Tỷ lệ Đỡ đòn (%) khi bật overrideDodgeParry")]
    [Range(0f, 100f)]
    public float parryRate = 0f;

    [Tooltip("Bật để ghi đè Tỷ lệ Bạo kích (CritRate) của kẻ địch thay vì dùng mặc định 5%")]
    public bool overrideCritRate = false;

    [Tooltip("Tỷ lệ Bạo kích (%) khi bật overrideCritRate")]
    [Range(0f, 100f)]
    public float critRate = 0f;

    [Tooltip("ScriptableObject HeroStats mẫu (tùy chọn - dùng để lấy bộ kỹ năng nếu là Boss/Tướng)")]
    public HeroStats enemyStatsTemplate;

    [Tooltip("Prefab 3D riêng cho kẻ địch (tùy chọn - để trống sẽ tự tìm theo enemyId trong CombatFormationSpawner)")]
    public GameObject customPrefab;
}

/// <summary>
/// [Serializable] Cấu hình một Ải (Stage) trong Chương Chiến dịch (VD: 1-1, 1-2, 1-3, 1-4, 1-5).
/// </summary>
[Serializable]
public class CampaignStageConfig
{
    [Header("── 1. Thông Tin Cơ Bản ─────────────────────")]
    [Tooltip("Mã ải duy nhất (VD: 1-1, 1-2, 1-3, 1-4, 1-5)")]
    public string stageId = "1-1";

    [Tooltip("Tên hiển thị của ải")]
    public string stageTitle = "Bình Minh Lục Địa";

    [Tooltip("Mô tả mục tiêu hiển thị ở mục 'Mục tiêu' (Target)")]
    public string targetObjective = "Tiêu diệt toàn bộ kẻ địch";

    [Tooltip("Năng lượng tiêu hao mỗi lần vào đánh (Mặc định: 5)")]
    [Min(0)]
    public int energyCost = 5;

    [Tooltip("Lực chiến đề cử hiển thị ở mục 'Lực chiến đề cử' (Require)")]
    [Min(0)]
    public long recommendedPower = 5000;

    [Header("── 2. Ba Điều Kiện Đạt 3 Sao (Conditional) ─")]
    public List<CampaignStarConditionConfig> starConditions = new List<CampaignStarConditionConfig>();

    [Header("── 3. Phần Thưởng Vượt Ải (RewardStory) ────")]
    public List<CampaignRewardEntry> rewards = new List<CampaignRewardEntry>();

    [Header("── 4. Đội Hình Quái Địch 3x3 (Enemy Wave) ──")]
    public List<CampaignEnemySlotConfig> enemyWave = new List<CampaignEnemySlotConfig>();

    [Header("── 5. Cốt Truyện Ải (Dialogue) ──────────────")]
    [Tooltip("Hội thoại phát trước khi vào trận đấu của ải này (để trống nếu không có)")]
    public DialogueSequenceSO preBattleDialogue;

    [Tooltip("Hội thoại phát sau khi thắng ải này trước khi hiện bảng Victory (để trống nếu không có)")]
    public DialogueSequenceSO postBattleDialogue;

    [Tooltip("Chỉ tự phát cốt truyện khi chưa vượt ải lần nào (bỏ tick nếu muốn phát lại mỗi lần vào ải)")]
    public bool playDialogueOnlyFirstClear = true;

    public bool ShouldPlayPreBattleDialogue(bool isStageAlreadyCleared)
    {
        if (preBattleDialogue == null || preBattleDialogue.Lines == null || preBattleDialogue.Lines.Count == 0)
        {
            return false;
        }
        return !playDialogueOnlyFirstClear || !isStageAlreadyCleared;
    }

    public bool ShouldPlayPostBattleDialogue(bool wasStageAlreadyCleared)
    {
        if (postBattleDialogue == null || postBattleDialogue.Lines == null || postBattleDialogue.Lines.Count == 0)
        {
            return false;
        }
        return !playDialogueOnlyFirstClear || !wasStageAlreadyCleared;
    }

    /// <summary>
    /// Đảm bảo luôn có đủ 3 điều kiện Sao hợp lệ cho UI và logic chấm sao.
    /// </summary>
    public List<CampaignStarConditionConfig> GetValidatedStarConditions()
    {
        if (starConditions != null && starConditions.Count >= 3)
        {
            return starConditions;
        }

        return new List<CampaignStarConditionConfig>
        {
            new CampaignStarConditionConfig
            {
                conditionType = CampaignStarConditionType.WinBattle,
                parameterValue = 0
            },
            new CampaignStarConditionConfig
            {
                conditionType = CampaignStarConditionType.MaxRounds,
                parameterValue = 10
            },
            new CampaignStarConditionConfig
            {
                conditionType = CampaignStarConditionType.MaxFallenAllies,
                parameterValue = 0
            }
        };
    }

    /// <summary>
    /// Tính số sao đạt được (1..3) khi chiến thắng trận đấu.
    /// </summary>
    public int CalculateEarnedStars(bool isVictory, int totalRounds, int fallenAlliesCount, out bool[] conditionResults)
    {
        conditionResults = new bool[3];
        if (!isVictory) return 0;

        var conds = GetValidatedStarConditions();
        int stars = 0;
        for (int i = 0; i < 3 && i < conds.Count; i++)
        {
            bool passed = conds[i] != null && conds[i].Evaluate(true, totalRounds, fallenAlliesCount);
            conditionResults[i] = passed;
            if (passed) stars++;
        }

        return Mathf.Clamp(Mathf.Max(1, stars), 1, 3);
    }
}

/// <summary>
/// [Serializable] Cấu hình một Rương Mốc Sao của Chương (RewardChest trên thanh Slider).
/// Cho phép tự do cấu hình số lượng rương và mốc sao bất kỳ cho từng Chương.
/// </summary>
[Serializable]
public class CampaignChestMilestoneConfig
{
    [Tooltip("Mã định danh rương duy nhất (để trống hệ thống sẽ tự sinh theo Chapter và RequiredStars)")]
    public string chestId = "";

    [Tooltip("Số sao tích lũy trong Chương cần đạt để mở rương này (VD: 3, 6, 9, 12, 15...)")]
    [Min(1)]
    public int requiredStars = 3;

    [Tooltip("Sprite hình rương tùy chỉnh (để trống hệ thống sẽ tự động chọn hình Rương Cấp 1..4 dựa theo mốc sao requiredStars)")]
    public Sprite customChestSprite;

    [Tooltip("Danh sách phần thưởng nhận được khi mở rương mốc sao này")]
    public List<CampaignRewardEntry> rewards = new List<CampaignRewardEntry>();

    public string GetResolvedChestId(int chapterNumber, int index)
    {
        if (!string.IsNullOrWhiteSpace(chestId))
        {
            return chestId.Trim();
        }
        return $"ch{chapterNumber}_chest_{index + 1}_{requiredStars}s";
    }
}

/// <summary>
/// [ScriptableObject] Cấu hình dữ liệu hoàn chỉnh của một Chương Chiến dịch / Cốt truyện (Campaign Chapter).
/// Hỗ trợ tùy chỉnh tự do danh sách ải, số lượng rương mốc sao và số sao yêu cầu của từng rương ngay trên Inspector.
/// </summary>
[CreateAssetMenu(fileName = "CampaignChapter_1", menuName = "Game Config/Campaign/Campaign Chapter")]
public class CampaignChapterSO : ScriptableObject
{
    [Header("── 1. Thông Tin Chương (ChapterDetail) ─────")]
    [Tooltip("Số thứ tự Chương (1, 2, 3, 4...)")]
    [Min(1)]
    [SerializeField] private int chapterNumber = 1;

    [Tooltip("Mã định danh Chương (VD: chapter_1)")]
    [SerializeField] private string chapterId = "chapter_1";

    [Tooltip("Nhãn mã Chương hiển thị trên UI (VD: Chương 1)")]
    [SerializeField] private string chapterLabel = "Chương 1";

    [Tooltip("Tên tiêu đề Chương hiển thị trên UI (VD: Lục địa Veyra)")]
    [SerializeField] private string chapterTitle = "Lục địa Veyra";

    [Tooltip("Đoạn cốt truyện / mô tả Chương hiển thị trên ChapterDetail")]
    [TextArea(2, 5)]
    [SerializeField] private string chapterDescription = "Lục địa Veyra, nơi khởi nguồn mọi điều.";

    [Tooltip("Prefab bản đồ của Chương (tùy chọn, VD: Chapter1.prefab)")]
    [SerializeField] private GameObject chapterMapPrefab;

    [Header("── 2. Danh Sách Các Ải Trong Chương ────────")]
    [Tooltip("Danh sách các ải theo thứ tự mở khóa (VD: 1-1 đến 1-5)")]
    [SerializeField] private List<CampaignStageConfig> stages = new List<CampaignStageConfig>();

    [Header("── 3. Cấu Hình Rương Mốc Sao (Tự Do Setup) ─")]
    [Tooltip("Thêm/bớt số lượng rương tùy ý và đặt mốc sao requiredStars tự do cho Chương này")]
    [SerializeField] private List<CampaignChestMilestoneConfig> chestMilestones = new List<CampaignChestMilestoneConfig>();

    public int ChapterNumber => chapterNumber;
    public string ChapterId => string.IsNullOrWhiteSpace(chapterId) ? $"chapter_{chapterNumber}" : chapterId.Trim();
    public string ChapterLabel => string.IsNullOrWhiteSpace(chapterLabel) ? $"Chương {chapterNumber}" : chapterLabel.Trim();
    public string ChapterTitle => chapterTitle ?? "";
    public string ChapterDescription => chapterDescription ?? "";
    public GameObject ChapterMapPrefab => chapterMapPrefab;
    public IReadOnlyList<CampaignStageConfig> Stages => stages;
    public IReadOnlyList<CampaignChestMilestoneConfig> ChestMilestones => chestMilestones;

    /// <summary>
    /// Tổng số sao tối đa của Chương (Mỗi ải tối đa 3 sao, hoặc theo mốc sao lớn nhất của rương).
    /// </summary>
    public int MaxPossibleStars
    {
        get
        {
            int fromStages = (stages != null ? stages.Count : 0) * 3;
            int maxChestStar = 0;
            if (chestMilestones != null)
            {
                for (int i = 0; i < chestMilestones.Count; i++)
                {
                    if (chestMilestones[i] != null && chestMilestones[i].requiredStars > maxChestStar)
                    {
                        maxChestStar = chestMilestones[i].requiredStars;
                    }
                }
            }
            return Mathf.Max(fromStages, maxChestStar, 3);
        }
    }

    public CampaignStageConfig GetStageById(string stageId)
    {
        if (string.IsNullOrWhiteSpace(stageId) || stages == null) return null;
        string target = stageId.Trim();
        for (int i = 0; i < stages.Count; i++)
        {
            if (stages[i] != null && string.Equals(stages[i].stageId?.Trim(), target, StringComparison.OrdinalIgnoreCase))
            {
                return stages[i];
            }
        }
        return null;
    }

    public CampaignStageConfig GetStageByIndex(int index)
    {
        if (stages == null || index < 0 || index >= stages.Count) return null;
        return stages[index];
    }

    public void ConfigureRuntimeData(
        int number,
        string id,
        string label,
        string title,
        string description,
        List<CampaignStageConfig> stageList,
        List<CampaignChestMilestoneConfig> chestList,
        GameObject mapPrefab = null)
    {
        chapterNumber = number;
        chapterId = id;
        chapterLabel = label;
        chapterTitle = title;
        chapterDescription = description;
        stages = stageList ?? new List<CampaignStageConfig>();
        chestMilestones = chestList ?? new List<CampaignChestMilestoneConfig>();
        if (mapPrefab != null)
        {
            chapterMapPrefab = mapPrefab;
        }
    }
}
