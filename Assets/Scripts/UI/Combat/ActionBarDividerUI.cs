using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [UI Item] Nhãn phân cách giữa các Hiệp đấu (Round Divider) trên thanh Hành Động (ActionBar / Timeline).
/// </summary>
[DisallowMultipleComponent]
public class ActionBarDividerUI : MonoBehaviour
{
    [Header("── Thành Phần Giao Diện (UI References) ─────────────────")]
    [Tooltip("Text hiển thị nội dung Hiệp (Mặc định tự tìm TextMeshProUGUI trong con)")]
    [SerializeField] private TextMeshProUGUI roundText;

    [Tooltip("Hình nền của nhãn phân cách nếu có")]
    [SerializeField] private Image backgroundImage;

    [Header("── Cấu Hình Chữ (Text Settings) ─────────────────────────")]
    [Tooltip("Định dạng chữ hiển thị (VD: 'Hiệp {0}' hoặc 'Round {0}')")]
    [SerializeField] private string defaultFormat = "Hiệp {0}";

    public int RoundNumber { get; private set; } = 1;
    public TextMeshProUGUI RoundText => roundText;

    private void Awake()
    {
        EnsureReferences();
    }

    /// <summary>
    /// Cập nhật số Round và định dạng chữ hiển thị.
    /// </summary>
    public void SetRound(int roundNumber, string customFormat = null)
    {
        EnsureReferences();

        RoundNumber = Mathf.Max(1, roundNumber);
        string format = !string.IsNullOrEmpty(customFormat) ? customFormat : defaultFormat;

        if (roundText != null)
        {
            roundText.text = string.Format(format, RoundNumber);
        }
    }

    /// <summary>
    /// Tự động tìm kiếm TextMeshProUGUI và Image nếu chưa gán.
    /// </summary>
    public void EnsureReferences()
    {
        if (roundText == null)
        {
            roundText = GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (backgroundImage == null)
        {
            backgroundImage = GetComponent<Image>();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureReferences();
    }
#endif
}
