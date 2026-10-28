using System;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Firebase.Auth;
using Firebase.Extensions;

/// <summary>
/// [Core Service] Utility tĩnh dùng chung để gọi các Firebase Cloud Functions (Callable onCall)
/// từ Unity qua giao thức HTTPS POST. Tự động đính kèm ID Token xác thực khi người dùng đã đăng nhập.
/// </summary>
public static class FirebaseFunctionsCaller
{
    // ── Cấu hình kết nối tới Firebase Cloud Functions ───────────────────────
    public static string ProjectId { get; set; } = "valkyria-of-verya";
    public static string Region { get; set; } = "asia-southeast1";
    public static bool UseLocalEmulator { get; set; } = false;
    public static string CustomUrlOverride { get; set; } = "";

    /// <summary>
    /// Xây dựng URL đích tới Cloud Function tương ứng.
    /// </summary>
    public static string BuildUrl(string functionName)
    {
        if (!string.IsNullOrEmpty(CustomUrlOverride))
        {
            return $"{CustomUrlOverride.TrimEnd('/')}/{functionName}";
        }

        if (UseLocalEmulator)
        {
            return $"http://127.0.0.1:5001/{ProjectId}/{Region}/{functionName}";
        }

        return $"https://{Region}-{ProjectId}.cloudfunctions.net/{functionName}";
    }

    /// <summary>
    /// Gọi Firebase Callable Function (onCall) với payload JSON.
    /// Tự động lấy Auth Token và đính kèm vào Authorization header.
    /// </summary>
    /// <param name="functionName">Tên function được export trên Cloud Functions</param>
    /// <param name="jsonData">Dữ liệu payload dạng JSON để bọc vào { "data": ... }</param>
    /// <param name="onSuccess">Callback khi thành công, trả về raw response JSON</param>
    /// <param name="onFailure">Callback khi có lỗi, trả về chuỗi thông báo lỗi</param>
    public static void CallFunction(string functionName, string jsonData, Action<string> onSuccess, Action<string> onFailure)
    {
        string url = BuildUrl(functionName);

        // Chuẩn Firebase Callable yêu cầu bọc dữ liệu trong { "data": ... }
        string payload;
        if (string.IsNullOrEmpty(jsonData) || jsonData.Trim() == "{}" || jsonData.Trim() == "null")
        {
            payload = "{\"data\":{}}";
        }
        else
        {
            payload = $"{{\"data\":{jsonData}}}";
        }

        // Lấy Token xác thực Firebase Auth nếu đã đăng nhập
        if (FirebaseAuth.DefaultInstance != null && FirebaseAuth.DefaultInstance.CurrentUser != null)
        {
            FirebaseAuth.DefaultInstance.CurrentUser.TokenAsync(false).ContinueWithOnMainThread(tokenTask =>
            {
                string token = null;
                if (!tokenTask.IsFaulted && !tokenTask.IsCanceled)
                {
                    token = tokenTask.Result;
                }

                ExecutePostRequest(url, functionName, payload, token, onSuccess, onFailure);
            });
        }
        else
        {
            ExecutePostRequest(url, functionName, payload, null, onSuccess, onFailure);
        }
    }

    private static void ExecutePostRequest(
        string url,
        string functionName,
        string payload,
        string authToken,
        Action<string> onSuccess,
        Action<string> onFailure)
    {
        byte[] bodyBytes = Encoding.UTF8.GetBytes(payload);
        UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
        {
            uploadHandler = new UploadHandlerRaw(bodyBytes),
            downloadHandler = new DownloadHandlerBuffer()
        };

        request.SetRequestHeader("Content-Type", "application/json");

        if (!string.IsNullOrEmpty(authToken))
        {
            request.SetRequestHeader("Authorization", $"Bearer {authToken}");
        }

        var asyncOp = request.SendWebRequest();
        asyncOp.completed += op =>
        {
            try
            {
                if (request.result == UnityWebRequest.Result.Success)
                {
                    string responseText = request.downloadHandler != null ? request.downloadHandler.text : "";
                    Debug.Log($"[FirebaseFunctionsCaller] Call '{functionName}' SUCCESS:\n{responseText}");
                    onSuccess?.Invoke(responseText);
                }
                else
                {
                    string responseBody = request.downloadHandler != null ? request.downloadHandler.text : "";
                    string errorMsg = ParseCallableError(responseBody, request.error);
                    Debug.LogWarning($"[FirebaseFunctionsCaller] Call '{functionName}' FAILED: {errorMsg} (Code: {request.responseCode})");
                    onFailure?.Invoke(errorMsg);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[FirebaseFunctionsCaller] Call '{functionName}' Exception: {ex.Message}");
                onFailure?.Invoke(ex.Message);
            }
            finally
            {
                request.Dispose();
            }
        };
    }

    /// <summary>
    /// Trích xuất message lỗi từ format phản hồi của Firebase Callable: { "error": { "message": "...", "status": "..." } }
    /// </summary>
    public static string ParseCallableError(string responseText, string fallbackError)
    {
        if (string.IsNullOrEmpty(responseText))
        {
            return string.IsNullOrEmpty(fallbackError) ? "Lỗi không xác định khi gọi Cloud Function." : fallbackError;
        }

        try
        {
            CallableErrorEnvelope env = JsonUtility.FromJson<CallableErrorEnvelope>(responseText);
            if (env != null && env.error != null && !string.IsNullOrEmpty(env.error.message))
            {
                return env.error.message;
            }
        }
        catch
        {
            // Bỏ qua lỗi parse và dùng fallback
        }

        return !string.IsNullOrEmpty(fallbackError) ? fallbackError : responseText;
    }

    [Serializable]
    private class CallableErrorEnvelope
    {
        public CallableErrorDetail error;
    }

    [Serializable]
    private class CallableErrorDetail
    {
        public string message;
        public string status;
    }
}
