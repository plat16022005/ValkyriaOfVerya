/// <summary>
/// [Model] Trạng thái vòng đời của Trận Đấu.
/// </summary>
public enum BattleState
{
    NotStarted, // Chưa bắt đầu
    InProgress, // Đang diễn ra
    Victory,    // Phe Đồng Minh chiến thắng
    Defeat      // Phe Kẻ Địch chiến thắng (hoặc Đồng Minh bị quét sạch)
}

/// <summary>
/// [Model] Loại hành động / kỹ năng được chọn trong lượt chiến đấu.
/// </summary>
public enum BattleSkillType
{
    NormalAttack,   // Đánh Thường (+SP, +Nộ)
    ActiveSkill,    // Chiến Kỹ (-SP, +Nộ)
    Ultimate        // Tuyệt Kỹ (-100 Nộ)
}
