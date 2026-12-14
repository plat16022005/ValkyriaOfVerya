/// <summary>
/// [Service Interface] Định nghĩa phương thức tính toán sát thương độc lập cho hệ thống chiến đấu.
/// </summary>
public interface IDamageCalculator
{
    /// <summary>
    /// Tính toán sát thương khi Attacker tấn công Defender với hệ số kỹ năng skillMultiplier.
    /// </summary>
    /// <param name="attacker">Chỉ số thời gian thực của bên tấn công.</param>
    /// <param name="defender">Chỉ số thời gian thực của bên phòng thủ.</param>
    /// <param name="skillMultiplier">Hệ số sát thương kỹ năng (mặc định 1.0 = 100% ATK).</param>
    /// <param name="enableVariance">Bật/tắt dao động ngẫu nhiên sát thương (±5%).</param>
    /// <param name="canDodge">Bật/tắt khả năng né đòn của Defender (miễn toàn bộ sát thương).</param>
    /// <param name="canParry">Bật/tắt khả năng đỡ đòn của Defender (giảm 50% sát thương).</param>
    /// <returns>Đối tượng <see cref="DamageResult"/> chứa kết quả chi tiết.</returns>
    DamageResult CalculateDamage(HeroRuntimeStats attacker, HeroRuntimeStats defender, float skillMultiplier = 1.0f, bool enableVariance = true, bool canDodge = true, bool canParry = true);
}
