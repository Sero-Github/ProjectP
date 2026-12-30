using UnityEngine;

// 가방과 인벤토리 설정. 📦 가방 2장, 🎒 인벤토리 2장을 따른다.
// 가방: 하나의 최대 크기는 가로 7칸, 세로 5칸이고, 최대 3개이다. 레벨별 크기와 비용은 가방 레벨 CSV에서 읽는다.
// 인벤토리: 최대 칸 = 기본 칸 + 확장 1회당 칸 × 확장 횟수. 확장 비용은 확장 CSV(InventoryExpansionTable)에서 읽는다.
[CreateAssetMenu(fileName = "StorageSettings", menuName = "ProjectP/Inventory/Storage Settings")]
public class StorageSettings : ScriptableObject
{
    [Header("가방")]
    [Tooltip("레벨(Level), 필요 큐브(Cube), 가방1~3 가로·세로 CSV")]
    [SerializeField] private TextAsset levelCsv;
    [Tooltip("CSV를 읽지 못했을 때 1번 가방의 크기")]
    [SerializeField] private Vector2Int fallbackSize = new Vector2Int(3, 3);
    [Tooltip("가방 하나의 최대 크기(가로, 세로). 그리드는 항상 이 크기로 그리고, 해금되지 않은 칸은 잠근다.")]
    [SerializeField] private Vector2Int maxSize = new Vector2Int(7, 5);
    [Min(1)]
    [SerializeField] private int maxBags = 3;

    [Header("인벤토리")]
    [Tooltip("확장 횟수(Expansion)와 필요 큐브(Cube) CSV")]
    [SerializeField] private TextAsset expansionCsv;
    [Tooltip("확장하지 않은 인벤토리의 최대 칸 수")]
    [Min(0)]
    [SerializeField] private int baseCapacity = 50;
    [Tooltip("확장 1회에 늘어나는 칸 수")]
    [Min(0)]
    [SerializeField] private int slotsPerExpansion = 50;

    private BagLevelTable bagLevels;
    private InventoryExpansionTable expansions;

    // 미사용: 지금은 쓰는 곳이 없어 주석 처리함.
    // public Vector2Int MaxSize => maxSize;
    // public int MaxBags => maxBags;
    public int BaseCapacity => baseCapacity;
    public int SlotsPerExpansion => slotsPerExpansion;

    // 두 표는 처음 쓸 때 한 번 읽는다. 인스펙터에서 CSV를 바꾸면 OnValidate가 다시 읽게 한다.
    public BagLevelTable BagLevels => bagLevels ??= BagLevelTable.Parse(levelCsv, maxBags, maxSize);
    public InventoryExpansionTable Expansions => expansions ??= InventoryExpansionTable.Parse(expansionCsv);

    // level의 bagIndex번째 가방 해금 크기. 레벨이 표보다 크면 마지막 레벨을 쓴다.
    public Vector2Int GetUnlockedSize(int level, int bagIndex)
    {
        BagLevelTable t = BagLevels;
        if (t.MaxLevel == 0)
        {
            return bagIndex == 0 ? fallbackSize : Vector2Int.zero;
        }

        t.TryGet(Mathf.Clamp(level, 1, t.MaxLevel), out BagLevelData data);
        return data.GetSize(bagIndex);
    }

    private void OnValidate()
    {
        bagLevels = null;
        expansions = null;
    }
}
