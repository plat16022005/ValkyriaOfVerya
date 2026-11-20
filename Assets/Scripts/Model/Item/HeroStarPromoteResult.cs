using System;

/// <summary>
/// Kết quả trả về sau khi gọi Tăng Sao cho Tướng.
/// Chứa số Sao trước/sau, lượng Mảnh đã tiêu hao và bộ chỉ số runtime trước/sau để hiển thị UI.
/// </summary>
[Serializable]
public class HeroStarPromoteResult
{
    public bool IsSuccess;
    public string Message;
    public string HeroId;
    public string HeroName;

    public int OldStar;
    public int NewStar;

    public string ShardItemId;
    public int ShardsUsed;
    public int RemainingShards;

    public float OldHp;
    public float NewHp;
    public float OldAtk;
    public float NewAtk;
    public float OldDef;
    public float NewDef;
    public float OldSpeed;
    public float NewSpeed;
    public float OldCritRate;
    public float NewCritRate;
    public float OldCritDamage;
    public float NewCritDamage;

    public long OldCombatPower;
    public long NewCombatPower;
}
