using System;
using UnityEngine;

/// <summary>
/// Nhân vật nào đang phát ngôn ở câu thoại hiện tại (dùng để làm sáng người nói, làm tối nhẹ người nghe).
/// </summary>
public enum DialogueActiveSpeaker
{
    /// <summary>Nhân vật đứng bên Trái đang nói (bên Phải tối nhẹ nếu đang xuất hiện).</summary>
    Left = 0,

    /// <summary>Nhân vật đứng bên Phải đang nói (bên Trái tối nhẹ nếu đang xuất hiện).</summary>
    Right = 1,

    /// <summary>Người chơi hoặc lời dẫn đang nói (các nhân vật đang hiện trên màn hình đều tối nhẹ).</summary>
    PlayerOrNarrator = 2,

    /// <summary>Cả hai nhân vật Trái và Phải cùng nói / cùng nhấn mạnh (cả hai đều sáng).</summary>
    Both = 3,
}

/// <summary>
/// Cách cập nhật ảnh nhân vật cho mỗi bên ở từng câu thoại.
/// </summary>
public enum DialoguePortraitSlotMode
{
    /// <summary>Nếu nhập HeroId hoặc PortraitOverride thì hiện/đổi ảnh đó; nếu để trống thì giữ nguyên người từ câu trước.</summary>
    AutoOrKeep = 0,

    /// <summary>Ẩn nhân vật bên này (rời khỏi cảnh).</summary>
    Hide = 1,
}

/// <summary>
/// [Model] Cấu hình hiển thị nhân vật cho một vị trí (Trái hoặc Phải).
/// </summary>
[Serializable]
public class DialoguePortraitSlot
{
    public DialoguePortraitSlotMode Mode = DialoguePortraitSlotMode.AutoOrKeep;
    public string HeroId = "";
    public Sprite PortraitOverride;

    public bool HasPortraitInput => PortraitOverride != null || !string.IsNullOrWhiteSpace(HeroId);
    public bool HasExplicitAction => Mode == DialoguePortraitSlotMode.Hide || HasPortraitInput;
}

/// <summary>
/// [Model] Dữ liệu 1 câu thoại / phân cảnh cốt truyện độc lập:
/// - 1-1 với người chơi: chỉ gán 1 bên (Left hoặc Right), câu nào người chơi nói thì chọn <see cref="DialogueActiveSpeaker.PlayerOrNarrator"/>.
/// - 3 người cùng đối thoại: gán cả <see cref="LeftCharacter"/> và <see cref="RightCharacter"/>, rồi đổi <see cref="ActiveSpeaker"/> từng câu.
/// - Hỗ trợ token <c>{player}</c> trong <see cref="SpeakerName"/> và <see cref="DialogueText"/> để tự điền tên người chơi.
/// </summary>
[Serializable]
public class DialogueLineData
{
    [Header("── Người Đang Nói & Lời Thoại ───────────────────")]
    public DialogueActiveSpeaker ActiveSpeaker = DialogueActiveSpeaker.Left;
    public string SpeakerName = "";

    [TextArea(2, 5)]
    public string DialogueText = "";

    [Header("── Nhân Vật 2 Bên (Trống = Giữ Từ Câu Trước) ────")]
    public DialoguePortraitSlot LeftCharacter = new DialoguePortraitSlot();
    public DialoguePortraitSlot RightCharacter = new DialoguePortraitSlot();

    [Header("── Bối Cảnh (Tùy Chọn) ──────────────────────────")]
    [Tooltip("Ảnh nền toàn màn hình (nếu để trống sẽ giữ nguyên nền từ câu trước)")]
    public Sprite BackgroundOverride;
    public bool ClearBackground;

    public bool HasContent =>
        !string.IsNullOrWhiteSpace(DialogueText) ||
        !string.IsNullOrWhiteSpace(SpeakerName) ||
        (LeftCharacter != null && LeftCharacter.HasExplicitAction) ||
        (RightCharacter != null && RightCharacter.HasExplicitAction) ||
        BackgroundOverride != null ||
        ClearBackground;
}
