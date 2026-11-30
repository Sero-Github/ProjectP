using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 창고 슬롯 하나. Storage가 블록마다 만들며, 블록은 이 슬롯의 자식으로 들어간다.
// 블록 조각을 눌러도 클릭이 부모인 슬롯까지 올라오므로, 블록 위와 빈 여백 어디를 눌러도 슬롯 클릭이 된다.
// 드래그는 블록(블록 이동)이나 ScrollRect(스크롤)가 받고, 드래그가 시작되면 클릭은 일어나지 않는다.
[RequireComponent(typeof(RectTransform))]
public class StorageSlot : MonoBehaviour, IPointerClickHandler
{
    private Storage owner;
    private Image outline;
    private Image fill;

    public RectTransform RectTransform { get; private set; }
    public Block Block { get; set; }

    public void Initialize(Storage storage, Image outlineImage, Image fillImage)
    {
        owner = storage;
        outline = outlineImage;
        fill = fillImage;
        RectTransform = (RectTransform)transform;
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

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && owner != null)
        {
            owner.NotifySlotClicked(this);
        }
    }
}
