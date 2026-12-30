using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 블록 제작 화면의 옵션 버튼. BlockCraftPanel이 견본 버튼을 복제해 묶음마다 만든다.
// 고르면 바탕색이 바뀌고 글자가 굵어진다. 속성 버튼은 자기 색이 진해진다. 해금 전 항목은 회색으로 보이고 누를 수 없다.
public class CraftOptionButton : MonoBehaviour
{
    // LocaleTable 서식. {0} 옵션 이름
    private const string LockedKey = "UI_CRAFT_LOCKED";

    [SerializeField] private Button button;
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text label;

    [SerializeField] private Color normalFillColor = Color.white;
    [SerializeField] private Color selectedFillColor = new Color(0.68f, 0.82f, 1f, 1f);
    [SerializeField] private Color lockedFillColor = new Color(0.72f, 0.72f, 0.72f, 1f);
    [SerializeField] private Color textColor = Color.black;
    [SerializeField] private Color lockedTextColor = new Color(0.42f, 0.42f, 0.42f, 1f);
    [Tooltip("속성 버튼을 골랐을 때 채도에 곱하는 값")]
    [SerializeField] private float selectedSaturation = 3f;
    [Tooltip("속성 버튼을 골랐을 때 밝기에 곱하는 값")]
    [SerializeField] private float selectedBrightness = 0.85f;

    private Func<string> getLabel;
    private Func<bool> isSelected;
    private Func<bool> isUnlocked;
    private Color? ownColor;

    // color가 있으면(속성) 흰색 대신 그 색을 쓰고, 고르면 같은 계열로 진해진다.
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
        fill.color = GetFillColor(unlocked, selected);

        label.text = unlocked ? getLabel() : LocaleTable.Format(LockedKey, getLabel());
        label.color = unlocked ? textColor : lockedTextColor;
        label.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
    }

    private Color GetFillColor(bool unlocked, bool selected)
    {
        if (!unlocked)
        {
            return lockedFillColor;
        }

        if (!ownColor.HasValue)
        {
            return selected ? selectedFillColor : normalFillColor;
        }

        if (!selected)
        {
            return ownColor.Value;
        }

        Color.RGBToHSV(ownColor.Value, out float hue, out float saturation, out float brightness);
        return Color.HSVToRGB(hue, Mathf.Clamp01(saturation * selectedSaturation), Mathf.Clamp01(brightness * selectedBrightness));
    }
}
