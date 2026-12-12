using System;
using UnityEngine;

/// <summary>
/// [Service] Client của lớp bảo vệ đăng nhập trên Cloud Functions (chống dò mật khẩu,
/// credential stuffing, spam tạo tài khoản / đặt lại mật khẩu).
///
/// Luồng: CheckAllowed -> (Firebase Auth) -> ReportFailure khi sai thông tin / ReportSuccess khi đúng.
/// Nếu máy chủ lỗi hoặc mất mạng thì "fail-open" (cho phép tiếp tục) để không khóa oan người chơi,
/// trừ trường hợp máy chủ trả về rõ ràng rằng đã bị giới hạn tần suất.
/// </summary>
public static class LoginThrottleService
{
    public const string ActionLogin = "login";
    public const string ActionRegister = "register";
    public const string ActionReset = "reset";
    public const string ActionGuest = "guest";

    /// <summary>Đoạn nhận diện thông báo rate-limit do server trả về (khớp rateLimiter.js).</summary>
    private const string RateLimitMarker = "quá nhanh";

    [Serializable]
    private class ThrottleRequest
    {
        public string action;
        public string email;
    }

    [Serializable]
    private class CheckResult
    {
        public bool allowed;
        public int retryAfterSeconds;
        public string message;
    }

    [Serializable]
    private class CheckEnvelope
    {
        public CheckResult result;
    }

    [Serializable]
    private class FailureResult
    {
        public bool locked;
        public int retryAfterSeconds;
        public int remainingAttempts;
        public string message;
    }

    [Serializable]
    private class FailureEnvelope
    {
        public FailureResult result;
    }

    /// <summary>
    /// Hỏi máy chủ xem hành động có được phép thực hiện không.
    /// </summary>
    public static void CheckAllowed(string action, string email, Action onAllowed, Action<string> onBlocked)
    {
        string json = JsonUtility.ToJson(new ThrottleRequest
        {
            action = action,
            email = string.IsNullOrWhiteSpace(email) ? "" : email.Trim()
        });

        FirebaseFunctionsCaller.CallFunction("checkLoginAllowed", json,
            response =>
            {
                try
                {
                    CheckEnvelope env = JsonUtility.FromJson<CheckEnvelope>(response);
                    if (env != null && env.result != null && !env.result.allowed)
                    {
                        string msg = string.IsNullOrEmpty(env.result.message)
                            ? $"Bạn thao tác quá nhanh. Vui lòng thử lại sau {Mathf.Max(1, env.result.retryAfterSeconds)} giây."
                            : env.result.message;
                        onBlocked?.Invoke(msg);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[LoginThrottleService] Không đọc được phản hồi checkLoginAllowed: {ex.Message}");
                }

                onAllowed?.Invoke();
            },
            error =>
            {
                if (!string.IsNullOrEmpty(error) && error.Contains(RateLimitMarker))
                {
                    onBlocked?.Invoke(error);
                    return;
                }

                Debug.LogWarning($"[LoginThrottleService] checkLoginAllowed lỗi, cho phép tiếp tục (fail-open): {error}");
                onAllowed?.Invoke();
            });
    }

    /// <summary>
    /// Báo cho máy chủ biết một lần đăng nhập thất bại. Trả về thông báo bổ sung (số lần còn lại / thời gian khóa).
    /// </summary>
    public static void ReportFailure(string email, Action<string> onResultMessage)
    {
        string json = JsonUtility.ToJson(new ThrottleRequest
        {
            action = ActionLogin,
            email = string.IsNullOrWhiteSpace(email) ? "" : email.Trim()
        });

        FirebaseFunctionsCaller.CallFunction("reportLoginFailure", json,
            response =>
            {
                string extra = "";
                try
                {
                    FailureEnvelope env = JsonUtility.FromJson<FailureEnvelope>(response);
                    if (env != null && env.result != null)
                    {
                        if (env.result.locked && !string.IsNullOrEmpty(env.result.message))
                        {
                            extra = env.result.message;
                        }
                        else if (env.result.remainingAttempts > 0 && env.result.remainingAttempts <= 2)
                        {
                            extra = $"Bạn còn {env.result.remainingAttempts} lần thử trước khi bị khóa tạm thời.";
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[LoginThrottleService] Không đọc được phản hồi reportLoginFailure: {ex.Message}");
                }

                onResultMessage?.Invoke(extra);
            },
            error =>
            {
                Debug.LogWarning($"[LoginThrottleService] reportLoginFailure lỗi: {error}");
                onResultMessage?.Invoke("");
            });
    }

    /// <summary>
    /// Báo đăng nhập thành công (đã có Auth token) để xóa bộ đếm sai của cặp email + IP.
    /// </summary>
    public static void ReportSuccess()
    {
        FirebaseFunctionsCaller.CallFunction("reportLoginSuccess", "{}",
            _ => { },
            error => Debug.LogWarning($"[LoginThrottleService] reportLoginSuccess lỗi: {error}"));
    }
}
