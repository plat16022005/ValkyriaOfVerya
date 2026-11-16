using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// [UI Handler] Xử lý hiệu ứng phóng to / thu nhỏ khi Hover và Chọn (Select) Card Tướng.
/// <para>
/// <b>Cơ chế Single Selection:</b>
/// Khi chọn một Card mới, Card đang được chọn trước đó sẽ tự động thu nhỏ về tỉ lệ ban đầu (normalScale).
/// Hỗ trợ phân nhóm theo Container cha (Parent) để tránh ảnh hưởng đến các danh sách card ở UI khác.
/// </para>
/// </summary>
public class CardHeroScaleHandler : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    // Quản lý Card đang được chọn theo từng nhóm Container cha (Parent)
    private static readonly Dictionary<Transform, CardHeroScaleHandler> s_selectedCardsByParent = new Dictionary<Transform, CardHeroScaleHandler>();
    private static CardHeroScaleHandler s_globalSelected;

    /// <summary>
    /// Sự kiện thông báo khi trạng thái chọn của Card này thay đổi (true = được chọn, false = bỏ chọn).
    /// </summary>
    public event Action<bool> OnSelectionChanged;

    [Header("Target & Scale Config")]
    [Tooltip("Transform của CardHero (thằng cha cần scale). Nếu để trống sẽ tự lấy cha trực tiếp.")]
    [SerializeField] private RectTransform targetCard;

    [Tooltip("Tỉ lệ khi hover / selected")]
    [SerializeField] private Vector3 hoverScale = new Vector3(1.2f, 1.2f, 1f);
    
    [Tooltip("Tỉ lệ bình thường")]
    [SerializeField] private Vector3 normalScale = Vector3.one;

    [Tooltip("Thời gian chuyển đổi scale (giây)")]
    [SerializeField] private float transitionDuration = 0.15f;

    [Header("Selection Behavior")]
    [Tooltip("Nếu true: Click lại lần nữa sẽ bỏ chọn và thu nhỏ về bình thường.")]
    [SerializeField] private bool allowToggleDeselect = false;

    [Tooltip("Tự động gom nhóm theo Container cha: Chỉ deselect các card cùng chung danh sách/parent.")]
    [SerializeField] private bool groupByParent = true;

    // Trạng thái đã được nhấn chọn hay chưa
    private bool isSelected = false;
    private Coroutine scaleCoroutine;

    public bool IsSelected => isSelected;
    public RectTransform TargetCard => targetCard;

    private void Awake()
    {
        // Tự động tìm RectTransform của cha nếu chưa kéo vào Inspector
        if (targetCard == null)
        {
            targetCard = transform.parent as RectTransform;
        }
    }

    private void OnDisable()
    {
        // Thu dọn tham chiếu khi Card bị ẩn khỏi Hierarchy
        Transform groupKey = GetGroupKey();
        if (groupKey != null && s_selectedCardsByParent.TryGetValue(groupKey, out var cardInGroup) && cardInGroup == this)
        {
            s_selectedCardsByParent.Remove(groupKey);
        }

        if (s_globalSelected == this)
        {
            s_globalSelected = null;
        }

        if (isSelected)
        {
            isSelected = false;
            OnSelectionChanged?.Invoke(false);
        }

        if (scaleCoroutine != null)
        {
            StopCoroutine(scaleCoroutine);
            scaleCoroutine = null;
        }

        if (targetCard != null)
        {
            targetCard.localScale = normalScale;
        }
    }

    // Khi di chuột / trỏ vào Button (Rect)
    public void OnPointerEnter(PointerEventData eventData)
    {
        // Nếu đã được chọn rồi thì giữ nguyên 1.2, nếu chưa thì phóng to lên 1.2
        if (!isSelected)
        {
            SmoothScaleTo(hoverScale);
        }
    }

    // Khi rê chuột ra khỏi Button (Rect)
    public void OnPointerExit(PointerEventData eventData)
    {
        // CHỈ thu nhỏ về 1.0 nếu CHƯA được click chọn
        // Nếu ĐÃ click chọn (isSelected == true), giữ nguyên scale 1.2
        if (!isSelected)
        {
            SmoothScaleTo(normalScale);
        }
    }

    // Khi nhấn vào và thả ra (Click)
    public void OnPointerClick(PointerEventData eventData)
    {
        if (allowToggleDeselect && isSelected)
        {
            // Bấm lần nữa để hủy chọn
            Deselect();
        }
        else
        {
            // Chọn thẻ và cố định scale 1.2 (tự động bỏ chọn thẻ trước đó)
            Select();
        }
    }

    /// <summary>
    /// Chọn thẻ này: Tự động đưa thẻ được chọn trước đó về kích thước ban đầu, sau đó phóng to thẻ này.
    /// </summary>
    public void Select()
    {
        // 1. Deselect thẻ đang chọn trước đó trong cùng nhóm
        CardHeroScaleHandler previousSelected = GetCurrentSelectedInGroup();
        if (previousSelected != null && previousSelected != this)
        {
            previousSelected.Deselect();
        }

        // 2. Ghi nhận thẻ này là thẻ đang được chọn
        SetCurrentSelectedInGroup(this);

        isSelected = true;
        SmoothScaleTo(hoverScale);
        OnSelectionChanged?.Invoke(true);
    }

    /// <summary>
    /// Hủy chọn thẻ này và thu nhỏ về kích thước ban đầu.
    /// </summary>
    public void Deselect()
    {
        Transform groupKey = GetGroupKey();
        if (groupKey != null && s_selectedCardsByParent.TryGetValue(groupKey, out var cardInGroup) && cardInGroup == this)
        {
            s_selectedCardsByParent.Remove(groupKey);
        }

        if (s_globalSelected == this)
        {
            s_globalSelected = null;
        }

        isSelected = false;
        SmoothScaleTo(normalScale);
        OnSelectionChanged?.Invoke(false);
    }

    private Transform GetGroupKey()
    {
        if (!groupByParent) return null;
        if (targetCard != null && targetCard.parent != null) return targetCard.parent;
        return transform.parent;
    }

    private CardHeroScaleHandler GetCurrentSelectedInGroup()
    {
        Transform key = GetGroupKey();
        if (key != null)
        {
            if (s_selectedCardsByParent.TryGetValue(key, out var selected) && selected != null)
            {
                return selected;
            }
            return null;
        }

        return s_globalSelected;
    }

    private void SetCurrentSelectedInGroup(CardHeroScaleHandler handler)
    {
        Transform key = GetGroupKey();
        if (key != null)
        {
            if (handler != null)
            {
                s_selectedCardsByParent[key] = handler;
            }
            else
            {
                s_selectedCardsByParent.Remove(key);
            }
        }
        else
        {
            s_globalSelected = handler;
        }
    }

    private void SmoothScaleTo(Vector3 target)
    {
        if (targetCard == null) return;

        // Object đang inactive (VD: panel vừa mở / thẻ vừa được clone) thì không thể chạy Coroutine -> gán scale trực tiếp
        if (!isActiveAndEnabled)
        {
            scaleCoroutine = null;
            targetCard.localScale = target;
            return;
        }

        if (scaleCoroutine != null)
        {
            StopCoroutine(scaleCoroutine);
        }
        scaleCoroutine = StartCoroutine(ScaleRoutine(target));
    }

    private IEnumerator ScaleRoutine(Vector3 target)
    {
        Vector3 initial = targetCard.localScale;
        float elapsed = 0f;

        while (elapsed < transitionDuration)
        {
            elapsed += Time.unscaledDeltaTime; // Dùng unscaledDeltaTime để UI mượt ngay cả khi Pause game (Time.timeScale = 0)
            targetCard.localScale = Vector3.Lerp(initial, target, elapsed / transitionDuration);
            yield return null;
        }

        targetCard.localScale = target;
        scaleCoroutine = null;
    }
}
