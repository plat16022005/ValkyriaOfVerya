using System;

/// <summary>
/// [Model] Thông tin hồ sơ người chơi được lưu trữ trên Firebase Firestore (collection: Users).
/// </summary>
[Serializable]
public class UserProfile
{
    public string UserId { get; set; }
    public string Username { get; set; }
    public string Email { get; set; }
    public string Role { get; set; } = "player";
    public string CreatedAt { get; set; }
    public string LastLogin { get; set; }

    public UserProfile() { }

    public UserProfile(string userId, string username, string email, string role = "player")
    {
        UserId = userId;
        Username = username;
        Email = email;
        Role = role;
        CreatedAt = DateTime.UtcNow.ToString("o");
        LastLogin = DateTime.UtcNow.ToString("o");
    }
}
