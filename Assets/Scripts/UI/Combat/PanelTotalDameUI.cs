using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [UI Controller] Quản lý hiển thị Bảng Tổng Sát Thương (PanelTotalDame).
/// <para>
/// - Tự động tổng kết và hiển thị tổng sát thương sau khi nhân vật kết thúc đòn đánh/chiêu thức.
/// - Cập nhật TextMeshProUGUI với số sát thương được định dạng (VD: 10,250).
/// - Tự động ẩn sau 1.5 giây (hoặc thời gian tùy chỉnh).
/// - Hỗ trợ Animator/Animation trên PanelTotalDame nếu có.
/// - Tự động tìm kiếm PanelTotalDame trên scene ngay cả khi chưa gán tham chiếu hoặc panel đang inactive.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class PanelTotalDameUI : MonoBehaviour
{
    public static PanelTotalDameUI Instance { get; private set; }

    [Header("── Khung Giao Diện & Điều Khiển ────────────────────")]
    [Tooltip("Gốc hiển thị của PanelTotalDame (Mặc định tự trỏ tới GameObject này)")]
    [SerializeField] private GameObject panelRoot;

    [Tooltip("Text hiển thị giá trị tổng sát thương (TextMeshProUGUI)")]
    [SerializeField] private TextMeshProUGUI damageText;

    [Tooltip("Fallback Text chuẩn nếu không dùng TextMeshPro (tùy chọn)")]
    [SerializeField] private Text legacyDamageText;

    [Tooltip("Animator điều khiển hiệu ứng xuất hiện / idle / biến mất của bảng (tùy chọn)")]
    [SerializeField] private Animator animator;

    [Header("── Cấu Hình Thời Gian & Hiển Thị ───────────────────")]
    [Tooltip("Thời gian hiển thị trước khi tự động ẩn (mặc định 1.5 giây)")]
    [Range(0.5f, 5.0f)]
    [SerializeField] private float displayDuration = 1.5f;

    [Tooltip("BẬT: Giữ nguyên 1.5 giây thời gian thực (UnscaledTime) bất kể game đang chạy x1 hay x2.\nTẮT: Thời gian biến động theo tốc độ trận đấu (ScaledTime - x2 sẽ hiển thị trong 0.75s thực để đồng bộ nhịp độ đánh).")]
    [SerializeField] private bool useUnscaledTime = false;

    public bool UseUnscaledTime
    {
        get => useUnscaledTime;
        set
        {
            useUnscaledTime = value;
            if (animator != null)
            {
                animator.updateMode = useUnscaledTime ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal;
            }
        }
    }

    [Tooltip("Định dạng số sát thương (VD: 'N0' ra 10,250; '#,##0' ra 10,250; '0' ra 10250)")]
    [SerializeField] private string numberFormat = "N0";

    [Tooltip("Tiền tố đứng trước số sát thương (VD: '' hoặc 'TOTAL ')")]
    [SerializeField] private string textPrefix = "";

    [Tooltip("Hậu tố đứng sau số sát thương (VD: '' hoặc ' DMG')")]
    [SerializeField] private string textSuffix = "";

    [Tooltip("Tên State trong Animator để phát khi mở panel (mặc định 'Idle')")]
    [SerializeField] private string animStateName = "Idle";

    [Tooltip("Tên Trigger trong Animator nếu dùng Trigger (để trống nếu không dùng)")]
    [SerializeField] private string animTriggerName = "";

    [Tooltip("Có hiển thị panel khi tổng sát thương bằng 0 hay không (mặc định false)")]
    [SerializeField] private bool showOnZeroDamage = false;

    // Events
    public static event Action<int> OnTotalDamageDisplayed;
    public static event Action OnTotalDamageHidden;

    private Coroutine hideCoroutine;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Debug.LogWarning($"[PanelTotalDameUI] Đã tồn tại một instance trên '{Instance.gameObject.name}', hủy instance thừa trên '{gameObject.name}'");
            Destroy(this);
            return;
        }

        EnsureComponentsAttached();

        // Mặc định ẩn panel khi khởi đầu trận đấu
        if (panelRoot != null && panelRoot.activeSelf)
        {
            panelRoot.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Reset()
    {
        EnsureComponentsAttached();
    }

    /// <summary>
    /// Đảm bảo các tham chiếu thiết yếu được tìm tự động nếu chưa gán trong Inspector.
    /// </summary>
    public void EnsureComponentsAttached()
    {
        if (panelRoot == null)
        {
            panelRoot = gameObject;
        }

        if (damageText == null)
        {
            damageText = GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (legacyDamageText == null && damageText == null)
        {
            legacyDamageText = GetComponentInChildren<Text>(true);
        }

        if (animator == null)
        {
            animator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>(true);
        }

        if (animator != null)
        {
            animator.updateMode = useUnscaledTime ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal;
        }
    }

    /// <summary>
    /// Hiển thị tổng sát thương trên PanelTotalDame và đếm ngược 1.5s để tự động ẩn.
    /// </summary>
    /// <param name="totalDamage">Tổng sát thương đã gây ra</param>
    public void Show(int totalDamage)
    {
        if (totalDamage <= 0 && !showOnZeroDamage)
        {
            return;
        }

        EnsureComponentsAttached();

        // 1. Kích hoạt panel nếu đang tắt
        if (gameObject != null && !gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        if (panelRoot != null && !panelRoot.activeSelf)
        {
            panelRoot.SetActive(true);
        }

        // 2. Định dạng chuỗi hiển thị sát thương
        string formattedValue = totalDamage.ToString(numberFormat);
        string fullText = $"{textPrefix}{formattedValue}{textSuffix}";

        if (damageText != null)
        {
            damageText.text = fullText;
        }
        else if (legacyDamageText != null)
        {
            legacyDamageText.text = fullText;
        }
        else
        {
            Debug.LogWarning($"[PanelTotalDameUI] Không tìm thấy TextMeshProUGUI hoặc Text trên '{name}' để hiển thị số '{fullText}'!");
        }

        // 3. Phát animation nếu có
        if (animator != null && animator.isActiveAndEnabled)
        {
            if (!string.IsNullOrEmpty(animTriggerName))
            {
                animator.SetTrigger(animTriggerName);
            }
            else if (!string.IsNullOrEmpty(animStateName))
            {
                animator.Play(animStateName, 0, 0f);
            }
        }

        // 4. Bắn sự kiện ra ngoài
        OnTotalDamageDisplayed?.Invoke(totalDamage);

        // 5. Đếm ngược 1.5 giây để ẩn
        if (hideCoroutine != null)
        {
            StopCoroutine(hideCoroutine);
        }

        if (gameObject.activeInHierarchy)
        {
            hideCoroutine = StartCoroutine(HideAfterDelayRoutine(displayDuration));
        }
    }

    /// <summary>
    /// Đóng panel ngay lập tức.
    /// </summary>
    public void Hide()
    {
        if (hideCoroutine != null)
        {
            StopCoroutine(hideCoroutine);
            hideCoroutine = null;
        }

        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }

        OnTotalDamageHidden?.Invoke();
    }

    private IEnumerator HideAfterDelayRoutine(float delay)
    {
        if (useUnscaledTime)
        {
            yield return new WaitForSecondsRealtime(delay);
        }
        else
        {
            yield return new WaitForSeconds(delay);
        }
        Hide();
    }

    // ── STATIC CONVENIENCE METHODS ───────────────────────────────────────────

    /// <summary>
    /// API Static tiện lợi: Gọi hiển thị tổng sát thương từ bất kỳ đâu.
    /// Tự động tìm kiếm PanelTotalDame trên scene kể cả khi đang bị ẩn hoặc chưa gán component.
    /// </summary>
    public static void ShowTotalDamage(int totalDamage)
    {
        if (totalDamage <= 0) return;
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.IsSkippingBattle) return;

        EnsureInstanceAvailable();

        if (Instance != null)
        {
            Instance.Show(totalDamage);
        }
        else
        {
            Debug.LogWarning($"⚠️ [PanelTotalDameUI] Không tìm thấy 'PanelTotalDame' nào trên Scene để hiển thị tổng sát thương: {totalDamage:N0}");
        }
    }

    /// <summary>
    /// API Static tiện lợi: Ẩn bảng tổng sát thương ngay lập tức.
    /// </summary>
    public static void HideTotalDamage()
    {
        if (Instance != null)
        {
            Instance.Hide();
        }
    }

    /// <summary>
    /// Đảm bảo tìm được Instance của PanelTotalDame trên Scene (kể cả object đang inactive).
    /// </summary>
    public static PanelTotalDameUI EnsureInstanceAvailable()
    {
        if (Instance != null) return Instance;

        // 1. Tìm component có sẵn trên scene (bao gồm inactive)
        Instance = FindFirstObjectByType<PanelTotalDameUI>(FindObjectsInactive.Include);
        if (Instance != null) return Instance;

        // 2. Tìm GameObject tên 'PanelTotalDame'
        GameObject panelObj = GameObject.Find("PanelTotalDame");
        if (panelObj == null)
        {
            var all = Resources.FindObjectsOfTypeAll<GameObject>();
            foreach (var go in all)
            {
                if (go.name.Equals("PanelTotalDame", StringComparison.OrdinalIgnoreCase) && go.scene.isLoaded)
                {
                    panelObj = go;
                    break;
                }
            }
        }

        if (panelObj != null)
        {
            Instance = panelObj.GetComponent<PanelTotalDameUI>() ?? panelObj.AddComponent<PanelTotalDameUI>();
            Instance.EnsureComponentsAttached();
            return Instance;
        }

        return null;
    }
}
