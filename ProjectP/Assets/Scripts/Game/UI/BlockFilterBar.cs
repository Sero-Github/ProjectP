using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 창고 위의 필터 줄. 표시 중인 블록 수와 필터 버튼을 보여 주고, 필터 창을 열고 닫는다.
// - 필터가 걸려 있으면 필터 버튼을 어두운 색으로 바꾼다. 초기화 버튼은 BlockFilterResetButton이 맡는다.
// - 필터 창은 가방을 일부 가리므로 창 바깥을 누르면 닫는다(블록 드래그를 시작할 때도 닫힌다).
//   누른 것은 그대로 아래 UI에 전달한다. 이 줄의 필터·초기화 버튼을 누를 때는 닫지 않는다.
// - 필터 창의 스탯 줄은 스탯 블록 버튼을 켰을 때만 보이고, 그만큼 창이 아래로 늘어난다.
// - 조건에 맞는 블록이 하나도 없으면 창고에 안내 문구를 보여 준다.
public class BlockFilterBar : MonoBehaviour
{
    // LocaleTable 서식. {0} 블록 수
    private const string AllKey = "UI_FILTER_ALL";
    private const string ActiveKey = "UI_FILTER_ACTIVE";
    private const string ShownKey = "UI_FILTER_SHOWN";

    [SerializeField] private Storage storage;
    [SerializeField] private TMP_Text countText;
    [Tooltip("조건에 맞는 블록이 없을 때 창고에 보이는 안내")]
    [SerializeField] private GameObject emptyMessage;

    [Header("필터 창")]
    [SerializeField] private RectTransform popup;
    [Tooltip("눌러도 필터 창을 닫지 않는 버튼(이 줄의 필터, 초기화 버튼)")]
    [SerializeField] private RectTransform[] keepOpenAreas;
    [Tooltip("스탯 블록 버튼을 켰을 때만 보이는 스탯 줄. 필터 창의 맨 아래에 둡니다.")]
    [SerializeField] private RectTransform statSection;
    [Tooltip("스탯 줄이 접혀 있을 때 필터 창의 높이")]
    [SerializeField] private float popupHeight = 530f;
    [Tooltip("스탯 줄이 펼쳐졌을 때 필터 창의 높이")]
    [SerializeField] private float expandedPopupHeight = 848f;

    [Header("필터 버튼")]
    [SerializeField] private Image border;
    [SerializeField] private Image fill;
    [SerializeField] private Image icon;
    [SerializeField] private Color normalBorderColor = new Color(0.5411765f, 0.5411765f, 0.5411765f, 1f);
    [SerializeField] private Color normalFillColor = Color.white;
    [SerializeField] private Color normalIconColor = new Color(0.13333334f, 0.13333334f, 0.13333334f, 1f);
    [Tooltip("필터가 걸려 있을 때 버튼의 테두리와 바탕 색")]
    [SerializeField] private Color activeColor = new Color(0.22745098f, 0.22745098f, 0.22745098f, 1f);
    [SerializeField] private Color activeIconColor = Color.white;

    private Camera uiCamera;

    private void Awake()
    {
        Canvas canvas = GetComponentInParent<Canvas>().rootCanvas;
        uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
    }

    private void OnEnable()
    {
        storage.ShownChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        storage.ShownChanged -= Refresh;
        ClosePopup();
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !popup.gameObject.activeSelf || !mouse.leftButton.wasPressedThisFrame)
        {
            return;
        }

        Vector2 position = mouse.position.ReadValue();
        if (Contains(popup, position))
        {
            return;
        }

        foreach (RectTransform area in keepOpenAreas)
        {
            if (Contains(area, position))
            {
                return;
            }
        }

        ClosePopup();
    }

    // 필터 버튼 OnClick에 연결한다.
    public void OnClickFilter()
    {
        popup.gameObject.SetActive(!popup.gameObject.activeSelf);
    }

    // 필터 창의 닫기 버튼 OnClick에 연결한다.
    public void ClosePopup()
    {
        popup.gameObject.SetActive(false);
    }

    private bool Contains(RectTransform area, Vector2 screenPosition)
    {
        return RectTransformUtility.RectangleContainsScreenPoint(area, screenPosition, uiCamera);
    }

    private void Refresh()
    {
        bool active = storage.Filter.IsActive;
        int shown = storage.ShownCount;

        // 필터는 없지만 병합 재료만 보이는 중이면 "전체"라고 쓰지 않는다.
        string key = active ? ActiveKey : shown < storage.BlockCount ? ShownKey : AllKey;
        countText.text = LocaleTable.Format(key, shown);
        emptyMessage.SetActive(shown == 0 && storage.BlockCount > 0);

        border.color = active ? activeColor : normalBorderColor;
        fill.color = active ? activeColor : normalFillColor;
        icon.color = active ? activeIconColor : normalIconColor;

        bool showStats = storage.Filter.IsStatBlockOn;
        statSection.gameObject.SetActive(showStats);
        popup.sizeDelta = new Vector2(popup.sizeDelta.x, showStats ? expandedPopupHeight : popupHeight);
    }
}
