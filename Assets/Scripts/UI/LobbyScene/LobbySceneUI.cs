using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// [UI Controller] Giao diện Sảnh chính (LobbyScene).
/// Hiển thị thông tin hồ sơ và tài sản của người chơi sau khi luồng tải dữ liệu hoàn tất.
/// </summary>
public class LobbySceneUI : MonoBehaviour
{
    [Header("── Optional UI Displays (Tùy chọn gán Inspector) ─────────")]
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI playerLevelText;
    [Tooltip("Text hiển thị Lực chiến tổng đội hình (Active Team Combat Power)")]
    [SerializeField] private TextMeshProUGUI combatPowerText;
    [SerializeField] private TextMeshProUGUI goldText;
    [SerializeField] private TextMeshProUGUI gemsText;
    [SerializeField] private TextMeshProUGUI energyText;

    [Header("── Panel Tướng (PanelHero) & Điều Hướng ────────────")]
    [Tooltip("Bảng danh sách & chi tiết Tướng (PanelHero)")]
    [SerializeField] private GameObject panelHero;

    [Header("── Panel Túi Đồ (PanelInventory) ────────────")]
    [Tooltip("Bảng danh sách & chi tiết Túi Đồ (PanelInventory)")]
    [SerializeField] private GameObject panelInventory;

    [Tooltip("Nút Túi Đồ ở thanh điều hướng dưới để mở Panel Túi Đồ")]
    [SerializeField] private UnityEngine.UI.Button inventoryButton;

    [Header("── Các Nút Điều Hướng Khác ──────────────────")]
    [Tooltip("Nút Valkyria ở thanh điều hướng dưới để mở Panel Tướng")]
    [SerializeField] private UnityEngine.UI.Button valkyriaButton;

    [Tooltip("Nút Summon (Gacha) ở sảnh chính để mở GachaScene bằng Additive")]
    [SerializeField] private UnityEngine.UI.Button summonButton;

    [Tooltip("Nút Đội hình (SetupGrid) ở thanh điều hướng dưới để mở SetupGrid bằng Additive")]
    [SerializeField] private UnityEngine.UI.Button setupGridButton;

    private void Start()
    {
        string serverId = PlayerSessionManager.Instance != null ? PlayerSessionManager.Instance.CurrentServerId : "server-1";
        string serverName = PlayerSessionManager.Instance != null ? PlayerSessionManager.Instance.CurrentServerName : "Server 01";
        Debug.Log($"[LobbySceneUI] Chào mừng vào Lobby! Server hiện tại: {serverId} ({serverName})");

        // 1. Tự động liên kết các thành phần UI hồ sơ, PanelHero và PanelInventory nếu chưa kéo trong Inspector
        AutoSetupProfileTexts();
        AutoSetupHeroPanel();
        AutoSetupInventoryPanel();

        // 2. Kiểm tra xem dữ liệu người chơi đã được nạp qua luồng LoadingScene chưa
        if (PlayerDataManager.Instance != null && PlayerDataManager.Instance.IsDataLoaded)
        {
            UpdateUI();
            // Đảm bảo các Scene phụ (SetupGrid, GachaScene) luôn được nạp sẵn và ẩn trong RAM
            AdditiveSceneNavigator.Instance.EnsureSubScenesPreloaded(gameObject.scene.name);
        }
        else
        {
            // Failsafe: Nếu mở trực tiếp LobbyScene từ Unity Editor mà chưa qua LoadingScene
            Debug.Log("[LobbySceneUI] Dữ liệu chưa nạp sẵn. Đang khởi chạy luồng tải tự động...");
            PlayerLoadingFlowService.Instance.StartLoadingFlow(
                onProgress: (p, msg) => { },
                onSuccess: () =>
                {
                    Debug.Log("[LobbySceneUI] Tải dữ liệu bổ sung thành công.");
                    UpdateUI();
                    AdditiveSceneNavigator.Instance.EnsureSubScenesPreloaded(gameObject.scene.name);
                },
                onFailure: err =>
                {
                    Debug.LogWarning($"[LobbySceneUI] Không thể nạp dữ liệu: {err}");
                    UpdateUI();
                    AdditiveSceneNavigator.Instance.EnsureSubScenesPreloaded(gameObject.scene.name);
                }
            );
        }

        // Lắng nghe biến động dữ liệu thời gian thực
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnWalletUpdated += HandleWalletUpdated;
            PlayerDataManager.Instance.OnProfileUpdated += HandleProfileUpdated;
            PlayerDataManager.Instance.OnFormationUpdated += HandleFormationUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated += HandleHeroesUpdated;
        }
    }

    private void OnEnable()
    {
        if (PlayerDataManager.Instance != null && PlayerDataManager.Instance.IsDataLoaded)
        {
            UpdateUI();
        }
    }

    private void AutoSetupProfileTexts()
    {
        // Tự động tìm combatPowerText nếu chưa được gán Inspector (nằm trong panel Profile top-left)
        if (combatPowerText == null && playerNameText != null && playerNameText.transform.parent != null)
        {
            var tmps = playerNameText.transform.parent.GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var t in tmps)
            {
                if (t != playerNameText && t != playerLevelText)
                {
                    combatPowerText = t;
                    break;
                }
            }
        }
    }

    private void AutoSetupHeroPanel()
    {
        // Tìm PanelHero trong cùng Scene LobbyScene
        if (panelHero == null)
        {
            var roots = gameObject.scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                var allTransforms = roots[i].GetComponentsInChildren<Transform>(true);
                foreach (var t in allTransforms)
                {
                    if (t != null && t.gameObject.name.Equals("PanelHero", StringComparison.OrdinalIgnoreCase))
                    {
                        panelHero = t.gameObject;
                        break;
                    }
                }
                if (panelHero != null) break;
            }
        }

        // Đảm bảo PanelHero có controller điều phối
        if (panelHero != null)
        {
            var controller = panelHero.GetComponent<HeroRosterController>() 
                          ?? panelHero.GetComponentInChildren<HeroRosterController>(true);
            if (controller == null)
            {
                panelHero.AddComponent<HeroRosterController>();
            }
        }

        // Tìm các nút điều hướng (Valkyria, SummonButton, Valkyria (3)) nếu chưa kéo trong Inspector
        if (valkyriaButton == null || summonButton == null || setupGridButton == null)
        {
            var buttons = GetComponentsInChildren<UnityEngine.UI.Button>(true);
            foreach (var btn in buttons)
            {
                if (btn == null) continue;
                string btnName = btn.gameObject.name;

                if (valkyriaButton == null && btnName.Equals("Valkyria", StringComparison.OrdinalIgnoreCase))
                {
                    valkyriaButton = btn;
                }
                else if (summonButton == null && btnName.Equals("SummonButton", StringComparison.OrdinalIgnoreCase))
                {
                    summonButton = btn;
                }
                else if (setupGridButton == null && btnName.Equals("Valkyria (3)", StringComparison.OrdinalIgnoreCase))
                {
                    setupGridButton = btn;
                }
            }
        }

        if (valkyriaButton != null)
        {
            valkyriaButton.onClick.RemoveListener(OpenHeroPanel);
            valkyriaButton.onClick.AddListener(OpenHeroPanel);
        }

        if (summonButton != null)
        {
            summonButton.onClick.RemoveListener(GoToGachaScene);
            if (!HasPersistentListener(summonButton, nameof(GoToGachaScene)))
            {
                summonButton.onClick.AddListener(GoToGachaScene);
            }
        }

        if (setupGridButton != null)
        {
            setupGridButton.onClick.RemoveListener(GoToSetupGrid);
            if (!HasPersistentListener(setupGridButton, nameof(GoToSetupGrid)))
            {
                setupGridButton.onClick.AddListener(GoToSetupGrid);
            }
        }
    }

    private void AutoSetupInventoryPanel()
    {
        // 1. Tự động tìm PanelInventory trong cùng Scene nếu chưa gán
        if (panelInventory == null)
        {
            var roots = gameObject.scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                var allTransforms = roots[i].GetComponentsInChildren<Transform>(true);
                foreach (var t in allTransforms)
                {
                    if (t != null && t.gameObject.name.Equals("PanelInventory", StringComparison.OrdinalIgnoreCase))
                    {
                        panelInventory = t.gameObject;
                        break;
                    }
                }
                if (panelInventory != null) break;
            }
        }

        // 2. Đảm bảo PanelInventory có component InventoryView
        if (panelInventory != null)
        {
            var invView = panelInventory.GetComponent<InventoryView>() 
                       ?? panelInventory.GetComponentInChildren<InventoryView>(true);
            if (invView == null)
            {
                panelInventory.AddComponent<InventoryView>();
            }
        }

        // 3. Tự động tìm nút mở Túi Đồ (Valkyria (2) hoặc nút có chữ Túi đồ)
        if (inventoryButton == null)
        {
            var buttons = GetComponentsInChildren<UnityEngine.UI.Button>(true);
            foreach (var btn in buttons)
            {
                if (btn == null) continue;
                string btnName = btn.gameObject.name;
                if (btnName.Equals("Valkyria (2)", StringComparison.OrdinalIgnoreCase))
                {
                    inventoryButton = btn;
                    break;
                }
                var tmp = btn.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                if (tmp != null && tmp.text.IndexOf("Túi", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    inventoryButton = btn;
                    break;
                }
            }
        }

        if (inventoryButton != null)
        {
            inventoryButton.onClick.RemoveListener(OpenInventoryPanel);
            inventoryButton.onClick.AddListener(OpenInventoryPanel);
        }
    }

    private bool HasPersistentListener(UnityEngine.UI.Button button, string methodName)
    {
        if (button == null) return false;
        int count = button.onClick.GetPersistentEventCount();
        for (int i = 0; i < count; i++)
        {
            if (string.Equals(button.onClick.GetPersistentMethodName(i), methodName, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    private void OnDestroy()
    {
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.OnWalletUpdated -= HandleWalletUpdated;
            PlayerDataManager.Instance.OnProfileUpdated -= HandleProfileUpdated;
            PlayerDataManager.Instance.OnFormationUpdated -= HandleFormationUpdated;
            PlayerDataManager.Instance.OnHeroesUpdated -= HandleHeroesUpdated;
        }
    }

    private void UpdateUI()
    {
        AutoSetupProfileTexts();

        var mgr = PlayerDataManager.Instance;
        if (mgr == null) return;

        var profile = mgr.Profile;
        var wallet = mgr.Wallet;

        // Tính toán lực chiến tổng theo Cách 1: Đội hình ra trận (Active Team)
        long teamCp = mgr.CalculateActiveTeamCombatPower();

        if (playerNameText != null) playerNameText.text = profile.InGameName;
        if (playerLevelText != null) playerLevelText.text = $"Lv.{profile.Level}";
        if (combatPowerText != null) combatPowerText.text = PlayerWalletDocument.FormatCurrency(teamCp);
        if (goldText != null) goldText.text = wallet.FormattedGold;
        if (gemsText != null) gemsText.text = wallet.FormattedGems;
        if (energyText != null) energyText.text = $"{wallet.Energy}/{wallet.MaxEnergy}";

        Debug.Log($"[LobbySceneUI] Người chơi: {profile.InGameName} (Lv.{profile.Level}) | Lực chiến đội hình: {PlayerWalletDocument.FormatCurrency(teamCp)} | Vàng: {wallet.FormattedGold} | Gems: {wallet.FormattedGems} | Thể lực: {wallet.Energy}/{wallet.MaxEnergy}");
    }

    private void HandleWalletUpdated(PlayerWalletDocument wallet)
    {
        if (wallet == null) return;
        if (goldText != null) goldText.text = wallet.FormattedGold;
        if (gemsText != null) gemsText.text = wallet.FormattedGems;
        if (energyText != null) energyText.text = $"{wallet.Energy}/{wallet.MaxEnergy}";
    }

    private void HandleProfileUpdated(PlayerProfileDocument profile)
    {
        if (profile == null) return;
        if (playerNameText != null) playerNameText.text = profile.InGameName;
        if (playerLevelText != null) playerLevelText.text = $"Lv.{profile.Level}";
        if (combatPowerText != null) combatPowerText.text = profile.FormattedCombatPower;
    }

    private void HandleFormationUpdated(PlayerFormationDocument formation)
    {
        UpdateUI();
    }

    private void HandleHeroesUpdated(PlayerHeroesDocument heroes)
    {
        UpdateUI();
    }

    // ── Navigation Buttons ───────────────────────────────────────────────────

    public void GoToBattleScene()
    {
        SceneManager.LoadScene("BattleScene");
    }

    /// <summary>
    /// Mở màn hình Xếp Đội Hình (SetupGrid) theo chế độ Additive trên nền LobbyScene.
    /// </summary>
    public void GoToSetupGrid()
    {
        AdditiveSceneNavigator.Instance.OpenSubScene("SetupGrid", gameObject.scene.name);
    }

    /// <summary>
    /// Mở màn hình Triệu Hồi (GachaScene) theo chế độ Additive trên nền LobbyScene.
    /// </summary>
    public void GoToGachaScene()
    {
        AdditiveSceneNavigator.Instance.OpenSubScene("GachaScene", gameObject.scene.name);
    }

    public void OpenHeroPanel()
    {
        if (panelInventory != null && panelInventory.activeSelf)
        {
            panelInventory.SetActive(false);
        }

        if (panelHero != null)
        {
            bool wasActive = panelHero.activeSelf;
            panelHero.SetActive(true);

            // Nếu panel vừa được bật thì OnEnable của controller đã tự RefreshRoster, tránh gọi lặp
            if (wasActive)
            {
                var controller = panelHero.GetComponent<HeroRosterController>() 
                              ?? panelHero.GetComponentInChildren<HeroRosterController>(true);
                if (controller != null)
                {
                    controller.RefreshRoster();
                }
            }
        }
    }

    public void CloseHeroPanel()
    {
        if (panelHero != null)
        {
            panelHero.SetActive(false);
            UpdateUI();
        }
    }

    public void OpenInventoryPanel()
    {
        if (panelHero != null && panelHero.activeSelf)
        {
            panelHero.SetActive(false);
        }

        if (panelInventory != null)
        {
            bool wasActive = panelInventory.activeSelf;
            panelInventory.SetActive(true);

            if (wasActive)
            {
                var invView = panelInventory.GetComponent<InventoryView>() 
                           ?? panelInventory.GetComponentInChildren<InventoryView>(true);
                if (invView != null)
                {
                    invView.RefreshInventory();
                }
            }
        }
    }

    public void CloseInventoryPanel()
    {
        if (panelInventory != null)
        {
            panelInventory.SetActive(false);
            UpdateUI();
        }
    }
}
