using System;

/// <summary>
/// [Model / DTO] Kết quả trả về sau khi Tăng phẩm chất (Đột phá) Tướng bằng Lõi thăng hoa.
/// </summary>
[Serializable]
public class HeroQualityPromoteResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = "";

    public string HeroId { get; set; } = "";
    public string HeroName { get; set; } = "";

    public int OldQuality { get; set; }
    public int NewQuality { get; set; }
    public int OldMaxLevel { get; set; }
    public int NewMaxLevel { get; set; }

    public int CoresUsed { get; set; }
    public int RemainingCores { get; set; }

    public float OldHp { get; set; }
    public float NewHp { get; set; }
    public float OldAtk { get; set; }
    public float NewAtk { get; set; }
    public float OldDef { get; set; }
    public float NewDef { get; set; }
    public float OldSpeed { get; set; }
    public float NewSpeed { get; set; }
    public float OldCritRate { get; set; }
    public float NewCritRate { get; set; }
    public float OldCritDamage { get; set; }
    public float NewCritDamage { get; set; }
    public long OldCombatPower { get; set; }
    public long NewCombatPower { get; set; }
}
