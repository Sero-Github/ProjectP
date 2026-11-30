using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

// 창고 아래 바의 보유 블록 수 표시. 🎒 인벤토리 3장 "가진 블록 개수와 최대 인벤토리 개수"를 따른다.
// - 보유 블록 수는 Storage.HeldCount(인벤토리 + 가방 + 병합 칸)이고, 최대 칸과 함께 "N / 최대" 형태로 쓴다.
// - 가득 차면(최대 칸 이상) 보유 수를 빨간색으로 칠한다. 불러온 블록 때문에 칸을 넘은 경우도 그대로 보여 준다.
// - 마우스를 올리면 설명 창(BlockTooltip)에 가방, 인벤토리, 병합 칸의 블록 수를 나눠 보여 준다.
// 블록 수는 가방, 병합 칸, 분해 등 여러 곳에서 바뀌므로 매 프레임 값만 비교해, 바뀌었을 때만 글자를 다시 쓴다.
// 이 오브젝트의 글자(TMP_Text)는 Raycast Target이 켜져 있어야 마우스 진입을 받는다.
public class StorageCountView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    // LocaleTable 서식. {0} 보유 블록 수, {1} 최대 칸
    private const string FormatKey = "UI_HELD_BLOCKS";

    [Tooltip("비워 두면 Storage.Instance를 씁니다.")]
    [SerializeField] private Storage storage;
    [SerializeField] private TMP_Text countText;
    [SerializeField] private Color fullColor = new Color(0.86f, 0.27f, 0.27f, 1f);

    private int lastStorage = -1;
    private int lastBackpack = -1;
    private int lastMerge = -1;
    private int lastCapacity = -1;
    private string fullColorHex;

    private Storage Target => storage != null ? storage : Storage.Instance;

    private void Awake()
    {
        fullColorHex = "#" + ColorUtility.ToHtmlStringRGB(fullColor);
    }

    private void OnEnable()
    {
        lastCapacity = -1;
        Refresh();
    }

    private void OnDisable()
    {
        BlockTooltip.Hide(this);
    }

    private void LateUpdate()
    {
        Refresh();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        ShowTooltip();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        BlockTooltip.Hide(this);
    }

    private void Refresh()
    {
        Storage target = Target;
        if (target == null)
        {
            return;
        }

        int storageCount = target.BlockCount;
        int backpackCount = target.BackpackBlockCount;
        int mergeCount = target.MergeSlotBlockCount;
        int capacity = target.Capacity;
        if (storageCount == lastStorage && backpackCount == lastBackpack && mergeCount == lastMerge && capacity == lastCapacity)
        {
            return;
        }

        lastStorage = storageCount;
        lastBackpack = backpackCount;
        lastMerge = mergeCount;
        lastCapacity = capacity;

        int held = storageCount + backpackCount + mergeCount;
        string heldText = held >= capacity ? $"<color={fullColorHex}>{held:N0}</color>" : held.ToString("N0");
        if (countText != null)
        {
            countText.text = LocaleTable.Format(FormatKey, heldText, capacity.ToString("N0"));
        }

        if (BlockTooltip.IsShowing(this))
        {
            ShowTooltip();
        }
    }

    private void ShowTooltip()
    {
        Storage target = Target;
        if (target == null)
        {
            return;
        }

        int held = target.HeldCount;
        var rows = new System.Collections.Generic.List<(string, string)>
        {
            (LocaleTable.Get("UI_BACKPACK"), LocaleTable.Format("UI_COUNT", target.BackpackBlockCount)),
            (LocaleTable.Get("UI_INVENTORY"), LocaleTable.Format("UI_COUNT", target.BlockCount)),
        };

        // 병합 칸에 올려 둔 블록이 있을 때만 보여 준다. 없으면 두 줄의 합이 보유 블록 수와 같다.
        if (target.MergeSlotBlockCount > 0)
        {
            rows.Add((LocaleTable.Get("UI_MERGE_SLOT"), LocaleTable.Format("UI_COUNT", target.MergeSlotBlockCount)));
        }

        BlockTooltip.ShowText(this, LocaleTable.Get("UI_HELD_BLOCKS_TITLE"), $"{held:N0} / {target.Capacity:N0}", rows);
    }
}
