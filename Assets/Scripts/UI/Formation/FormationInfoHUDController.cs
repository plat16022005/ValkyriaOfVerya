using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [Controller] Điều phối bảng Thông Tin Đội Hình (PanelHeroInfoHUD) trong màn hình SetupGrid theo chuẩn MVC 5 lớp:
/// - Lắng nghe sự kiện từ <see cref="FormationInfoHUDView"/> và <see cref="FormationGridController"/>.
/// - Tính toán trạng thái đội hình và ra lệnh cho <see cref="FormationInfoHUDView"/> hiển thị.
/// - Bảo toàn các `[SerializeField]` đang được serialize trong `SetupGrid.unity` bằng cách tự động đồng bộ sang <see cref="FormationInfoHUDView"/>.
/// </summary>
public class FormationInfoHUDController : MonoBehaviour
{
    [Header("── Tham Chiếu View & Bộ Điều Phối Lưới ──────────")]
    [SerializeField] private FormationInfoHUDView view;
    [SerializeField] private FormationGridController gridController;

    [Header("── Tham Chiếu UI (Bảo toàn Scene Serialization) ──")]
    [SerializeField] private TMP_Text combatPowerText;
    [SerializeField] private TMP_Text heroCountText;
    [SerializeField] private Button autoDeployButton;
    [SerializeField] private Button clearAllButton;
    [SerializeField] private Button saveFormationButton;
    [SerializeField] private TMP_Text saveButtonText;
    [SerializeField] private Button backButton;

    [Header("── Tham Chiếu Nút Đổi Đội Hình (1, 2, 3) & Đặt Mặc Định ──")]
    [SerializeField] private Button team1Button;
    [SerializeField] private Button team2Button;
    [SerializeField] private Button team3Button;
    [SerializeField] private Button setDefaultTeamButton;
    [SerializeField] private TMP_Text setDefaultTeamButtonText;

    [Header("── Cấu Hình Điều Hướng ──────────────────────────")]
    [SerializeField] private string lobbySceneName = "LobbyScene";

    private bool isSaving = false;

    public event Action OnFormationSaved;

    public Button AutoDeployButton
    {
        get
        {
            if (autoDeployButton == null) EnsureViewAndReferences();
            return autoDeployButton != null ? autoDeployButton : (view != null ? view.AutoDeployButton : null);
        }
    }

    public Button SaveFormationButton
    {
        get
        {
            if (saveFormationButton == null) EnsureViewAndReferences();
            return saveFormationButton != null ? saveFormationButton : (view != null ? view.SaveFormationButton : null);
        }
    }

    public Button BackButton
    {
        get
        {
            if (backButton == null) EnsureViewAndReferences();
            return backButton != null ? backButton : (view != null ? view.BackButton : null);
        }
    }

    private void Awake()
    {
        EnsureViewAndReferences();
        BindViewEvents();
    }

    private void OnEnable()
    {
        EnsureViewAndReferences();
        BindViewEvents();

        if (gridController != null)
        {
            gridController.OnFormationChanged -= RefreshHUD;
            gridController.OnFormationChanged += RefreshHUD;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnAllDataLoaded -= RefreshHUD;
            PlayerDataManager.Instance.OnAllDataLoaded += RefreshHUD;
            PlayerDataManager.Instance.OnFormationUpdated -= HandleFormationUpdated;
            PlayerDataManager.Instance.OnFormationUpdated += HandleFormationUpdated;
        }

        RefreshHUD();
    }

    private void Start()
    {
        if (gridController != null)
        {
            gridController.OnFormationChanged -= RefreshHUD;
            gridController.OnFormationChanged += RefreshHUD;
        }

        RefreshHUD();
    }

    private void OnDisable()
    {
        if (gridController != null)
        {
            gridController.OnFormationChanged -= RefreshHUD;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnAllDataLoaded -= RefreshHUD;
            PlayerDataManager.Instance.OnFormationUpdated -= HandleFormationUpdated;
        }
    }

    private void OnDestroy()
    {
        UnbindViewEvents();
    }

    private void HandleFormationUpdated(PlayerFormationDocument _) => RefreshHUD();

    private void EnsureViewAndReferences()
    {
        if (gridController == null)
        {
            gridController = FormationGridController.Instance ?? FindAnyObjectByType<FormationGridController>();
        }

        if (view == null)
        {
            view = GetComponent<FormationInfoHUDView>() ?? gameObject.AddComponent<FormationInfoHUDView>();
        }

        view.SyncReferencesFromController(
            combatPowerText,
            heroCountText,
            autoDeployButton,
            clearAllButton,
            saveFormationButton,
            saveButtonText,
            backButton,
            team1Button,
            team2Button,
            team3Button,
            setDefaultTeamButton,
            setDefaultTeamButtonText);
    }

    private void BindViewEvents()
    {
        if (view == null) return;
        UnbindViewEvents();

        view.OnAutoDeployRequested += OnAutoDeployClicked;
        view.OnClearAllRequested += OnClearAllClicked;
        view.OnSaveFormationRequested += OnSaveFormationClicked;
        view.OnBackRequested += OnBackClicked;
        view.OnTeamSelected += OnTeamSelected;
        view.OnSetDefaultTeamRequested += OnSetDefaultTeamClicked;
    }

    private void UnbindViewEvents()
    {
        if (view == null) return;

        view.OnAutoDeployRequested -= OnAutoDeployClicked;
        view.OnClearAllRequested -= OnClearAllClicked;
        view.OnSaveFormationRequested -= OnSaveFormationClicked;
        view.OnBackRequested -= OnBackClicked;
        view.OnTeamSelected -= OnTeamSelected;
        view.OnSetDefaultTeamRequested -= OnSetDefaultTeamClicked;
    }

    public void AutoBindReferences()
    {
        EnsureViewAndReferences();
    }

    public void RefreshHUD()
    {
        if (gridController == null)
        {
            gridController = FormationGridController.Instance ?? FindAnyObjectByType<FormationGridController>();
            if (gridController == null) return;
        }

        EnsureViewAndReferences();
        if (view == null) return;

        int occupiedCount = gridController.GetOccupiedCount();
        int maxHeroes = gridController.MaxHeroes;
        long currentBoardCp = gridController.GetCurrentBoardCombatPower();
        bool hasUnsavedChanges = gridController.HasUnsavedChanges();
        int selectedTeamIndex = gridController.SelectedTeamIndex;
        int activeTeamIndex = gridController.ActiveTeamIndex;
        bool isArenaMode = gridController.IsArenaMode;

        view.RenderHUD(currentBoardCp, occupiedCount, maxHeroes, isSaving, hasUnsavedChanges, selectedTeamIndex, activeTeamIndex, isArenaMode);
    }

    private void OnTeamSelected(int teamIndex)
    {
        if (isSaving || gridController == null || FormationGridController.HasTutorialDragLock) return;
        gridController.SelectTeam(teamIndex);
    }

    private void OnSetDefaultTeamClicked()
    {
        if (isSaving || gridController == null || FormationGridController.HasTutorialDragLock) return;
        if (gridController.GetOccupiedCount() < 1)
        {
            Debug.LogWarning("⚠️ [FormationInfoHUD] Đội hình phải có ít nhất 1 nhân vật mới có thể đặt làm mặc định!");
            RefreshHUD();
            return;
        }
        if (gridController.IsSelectedTeamActive && !gridController.HasUnsavedChanges())
        {
            RefreshHUD();
            return;
        }

        isSaving = true;
        RefreshHUD();

        int targetTeam = gridController.SelectedTeamIndex;
        gridController.SetSelectedTeamAsDefault(
            onSuccess: () =>
            {
                isSaving = false;
                RefreshHUD();
                Debug.Log($"✅ [FormationInfoHUD] Đã đặt Đội {targetTeam} làm đội hình mặc định trên Firebase thành công!");
            },
            onFailure: err =>
            {
                isSaving = false;
                RefreshHUD();
                Debug.LogWarning($"⚠️ [FormationInfoHUD] Đặt Đội {targetTeam} làm mặc định gặp lỗi: {err}");
            }
        );
    }

    private void OnAutoDeployClicked()
    {
        if (isSaving || gridController == null || FormationGridController.HasTutorialDragLock) return;
        gridController.AutoDeployTopHeroes();
    }

    private void OnClearAllClicked()
    {
        if (isSaving || gridController == null || FormationGridController.HasTutorialDragLock) return;
        gridController.ClearBoardOnly();
    }

    private void OnSaveFormationClicked()
    {
        if (isSaving || gridController == null || FormationGridController.HasTutorialDragLock) return;
        if (gridController.GetOccupiedCount() < 1)
        {
            Debug.LogWarning("⚠️ [FormationInfoHUD] Đội hình phải có ít nhất 1 nhân vật trong trận mới có thể lưu!");
            RefreshHUD();
            return;
        }
        if (!gridController.HasUnsavedChanges())
        {
            RefreshHUD();
            OnFormationSaved?.Invoke();
            return;
        }

        isSaving = true;
        RefreshHUD();

        gridController.SaveCurrentFormation(
            onSuccess: () =>
            {
                isSaving = false;
                RefreshHUD();
                OnFormationSaved?.Invoke();
                Debug.Log("✅ [FormationInfoHUD] Đã lưu đội hình lên Firebase thành công!");
            },
            onFailure: err =>
            {
                isSaving = false;
                RefreshHUD();
                Debug.LogWarning($"⚠️ [FormationInfoHUD] Lưu đội hình lên Server gặp lỗi: {err}");
            }
        );
    }

    private void OnBackClicked()
    {
        if (FormationGridController.HasTutorialDragLock) return;
        ArenaBattleContext.IsEditingArenaFormationInSetupGrid = false;
        string targetLobby = !string.IsNullOrEmpty(lobbySceneName) ? lobbySceneName : AdditiveSceneNavigator.DEFAULT_HOST_SCENE;
        AdditiveSceneNavigator.Instance.CloseSubScene(gameObject.scene.name, targetLobby);
    }
}
