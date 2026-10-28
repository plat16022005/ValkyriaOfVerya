using System;
using System.Collections;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

/// <summary>
/// [Service] Đo độ trễ kết nối (Round-Trip Time / Ping) giữa Unity Client và Firebase Cloud Backend.
/// <para>
/// <b>Nguyên tắc thiết kế:</b>
/// - Service thuần túy: Chỉ tạo hàm kết nối và tính toán thời gian mili-giây (ms).
/// - Không can thiệp hoặc phụ thuộc vào UI giao diện (nhiệm vụ UI thuộc về Controller).
/// </para>
/// </summary>
public class RoundTripTimeService : MonoBehaviour, IRoundTripTimeService
{
    // ── Singleton Instance ───────────────────────────────────────────────────
    private static RoundTripTimeService instance;
    public static RoundTripTimeService Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<RoundTripTimeService>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[RoundTripTimeService]");
                    instance = go.AddComponent<RoundTripTimeService>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    [Header("── Cấu Hình Endpoint Firebase Cloud ─────────────────")]
    [Tooltip("Tên Cloud Function dùng để kiểm tra độ trễ (mặc định: 'ping')")]
    [SerializeField] private string targetFunctionName = "ping";

    [Tooltip("Ghi đè URL đầy đủ nếu không muốn dùng URL mặc định từ FirebaseFunctionsCaller")]
    [SerializeField] private string customUrlOverride = "";

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    // =========================================================================
    // 1. ASYNC / AWAIT (TRẢ VỀ TRỰC TIẾP GIÁ TRỊ THỜI GIAN MS)
    // =========================================================================

    /// <summary>
    /// [Core API] Kết nối đến backend Firebase Cloud và trả về giá trị thời gian Round-Trip Time (ms).
    /// </summary>
    /// <param name="timeoutSeconds">Thời gian timeout tối đa cho yêu cầu (mặc định 5s).</param>
    /// <returns>Thời gian độ trễ RTT tính bằng mili-giây (ms). Trả về -1 nếu kết nối thất bại hoặc timeout.</returns>
    public async Task<long> PingFirebaseAsync(float timeoutSeconds = 5f)
    {
        string url = ResolveEndpointUrl();
        var tcs = new TaskCompletionSource<long>();
        Stopwatch stopwatch = Stopwatch.StartNew();

        UnityWebRequest request = UnityWebRequest.Get(url);
        request.timeout = Mathf.Max(1, Mathf.RoundToInt(timeoutSeconds));

        // Tránh bị HTTP cache bởi client hoặc proxy trung gian
        request.SetRequestHeader("Cache-Control", "no-cache, no-store, must-revalidate");
        request.SetRequestHeader("Pragma", "no-cache");

        var asyncOp = request.SendWebRequest();
        asyncOp.completed += op =>
        {
            stopwatch.Stop();
            long rawMs = stopwatch.ElapsedMilliseconds;
            long rttMs = Math.Min(rawMs, 999);

            try
            {
                if (request.result == UnityWebRequest.Result.Success)
                {
                    Debug.Log($"📶 [RoundTripTimeService] Kết nối thành công! RTT đo được: {rawMs} ms (Hiển thị UI: {rttMs} ms)");
                    tcs.TrySetResult(rttMs);
                }
                else
                {
                    Debug.LogWarning($"[RoundTripTimeService] Kết nối thất bại: {request.error} (Code: {request.responseCode})");
                    tcs.TrySetResult(-1);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[RoundTripTimeService] Ngoại lệ khi xử lý kết quả ping: {ex.Message}");
                tcs.TrySetResult(-1);
            }
            finally
            {
                request.Dispose();
            }
        };

        return await tcs.Task;
    }

    // =========================================================================
    // 2. DẠNG CALLBACK (Dành cho code Unity truyền thống không dùng async/await)
    // =========================================================================

    /// <summary>
    /// Đo độ trễ tới Firebase Cloud thông qua Action Callback.
    /// </summary>
    /// <param name="onSuccess">Callback nhận giá trị thời gian ms khi kết nối thành công.</param>
    /// <param name="onFailure">Callback nhận chuỗi thông báo lỗi khi thất bại.</param>
    public void MeasureRoundTripTime(Action<long> onSuccess, Action<string> onFailure = null)
    {
        StartCoroutine(MeasureRoundTripTimeRoutine(onSuccess, onFailure));
    }

    // =========================================================================
    // 3. DẠNG COROUTINE
    // =========================================================================

    /// <summary>
    /// Coroutine đo RTT tới Firebase Cloud.
    /// </summary>
    public IEnumerator MeasureRoundTripTimeRoutine(Action<long> onSuccess, Action<string> onFailure = null)
    {
        string url = ResolveEndpointUrl();
        Stopwatch stopwatch = Stopwatch.StartNew();

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 5;
            request.SetRequestHeader("Cache-Control", "no-cache, no-store, must-revalidate");
            request.SetRequestHeader("Pragma", "no-cache");

            yield return request.SendWebRequest();

            stopwatch.Stop();
            long rawMs = stopwatch.ElapsedMilliseconds;
            long rttMs = Math.Min(rawMs, 999);

            if (request.result == UnityWebRequest.Result.Success)
            {
                Debug.Log($"📶 [RoundTripTimeService] Kết nối thành công! RTT đo được: {rawMs} ms (Hiển thị UI: {rttMs} ms)");
                onSuccess?.Invoke(rttMs);
            }
            else
            {
                string error = $"Kết nối Firebase thất bại: {request.error} (Code: {request.responseCode})";
                Debug.LogWarning($"[RoundTripTimeService] {error}");
                onFailure?.Invoke(error);
            }
        }
    }

    // =========================================================================
    // 4. HELPER XÂY DỰNG URL ĐÍCH
    // =========================================================================

    /// <summary>
    /// Xây dựng URL đích tới Firebase Cloud Function thông qua cấu hình tập trung FirebaseFunctionsCaller.
    /// </summary>
    private string ResolveEndpointUrl()
    {
        if (!string.IsNullOrEmpty(customUrlOverride))
        {
            return customUrlOverride;
        }

        return FirebaseFunctionsCaller.BuildUrl(targetFunctionName);
    }
}

