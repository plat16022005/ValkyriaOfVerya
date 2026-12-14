using System;
using UnityEngine;

/// <summary>
/// [Model] Quản lý toàn bộ chỉ số thực tế trong thời gian thực (In-Combat Runtime State) của một Tướng.
/// </summary>
[Serializable]
public class HeroRuntimeStats
{
    // ── Chỉ Số Chiến Đấu Thực Tế ──────────────────────────────────────────────
    public float MaxHp { get; set; }
    public float CurrentHp { get; set; }
    public float Shield { get; set; } = 0f; // Giáp Ảo / Khiên Chắn (Hấp thụ sát thương trước Máu)
    public float Atk { get; set; }
    public float Def { get; set; }
    public float Speed { get; set; }
    public float CritRate { get; set; }
    public float CritDamage { get; set; }

    // ── Đỡ Đòn & Tránh Né ─────────────────────────────────────────────────────
    /// <summary>Tỷ lệ tránh né đòn (0 - 100%). Khi né thành công, hoàn toàn miễn 100% sát thương.</summary>
    public float DodgeRate { get; set; } = 5f;

    /// <summary>Tỷ lệ đỡ đòn (0 - 100%). Khi đỡ đòn thành công, giảm 50% sát thương nhận vào và phản kích 50% đòn thường.</summary>
    public float ParryRate { get; set; } = 5f;

    /// <summary>Hệ số sát thương phản kích sau khi đỡ đòn thành công (mặc định 0.5f = 50% đòn đánh thường).</summary>
    public float CounterDamageMultiplier { get; set; } = 0.5f;

    // ── Nộ Khí ────────────────────────────────────────────────────────────────
    public float CurrentRage { get; set; }
    public float MaxRage { get; set; } = 100f;

    // ── Thuộc Tính Trạng Thái ─────────────────────────────────────────────────
    public bool IsDead => CurrentHp <= 0f;
    public float HpNormalized => MaxHp > 0f ? Mathf.Clamp01(CurrentHp / MaxHp) : 0f;
    public float RageNormalized => MaxRage > 0f ? Mathf.Clamp01(CurrentRage / MaxRage) : 0f;
    public float ShieldNormalized => MaxHp > 0f ? Mathf.Clamp01(Shield / MaxHp) : 0f;

    public HeroRuntimeStats() { }

    public HeroRuntimeStats(float maxHp, float atk, float def, float speed, float critRate, float critDamage, float maxRage = 100f, float dodgeRate = 5f, float parryRate = 5f)
    {
        MaxHp = Mathf.Max(1f, maxHp);
        CurrentHp = MaxHp;
        Shield = 0f;
        Atk = Mathf.Max(0f, atk);
        Def = Mathf.Max(0f, def);
        Speed = Mathf.Max(1f, speed);
        CritRate = Mathf.Clamp(critRate, 0f, 100f);
        CritDamage = Mathf.Max(100f, critDamage);
        MaxRage = Mathf.Max(1f, maxRage);
        CurrentRage = 0f;
        DodgeRate = Mathf.Clamp(dodgeRate, 0f, 100f);
        ParryRate = Mathf.Clamp(parryRate, 0f, 100f);
        CounterDamageMultiplier = 0.5f;
    }

    /// <summary>
    /// Cộng thêm Giáp Ảo (Khiên Chắn).
    /// </summary>
    public void AddShield(float amount)
    {
        if (IsDead || amount <= 0f) return;
        Shield = Mathf.Max(0f, Shield + amount);
    }

    /// <summary>
    /// Đặt lượng Giáp Ảo trực tiếp.
    /// </summary>
    public void SetShield(float amount)
    {
        Shield = Mathf.Max(0f, amount);
    }

    /// <summary>
    /// Giảm sát thương: Trừ vào Giáp Ảo trước, nếu hết Giáp Ảo thì trừ tiếp vào Máu.
    /// Trả về lượng Máu thực tế bị mất.
    /// </summary>
    public int TakeDamage(int damageAmount)
    {
        if (IsDead || damageAmount <= 0) return 0;

        int remainingDamage = damageAmount;

        // 1. Trừ vào Giáp Ảo (Shield) trước
        if (Shield > 0f)
        {
            if (remainingDamage <= Shield)
            {
                Shield -= remainingDamage;
                remainingDamage = 0;
            }
            else
            {
                remainingDamage -= Mathf.RoundToInt(Shield);
                Shield = 0f;
            }
        }

        // 2. Sát thương còn lại trừ vào Máu gốc
        if (remainingDamage > 0)
        {
            float oldHp = CurrentHp;
            CurrentHp = Mathf.Max(0f, CurrentHp - remainingDamage);
            return Mathf.RoundToInt(oldHp - CurrentHp);
        }

        return 0;
    }

    /// <summary>
    /// Hồi máu cho tướng. Trả về lượng máu thực tế được hồi.
    /// </summary>
    public int Heal(int healAmount)
    {
        if (IsDead || healAmount <= 0) return 0;

        float oldHp = CurrentHp;
        CurrentHp = Mathf.Min(MaxHp, CurrentHp + healAmount);
        return Mathf.RoundToInt(CurrentHp - oldHp);
    }

    /// <summary>
    /// Đặt lượng nộ khí trực tiếp (giới hạn từ 0 đến MaxRage).
    /// </summary>
    public void SetRage(float rage)
    {
        CurrentRage = Mathf.Clamp(rage, 0f, MaxRage);
    }
}
