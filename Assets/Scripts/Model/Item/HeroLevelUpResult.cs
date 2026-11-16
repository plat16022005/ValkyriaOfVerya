using System;

/// <summary>
/// [Model / DTO] Kết quả sau khi nâng cấp Tướng bằng thẻ EXP.
/// Dùng để hiển thị Popup chúc mừng và animation tăng chỉ số trên giao diện.
/// </summary>
[Serializable]
public class HeroLevelUpResult
{
    public bool IsSuccess { get; set; } = false;
    public string Message { get; set; } = "";

    public string HeroId { get; set; } = "";
    public string HeroName { get; set; } = "";

    public int OldLevel { get; set; } = 1;
    public int NewLevel { get; set; } = 1;

    public int OldExp { get; set; } = 0;
    public int NewExp { get; set; } = 0;
    public int MaxExpForNewLevel { get; set; } = 1000;
    public int TotalExpGained { get; set; } = 0;

    // Chỉ số so sánh cũ -> mới
    public float OldHp { get; set; }
    public float NewHp { get; set; }
    public float OldAtk { get; set; }
    public float NewAtk { get; set; }
    public float OldDef { get; set; }
    public float NewDef { get; set; }
    public long OldCombatPower { get; set; }
    public long NewCombatPower { get; set; }

    /// <summary>Có thực sự tăng cấp độ hay không (Level mới > Level cũ)</summary>
    public bool DidLevelUp => NewLevel > OldLevel;

    /// <summary>Số cấp đã tăng được trong lần nâng này</summary>
    public int LevelsGained => Math.Max(0, NewLevel - OldLevel);
}

