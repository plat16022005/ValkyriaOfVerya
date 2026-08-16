using System.Collections;
using UnityEngine;
using TMPro;

/// <summary>
/// Kiểm tra kết nối mạng sau khi màn hình loading xuất hiện 2 giây.
/// Nếu không có mạng → hiện popup thông báo.
/// Nếu mạng ổn → tiếp tục luồng kiểm tra tiếp theo.
/// </summary>
public class NetworkChecker : MonoBehaviour
{
    [Header("Cài đặt kiểm tra mạng")]
    [Tooltip("Số giây chờ trước khi bắt đầu kiểm tra")]
    [SerializeField] private float delayBeforeCheck = 2f;

    [Header("UI References")]
    [SerializeField] private GameObject noNetworkPanel;        // Panel hiện khi mất mạng
    [SerializeField] private TextMeshProUGUI statusText;       // Text mô tả trạng thái (tuỳ chọn)
    [SerializeField] private TextMeshProUGUI loadingSubText;   // Dòng text nhỏ dưới LOADING

    // Sự kiện callback khi kiểm tra xong và mạng ổn
    public System.Action OnNetworkCheckPassed;

    private void Start()
    {
        // Đảm bảo panel thông báo ẩn ngay từ đầu
        if (noNetworkPanel != null)
            noNetworkPanel.SetActive(false);

        StartCoroutine(RunNetworkCheck());
    }

    private IEnumerator RunNetworkCheck()
    {
        // ── Bước 1: Chờ 2 giây (màn loading đang hiển thị) ──────────────────
        yield return new WaitForSeconds(delayBeforeCheck);

        // ── Bước 2: Cập nhật text thông báo đang kiểm tra ───────────────────
        SetLoadingSubText("Đang kiểm tra đường truyền mạng...");

        // ── Bước 3: Kiểm tra xem thiết bị có internet không ─────────────────
        if (Application.internetReachability == NetworkReachability.NotReachable)
        {
            ShowNoNetworkUI("Không có kết nối mạng.\nVui lòng kiểm tra Wi-Fi hoặc dữ liệu di động.");
            yield break;
        }

        // ── Bước 4: Mạng ổn → tiếp tục luồng tiếp theo ──────────────────────
        SetLoadingSubText("Kết nối thành công!");
        Debug.Log("[NetworkChecker] Kết nối mạng OK.");
        OnNetworkCheckPassed?.Invoke();
    }

    // ── Hiện UI mất mạng ─────────────────────────────────────────────────────
    private void ShowNoNetworkUI(string message)
    {
        Debug.LogWarning($"[NetworkChecker] Không có mạng: {message}");
        SetLoadingSubText("Lỗi kết nối mạng!");

        if (noNetworkPanel != null)
        {
            noNetworkPanel.SetActive(true);
            if (statusText != null)
                statusText.text = message;
        }
        else
        {
            Debug.LogError("[NetworkChecker] noNetworkPanel chưa được gán trong Inspector!");
        }
    }

    // ── Cập nhật dòng subtext dưới chữ LOADING ───────────────────────────────
    private void SetLoadingSubText(string text)
    {
        if (loadingSubText != null)
            loadingSubText.text = text;
    }

    /// <summary>
    /// Gọi từ nút "Thử lại" trên noNetworkPanel.
    /// </summary>
    public void RetryCheck()
    {
        if (noNetworkPanel != null)
            noNetworkPanel.SetActive(false);

        SetLoadingSubText("Đang kiểm tra lại...");
        StartCoroutine(RunNetworkCheck());
    }
}
