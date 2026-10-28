using UnityEngine;

/// <summary>
/// [Service] Quản lý các quy tắc và thuật toán tích lũy / tiêu thụ Nộ Khí (Rage Mechanics) cho hệ thống chiến đấu.
/// </summary>
public static class RageService
{
    /// <summary>Lượng nộ tích lũy khi Tướng tấn công trúng mục tiêu (+25).</summary>
    public const float RAGE_PER_ATTACK = 25f;

    /// <summary>Lượng nộ tích lũy khi Tướng bị tấn công / chịu sát thương (+15).</summary>
    public const float RAGE_PER_HIT_TAKEN = 15f;

    /// <summary>Ngưỡng nộ khí tối thiểu cần để xả kỹ năng Tuyệt Kỹ (Ultimate) (>= 100).</summary>
    public const float RAGE_ULTIMATE_THRESHOLD = 100f;

    /// <summary>
    /// Tính toán lượng nộ khí mới sau khi thực hiện đòn tấn công (+25).
    /// </summary>
    public static float CalculateRageOnAttack(float currentRage, float maxRage = 100f)
    {
        return Mathf.Clamp(currentRage + RAGE_PER_ATTACK, 0f, maxRage);
    }

    /// <summary>
    /// Tính toán lượng nộ khí mới sau khi bị trúng đòn (+15 mặc định).
    /// </summary>
    public static float CalculateRageOnHitTaken(float currentRage, float maxRage = 100f, float amount = RAGE_PER_HIT_TAKEN)
    {
        return Mathf.Clamp(currentRage + amount, 0f, maxRage);
    }

    /// <summary>
    /// Kiểm tra xem Tướng đã đủ điều kiện xả kỹ năng Tuyệt Kỹ hay chưa (Rage >= 100).
    /// </summary>
    public static bool CanUnleashUltimate(float currentRage, float threshold = RAGE_ULTIMATE_THRESHOLD)
    {
        return currentRage >= threshold;
    }

    /// <summary>
    /// Tính toán lượng nộ khí còn lại sau khi tiêu hao để xả Tuyệt Kỹ (mặc định trừ 100).
    /// </summary>
    public static float ConsumeRageForUltimate(float currentRage, float cost = RAGE_ULTIMATE_THRESHOLD)
    {
        return Mathf.Max(0f, currentRage - cost);
    }
}
