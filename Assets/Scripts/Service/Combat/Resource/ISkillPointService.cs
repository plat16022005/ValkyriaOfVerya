using System;

/// <summary>
/// Interface quản lý tài nguyên Điểm Kỹ Năng Chung (Team Skill Points / SP) của toàn đội trong trận đấu.
/// </summary>
public interface ISkillPointService
{
    // ── Properties (Thuộc tính trạng thái) ──────────────────────────────────
    int CurrentPoints { get; }      // Điểm hiện tại (VD: 3)
    int MaxPoints { get; }          // Điểm tối đa (VD: 5)
    bool IsFull { get; }            // Đã đầy 5/5 điểm chưa?
    bool IsEmpty { get; }           // Đã hết sạch 0 điểm chưa?

    // ── C# Events (Dành cho UI cập nhật thanh ngọc/hạt SP) ──────────────────
    event Action<int, int> OnSkillPointsChanged; // Bắn ra: (currentPoints, maxPoints)
    event Action OnSkillPointsFull;              // Bắn ra khi đạt tối đa 5/5 điểm
    event Action OnSkillPointsDepleted;          // Bắn ra khi về 0 điểm

    // ── Methods (Các phương thức hành động) ─────────────────────────────────
    
    /// <summary>Khởi tạo điểm khi bắt đầu trận đấu hoặc Wave mới (mặc định 3/5).</summary>
    void Initialize(int startPoints = 3, int maxPoints = 5);

    /// <summary>Cộng thêm điểm khi đánh thường hoặc nhận buff (+1, +2...). Không vượt quá MaxPoints.</summary>
    int AddPoints(int amount = 1);

    /// <summary>Kiểm tra xem đội có đủ số điểm yêu cầu không (dùng để sáng/tối nút bấm trên UI).</summary>
    bool CanConsume(int cost = 1);

    /// <summary>Trừ điểm khi dùng Active Skill. Trả về true nếu trừ thành công, false nếu không đủ điểm.</summary>
    bool TryConsume(int cost = 1);

    /// <summary>Đặt lại điểm trực tiếp (dùng cho debug/test hoặc cơ chế boss đặc biệt).</summary>
    void SetPoints(int points);

    /// <summary>Reset về mặc định (3/5 điểm).</summary>
    void Reset();
}
