using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 가방 레벨업 버튼. 📦 가방 2장 "가방 레벨을 올리기 위해서는 큐브를 소모"를 따른다.
// - 첫 줄에 "가방 레벨업 Lv.n → n+1", 둘째 줄에 다음 레벨의 필요 큐브를 보여 준다.
// - 큐브가 모자라면 버튼을 끄고 필요 큐브를 빨간색으로 칠한다. 최대 레벨이면 버튼을 끄고 "최대 레벨"을 보여 준다.
// - 누르면 확인 팝업에서 예를 골라야 레벨을 올린다. 큐브가 줄면 RoundManager가 저장한다.
public class BackpackLevelUpButton : MonoBehaviour
{
    // LocaleTable 키
    private const string LabelKey = "UI_BACKPACK_LEVEL_UP";              // {0} 지금 레벨, {1} 다음 레벨
    private const string MaxLevelKey = "UI_BACKPACK_LEVEL_MAX";
    private const string ConfirmKey = "SYSTEM_BACKPACK_LEVEL_UP_CONFIRM"; // {0} 필요 큐브
    private const string CostKey = "UI_CUBE_COST";                       // {0} 필요 큐브

    [SerializeField] private BackpackSettings settings;
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text labelText;
    [SerializeField] private TMP_Text costText;
    [SerializeField] private Color costColor = new Color(0.4f, 0.4f, 0.4f, 1f);
    [SerializeField] private Color notEnoughColor = new Color(0.86f, 0.27f, 0.27f, 1f);
    [SerializeField] private ConfirmPopup confirmPopup;

    private void OnEnable()
    {
        CubeWallet.Changed += OnValueChanged;
        BackpackLevel.Changed += OnValueChanged;
        Refresh();
    }

    private void OnDisable()
    {
        CubeWallet.Changed -= OnValueChanged;
        BackpackLevel.Changed -= OnValueChanged;
    }

    // 버튼 OnClick에 연결한다.
    public void OnClick()
    {
        if (!BackpackLevel.CanLevelUp(settings))
        {
            Refresh();
            return;
        }

        string message = LocaleTable.Format(ConfirmKey, BackpackLevel.GetNextCost(settings));
        if (confirmPopup == null)
        {
            Debug.LogWarning($"{name}: 확인 팝업이 연결되지 않아 바로 레벨을 올립니다.", this);
            LevelUp();
            return;
        }

        confirmPopup.Show(message, LevelUp);
    }

    private void LevelUp()
    {
        BackpackLevel.TryLevelUp(settings);
        Refresh();
    }

    private void OnValueChanged(int value)
    {
        Refresh();
    }

    private void Refresh()
    {
        int level = BackpackLevel.Level;
        int cost = BackpackLevel.GetNextCost(settings);
        if (cost < 0)
        {
            SetTexts(LocaleTable.Get(MaxLevelKey), string.Empty, costColor);
            SetInteractable(false);
            return;
        }

        bool affordable = CubeWallet.CanAfford(cost);
        SetTexts(LocaleTable.Format(LabelKey, level, level + 1), LocaleTable.Format(CostKey, cost),
            affordable ? costColor : notEnoughColor);
        SetInteractable(affordable);
    }

    private void SetTexts(string label, string cost, Color color)
    {
        if (labelText != null)
        {
            labelText.text = label;
        }

        if (costText != null)
        {
            costText.text = cost;
            costText.color = color;
        }
    }

    private void SetInteractable(bool interactable)
    {
        if (button != null)
        {
            button.interactable = interactable;
        }
    }
}
