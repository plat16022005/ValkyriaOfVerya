using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [Controller] Điều phối đo độ trễ mạng (Ping / RTT) qua <see cref="RoundTripTimeService"/>
/// và ra lệnh cho <see cref="RoundTripTimeView"/> hiển thị theo chuẩn MVC 5 lớp.
/// </summary>
public class RoundTripTimeController : MonoBehaviour
{
    [Header("── View & Service Reference ────────────────────────")]
    [SerializeField] private RoundTripTimeView view;
    [Tooltip("Service đo RTT (nếu để trống sẽ tự lấy Singleton RoundTripTimeService.Instance)")]
    [SerializeField] private RoundTripTimeService roundTripTimeService;

    [Header("── Giao Diện UI (Bảo toàn Scene Serialization) ──────")]
    [SerializeField] private TextMeshProUGUI pingText;
    [SerializeField] private Image pingIcon;

    [Header("── Cấu Hình Ngưỡng & Màu Sắc ────────────────────────")]
    [SerializeField] private Color goodPingColor = new Color(0.2f, 0.85f, 0.3f, 1f);
    [SerializeField] private Color mediumPingColor = new Color(1f, 0.8f, 0.2f, 1f);
    [SerializeField] private Color badPingColor = new Color(1f, 0.3f, 0.25f, 1f);
    [SerializeField] private Color disconnectedColor = new Color(0.6f, 0.6f, 0.6f, 1f);
    [SerializeField] private long goodThresholdMs = 80;
    [SerializeField] private long mediumThresholdMs = 150;

    [Header("── Cấu Hình Chu Kỳ Tự Động Đo (Polling) ────────────")]
    [SerializeField] private bool autoPoll = true;
    [SerializeField] private float pollIntervalSeconds = 3f;
    [SerializeField] private float timeoutSeconds = 5f;

    [Header("── Định Dạng Hiển Thị Chuỗi ─────────────────────────")]
    [SerializeField] private long maxDisplayPingMs = 999;
    [SerializeField] private string textFormat = "{0} ms";
    [SerializeField] private string disconnectedText = "-- ms";

    private Coroutine pollCoroutine;
    private bool isPinging = false;

    private void Awake()
    {
        EnsureViewAndService();
    }

    private void OnEnable()
    {
        EnsureViewAndService();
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

    private void EnsureViewAndService()
    {
        if (roundTripTimeService == null)
        {
            roundTripTimeService = RoundTripTimeService.Instance;
        }

        if (view == null)
        {
            view = GetComponent<RoundTripTimeView>() ?? gameObject.AddComponent<RoundTripTimeView>();
        }

        view.SyncFromController(
            pingText,
            pingIcon,
            goodPingColor,
            mediumPingColor,
            badPingColor,
            disconnectedColor,
            goodThresholdMs,
            mediumThresholdMs,
            maxDisplayPingMs,
            textFormat,
            disconnectedText);
    }

    public void StartPolling()
    {
        StopPolling();
        pollCoroutine = StartCoroutine(PollRoutine());
    }

    public void StopPolling()
    {
        if (pollCoroutine != null)
        {
            StopCoroutine(pollCoroutine);
            pollCoroutine = null;
        }
    }

    [ContextMenu("⚡ Đo Ping & Cập Nhật UI Ngay")]
    public async void RefreshPing()
    {
        if (isPinging) return;
        isPinging = true;

        try
        {
            EnsureViewAndService();
            long ms = await roundTripTimeService.PingFirebaseAsync(timeoutSeconds);
            view?.RenderPing(ms);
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
}
