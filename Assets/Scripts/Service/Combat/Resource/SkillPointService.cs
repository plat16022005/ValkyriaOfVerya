using System;
using UnityEngine;

/// <summary>
/// [Service] Quản lý Điểm Kỹ Năng Chung (Team Skill Points / SP) của toàn đội trong trận đấu.
/// </summary>
public class SkillPointService : ISkillPointService
{
    public const int DEFAULT_START_POINTS = 3;
    public const int DEFAULT_MAX_POINTS = 5;

    public int CurrentPoints { get; private set; }
    public int MaxPoints { get; private set; } = DEFAULT_MAX_POINTS;

    public bool IsFull => CurrentPoints >= MaxPoints;
    public bool IsEmpty => CurrentPoints <= 0;

    public event Action<int, int> OnSkillPointsChanged;
    public event Action OnSkillPointsFull;
    public event Action OnSkillPointsDepleted;

    public SkillPointService(int startPoints = DEFAULT_START_POINTS, int maxPoints = DEFAULT_MAX_POINTS)
    {
        Initialize(startPoints, maxPoints);
    }

    /// <summary>Khởi tạo điểm khi bắt đầu trận đấu hoặc Wave mới.</summary>
    public void Initialize(int startPoints = DEFAULT_START_POINTS, int maxPoints = DEFAULT_MAX_POINTS)
    {
        MaxPoints = Mathf.Max(1, maxPoints);
        CurrentPoints = Mathf.Clamp(startPoints, 0, MaxPoints);
        OnSkillPointsChanged?.Invoke(CurrentPoints, MaxPoints);
    }

    /// <summary>
    /// Cộng thêm điểm (Đánh thường +1 SP).
    /// Trả về số điểm thực tế được nạp thêm (không vượt MaxPoints).
    /// </summary>
    public int AddPoints(int amount = 1)
    {
        if (amount <= 0) return 0;

        int oldPoints = CurrentPoints;
        CurrentPoints = Mathf.Min(CurrentPoints + amount, MaxPoints);
        int added = CurrentPoints - oldPoints;

        if (added > 0)
        {
            OnSkillPointsChanged?.Invoke(CurrentPoints, MaxPoints);
            if (IsFull) OnSkillPointsFull?.Invoke();
        }

        return added;
    }

    /// <summary>Kiểm tra xem có đủ điểm để tung chiêu không.</summary>
    public bool CanConsume(int cost = 1)
    {
        return cost >= 0 && CurrentPoints >= cost;
    }

    /// <summary>
    /// Trừ điểm khi tung chiêu đặc biệt (Active Skill).
    /// </summary>
    public bool TryConsume(int cost = 1)
    {
        if (!CanConsume(cost))
        {
            Debug.LogWarning($"[SkillPointService] Không đủ SP! Cần {cost}, hiện có {CurrentPoints}/{MaxPoints}");
            return false;
        }

        CurrentPoints -= cost;
        OnSkillPointsChanged?.Invoke(CurrentPoints, MaxPoints);

        if (IsEmpty) OnSkillPointsDepleted?.Invoke();

        return true;
    }

    /// <summary>Gán giá trị cụ thể (Clamp giữa 0 và MaxPoints).</summary>
    public void SetPoints(int points)
    {
        CurrentPoints = Mathf.Clamp(points, 0, MaxPoints);
        OnSkillPointsChanged?.Invoke(CurrentPoints, MaxPoints);
    }

    /// <summary>Reset về mặc định (3/5).</summary>
    public void Reset()
    {
        Initialize(DEFAULT_START_POINTS, DEFAULT_MAX_POINTS);
    }
}
