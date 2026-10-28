using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View / UI Component] Quản lý hiển thị chi tiết một hiệu ứng trạng thái (Buff / Debuff)
/// trên thẻ Prefab EffectDetail.
/// </summary>
[DisallowMultipleComponent]
public class EffectDetailUI : MonoBehaviour
{
    [Header("── Tham Chiếu UI (UI References) ────────────────")]
    [Tooltip("Tên hiệu ứng (EffectName)")]
    [SerializeField] private TextMeshProUGUI effectNameText;

    [Tooltip("Text số lượt đếm ngược (CountDown/Text (TMP))")]
    [SerializeField] private TextMeshProUGUI countdownText;

    [Tooltip("Text mô tả chi tiết hiệu ứng (Detail)")]
    [SerializeField] private TextMeshProUGUI detailText;

    [Header("── Màu Sắc Nhận Diện Buff / Debuff ───────────────")]
    [Tooltip("Màu chữ EffectName khi là Buff có lợi (Mặc định: Xanh lá tươi rực rỡ #38EF7D)")]
    [SerializeField] private Color buffColor = new Color(0.22f, 0.94f, 0.49f, 1f);

    [Tooltip("Màu chữ EffectName khi là Debuff bất lợi (Mặc định: Đỏ cam cảnh báo #FF4B4B)")]
    [SerializeField] private Color debuffColor = new Color(1f, 0.29f, 0.29f, 1f);

    public BaseStatusEffect CurrentEffect { get; private set; }

    private void Awake()
    {
        AutoFindBindings();
    }

    /// <summary>
    /// Tự động tìm kiếm các thành phần con theo đúng cấu trúc Prefab EffectDetail.
    /// </summary>
    [ContextMenu("⚙️ Tự Động Tìm Tham Chiếu")]
    public void AutoFindBindings()
    {
        if (effectNameText == null)
        {
            Transform t = transform.Find("Image/EffectName");
            if (t != null) effectNameText = t.GetComponent<TextMeshProUGUI>();
        }

        if (countdownText == null)
        {
            Transform t = transform.Find("Image/CountDown/Text (TMP)");
            if (t != null) countdownText = t.GetComponent<TextMeshProUGUI>();
        }

        if (detailText == null)
        {
            Transform t = transform.Find("Detail");
            if (t != null) detailText = t.GetComponent<TextMeshProUGUI>();
        }
    }

    /// <summary>
    /// Nạp dữ liệu hiệu ứng và cập nhật giao diện.
    /// </summary>
    public void Setup(BaseStatusEffect effect)
    {
        CurrentEffect = effect;
        AutoFindBindings();

        if (effect == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);

        // 1. Tên hiệu ứng & Phân biệt màu sắc Buff / Debuff
        if (effectNameText != null)
        {
            effectNameText.text = effect.EffectName;
            effectNameText.color = effect.IsDebuff ? debuffColor : buffColor;
        }

        // 2. Số lượt đếm ngược (Duration turns)
        if (countdownText != null)
        {
            countdownText.text = effect.DurationTurns > 0 ? effect.DurationTurns.ToString() : "-";
        }

        // 3. Mô tả chi tiết hiệu ứng
        if (detailText != null)
        {
            detailText.text = effect.GetDescription();
        }
    }
}
