using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện Bảng Chọn Chế Độ Chiến Đấu (<c>PanelSelectBattle</c>) trong <c>LobbyScene</c> theo chuẩn MVC 5 lớp.
/// <para>
/// Trách nhiệm thuần View:
/// - Quản lý cuốn sách chọn các chế độ đánh nhau: <c>Story</c> (Cốt truyện), <c>PvP</c> (Đấu trường), <c>Raid</c> (Đột kích) và nút <c>Close</c> (X).
/// - Điều khiển bật/tắt khung sách chọn chế độ và viền sáng (<c>Border</c>) của từng chế độ.
/// - Phát sự kiện C# lên <see cref="SelectBattlePanelController"/> khi người chơi chọn một chế độ hoặc bấm đóng.
/// </para>
/// </summary>
public class SelectBattlePanelView : MonoBehaviour
{
    [Header("── UI Bảng Chọn Chế Độ (PanelSelectBattle) ──")]
    [Tooltip("Khung sách chứa các nút chế độ chiến đấu (Image 2068055452)")]
    [SerializeField] private GameObject modeBookRoot;

    [Tooltip("Nút chế độ Cốt truyện (Story)")]
    [SerializeField] private Button storyModeButton;

    [Tooltip("Nút chế độ Đấu trường (PvP)")]
    [SerializeField] private Button pvpModeButton;

    [Tooltip("Nút chế độ Đột kích (Raid)")]
    [SerializeField] private Button raidModeButton;

    [Tooltip("Nút chế độ thứ 4 (Button (3))")]
    [SerializeField] private Button extraModeButton;

    [Tooltip("Danh sách 4 viền sáng của 4 ô chế độ (Border, Border (1), Border (2), Border (3))")]
    [SerializeField] private List<GameObject> modeBorders = new List<GameObject>();

    [Tooltip("Nút Đóng (X) ở góc trên phải PanelSelectBattle")]
    [SerializeField] private Button closeButton;

    [Header("── Các Panel Chế Độ Con ──────────────────────")]
    [Tooltip("Panel Chiến dịch Cốt truyện (PanelStory)")]
    [SerializeField] private GameObject panelStory;

    [Tooltip("Panel Đấu trường (PanelBattleArena)")]
    [SerializeField] private GameObject panelBattleArena;

    public Button StoryModeButton => storyModeButton;

    public GameObject PanelStory => panelStory;
    public GameObject PanelBattleArena => panelBattleArena;

    public event Action OnStoryModeClicked;
    public event Action OnPvpModeClicked;
    public event Action OnRaidModeClicked;
    public event Action OnExtraModeClicked;
    public event Action OnCloseClicked;

    private void Awake()
    {
        AutoFindReferences();
        BindUIEvents();
    }

    public void AutoFindReferences()
    {
        if (modeBookRoot == null)
        {
            Transform imgTr = transform.Find("Image");
            if (imgTr != null) modeBookRoot = imgTr.gameObject;
        }

        if (modeBookRoot != null)
        {
            Transform mRoot = modeBookRoot.transform;

            if (storyModeButton == null)
            {
                Transform t = mRoot.Find("Story") ?? mRoot.Find("Button");
                if (t != null) storyModeButton = t.GetComponent<Button>();
            }

            if (pvpModeButton == null)
            {
                Transform t = mRoot.Find("PvP") ?? mRoot.Find("Button (1)");
                if (t != null) pvpModeButton = t.GetComponent<Button>();
            }

            if (raidModeButton == null)
            {
                Transform t = mRoot.Find("Raid") ?? mRoot.Find("Button (2)");
                if (t != null) raidModeButton = t.GetComponent<Button>();
            }

            if (extraModeButton == null)
            {
                Transform t = mRoot.Find("Button (3)");
                if (t != null) extraModeButton = t.GetComponent<Button>();
            }

            if (modeBorders == null || modeBorders.Count == 0 || modeBorders.Exists(b => b == null))
            {
                modeBorders = new List<GameObject>();
                for (int i = 0; i < mRoot.childCount; i++)
                {
                    Transform child = mRoot.GetChild(i);
                    if (child != null && child.name.StartsWith("Border", StringComparison.OrdinalIgnoreCase))
                    {
                        modeBorders.Add(child.gameObject);
                    }
                }
            }
        }

        if (closeButton == null)
        {
            Transform closeTr = transform.Find("Button");
            if (closeTr != null) closeButton = closeTr.GetComponent<Button>();
        }

        if (panelStory == null)
        {
            Transform psTr = transform.Find("PanelStory");
            if (psTr != null) panelStory = psTr.gameObject;
        }

        if (panelBattleArena == null)
        {
            Transform pbaTr = transform.Find("PanelBattleArena");
            if (pbaTr != null) panelBattleArena = pbaTr.gameObject;
        }
    }

    public void BindUIEvents()
    {
        EnsureModeBordersVisible();

        if (storyModeButton != null)
        {
            storyModeButton.onClick.RemoveAllListeners();
            storyModeButton.onClick.AddListener(() =>
            {
                OnStoryModeClicked?.Invoke();
            });
        }

        if (pvpModeButton != null)
        {
            pvpModeButton.onClick.RemoveAllListeners();
            pvpModeButton.onClick.AddListener(() => OnPvpModeClicked?.Invoke());
        }

        if (raidModeButton != null)
        {
            raidModeButton.onClick.RemoveAllListeners();
            raidModeButton.onClick.AddListener(() => OnRaidModeClicked?.Invoke());
        }

        if (extraModeButton != null)
        {
            extraModeButton.onClick.RemoveAllListeners();
            extraModeButton.onClick.AddListener(() => OnExtraModeClicked?.Invoke());
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(() => OnCloseClicked?.Invoke());
        }
    }

    public void SetModeBookVisible(bool visible)
    {
        if (modeBookRoot != null && !modeBookRoot.activeSelf)
        {
            modeBookRoot.SetActive(true);
        }
        EnsureModeBordersVisible();
    }

    public void EnsureModeBordersVisible()
    {
        if (modeBorders == null) return;
        for (int i = 0; i < modeBorders.Count; i++)
        {
            if (modeBorders[i] != null && !modeBorders[i].activeSelf)
            {
                modeBorders[i].SetActive(true);
            }
        }
    }
}
