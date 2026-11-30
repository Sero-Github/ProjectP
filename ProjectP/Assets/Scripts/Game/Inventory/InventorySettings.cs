using UnityEngine;

// 인벤토리 최대 칸과 확장 설정. 🎒 인벤토리 2장을 따른다.
// 최대 칸 = 기본 칸 + 확장 1회당 칸 × 확장 횟수. 확장 비용은 확장 CSV(InventoryExpansionTable)에서 읽는다.
[CreateAssetMenu(fileName = "InventorySettings", menuName = "ProjectP/Inventory/Inventory Settings")]
public class InventorySettings : ScriptableObject
{
    [Tooltip("확장하지 않은 인벤토리의 최대 칸 수")]
    [Min(0)]
    [SerializeField] private int baseCapacity = 50;
    [Tooltip("확장 1회에 늘어나는 칸 수")]
    [Min(0)]
    [SerializeField] private int slotsPerExpansion = 50;
    [Tooltip("확장 횟수(Expansion)와 필요 큐브(Cube) CSV")]
    [SerializeField] private TextAsset expansionCsv;

    private InventoryExpansionTable table;

    public int BaseCapacity => baseCapacity;
    public int SlotsPerExpansion => slotsPerExpansion;

    // 처음 쓸 때 한 번 읽는다. 인스펙터에서 CSV를 바꾸면 OnValidate가 다시 읽게 한다.
    public InventoryExpansionTable Table => table ??= InventoryExpansionTable.Parse(expansionCsv);

    private void OnValidate()
    {
        table = null;
    }
}
