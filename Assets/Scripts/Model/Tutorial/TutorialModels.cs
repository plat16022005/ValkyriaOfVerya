using System;
using UnityEngine;

/// <summary>
/// Loại bước trong một chuỗi Tutorial:
/// - <see cref="PlayDialogue"/>: gọi hệ thống Hội thoại (<see cref="DialogueController"/>) chạy xong rồi chuyển bước tiếp.
/// - <see cref="HighlightClick"/>: khoét sáng nút UI thật và chờ người chơi bấm (tùy chọn kèm gợi ý thoại).
/// - <see cref="WaitEvent"/>: chờ một sự kiện gameplay hoàn tất.
/// - <see cref="InputPlayerName"/>: mở bảng đặt tên người chơi và lưu lên server trước khi sang bước tiếp.
/// </summary>
public enum TutorialStepType
{
    /// <summary>Phát chuỗi hội thoại cốt truyện (DialogueSequenceSO) hoặc 1 câu thoại lẻ qua DialogueController.</summary>
    PlayDialogue = 0,

    /// <summary>Khoét sáng (Spotlight) đúng nút mục tiêu và chờ người chơi bấm vào nút đó.</summary>
    HighlightClick = 1,

    /// <summary>Chờ sự kiện gameplay hoàn tất (vd: gacha_reward_closed, formation_saved).</summary>
    WaitEvent = 2,

    /// <summary>Mở bảng nhập tên chỉ huy (PlayerNameInputPanel) và chỉ qua bước tiếp sau khi lưu thành công.</summary>
    InputPlayerName = 3,

    /// <summary>Cấp tướng hướng dẫn (vd: hero_mika) và tự động xếp vào đội hình trước khi sang bước tiếp.</summary>
    GrantAndDeployHero = 4,

    /// <summary>Cấp vật phẩm / mảnh tướng hướng dẫn (vd: tut_irina_shards) qua Cloud Function claimTutorialItemReward.</summary>
    GrantTutorialItems = 5,

    /// <summary>Tự động mở thẳng bảng Cốt Truyện (PanelStory) đến ải chỉ định rồi sang bước tiếp theo.</summary>
    OpenStoryPanel = 6,

    /// <summary>Tự động mở thẳng GachaScene (theo cấu hình EnableGachaStandardOnly của bước) rồi sang bước tiếp theo.</summary>
    OpenGachaScene = 7,

    /// <summary>Triệu hồi đồng minh chi viện (Guest / Tutorial) vào trận chiến hiện tại rồi sang bước tiếp theo.</summary>
    SpawnBattleAlly = 8,
}

/// <summary>
/// Điều kiện bỏ qua tự động cho từng bước Tutorial (tránh kẹt khi người chơi đã hoàn tất từ trước lúc restart).
/// </summary>
public enum TutorialStepSkipCondition
{
    None = 0,
    IfHeroOwned = 1,
    IfHeroDeployedAtSlot = 2,
    IfHeroLevelAtLeast = 3,
    IfHeroDeployedAnywhere = 4,
    IfHeroHasAnyEquipment = 5,
    IfHeroHasEnhancedEquipment = 6,
    IfStoryPanelOpen = 7,
}

/// <summary>
/// [Model] Cấu hình dữ liệu cho 1 bước trong chuỗi Tutorial.
/// </summary>
[Serializable]
public class TutorialStepData
{
    [Header("── Loại Bước ────────────────────────────────────")]
    public TutorialStepType StepType = TutorialStepType.HighlightClick;

    [Header("── Kết Hợp Hội Thoại (Tùy Chọn) ─────────────────")]
    [Tooltip("Kéo asset DialogueSequenceSO vào đây khi StepType = PlayDialogue")]
    public DialogueSequenceSO DialogueSequence;

    [Tooltip("Câu thoại gợi ý đi kèm khi HighlightClick, hoặc thoại đơn lẻ khi PlayDialogue mà chưa gán DialogueSequence")]
    public DialogueLineData HintDialogue = new DialogueLineData();

    [Header("── Mục Tiêu / Sự Kiện Tutorial ──────────────────")]
    [Tooltip("Khóa định danh nút cần bấm ở bước HighlightClick (VD: Story.EnterStageButton)")]
    public string TargetKey = "";

    [Tooltip("Khóa sự kiện cần chờ ở bước WaitEvent (VD: gacha_reward_closed, formation_saved)")]
    public string WaitEventKey = "";

    [Tooltip("Chữ hiển thị trên thanh chờ ở mép trên khi đang chờ Target hoặc WaitEvent (để trống nếu muốn ẩn)")]
    public string WaitBannerText = "";

    [Tooltip("Thời gian tối đa (giây) chờ Target/Event xuất hiện trước khi xử lý timeout")]
    public float TargetWaitTimeoutSeconds = 8f;

    [Tooltip("Nếu hết thời gian chờ thì tự bỏ qua bước thay vì hủy chuỗi Tutorial")]
    public bool AllowAutoSkipOnTimeout = true;

    [Tooltip("Tự nạp đầy 100 Nộ cho đồng minh còn sống trước khi chạy bước này (đảm bảo đủ Nộ tung Ultimate kể cả khi lỡ Né đòn)")]
    public bool EnsureAllyFullRage = false;

    [Tooltip("Đảm bảo Nộ tối thiểu cho đồng minh còn sống trước bước này (VD: 80 để chỉ cần 1 đòn đánh thường nữa là đầy 100 Nộ; <= 0 là tắt)")]
    public float EnsureAllyMinRage = 0f;

    [Header("── Đặt Tên Người Chơi (Khi StepType = InputPlayerName) ──")]
    [Tooltip("Tiêu đề bảng nhập tên (để trống dùng mặc định trong Prefab)")]
    public string NamePromptTitle = "";

    [Tooltip("Dòng hướng dẫn dưới tiêu đề (để trống dùng mặc định trong Prefab)")]
    public string NamePromptSubtitle = "";

    [Tooltip("Nếu tài khoản đã từng đặt tên rồi (RenameCount > 0) thì tự động bỏ qua bước này")]
    public bool SkipIfAlreadyRenamed = true;

    [Header("── Tặng & Xếp Tướng Tự Động (Khi StepType = GrantAndDeployHero) ──")]
    [Tooltip("Mã tướng được cấp trong bước hướng dẫn (VD: hero_mika)")]
    public string GrantHeroId = "";

    [Tooltip("Tự động xếp tướng vào đội hình đang kích hoạt nếu còn ô trống")]
    public bool AutoDeployToFormation = true;

    [Tooltip("Ô ưu tiên trên bàn cờ 3x3 (0..8, VD: 1 = Hàng 0 Cột 1 tiền tuyến giữa)")]
    public int PreferredFormationSlotIndex = 1;

    [Header("── Tặng Vật Phẩm / Mảnh (Khi StepType = GrantTutorialItems) ──")]
    [Tooltip("Khóa gói quà whitelist trên Server (VD: tut_irina_shards)")]
    public string GrantRewardKey = "";

    [Header("── Khóa Kéo Thả Đội Hình Trong SetupGrid ──────────")]
    [Tooltip("Chỉ cho phép kéo đúng Tướng này (để trống = không khóa)")]
    public string DragLockHeroId = "";

    [Tooltip("Hàng đích bắt buộc (0..2, -1 = không khóa)")]
    public int DragLockRow = -1;

    [Tooltip("Cột đích bắt buộc (0..2, -1 = không khóa)")]
    public int DragLockCol = -1;

    [Tooltip("Chỉ hiện viền sáng & mũi tên hướng dẫn mà KHÔNG che nền tối (dùng cho WaitEvent kết hợp kéo thả)")]
    public bool NonBlockingSpotlight = false;

    [Header("── Điều Kiện Tự Bỏ Qua Bước ──────────────────────")]
    public TutorialStepSkipCondition SkipCondition = TutorialStepSkipCondition.None;
    public string ConditionHeroId = "";
    public int ConditionIntValue = 0;

    [Tooltip("Nếu TargetKey chưa tồn tại trên màn hình ngay lúc vào bước thì bỏ qua bước này")]
    public bool SkipIfTargetNotVisible = false;

    [Tooltip("Tự động bỏ qua bước này nếu bước liền trước vừa bị bỏ qua")]
    public bool SkipIfPreviousStepSkipped = false;

    [Header("── Chế Độ Gacha Tân Thủ ─────────────────────────")]
    [Tooltip("Chỉ hiển thị Banner Thường trong GachaScene và bật cờ Tutorial đảm bảo ra Ayu")]
    public bool EnableGachaStandardOnly = false;

    [Header("── Tự Động Mở Cốt Truyện (Khi StepType = OpenStoryPanel) ──")]
    [Tooltip("Mã ải muốn chọn sẵn khi mở PanelStory (VD: 1-4; để trống chọn ải cao nhất đã mở)")]
    public string OpenStoryStageId = "";

    [Header("── Chỉ Số Tướng Chi Viện Giữa Trận (Khi StepType = SpawnBattleAlly) ──")]
    [Tooltip("Ghi đè HP tối đa cho đồng minh chi viện (<= 0 giữ nguyên chỉ số gốc)")]
    public float AllyHpOverride = 0f;
    [Tooltip("Ghi đè ATK cho đồng minh chi viện (<= 0 giữ nguyên chỉ số gốc)")]
    public float AllyAtkOverride = 0f;
    [Tooltip("Ghi đè DEF cho đồng minh chi viện (<= 0 giữ nguyên chỉ số gốc)")]
    public float AllyDefOverride = 0f;
    [Tooltip("Ghi đè Speed cho đồng minh chi viện (<= 0 giữ nguyên chỉ số gốc)")]
    public float AllySpeedOverride = 0f;
}
