using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [View] Hiển thị bảng kết quả thăng cấp Tướng (PanelLevelUpSuccess).
/// Thuần túy nhận dữ liệu từ <see cref="HeroLevelUpResult"/> để render Avatar, Level cũ/mới và bảng chỉ số ATK/DEF/HP.
/// </summary>
public class LevelUpSuccessView : MonoBehaviour
{
    [Serializable]
    private struct StatRowUI
    {
        public TextMeshProUGUI BeforeText;
        public TextMeshProUGUI CurrentText;
        public GameObject UpArrowObject;
    }

    [Header("── Khung Chính & Avatar ────────────────────────")]
    [SerializeField] private Transform cardContainer;
    [SerializeField] private Image avatarHeroImage;

    [Header("── Cấp Độ (Before -> Current) ──────────────────")]
    [SerializeField] private TextMeshProUGUI beforeLevelText;
    [SerializeField] private TextMeshProUGUI currentLevelText;

    [Header("── Chỉ Số (ATK / DEF / HP) ─────────────────────")]
    [SerializeField] private StatRowUI atkRow;
    [SerializeField] private StatRowUI defRow;
    [SerializeField] private StatRowUI hpRow;

    [Header("── Nút Đóng / Xác Nhận ─────────────────────────")]
    [SerializeField] private Button confirmButton;

    public Transform CardContainer => cardContainer != null ? cardContainer : transform;
    public Button ConfirmButton => confirmButton;

    public event Action OnConfirmClicked;

    private void Awake()
    {
        AutoFindReferences();
        BindButtons();
    }

    private void OnDisable()
    {
        if (cardContainer != null)
        {
            cardContainer.localScale = Vector3.one;
        }
    }

    /// <summary>
    /// Hiển thị bảng thông báo kết quả thăng cấp với thông tin Tướng và các chỉ số trước/sau.
    /// </summary>
    public void Show(HeroLevelUpResult result, Sprite heroAvatar)
    {
        if (result == null) return;
        ShowProgression(
            heroAvatar,
            $"Lv.{result.OldLevel}",
            $"Lv.{result.NewLevel}",
            result.OldAtk, result.NewAtk,
            result.OldDef, result.NewDef,
            result.OldHp, result.NewHp);
    }

    /// <summary>
    /// Hiển thị bảng thông báo kết quả Tăng Phẩm Chất (giới hạn cấp độ & chỉ số trước/sau).
    /// </summary>
    public void ShowQualityPromote(HeroQualityPromoteResult result, Sprite heroAvatar)
    {
        if (result == null) return;
        ShowProgression(
            heroAvatar,
            $"Max Lv.{result.OldMaxLevel}",
            $"Max Lv.{result.NewMaxLevel}",
            result.OldAtk, result.NewAtk,
            result.OldDef, result.NewDef,
            result.OldHp, result.NewHp);
    }

    /// <summary>
    /// Hiển thị bảng thông báo kết quả Tăng Sao (bậc sao & chỉ số ATK/DEF/HP trước/sau).
    /// </summary>
    public void ShowStarPromote(HeroStarPromoteResult result, Sprite heroAvatar)
    {
        if (result == null) return;
        ShowProgression(
            heroAvatar,
            $"{result.OldStar} Sao",
            $"{result.NewStar} Sao",
            result.OldAtk, result.NewAtk,
            result.OldDef, result.NewDef,
            result.OldHp, result.NewHp);
    }

    private void ShowProgression(
        Sprite heroAvatar,
        string beforeLabel,
        string currentLabel,
        float oldAtk,
        float newAtk,
        float oldDef,
        float newDef,
        float oldHp,
        float newHp)
    {
        AutoFindReferences();
        BindButtons();

        if (avatarHeroImage != null && heroAvatar != null)
        {
            avatarHeroImage.sprite = heroAvatar;
            avatarHeroImage.enabled = true;
        }

        if (beforeLevelText != null) beforeLevelText.text = beforeLabel;
        if (currentLevelText != null) currentLevelText.text = currentLabel;

        ApplyStatRow(atkRow, oldAtk, newAtk);
        ApplyStatRow(defRow, oldDef, newDef);
        ApplyStatRow(hpRow, oldHp, newHp);

        if (cardContainer != null)
        {
            cardContainer.localScale = Vector3.one;
        }

        gameObject.SetActive(true);
    }

    /// <summary>
    /// Ẩn bảng thông báo kết quả thăng cấp.
    /// </summary>
    public void Hide()
    {
        if (cardContainer != null)
        {
            cardContainer.localScale = Vector3.one;
        }

        gameObject.SetActive(false);
    }

    /// <summary>
    /// Tự động liên kết các thành phần UI theo đúng cấu trúc Hierarchy của PanelLevelUpSuccess.
    /// </summary>
    public void AutoFindReferences()
    {
        if (cardContainer == null)
        {
            cardContainer = transform.Find("CardContainer") ?? transform.Find("Image");
        }

        Transform searchRoot = cardContainer != null ? cardContainer : transform;

        if (avatarHeroImage == null)
        {
            Transform avatarTrans = FindDeepChild(searchRoot, "AvatarHero");
            if (avatarTrans != null) avatarHeroImage = avatarTrans.GetComponent<Image>();
        }

        Transform levelTrans = FindDeepChild(searchRoot, "Level");
        if (levelTrans != null)
        {
            if (beforeLevelText == null)
            {
                beforeLevelText = levelTrans.Find("Image/Text (TMP)")?.GetComponent<TextMeshProUGUI>();
            }

            if (currentLevelText == null)
            {
                currentLevelText = levelTrans.Find("Image (1)/Text (TMP)")?.GetComponent<TextMeshProUGUI>();
            }

            if (beforeLevelText == null || currentLevelText == null)
            {
                var tmps = levelTrans.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (beforeLevelText == null && tmps.Length > 0) beforeLevelText = tmps[0];
                if (currentLevelText == null && tmps.Length > 1) currentLevelText = tmps[1];
            }
        }

        Transform statsRoot = FindDeepChild(searchRoot, "Stats") ?? searchRoot;
        FindStatRowRefs(statsRoot, "Atk", ref atkRow);
        FindStatRowRefs(statsRoot, "Def", ref defRow);
        FindStatRowRefs(statsRoot, "Hp", ref hpRow);

        if (confirmButton == null)
        {
            confirmButton = searchRoot.Find("Button")?.GetComponent<Button>();
            if (confirmButton == null)
            {
                foreach (var btn in GetComponentsInChildren<Button>(true))
                {
                    if (btn.transform != transform)
                    {
                        confirmButton = btn;
                        break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Gán sự kiện bấm cho nút Xác Nhận đóng bảng.
    /// </summary>
    public void BindButtons()
    {
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(HandleConfirmButtonClicked);
            confirmButton.onClick.AddListener(HandleConfirmButtonClicked);
        }
    }

    private void HandleConfirmButtonClicked()
    {
        Hide();
        OnConfirmClicked?.Invoke();
    }

    private static void ApplyStatRow(StatRowUI row, float oldVal, float newVal)
    {
        int oldRounded = Mathf.RoundToInt(oldVal);
        int newRounded = Mathf.RoundToInt(newVal);

        if (row.BeforeText != null)
        {
            row.BeforeText.text = oldRounded.ToString("N0", CultureInfo.InvariantCulture);
        }

        if (row.CurrentText != null)
        {
            row.CurrentText.text = newRounded.ToString("N0", CultureInfo.InvariantCulture);
        }

        if (row.UpArrowObject != null)
        {
            row.UpArrowObject.SetActive(newRounded > oldRounded);
        }
    }

    private static void FindStatRowRefs(Transform statsRoot, string rowName, ref StatRowUI row)
    {
        if (statsRoot == null) return;
        Transform rowTrans = FindDeepChild(statsRoot, rowName);
        if (rowTrans == null) return;

        if (row.BeforeText == null)
        {
            row.BeforeText = rowTrans.Find("BeforeStat")?.GetComponent<TextMeshProUGUI>();
        }

        Transform currentTrans = rowTrans.Find("CurrentStat");
        if (row.CurrentText == null && currentTrans != null)
        {
            row.CurrentText = currentTrans.GetComponent<TextMeshProUGUI>();
        }

        // Mỗi hàng có 2 Image ("Image" làm mũi tên >> và "Image" sau CurrentStat làm icon mũi tên tăng).
        if (row.UpArrowObject == null && currentTrans != null)
        {
            int curIdx = currentTrans.GetSiblingIndex();
            for (int i = curIdx + 1; i < rowTrans.childCount; i++)
            {
                Transform child = rowTrans.GetChild(i);
                if (child.GetComponent<Image>() != null)
                {
                    row.UpArrowObject = child.gameObject;
                    break;
                }
            }
        }
    }

    private static Transform FindDeepChild(Transform parent, string childName)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name.Equals(childName, StringComparison.OrdinalIgnoreCase)) return child;
            Transform found = FindDeepChild(child, childName);
            if (found != null) return found;
        }
        return null;
    }

#if UNITY_EDITOR
    private void Reset()
    {
        AutoFindReferences();
    }

    private void OnValidate()
    {
        AutoFindReferences();
    }
#endif
}

