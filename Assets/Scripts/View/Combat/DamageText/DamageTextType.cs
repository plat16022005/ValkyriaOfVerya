/// <summary>
/// Phân loại kiểu số hiển thị sát thương / hồi phục / khiên trên chiến trường.
/// </summary>
public enum DamageTextType
{
    /// <summary>Sát thương thường (Màu trắng hoặc vàng nhạt).</summary>
    Normal,

    /// <summary>Sát thương bạo kích / chí mạng (Màu đỏ cam hoặc vàng ánh kim rực rỡ, cỡ chữ lớn, nảy mạnh).</summary>
    Critical,

    /// <summary>Hồi phục sinh lực (Màu xanh lá cây ngọc, có dấu + phía trước).</summary>
    Heal,

    /// <summary>Sát thương bị khiên chắn/giáp ảo hấp thụ (Màu xanh dương / xám bạc).</summary>
    Shield,

    /// <summary>Né đòn / Đánh hụt (Màu xám sáng, chữ MISS).</summary>
    Miss,

    /// <summary>Đỡ đòn / Chặn sát thương (Màu xanh cyan / vàng cam, chữ PARRY! và số sát thương giảm).</summary>
    Parry,

    /// <summary>Đòn đánh phản kích / Phản đòn (Màu cam lửa, chữ COUNTER!).</summary>
    Counter,

    /// <summary>Lượt bổ sung / Hiệp phụ (Màu vàng kim rực rỡ, chữ nổi bật).</summary>
    ExtraTurn
}
