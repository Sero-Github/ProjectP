using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 인벤토리 확장 버튼. 🎒 인벤토리 3장을 따른다.
// - 버튼 글자(UI_INVENTORY_EXTENSION "인벤토리 확대")와 다음 확장에 필요한 큐브를 보여 준다.
// - 큐브가 모자라면 버튼을 끄고 필요 큐브를 빨간색으로 칠한다. 최대로 확장했으면 버튼을 끄고 "최대 확장"을 보여 준다.
// - 누르면 확인 팝업에서 예를 골라야 확장한다. 큐브가 줄면 RoundManager가 저장한다.
public class InventoryExpandButton : MonoBehaviour
{
    // LocaleTable 키
    private const string LabelKey = "UI_INVENTORY_EXTENSION";
    private const string MaxExpandedKey = "UI_INVENTORY_EXTENSION_MAX";
    // {0} 필요 큐브, {1} 늘어나는 칸
    private const string ConfirmKey = "SYSTEM_INVENTORY_EXTENSION_CONFIRM";
    // {0} 필요 큐브
    private const string CostKey = "UI_CUBE_COST";

    [Tooltip("비워 두면 Storage.Instance를 씁니다.")]
    [SerializeField] private Storage storage;
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text labelText;
    [SerializeField] private TMP_Text costText;
    [SerializeField] private Color costColor = new Color(0.4f, 0.4f, 0.4f, 1f);
    [SerializeField] private Color notEnoughColor = new Color(0.86f, 0.27f, 0.27f, 1f);
    [SerializeField] private ConfirmPopup confirmPopup;

    private Storage Target => storage != null ? storage : Storage.Instance;

    private void OnEnable()
    {
        CubeWallet.Changed += OnValueChanged;
        InventoryExpansion.Changed += OnValueChanged;
        Refresh();
    }

    private void OnDisable()
    {
        CubeWallet.Changed -= OnValueChanged;
        InventoryExpansion.Changed -= OnValueChanged;
    }

    // 버튼 OnClick에 연결한다.
    public void OnClick()
    {
        Storage target = Target;
        if (target == null || !target.CanExpand)
        {
            Refresh();
            return;
        }

        string message = LocaleTable.Format(ConfirmKey, target.NextExpansionCost, target.SlotsPerExpansion);
        if (confirmPopup == null)
        {
            Debug.LogWarning($"{name}: 확인 팝업이 연결되지 않아 바로 확장합니다.", this);
            Expand();
            return;
        }

        confirmPopup.Show(message, Expand);
    }

    private void Expand()
    {
        Storage target = Target;
        if (target != null)
        {
            target.TryExpand();
        }

        Refresh();
    }

    private void OnValueChanged(int value)
    {
        Refresh();
    }

    private void Refresh()
    {
        Storage target = Target;
        if (target == null)
        {
            return;
        }

        int cost = target.NextExpansionCost;
        if (cost < 0)
        {
            SetTexts(LocaleTable.Get(MaxExpandedKey), string.Empty, costColor);
            SetInteractable(false);
            return;
        }

        bool affordable = CubeWallet.CanAfford(cost);
        SetTexts(LocaleTable.Get(LabelKey), LocaleTable.Format(CostKey, cost), affordable ? costColor : notEnoughColor);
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
