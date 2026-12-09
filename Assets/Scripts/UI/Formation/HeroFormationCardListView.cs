using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View] Quản lý hiển thị danh sách các thẻ Tướng (<see cref="GridHeroCard"/>) trong giao diện Xếp Đội Hình (SetupGrid) theo chuẩn MVC 5 lớp.
/// </summary>
public class HeroFormationCardListView : MonoBehaviour
{
    [Header("── Tham Chiếu UI ───────────────────────────────")]
    [SerializeField] private RectTransform contentContainer;
    [SerializeField] private GameObject heroCardPrefab;

    private readonly List<GridHeroCard> cardList = new List<GridHeroCard>();

    public static event Action OnCardsRendered;

    public void SyncReferencesFromController(RectTransform container, GameObject prefab)
    {
        if (contentContainer == null) contentContainer = container != null ? container : transform as RectTransform;
        if (heroCardPrefab == null) heroCardPrefab = prefab;
    }

    public void RenderCards(List<HeroPrefabMapping> mappings)
    {
        if (mappings == null) return;
        if (contentContainer == null) contentContainer = transform as RectTransform;

        var existingCards = contentContainer.GetComponentsInChildren<GridHeroCard>(true);
        cardList.Clear();
        cardList.AddRange(existingCards);

        for (int i = 0; i < mappings.Count; i++)
        {
            var mapping = mappings[i];
            if (mapping == null) continue;

            GridHeroCard card = null;
            if (i < cardList.Count)
            {
                card = cardList[i];
            }
            else if (heroCardPrefab != null)
            {
                GameObject cardObj = Instantiate(heroCardPrefab, contentContainer);
                cardObj.name = $"GridHeroCard_{mapping.displayName}";
                card = cardObj.GetComponent<GridHeroCard>() ?? cardObj.AddComponent<GridHeroCard>();
                cardList.Add(card);
            }

            if (card != null)
            {
                card.gameObject.SetActive(true);
                card.name = $"GridHeroCard_{mapping.displayName}";
                card.BindHero(mapping.heroStats, mapping.characterPrefab);
            }
        }

        for (int i = mappings.Count; i < cardList.Count; i++)
        {
            if (cardList[i] != null)
            {
                cardList[i].gameObject.SetActive(false);
            }
        }

        OnCardsRendered?.Invoke();
    }
}
