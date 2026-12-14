using System;
using UnityEngine;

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

    /// <summary>Lượng sát thương đã bị Khiên Chắn (Shield) hấp thụ.</summary>
    public int ShieldAbsorbedDamage;

    /// <summary>
    /// Tổng sát thương thực tế tác động lên mục tiêu (gồm cả trừ Giáp Ảo lẫn Máu) sau khi đã qua mọi hiệu ứng giảm trừ.
    /// </summary>
    public int EffectiveDamage => FinalDamage + ShieldAbsorbedDamage;

    /// <summary>Đòn đánh có gây bạo kích (Critical Hit) hay không.</summary>
    public bool IsCrit;

    /// <summary>Mục tiêu có bị tiêu diệt (Máu <= 0) sau đòn đánh này hay không.</summary>
    public bool IsDead;

    /// <summary>Đòn đánh bị né / hụt (Miss/Dodge) hay không. Khi né thành công, sát thương nhận vào = 0.</summary>
    public bool IsMiss;

    /// <summary>Đòn đánh bị đỡ đòn (Parry) hay không. Khi đỡ đòn thành công, giảm 50% sát thương và phản kích 50% đòn đánh thường.</summary>
    public bool IsParry;

    /// <summary>Đòn đánh có phải là đòn phản kích (Counter-Attack) hay không.</summary>
    public bool IsCounter;

    /// <summary>Có dùng màu riêng cho Floating Text hay không (VD: DoT thiêu đốt màu đỏ). Mặc định false.</summary>
    public bool HasTextColor;

    /// <summary>Màu Floating Text riêng, chỉ có hiệu lực khi <see cref="HasTextColor"/> = true.</summary>
    public Color TextColor;

    public DamageResult(int finalDamage, int rawDamage, int mitigatedDamage, bool isCrit, bool isDead = false, int shieldAbsorbedDamage = 0, bool isMiss = false, bool isParry = false, bool isCounter = false)
    {
        FinalDamage = finalDamage;
        RawDamage = rawDamage;
        MitigatedDamage = mitigatedDamage;
        IsCrit = isCrit;
        IsDead = isDead;
        ShieldAbsorbedDamage = shieldAbsorbedDamage;
        IsMiss = isMiss;
        IsParry = isParry;
        IsCounter = isCounter;
        HasTextColor = false;
        TextColor = Color.white;
    }

    /// <summary>Tạo nhanh kết quả né đòn thành công (0 sát thương).</summary>
    public static DamageResult CreateMiss(int rawDamage = 0)
    {
        return new DamageResult(0, rawDamage, 0, false, false, 0, isMiss: true, isParry: false);
    }

    /// <summary>Gán màu riêng cho số sát thương hiển thị.</summary>
    public DamageResult WithTextColor(Color color)
    {
        HasTextColor = true;
        TextColor = color;
        return this;
    }

    public override string ToString()
    {
        return $"[DamageResult] Final: {FinalDamage} | Raw: {RawDamage} | Mitigated: {MitigatedDamage} | IsCrit: {IsCrit} | IsMiss: {IsMiss} | IsParry: {IsParry} | IsDead: {IsDead}";
    }
}
