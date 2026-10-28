using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [UI] Điều khiển Panel hiển thị Cut-In Tuyệt Kỹ (PanelSkillAction) trong BattleScene:
/// <para>
/// 1. Cấu trúc đối xứng đầy đủ cho cả Phe Ta (Ally) và Phe Địch (Enemy):
///    - Phe Ta: Raw_Blue (Avatar, Bg) + Border_Blue.
///    - Phe Địch: Raw_Red (Avatar, Bg) + Border_Red.
/// </para>
/// <para>
/// 2. Điều khiển Animator Blend Tree qua parameter float: <c>Team</c> (0 = Ally/Xanh, 1 = Enemy/Đỏ).
///    - Khi Team = 0: Blend Tree gọi Animation Clip Phe Ta (Started.anim).
///    - Khi Team = 1: Blend Tree gọi Animation Clip Phe Địch (Started_Red.anim).
/// </para>
/// <para>
/// 3. Tự động bật/tắt nhóm GameObject tương ứng (bật Phe Địch thì ẩn Phe Ta và ngược lại).
/// </para>
/// <para>
/// 4. Đảm bảo Animator chạy bằng <c>UnscaledTime</c> để không bị ảnh hưởng bởi Slow-Motion 2s của chiến trường.
/// </para>
/// <para>
/// 5. Lắng nghe sự kiện <see cref="UltimateSpotlightView.OnUltimateCinematicStarted"/> để kích hoạt tự động.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class PanelSkillAction : MonoBehaviour
{
    private static PanelSkillAction s_instance;
    public static PanelSkillAction Instance => s_instance;

    // ── Public Getters cho các thành phần UI ──
    public GameObject AllyRawRoot => allyRawRoot;
    public GameObject AllyBorderRoot => allyBorderRoot;
    public Image PortraitImage => portraitImage;
    public Image BorderImage => borderImage;
    public Image BgImage => bgImage;

    public GameObject EnemyRawRoot => enemyRawRoot;
    public GameObject EnemyBorderRoot => enemyBorderRoot;
    public Image PortraitImageEnemy => portraitImageEnemy;
    public Image BorderImageEnemy => borderImageEnemy;
    public Image BgImageEnemy => bgImageEnemy;

    public Animator PanelAnimator => panelAnimator;

    [Header("── 1. Animator & Điều Khiển Hiển Thị ──────────────────────")]
    [Tooltip("Animator chứa Blend Tree phân loại Team (để trống script sẽ tự tìm trên GameObject này hoặc con)")]
    [SerializeField] private Animator panelAnimator;

    [Tooltip("Tên State chứa Blend Tree trong Animator Controller (mặc định 'Started_Team')")]
    [SerializeField] private string blendTreeStateName = "Started_Team";

    [Tooltip("Tên parameter float trong Animator dùng cho Blend Tree")]
    [SerializeField] private string teamParameterName = "Team";

    [Tooltip("Giá trị float khi là Phe Ta (Ally)")]
    [SerializeField] private float allyTeamValue = 0f;

    [Tooltip("Giá trị float khi là Phe Địch (Enemy)")]
    [SerializeField] private float enemyTeamValue = 1f;

    [Header("── 2. Cấu Trúc Phe Ta (Ally - Team = 0) ───────────────────")]
    [Tooltip("Root GameObject chứa Raw_Blue của Phe Ta")]
    [SerializeField] private GameObject allyRawRoot;

    [Tooltip("Root GameObject chứa Border_Blue của Phe Ta")]
    [SerializeField] private GameObject allyBorderRoot;

    [Tooltip("Image hiển thị chân dung nhân vật Phe Ta (Raw_Blue/Avatar)")]
    [SerializeField] private Image portraitImage;

    [Tooltip("Image hiển thị khung viền Phe Ta (Border_Blue)")]
    [SerializeField] private Image borderImage;

    [Tooltip("Image hiển thị nền Phe Ta (Raw_Blue/Bg)")]
    [SerializeField] private Image bgImage;

    [Header("── 3. Cấu Trúc Phe Địch (Enemy - Team = 1) ────────────────")]
    [Tooltip("Root GameObject chứa Raw_Red của Phe Địch")]
    [SerializeField] private GameObject enemyRawRoot;

    [Tooltip("Root GameObject chứa Border_Red của Phe Địch")]
    [SerializeField] private GameObject enemyBorderRoot;

    [Tooltip("Image hiển thị chân dung nhân vật Phe Địch (Raw_Red/Avatar)")]
    [SerializeField] private Image portraitImageEnemy;

    [Tooltip("Image hiển thị khung viền Phe Địch (Border_Red)")]
    [SerializeField] private Image borderImageEnemy;

    [Tooltip("Image hiển thị nền Phe Địch (Raw_Red/Bg)")]
    [SerializeField] private Image bgImageEnemy;

    [Header("── 4. Quản Lý Canvas & Thời Gian ─────────────────────────")]
    [Tooltip("CanvasGroup dùng để ẩn/hiện mượt mà (tự động thêm nếu để trống)")]
    [SerializeField] private CanvasGroup canvasGroup;

    [Tooltip("GameObject chứa phần hiển thị để bật/tắt (tùy chọn)")]
    [SerializeField] private GameObject visualRoot;

    [Tooltip("Thời gian hiển thị panel (giây thực tế / unscaled time)")]
    [SerializeField] private float displayDuration = 2.0f;

    private Coroutine hideCoroutine;

    private void Awake()
    {
        if (s_instance == null)
        {
            s_instance = this;
        }

        EnsureComponents();
        SetPanelVisible(false);
    }

    private void OnEnable()
    {
        UltimateSpotlightView.OnUltimateCinematicStarted += HandleUltimateStarted;
        UltimateSpotlightView.OnUltimateCinematicEnded += HandleUltimateEnded;
    }

    private void OnDisable()
    {
        UltimateSpotlightView.OnUltimateCinematicStarted -= HandleUltimateStarted;
        UltimateSpotlightView.OnUltimateCinematicEnded -= HandleUltimateEnded;

        if (hideCoroutine != null)
        {
            StopCoroutine(hideCoroutine);
            hideCoroutine = null;
        }
    }

    private void Reset()
    {
        EnsureComponents();
    }

    private void EnsureComponents()
    {
        Transform searchRoot = visualRoot != null ? visualRoot.transform : transform;

        // 1. Tự động tìm Animator
        if (panelAnimator == null)
        {
            panelAnimator = GetComponent<Animator>() 
                         ?? GetComponentInChildren<Animator>(true)
                         ?? searchRoot.GetComponent<Animator>()
                         ?? searchRoot.GetComponentInChildren<Animator>(true);
        }

        if (panelAnimator != null)
        {
            // Quan trọng: Đảm bảo Animator chạy bằng UnscaledTime để không bị đơ/chậm khi 3D bị slow-motion
            panelAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }

        // 2. Tự động tìm cụm Phe Ta (Ally / Blue)
        Transform rawBlue = searchRoot.Find("Raw_Blue") ?? transform.Find("Raw_Blue");
        if (rawBlue != null)
        {
            if (allyRawRoot == null) allyRawRoot = rawBlue.gameObject;
            if (portraitImage == null)
            {
                Transform av = rawBlue.Find("Avatar");
                if (av != null) portraitImage = av.GetComponent<Image>();
            }
            if (bgImage == null)
            {
                Transform bg = rawBlue.Find("Bg");
                if (bg != null) bgImage = bg.GetComponent<Image>();
            }
        }

        Transform bBlue = searchRoot.Find("Border_Blue") ?? transform.Find("Border_Blue") 
                       ?? searchRoot.Find("Border") ?? transform.Find("Border");
        if (bBlue != null)
        {
            if (allyBorderRoot == null) allyBorderRoot = bBlue.gameObject;
            if (borderImage == null) borderImage = bBlue.GetComponent<Image>();
        }

        // 3. Tự động tìm cụm Phe Địch (Enemy / Red)
        Transform rawRed = searchRoot.Find("Raw_Red") ?? transform.Find("Raw_Red");
        if (rawRed != null)
        {
            if (enemyRawRoot == null) enemyRawRoot = rawRed.gameObject;
            if (portraitImageEnemy == null)
            {
                Transform av = rawRed.Find("Avatar");
                if (av != null) portraitImageEnemy = av.GetComponent<Image>();
            }
            if (bgImageEnemy == null)
            {
                Transform bg = rawRed.Find("Bg");
                if (bg != null) bgImageEnemy = bg.GetComponent<Image>();
            }
        }

        Transform bRed = searchRoot.Find("Border_Red") ?? transform.Find("Border_Red")
                      ?? searchRoot.Find("Border_Blue (1)") ?? transform.Find("Border_Blue (1)");
        if (bRed != null)
        {
            if (enemyBorderRoot == null) enemyBorderRoot = bRed.gameObject;
            if (borderImageEnemy == null) borderImageEnemy = bRed.GetComponent<Image>();
        }

        // 4. Tìm hoặc thêm CanvasGroup
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null && visualRoot != null)
            {
                canvasGroup = visualRoot.GetComponent<CanvasGroup>();
            }
            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
        }
    }

    /// <summary>
    /// Kích hoạt hiển thị Cut-In kỹ năng cho Tướng xuất chiêu (Ally hoặc Enemy).
    /// </summary>
    /// <param name="caster">Tướng tung Tuyệt Kỹ.</param>
    /// <param name="customDuration">Thời lượng hiển thị tùy chỉnh (giây thực).</param>
    public void PlayCutIn(HeroCombatController caster, float? customDuration = null)
    {
        if (caster == null) return;

        EnsureComponents();

        bool isEnemy = caster.Team == TeamSide.Enemy;
        Sprite avatarSprite = caster.BaseStats != null ? caster.BaseStats.Avatar : null;

        // 1. Phân chia cấu trúc đối xứng: Bật đúng nhóm UI của phe tung chiêu, tắt nhóm UI của phe còn lại
        if (allyRawRoot != null) allyRawRoot.SetActive(!isEnemy);
        if (allyBorderRoot != null) allyBorderRoot.SetActive(!isEnemy);

        if (enemyRawRoot != null)
        {
            enemyRawRoot.SetActive(isEnemy);
            if (isEnemy)
            {
                foreach (Transform child in enemyRawRoot.transform)
                {
                    child.gameObject.SetActive(true);
                }
            }
        }
        if (enemyBorderRoot != null) enemyBorderRoot.SetActive(isEnemy);

        // 2. Gán Avatar chân dung vào đúng Image
        if (avatarSprite != null)
        {
            if (isEnemy)
            {
                if (portraitImageEnemy != null)
                {
                    portraitImageEnemy.sprite = avatarSprite;
                    portraitImageEnemy.enabled = true;
                }
            }
            else
            {
                if (portraitImage != null)
                {
                    portraitImage.sprite = avatarSprite;
                    portraitImage.enabled = true;
                }
            }
        }

        // 3. Kích hoạt hiển thị Panel tổng
        SetPanelVisible(true);

        // 4. Điều khiển Animator Blend Tree qua parameter float: Team
        //    Team = 0 (Ally / Xanh) -> Blend Tree chạy Started.anim
        //    Team = 1 (Enemy / Đỏ) -> Blend Tree chạy Started_Red.anim
        if (panelAnimator != null)
        {
            panelAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;

            float teamVal = isEnemy ? enemyTeamValue : allyTeamValue; // 1 = Enemy, 0 = Ally
            panelAnimator.SetFloat(teamParameterName, teamVal);

            // Bắt buộc gọi phát State Blend Tree từ đầu frame 0
            if (!string.IsNullOrEmpty(blendTreeStateName))
            {
                panelAnimator.Play(blendTreeStateName, 0, 0f);
            }
            panelAnimator.Update(0f);
        }

        // 5. Bắt đầu đếm ngược thời gian thực để tự động ẩn (mặc định 2s)
        float duration = customDuration ?? displayDuration;
        if (hideCoroutine != null) StopCoroutine(hideCoroutine);
        hideCoroutine = StartCoroutine(HideAfterDelayRoutine(duration));
    }

    /// <summary>
    /// Ẩn Panel Cut-In ngay lập tức.
    /// </summary>
    public void HideImmediate()
    {
        if (hideCoroutine != null)
        {
            StopCoroutine(hideCoroutine);
            hideCoroutine = null;
        }

        SetPanelVisible(false);
    }

    private void HandleUltimateStarted(HeroCombatController caster, float cinematicDuration)
    {
        PlayCutIn(caster, cinematicDuration > 0f ? cinematicDuration : displayDuration);
    }

    private void HandleUltimateEnded()
    {
        HideImmediate();
    }

    private IEnumerator HideAfterDelayRoutine(float duration)
    {
        yield return new WaitForSecondsRealtime(duration);
        SetPanelVisible(false);
        hideCoroutine = null;
    }

    private void SetPanelVisible(bool visible)
    {
        if (visualRoot != null && visualRoot != gameObject)
        {
            visualRoot.SetActive(visible);
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.blocksRaycasts = visible;
            canvasGroup.interactable = visible;
        }
        else if (visualRoot == null)
        {
            var canvas = GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.enabled = visible;
            }
        }
    }

    // ── CÔNG CỤ TEST TRONG INSPECTOR ─────────────────────────────────────────
    [ContextMenu("⚡ Test Phe Ta (Ally - Team 0)")]
    public void TestAlly()
    {
        EnsureComponents();

        if (allyRawRoot != null) allyRawRoot.SetActive(true);
        if (allyBorderRoot != null) allyBorderRoot.SetActive(true);
        if (enemyRawRoot != null) enemyRawRoot.SetActive(false);
        if (enemyBorderRoot != null) enemyBorderRoot.SetActive(false);

        SetPanelVisible(true);

        if (panelAnimator != null)
        {
            panelAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            panelAnimator.SetFloat(teamParameterName, allyTeamValue); // Team = 0 -> Blend Tree phát Started
            if (!string.IsNullOrEmpty(blendTreeStateName))
            {
                panelAnimator.Play(blendTreeStateName, 0, 0f);
            }
            panelAnimator.Update(0f);
        }

        if (hideCoroutine != null) StopCoroutine(hideCoroutine);
        hideCoroutine = StartCoroutine(HideAfterDelayRoutine(displayDuration));
    }

    [ContextMenu("⚡ Test Phe Địch (Enemy - Team 1)")]
    public void TestEnemy()
    {
        EnsureComponents();

        if (enemyRawRoot != null)
        {
            enemyRawRoot.SetActive(true);
            foreach (Transform child in enemyRawRoot.transform)
            {
                child.gameObject.SetActive(true);
            }
        }
        if (enemyBorderRoot != null) enemyBorderRoot.SetActive(true);
        if (allyRawRoot != null) allyRawRoot.SetActive(false);
        if (allyBorderRoot != null) allyBorderRoot.SetActive(false);

        SetPanelVisible(true);

        if (panelAnimator != null)
        {
            panelAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            panelAnimator.SetFloat(teamParameterName, enemyTeamValue); // Team = 1 -> Blend Tree phát Started_Red
            if (!string.IsNullOrEmpty(blendTreeStateName))
            {
                panelAnimator.Play(blendTreeStateName, 0, 0f);
            }
            panelAnimator.Update(0f);
        }

        if (hideCoroutine != null) StopCoroutine(hideCoroutine);
        hideCoroutine = StartCoroutine(HideAfterDelayRoutine(displayDuration));
    }

    [ContextMenu("Ẩn Panel")]
    public void TestHide()
    {
        HideImmediate();
    }
}
