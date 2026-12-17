using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [Controller] Điều khiển nút Tạm Dừng (Pause) và bảng <see cref="BattlePausePanelView"/> trên <c>BattleScene</c>.
/// <para>
/// - Khi nhấn Pause (hoặc phím Escape): Tạm dừng trận đấu (<c>Time.timeScale = 0f</c>) và mở <c>PanelPause</c>.
/// - Hỗ trợ 3 hành động: Tiếp tục (Resume), Đánh lại (Restart) và Thoát trận đấu (Exit về LobbyScene).
/// - Tự động reset trạng thái nút khi trận đấu mới bắt đầu hoặc khi restart tại chỗ.
/// </para>
/// </summary>
public class BattlePauseController : MonoBehaviour
{
    public static BattlePauseController Instance { get; private set; }

    [Header("── Tham Chiếu Nút & View ────────────────────────────")]
    [SerializeField] private Button uiButton;
    [SerializeField] private ActionButton actionButton;
    [SerializeField] private BattlePausePanelView pausePanelView;

    [Header("── Phím Tắt ─────────────────────────────────────────")]
    [SerializeField] private KeyCode pauseHotkey = KeyCode.Escape;

    private bool isPaused;
    private bool isLocked;

    public bool IsPaused => isPaused;
    public bool IsLocked => isLocked;

    private void Awake()
    {
        Instance = this;
        EnsureReferences();
        ResetButtonVisualOnly();
    }

    private void OnEnable()
    {
        EnsureReferences();
        BindButtonEvents();
        BindViewEvents();
        ConnectToBattleController(CombatBattleController.Instance);
    }

    private void Start()
    {
        EnsureReferences();
        BindButtonEvents();
        BindViewEvents();
        ConnectToBattleController(CombatBattleController.Instance);
        ResetForNewBattle();
    }

    private void Update()
    {
        if (!isLocked && pauseHotkey != KeyCode.None && Input.GetKeyDown(pauseHotkey))
        {
            TogglePause();
        }
    }

    private void OnDisable()
    {
        UnbindButtonEvents();
        UnbindViewEvents();
        DisconnectFromBattleController(CombatBattleController.Instance);
    }

    private void OnDestroy()
    {
        if (isPaused)
        {
            Time.timeScale = 1f;
            isPaused = false;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void SetLocked(bool locked)
    {
        isLocked = locked;
        EnsureReferences();

        if (actionButton != null)
        {
            actionButton.SetLocked(locked);
        }

        if (uiButton != null)
        {
            uiButton.interactable = !locked;
        }
    }

    public void TogglePause()
    {
        if (isPaused)
        {
            ResumeBattle();
        }
        else
        {
            PauseBattle();
        }
    }

    public void PauseBattle()
    {
        if (isPaused || isLocked) return;
        if (!CanPauseRightNow())
        {
            ResetButtonVisualOnly();
            return;
        }

        EnsureReferences();
        isPaused = true;
        Time.timeScale = 0f;

        if (actionButton != null)
        {
            actionButton.SetOn(true, notify: false);
        }

        string subtitle = BuildStageSubtitle();
        bool canRestart = !ArenaBattleContext.HasActiveArenaMatch || ArenaService.Instance.RemainingAttempts > 0;
        pausePanelView?.Show(subtitle, canRestart);
    }

    public void ResumeBattle()
    {
        if (!isPaused)
        {
            ResetButtonVisualOnly();
            pausePanelView?.Hide();
            return;
        }

        isPaused = false;
        pausePanelView?.Hide();
        ResetButtonVisualOnly();
        Time.timeScale = SpeedUpController.ResumeTimeScale;
    }

    public void ResetForNewBattle()
    {
        isPaused = false;
        EnsureReferences();
        pausePanelView?.Hide();
        ResetButtonVisualOnly();

        if (Time.timeScale <= 0f)
        {
            Time.timeScale = SpeedUpController.ResumeTimeScale;
        }
    }

    private bool CanPauseRightNow()
    {
        if (BattleResultController.Instance != null && BattleResultController.Instance.IsResultPanelOpen)
        {
            return false;
        }

        var battleCtrl = CombatBattleController.Instance;
        if (battleCtrl == null || battleCtrl.CurrentBattleState != BattleState.InProgress)
        {
            return false;
        }

        return true;
    }

    private void HandleActionButtonToggleChanged(bool isOn)
    {
        if (isLocked)
        {
            ResetButtonVisualOnly();
            return;
        }

        if (isOn && !isPaused)
        {
            PauseBattle();
        }
        else if (!isOn && isPaused)
        {
            ResumeBattle();
        }
    }

    private void HandleUiButtonClick()
    {
        if (isLocked) return;
        TogglePause();
    }

    private void HandleResumeClicked()
    {
        ResumeBattle();
    }

    private void HandleRestartClicked()
    {
        pausePanelView?.SetButtonsInteractable(false);
        isPaused = false;
        pausePanelView?.Hide();
        ResetButtonVisualOnly();
        Time.timeScale = SpeedUpController.ResumeTimeScale;

        if (BattleResultController.Instance != null)
        {
            BattleResultController.Instance.RequestReplayFromPause();
            return;
        }

        var battleCtrl = CombatBattleController.Instance;
        if (battleCtrl != null)
        {
            battleCtrl.SetupBattlefieldFromSavedFormation();
            battleCtrl.StartBattle();
        }
    }

    private void HandleExitClicked()
    {
        pausePanelView?.SetButtonsInteractable(false);
        isPaused = false;
        pausePanelView?.Hide();
        ResetButtonVisualOnly();
        Time.timeScale = 1f;

        if (BattleResultController.Instance != null)
        {
            BattleResultController.Instance.ExitBattleToLobbyFromPause();
            return;
        }

        SceneManager.LoadScene("LobbyScene");
    }

    private void HandleBattlefieldPrepared()
    {
        ResetForNewBattle();
    }

    private void HandleBattleEnded(BattleState _)
    {
        if (isPaused)
        {
            ResumeBattle();
        }
        else
        {
            ResetButtonVisualOnly();
        }
    }

    private void ResetButtonVisualOnly()
    {
        if (actionButton != null)
        {
            actionButton.SetOn(false, notify: false);
        }
    }

    private string BuildStageSubtitle()
    {
        if (ArenaBattleContext.HasActiveArenaMatch)
        {
            return "Đấu trường PvP";
        }

        if (CampaignBattleContext.ActiveStageConfig != null && !string.IsNullOrWhiteSpace(CampaignBattleContext.ActiveStageConfig.stageId))
        {
            return $"Chiến dịch - Ải {CampaignBattleContext.ActiveStageConfig.stageId}";
        }

        if (!string.IsNullOrWhiteSpace(CampaignBattleContext.ActiveStageId))
        {
            return $"Chiến dịch - Ải {CampaignBattleContext.ActiveStageId}";
        }

        if (BattleResultController.Instance != null && !string.IsNullOrWhiteSpace(BattleResultController.Instance.ActiveStageId))
        {
            return $"Chiến dịch - Ải {BattleResultController.Instance.ActiveStageId}";
        }

        return "Trận đấu đang tạm dừng";
    }

    private void EnsureReferences()
    {
        if (uiButton == null)
        {
            uiButton = GetComponent<Button>() ?? GetComponentInChildren<Button>(true);
        }

        if (actionButton == null)
        {
            actionButton = GetComponent<ActionButton>() ?? GetComponentInChildren<ActionButton>(true);
        }

        if (pausePanelView == null)
        {
            pausePanelView = FindFirstObjectByType<BattlePausePanelView>(FindObjectsInactive.Include);
        }

        if (pausePanelView == null)
        {
            pausePanelView = gameObject.AddComponent<BattlePausePanelView>();
        }
    }

    private void BindButtonEvents()
    {
        UnbindButtonEvents();

        if (actionButton != null)
        {
            actionButton.OnToggleChanged += HandleActionButtonToggleChanged;
        }
        else if (uiButton != null)
        {
            uiButton.onClick.AddListener(HandleUiButtonClick);
        }
    }

    private void UnbindButtonEvents()
    {
        if (actionButton != null)
        {
            actionButton.OnToggleChanged -= HandleActionButtonToggleChanged;
        }

        if (uiButton != null)
        {
            uiButton.onClick.RemoveListener(HandleUiButtonClick);
        }
    }

    private void BindViewEvents()
    {
        if (pausePanelView == null) return;
        UnbindViewEvents();

        pausePanelView.OnResumeClicked += HandleResumeClicked;
        pausePanelView.OnRestartClicked += HandleRestartClicked;
        pausePanelView.OnExitClicked += HandleExitClicked;
    }

    private void UnbindViewEvents()
    {
        if (pausePanelView == null) return;

        pausePanelView.OnResumeClicked -= HandleResumeClicked;
        pausePanelView.OnRestartClicked -= HandleRestartClicked;
        pausePanelView.OnExitClicked -= HandleExitClicked;
    }

    private void ConnectToBattleController(CombatBattleController battleCtrl)
    {
        if (battleCtrl == null) return;

        battleCtrl.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
        battleCtrl.OnBattlefieldPrepared += HandleBattlefieldPrepared;

        battleCtrl.OnBattleEnded -= HandleBattleEnded;
        battleCtrl.OnBattleEnded += HandleBattleEnded;
    }

    private void DisconnectFromBattleController(CombatBattleController battleCtrl)
    {
        if (battleCtrl == null) return;

        battleCtrl.OnBattlefieldPrepared -= HandleBattlefieldPrepared;
        battleCtrl.OnBattleEnded -= HandleBattleEnded;
    }
}
