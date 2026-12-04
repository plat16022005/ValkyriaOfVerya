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
            panelShop != null)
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
            }
        }
    }

    private void AutoFindNavigationButtons()
    {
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
}
