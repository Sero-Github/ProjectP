using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 블록 위에 마우스를 올리면 커서 오른쪽 위에 블록 설명을 띄우는 오버레이 창.
// 블록이 OnPointerEnter / OnPointerExit에서 Show / Hide를 부른다. 드래그 중에는 띄우지 않는다.
// 창이 화면 오른쪽이나 위쪽을 벗어나면 커서 왼쪽이나 아래쪽으로 옮긴다.
// 창 루트의 피벗은 (0, 0)이어야 하고, 부모는 화면 전체를 덮는 RectTransform이어야 한다.
// 창의 그래픽은 모두 Raycast Target을 꺼야 한다. 켜 두면 창이 커서를 가려 블록 Exit/Enter가 반복된다.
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

    private Block target;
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
            Instance.ShowInternal(block);
        }
    }

    // block을 넘기면 그 블록의 설명을 띄우고 있을 때만 닫는다.
    public static void Hide(Block block)
    {
        if (Instance != null && Instance.target == block)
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

    private void ShowInternal(Block block)
    {
        if (window == null)
        {
            return;
        }

        target = block;
        if (titleText != null)
        {
            titleText.text = BlockInfoText.GetKindName(block);
        }

        if (stateText != null)
        {
            stateText.text = BlockInfoText.GetStateText(block);
        }

        if (bodyText != null)
        {
            bodyText.text = BlockInfoText.GetBody(block, labelColorHex, valuePosition);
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
            // 띄운 블록이 분해 등으로 사라졌다.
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
