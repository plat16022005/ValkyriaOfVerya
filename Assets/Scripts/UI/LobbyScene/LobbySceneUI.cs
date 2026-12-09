using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Giao diện Sảnh chính (LobbyScene) theo chuẩn MVC 5 lớp.
/// <para>
/// Trách nhiệm thuần View:
/// - Giữ toàn bộ tham chiếu UI (`TextMeshProUGUI`, `Button`, `GameObject` các panel và chấm đỏ thông báo).
/// - Cung cấp các hàm cập nhật hiển thị (`RenderProfile`, `RenderWallet`, `SetLetterNotificationVisible`) cho <see cref="LobbySceneController"/>.
/// - Phát sự kiện (C# event) khi người dùng bấm các nút điều hướng trên sảnh.
/// - Bảo toàn nguyên vẹn tên class và các `[SerializeField]` đang được serialize trên GameObject `View` trong `LobbyScene.unity`.
/// </para>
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
    [SerializeField] private Button inventoryButton;

    [Header("── Panel Trang Bị (PanelEquipment) ──────────")]
    [Tooltip("Bảng quản lý Trang bị Tướng (PanelEquipment)")]
    [SerializeField] private GameObject panelEquipment;

    [Tooltip("Nút Trang Bị ở thanh điều hướng dưới để mở Panel Trang Bị")]
    [SerializeField] private Button equipmentButton;

    [Header("── Panel Hộp Thư (PanelLetter) ──────────────")]
    [Tooltip("Bảng Hộp thư người chơi (PanelLetter)")]
    [SerializeField] private GameObject panelLetter;

    [Tooltip("Nút Hộp thư (Letter) ở sảnh chính để mở PanelLetter")]
    [SerializeField] private Button letterButton;

    [Tooltip("Chấm đỏ thông báo trên nút Letter (con 'State' của Letter) khi có thư chưa đọc hoặc quà chưa nhận")]
    [SerializeField] private GameObject letterUnreadIndicator;

    [Header("── Panel Nhập Giftcode (PanelGiftcode) ──────")]
    [Tooltip("Bảng nhập mã quà tặng (PanelGiftcode)")]
    [SerializeField] private GameObject panelGiftcode;

    [Tooltip("Nút Quà tặng (Gift) ở sảnh chính để mở PanelGiftcode")]
    [SerializeField] private Button giftcodeButton;

    [Header("── Panel Chiến Dịch / Cốt Truyện (PanelSelectBattle) ──")]
    [Tooltip("Bảng chọn Chương và Ải Chiến dịch / Cốt truyện (PanelSelectBattle)")]
    [SerializeField] private GameObject panelSelectBattle;

    [Header("── Panel Xem Hồ Sơ Người Chơi (PanelPlayerProfile) ──")]
    [Tooltip("Bảng xem thông tin đầy đủ người chơi bất kỳ (3 đội hình, toàn bộ tướng sở hữu, trang bị)")]
    [SerializeField] private GameObject panelPlayerProfile;

    [Header("── Panel Cửa Hàng (PanelShop) ────────────────")]
    [Tooltip("Bảng Cửa hàng (PanelShop)")]
    [SerializeField] private GameObject panelShop;

    [Tooltip("Nút Cửa hàng (ShopButton) ở sảnh chính để mở PanelShop")]
    [SerializeField] private Button shopButton;

    [Header("── Panel Bảng Xếp Hạng (PanelLeaderboard) ──────")]
    [Tooltip("Bảng Xếp Hạng (PanelLeaderboard)")]
    [SerializeField] private GameObject panelLeaderboard;

    [Tooltip("Nút Bảng Xếp Hạng (Rank) ở sảnh chính để mở PanelLeaderboard")]
    [SerializeField] private Button leaderboardButton;

    [Header("── Panel Hồ Sơ Tài Khoản (PanelAccountProfile) ──")]
    [Tooltip("Trang Hồ sơ cá nhân, liên kết tài khoản Khách & Đăng xuất (PanelAccountProfile)")]
    [SerializeField] private GameObject panelAccountProfile;

    [Tooltip("Nút Avatar ở góc trên bên phải/cụm Avatar để mở trang Profile")]
    [SerializeField] private Button avatarProfileButton;

    [Header("── Các Nút Điều Hướng Khác ──────────────────")]
    [Tooltip("Nút Valkyria ở thanh điều hướng dưới để mở Panel Tướng")]
    [SerializeField] private Button valkyriaButton;

    [Tooltip("Nút Summon (Gacha) ở sảnh chính để mở GachaScene bằng Additive")]
    [SerializeField] private Button summonButton;

    [Tooltip("Nút Đội hình (SetupGrid) ở thanh điều hướng dưới để mở SetupGrid bằng Additive")]
    [SerializeField] private Button setupGridButton;

    public GameObject PanelHero => panelHero;
    public GameObject PanelInventory => panelInventory;
    public GameObject PanelEquipment => panelEquipment;
    public GameObject PanelLetter => panelLetter;
    public GameObject PanelGiftcode => panelGiftcode;
    public GameObject PanelSelectBattle => panelSelectBattle;
    public GameObject PanelPlayerProfile => panelPlayerProfile;
    public GameObject PanelShop => panelShop;
    public GameObject PanelLeaderboard => panelLeaderboard;
    public GameObject PanelAccountProfile => panelAccountProfile;

    public Button ValkyriaButton => valkyriaButton;
    public Button SummonButton => summonButton;
    public Button SetupGridButton => setupGridButton;
    public Button LeaderboardButton => leaderboardButton;
    public Button AvatarProfileButton => avatarProfileButton;
    public Transform BattleButtonTransform => transform.Find("BattleButton");

    // ── Events phát lên LobbySceneController ─────────────────────────────────
    public event Action OnOpenHeroRequested;
    public event Action OnCloseHeroRequested;
    public event Action OnOpenInventoryRequested;
    public event Action OnCloseInventoryRequested;
    public event Action OnOpenEquipmentRequested;
    public event Action OnCloseEquipmentRequested;
    public event Action OnOpenLetterRequested;
    public event Action OnCloseLetterRequested;
    public event Action OnOpenGiftcodeRequested;
    public event Action OnCloseGiftcodeRequested;
    public event Action OnGoToGachaRequested;
    public event Action OnGoToSetupGridRequested;
    public event Action OnGoToBattleRequested;
    public event Action OnOpenShopRequested;
    public event Action OnCloseShopRequested;
    public event Action OnOpenLeaderboardRequested;
    public event Action OnCloseLeaderboardRequested;
    public event Action OnOpenAccountProfileRequested;
    public event Action OnCloseAccountProfileRequested;

    private void Awake()
    {
        AutoFindReferences();
        EnsureControllerAttached();
    }

    private void Start()
    {
        AutoFindReferences();
        BindNavigationButtons();
        EnsureControllerAttached();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        AutoSetupProfileTexts();
    }
#endif

    private void EnsureControllerAttached()
    {
        if (!Application.isPlaying) return;
        if (GetComponent<LobbySceneController>() == null)
        {
            gameObject.AddComponent<LobbySceneController>();
        }
    }

    /// <summary>
    /// Tự động dò tìm toàn bộ các Text, Button và Panel trong LobbyScene nếu chưa được kéo trong Inspector.
    /// </summary>
    public void AutoFindReferences()
    {
        AutoSetupProfileTexts();
        AutoFindPanels();
        AutoFindNavigationButtons();
    }

    private void AutoSetupProfileTexts()
    {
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

    private void AutoFindPanels()
    {
        if (panelHero != null &&
            panelInventory != null &&
            panelEquipment != null &&
            panelLetter != null &&
            panelGiftcode != null &&
            panelSelectBattle != null &&
            panelPlayerProfile != null &&
            panelShop != null &&
            panelLeaderboard != null &&
            panelAccountProfile != null)
        {
            return;
        }

        var roots = gameObject.scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            var allTransforms = roots[i].GetComponentsInChildren<Transform>(true);
            foreach (var t in allTransforms)
            {
                if (t == null) continue;
                string goName = t.gameObject.name;

                if (panelHero == null && goName.Equals("PanelHero", StringComparison.OrdinalIgnoreCase))
                {
                    panelHero = t.gameObject;
                }
                else if (panelInventory == null && goName.Equals("PanelInventory", StringComparison.OrdinalIgnoreCase))
                {
                    panelInventory = t.gameObject;
                }
                else if (panelEquipment == null && goName.Equals("PanelEquipment", StringComparison.OrdinalIgnoreCase))
                {
                    panelEquipment = t.gameObject;
                }
                else if (panelLetter == null && goName.Equals("PanelLetter", StringComparison.OrdinalIgnoreCase))
                {
                    panelLetter = t.gameObject;
                }
                else if (panelGiftcode == null && goName.Equals("PanelGiftcode", StringComparison.OrdinalIgnoreCase))
                {
                    panelGiftcode = t.gameObject;
                }
                else if (panelSelectBattle == null && goName.Equals("PanelSelectBattle", StringComparison.OrdinalIgnoreCase))
                {
                    panelSelectBattle = t.gameObject;
                }
                else if (panelPlayerProfile == null && goName.Equals("PanelPlayerProfile", StringComparison.OrdinalIgnoreCase))
                {
                    panelPlayerProfile = t.gameObject;
                }
                else if (panelShop == null && goName.Equals("PanelShop", StringComparison.OrdinalIgnoreCase))
                {
                    panelShop = t.gameObject;
                }
                else if (panelLeaderboard == null && goName.Equals("PanelLeaderboard", StringComparison.OrdinalIgnoreCase))
                {
                    panelLeaderboard = t.gameObject;
                }
                else if (panelAccountProfile == null && goName.Equals("PanelAccountProfile", StringComparison.OrdinalIgnoreCase))
                {
                    panelAccountProfile = t.gameObject;
                }
            }
        }
    }

    private void AutoFindNavigationButtons()
    {
        if (leaderboardButton == null)
        {
            Transform directLb = transform.Find("LeaderboardButton");
            if (directLb != null)
            {
                leaderboardButton = directLb.GetComponent<Button>();
            }
        }

        var buttons = GetComponentsInChildren<Button>(true);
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
            else if (letterButton == null && btnName.Equals("Letter", StringComparison.OrdinalIgnoreCase))
            {
                letterButton = btn;
            }
            else if (giftcodeButton == null && btnName.Equals("Gift", StringComparison.OrdinalIgnoreCase))
            {
                giftcodeButton = btn;
            }
            else if (shopButton == null && btnName.Equals("ShopButton", StringComparison.OrdinalIgnoreCase))
            {
                shopButton = btn;
            }
            else if (leaderboardButton == null && (btnName.Equals("LeaderboardButton", StringComparison.OrdinalIgnoreCase) || btnName.Equals("RankButton", StringComparison.OrdinalIgnoreCase)))
            {
                leaderboardButton = btn;
            }
            else if (inventoryButton == null)
            {
                if (btnName.Equals("Valkyria (2)", StringComparison.OrdinalIgnoreCase))
                {
                    inventoryButton = btn;
                }
                else
                {
                    var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (tmp != null && tmp.text.IndexOf("Túi", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        inventoryButton = btn;
                    }
                }
            }
            else if (equipmentButton == null)
            {
                var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
                if ((tmp != null && tmp.text.IndexOf("Trang bị", StringComparison.OrdinalIgnoreCase) >= 0) ||
                    btnName.Equals("Valkyria (1)", StringComparison.OrdinalIgnoreCase))
                {
                    equipmentButton = btn;
                }
            }
        }

        if (letterButton != null && letterUnreadIndicator == null)
        {
            Transform stateTrans = letterButton.transform.Find("State");
            if (stateTrans != null)
            {
                letterUnreadIndicator = stateTrans.gameObject;
            }
        }

        if (leaderboardButton == null)
        {
            var allTransforms = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform tr = allTransforms[i];
                if (tr == null) continue;
                string n = tr.name;
                if (n.Equals("LeaderboardButton", StringComparison.OrdinalIgnoreCase) ||
                    n.Equals("RankButton", StringComparison.OrdinalIgnoreCase))
                {
                    leaderboardButton = tr.GetComponent<Button>();
                    if (leaderboardButton == null)
                    {
                        leaderboardButton = tr.gameObject.AddComponent<Button>();
                        var img = tr.GetComponent<Image>();
                        if (img != null) leaderboardButton.targetGraphic = img;
                    }
                    break;
                }
            }
        }

        if (avatarProfileButton == null)
        {
            Transform avatarRoot = transform.Find("RawImage/Avatar");
            if (avatarRoot == null)
            {
                var allTransforms = GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allTransforms.Length; i++)
                {
                    if (allTransforms[i] != null && allTransforms[i].name.Equals("Avatar", StringComparison.OrdinalIgnoreCase))
                    {
                        avatarRoot = allTransforms[i];
                        break;
                    }
                }
            }

            if (avatarRoot != null)
            {
                avatarProfileButton = avatarRoot.GetComponentInChildren<Button>(true);
            }
        }
    }

    public void BindNavigationButtons()
    {
        if (valkyriaButton != null)
        {
            valkyriaButton.onClick.RemoveListener(OpenHeroPanel);
            valkyriaButton.onClick.AddListener(OpenHeroPanel);
        }

        if (inventoryButton != null)
        {
            inventoryButton.onClick.RemoveListener(OpenInventoryPanel);
            inventoryButton.onClick.AddListener(OpenInventoryPanel);
        }

        if (equipmentButton != null)
        {
            equipmentButton.onClick.RemoveListener(OpenEquipmentPanel);
            equipmentButton.onClick.AddListener(OpenEquipmentPanel);
        }

        if (letterButton != null)
        {
            letterButton.onClick.RemoveListener(OpenLetterPanel);
            letterButton.onClick.AddListener(OpenLetterPanel);
        }

        if (giftcodeButton != null)
        {
            giftcodeButton.onClick.RemoveListener(OpenGiftcodePanel);
            giftcodeButton.onClick.AddListener(OpenGiftcodePanel);
        }

        if (shopButton != null)
        {
            shopButton.onClick.RemoveListener(OpenShopPanel);
            shopButton.onClick.AddListener(OpenShopPanel);
        }

        if (leaderboardButton != null)
        {
            leaderboardButton.onClick.RemoveListener(OpenLeaderboardPanel);
            leaderboardButton.onClick.AddListener(OpenLeaderboardPanel);
        }

        if (avatarProfileButton != null)
        {
            avatarProfileButton.onClick.RemoveListener(OpenAccountProfilePanel);
            avatarProfileButton.onClick.AddListener(OpenAccountProfilePanel);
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

    private static bool HasPersistentListener(Button button, string methodName)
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

    // ── Pure View Render Methods (Được gọi từ LobbySceneController) ──────────

    public void RenderProfile(string inGameName, int level, string formattedCombatPower)
    {
        AutoSetupProfileTexts();
        if (playerNameText != null) playerNameText.text = inGameName ?? "";
        if (playerLevelText != null) playerLevelText.text = $"Lv.{level}";
        if (combatPowerText != null) combatPowerText.text = formattedCombatPower ?? "0";
    }

    public void RenderWallet(string formattedGold, string formattedGems, int energy, int maxEnergy)
    {
        if (goldText != null) goldText.text = formattedGold ?? "0";
        if (gemsText != null) gemsText.text = formattedGems ?? "0";
        if (energyText != null) energyText.text = $"{energy}/{maxEnergy}";
    }

    public void SetLetterNotificationVisible(bool visible)
    {
        if (letterUnreadIndicator != null)
        {
            letterUnreadIndicator.SetActive(visible);
        }
    }

    public void HideOtherSubPanels(GameObject activePanel)
    {
        if (panelHero != null && panelHero != activePanel && panelHero.activeSelf)
        {
            panelHero.SetActive(false);
        }
        if (panelInventory != null && panelInventory != activePanel && panelInventory.activeSelf)
        {
            panelInventory.SetActive(false);
        }
        if (panelEquipment != null && panelEquipment != activePanel && panelEquipment.activeSelf)
        {
            panelEquipment.SetActive(false);
        }
        if (panelLetter != null && panelLetter != activePanel && panelLetter.activeSelf)
        {
            panelLetter.SetActive(false);
        }
        if (panelGiftcode != null && panelGiftcode != activePanel && panelGiftcode.activeSelf)
        {
            panelGiftcode.SetActive(false);
        }
        if (panelSelectBattle != null && panelSelectBattle != activePanel && panelSelectBattle.activeSelf)
        {
            panelSelectBattle.SetActive(false);
        }
        if (panelPlayerProfile != null && panelPlayerProfile != activePanel && panelPlayerProfile.activeSelf)
        {
            panelPlayerProfile.SetActive(false);
        }
        if (panelShop != null && panelShop != activePanel && panelShop.activeSelf)
        {
            panelShop.SetActive(false);
        }
        if (panelLeaderboard != null && panelLeaderboard != activePanel && panelLeaderboard.activeSelf)
        {
            panelLeaderboard.SetActive(false);
        }
        if (panelAccountProfile != null && panelAccountProfile != activePanel && panelAccountProfile.activeSelf)
        {
            panelAccountProfile.SetActive(false);
        }
    }

    public void SetPanelLeaderboard(GameObject panel)
    {
        if (panel != null) panelLeaderboard = panel;
    }

    public void SetPanelAccountProfile(GameObject panel)
    {
        if (panel != null) panelAccountProfile = panel;
    }

    public Sprite GetLobbyAvatarSprite()
    {
        if (avatarProfileButton == null) return null;

        var images = avatarProfileButton.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            var img = images[i];
            if (img != null && img.gameObject != avatarProfileButton.gameObject && img.sprite != null)
            {
                return img.sprite;
            }
        }

        return avatarProfileButton.image != null ? avatarProfileButton.image.sprite : null;
    }

    public bool HasAnyOpenOverlayPanel()
    {
        return (panelHero != null && panelHero.activeSelf) ||
               (panelInventory != null && panelInventory.activeSelf) ||
               (panelEquipment != null && panelEquipment.activeSelf) ||
               (panelLetter != null && panelLetter.activeSelf) ||
               (panelGiftcode != null && panelGiftcode.activeSelf) ||
               (panelSelectBattle != null && panelSelectBattle.activeSelf) ||
               (panelPlayerProfile != null && panelPlayerProfile.activeSelf) ||
               (panelShop != null && panelShop.activeSelf) ||
               (panelLeaderboard != null && panelLeaderboard.activeSelf) ||
               (panelAccountProfile != null && panelAccountProfile.activeSelf);
    }

    public bool IsStoryPanelOpen()
    {
        bool otherBlockingOpen =
            (panelHero != null && panelHero.activeSelf) ||
            (panelInventory != null && panelInventory.activeSelf) ||
            (panelEquipment != null && panelEquipment.activeSelf) ||
            (panelLetter != null && panelLetter.activeSelf) ||
            (panelGiftcode != null && panelGiftcode.activeSelf) ||
            (panelPlayerProfile != null && panelPlayerProfile.activeSelf) ||
            (panelShop != null && panelShop.activeSelf) ||
            (panelLeaderboard != null && panelLeaderboard.activeSelf) ||
            (panelAccountProfile != null && panelAccountProfile.activeSelf);

        if (otherBlockingOpen || panelSelectBattle == null || !panelSelectBattle.activeInHierarchy)
        {
            return false;
        }

        var selectBattleView = panelSelectBattle.GetComponent<SelectBattlePanelView>();
        return selectBattleView != null &&
               selectBattleView.PanelStory != null &&
               selectBattleView.PanelStory.activeInHierarchy;
    }

    // ── UI Button Relay Callbacks (Bảo toàn Persistent OnClick trong Scene) ──

    public void GoToBattleScene() => OnGoToBattleRequested?.Invoke();
    public void GoToSetupGrid() => OnGoToSetupGridRequested?.Invoke();
    public void GoToGachaScene() => OnGoToGachaRequested?.Invoke();
    public void OpenHeroPanel() => OnOpenHeroRequested?.Invoke();
    public void CloseHeroPanel() => OnCloseHeroRequested?.Invoke();
    public void OpenInventoryPanel() => OnOpenInventoryRequested?.Invoke();
    public void CloseInventoryPanel() => OnCloseInventoryRequested?.Invoke();
    public void OpenEquipmentPanel() => OnOpenEquipmentRequested?.Invoke();
    public void CloseEquipmentPanel() => OnCloseEquipmentRequested?.Invoke();
    public void OpenLetterPanel() => OnOpenLetterRequested?.Invoke();
    public void CloseLetterPanel() => OnCloseLetterRequested?.Invoke();
    public void OpenGiftcodePanel() => OnOpenGiftcodeRequested?.Invoke();
    public void CloseGiftcodePanel() => OnCloseGiftcodeRequested?.Invoke();
    public void OpenShopPanel() => OnOpenShopRequested?.Invoke();
    public void CloseShopPanel() => OnCloseShopRequested?.Invoke();
    public void OpenLeaderboardPanel() => OnOpenLeaderboardRequested?.Invoke();
    public void CloseLeaderboardPanel() => OnCloseLeaderboardRequested?.Invoke();
    public void OpenAccountProfilePanel() => OnOpenAccountProfileRequested?.Invoke();
    public void CloseAccountProfilePanel() => OnCloseAccountProfileRequested?.Invoke();
}
