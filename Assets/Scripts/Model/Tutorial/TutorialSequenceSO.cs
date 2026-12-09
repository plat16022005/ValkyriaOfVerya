using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Model / ScriptableObject] Một chuỗi Tutorial hoàn chỉnh (gồm điều kiện mở khóa và danh sách bước thoại/hướng dẫn).
/// Đặt trong <c>Assets/Resources/Tutorial/</c> để <see cref="TutorialService"/> tự động nạp theo <see cref="Order"/>.
/// </summary>
[CreateAssetMenu(fileName = "TutorialSequence", menuName = "Valkyria/Tutorial/Tutorial Sequence")]
public class TutorialSequenceSO : ScriptableObject
{
    [Header("── Định Danh & Thứ Tự ───────────────────────────")]
    public string TutorialId = "";
    public string DisplayTitle = "";
    public int Order = 1;

    [Header("── Điều Kiện Kích Hoạt ──────────────────────────")]
    [Tooltip("Tên Scene kích hoạt chuỗi này (VD: LobbyScene)")]
    public string TriggerSceneName = "LobbyScene";

    [Tooltip("Các Scene khác được phép duy trì chuỗi Tutorial này (VD: SetupGrid khi chạy chuỗi ở LobbyScene)")]
    public List<string> AllowedSceneNames = new List<string>();

    [Tooltip("ID chuỗi Tutorial bắt buộc phải hoàn thành trước đó (để trống nếu là chuỗi đầu)")]
    public string RequiredPreviousTutorialId = "";

    [Tooltip("Cấp độ người chơi tối thiểu để kích hoạt chuỗi này (0 = không yêu cầu)")]
    public int RequiredMinPlayerLevel = 0;

    [Tooltip("Ải tối thiểu (Progress.MaxStage) để kích hoạt chuỗi này (VD: 1-2, để trống = không yêu cầu)")]
    public string RequiredMinMaxStage = "";

    [Tooltip("Yêu cầu ải này đã được vượt (StarsWon > 0) mới kích hoạt chuỗi (VD: 1-5)")]
    public string RequiredStageCleared = "";

    [Tooltip("Mã ải đang đánh trong BattleScene phải trùng khớp để kích hoạt chuỗi (VD: 1-5, để trống = mọi ải)")]
    public string RequiredBattleStageId = "";

    [Tooltip("Nếu điền (VD: panel_equipment_opened), chuỗi chỉ bật khi phát sự kiện này thay vì tự bật lúc vào Scene")]
    public string TriggerEventKey = "";

    [Tooltip("Tự động đánh dấu đã hoàn thành nếu người chơi đã đạt tối thiểu tới ải này (VD: 1-2)")]
    public string SkipIfMaxStageAtLeast = "";

    [Tooltip("Tự động đánh dấu đã hoàn thành nếu ải này đã từng vượt (StarsWon > 0)")]
    public string SkipIfStageCleared = "";

    [Tooltip("Nếu điền (VD: tut_02_battle_combat), chuỗi này chỉ đánh dấu xong tạm trong phiên và chỉ lưu vĩnh viễn khi chuỗi đích cũng hoàn tất. Nếu thoát game giữa chừng sẽ chạy lại từ đầu.")]
    public string DeferPersistUntilTutorialId = "";

    [Tooltip("Tạm dừng Time.timeScale = 0 trong lúc Tutorial này đang chạy (dùng cho hướng dẫn giữa trận BattleScene)")]
    public bool PauseGameTimeWhileRunning = false;

    [Tooltip("Đóng toàn bộ panel phụ ở LobbyScene (như PanelSelectBattle, PanelStory) trước khi chạy bước đầu tiên")]
    public bool CloseAllPanelsOnStart = false;

    [Tooltip("Tự động mở thẳng PanelStory (Chương 1) trước khi chạy bước đầu tiên của chuỗi Tutorial này")]
    public bool OpenStoryPanelOnStart = false;

    [Tooltip("Mã ải muốn tự chọn sẵn khi OpenStoryPanelOnStart = true (VD: 1-1, 1-2; để trống sẽ chọn ải cao nhất đã mở).")]
    public string SelectStoryStageIdOnStart = "";

    [Tooltip("Cho phép người chơi bấm nút Bỏ qua")]
    public bool AllowSkip = true;

    [Header("── Danh Sách Các Bước ───────────────────────────")]
    public List<TutorialStepData> Steps = new List<TutorialStepData>();
}
