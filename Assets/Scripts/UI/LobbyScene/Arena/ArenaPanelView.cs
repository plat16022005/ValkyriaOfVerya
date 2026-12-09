using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện Bảng Đấu Trường (<c>PanelBattleArena</c>) trong <c>LobbyScene</c> theo chuẩn MVC 5 lớp.
/// </summary>
public class ArenaPanelView : MonoBehaviour
{
    [Header("── Thông Tin Bản Thân (DetailPlayer) ──────────────")]
    [SerializeField] private Image selfAvatarImage;
    [SerializeField] private TMP_Text selfNameText;
    [SerializeField] private TMP_Text selfCpText;
    [SerializeField] private TMP_Text selfRankText;
    [SerializeField] private TMP_Text attemptsText;

    [Header("── Điều Hướng & Nút Chức Năng ───────────────────")]
    [SerializeField] private Button backButton;
    [SerializeField] private Button valkyriaButton;
    [SerializeField] private Button gearButton;
    [SerializeField] private Button inventoryButton;
    [SerializeField] private Button formationButton;

    [Header("── Danh Sách Người Chơi Đấu Trường ───────────────")]
    [SerializeField] private Transform playerListContent;
    [SerializeField] private GameObject playerRowTemplate;

    [Header("── Popup Xác Nhận Khiêu Chiến (PanelConfirmBattle) ──")]
    [SerializeField] private GameObject panelConfirmBattle;
    [SerializeField] private TMP_Text confirmBattleMessageText;
    [SerializeField] private Button confirmBattleYesButton;
    [SerializeField] private Button confirmBattleNoButton;

    [Header("── Popup Thông Báo / Xem Đội Hình (PanelConfirm) ──")]
    [SerializeField] private GameObject panelConfirmInfo;
    [SerializeField] private TMP_Text infoDialogMessageText;
    [SerializeField] private Button infoDialogOkButton;

    [Header("── Popup Xem Thông Tin Người Chơi (PanelViewPlayer) ──")]
    [SerializeField] private GameObject panelViewPlayer;

    public GameObject PanelViewPlayer => panelViewPlayer;

    public event Action OnBackClicked;
    public event Action OnQuickHeroClicked;
    public event Action OnQuickGearClicked;
    public event Action OnQuickInventoryClicked;
    public event Action OnQuickFormationClicked;
    public event Action<ArenaPlayerEntry> OnPlayerChallengeClicked;
    public event Action<ArenaPlayerEntry> OnPlayerViewClicked;
    public event Action OnConfirmBattleYesClicked;
    public event Action OnConfirmBattleNoClicked;
    public event Action OnInfoDialogOkClicked;

    private readonly List<GameObject> spawnedRows = new List<GameObject>();

    private void Awake()
    {
        AutoFindReferences();
        BindUIEvents();
        HideChallengeConfirm();
        HideInfoDialog();
        if (panelViewPlayer != null)
        {
            panelViewPlayer.SetActive(false);
        }
    }

    public void AutoFindReferences()
    {
        Transform headerImg = transform.Find("Image");
        if (headerImg != null)
        {
            Transform detail = headerImg.Find("DetailPlayer");
            if (detail != null)
            {
                if (selfAvatarImage == null) selfAvatarImage = detail.Find("Mask/Avatar")?.GetComponent<Image>();
                if (selfNameText == null) selfNameText = detail.Find("Battle/Name")?.GetComponent<TMP_Text>();
                if (selfCpText == null) selfCpText = detail.Find("Battle/CP")?.GetComponent<TMP_Text>();
                if (selfRankText == null) selfRankText = detail.Find("Rank/Text (TMP)")?.GetComponent<TMP_Text>();
            }

            if (attemptsText == null)
            {
                var texts = headerImg.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    if (texts[i] != null && !string.IsNullOrEmpty(texts[i].text) && texts[i].text.Contains("Số lượt"))
                    {
                        attemptsText = texts[i];
                        break;
                    }
                }
            }

            Transform btnGroup = headerImg.Find("ButtonGroup");
            if (btnGroup != null)
            {
                if (valkyriaButton == null) valkyriaButton = btnGroup.Find("Valkyria")?.GetComponent<Button>();
                if (gearButton == null) gearButton = btnGroup.Find("Gear")?.GetComponent<Button>();
                if (inventoryButton == null)
                {
                    inventoryButton = (btnGroup.Find("Inventory")
                                    ?? btnGroup.Find("InventoryButton")
                                    ?? btnGroup.Find("Bag"))?.GetComponent<Button>();
                }
                if (formationButton == null) formationButton = btnGroup.Find("Infor")?.GetComponent<Button>();
            }
        }

        if (backButton == null)
        {
            backButton = transform.Find("Button")?.GetComponent<Button>();
        }

        if (playerListContent == null)
        {
            playerListContent = transform.Find("Scroll View/Viewport/Content");
        }

        if (playerRowTemplate == null && playerListContent != null && playerListContent.childCount > 0)
        {
            playerRowTemplate = playerListContent.GetChild(0).gameObject;
            playerRowTemplate.SetActive(false);
        }

        if (panelConfirmBattle == null)
        {
            panelConfirmBattle = transform.Find("PanelConfirmBattle")?.gameObject;
        }
        if (panelConfirmBattle != null)
        {
            Transform img = panelConfirmBattle.transform.Find("Image");
            if (img != null)
            {
                if (confirmBattleMessageText == null) confirmBattleMessageText = img.Find("Text (TMP)")?.GetComponent<TMP_Text>();
                if (confirmBattleYesButton == null) confirmBattleYesButton = img.Find("Button")?.GetComponent<Button>();
                if (confirmBattleNoButton == null) confirmBattleNoButton = img.Find("Button (1)")?.GetComponent<Button>();
            }
        }

        if (panelConfirmInfo == null)
        {
            panelConfirmInfo = transform.Find("PanelConfirm")?.gameObject;
        }
        if (panelConfirmInfo != null)
        {
            Transform img = panelConfirmInfo.transform.Find("Image");
            if (img != null)
            {
                if (infoDialogMessageText == null) infoDialogMessageText = img.Find("Text (TMP)")?.GetComponent<TMP_Text>();
                if (infoDialogOkButton == null) infoDialogOkButton = img.Find("Button")?.GetComponent<Button>();
            }
        }

        if (panelViewPlayer == null)
        {
            panelViewPlayer = transform.Find("PanelViewPlayer")?.gameObject;
        }
    }

    public void BindUIEvents()
    {
        if (backButton != null)
        {
            backButton.onClick.RemoveListener(HandleBackClicked);
            backButton.onClick.AddListener(HandleBackClicked);
        }
        if (valkyriaButton != null)
        {
            valkyriaButton.onClick.RemoveListener(HandleQuickHeroClicked);
            valkyriaButton.onClick.AddListener(HandleQuickHeroClicked);
        }
        if (gearButton != null)
        {
            gearButton.onClick.RemoveListener(HandleQuickGearClicked);
            gearButton.onClick.AddListener(HandleQuickGearClicked);
        }
        if (inventoryButton != null)
        {
            inventoryButton.onClick.RemoveListener(HandleQuickInventoryClicked);
            inventoryButton.onClick.AddListener(HandleQuickInventoryClicked);
        }
        if (formationButton != null)
        {
            formationButton.onClick.RemoveListener(HandleQuickFormationClicked);
            formationButton.onClick.AddListener(HandleQuickFormationClicked);
        }
        if (confirmBattleYesButton != null)
        {
            confirmBattleYesButton.onClick.RemoveListener(HandleConfirmYesClicked);
            confirmBattleYesButton.onClick.AddListener(HandleConfirmYesClicked);
        }
        if (confirmBattleNoButton != null)
        {
            confirmBattleNoButton.onClick.RemoveListener(HandleConfirmNoClicked);
            confirmBattleNoButton.onClick.AddListener(HandleConfirmNoClicked);
        }
        if (infoDialogOkButton != null)
        {
            infoDialogOkButton.onClick.RemoveListener(HandleInfoOkClicked);
            infoDialogOkButton.onClick.AddListener(HandleInfoOkClicked);
        }
    }

    private void HandleBackClicked() => OnBackClicked?.Invoke();
    private void HandleQuickHeroClicked() => OnQuickHeroClicked?.Invoke();
    private void HandleQuickGearClicked() => OnQuickGearClicked?.Invoke();
    private void HandleQuickInventoryClicked() => OnQuickInventoryClicked?.Invoke();
    private void HandleQuickFormationClicked() => OnQuickFormationClicked?.Invoke();
    private void HandleConfirmYesClicked() => OnConfirmBattleYesClicked?.Invoke();
    private void HandleConfirmNoClicked() => OnConfirmBattleNoClicked?.Invoke();
    private void HandleInfoOkClicked() => OnInfoDialogOkClicked?.Invoke();

    public void RenderSelfPlayer(ArenaPlayerEntry myEntry, Sprite avatarSprite)
    {
        if (myEntry == null) return;

        if (selfNameText != null) selfNameText.text = myEntry.InGameName;
        if (selfCpText != null) selfCpText.text = myEntry.ArenaCombatPower.ToString("N0");
        if (selfRankText != null) selfRankText.text = myEntry.Rank.ToString();
        if (selfAvatarImage != null && avatarSprite != null) selfAvatarImage.sprite = avatarSprite;
    }

    public void RenderAttempts(int remaining, int max)
    {
        if (attemptsText != null)
        {
            attemptsText.text = $"Số lượt còn: {Mathf.Max(0, remaining)}/{Mathf.Max(1, max)}";
        }
    }

    public void RenderPlayerList(IReadOnlyList<ArenaPlayerEntry> players, Func<string, Sprite> avatarResolver)
    {
        ClearSpawnedRows();

        if (playerListContent == null || playerRowTemplate == null || players == null) return;

        playerRowTemplate.SetActive(false);

        for (int i = 0; i < players.Count; i++)
        {
            ArenaPlayerEntry entry = players[i];
            if (entry == null) continue;

            GameObject rowObj = Instantiate(playerRowTemplate, playerListContent);
            rowObj.name = $"ArenaPlayer_{entry.Rank}_{entry.InGameName}";
            rowObj.SetActive(true);
            spawnedRows.Add(rowObj);

            var rowView = rowObj.GetComponent<ArenaPlayerRowView>() ?? rowObj.AddComponent<ArenaPlayerRowView>();
            Sprite avatar = avatarResolver != null ? avatarResolver(entry.AvatarHeroId) : null;
            rowView.Bind(
                entry,
                avatar,
                onChallengeClicked: e => OnPlayerChallengeClicked?.Invoke(e),
                onViewClicked: e => OnPlayerViewClicked?.Invoke(e));
        }
    }

    private void ClearSpawnedRows()
    {
        for (int i = 0; i < spawnedRows.Count; i++)
        {
            if (spawnedRows[i] != null)
            {
                Destroy(spawnedRows[i]);
            }
        }
        spawnedRows.Clear();

        // Đảm bảo dọn thêm mọi object thừa ngoài template (phòng trường hợp mở lại từ RAM)
        if (playerListContent != null)
        {
            for (int i = playerListContent.childCount - 1; i >= 0; i--)
            {
                GameObject child = playerListContent.GetChild(i).gameObject;
                if (child != playerRowTemplate)
                {
                    Destroy(child);
                }
            }
        }
    }

    public void ShowChallengeConfirm(string opponentName)
    {
        if (panelConfirmBattle == null) return;
        if (confirmBattleMessageText != null)
        {
            confirmBattleMessageText.text = $"Bạn có muốn khiêu chiến {opponentName} không?";
        }
        panelConfirmBattle.SetActive(true);
        panelConfirmBattle.transform.SetAsLastSibling();
    }

    public void HideChallengeConfirm()
    {
        if (panelConfirmBattle != null)
        {
            panelConfirmBattle.SetActive(false);
        }
    }

    public void ShowInfoDialog(string message)
    {
        if (panelConfirmInfo == null) return;
        if (infoDialogMessageText != null)
        {
            infoDialogMessageText.text = message ?? "";
        }
        panelConfirmInfo.SetActive(true);
        panelConfirmInfo.transform.SetAsLastSibling();
    }

    public void HideInfoDialog()
    {
        if (panelConfirmInfo != null)
        {
            panelConfirmInfo.SetActive(false);
        }
    }

    public void SetLoadingState(bool isLoading)
    {
        if (confirmBattleYesButton != null) confirmBattleYesButton.interactable = !isLoading;
        if (confirmBattleNoButton != null) confirmBattleNoButton.interactable = !isLoading;
    }
}
