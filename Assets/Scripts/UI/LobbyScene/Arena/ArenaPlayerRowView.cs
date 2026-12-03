using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [View] Giao diện 1 dòng người chơi trong danh sách Đấu trường (<c>PlayersBattle.prefab</c>).
/// </summary>
public class ArenaPlayerRowView : MonoBehaviour
{
    [SerializeField] private Image avatarImage;
    [SerializeField] private Button battleButton;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text cpText;
    [SerializeField] private Button viewPlayerButton;
    [SerializeField] private TMP_Text rankText;

    private ArenaPlayerEntry boundEntry;
    private Action<ArenaPlayerEntry> challengeCallback;
    private Action<ArenaPlayerEntry> viewCallback;

    private void Awake()
    {
        AutoFindReferences();
        BindEvents();
    }

    public void AutoFindReferences()
    {
        if (avatarImage == null)
        {
            Transform t = transform.Find("Mask/Avatar");
            if (t != null) avatarImage = t.GetComponent<Image>();
        }

        if (battleButton == null)
        {
            Transform t = transform.Find("Battle");
            if (t != null) battleButton = t.GetComponent<Button>();
        }

        if (nameText == null)
        {
            Transform t = transform.Find("Battle/Name");
            if (t != null) nameText = t.GetComponent<TMP_Text>();
        }

        if (cpText == null)
        {
            Transform t = transform.Find("Battle/CP");
            if (t != null) cpText = t.GetComponent<TMP_Text>();
        }

        if (viewPlayerButton == null)
        {
            Transform t = transform.Find("Battle/ViewPlayer");
            if (t != null) viewPlayerButton = t.GetComponent<Button>();
        }

        if (rankText == null)
        {
            Transform t = transform.Find("Rank/Text (TMP)");
            if (t != null) rankText = t.GetComponent<TMP_Text>();
        }
    }

    private void BindEvents()
    {
        if (battleButton != null)
        {
            battleButton.onClick.RemoveListener(HandleChallengeClicked);
            battleButton.onClick.AddListener(HandleChallengeClicked);
        }

        if (viewPlayerButton != null)
        {
            viewPlayerButton.onClick.RemoveListener(HandleViewClicked);
            viewPlayerButton.onClick.AddListener(HandleViewClicked);
        }
    }

    public void Bind(
        ArenaPlayerEntry entry,
        Sprite avatarSprite,
        Action<ArenaPlayerEntry> onChallengeClicked,
        Action<ArenaPlayerEntry> onViewClicked)
    {
        AutoFindReferences();
        BindEvents();

        boundEntry = entry;
        challengeCallback = onChallengeClicked;
        viewCallback = onViewClicked;

        if (entry == null) return;

        if (rankText != null)
        {
            rankText.text = entry.Rank.ToString();
        }

        if (nameText != null)
        {
            nameText.text = entry.InGameName;
        }

        if (cpText != null)
        {
            cpText.text = entry.ArenaCombatPower.ToString("N0");
        }

        if (avatarImage != null && avatarSprite != null)
        {
            avatarImage.sprite = avatarSprite;
        }
    }

    private void HandleChallengeClicked()
    {
        if (boundEntry == null) return;
        challengeCallback?.Invoke(boundEntry);
    }

    private void HandleViewClicked()
    {
        if (boundEntry == null) return;
        viewCallback?.Invoke(boundEntry);
    }
}
