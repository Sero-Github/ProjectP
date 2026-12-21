using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 마우스를 올린 대상의 설명을 커서 오른쪽 위에 띄우는 오버레이 창.
// - 블록: 블록이 OnPointerEnter / OnPointerExit에서 Show / Hide를 부른다. 드래그 중에는 띄우지 않는다.
// - 그 밖의 UI(보유 블록 수 등): ShowText로 제목, 상태, 본문 줄을 직접 넘긴다. 줄 구분 없는 본문은 ShowBody로 넘긴다.
// 창이 화면 오른쪽이나 위쪽을 벗어나면 커서 왼쪽이나 아래쪽으로 옮긴다.
// 창 루트의 피벗은 (0, 0)이어야 하고, 부모는 화면 전체를 덮는 RectTransform이어야 한다.
// 창의 그래픽은 모두 Raycast Target을 꺼야 한다. 켜 두면 창이 커서를 가려 대상의 Exit/Enter가 반복된다.
public class BlockTooltip : MonoBehaviour
{
    public static BlockTooltip Instance { get; private set; }

    [SerializeField] private RectTransform window;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text stateText;
    [SerializeField] private TMP_Text bodyText;
    [Tooltip("커서에서 창까지의 거리")]
    [SerializeField] private Vector2 cursorOffset = new Vector2(16f, 16f);
    [Tooltip("본문 항목 이름의 색")]
    [SerializeField] private Color labelColor = new Color(0.45f, 0.45f, 0.45f, 1f);
    [Tooltip("본문 값이 시작하는 가로 위치(%)")]
    [SerializeField, Range(0f, 100f)] private float valuePosition = 48f;

    // 설명을 띄운 대상. 대상이 꺼지거나 사라지면 창을 닫는다.
    private Behaviour target;
    private string labelColorHex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        labelColorHex = "#" + ColorUtility.ToHtmlStringRGB(labelColor);
        if (window != null)
        {
            window.gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnDisable()
    {
        Hide();
    }

    public static void Show(Block block)
    {
        if (Instance != null && block != null)
        {
            Instance.ShowInternal(block, BlockInfoText.GetKindName(block), BlockInfoText.GetStateText(block),
                BlockInfoText.GetBody(block, Instance.labelColorHex, Instance.valuePosition));
        }
    }

    // 본문 줄은 (이름, 값) 목록이다. 이미 owner의 설명을 띄우고 있으면 내용만 바꾼다.
    public static void ShowText(Behaviour owner, string title, string state, IReadOnlyList<(string label, string value)> rows)
    {
        if (Instance == null || owner == null)
        {
            return;
        }

        var sb = new StringBuilder();
        foreach (var row in rows)
        {
            BlockInfoText.AppendRow(sb, row.label, row.value, Instance.labelColorHex, Instance.valuePosition);
        }

        Instance.ShowInternal(owner, title, state, sb.ToString());
    }

    // 본문을 (이름, 값) 줄로 나누지 않고 그대로 쓴다. 이미 owner의 설명을 띄우고 있으면 내용만 바꾼다.
    public static void ShowBody(Behaviour owner, string title, string state, string body)
    {
        if (Instance != null && owner != null)
        {
            Instance.ShowInternal(owner, title, state, body);
        }
    }

    public static bool IsShowing(Behaviour owner)
    {
        return Instance != null && owner != null && Instance.target == owner;
    }

    // owner의 설명을 띄우고 있을 때만 닫는다.
    public static void Hide(Behaviour owner)
    {
        if (Instance != null && Instance.target == owner)
        {
            Instance.Hide();
        }
    }

    public void Hide()
    {
        target = null;
        if (window != null)
        {
            window.gameObject.SetActive(false);
        }
    }

    private void ShowInternal(Behaviour owner, string title, string state, string body)
    {
        if (window == null)
        {
            return;
        }

        target = owner;
        if (titleText != null)
        {
            titleText.text = title;
        }

        if (stateText != null)
        {
            stateText.text = state;
        }

        if (bodyText != null)
        {
            bodyText.text = body;
        }

        window.gameObject.SetActive(true);
        // 본문 줄 수에 맞춰 창 높이를 바로 계산해야 화면 밖으로 나가는지 판단할 수 있다.
        LayoutRebuilder.ForceRebuildLayoutImmediate(window);
        FollowPointer();
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            // 띄운 대상이 분해 등으로 사라졌다.
            if (window != null && window.gameObject.activeSelf)
            {
                Hide();
            }

            return;
        }

        if (!target.isActiveAndEnabled)
        {
            Hide();
            return;
        }

        FollowPointer();
    }

    private void FollowPointer()
    {
        Pointer pointer = Pointer.current;
        var area = window.parent as RectTransform;
        if (pointer == null || area == null)
        {
            return;
        }

        Vector2 screenPoint = pointer.position.ReadValue();
        Canvas canvas = window.GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screenPoint, cam, out Vector2 cursor))
        {
            return;
        }

        Rect bounds = area.rect;
        Vector2 size = window.rect.size;

        // 기본은 커서 오른쪽 위. 넘치면 반대쪽으로 옮긴다.
        Vector2 pos = cursor + cursorOffset;
        if (pos.x + size.x > bounds.xMax)
        {
            pos.x = cursor.x - cursorOffset.x - size.x;
        }

        if (pos.y + size.y > bounds.yMax)
        {
            pos.y = cursor.y - cursorOffset.y - size.y;
        }

        pos.x = Mathf.Clamp(pos.x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - size.x));
        pos.y = Mathf.Clamp(pos.y, bounds.yMin, Mathf.Max(bounds.yMin, bounds.yMax - size.y));

        // pos는 부모 로컬 좌표에서 창의 왼쪽 아래(피벗) 위치다.
        window.localPosition = new Vector3(pos.x, pos.y, 0f);
    }
}
