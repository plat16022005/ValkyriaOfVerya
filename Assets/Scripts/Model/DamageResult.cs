using System;

/// <summary>
/// [Model] Kết quả chi tiết sau khi thực thi thuật toán tính toán sát thương.
/// </summary>
[Serializable]
public struct DamageResult
{
    /// <summary>Sát thương cuối cùng gây lên Máu mục tiêu (sau khi trừ giáp, áp dụng crit, variance).</summary>
    public int FinalDamage;

    /// <summary>Sát thương gốc trước khi bị giáp giảm trừ.</summary>
    public int RawDamage;

    /// <summary>Lượng sát thương đã bị giáp của mục tiêu hấp thụ/giảm trừ.</summary>
    public int MitigatedDamage;

    /// <summary>Đòn đánh có gây bạo kích (Critical Hit) hay không.</summary>
    public bool IsCrit;

    /// <summary>Mục tiêu có bị tiêu diệt (Máu <= 0) sau đòn đánh này hay không.</summary>
    public bool IsDead;

    public DamageResult(int finalDamage, int rawDamage, int mitigatedDamage, bool isCrit, bool isDead = false)
    {
        FinalDamage = finalDamage;
        RawDamage = rawDamage;
        MitigatedDamage = mitigatedDamage;
        IsCrit = isCrit;
        IsDead = isDead;
    }

    public override string ToString()
    {
        return $"[DamageResult] Final: {FinalDamage} | Raw: {RawDamage} | Mitigated: {MitigatedDamage} | IsCrit: {IsCrit} | IsDead: {IsDead}";
    }
}
