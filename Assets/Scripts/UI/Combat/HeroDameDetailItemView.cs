using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View Item] Điều khiển hiển thị cho từng mục Tướng trong bảng chi tiết sát thương (PanelDameDetail).
/// <para>
/// <b>Cơ Chế Hoạt Động:</b>
/// - Hiển thị Avatar, Tên Tướng.
/// - Cột Sát Thương Gây Ra (Atk): Thanh màu Đỏ fill theo tỷ lệ (Tướng gây dame cao nhất = 100%).
/// - Cột Chống Chịu (Def): Thanh màu Xanh fill theo tỷ lệ (Tướng nhận/chống chịu dame cao nhất = 100%).
/// - Hỗ trợ hiệu ứng lướt mượt (Smooth Fill Lerp) khi đánh thường và cập nhật tức thì khi Skip trận đấu.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class HeroDameDetailItemView : MonoBehaviour
{
    [Header("── Tham Chiếu UI Tướng ─────────────────────────────")]
    [Tooltip("Ảnh đại diện (Avatar) của Tướng")]
    [SerializeField] private Image avatarImage;

    [Tooltip("Text hiển thị tên Tướng (TextMeshProUGUI)")]
    [SerializeField] private TextMeshProUGUI nameText;

    [Header("── Cột Sát Thương Gây Ra (Atk Bar) ─────────────────")]
    [Tooltip("Thanh Image Fill màu đỏ biểu thị lượng sát thương gây ra")]
    [SerializeField] private Image atkBar;

    [Tooltip("Text hiển thị con số sát thương gây ra")]
    [SerializeField] private TextMeshProUGUI atkText;

    [Header("── Cột Chống Chịu / Nhận Sát Thương (Def Bar) ──────")]
    [Tooltip("Thanh Image Fill màu xanh biểu thị lượng sát thương chống chịu")]
    [SerializeField] private Image defBar;

    [Tooltip("Text hiển thị con số chống chịu")]
    [SerializeField] private TextMeshProUGUI defText;

    [Header("── Cấu Hình Hiệu Ứng ───────────────────────────────")]
    [Tooltip("Tốc độ chuyển động mượt của thanh tiến trình (giây)")]
    [Range(0.05f, 1.0f)]
    [SerializeField] private float fillAnimDuration = 0.25f;

    public HeroCombatController BoundHero { get; private set; }

    private Coroutine atkAnimCoroutine;
    private Coroutine defAnimCoroutine;

    private float currentAtkFill = 0f;
    private float currentDefFill = 0f;
    private long currentDisplayedAtk = 0;
    private long currentDisplayedDef = 0;

    private void Awake()
    {
        EnsureReferences();
    }

    /// <summary>
    /// Tự động tìm kiếm và gán toàn bộ tham chiếu theo đúng cấu trúc Prefab HeroDameDetail.
    /// </summary>
    public void EnsureReferences()
    {
        if (avatarImage == null)
        {
            var maskTf = transform.Find("Mask");
            if (maskTf != null)
            {
                var img = maskTf.Find("Image");
                avatarImage = img != null ? img.GetComponent<Image>() : maskTf.GetComponentInChildren<Image>();
            }
        }

        if (nameText == null)
        {
            var nameTf = transform.Find("NameHero");
            if (nameTf != null)
            {
                nameText = nameTf.GetComponent<TextMeshProUGUI>();
            }
        }

        // Tìm thanh Atk (Cột Sát Thương)
        if (atkBar == null || atkText == null)
        {
            var atkTf = transform.Find("Atk");
            if (atkTf != null)
            {
                if (atkBar == null)
                {
                    var barImg = atkTf.Find("Image")?.GetComponent<Image>();
                    atkBar = barImg != null ? barImg : atkTf.GetComponentInChildren<Image>();
                }

                if (atkText == null && atkBar != null)
                {
                    atkText = atkBar.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
        }

        // Tìm thanh Def (Cột Chống Chịu)
        if (defBar == null || defText == null)
        {
            var defTf = transform.Find("Def");
            if (defTf != null)
            {
                if (defBar == null)
                {
                    var barImg = defTf.Find("Image (1)")?.GetComponent<Image>() 
                                 ?? defTf.Find("Image")?.GetComponent<Image>();
                    defBar = barImg != null ? barImg : defTf.GetComponentInChildren<Image>();
                }

                if (defText == null && defBar != null)
                {
                    defText = defBar.GetComponentInChildren<TextMeshProUGUI>();
                }
            }
        }

        // Đảm bảo các Image thanh Bar có type = Filled
        if (atkBar != null && atkBar.type != Image.Type.Filled)
        {
            atkBar.type = Image.Type.Filled;
            atkBar.fillMethod = Image.FillMethod.Horizontal;
        }

        if (defBar != null && defBar.type != Image.Type.Filled)
        {
            defBar.type = Image.Type.Filled;
            defBar.fillMethod = Image.FillMethod.Horizontal;
        }
    }

    /// <summary>
    /// Khởi tạo dữ liệu hiển thị ban đầu với Hero mục tiêu.
    /// </summary>
    public void Bind(HeroCombatController hero)
    {
        EnsureReferences();
        BoundHero = hero;

        if (hero == null) return;

        // Gán Avatar
        if (avatarImage != null)
        {
            Sprite avatarSprite = hero.BaseStats != null ? hero.BaseStats.AvatarImage : null;
            if (avatarSprite != null)
            {
                avatarImage.sprite = avatarSprite;
                avatarImage.color = Color.white;
            }
        }

        // Gán Tên Tướng
        if (nameText != null)
        {
            nameText.text = hero.HeroName;
        }

        // Reset thanh Bar và số liệu
        currentAtkFill = 0f;
        currentDefFill = 0f;
        currentDisplayedAtk = 0;
        currentDisplayedDef = 0;

        if (atkBar != null) atkBar.fillAmount = 0f;
        if (defBar != null) defBar.fillAmount = 0f;
        if (atkText != null) atkText.text = "0";
        if (defText != null) defText.text = "0";
    }

    /// <summary>
    /// Cập nhật số liệu sát thương và chống chịu, tự động tính tỷ lệ % theo mốc 100% của Tướng cao nhất.
    /// </summary>
    /// <param name="damageDealt">Tổng sát thương tướng này gây ra</param>
    /// <param name="maxDamageDealt">Sát thương cao nhất trong toàn đội (Chuẩn 100%)</param>
    /// <param name="damageTaken">Tổng sát thương tướng này đã chống chịu</param>
    /// <param name="maxDamageTaken">Chống chịu cao nhất trong toàn đội (Chuẩn 100%)</param>
    /// <param name="immediate">Bỏ qua animation, cập nhật tức thì (dùng khi Skip hoặc khởi tạo)</param>
    public void UpdateStats(long damageDealt, long maxDamageDealt, long damageTaken, long maxDamageTaken, bool immediate = false)
    {
        EnsureReferences();

        // 1. Tính toán Tỷ lệ Fill (0.0 -> 1.0)
        float targetAtkFill = maxDamageDealt > 0 ? Mathf.Clamp01((float)damageDealt / maxDamageDealt) : 0f;
        float targetDefFill = maxDamageTaken > 0 ? Mathf.Clamp01((float)damageTaken / maxDamageTaken) : 0f;

        // Nếu đang Skip trận đấu hoặc yêu cầu immediate: gán thẳng
        bool isSkipping = CombatBattleController.Instance != null && CombatBattleController.Instance.IsSkippingBattle;
        if (immediate || isSkipping || !gameObject.activeInHierarchy)
        {
            if (atkAnimCoroutine != null) StopCoroutine(atkAnimCoroutine);
            if (defAnimCoroutine != null) StopCoroutine(defAnimCoroutine);

            currentAtkFill = targetAtkFill;
            currentDefFill = targetDefFill;
            currentDisplayedAtk = damageDealt;
            currentDisplayedDef = damageTaken;

            if (atkBar != null) atkBar.fillAmount = targetAtkFill;
            if (defBar != null) defBar.fillAmount = targetDefFill;
            if (atkText != null) atkText.text = damageDealt.ToString("N0");
            if (defText != null) defText.text = damageTaken.ToString("N0");
            return;
        }

        // 2. Chạy Animation lướt mượt Fill Bar & Text
        if (atkAnimCoroutine != null) StopCoroutine(atkAnimCoroutine);
        atkAnimCoroutine = StartCoroutine(AnimateBarRoutine(atkBar, atkText, currentAtkFill, targetAtkFill, currentDisplayedAtk, damageDealt, val => currentAtkFill = val, val => currentDisplayedAtk = val));

        if (defAnimCoroutine != null) StopCoroutine(defAnimCoroutine);
        defAnimCoroutine = StartCoroutine(AnimateBarRoutine(defBar, defText, currentDefFill, targetDefFill, currentDisplayedDef, damageTaken, val => currentDefFill = val, val => currentDisplayedDef = val));
    }

    private IEnumerator AnimateBarRoutine(
        Image barImage,
        TextMeshProUGUI valueText,
        float startFill,
        float targetFill,
        long startVal,
        long targetVal,
        System.Action<float> setFillTracker,
        System.Action<long> setValTracker)
    {
        float elapsed = 0f;
        float duration = Mathf.Max(0.05f, fillAnimDuration);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);

            float fill = Mathf.Lerp(startFill, targetFill, t);
            long val = (long)Mathf.Lerp((float)startVal, (float)targetVal, t);

            if (barImage != null) barImage.fillAmount = fill;
            if (valueText != null) valueText.text = val.ToString("N0");

            setFillTracker?.Invoke(fill);
            setValTracker?.Invoke(val);

            yield return null;
        }

        if (barImage != null) barImage.fillAmount = targetFill;
        if (valueText != null) valueText.text = targetVal.ToString("N0");

        setFillTracker?.Invoke(targetFill);
        setValTracker?.Invoke(targetVal);
    }
}
