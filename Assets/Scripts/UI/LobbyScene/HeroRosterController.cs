using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối luồng hiển thị danh sách và chi tiết Tướng (PanelHero & PanelLevelUpHero) theo chuẩn MVC.
/// <para>
/// - Gọi Service (HeroRosterService) để lấy danh sách Tướng người chơi sở hữu và Lực chiến đã tính toán.
/// - Ra lệnh cho View (HeroRosterView) sinh thẻ Tướng và cập nhật thông tin lên màn hình PaneHeroHUD.
/// - Ra lệnh cho View (HeroLevelUpView) hiển thị chi tiết Tướng và nạp danh sách CharacterSelect khi mở PanelLevelUpHero.
/// - Đồng bộ hóa Tướng được chọn giữa 2 giao diện (PaneHeroHUD và PanelLevelUpHero).
/// </para>
/// </summary>
public class HeroRosterController : MonoBehaviour
{
    [Header("── Views ───────────────────────────────────────")]
    [Tooltip("View quản lý giao diện danh sách thẻ tướng (PaneHeroHUD)")]
    [SerializeField] private HeroRosterView rosterView;

    [Tooltip("View quản lý giao diện nâng cấp & chi tiết tướng (PanelLevelUpHero)")]
    [SerializeField] private HeroLevelUpView levelUpView;

    private List<HeroDisplayData> currentHeroes = new List<HeroDisplayData>();
    private List<CardHeroView> currentCards = new List<CardHeroView>();
    private HeroDisplayData selectedHero;

    private void Awake()
    {
        InitReferences();
        BindListeners();
    }

    private void Start()
    {
        InitReferences();
        BindListeners();
    }

    private void OnEnable()
    {
        InitReferences();
        BindListeners();

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated += HandleHeroesUpdated;
            PlayerDataManager.Instance.OnEquipmentsUpdated -= HandleEquipmentsUpdated;
            PlayerDataManager.Instance.OnEquipmentsUpdated += HandleEquipmentsUpdated;
        }

        // Khi bật PanelHero lên từ sảnh Lobby, mặc định hiển thị PaneHeroHUD và ẩn PanelLevelUpHero / StatsInfo
        CloseLevelUpHeroInternal(refreshRoster: true);
        rosterView?.SetStatsInfoVisible(false);
        RefreshRoster();
    }

    private void OnDisable()
    {
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnEquipmentsUpdated -= HandleEquipmentsUpdated;
        }
        rosterView?.SetStatsInfoVisible(false);
    }

    private void HandleHeroesUpdated(PlayerHeroesDocument _)
    {
        if (rosterView == null) return;
        RefreshRosterPreservingSelection();
    }

    private void HandleEquipmentsUpdated(PlayerEquipmentsDocument _)
    {
        if (rosterView == null) return;
        RefreshRosterPreservingSelection();
    }

    private void RefreshRosterPreservingSelection()
    {
        string prevId = selectedHero != null ? selectedHero.HeroId : null;
        currentHeroes = HeroRosterService.Instance.GetOwnedHeroes();
        if (currentHeroes == null || currentHeroes.Count == 0) return;

        currentCards = rosterView.PopulateCards(currentHeroes, OnHeroSelected);

        HeroDisplayData matched = null;
        if (!string.IsNullOrEmpty(prevId))
        {
            matched = currentHeroes.Find(h => h != null && h.HeroId.Equals(prevId, StringComparison.OrdinalIgnoreCase));
        }

        SelectHero(matched ?? currentHeroes[0]);
    }

    private void InitReferences()
    {
        if (rosterView == null)
        {
            rosterView = GetComponent<HeroRosterView>() ?? GetComponentInChildren<HeroRosterView>(true);
            if (rosterView == null)
            {
                rosterView = gameObject.AddComponent<HeroRosterView>();
            }
        }

        if (levelUpView == null)
        {
            levelUpView = GetComponentInChildren<HeroLevelUpView>(true);
            if (levelUpView == null && rosterView != null && rosterView.LevelUpView != null)
            {
                levelUpView = rosterView.LevelUpView;
            }
            if (levelUpView == null)
            {
                var lvlGo = transform.Find("PanelLevelUpHero");
                if (lvlGo == null && transform.parent != null)
                {
                    lvlGo = transform.parent.Find("PanelLevelUpHero");
                }
                if (lvlGo != null)
                {
                    levelUpView = lvlGo.GetComponent<HeroLevelUpView>() ?? lvlGo.gameObject.AddComponent<HeroLevelUpView>();
                }
            }
        }

        if (levelUpView != null && levelUpView.GetComponent<HeroLevelUpController>() == null)
        {
            levelUpView.gameObject.AddComponent<HeroLevelUpController>();
        }
    }

    private void BindListeners()
    {
        if (rosterView != null)
        {
            rosterView.AutoFindReferences();
            if (rosterView.OffPanelButton != null)
            {
                rosterView.OffPanelButton.onClick.RemoveListener(ClosePanel);
                rosterView.OffPanelButton.onClick.AddListener(ClosePanel);
            }

            rosterView.OnOpenLevelUpRequested -= OpenLevelUpHero;
            rosterView.OnOpenLevelUpRequested += OpenLevelUpHero;

            rosterView.OnStatsInfoToggleRequested -= ToggleStatsInfo;
            rosterView.OnStatsInfoToggleRequested += ToggleStatsInfo;
        }

        if (levelUpView != null)
        {
            levelUpView.AutoFindReferences();
            levelUpView.OnBackClicked -= CloseLevelUpHero;
            levelUpView.OnBackClicked += CloseLevelUpHero;

            levelUpView.OnHeroSelected -= OnLevelUpHeroSelected;
            levelUpView.OnHeroSelected += OnLevelUpHeroSelected;
        }
    }

    /// <summary>
    /// Làm mới toàn bộ danh sách Tướng và chọn mặc định Tướng đầu tiên.
    /// </summary>
    public void RefreshRoster()
    {
        if (rosterView == null) return;

        // 1. Service lấy toàn bộ danh sách Tướng sở hữu
        currentHeroes = HeroRosterService.Instance.GetOwnedHeroes();
        if (currentHeroes == null || currentHeroes.Count == 0)
        {
            Debug.LogWarning("[HeroRosterController] Không có Tướng nào để hiển thị!");
            return;
        }

        // 2. View sinh các thẻ Tướng trên ScrollView của PaneHeroHUD
        currentCards = rosterView.PopulateCards(currentHeroes, OnHeroSelected);

        // 3. Mặc định chọn Tướng đầu tiên trong danh sách nếu chưa có chọn trước đó
        if (selectedHero == null)
        {
            var firstHero = currentHeroes[0];
            SelectHero(firstHero);
        }
        else
        {
            SelectHero(selectedHero);
        }
    }

    /// <summary>
    /// Xử lý khi người chơi bấm chọn một Thẻ Tướng trên ScrollView của PaneHeroHUD.
    /// Chỉ chọn và cập nhật hiển thị tướng, KHÔNG mở PanelLevelUpHero.
    /// </summary>
    public void OnHeroSelected(HeroDisplayData hero)
    {
        SelectHero(hero);
    }

    /// <summary>
    /// Chọn Tướng và cập nhật hiển thị lên PaneHeroHUD.
    /// </summary>
    public void SelectHero(HeroDisplayData hero)
    {
        if (hero == null) return;
        selectedHero = hero;

        // Cập nhật chi tiết sang View PaneHeroHUD
        if (rosterView != null)
        {
            rosterView.DisplayHeroDetail(hero);
            rosterView.DisplayStatsInfoDetail(EquipmentUiHelper.BuildHeroPowerDetailText(hero, fontScale: 0.85f));
        }

        // Đánh dấu chọn trên các Card trong ScrollView của PaneHeroHUD
        if (currentCards != null)
        {
            foreach (var card in currentCards)
            {
                if (card != null && card.Data != null)
                {
                    bool isThis = card.Data.HeroId.Equals(hero.HeroId, StringComparison.OrdinalIgnoreCase);
                    card.SetSelected(isThis);
                }
            }
        }
    }

    private void ToggleStatsInfo()
    {
        if (rosterView == null) return;
        bool nextVisible = !rosterView.IsStatsInfoVisible;
        if (nextVisible && selectedHero != null)
        {
            rosterView.DisplayStatsInfoDetail(EquipmentUiHelper.BuildHeroPowerDetailText(selectedHero, fontScale: 0.85f));
        }
        rosterView.SetStatsInfoVisible(nextVisible);
    }

    /// <summary>
    /// Mở PanelLevelUpHero, ẩn PaneHeroHUD, và nạp danh sách CharacterSelect.
    /// </summary>
    public void OpenLevelUpHero()
    {
        if (selectedHero == null && currentHeroes != null && currentHeroes.Count > 0)
        {
            selectedHero = currentHeroes[0];
        }
        if (selectedHero == null) return;

        // 1. Ẩn PaneHeroHUD
        if (rosterView != null)
        {
            rosterView.SetStatsInfoVisible(false);
            rosterView.SetPaneHeroHudVisible(false);
            rosterView.UpdateImageHero(selectedHero);
        }

        // 2. Mở PanelLevelUpHero và nạp đầy đủ thông tin Tướng cùng danh sách CharacterSelect
        if (levelUpView != null)
        {
            levelUpView.SetPanelVisible(true);
            levelUpView.DisplayHeroDetail(selectedHero, rosterView);
            levelUpView.PopulateCharacters(currentHeroes, OnLevelUpHeroSelected);
            levelUpView.SetSelectedCharacter(selectedHero.HeroId);
        }

        Debug.Log($"[HeroRosterController] Đã mở PanelLevelUpHero cho Tướng: {selectedHero.HeroName}");
    }

    /// <summary>
    /// Xử lý khi người chơi chọn một Tướng trong danh sách CharacterSelect của PanelLevelUpHero.
    /// </summary>
    public void OnLevelUpHeroSelected(HeroDisplayData hero)
    {
        if (hero == null) return;
        selectedHero = hero;

        // 1. Cập nhật chi tiết hiển thị trong PanelLevelUpHero
        if (levelUpView != null)
        {
            levelUpView.DisplayHeroDetail(hero, rosterView);
            levelUpView.SetSelectedCharacter(hero.HeroId);
        }

        // 2. Cập nhật ảnh minh họa lớn ImageHero phía sau PanelLevelUpHero
        if (rosterView != null)
        {
            rosterView.UpdateImageHero(hero);
        }

        Debug.Log($"[HeroRosterController] Đã chuyển sang Tướng trong PanelLevelUpHero: {hero.HeroName}");
    }

    /// <summary>
    /// Đóng PanelLevelUpHero và quay trở lại màn hình PaneHeroHUD.
    /// </summary>
    public void CloseLevelUpHero()
    {
        CloseLevelUpHeroInternal(refreshRoster: true);
    }

    private void CloseLevelUpHeroInternal(bool refreshRoster)
    {
        if (levelUpView != null)
        {
            levelUpView.SetPanelVisible(false);
        }

        if (rosterView != null)
        {
            rosterView.SetPaneHeroHudVisible(true);
            if (refreshRoster)
            {
                RefreshRosterPreservingSelection();
            }
            else if (selectedHero != null)
            {
                SelectHero(selectedHero);
            }
        }
    }

    /// <summary>
    /// Mở PanelHero.
    /// </summary>
    public void OpenPanel()
    {
        if (rosterView != null)
        {
            rosterView.SetPanelVisible(true);
        }
        else
        {
            gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// Đóng PanelHero.
    /// </summary>
    public void ClosePanel()
    {
        CloseLevelUpHeroInternal(refreshRoster: false);

        if (rosterView != null)
        {
            rosterView.SetPanelVisible(false);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }
}
