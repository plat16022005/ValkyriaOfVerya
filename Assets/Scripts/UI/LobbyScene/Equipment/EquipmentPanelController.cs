using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Controller] Điều phối toàn bộ luồng PanelEquipment theo chuẩn MVC:
/// Lắng nghe Event từ <see cref="EquipmentPanelView"/> -> gọi <see cref="EquipmentService"/> & <see cref="HeroRosterService"/>
/// -> đẩy dữ liệu đã tính toán về View để hiển thị.
/// </summary>
public class EquipmentPanelController : MonoBehaviour
{
    [Tooltip("Component EquipmentPanelView quản lý giao diện trên PanelEquipment (để trống sẽ tự gọi GetComponent<EquipmentPanelView>() trên cùng GameObject).")]
    [SerializeField] private EquipmentPanelView view;

    private List<HeroDisplayData> currentHeroes = new List<HeroDisplayData>();
    private string selectedHeroId;
    private EquipSlot activeFilter = EquipSlot.None;
    private string selectedEquipUid;
    private bool isRequestInFlight;

    public static event Action<string, string> OnEquipmentEquipped;
    public static event Action<string, int> OnEquipmentEnhanced;

    private void Awake()
    {
        EnsureView();
        BindViewEvents();
    }

    private void OnEnable()
    {
        EnsureView();
        BindViewEvents();
        SubscribeDataEvents();
        view?.DetailPopup?.Hide();
        view?.SetEnhancePanelVisible(false);
        view?.SetHeroStatsVisible(false);
        RefreshAll();
    }

    private void OnDisable()
    {
        UnsubscribeDataEvents();
        isRequestInFlight = false;
        if (view != null)
        {
            view.DetailPopup?.Hide();
            view.SetEnhancePanelVisible(false);
            view.SetHeroStatsVisible(false);
        }
    }

    private void EnsureView()
    {
        if (view == null)
        {
            view = GetComponent<EquipmentPanelView>() ?? gameObject.AddComponent<EquipmentPanelView>();
        }
        view.AutoFindReferences();
    }

    private void BindViewEvents()
    {
        if (view == null) return;

        view.OnCloseClicked -= HandleClosePanel;
        view.OnCloseClicked += HandleClosePanel;

        view.OnHeroSelected -= HandleHeroSelected;
        view.OnHeroSelected += HandleHeroSelected;

        view.OnHeroSlotClicked -= HandleHeroSlotClicked;
        view.OnHeroSlotClicked += HandleHeroSlotClicked;

        view.OnFilterTabClicked -= HandleFilterTabClicked;
        view.OnFilterTabClicked += HandleFilterTabClicked;

        view.OnInventoryItemClicked -= HandleInventoryItemClicked;
        view.OnInventoryItemClicked += HandleInventoryItemClicked;

        view.OnAutoEquipClicked -= HandleAutoEquip;
        view.OnAutoEquipClicked += HandleAutoEquip;

        view.OnUnequipAllClicked -= HandleUnequipAll;
        view.OnUnequipAllClicked += HandleUnequipAll;

        view.OnHeroDetailClicked -= HandleToggleHeroStats;
        view.OnHeroDetailClicked += HandleToggleHeroStats;

        var popup = view.DetailPopup;
        if (popup != null)
        {
            popup.OnCloseRequested -= HandleClosePopup;
            popup.OnCloseRequested += HandleClosePopup;

            popup.OnEquipRequested -= HandleEquip;
            popup.OnEquipRequested += HandleEquip;

            popup.OnUnequipRequested -= HandleUnequipByUid;
            popup.OnUnequipRequested += HandleUnequipByUid;

            popup.OnOpenEnhanceRequested -= HandleOpenEnhanceFromPopup;
            popup.OnOpenEnhanceRequested += HandleOpenEnhanceFromPopup;

            popup.OnLockToggleRequested -= HandleToggleLock;
            popup.OnLockToggleRequested += HandleToggleLock;

            popup.OnSalvageRequested -= HandleSalvage;
            popup.OnSalvageRequested += HandleSalvage;
        }

        var enhance = view.EnhancePanel;
        if (enhance != null)
        {
            enhance.OnBackClicked -= HandleCloseEnhancePanel;
            enhance.OnBackClicked += HandleCloseEnhancePanel;

            enhance.OnEquipmentSelected -= HandleEnhanceEquipmentSelected;
            enhance.OnEquipmentSelected += HandleEnhanceEquipmentSelected;

            enhance.OnEnhanceRequested -= HandleEnhance;
            enhance.OnEnhanceRequested += HandleEnhance;
        }
    }

    private void SubscribeDataEvents()
    {
        EquipmentService.Instance.OnEquipmentStateChanged -= RefreshAll;
        EquipmentService.Instance.OnEquipmentStateChanged += RefreshAll;

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated += HandleHeroesUpdated;
            PlayerDataManager.Instance.OnEquipmentsUpdated -= HandleEquipmentsUpdated;
            PlayerDataManager.Instance.OnEquipmentsUpdated += HandleEquipmentsUpdated;
            PlayerDataManager.Instance.OnWalletUpdated -= HandleWalletOrInvUpdated;
            PlayerDataManager.Instance.OnWalletUpdated += HandleWalletOrInvUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated -= HandleInventoryUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated += HandleInventoryUpdated;
        }

        if (SystemConfigManager.HasInstance)
        {
            SystemConfigManager.Instance.OnItemConfigsLoaded -= RefreshAll;
            SystemConfigManager.Instance.OnItemConfigsLoaded += RefreshAll;
        }
    }

    private void UnsubscribeDataEvents()
    {
        EquipmentService.Instance.OnEquipmentStateChanged -= RefreshAll;

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
            PlayerDataManager.Instance.OnEquipmentsUpdated -= HandleEquipmentsUpdated;
            PlayerDataManager.Instance.OnWalletUpdated -= HandleWalletOrInvUpdated;
            PlayerDataManager.Instance.OnInventoryUpdated -= HandleInventoryUpdated;
        }

        if (SystemConfigManager.HasInstance)
        {
            SystemConfigManager.Instance.OnItemConfigsLoaded -= RefreshAll;
        }
    }

    private void HandleHeroesUpdated(PlayerHeroesDocument _) => RefreshAll();
    private void HandleEquipmentsUpdated(PlayerEquipmentsDocument _) => RefreshAll();
    private void HandleWalletOrInvUpdated(PlayerWalletDocument _)
    {
        RefreshPopupIfOpen();
        RefreshEnhancePanelIfOpen();
    }
    private void HandleInventoryUpdated(PlayerInventoryDocument _)
    {
        RefreshPopupIfOpen();
        RefreshEnhancePanelIfOpen();
    }

    public void RefreshAll()
    {
        if (view == null) return;

        currentHeroes = HeroRosterService.Instance.GetOwnedHeroes();
        if (currentHeroes.Count > 0 &&
            (string.IsNullOrEmpty(selectedHeroId) ||
             !currentHeroes.Exists(h => string.Equals(h.HeroId, selectedHeroId, StringComparison.OrdinalIgnoreCase))))
        {
            selectedHeroId = currentHeroes[0].HeroId;
        }

        HeroDisplayData selectedHero = currentHeroes.Find(
            h => string.Equals(h.HeroId, selectedHeroId, StringComparison.OrdinalIgnoreCase));

        view.PopulateHeroes(currentHeroes, selectedHeroId);

        var equippedSlots = EquipmentService.Instance.GetHeroEquippedSlots(selectedHeroId);
        view.DisplaySelectedHero(selectedHero, equippedSlots, activeFilter);
        view.DisplayHeroStatsDetail(EquipmentUiHelper.BuildHeroPowerDetailText(selectedHero));
        view.UpdateFilterTabs(activeFilter);

        var inventoryEquips = EquipmentService.Instance.GetEquipmentsForHero(selectedHeroId, activeFilter);
        view.PopulateEquipments(inventoryEquips, selectedEquipUid);

        RefreshPopupIfOpen();
        RefreshEnhancePanelIfOpen();
    }

    private void RefreshPopupIfOpen()
    {
        if (view == null || view.DetailPopup == null || !view.DetailPopup.gameObject.activeSelf) return;
        if (string.IsNullOrEmpty(selectedEquipUid))
        {
            view.DetailPopup.Hide();
            return;
        }

        var eq = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.GetEquipment(selectedEquipUid) : null;
        if (eq == null)
        {
            selectedEquipUid = null;
            view.DetailPopup.Hide();
            return;
        }

        ShowPopupForEquip(selectedEquipUid);
    }

    private void ShowPopupForEquip(string equipUid)
    {
        if (view?.DetailPopup == null || string.IsNullOrEmpty(equipUid)) return;
        var eq = PlayerDataManager.Instance != null ? PlayerDataManager.Instance.GetEquipment(equipUid) : null;
        if (eq == null) return;

        selectedEquipUid = equipUid;
        var disp = EquipmentService.Instance.BuildDisplayData(eq);
        var compare = EquipmentService.Instance.CompareForHero(selectedHeroId, equipUid);
        var salvage = EquipmentService.Instance.PreviewSalvage(new[] { equipUid });

        view.DetailPopup.Show(disp, compare, salvage, selectedHeroId);
    }

    private void RefreshEnhancePanelIfOpen()
    {
        if (view == null || !view.IsEnhancePanelOpen) return;
        RefreshEnhancePanel();
    }

    private void RefreshEnhancePanel()
    {
        var enhance = view != null ? view.EnhancePanel : null;
        if (enhance == null) return;

        var allEquips = EquipmentService.Instance.GetEquipmentsForHero(selectedHeroId, EquipSlot.None);
        if (allEquips.Count == 0)
        {
            selectedEquipUid = null;
            enhance.PopulateEquipments(allEquips, null);
            enhance.DisplayTargetEquipment(null, null, null);
            return;
        }

        if (string.IsNullOrEmpty(selectedEquipUid) ||
            !allEquips.Exists(e => string.Equals(e.EquipUid, selectedEquipUid, StringComparison.Ordinal)))
        {
            selectedEquipUid = allEquips[0].EquipUid;
        }

        enhance.PopulateEquipments(allEquips, selectedEquipUid);

        var target = allEquips.Find(e => string.Equals(e.EquipUid, selectedEquipUid, StringComparison.Ordinal));
        var p1 = target != null ? EquipmentService.Instance.PreviewEnhance(target.EquipUid, 1) : null;
        var p5 = target != null ? EquipmentService.Instance.PreviewEnhance(target.EquipUid, 5) : null;
        enhance.DisplayTargetEquipment(target, p1, p5);
    }

    private void HandleHeroSelected(HeroDisplayData hero)
    {
        if (hero == null) return;
        selectedHeroId = hero.HeroId;
        RefreshAll();
    }

    private void HandleHeroSlotClicked(EquipSlot slot)
    {
        activeFilter = slot;
        var slots = EquipmentService.Instance.GetHeroEquippedSlots(selectedHeroId);
        if (slots.TryGetValue(slot, out var equipped) && equipped != null)
        {
            selectedEquipUid = equipped.EquipUid;
            RefreshAll();
            ShowPopupForEquip(equipped.EquipUid);
        }
        else
        {
            selectedEquipUid = null;
            view?.DetailPopup?.Hide();
            RefreshAll();
        }
    }

    private void HandleFilterTabClicked(EquipSlot slot)
    {
        // Bấm lại tab đang chọn -> bỏ lọc, hiển thị tất cả 6 loại
        activeFilter = (activeFilter == slot) ? EquipSlot.None : slot;
        RefreshAll();
    }

    private void HandleInventoryItemClicked(EquipmentDisplayData item)
    {
        if (item == null) return;
        selectedEquipUid = item.EquipUid;
        var list = EquipmentService.Instance.GetEquipmentsForHero(selectedHeroId, activeFilter);
        view?.PopulateEquipments(list, selectedEquipUid);
        ShowPopupForEquip(item.EquipUid);
    }

    private void HandleClosePopup()
    {
        selectedEquipUid = null;
        view?.DetailPopup?.Hide();
        var list = EquipmentService.Instance.GetEquipmentsForHero(selectedHeroId, activeFilter);
        view?.PopulateEquipments(list, null);
    }

    private void HandleOpenEnhanceFromPopup(string equipUid)
    {
        if (isRequestInFlight || string.IsNullOrEmpty(equipUid)) return;
        selectedEquipUid = equipUid;
        view?.DetailPopup?.Hide();
        view?.SetEnhancePanelVisible(true);
        RefreshEnhancePanel();
    }

    private void HandleCloseEnhancePanel()
    {
        if (isRequestInFlight) return;
        view?.SetEnhancePanelVisible(false);
        selectedEquipUid = null;
        RefreshAll();
    }

    private void HandleEnhanceEquipmentSelected(EquipmentDisplayData item)
    {
        if (isRequestInFlight || item == null) return;
        selectedEquipUid = item.EquipUid;
        RefreshEnhancePanel();
    }

    private void HandleToggleHeroStats()
    {
        if (view == null) return;
        bool nextVisible = !view.IsHeroStatsVisible;
        if (nextVisible)
        {
            view.DetailPopup?.Hide();
            HeroDisplayData selectedHero = currentHeroes.Find(
                h => string.Equals(h.HeroId, selectedHeroId, StringComparison.OrdinalIgnoreCase));
            view.DisplayHeroStatsDetail(EquipmentUiHelper.BuildHeroPowerDetailText(selectedHero));
        }
        view.SetHeroStatsVisible(nextVisible);
    }

    private void HandleClosePanel()
    {
        gameObject.SetActive(false);
    }

    // ── Thao tác ghi qua Cloud Function ───────────────────────────────────────

    private void HandleEquip(string equipUid)
    {
        if (isRequestInFlight || string.IsNullOrEmpty(selectedHeroId)) return;
        SetBusy(true, "Đang trang bị...");

        EquipmentService.Instance.Equip(selectedHeroId, equipUid, (ok, msg) =>
        {
            SetBusy(false);
            if (!ok)
            {
                view?.ShowStatusToast(msg, isError: true);
                return;
            }
            view?.ShowStatusToast(msg);
            RefreshAll();
            OnEquipmentEquipped?.Invoke(selectedHeroId, equipUid);
        });
    }

    private void HandleUnequipByUid(string equipUid)
    {
        if (isRequestInFlight || string.IsNullOrEmpty(selectedHeroId)) return;
        var eq = PlayerDataManager.Instance?.GetEquipment(equipUid);
        if (eq == null || !EquipSlotUtil.IsValid(eq.Slot)) return;

        SetBusy(true, "Đang tháo...");
        EquipmentService.Instance.Unequip(selectedHeroId, (EquipSlot)eq.Slot, (ok, msg) =>
        {
            SetBusy(false);
            if (!ok)
            {
                view?.ShowStatusToast(msg, isError: true);
                return;
            }
            view?.ShowStatusToast(msg);
            RefreshAll();
            OnEquipmentEquipped?.Invoke(selectedHeroId, equipUid);
        });
    }

    private void HandleEnhance(string equipUid, int levels)
    {
        if (isRequestInFlight) return;
        SetBusy(true, "Đang cường hóa...");

        EquipmentService.Instance.Enhance(equipUid, levels, (ok, res, msg) =>
        {
            SetBusy(false);
            if (!ok)
            {
                view?.EnhancePanel?.ShowFeedback(msg, isError: true);
                return;
            }
            view?.ShowStatusToast(msg);
            RefreshAll();
            view?.EnhancePanel?.ShowFeedback(msg, isError: false);
            OnEquipmentEnhanced?.Invoke(equipUid, res != null ? res.NewLevel : 1);
        });
    }

    private void HandleToggleLock(string equipUid)
    {
        if (isRequestInFlight) return;
        SetBusy(true, "Đang cập nhật...");

        EquipmentService.Instance.ToggleLock(equipUid, (ok, _, msg) =>
        {
            SetBusy(false);
            if (!ok)
            {
                view?.ShowStatusToast(msg, isError: true);
                return;
            }
            view?.ShowStatusToast(msg);
            RefreshAll();
            OnEquipmentEquipped?.Invoke(selectedHeroId, equipUid);
        });
    }

    private void HandleSalvage(string equipUid)
    {
        if (isRequestInFlight) return;
        SetBusy(true, "Đang phân giải...");

        EquipmentService.Instance.Salvage(new List<string> { equipUid }, (ok, res, msg) =>
        {
            SetBusy(false);
            if (!ok)
            {
                view?.ShowStatusToast(msg, isError: true);
                return;
            }
            selectedEquipUid = null;
            view?.DetailPopup?.Hide();
            view?.ShowStatusToast(res != null
                ? $"Phân giải nhận +{PlayerWalletDocument.FormatCurrency(res.Gold)} Vàng, +{res.Stones} Đá"
                : msg);
            RefreshAll();
        });
    }

    private void HandleAutoEquip()
    {
        if (isRequestInFlight || string.IsNullOrEmpty(selectedHeroId)) return;
        SetBusy(true);
        view?.ShowStatusToast("Đang tự động chọn trang bị...");

        EquipmentService.Instance.AutoEquipBest(selectedHeroId, (ok, msg) =>
        {
            SetBusy(false);
            view?.ShowStatusToast(msg, isError: !ok);
            if (ok) RefreshAll();
        });
    }

    private void HandleUnequipAll()
    {
        if (isRequestInFlight || string.IsNullOrEmpty(selectedHeroId)) return;
        SetBusy(true);
        view?.ShowStatusToast("Đang tháo toàn bộ...");

        EquipmentService.Instance.UnequipAll(selectedHeroId, (ok, msg) =>
        {
            SetBusy(false);
            view?.ShowStatusToast(msg, isError: !ok);
            if (ok) RefreshAll();
        });
    }

    private void SetBusy(bool busy, string popupMsg = null)
    {
        isRequestInFlight = busy;
        view?.DetailPopup?.SetBusy(busy);
        view?.EnhancePanel?.SetBusy(busy, popupMsg);
        if (busy && !string.IsNullOrEmpty(popupMsg) && view != null && !view.IsEnhancePanelOpen)
        {
            view.ShowStatusToast(popupMsg);
        }
    }
}
