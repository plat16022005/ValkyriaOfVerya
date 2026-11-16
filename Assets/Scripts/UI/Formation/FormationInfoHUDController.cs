using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// [UI Controller] Quản lý bảng Thông Tin Đội Hình (PanelHeroInfoHUD) trong màn hình SetupGrid.
/// <para>
/// - Hiển thị Lực Chiến đội hình đang xếp trên sân theo thời gian thực.
/// - Hiển thị Số lượng tướng đang xuất trận (VD: "Số lượng: 1/5").
/// - Xử lý 3 nút chức năng: "Xếp tự động", "Xóa tất cả", "Lưu đội hình" và nút Quay lại (Back).
/// - Nút "Lưu đội hình" chỉ sáng lên (interactable = true) khi đội hình trên sân có sự thay đổi so với bản đã lưu trên Firebase; ngược lại sẽ bị vô hiệu hóa (disabled).
/// </para>
/// </summary>
public class FormationInfoHUDController : MonoBehaviour
{
    [Header("── Tham Chiếu Bộ Điều Phối Lưới ─────────────────")]
    [SerializeField] private FormationGridController gridController;

    [Header("── Tham Chiếu Text Thông Tin ────────────────────")]
    [Tooltip("Text hiển thị Lực chiến đội hình hiện tại")]
    [SerializeField] private TMP_Text combatPowerText;

    [Tooltip("Text hiển thị Số lượng tướng trên sân (VD: Số lượng: 1/5)")]
    [SerializeField] private TMP_Text heroCountText;

    [Header("── Tham Chiếu Các Nút Chức Năng ─────────────────")]
    [Tooltip("Nút Xếp tự động")]
    [SerializeField] private Button autoDeployButton;

    [Tooltip("Nút Xóa tất cả tướng trên bàn cờ")]
    [SerializeField] private Button clearAllButton;

    [Tooltip("Nút Lưu đội hình lên Firebase")]
    [SerializeField] private Button saveFormationButton;

    [Tooltip("Text bên trong nút Lưu đội hình")]
    [SerializeField] private TMP_Text saveButtonText;

    [Tooltip("Nút Quay lại Lobby")]
    [SerializeField] private Button backButton;

    [Header("── Cấu Hình Điều Hướng ──────────────────────────")]
    [SerializeField] private string lobbySceneName = "LobbyScene";

    private bool isSaving = false;

    private void Awake()
    {
        AutoBindReferences();
        RegisterButtonListeners();
    }

    private void OnEnable()
    {
        AutoBindReferences();

        if (gridController != null)
        {
            gridController.OnFormationChanged -= RefreshHUD;
            gridController.OnFormationChanged += RefreshHUD;
        }

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnAllDataLoaded -= RefreshHUD;
            PlayerDataManager.Instance.OnAllDataLoaded += RefreshHUD;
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
        }
    }

    /// <summary>
    /// Tự động dò tìm các Text và Button trong PanelHeroInfoHUD nếu chưa kéo vào Inspector.
    /// </summary>
    public void AutoBindReferences()
    {
        if (gridController == null)
        {
            gridController = FormationGridController.Instance ?? FindAnyObjectByType<FormationGridController>();
        }

        Transform root = transform;
        if (root.name != "PanelHeroInfoHUD")
        {
            var sceneRoots = gameObject.scene.GetRootGameObjects();
            for (int i = 0; i < sceneRoots.Length; i++)
            {
                var canvases = sceneRoots[i].GetComponentsInChildren<Canvas>(true);
                for (int c = 0; c < canvases.Length; c++)
                {
                    var foundPanel = canvases[c].transform.Find("PanelHeroInfoHUD");
                    if (foundPanel != null)
                    {
                        root = foundPanel;
                        break;
                    }
                }
                if (root.name == "PanelHeroInfoHUD") break;
            }
        }

        // 1. Tự động tìm các TMP_Text
        var allTexts = root.GetComponentsInChildren<TMP_Text>(true);
        foreach (var tmp in allTexts)
        {
            if (tmp == null) continue;
            string objName = tmp.gameObject.name;
            string content = tmp.text ?? string.Empty;

            if (heroCountText == null && (objName == "CountHero" || content.Contains("Số lượng")))
            {
                heroCountText = tmp;
            }
            else if (combatPowerText == null && content.Contains("Lực chiến"))
            {
                combatPowerText = tmp;
            }
        }

        // 2. Tự động tìm các Button
        var allButtons = root.GetComponentsInChildren<Button>(true);
        foreach (var btn in allButtons)
        {
            if (btn == null) continue;
            var btnTmp = btn.GetComponentInChildren<TMP_Text>(true);
            string label = btnTmp != null && btnTmp.text != null ? btnTmp.text.Trim() : string.Empty;

            if (autoDeployButton == null && label.Contains("Xếp tự động"))
            {
                autoDeployButton = btn;
            }
            else if (clearAllButton == null && label.Contains("Xóa tất cả"))
            {
                clearAllButton = btn;
            }
            else if (saveFormationButton == null && (label.Contains("Lưu đội hình") || label.Contains("Đang lưu") || btn.gameObject.name == "Button (2)"))
            {
                saveFormationButton = btn;
                if (saveButtonText == null) saveButtonText = btnTmp;
            }
            else if (backButton == null && btnTmp == null && btn.transform.parent == root)
            {
                backButton = btn;
            }
        }

        if (saveFormationButton != null && saveButtonText == null)
        {
            saveButtonText = saveFormationButton.GetComponentInChildren<TMP_Text>(true);
        }
    }

    private void RegisterButtonListeners()
    {
        if (autoDeployButton != null)
        {
            autoDeployButton.onClick.RemoveListener(OnAutoDeployClicked);
            autoDeployButton.onClick.AddListener(OnAutoDeployClicked);
        }

        if (clearAllButton != null)
        {
            clearAllButton.onClick.RemoveListener(OnClearAllClicked);
            clearAllButton.onClick.AddListener(OnClearAllClicked);
        }

        if (saveFormationButton != null)
        {
            saveFormationButton.onClick.RemoveListener(OnSaveFormationClicked);
            saveFormationButton.onClick.AddListener(OnSaveFormationClicked);
        }

        if (backButton != null)
        {
            backButton.onClick.RemoveListener(OnBackClicked);
            backButton.onClick.AddListener(OnBackClicked);
        }
    }

    /// <summary>
    /// Cập nhật toàn bộ giao diện: Lực chiến, Số lượng tướng và trạng thái Sáng/Mờ của nút Lưu đội hình.
    /// </summary>
    public void RefreshHUD()
    {
        if (gridController == null)
        {
            gridController = FormationGridController.Instance ?? FindAnyObjectByType<FormationGridController>();
            if (gridController == null) return;
        }

        int occupiedCount = gridController.GetOccupiedCount();
        int maxHeroes = gridController.MaxHeroes;
        long currentBoardCp = gridController.GetCurrentBoardCombatPower();
        bool hasUnsavedChanges = gridController.HasUnsavedChanges();

        if (combatPowerText != null)
        {
            combatPowerText.text = $"Lực chiến: {currentBoardCp:N0}";
        }

        if (heroCountText != null)
        {
            heroCountText.text = $"Số lượng: {occupiedCount}/{maxHeroes}";
        }

        if (clearAllButton != null)
        {
            clearAllButton.interactable = !isSaving && occupiedCount > 0;
        }

        if (autoDeployButton != null)
        {
            autoDeployButton.interactable = !isSaving;
        }

        // Nút Lưu đội hình chỉ sáng lên khi có ít nhất 1 nhân vật trong trận, có sự thay đổi và không đang lưu
        if (saveFormationButton != null)
        {
            saveFormationButton.interactable = !isSaving && occupiedCount >= 1 && hasUnsavedChanges;
        }

        if (saveButtonText != null && !isSaving)
        {
            saveButtonText.text = "Lưu đội hình";
        }
    }

    private void OnAutoDeployClicked()
    {
        if (isSaving || gridController == null) return;
        gridController.AutoDeployTopHeroes();
    }

    private void OnClearAllClicked()
    {
        if (isSaving || gridController == null) return;
        gridController.ClearBoardOnly();
    }

    private void OnSaveFormationClicked()
    {
        if (isSaving || gridController == null) return;
        if (gridController.GetOccupiedCount() < 1)
        {
            Debug.LogWarning("⚠️ [FormationInfoHUD] Đội hình phải có ít nhất 1 nhân vật trong trận mới có thể lưu!");
            RefreshHUD();
            return;
        }
        if (!gridController.HasUnsavedChanges())
        {
            RefreshHUD();
            return;
        }

        isSaving = true;
        if (saveFormationButton != null)
        {
            saveFormationButton.interactable = false;
        }
        if (saveButtonText != null)
        {
            saveButtonText.text = "Đang lưu...";
        }

        gridController.SaveCurrentFormation(
            onSuccess: () =>
            {
                isSaving = false;
                RefreshHUD();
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
        string targetLobby = !string.IsNullOrEmpty(lobbySceneName) ? lobbySceneName : AdditiveSceneNavigator.DEFAULT_HOST_SCENE;
        AdditiveSceneNavigator.Instance.CloseSubScene(gameObject.scene.name, targetLobby);
    }
}

