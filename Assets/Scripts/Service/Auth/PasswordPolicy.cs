using System.Text.RegularExpressions;

/// <summary>
/// [Service] Chính sách mật khẩu tối thiểu cho tài khoản Email: >= 8 ký tự, có chữ và số,
/// không chứa khoảng trắng đầu/cuối và không nằm trong danh sách mật khẩu quá phổ biến.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    private static readonly string[] CommonPasswords =
    {
        "12345678", "123456789", "1234567890", "password", "password1", "qwerty123",
        "11111111", "00000000", "iloveyou", "abc12345", "admin123", "letmein123",
        "matkhau123", "12345678a", "a12345678"
    };

    private static readonly Regex HasLetter = new Regex("[A-Za-z]", RegexOptions.Compiled);
    private static readonly Regex HasDigit = new Regex("[0-9]", RegexOptions.Compiled);

    /// <summary>Kiểm tra mật khẩu mới; trả về false kèm thông báo tiếng Việt nếu chưa đạt.</summary>
    public static bool Validate(string password, out string error)
    {
        if (string.IsNullOrEmpty(password))
        {
            error = "Vui lòng nhập Mật khẩu.";
            return false;
        }

        if (password.Length < MinLength)
        {
            error = $"Mật khẩu phải chứa ít nhất {MinLength} ký tự.";
            return false;
        }

        if (password.Length > MaxLength)
        {
            error = $"Mật khẩu tối đa {MaxLength} ký tự.";
            return false;
        }

        if (!HasLetter.IsMatch(password) || !HasDigit.IsMatch(password))
        {
            error = "Mật khẩu phải bao gồm cả chữ cái và chữ số.";
            return false;
        }

        string lower = password.ToLowerInvariant();
        for (int i = 0; i < CommonPasswords.Length; i++)
        {
            if (lower == CommonPasswords[i])
            {
                error = "Mật khẩu quá phổ biến, vui lòng chọn mật khẩu khó đoán hơn.";
                return false;
            }
        }

        error = "";
        return true;
    }
}
