using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Quản lý hiển thị giao diện Bảng Thông Tin Đội Hình (PanelHeroInfoHUD) trong màn hình SetupGrid theo chuẩn MVC 5 lớp.
/// <para>
/// - Giữ tham chiếu các thành phần UI (`TMP_Text`, `Button`).
/// - Cung cấp hàm <see cref="RenderHUD"/> để <see cref="FormationInfoHUDController"/> cập nhật dữ liệu hiển thị.
/// - Phát sự kiện thao tác người dùng (`OnAutoDeployClicked`, `OnClearAllClicked`, `OnSaveFormationClicked`, `OnBackClicked`).
/// </para>
/// </summary>
public class FormationInfoHUDView : MonoBehaviour
{
    [Header("── Tham Chiếu Text Thông Tin ────────────────────")]
    [SerializeField] private TMP_Text combatPowerText;
    [SerializeField] private TMP_Text heroCountText;

    [Header("── Tham Chiếu Các Nút Chức Năng ─────────────────")]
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

    [Header("── Màu Trạng Thái Nút Đội Hình ──────────────────")]
    [SerializeField] private Color selectedTeamColor = new Color(1f, 0.82f, 0.25f, 1f);
    [SerializeField] private Color activeDefaultTeamColor = new Color(0.55f, 0.9f, 1f, 1f);
    [SerializeField] private Color normalTeamColor = Color.white;

    public event Action OnAutoDeployRequested;
    public event Action OnClearAllRequested;
    public event Action OnSaveFormationRequested;
    public event Action OnBackRequested;
    public event Action<int> OnTeamSelected;
    public event Action OnSetDefaultTeamRequested;

    public Button AutoDeployButton => autoDeployButton;
    public Button SaveFormationButton => saveFormationButton;
    public Button BackButton => backButton;

    private void Awake()
    {
        AutoBindReferences();
        RegisterButtonListeners();
    }

    public void SyncReferencesFromController(
        TMP_Text cpText,
        TMP_Text countText,
        Button autoBtn,
        Button clearBtn,
        Button saveBtn,
        TMP_Text saveBtnText,
        Button backBtn,
        Button team1Btn = null,
        Button team2Btn = null,
        Button team3Btn = null,
        Button setDefaultBtn = null,
        TMP_Text setDefaultBtnText = null)
    {
        if (combatPowerText == null) combatPowerText = cpText;
        if (heroCountText == null) heroCountText = countText;
        if (autoDeployButton == null) autoDeployButton = autoBtn;
        if (clearAllButton == null) clearAllButton = clearBtn;
        if (saveFormationButton == null) saveFormationButton = saveBtn;
        if (saveButtonText == null) saveButtonText = saveBtnText;
        if (backButton == null) backButton = backBtn;
        if (team1Button == null) team1Button = team1Btn;
        if (team2Button == null) team2Button = team2Btn;
        if (team3Button == null) team3Button = team3Btn;
        if (setDefaultTeamButton == null) setDefaultTeamButton = setDefaultBtn;
        if (setDefaultTeamButtonText == null) setDefaultTeamButtonText = setDefaultBtnText;

        AutoBindReferences();
        RegisterButtonListeners();
    }

    public void AutoBindReferences()
    {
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
            else if (saveFormationButton == null && (label.Contains("Lưu đội hình") || label.Contains("Đang lưu")))
            {
                saveFormationButton = btn;
                if (saveButtonText == null) saveButtonText = btnTmp;
            }
            else if (team1Button == null && label == "1")
            {
                team1Button = btn;
            }
            else if (team2Button == null && label == "2")
            {
                team2Button = btn;
            }
            else if (team3Button == null && label == "3")
            {
                team3Button = btn;
            }
            else if (setDefaultTeamButton == null && (label.Contains("Đặt mặc định") || label.Contains("Đang mặc định")))
            {
                setDefaultTeamButton = btn;
                if (setDefaultTeamButtonText == null) setDefaultTeamButtonText = btnTmp;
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

        if (setDefaultTeamButton != null && setDefaultTeamButtonText == null)
        {
            setDefaultTeamButtonText = setDefaultTeamButton.GetComponentInChildren<TMP_Text>(true);
        }
    }

    public void RegisterButtonListeners()
    {
        if (autoDeployButton != null)
        {
            autoDeployButton.onClick.RemoveListener(HandleAutoDeployClicked);
            autoDeployButton.onClick.AddListener(HandleAutoDeployClicked);
        }

        if (clearAllButton != null)
        {
            clearAllButton.onClick.RemoveListener(HandleClearAllClicked);
            clearAllButton.onClick.AddListener(HandleClearAllClicked);
        }

        if (saveFormationButton != null)
        {
            saveFormationButton.onClick.RemoveListener(HandleSaveFormationClicked);
            saveFormationButton.onClick.AddListener(HandleSaveFormationClicked);
        }

        if (backButton != null)
        {
            backButton.onClick.RemoveListener(HandleBackClicked);
            backButton.onClick.AddListener(HandleBackClicked);
        }

        if (team1Button != null)
        {
            team1Button.onClick.RemoveListener(HandleTeam1Clicked);
            team1Button.onClick.AddListener(HandleTeam1Clicked);
        }

        if (team2Button != null)
        {
            team2Button.onClick.RemoveListener(HandleTeam2Clicked);
            team2Button.onClick.AddListener(HandleTeam2Clicked);
        }

        if (team3Button != null)
        {
            team3Button.onClick.RemoveListener(HandleTeam3Clicked);
            team3Button.onClick.AddListener(HandleTeam3Clicked);
        }

        if (setDefaultTeamButton != null)
        {
            setDefaultTeamButton.onClick.RemoveListener(HandleSetDefaultTeamClicked);
            setDefaultTeamButton.onClick.AddListener(HandleSetDefaultTeamClicked);
        }
    }

    private void HandleAutoDeployClicked() => OnAutoDeployRequested?.Invoke();
    private void HandleClearAllClicked() => OnClearAllRequested?.Invoke();
    private void HandleSaveFormationClicked() => OnSaveFormationRequested?.Invoke();
    private void HandleBackClicked() => OnBackRequested?.Invoke();
    private void HandleTeam1Clicked() => OnTeamSelected?.Invoke(1);
    private void HandleTeam2Clicked() => OnTeamSelected?.Invoke(2);
    private void HandleTeam3Clicked() => OnTeamSelected?.Invoke(3);
    private void HandleSetDefaultTeamClicked() => OnSetDefaultTeamRequested?.Invoke();

    public void RenderHUD(
        long currentBoardCp,
        int occupiedCount,
        int maxHeroes,
        bool isSaving,
        bool hasUnsavedChanges,
        int selectedTeamIndex = 1,
        int activeTeamIndex = 1,
        bool isArenaMode = false)
    {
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

        if (saveFormationButton != null)
        {
            saveFormationButton.interactable = !isSaving && occupiedCount >= 1 && hasUnsavedChanges;
        }

        if (saveButtonText != null)
        {
            saveButtonText.text = isSaving ? "Đang lưu..." : "Lưu đội hình";
        }

        SetTeamTabsVisible(!isArenaMode);
        if (!isArenaMode)
        {
            UpdateTeamTabButton(team1Button, 1, selectedTeamIndex, activeTeamIndex, isSaving);
            UpdateTeamTabButton(team2Button, 2, selectedTeamIndex, activeTeamIndex, isSaving);
            UpdateTeamTabButton(team3Button, 3, selectedTeamIndex, activeTeamIndex, isSaving);
        }

        bool isAlreadyDefault = selectedTeamIndex == activeTeamIndex;
        if (setDefaultTeamButton != null)
        {
            setDefaultTeamButton.gameObject.SetActive(!isArenaMode);
            setDefaultTeamButton.interactable = !isSaving && occupiedCount >= 1 && !isAlreadyDefault;
        }

        if (setDefaultTeamButtonText != null)
        {
            setDefaultTeamButtonText.text = isSaving
                ? "Đang lưu..."
                : (isAlreadyDefault ? "Đang mặc định" : "Đặt mặc định");
        }
    }

    private void SetTeamTabsVisible(bool visible)
    {
        if (team1Button != null && team1Button.transform.parent != null &&
            team1Button.transform.parent.name != "PanelHeroInfoHUD")
        {
            team1Button.transform.parent.gameObject.SetActive(visible);
            return;
        }

        if (team1Button != null) team1Button.gameObject.SetActive(visible);
        if (team2Button != null) team2Button.gameObject.SetActive(visible);
        if (team3Button != null) team3Button.gameObject.SetActive(visible);
    }

    private void UpdateTeamTabButton(Button btn, int teamIndex, int selectedTeamIndex, int activeTeamIndex, bool isSaving)
    {
        if (btn == null) return;
        btn.interactable = !isSaving;

        if (btn.targetGraphic != null)
        {
            if (teamIndex == selectedTeamIndex)
            {
                btn.targetGraphic.color = selectedTeamColor;
            }
            else if (teamIndex == activeTeamIndex)
            {
                btn.targetGraphic.color = activeDefaultTeamColor;
            }
            else
            {
                btn.targetGraphic.color = normalTeamColor;
            }
        }
    }
}
