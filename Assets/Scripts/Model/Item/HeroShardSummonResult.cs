using System;

/// <summary>
/// Kết quả trả về sau khi ghép đủ Mảnh Tướng để triệu hồi Tướng mới.
/// </summary>
[Serializable]
public class HeroShardSummonResult
{
    public bool IsSuccess;
    public string Message;
    public string HeroId;
    public string HeroName;

    public string ShardItemId;
    public int ShardsUsed;
    public int RemainingShards;

    public UserHeroData NewHero;
}
