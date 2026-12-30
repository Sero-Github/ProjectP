using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 블록 제작 화면의 옵션 버튼. BlockCraftPanel이 견본 버튼을 복제해 묶음마다 만든다.
// 고르면 테두리가 굵고 진해진다. 해금 전 항목은 회색으로 보이고 누를 수 없다.
public class CraftOptionButton : MonoBehaviour
{
    // LocaleTable 서식. {0} 옵션 이름
    private const string LockedKey = "UI_CRAFT_LOCKED";

    [SerializeField] private Button button;
    [SerializeField] private Image border;
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text label;

    [SerializeField] private Color normalBorderColor = new Color(0.5411765f, 0.5411765f, 0.5411765f, 1f);
    [SerializeField] private Color selectedBorderColor = new Color(0.13333334f, 0.13333334f, 0.13333334f, 1f);
    [SerializeField] private Color normalFillColor = Color.white;
    [SerializeField] private Color selectedFillColor = new Color(0.82f, 0.9f, 1f, 1f);
    [SerializeField] private Color lockedFillColor = new Color(0.72f, 0.72f, 0.72f, 1f);
    [SerializeField] private Color textColor = Color.black;
    [SerializeField] private Color lockedTextColor = new Color(0.42f, 0.42f, 0.42f, 1f);
    [SerializeField] private float normalThickness = 2f;
    [SerializeField] private float selectedThickness = 6f;

    private Func<string> getLabel;
    private Func<bool> isSelected;
    private Func<bool> isUnlocked;
    private Color? ownColor;

    // color가 있으면(속성) 골라도 그 색을 유지한다.
    public void Setup(Func<string> labelGetter, Func<bool> selectedGetter, Func<bool> unlockedGetter, Color? color, Action onClick)
    {
        getLabel = labelGetter;
        isSelected = selectedGetter;
        isUnlocked = unlockedGetter;
        ownColor = color;
        button.onClick.AddListener(() => onClick());
    }

    public void Refresh()
    {
        bool unlocked = isUnlocked();
        bool selected = isSelected();

        button.interactable = unlocked;
        border.color = selected ? selectedBorderColor : normalBorderColor;
        fill.color = !unlocked ? lockedFillColor : ownColor ?? (selected ? selectedFillColor : normalFillColor);

        float thickness = selected ? selectedThickness : normalThickness;
        fill.rectTransform.offsetMin = new Vector2(thickness, thickness);
        fill.rectTransform.offsetMax = new Vector2(-thickness, -thickness);

        label.text = unlocked ? getLabel() : LocaleTable.Format(LockedKey, getLabel());
        label.color = unlocked ? textColor : lockedTextColor;
        label.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
    }
}
