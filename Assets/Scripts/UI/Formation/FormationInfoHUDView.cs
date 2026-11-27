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

    public event Action OnAutoDeployRequested;
    public event Action OnClearAllRequested;
    public event Action OnSaveFormationRequested;
    public event Action OnBackRequested;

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
        Button backBtn)
    {
        if (combatPowerText == null) combatPowerText = cpText;
        if (heroCountText == null) heroCountText = countText;
        if (autoDeployButton == null) autoDeployButton = autoBtn;
        if (clearAllButton == null) clearAllButton = clearBtn;
        if (saveFormationButton == null) saveFormationButton = saveBtn;
        if (saveButtonText == null) saveButtonText = saveBtnText;
        if (backButton == null) backButton = backBtn;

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
    }

    private void HandleAutoDeployClicked() => OnAutoDeployRequested?.Invoke();
    private void HandleClearAllClicked() => OnClearAllRequested?.Invoke();
    private void HandleSaveFormationClicked() => OnSaveFormationRequested?.Invoke();
    private void HandleBackClicked() => OnBackRequested?.Invoke();

    public void RenderHUD(long currentBoardCp, int occupiedCount, int maxHeroes, bool isSaving, bool hasUnsavedChanges)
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
    }
}
