using System;

/// <summary>
/// Lý do buộc người chơi thoát phiên chơi và quay về màn hình Đăng nhập (<c>SampleScene</c>).
/// </summary>
public enum ForceExitReason
{
    None = 0,
    GlobalMaintenance = 1,
    ServerMaintenance = 2,
    ConcurrentLogin = 3,
    AccountBanned = 4,
}

/// <summary>
/// [CorePure] Quy tắc đánh giá thuần túy (không phụ thuộc UnityEngine/Firebase)
/// phục vụ kiểm tra điều kiện buộc thoát game khi bảo trì hoặc đăng nhập trùng thiết bị.
/// </summary>
public static class SessionGuardEvaluator
{
    /// <summary>
    /// Kiểm tra vai trò có thuộc nhóm được phép vào cụm máy chủ đang bảo trì
    /// khi <c>AllowTesterWhitelist</c> được bật hay không.
    /// </summary>
    public static bool IsMaintenanceBypassRole(string role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;

        switch (role.Trim().ToLowerInvariant())
        {
            case "admin":
            case "manager":
            case "tester":
            case "whitelist":
            case "developer":
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Đánh giá có cần đá về màn hình chính do Bảo trì toàn hệ thống (<c>GameInfo/Information</c>) hay không.
    /// Bỏ qua snapshot từ bộ nhớ đệm cục bộ (<paramref name="isFromCache"/>).
    /// </summary>
    public static bool ShouldKickForGlobalMaintenance(bool isMaintenance, bool isFromCache)
    {
        return !isFromCache && isMaintenance;
    }

    /// <summary>
    /// Đánh giá có cần đá về màn hình chính do Bảo trì cụm máy chủ (<c>ServerConfig/Config</c>) hay không.
    /// Tôn trọng <paramref name="allowTesterWhitelist"/> đối với tài khoản đặc quyền chưa bị khóa.
    /// </summary>
    public static bool ShouldKickForServerMaintenance(
        bool isMaintenance,
        bool allowTesterWhitelist,
        string userRole,
        bool isBanned,
        bool isFromCache)
    {
        if (isFromCache || !isMaintenance) return false;
        if (allowTesterWhitelist && !isBanned && IsMaintenanceBypassRole(userRole)) return false;
        return true;
    }

    /// <summary>
    /// Đánh giá có cần đăng xuất buộc về màn hình chính do tài khoản vừa được đăng nhập
    /// trên thiết bị khác (<c>ActiveSessionId</c> trên Firestore khác phiên cục bộ) hay không.
    /// </summary>
    public static bool ShouldKickForConcurrentLogin(
        string localSessionId,
        string remoteSessionId,
        bool isFromCache)
    {
        if (isFromCache) return false;
        if (string.IsNullOrWhiteSpace(localSessionId) || string.IsNullOrWhiteSpace(remoteSessionId))
        {
            return false;
        }

        return !string.Equals(localSessionId.Trim(), remoteSessionId.Trim(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Đánh giá có cần đá về màn hình chính do tài khoản bị khóa giữa chừng hay không.
    /// </summary>
    public static bool ShouldKickForAccountBan(bool isBanned, string status, bool isFromCache)
    {
        if (isFromCache) return false;
        return isBanned || string.Equals((status ?? string.Empty).Trim(), "banned", StringComparison.OrdinalIgnoreCase);
    }
}
