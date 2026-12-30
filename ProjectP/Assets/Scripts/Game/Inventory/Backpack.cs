using System;
using System.Collections.Generic;
using UnityEngine;

// 블록을 배치해 능력치를 얻는 가방. 📦 가방 2장을 따른다.
// - 그리드는 항상 최대 크기(7×5)로 그리고, 가방 레벨에 따라 왼쪽 위부터 해금된 W×H 칸에만 블록을 놓을 수 있다.
//   해금 영역이 왼쪽 위 기준이라 레벨이 올라도 이미 놓은 블록의 칸 좌표는 그대로다.
// - 가방은 최대 3개이며 bagIndex로 구분한다. 해금 크기가 (0, 0)이면 아직 열리지 않은 가방이다.
// - 지금 보고 있는 가방만 켜 두므로(BackpackTabView) 블록은 보이는 가방에만 놓인다. 꺼진 가방의 블록도 스탯과 보유 블록 수에 들어간다.
public class Backpack : BlockGrid
{
    // 초기화된 가방. 인벤토리 패널이나 탭이 꺼져 있어도 블록이 있을 수 있어 OnEnable이 아니라 초기화 때 등록한다.
    private static readonly List<Backpack> instances = new List<Backpack>();

    // 가방에 블록이 들어오거나 빠질 때 호출된다.
    // 인벤토리 패널이 꺼져 있으면 가방이 아직 초기화되지 않았을 수 있어, 구독 시점과 무관하도록 정적 이벤트로 둔다.
    public static event Action<Backpack> BlocksChanged;

    [Tooltip("가방 번호(0부터). 가방 레벨 CSV의 가방1~3 열과 연결된다.")]
    [Min(0)]
    [SerializeField] private int bagIndex;
    [SerializeField] private StorageSettings settings;
    [Tooltip("잠긴 칸의 테두리와 바탕 색")]
    [SerializeField] private Color lockedOutlineColor = new Color(0f, 0f, 0f, 0.15f);
    [SerializeField] private Color lockedFillColor = new Color(0f, 0f, 0f, 0.25f);
    [Tooltip("같은 액티브 스킬 블록을 하나 더 넣으려 할 때 띄울 안내 팝업")]
    [SerializeField] private MessagePopup messagePopup;

    private Vector2Int unlockedSize;

    public int BagIndex => bagIndex;
    // 미사용: 지금은 쓰는 곳이 없어 주석 처리함.
    // public Vector2Int UnlockedSize => unlockedSize;
    public bool IsUnlocked => unlockedSize.x > 0 && unlockedSize.y > 0;

    // 초기화된 가방 목록(가방 번호 순).
    public static IReadOnlyList<Backpack> All => instances;

    // 모든 가방에 놓인 블록 수. 드래그로 들어 올린 블록도 센다.
    public static int TotalHeldBlockCount
    {
        get
        {
            int count = 0;
            foreach (var backpack in instances)
            {
                count += backpack.HeldBlockCount;
            }

            return count;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // BlocksChanged는 비우지 않는다. 구독하는 쪽(SkillManager)이 꺼질 때 스스로 구독을 푼다.
        instances.Clear();
    }

    // 모든 가방에 놓인 블록.
    public static List<Block> GetAllPlacedBlocks()
    {
        var blocks = new List<Block>();
        foreach (var backpack in instances)
        {
            blocks.AddRange(backpack.PlacedBlocks.Keys);
        }

        return blocks;
    }

    // 씬의 모든 가방(꺼진 것 포함)을 초기화하고 가방 번호 순으로 돌려준다. 저장 파일을 불러올 때 쓴다.
    public static List<Backpack> FindAllInScene()
    {
        var found = new List<Backpack>(UnityEngine.Object.FindObjectsByType<Backpack>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        found.Sort((a, b) => a.bagIndex.CompareTo(b.bagIndex));
        foreach (var backpack in found)
        {
            backpack.EnsureInitialized();
        }

        return found;
    }

    // 패널이 꺼진 채 저장된 블록을 불러오면 Awake보다 먼저 초기화되므로 Awake 대신 여기서 등록한다.
    protected override void OnInitialized()
    {
        if (!instances.Contains(this))
        {
            instances.Add(this);
            instances.Sort((a, b) => a.bagIndex.CompareTo(b.bagIndex));
        }

        Changed += NotifyBlocksChanged;
        BackpackLevel.Changed += OnLevelChanged;
        ApplyLevel();
    }

    private void OnDestroy()
    {
        instances.Remove(this);
        BackpackLevel.Changed -= OnLevelChanged;
    }

    private void NotifyBlocksChanged()
    {
        BlocksChanged?.Invoke(this);
    }

    private void OnLevelChanged(int level)
    {
        ApplyLevel();
    }

    // 지금 가방 레벨의 해금 크기를 적용한다. 설정이 없으면 모든 칸을 쓴다.
    private void ApplyLevel()
    {
        Vector2Int size = settings != null
            ? settings.GetUnlockedSize(BackpackLevel.Level, bagIndex)
            : GridSize;
        SetUnlockedSize(size);
    }

    public void SetUnlockedSize(Vector2Int size)
    {
        size = Vector2Int.Max(Vector2Int.zero, Vector2Int.Min(size, GridSize));
        if (size == unlockedSize)
        {
            return;
        }

        unlockedSize = size;
        RefreshCellColors();
    }

    public override bool IsCellUsable(Vector2Int cell)
    {
        return cell.x < unlockedSize.x && cell.y < unlockedSize.y;
    }

    // 액티브 블록은 액티브 스킬 종류마다 모든 가방을 통틀어 하나만 넣을 수 있다.
    // 드래그 중인 블록은 원래 가방에서 빠져 있으므로(Detach) 같은 블록을 옮기는 것은 막지 않는다.
    public override bool TryAccept(Block block, UnityEngine.EventSystems.PointerEventData eventData)
    {
        if (block is ActiveSkillBlock active && HasPlacedActiveSkill(active.ActiveSkill, active))
        {
            // 드롭할 때 모든 대상에 차례로 묻기 때문에, 코어 조각이 이 가방 위에 있을 때만 팝업을 띄운다.
            if (IsInBounds(GetCellAtWorldPoint(block.CoreWorldPosition)) && messagePopup != null)
            {
                messagePopup.Show(LocaleTable.Get("SYSTEM_ACTIVE_SKILL_DUPLICATE"));
            }

            return false;
        }

        return base.TryAccept(block, eventData);
    }

    private static bool HasPlacedActiveSkill(ActiveSkillType skill, Block except)
    {
        foreach (Block placed in GetAllPlacedBlocks())
        {
            if (placed != except && placed is ActiveSkillBlock other && other.ActiveSkill == skill)
            {
                return true;
            }
        }

        return false;
    }

    protected override void GetCellColors(Vector2Int cell, out Color outline, out Color fill)
    {
        if (IsCellUsable(cell))
        {
            base.GetCellColors(cell, out outline, out fill);
            return;
        }

        outline = lockedOutlineColor;
        fill = lockedFillColor;
    }
}
