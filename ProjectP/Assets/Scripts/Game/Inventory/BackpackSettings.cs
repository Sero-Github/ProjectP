using UnityEngine;

// 가방 레벨과 최대 크기 설정. 📦 가방 2장을 따른다.
// 가방 하나의 최대 크기는 가로 7칸, 세로 5칸이고, 가방은 최대 3개이다. 레벨별 크기와 비용은 가방 레벨 CSV에서 읽는다.
[CreateAssetMenu(fileName = "BackpackSettings", menuName = "ProjectP/Inventory/Backpack Settings")]
public class BackpackSettings : ScriptableObject
{
    [Tooltip("레벨(Level), 필요 큐브(Cube), 가방1~3 가로·세로 CSV")]
    [SerializeField] private TextAsset levelCsv;
    [Tooltip("가방 하나의 최대 크기(가로, 세로). 그리드는 항상 이 크기로 그리고, 해금되지 않은 칸은 잠근다.")]
    [SerializeField] private Vector2Int maxSize = new Vector2Int(7, 5);
    [Min(1)]
    [SerializeField] private int maxBags = 3;
    [Tooltip("CSV를 읽지 못했을 때 1번 가방의 크기")]
    [SerializeField] private Vector2Int fallbackSize = new Vector2Int(3, 3);

    private BagLevelTable table;

    public Vector2Int MaxSize => maxSize;
    public int MaxBags => maxBags;
    public BagLevelTable Table => table ??= BagLevelTable.Parse(levelCsv, maxBags, maxSize);

    // level의 bagIndex번째 가방 해금 크기. 레벨이 표보다 크면 마지막 레벨을 쓴다.
    public Vector2Int GetUnlockedSize(int level, int bagIndex)
    {
        BagLevelTable t = Table;
        if (t.MaxLevel == 0)
        {
            return bagIndex == 0 ? fallbackSize : Vector2Int.zero;
        }

        t.TryGet(Mathf.Clamp(level, 1, t.MaxLevel), out BagLevelData data);
        return data.GetSize(bagIndex);
    }

    private void OnValidate()
    {
        table = null;
    }
}
