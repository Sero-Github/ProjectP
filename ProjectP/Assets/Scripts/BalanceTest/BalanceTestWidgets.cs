using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 밸런스 테스트 씬 UI를 코드로 만들 때 쓰는 작은 부품들. 글꼴은 TMP Settings의 기본 폰트(NotoSansKR)를 쓴다.
public static class BalanceTestWidgets
{
    public const float FontSize = 22f;
    public const float RowHeight = 36f;

    public static readonly Color PanelColor = new Color(0.96f, 0.96f, 0.96f, 0.9f);
    public static readonly Color BoxColor = new Color(1f, 1f, 1f, 0.95f);
    public static readonly Color ButtonColor = new Color(0.85f, 0.85f, 0.85f, 1f);
    public static readonly Color AccentColor = new Color(0.55f, 0.75f, 0.95f, 1f);
    public static readonly Color TextColor = new Color(0.12f, 0.12f, 0.12f, 1f);
    public static readonly Color TitleColor = new Color(0.25f, 0.35f, 0.55f, 1f);

    // Shift를 누른 채 누르면 10배씩 바뀐다.
    public static int StepMultiplier => Keyboard.current != null && Keyboard.current.shiftKey.isPressed ? 10 : 1;

    public static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    // 세로로 쌓는 상자. color가 있으면 배경을 깐다.
    public static RectTransform Column(string name, Transform parent, float spacing, int padding, Color? color = null)
    {
        RectTransform rect = CreateRect(name, parent);
        if (color.HasValue)
        {
            rect.gameObject.AddComponent<Image>().color = color.Value;
        }

        var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return rect;
    }

    // 가로 한 줄. 자식은 각자의 LayoutElement 너비를 쓴다.
    public static RectTransform Row(Transform parent, float height = RowHeight, float spacing = 6f)
    {
        RectTransform rect = CreateRect("Row", parent);
        var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;
        Size(rect, -1f, height);
        return rect;
    }

    // width가 0보다 작으면 남는 너비를 채운다.
    public static TextMeshProUGUI Text(Transform parent, string text, float width = -1f, float size = FontSize,
        TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        RectTransform rect = CreateRect("Text", parent);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.color = TextColor;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        Size(label, width, -1f);
        return label;
    }

    // 여러 줄 글. 높이는 내용에 맞춘다.
    public static TextMeshProUGUI Paragraph(Transform parent, string text, float size = FontSize)
    {
        TextMeshProUGUI label = Text(parent, text, -1f, size, TextAlignmentOptions.TopLeft);
        label.textWrappingMode = TextWrappingModes.Normal;
        label.overflowMode = TextOverflowModes.Overflow;
        label.richText = true;
        return label;
    }

    public static TextMeshProUGUI Title(Transform parent, string text)
    {
        TextMeshProUGUI label = Text(parent, $"<b>{text}</b>", -1f, FontSize + 4f);
        label.color = TitleColor;
        Size(label, -1f, RowHeight + 4f);
        return label;
    }

    public static Button Button(Transform parent, string label, Action onClick, float width = -1f, float size = FontSize)
    {
        RectTransform rect = CreateRect("Button", parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = ButtonColor;

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        button.colors = colors;
        if (onClick != null)
        {
            button.onClick.AddListener(() => onClick());
        }

        TextMeshProUGUI text = Text(rect, label, -1f, size, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        Size(rect, width, -1f);
        return button;
    }

    public static void SetButtonColor(Button button, Color color)
    {
        if (button != null && button.targetGraphic != null)
        {
            button.targetGraphic.color = color;
        }
    }

    public static void SetButtonLabel(Button button, string label)
    {
        TMP_Text text = button != null ? button.GetComponentInChildren<TMP_Text>() : null;
        if (text != null)
        {
            text.text = label;
        }
    }

    // [-] 값 [+]. 누르면 onStep(-1 또는 +1 × StepMultiplier)을 부른다. 값 글자를 돌려준다.
    public static TextMeshProUGUI Stepper(Transform parent, Action<int> onStep, float valueWidth, string minus = "-", string plus = "+")
    {
        Button(parent, minus, () => onStep(-StepMultiplier), RowHeight);
        TextMeshProUGUI value = Text(parent, string.Empty, valueWidth, FontSize, TextAlignmentOptions.Center);
        Button(parent, plus, () => onStep(StepMultiplier), RowHeight);
        return value;
    }

    // [◀] 값 [▶]. 목록에서 앞뒤로 고를 때 쓴다. Shift 배수는 쓰지 않는다.
    public static TextMeshProUGUI Selector(Transform parent, Action<int> onStep, float valueWidth)
    {
        Button(parent, "◀", () => onStep(-1), RowHeight, FontSize - 4f);
        TextMeshProUGUI value = Text(parent, string.Empty, valueWidth, FontSize, TextAlignmentOptions.Center);
        Button(parent, "▶", () => onStep(1), RowHeight, FontSize - 4f);
        return value;
    }

    // 마우스 휠로 세로 스크롤하는 영역. 내용을 넣을 Content를 돌려준다.
    public static RectTransform ScrollArea(Transform parent, Color background, float spacing, int padding)
    {
        RectTransform root = CreateRect("ScrollArea", parent);
        root.gameObject.AddComponent<Image>().color = background;
        var scroll = root.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        RectTransform viewport = CreateRect("Viewport", root);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        // 빈 곳에서도 휠 입력을 받도록 투명한 그래픽을 깐다.
        viewport.gameObject.AddComponent<Image>().color = Color.clear;

        RectTransform content = Column("Content", viewport, spacing, padding);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = content;
        return content;
    }

    public static TMP_InputField InputField(Transform parent, string placeholder, float width = -1f)
    {
        GameObject go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        var field = go.GetComponent<TMP_InputField>();
        field.pointSize = FontSize;
        if (field.placeholder is TMP_Text placeholderText)
        {
            placeholderText.text = placeholder;
        }

        Size(go.GetComponent<RectTransform>(), width, -1f);
        return field;
    }

    // 작은 색 상자. 블록 속성 색을 보여 줄 때 쓴다.
    public static Image Swatch(Transform parent, float size)
    {
        RectTransform rect = CreateRect("Swatch", parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        Size(rect, size, -1f);
        return image;
    }

    // 0보다 작은 값은 정하지 않는다. 너비를 정하지 않은 요소는 남는 너비를 나눠 갖는다.
    public static void Size(Component component, float width, float height)
    {
        var element = component.GetComponent<LayoutElement>();
        if (element == null)
        {
            element = component.gameObject.AddComponent<LayoutElement>();
        }

        if (width >= 0f)
        {
            element.preferredWidth = width;
            element.minWidth = width;
            element.flexibleWidth = 0f;
        }
        else
        {
            element.flexibleWidth = 1f;
        }

        if (height >= 0f)
        {
            element.preferredHeight = height;
            element.minHeight = height;
        }
    }

    public static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
