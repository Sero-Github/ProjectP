using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 창고 슬롯 하나. Storage가 블록마다 만들며, 블록은 이 슬롯의 자식으로 들어간다.
// 블록 조각을 눌러도 클릭이 부모인 슬롯까지 올라오므로, 블록 위와 빈 여백 어디를 눌러도 슬롯 클릭이 된다.
// 드래그는 블록(블록 이동)이나 ScrollRect(스크롤)가 받고, 드래그가 시작되면 클릭은 일어나지 않는다.
// 오른쪽 위의 즐겨찾기 별은 즐겨찾기 블록이면 항상, 아니면 마우스를 올렸을 때만 보인다.
[RequireComponent(typeof(RectTransform))]
public class StorageSlot : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    private Storage owner;
    private Image outline;
    private Image fill;
    private FavoriteStar star;
    private bool hovered;
    // 블록을 드래그로 꺼내 슬롯이 비어 보이는 동안 true이다.
    private bool blockDetached;

    public RectTransform RectTransform { get; private set; }
    public Block Block { get; set; }
    // 분해 화면에서 분해 블록으로 선택되어 있는지. 색은 Storage가 정한다.
    public bool Selected { get; set; }

    public void Initialize(Storage storage, Image outlineImage, Image fillImage, FavoriteStar favoriteStar)
    {
        owner = storage;
        outline = outlineImage;
        fill = fillImage;
        star = favoriteStar;
        RectTransform = (RectTransform)transform;
        RefreshStar();
    }

    public void SetColors(Color outlineColor, Color fillColor)
    {
        if (outline != null)
        {
            outline.color = outlineColor;
        }

        if (fill != null)
        {
            fill.color = fillColor;
        }
    }

    public void SetBlockDetached(bool detached)
    {
        blockDetached = detached;
        RefreshStar();
    }

    // 블록을 슬롯에 넣은 뒤 부른다. 나중에 들어온 블록이 별을 덮지 않도록 별을 맨 위로 올린다.
    public void BringStarToFront()
    {
        if (star != null)
        {
            star.transform.SetAsLastSibling();
        }
    }

    // 즐겨찾기 여부와 마우스 위치에 맞춰 별을 보이거나 숨긴다.
    public void RefreshStar()
    {
        if (star == null)
        {
            return;
        }

        bool hasBlock = Block != null && !blockDetached;
        bool favorite = hasBlock && Block.IsFavorite;
        star.SetFavorite(favorite);
        star.SetVisible(hasBlock && (favorite || hovered));
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && owner != null)
        {
            owner.NotifySlotClicked(this);
        }
    }

    // 블록 조각이나 별 위에 있어도 슬롯 안이므로 나간 것으로 보지 않는다.
    public void OnPointerEnter(PointerEventData eventData)
    {
        // 다른 블록을 드래그하며 지나갈 때는 별을 띄우지 않는다.
        if (eventData.dragging)
        {
            return;
        }

        hovered = true;
        RefreshStar();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        RefreshStar();
    }

    private void OnDisable()
    {
        // 인벤토리를 닫는 동안 Exit를 받지 못하면 다시 열었을 때 별이 남아 있지 않도록 지운다.
        hovered = false;
        RefreshStar();
    }
}
