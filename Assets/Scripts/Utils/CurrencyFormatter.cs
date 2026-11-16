using System;

/// <summary>
/// [Utility] Chuẩn hóa quy tắc hiển thị tiền tệ và ngọc (Gold / Gems) trên toàn bộ hệ thống UI game.
/// Quy tắc:
/// - Dưới 1,000,000 (dưới 1 triệu): Giữ định dạng số có dấu phẩy phân cách hàng nghìn (VD: 50,000 | 999,999).
/// - Từ 1,000,000 đến dưới 1,000,000,000 (từ 1 triệu đến dưới 1 tỷ): Rút gọn bằng hậu tố 'M' (VD: 1M | 1.25M | 15.5M).
/// - Từ 1,000,000,000 trở lên (từ 1 tỷ trở lên): Rút gọn bằng hậu tố 'B' (VD: 1B | 2.5B | 10B).
/// </summary>
public static class CurrencyFormatter
{
    /// <summary>
    /// Định dạng số tiền/ngọc (long) theo quy tắc chuẩn M / B.
    /// </summary>
    public static string Format(long amount) => PlayerWalletDocument.FormatCurrency(amount);

    /// <summary>
    /// Overload cho kiểu int (thường dùng cho Gems).
    /// </summary>
    public static string Format(int amount) => PlayerWalletDocument.FormatCurrency(amount);

    /// <summary>
    /// Extension method tiện lợi: wallet.Gold.ToCurrencyString()
    /// </summary>
    public static string ToCurrencyString(this long amount) => PlayerWalletDocument.FormatCurrency(amount);

    /// <summary>
    /// Extension method tiện lợi: wallet.Gems.ToCurrencyString()
    /// </summary>
    public static string ToCurrencyString(this int amount) => PlayerWalletDocument.FormatCurrency(amount);
}

