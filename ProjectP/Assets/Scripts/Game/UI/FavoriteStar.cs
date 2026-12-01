using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 창고 슬롯 오른쪽 위의 즐겨찾기 별. Storage가 슬롯마다 만들며, 누르면 슬롯 블록의 즐겨찾기를 켜고 끈다.
// - 즐겨찾기가 아니면 속이 빈 별, 즐겨찾기면 노란 별로 그린다. 보일지 말지는 StorageSlot이 정한다(SetVisible).
// - 클릭은 별이 먼저 받으므로 분해 화면의 슬롯 선택이 함께 일어나지 않는다.
// - 드래그 처리기가 없어서 별에서 시작한 드래그는 부모 ScrollRect로 넘어가 스크롤이 된다.
[RequireComponent(typeof(RectTransform), typeof(Image))]
public class FavoriteStar : MonoBehaviour, IPointerClickHandler
{
    private StorageSlot slot;
    private Image fill;
    private Image outline;
    private Color emptyOutlineColor;
    private Color favoriteFillColor;
    private Color favoriteOutlineColor;

    // 별 오브젝트를 만들어 슬롯 오른쪽 위에 붙인다. 속이 찬 별(fill)이 클릭을 받고, 테두리 별은 그 위에 겹친다.
    public static FavoriteStar Create(StorageSlot slot, float size, float margin,
        Color emptyOutlineColor, Color favoriteFillColor, Color favoriteOutlineColor)
    {
        var go = new GameObject("FavoriteStar", typeof(RectTransform), typeof(Image), typeof(FavoriteStar));
        var rect = (RectTransform)go.transform;
        rect.SetParent(slot.transform, false);
        rect.anchorMin = Vector2.one;
        rect.anchorMax = Vector2.one;
        rect.pivot = Vector2.one;
        rect.sizeDelta = new Vector2(size, size);
        rect.anchoredPosition = new Vector2(-margin, -margin);

        // 투명할 때도 별 영역 전체가 클릭을 받도록 알파 검사 없이 사각형으로 raycast한다.
        var fill = go.GetComponent<Image>();
        fill.sprite = StarSprite.Filled;
        fill.raycastTarget = true;

        var outlineGo = new GameObject("outline", typeof(RectTransform), typeof(Image));
        var outlineRect = (RectTransform)outlineGo.transform;
        outlineRect.SetParent(rect, false);
        outlineRect.anchorMin = Vector2.zero;
        outlineRect.anchorMax = Vector2.one;
        outlineRect.sizeDelta = Vector2.zero;

        var outline = outlineGo.GetComponent<Image>();
        outline.sprite = StarSprite.Outline;
        outline.raycastTarget = false;

        var star = go.GetComponent<FavoriteStar>();
        star.slot = slot;
        star.fill = fill;
        star.outline = outline;
        star.emptyOutlineColor = emptyOutlineColor;
        star.favoriteFillColor = favoriteFillColor;
        star.favoriteOutlineColor = favoriteOutlineColor;
        star.SetFavorite(false);
        return star;
    }

    // 오브젝트를 끄고 켜지 않고 이미지만 끈다. 슬롯이 꺼지는 중(OnDisable)에도 안전하게 부를 수 있다.
    // 꺼진 이미지는 raycast도 받지 않으므로 숨긴 별은 눌리지 않는다.
    public void SetVisible(bool visible)
    {
        fill.enabled = visible;
        outline.enabled = visible;
    }

    public void SetFavorite(bool favorite)
    {
        fill.color = favorite ? favoriteFillColor : Color.clear;
        outline.color = favorite ? favoriteOutlineColor : emptyOutlineColor;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || slot == null || slot.Block == null)
        {
            return;
        }

        // 바뀐 즐겨찾기에 맞춰 Storage가 슬롯을 다시 정렬하고 별 표시를 갱신한다.
        slot.Block.SetFavorite(!slot.Block.IsFavorite);
    }
}
