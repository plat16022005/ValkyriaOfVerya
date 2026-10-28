using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Firebase.Auth;

/// <summary>
/// [Demo / Sample] Kiểm thử gọi Firebase Cloud Function từ Unity.
/// Hỗ trợ cả 2 cách:
/// - Cách 1: Callable Function (onCall) - Chuẩn Firebase, tự động xác thực Auth.
/// - Cách 2: HTTP Function (onRequest) - REST API tiêu chuẩn.
/// </summary>
public class FirebaseFunctionDemo : MonoBehaviour
{
    public enum FunctionType
    {
        Callable_onCall, // Cách 1
        Http_onRequest   // Cách 2
    }

    [Header("── Chế Độ Kiểm Thử ───────────────────────────────────")]
    [Tooltip("Chọn cách thức gọi: Callable (Cách 1) hoặc HTTP (Cách 2)")]
    [SerializeField] private FunctionType currentMode = FunctionType.Callable_onCall;

    [Header("── Cấu Hình Endpoint ───────────────────────────────────")]
    [Tooltip("Bật nếu đang chạy `npm run serve` (Firebase Local Emulator máy cục bộ)")]
    [SerializeField] private bool useLocalEmulator = false;

    [Tooltip("Firebase Project ID trong file .firebaserc")]
    [SerializeField] private string projectId = "valkyria-of-verya";

    [Tooltip("Vùng triển khai Cloud Function (mặc định asia-southeast1 Singapore)")]
    [SerializeField] private string region = "asia-southeast1";

    [Tooltip("URL tùy chỉnh (nếu muốn ghi đè hoàn toàn URL tự sinh)")]
    [SerializeField] private string customUrlOverride = "";

    [Header("── Dữ Liệu Gửi Đi (Payload) ───────────────────────────")]
    [SerializeField] private string testHeroName = "Valkyrie Hitomi";
    [SerializeField] private string testAction = "claim_daily_reward";
    [SerializeField] private bool attachFirebaseAuthToken = true;

    [Header("── Tự Động Chạy ────────────────────────────────────────")]
    [SerializeField] private bool autoRunOnStart = false;

    // ── DTO Cho Cách 1: Callable Function (onCall) ────────────────
    // Chuẩn Firebase Callable yêu cầu bọc dữ liệu gửi trong { "data": ... }
    // và nhận về phản hồi trong { "result": ... }
    [Serializable]
    public class CallableRequestData
    {
        public string heroName;
    }

    [Serializable]
    public class CallableRequestEnvelope
    {
        public CallableRequestData data;
    }

    [Serializable]
    public class CallableResultData
    {
        public bool success;
        public string message;
        public string callerUid;
        public int bonusGems;
        public long serverTimestamp;
    }

    [Serializable]
    public class CallableResponseEnvelope
    {
        public CallableResultData result;
    }

    // ── DTO Cho Cách 2: HTTP Function (onRequest) ─────────────────
    [Serializable]
    public class HttpRequestPayload
    {
        public string playerName;
        public string action;
    }

    [Serializable]
    public class HttpResponseData
    {
        public bool success;
        public string message;
        public string action;
        public long serverTimestamp;
        public int bonusGold;
        public bool hasAuthToken;
    }

    private void Start()
    {
        if (autoRunOnStart)
        {
            if (currentMode == FunctionType.Callable_onCall)
            {
                CallMethod1_Callable();
            }
            else
            {
                CallMethod2_Http();
            }
        }
    }

    // =========================================================================
    // CÁCH 1: CALLABLE FUNCTION (onCall)
    // =========================================================================
    /// <summary>
    /// Nhấp chuột phải vào component trên Inspector để chạy thử CÁCH 1!
    /// </summary>
    [ContextMenu("▶ [CÁCH 1] Gọi Callable Function (onCall)")]
    public void CallMethod1_Callable()
    {
        string functionName = "testCallableGameFunction";
        string url = BuildUrl(functionName);
        CallableRequestEnvelope envelope = new CallableRequestEnvelope
        {
            data = new CallableRequestData
            {
                heroName = testHeroName
            }
        };
        string jsonBody = JsonUtility.ToJson(envelope);
        StartCoroutine(SendGenericCallableRoutine(url, jsonBody, "Kiểm Thử Callable onCall"));
    }

    [ContextMenu("▶ [GAMEPLAY] Test Quay Tướng Gacha (rollHeroGacha)")]
    public void CallGachaFunction()
    {
        string functionName = "rollHeroGacha";
        string url = BuildUrl(functionName);
        string jsonBody = "{\"data\":{\"bannerType\":\"standard\"}}";
        StartCoroutine(SendGenericCallableRoutine(url, jsonBody, "Quay Tướng Gacha"));
    }

    [ContextMenu("▶ [GAMEPLAY] Test Nhận Thưởng Trận Đấu (claimBattleReward)")]
    public void CallBattleRewardFunction()
    {
        string functionName = "claimBattleReward";
        string url = BuildUrl(functionName);
        string jsonBody = "{\"data\":{\"stageId\":\"stage_1_1\",\"starsWon\":3}}";
        StartCoroutine(SendGenericCallableRoutine(url, jsonBody, "Nhận Thưởng Ải 3 Sao"));
    }

    [ContextMenu("▶ [USER] Test Cấp Phát Tên Khách (allocateGuestUsername)")]
    public void CallAllocateGuestUsername()
    {
        string functionName = "allocateGuestUsername";
        string url = BuildUrl(functionName);
        StartCoroutine(SendGenericCallableRoutine(url, "{\"data\":{}}", "Cấp Phát Tên Khách"));
    }

    [ContextMenu("▶ [USER] Test Lưu Hồ Sơ (saveUserProfile)")]
    public void CallSaveUserProfile()
    {
        string functionName = "saveUserProfile";
        string url = BuildUrl(functionName);
        string jsonBody = "{\"data\":{\"username\":\"Chiến Binh Rồng\",\"email\":\"player@test.com\"}}";
        StartCoroutine(SendGenericCallableRoutine(url, jsonBody, "Lưu Hồ Sơ Người Dùng"));
    }

    [ContextMenu("▶ [USER] Test Cập Nhật LastLogin (updateLastLogin)")]
    public void CallUpdateLastLogin()
    {
        string functionName = "updateLastLogin";
        string url = BuildUrl(functionName);
        StartCoroutine(SendGenericCallableRoutine(url, "{\"data\":{}}", "Cập Nhật LastLogin"));
    }

    private IEnumerator SendGenericCallableRoutine(string url, string jsonBody, string actionName)
    {
        Debug.Log($"<color=#1E90FF><b>[Callable onCall]</b></color> Đang gọi <b>[{actionName}]</b> tới: <b>{url}</b>");

        byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);

        using (UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            if (attachFirebaseAuthToken && FirebaseAuth.DefaultInstance != null && FirebaseAuth.DefaultInstance.CurrentUser != null)
            {
                var tokenTask = FirebaseAuth.DefaultInstance.CurrentUser.TokenAsync(false);
                yield return new WaitUntil(() => tokenTask.IsCompleted);

                if (!tokenTask.IsFaulted && !string.IsNullOrEmpty(tokenTask.Result))
                {
                    request.SetRequestHeader("Authorization", $"Bearer {tokenTask.Result}");
                    Debug.Log($"<color=#1E90FF>[Callable - {actionName}]</color> Đã đính kèm Token Auth UID: " + FirebaseAuth.DefaultInstance.CurrentUser.UserId);
                }
            }
            else
            {
                Debug.Log($"<color=#FFA500>[Callable - {actionName}]</color> Gọi mà chưa đăng nhập (Nếu hàm yêu cầu Auth sẽ báo unauthenticated).");
            }

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                string rawJson = request.downloadHandler.text;
                Debug.Log($"<color=#32CD32><b>[Callable - {actionName}] THÀNH CÔNG!</b></color>\nPhản hồi JSON: {rawJson}");
            }
            else
            {
                Debug.LogError($"<color=#FF4500><b>[Callable - {actionName}] THẤT BẠI!</b></color>\n" +
                               $"• Mã lỗi HTTP: {request.responseCode}\n" +
                               $"• Lỗi: {request.error}\n" +
                               $"• Phản hồi Server: {request.downloadHandler.text}");
            }
        }
    }

    // =========================================================================
    // CÁCH 2: HTTP FUNCTION (onRequest)
    // =========================================================================
    /// <summary>
    /// Nhấp chuột phải vào component trên Inspector để chạy thử CÁCH 2!
    /// </summary>
    [ContextMenu("▶ [CÁCH 2] Gọi HTTP Function (onRequest)")]
    public void CallMethod2_Http()
    {
        string functionName = "testGameFunction";
        string url = BuildUrl(functionName);
        StartCoroutine(SendHttpRoutine(url));
    }

    private IEnumerator SendHttpRoutine(string url)
    {
        Debug.Log($"<color=#FF8C00><b>[CÁCH 2 - HTTP onRequest]</b></color> Đang gửi tới: <b>{url}</b>");

        HttpRequestPayload payload = new HttpRequestPayload
        {
            playerName = testHeroName,
            action = testAction
        };
        string jsonBody = JsonUtility.ToJson(payload);
        byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);

        using (UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            if (attachFirebaseAuthToken && FirebaseAuth.DefaultInstance != null && FirebaseAuth.DefaultInstance.CurrentUser != null)
            {
                var tokenTask = FirebaseAuth.DefaultInstance.CurrentUser.TokenAsync(false);
                yield return new WaitUntil(() => tokenTask.IsCompleted);

                if (!tokenTask.IsFaulted && !string.IsNullOrEmpty(tokenTask.Result))
                {
                    request.SetRequestHeader("Authorization", $"Bearer {tokenTask.Result}");
                }
            }

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                string rawJson = request.downloadHandler.text;
                Debug.Log($"<color=#32CD32><b>[CÁCH 2 - HTTP] THÀNH CÔNG!</b></color>\nRaw: {rawJson}");

                try
                {
                    HttpResponseData data = JsonUtility.FromJson<HttpResponseData>(rawJson);
                    Debug.Log($"<color=#FFD700>★ KẾT QUẢ HTTP (onRequest):</color>\n" +
                              $"• Success: {data.success}\n" +
                              $"• Message: {data.message}\n" +
                              $"• Thưởng Vàng: +{data.bonusGold}\n" +
                              $"• Có Header Auth: {data.hasAuthToken}");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CÁCH 2] Lỗi parse JSON: {ex.Message}");
                }
            }
            else
            {
                Debug.LogError($"<color=#FF4500><b>[CÁCH 2 - HTTP] THẤT BẠI!</b></color>\n" +
                               $"• Mã lỗi HTTP: {request.responseCode}\n" +
                               $"• Lỗi: {request.error}\n" +
                               $"• Phản hồi Server: {request.downloadHandler.text}");
            }
        }
    }

    private string BuildUrl(string funcName)
    {
        if (!string.IsNullOrEmpty(customUrlOverride))
        {
            return customUrlOverride;
        }

        if (useLocalEmulator)
        {
            return $"http://127.0.0.1:5001/{projectId}/{region}/{funcName}";
        }

        return $"https://{region}-{projectId}.cloudfunctions.net/{funcName}";
    }
}
