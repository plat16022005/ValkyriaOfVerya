using System;
using UnityEngine;

/// <summary>
/// Phân loại phần thưởng hiển thị trên popup thông báo xếp chồng.
/// </summary>
public enum RewardToastKind
{
    Item = 0,
    Currency = 1,
    Equipment = 2,
    Hero = 3
}

/// <summary>
/// [Model] Dữ liệu một thẻ thông báo nhận vật phẩm / tiền tệ / trang bị / tướng.
/// </summary>
[Serializable]
public class RewardToastEntry
{
    public RewardToastKind Kind = RewardToastKind.Item;
    public Sprite Icon;
    public string Title = "";
    public string Subtitle = "";
    public long Quantity = 1;
    public string QuantityTextOverride = "";
    public Color AccentColor = new Color(0.95f, 0.78f, 0.30f, 1f);

    public bool IsHero => Kind == RewardToastKind.Hero;
}
