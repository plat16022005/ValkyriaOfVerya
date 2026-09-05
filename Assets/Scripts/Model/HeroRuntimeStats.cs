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
    public float Atk { get; set; }
    public float Def { get; set; }
    public float Speed { get; set; }
    public float CritRate { get; set; }
    public float CritDamage { get; set; }

    // ── Nộ Khí ────────────────────────────────────────────────────────────────
    public float CurrentRage { get; set; }
    public float MaxRage { get; set; } = 100f;

    // ── Thuộc Tính Trạng Thái ─────────────────────────────────────────────────
    public bool IsDead => CurrentHp <= 0f;
    public float HpNormalized => MaxHp > 0f ? Mathf.Clamp01(CurrentHp / MaxHp) : 0f;
    public float RageNormalized => MaxRage > 0f ? Mathf.Clamp01(CurrentRage / MaxRage) : 0f;

    public HeroRuntimeStats() { }

    public HeroRuntimeStats(float maxHp, float atk, float def, float speed, float critRate, float critDamage, float maxRage = 100f)
    {
        MaxHp = Mathf.Max(1f, maxHp);
        CurrentHp = MaxHp;
        Atk = Mathf.Max(0f, atk);
        Def = Mathf.Max(0f, def);
        Speed = Mathf.Max(1f, speed);
        CritRate = Mathf.Clamp(critRate, 0f, 100f);
        CritDamage = Mathf.Max(100f, critDamage);
        MaxRage = Mathf.Max(1f, maxRage);
        CurrentRage = 0f;
    }

    /// <summary>
    /// Giảm máu khi nhận sát thương. Trả về lượng máu thực tế bị mất.
    /// </summary>
    public int TakeDamage(int damageAmount)
    {
        if (IsDead || damageAmount <= 0) return 0;

        float oldHp = CurrentHp;
        CurrentHp = Mathf.Max(0f, CurrentHp - damageAmount);
        return Mathf.RoundToInt(oldHp - CurrentHp);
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
