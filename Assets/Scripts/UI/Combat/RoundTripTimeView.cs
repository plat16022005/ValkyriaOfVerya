using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Hiển thị độ trễ mạng (Ping / RTT) lên giao diện Combat UI theo chuẩn MVC 5 lớp.
/// </summary>
public class RoundTripTimeView : MonoBehaviour
{
    [Header("── Giao Diện UI ─────────────────────────────────────")]
    [SerializeField] private TextMeshProUGUI pingText;
    [SerializeField] private Image pingIcon;

    [Header("── Cấu Hình Ngưỡng & Màu Sắc ────────────────────────")]
    [SerializeField] private Color goodPingColor = new Color(0.2f, 0.85f, 0.3f, 1f);
    [SerializeField] private Color mediumPingColor = new Color(1f, 0.8f, 0.2f, 1f);
    [SerializeField] private Color badPingColor = new Color(1f, 0.3f, 0.25f, 1f);
    [SerializeField] private Color disconnectedColor = new Color(0.6f, 0.6f, 0.6f, 1f);
    [SerializeField] private long goodThresholdMs = 80;
    [SerializeField] private long mediumThresholdMs = 150;
    [SerializeField] private long maxDisplayPingMs = 999;
    [SerializeField] private string textFormat = "{0} ms";
    [SerializeField] private string disconnectedText = "-- ms";

    public void SyncFromController(
        TextMeshProUGUI txt,
        Image icon,
        Color goodCol,
        Color medCol,
        Color badCol,
        Color discCol,
        long goodThr,
        long medThr,
        long maxDisp,
        string fmt,
        string discTxt)
    {
        if (pingText == null) pingText = txt != null ? txt : GetComponentInChildren<TextMeshProUGUI>(true);
        if (pingIcon == null) pingIcon = icon != null ? icon : GetComponentInChildren<Image>(true);
        goodPingColor = goodCol;
        mediumPingColor = medCol;
        badPingColor = badCol;
        disconnectedColor = discCol;
        goodThresholdMs = goodThr;
        mediumThresholdMs = medThr;
        maxDisplayPingMs = maxDisp;
        textFormat = string.IsNullOrEmpty(fmt) ? "{0} ms" : fmt;
        disconnectedText = string.IsNullOrEmpty(discTxt) ? "-- ms" : discTxt;
    }

    public void RenderPing(long ms)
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
