using UnityEngine;

/// <summary>
/// [Service] Hiện thực hóa thuật toán tính toán sát thương chuẩn RPG kết hợp ATK, DEF Giảm trừ, Bạo kích (Crit) và Dao động ngẫu nhiên.
/// </summary>
public class DamageCalculator : IDamageCalculator
{
    /// <summary>
    /// Hằng số phân giải giáp (Defense Constant).
    /// Công thức giảm trừ: DamageReduction = DEF / (DEF + DEFENSE_CONSTANT).
    /// Ví dụ DEF = 300 -> Giảm 50% sát thương. DEF = 600 -> Giảm 66.7% sát thương.
    /// </summary>
    public const float DEFENSE_CONSTANT = 300f;

    /// <summary>Hệ số dao động sát thương ngẫu nhiên tối thiểu (-5%).</summary>
    public const float VARIANCE_MIN = 0.95f;

    /// <summary>Hệ số dao động sát thương ngẫu nhiên tối đa (+5%).</summary>
    public const float VARIANCE_MAX = 1.05f;

    // ── Singleton Instance ───────────────────────────────────────────────────
    public static DamageCalculator Instance { get; } = new DamageCalculator();

    /// <summary>
    /// Tính toán sát thương tổng hợp theo công thức chuẩn kết hợp Né đòn (Dodge) và Đỡ đòn (Parry).
    /// </summary>
    public DamageResult CalculateDamage(HeroRuntimeStats attacker, HeroRuntimeStats defender, float skillMultiplier = 1.0f, bool enableVariance = true, bool canDodge = true, bool canParry = true)
    {
        if (attacker == null || defender == null)
        {
            Debug.LogWarning("[DamageCalculator] Attacker hoặc Defender rỗng khi tính sát thương!");
            return new DamageResult(0, 0, 0, false, false);
        }

        // 1. Tính Sát Thương Gốc (Raw Damage) = ATK * Hệ số kỹ năng
        float rawDamage = Mathf.Max(0f, attacker.Atk * Mathf.Max(0f, skillMultiplier));
        if (rawDamage <= 0f)
        {
            // Đòn đánh hỗ trợ / buff không gây sát thương
            return new DamageResult(0, 0, 0, false, false);
        }

        int rawDamageInt = Mathf.RoundToInt(rawDamage);

        // 2. Kiểm tra TRÁNH NÉ (Dodge / Miss)
        // Khi né thành công: Miễn toàn bộ 100% sát thương (FinalDamage = 0)
        if (canDodge && defender.DodgeRate > 0f)
        {
            float rollDodge = Random.Range(0f, 100f);
            if (rollDodge < defender.DodgeRate)
            {
                return DamageResult.CreateMiss(rawDamageInt);
            }
        }

        // 3. Tính Tỷ Lệ & Sát Thương Bạo Kích (Critical Hit)
        bool isCrit = false;
        if (attacker.CritRate > 0f)
        {
            float roll = Random.Range(0f, 100f);
            if (roll < attacker.CritRate)
            {
                isCrit = true;
                float critMultiplier = attacker.CritDamage / 100f;
                rawDamage *= critMultiplier;
            }
        }

        rawDamageInt = Mathf.RoundToInt(rawDamage);

        // 4. Tính Giảm Trừ Phòng Thủ (DEF Mitigation)
        float def = Mathf.Max(0f, defender.Def);
        float damageReductionRatio = def / (def + DEFENSE_CONSTANT);
        damageReductionRatio = Mathf.Clamp(damageReductionRatio, 0f, 0.95f); // Tối đa giảm 95% sát thương

        float postDefDamage = rawDamage * (1f - damageReductionRatio);

        // 5. Áp Dụng Khoảng Dao Động Ngẫu Nhiên (Damage Variance ±5%)
        if (enableVariance)
        {
            float variance = Random.Range(VARIANCE_MIN, VARIANCE_MAX);
            postDefDamage *= variance;
        }

        // 6. Kiểm tra ĐỠ ĐÒN (Parry)
        // Khi đỡ đòn thành công: Giảm 50% sát thương nhận vào và sau đó kích hoạt phản kích
        bool isParry = false;
        if (canParry && defender.ParryRate > 0f)
        {
            float rollParry = Random.Range(0f, 100f);
            if (rollParry < defender.ParryRate)
            {
                isParry = true;
                postDefDamage *= 0.5f;
            }
        }

        // 7. Đảm bảo Sát thương tối thiểu luôn >= 1 nếu đòn đánh có sát thương gốc > 0
        int finalDamage = Mathf.Max(1, Mathf.RoundToInt(postDefDamage));
        int mitigatedDamage = Mathf.Max(0, rawDamageInt - finalDamage);

        // 8. Kiểm tra mục tiêu có bị tiêu diệt hay không (tính cả Giáp Ảo / Khiên Chắn trước Máu)
        float totalEffectiveHp = defender.CurrentHp + Mathf.Max(0f, defender.Shield);
        bool isDead = finalDamage > 0 && (totalEffectiveHp - finalDamage) <= 0f;

        return new DamageResult(finalDamage, rawDamageInt, mitigatedDamage, isCrit, isDead, 0, isMiss: false, isParry: isParry);
    }
}
