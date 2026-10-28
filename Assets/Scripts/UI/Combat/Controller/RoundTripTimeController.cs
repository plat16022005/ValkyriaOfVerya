using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [Controller] Điều phối hiển thị độ trễ mạng (Ping / RTT) lên giao diện Combat UI.
/// <para>
/// <b>Trách nhiệm (MVC):</b>
/// - Gọi hàm đo độ trễ từ <see cref="RoundTripTimeService"/> (hoặc <see cref="IRoundTripTimeService"/>).
/// - Cập nhật dữ liệu thời gian mili-giây (ms) và trạng thái màu sắc lên các thành phần UI (TextMeshPro, Image Icon).
/// - Quản lý chu kỳ đo lường định kỳ (Polling) trong trận đấu.
/// </para>
/// </summary>
public class RoundTripTimeController : MonoBehaviour
{
    [Header("── Service Reference ───────────────────────────────")]
    [Tooltip("Service đo RTT (nếu để trống sẽ tự lấy Singleton RoundTripTimeService.Instance)")]
    [SerializeField] private RoundTripTimeService roundTripTimeService;

    [Header("── Giao Diện UI ─────────────────────────────────────")]
    [Tooltip("Text hiển thị số mili-giây ms (Ví dụ: '45 ms')")]
    [SerializeField] private TextMeshProUGUI pingText;

    [Tooltip("Icon hiển thị trạng thái mạng (Cột sóng, chấm tròn indicator...)")]
    [SerializeField] private Image pingIcon;

    [Header("── Cấu Hình Ngưỡng & Màu Sắc ────────────────────────")]
    [Tooltip("Màu hiển thị khi mạng Tốt (Mặc định: < 80ms)")]
    [SerializeField] private Color goodPingColor = new Color(0.2f, 0.85f, 0.3f, 1f);

    [Tooltip("Màu hiển thị khi mạng Trung Bình (Mặc định: 80 - 150ms)")]
    [SerializeField] private Color mediumPingColor = new Color(1f, 0.8f, 0.2f, 1f);

    [Tooltip("Màu hiển thị khi mạng Kém / Lag (Mặc định: > 150ms)")]
    [SerializeField] private Color badPingColor = new Color(1f, 0.3f, 0.25f, 1f);

    [Tooltip("Màu hiển thị khi mất kết nối hoặc lỗi")]
    [SerializeField] private Color disconnectedColor = new Color(0.6f, 0.6f, 0.6f, 1f);

    [SerializeField] private long goodThresholdMs = 80;
    [SerializeField] private long mediumThresholdMs = 150;

    [Header("── Cấu Hình Chu Kỳ Tự Động Đo (Polling) ────────────")]
    [Tooltip("Tự động đo và cập nhật định kỳ khi UI đang hiển thị")]
    [SerializeField] private bool autoPoll = true;

    [Tooltip("Khoảng cách giữa mỗi lần gửi request đo (giây)")]
    [SerializeField] private float pollIntervalSeconds = 3f;

    [Tooltip("Thời gian timeout tối đa cho mỗi lần đo (giây)")]
    [SerializeField] private float timeoutSeconds = 5f;

    [Header("── Định Dạng Hiển Thị Chuỗi ─────────────────────────")]
    [Tooltip("Giới hạn giá trị ping tối đa hiển thị trên UI (mặc định: 999 ms)")]
    [SerializeField] private long maxDisplayPingMs = 999;
    [SerializeField] private string textFormat = "{0} ms";
    [SerializeField] private string disconnectedText = "-- ms";

    private Coroutine pollCoroutine;
    private bool isPinging = false;

    private void Awake()
    {
        if (roundTripTimeService == null)
        {
            roundTripTimeService = RoundTripTimeService.Instance;
        }
    }

    private void OnEnable()
    {
        if (autoPoll)
        {
            StartPolling();
        }
        else
        {
            RefreshPing();
        }
    }

    private void OnDisable()
    {
        StopPolling();
        isPinging = false;
    }

    // =========================================================================
    // CÁC HÀM ĐIỀU PHỐI ĐO VÀ CẬP NHẬT UI
    // =========================================================================

    /// <summary>
    /// Bắt đầu chu kỳ tự động đo định kỳ.
    /// </summary>
    public void StartPolling()
    {
        StopPolling();
        pollCoroutine = StartCoroutine(PollRoutine());
    }

    /// <summary>
    /// Dừng chu kỳ tự động đo.
    /// </summary>
    public void StopPolling()
    {
        if (pollCoroutine != null)
        {
            StopCoroutine(pollCoroutine);
            pollCoroutine = null;
        }
    }

    /// <summary>
    /// Gọi Service đo ping 1 lần duy nhất và đưa kết quả lên UI.
    /// Có cờ chống gửi dồn dập nhiều request khi request trước chưa hoàn tất.
    /// </summary>
    [ContextMenu("⚡ Đo Ping & Cập Nhật UI Ngay")]
    public async void RefreshPing()
    {
        if (isPinging) return;
        isPinging = true;

        try
        {
            if (roundTripTimeService == null)
            {
                roundTripTimeService = RoundTripTimeService.Instance;
            }

            long ms = await roundTripTimeService.PingFirebaseAsync(timeoutSeconds);
            UpdateUI(ms);
        }
        finally
        {
            isPinging = false;
        }
    }

    private IEnumerator PollRoutine()
    {
        while (true)
        {
            RefreshPing();
            yield return new WaitForSecondsRealtime(Mathf.Max(1f, pollIntervalSeconds));
        }
    }

    /// <summary>
    /// Cập nhật hiển thị số ms và màu sắc tương ứng lên Text và Icon.
    /// </summary>
    private void UpdateUI(long ms)
    {
        if (ms >= 0)
        {
            long clampedMs = System.Math.Min(ms, maxDisplayPingMs);
            Color color;
            if (clampedMs < goodThresholdMs)
            {
                color = goodPingColor;
            }
            else if (clampedMs < mediumThresholdMs)
            {
                color = mediumPingColor;
            }
            else
            {
                color = badPingColor;
            }

            if (pingText != null)
            {
                pingText.text = string.Format(textFormat, clampedMs);
                pingText.color = color;
            }

            if (pingIcon != null)
            {
                pingIcon.color = color;
            }
        }
        else
        {
            if (pingText != null)
            {
                pingText.text = disconnectedText;
                pingText.color = disconnectedColor;
            }

            if (pingIcon != null)
            {
                pingIcon.color = disconnectedColor;
            }
        }
    }
}
