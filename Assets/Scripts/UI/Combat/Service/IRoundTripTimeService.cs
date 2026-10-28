using System;
using System.Collections;
using System.Threading.Tasks;

/// <summary>
/// [Service Interface] Quản lý kết nối và đo độ trễ mạng (Round-Trip Time / Ping) giữa Unity Client và Firebase Cloud Backend.
/// </summary>
public interface IRoundTripTimeService
{
    /// <summary>
    /// Kết nối đến backend Firebase Cloud và trả về giá trị thời gian khứ hồi tính bằng mili-giây (ms).
    /// </summary>
    /// <param name="timeoutSeconds">Thời gian timeout tối đa cho yêu cầu (giây).</param>
    /// <returns>Thời gian độ trễ RTT (ms). Trả về -1 nếu kết nối thất bại hoặc quá thời gian chờ.</returns>
    Task<long> PingFirebaseAsync(float timeoutSeconds = 5f);

    /// <summary>
    /// Đo độ trễ tới Firebase Cloud thông qua Action Callback.
    /// </summary>
    /// <param name="onSuccess">Callback nhận giá trị thời gian ms khi kết nối thành công.</param>
    /// <param name="onFailure">Callback nhận chuỗi thông báo lỗi khi thất bại.</param>
    void MeasureRoundTripTime(Action<long> onSuccess, Action<string> onFailure = null);

    /// <summary>
    /// Coroutine đo độ trễ tới Firebase Cloud.
    /// </summary>
    IEnumerator MeasureRoundTripTimeRoutine(Action<long> onSuccess, Action<string> onFailure = null);
}
