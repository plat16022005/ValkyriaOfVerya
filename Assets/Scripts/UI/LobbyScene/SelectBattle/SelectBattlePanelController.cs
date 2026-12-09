using System;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối Bảng Chọn Chế Độ Chiến Đấu (<c>PanelSelectBattle</c>) theo chuẩn MVC 5 lớp:
/// - Lắng nghe sự kiện chọn chế độ (<c>Story</c>, <c>PvP</c>, <c>Raid</c>) và sự kiện đóng bảng từ <see cref="SelectBattlePanelView"/>.
/// - Khi người chơi bấm vào <c>Story</c> (Cốt truyện), chuyển sang mở <c>PanelStory</c> thông qua <see cref="StoryPanelController"/>.
/// - Khi người chơi bấm <c>Quay lại</c> từ <c>PanelStory</c>, ẩn <c>PanelStory</c> và hiển thị lại sách chọn chế độ.
/// </summary>
public class SelectBattlePanelController : MonoBehaviour
{
    [Tooltip("View của PanelSelectBattle (để trống sẽ tự tìm trên cùng GameObject).")]
    [SerializeField] private SelectBattlePanelView view;

    [Tooltip("Controller của PanelStory (để trống sẽ tự tìm trên PanelStory).")]
    [SerializeField] private StoryPanelController storyController;

    [Tooltip("Controller của PanelBattleArena (để trống sẽ tự tìm trên PanelBattleArena).")]
    [SerializeField] private ArenaPanelController arenaController;

    public event Action OnClosePanelRequested;
    public event Action OnOpenHeroPanelRequested;
    public event Action OnOpenEquipmentPanelRequested;
    public event Action OnOpenInventoryPanelRequested;
    public event Action OnOpenSetupGridRequested;
    public event Action OnOpenArenaSetupGridRequested;

    private void Awake()
    {
        EnsureViewAndSubControllers();
        BindEvents();
    }

    private void OnEnable()
    {
        EnsureViewAndSubControllers();
        BindEvents();

        if (ArenaBattleContext.ReturnToArenaPanelOnLobbyLoad)
        {
            ArenaBattleContext.ReturnToArenaPanelOnLobbyLoad = false;
            OpenArenaMode();
        }
        else if (CampaignBattleContext.ReturnToCampaignPanelOnLobbyLoad)
        {
            OpenStoryMode(CampaignBattleContext.ReturnChapterNumber);
        }
        else if (view != null && view.PanelBattleArena != null && view.PanelBattleArena.activeSelf)
        {
            // Giữ nguyên trạng thái đang mở PanelBattleArena khi quay về từ Scene phụ (như SetupGrid)
            view.SetModeBookVisible(false);
            arenaController?.RefreshArenaData();
        }
        else if (view != null && view.PanelStory != null && view.PanelStory.activeSelf)
        {
            // Giữ nguyên trạng thái đang mở PanelStory khi quay về từ Scene phụ (như SetupGrid)
            view.SetModeBookVisible(false);
            storyController?.RefreshAll();
        }
        else
        {
            ShowModeSelectionBook();
        }
    }

    private void OnDestroy()
    {
        UnbindEvents();
    }

    private void EnsureViewAndSubControllers()
    {
        if (view == null)
        {
            view = GetComponent<SelectBattlePanelView>() ?? gameObject.AddComponent<SelectBattlePanelView>();
        }
        view.AutoFindReferences();
        view.BindUIEvents();

        if (view.PanelStory != null)
        {
            if (view.PanelStory.GetComponent<StoryPanelView>() == null)
            {
                view.PanelStory.AddComponent<StoryPanelView>();
            }
            if (storyController == null)
            {
                storyController = view.PanelStory.GetComponent<StoryPanelController>()
                               ?? view.PanelStory.AddComponent<StoryPanelController>();
            }
        }

        if (view.PanelBattleArena != null)
        {
            if (view.PanelBattleArena.GetComponent<ArenaPanelView>() == null)
            {
                view.PanelBattleArena.AddComponent<ArenaPanelView>();
            }
            if (arenaController == null)
            {
                arenaController = view.PanelBattleArena.GetComponent<ArenaPanelController>()
                               ?? view.PanelBattleArena.AddComponent<ArenaPanelController>();
            }
        }
    }

    private void BindEvents()
    {
        UnbindEvents();

        if (view != null)
        {
            view.OnStoryModeClicked += HandleStoryModeClicked;
            view.OnPvpModeClicked += HandlePvpModeClicked;
            view.OnRaidModeClicked += HandleRaidModeClicked;
            view.OnCloseClicked += HandleCloseClicked;
        }

        if (storyController != null)
        {
            storyController.OnBackToSelectBattleRequested -= HandleBackFromStory;
            storyController.OnBackToSelectBattleRequested += HandleBackFromStory;
            storyController.OnOpenHeroPanelRequested -= HandleStoryOpenHeroRequested;
            storyController.OnOpenHeroPanelRequested += HandleStoryOpenHeroRequested;
            storyController.OnOpenEquipmentPanelRequested -= HandleStoryOpenEquipmentRequested;
            storyController.OnOpenEquipmentPanelRequested += HandleStoryOpenEquipmentRequested;
            storyController.OnOpenInventoryPanelRequested -= HandleStoryOpenInventoryRequested;
            storyController.OnOpenInventoryPanelRequested += HandleStoryOpenInventoryRequested;
            storyController.OnOpenSetupGridRequested -= HandleStoryOpenSetupGridRequested;
            storyController.OnOpenSetupGridRequested += HandleStoryOpenSetupGridRequested;
        }

        if (arenaController != null)
        {
            arenaController.OnBackToSelectBattleRequested -= HandleBackFromArena;
            arenaController.OnBackToSelectBattleRequested += HandleBackFromArena;
            arenaController.OnOpenHeroPanelRequested -= HandleStoryOpenHeroRequested;
            arenaController.OnOpenHeroPanelRequested += HandleStoryOpenHeroRequested;
            arenaController.OnOpenEquipmentPanelRequested -= HandleStoryOpenEquipmentRequested;
            arenaController.OnOpenEquipmentPanelRequested += HandleStoryOpenEquipmentRequested;
            arenaController.OnOpenInventoryPanelRequested -= HandleStoryOpenInventoryRequested;
            arenaController.OnOpenInventoryPanelRequested += HandleStoryOpenInventoryRequested;
            arenaController.OnOpenArenaSetupGridRequested -= HandleArenaOpenSetupGridRequested;
            arenaController.OnOpenArenaSetupGridRequested += HandleArenaOpenSetupGridRequested;
        }
    }

    private void UnbindEvents()
    {
        if (view != null)
        {
            view.OnStoryModeClicked -= HandleStoryModeClicked;
            view.OnPvpModeClicked -= HandlePvpModeClicked;
            view.OnRaidModeClicked -= HandleRaidModeClicked;
            view.OnCloseClicked -= HandleCloseClicked;
        }

        if (storyController != null)
        {
            storyController.OnBackToSelectBattleRequested -= HandleBackFromStory;
            storyController.OnOpenHeroPanelRequested -= HandleStoryOpenHeroRequested;
            storyController.OnOpenEquipmentPanelRequested -= HandleStoryOpenEquipmentRequested;
            storyController.OnOpenInventoryPanelRequested -= HandleStoryOpenInventoryRequested;
            storyController.OnOpenSetupGridRequested -= HandleStoryOpenSetupGridRequested;
        }

        if (arenaController != null)
        {
            arenaController.OnBackToSelectBattleRequested -= HandleBackFromArena;
            arenaController.OnOpenHeroPanelRequested -= HandleStoryOpenHeroRequested;
            arenaController.OnOpenEquipmentPanelRequested -= HandleStoryOpenEquipmentRequested;
            arenaController.OnOpenInventoryPanelRequested -= HandleStoryOpenInventoryRequested;
            arenaController.OnOpenArenaSetupGridRequested -= HandleArenaOpenSetupGridRequested;
        }
    }

    /// <summary>
    /// Mở PanelSelectBattle từ sảnh chính (hoặc mở thẳng PanelStory khi từ BattleScene quay về).
    /// </summary>
    public void OpenPanel(bool openStoryDirectly = false, int chapterNumber = 1, string preferredStageId = null)
    {
        EnsureViewAndSubControllers();
        gameObject.SetActive(true);

        if (openStoryDirectly)
        {
            OpenStoryMode(chapterNumber, preferredStageId);
        }
        else
        {
            ShowModeSelectionBook();
        }
    }

    public void OpenPanelForArena()
    {
        EnsureViewAndSubControllers();
        gameObject.SetActive(true);
        OpenArenaMode();
    }

    public void ShowModeSelectionBook()
    {
        if (storyController != null)
        {
            storyController.CloseStoryPanel();
        }
        else if (view != null && view.PanelStory != null)
        {
            view.PanelStory.SetActive(false);
        }

        if (arenaController != null)
        {
            arenaController.CloseArenaPanel();
        }
        else if (view != null && view.PanelBattleArena != null)
        {
            view.PanelBattleArena.SetActive(false);
        }

        if (view != null)
        {
            view.SetModeBookVisible(true);
            view.EnsureModeBordersVisible();
        }
    }

    public void OpenStoryMode(int chapterNumber = 1, string preferredStageId = null)
    {
        EnsureViewAndSubControllers();
        if (arenaController != null)
        {
            arenaController.CloseArenaPanel();
        }
        else if (view != null && view.PanelBattleArena != null)
        {
            view.PanelBattleArena.SetActive(false);
        }

        if (view != null)
        {
            view.SetModeBookVisible(false);
        }

        if (storyController != null)
        {
            storyController.OpenStoryPanel(chapterNumber, preferredStageId);
        }
        else if (view != null && view.PanelStory != null)
        {
            view.PanelStory.SetActive(true);
        }
    }

    public void OpenArenaMode()
    {
        EnsureViewAndSubControllers();
        if (storyController != null)
        {
            storyController.CloseStoryPanel();
        }
        else if (view != null && view.PanelStory != null)
        {
            view.PanelStory.SetActive(false);
        }

        if (view != null)
        {
            view.SetModeBookVisible(false);
        }

        if (arenaController != null)
        {
            arenaController.OpenArenaPanel();
        }
        else if (view != null && view.PanelBattleArena != null)
        {
            view.PanelBattleArena.SetActive(true);
        }
    }

    private void HandleStoryModeClicked()
    {
        OpenStoryMode(1);
    }

    private void HandlePvpModeClicked()
    {
        OpenArenaMode();
    }

    private void HandleRaidModeClicked()
    {
        Debug.Log("[SelectBattlePanelController] Chế độ Đột kích hiện đang được phát triển.");
    }

    private void HandleBackFromStory()
    {
        ShowModeSelectionBook();
    }

    private void HandleBackFromArena()
    {
        ShowModeSelectionBook();
    }

    private void HandleCloseClicked()
    {
        ShowModeSelectionBook();
        gameObject.SetActive(false);
        OnClosePanelRequested?.Invoke();
    }

    private void HandleStoryOpenHeroRequested()
    {
        OnOpenHeroPanelRequested?.Invoke();
    }

    private void HandleStoryOpenEquipmentRequested()
    {
        OnOpenEquipmentPanelRequested?.Invoke();
    }

    private void HandleStoryOpenInventoryRequested()
    {
        OnOpenInventoryPanelRequested?.Invoke();
    }

    private void HandleStoryOpenSetupGridRequested()
    {
        ArenaBattleContext.IsEditingArenaFormationInSetupGrid = false;
        OnOpenSetupGridRequested?.Invoke();
    }

    private void HandleArenaOpenSetupGridRequested()
    {
        ArenaBattleContext.IsEditingArenaFormationInSetupGrid = true;
        OnOpenArenaSetupGridRequested?.Invoke();
    }
}
