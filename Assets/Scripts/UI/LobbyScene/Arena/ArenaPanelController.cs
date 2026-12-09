using System;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối toàn bộ màn hình Đấu trường (<c>PanelBattleArena</c>) trong <c>LobbyScene</c> theo chuẩn MVC 5 lớp.
/// </summary>
public class ArenaPanelController : MonoBehaviour
{
    [SerializeField] private ArenaPanelView view;
    [SerializeField] private ArenaPlayerProfileController playerProfileController;

    private ArenaPlayerEntry pendingChallengeTarget;

    public event Action OnBackToSelectBattleRequested;
    public event Action OnOpenHeroPanelRequested;
    public event Action OnOpenEquipmentPanelRequested;
    public event Action OnOpenInventoryPanelRequested;
    public event Action OnOpenArenaSetupGridRequested;

    private void Awake()
    {
        EnsureView();
        BindViewEvents();
    }

    private void OnEnable()
    {
        EnsureView();
        BindViewEvents();
    }

    private void OnDestroy()
    {
        UnbindViewEvents();
    }

    private void EnsureView()
    {
        if (view == null)
        {
            view = GetComponent<ArenaPanelView>() ?? gameObject.AddComponent<ArenaPanelView>();
        }
        view.AutoFindReferences();
        view.BindUIEvents();

        if (playerProfileController == null && view.PanelViewPlayer != null)
        {
            if (view.PanelViewPlayer.GetComponent<ArenaPlayerProfileView>() == null)
            {
                view.PanelViewPlayer.AddComponent<ArenaPlayerProfileView>();
            }
            playerProfileController = view.PanelViewPlayer.GetComponent<ArenaPlayerProfileController>()
                                   ?? view.PanelViewPlayer.AddComponent<ArenaPlayerProfileController>();
        }
    }

    private void BindViewEvents()
    {
        if (view == null) return;
        UnbindViewEvents();

        view.OnBackClicked += HandleBackClicked;
        view.OnQuickHeroClicked += HandleQuickHeroClicked;
        view.OnQuickGearClicked += HandleQuickGearClicked;
        view.OnQuickInventoryClicked += HandleQuickInventoryClicked;
        view.OnQuickFormationClicked += HandleQuickFormationClicked;
        view.OnPlayerChallengeClicked += HandlePlayerChallengeClicked;
        view.OnPlayerViewClicked += HandlePlayerViewClicked;
        view.OnConfirmBattleYesClicked += HandleConfirmBattleYesClicked;
        view.OnConfirmBattleNoClicked += HandleConfirmBattleNoClicked;
        view.OnInfoDialogOkClicked += HandleInfoDialogOkClicked;

        if (playerProfileController != null)
        {
            playerProfileController.OnChallengePlayerRequested -= HandlePlayerChallengeClicked;
            playerProfileController.OnChallengePlayerRequested += HandlePlayerChallengeClicked;
        }
    }

    private void UnbindViewEvents()
    {
        if (view == null) return;

        view.OnBackClicked -= HandleBackClicked;
        view.OnQuickHeroClicked -= HandleQuickHeroClicked;
        view.OnQuickGearClicked -= HandleQuickGearClicked;
        view.OnQuickInventoryClicked -= HandleQuickInventoryClicked;
        view.OnQuickFormationClicked -= HandleQuickFormationClicked;
        view.OnPlayerChallengeClicked -= HandlePlayerChallengeClicked;
        view.OnPlayerViewClicked -= HandlePlayerViewClicked;
        view.OnConfirmBattleYesClicked -= HandleConfirmBattleYesClicked;
        view.OnConfirmBattleNoClicked -= HandleConfirmBattleNoClicked;
        view.OnInfoDialogOkClicked -= HandleInfoDialogOkClicked;

        if (playerProfileController != null)
        {
            playerProfileController.OnChallengePlayerRequested -= HandlePlayerChallengeClicked;
        }
    }

    public void OpenArenaPanel()
    {
        EnsureView();
        pendingChallengeTarget = null;
        view.HideChallengeConfirm();
        view.HideInfoDialog();
        playerProfileController?.ClosePanel();
        gameObject.SetActive(true);

        if (!string.IsNullOrWhiteSpace(ArenaBattleContext.LastArenaSummaryMessage))
        {
            string msg = ArenaBattleContext.LastArenaSummaryMessage;
            ArenaBattleContext.LastArenaSummaryMessage = "";
            view.ShowInfoDialog(msg);
        }

        RefreshArenaData();
    }

    public void CloseArenaPanel()
    {
        pendingChallengeTarget = null;
        view?.HideChallengeConfirm();
        view?.HideInfoDialog();
        playerProfileController?.ClosePanel();
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    public void RefreshArenaData()
    {
        EnsureView();
        view.SetLoadingState(true);

        ArenaService.Instance.EnterArenaAndRefresh(
            onSuccess: overview =>
            {
                if (this == null || view == null) return;
                view.SetLoadingState(false);

                if (overview.MyEntry != null)
                {
                    view.RenderSelfPlayer(overview.MyEntry, ResolveHeroAvatar(overview.MyEntry.AvatarHeroId));
                }
                view.RenderAttempts(overview.RemainingAttempts, overview.MaxDailyAttempts);
                view.RenderPlayerList(overview.Players, ResolveHeroAvatar);
            },
            onFailure: err =>
            {
                if (this == null || view == null) return;
                view.SetLoadingState(false);
                view.ShowInfoDialog($"Không thể tải dữ liệu Đấu trường:\n{err}");
            });
    }

    private void HandlePlayerChallengeClicked(ArenaPlayerEntry entry)
    {
        if (entry == null || entry.IsSelf || ArenaService.Instance.IsBusy) return;

        pendingChallengeTarget = entry;
        view.ShowChallengeConfirm(entry.InGameName);
    }

    private void HandlePlayerViewClicked(ArenaPlayerEntry entry)
    {
        if (entry == null) return;
        EnsureView();
        BindViewEvents();
        if (playerProfileController != null)
        {
            playerProfileController.OpenForPlayer(entry);
        }
        else
        {
            view?.ShowInfoDialog("Không tìm thấy bảng xem thông tin người chơi (PanelViewPlayer).");
        }
    }

    private void HandleConfirmBattleYesClicked()
    {
        if (pendingChallengeTarget == null || ArenaService.Instance.IsBusy) return;

        if (ArenaService.Instance.RemainingAttempts <= 0)
        {
            view.HideChallengeConfirm();
            view.ShowInfoDialog("Bạn đã hết lượt khiêu chiến Đấu trường hôm nay.");
            pendingChallengeTarget = null;
            return;
        }

        ArenaPlayerEntry target = pendingChallengeTarget;
        view.SetLoadingState(true);

        ArenaService.Instance.ChallengePlayer(
            target,
            onReadyToEnterBattle: () =>
            {
                pendingChallengeTarget = null;
                if (view != null)
                {
                    view.SetLoadingState(false);
                    view.HideChallengeConfirm();
                }
                BattleLoadingPreloadService.Instance.EnterBattleWithLoading("BattleScene");
            },
            onFailure: err =>
            {
                pendingChallengeTarget = null;
                if (view != null)
                {
                    view.SetLoadingState(false);
                    view.HideChallengeConfirm();
                    view.ShowInfoDialog(err);
                }
            });
    }

    private void HandleConfirmBattleNoClicked()
    {
        pendingChallengeTarget = null;
        view?.HideChallengeConfirm();
    }

    private void HandleInfoDialogOkClicked()
    {
        view?.HideInfoDialog();
    }

    private void HandleBackClicked()
    {
        CloseArenaPanel();
        OnBackToSelectBattleRequested?.Invoke();
    }

    private void HandleQuickHeroClicked()
    {
        OnOpenHeroPanelRequested?.Invoke();
    }

    private void HandleQuickGearClicked()
    {
        OnOpenEquipmentPanelRequested?.Invoke();
    }

    private void HandleQuickInventoryClicked()
    {
        OnOpenInventoryPanelRequested?.Invoke();
    }

    private void HandleQuickFormationClicked()
    {
        ArenaBattleContext.IsEditingArenaFormationInSetupGrid = true;
        OnOpenArenaSetupGridRequested?.Invoke();
    }

    private static Sprite ResolveHeroAvatar(string heroId)
    {
        string targetId = string.IsNullOrWhiteSpace(heroId) ? "hero_hitomi" : heroId.Trim();
        if (PlayerDataManager.Instance != null)
        {
            HeroStats stats = PlayerDataManager.Instance.ResolveHeroStats(targetId);
            if (stats != null && stats.AvatarImage != null)
            {
                return stats.AvatarImage;
            }
        }
        return null;
    }
}
