using UnityEngine;
using UnityEngine.UI;

// 필터 초기화 버튼. 창고 위(필터 버튼 오른쪽)와 필터 창 제목 오른쪽에 하나씩 있다.
// 누르면 모든 조건을 끈다. 필터가 걸려 있을 때만 누를 수 있고, 아니면 흐린 색으로 바꾸고 막는다.
public class BlockFilterResetButton : MonoBehaviour
{
    [SerializeField] private Storage storage;
    [SerializeField] private Button button;
    [SerializeField] private Image border;
    [SerializeField] private Image fill;
    [SerializeField] private Image icon;

    [Header("필터가 걸려 있을 때")]
    [SerializeField] private Color activeBorderColor = new Color(0.5411765f, 0.5411765f, 0.5411765f, 1f);
    [SerializeField] private Color activeFillColor = Color.white;
    [SerializeField] private Color activeIconColor = Color.black;

    [Header("필터가 없을 때")]
    [SerializeField] private Color inactiveBorderColor = new Color(0.8627451f, 0.8627451f, 0.8627451f, 1f);
    [SerializeField] private Color inactiveFillColor = new Color(0.94509804f, 0.94509804f, 0.94509804f, 1f);
    [SerializeField] private Color inactiveIconColor = new Color(0.76862746f, 0.76862746f, 0.76862746f, 1f);

    private void OnEnable()
    {
        storage.Filter.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        storage.Filter.Changed -= Refresh;
    }

    // 버튼 OnClick에 연결한다.
    public void OnClick()
    {
        storage.Filter.Clear();
    }

    private void Refresh()
    {
        bool active = storage.Filter.IsActive;
        button.interactable = active;
        border.color = active ? activeBorderColor : inactiveBorderColor;
        fill.color = active ? activeFillColor : inactiveFillColor;
        icon.color = active ? activeIconColor : inactiveIconColor;
    }
}
