using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

// 병합 화면의 블록 슬롯. 즐겨찾기 블록은 받지 않고, 병합할 수 없는 액티브 블록은 안내 팝업을 띄우고 받지 않는다. 블록을 하나만 받으며, 이미 블록이 있으면 새 블록으로 교체하고 기존 블록은 창고로 돌려보낸다.
// 블록이 들어오거나 빠지면 BlockGrid.Changed가 호출되어 병합 결과 미리보기가 갱신된다.
// 병합 화면을 나가면 올려 둔 블록은 창고로 돌아간다(ReturnAllToStorage). 올려 둔 동안에는 창고 최대 칸을 셀 때 보유 블록으로 함께 센다(Storage.HeldCount).
// 병합할 블록 슬롯(isTargetSlot)은 다음을 더 맡는다.
// - 남은 병합 횟수가 없는 블록은 받지 않고 안내 팝업을 띄운다.
// - 블록이 있는 동안 창고에 재료로 쓸 수 있는 블록만 보이도록 필터를 건다. 비거나 병합 화면이 꺼지면 푼다.
public class MergeSlot : BlockGrid
{
    private const string NoRemainingCountKey = "SYSTEM_MERGE_TARGET_NO_REMAINING_COUNT";
    private const string NotMergeableKey = "SYSTEM_MERGE_NOT_MERGEABLE";

    [Tooltip("병합할 블록(좌측) 슬롯이면 체크합니다. 소모 블록 슬롯은 비워 둡니다.")]
    [SerializeField] private bool isTargetSlot;
    [Tooltip("남은 병합 횟수가 없는 블록을 넣으려 할 때 띄울 안내 팝업(병합할 블록 슬롯만)")]
    [SerializeField] private MessagePopup messagePopup;

    // 초기화된 병합 슬롯. 병합 화면이 켜져 있는지와 관계없이 등록해 둔다.
    private static readonly HashSet<MergeSlot> instances = new HashSet<MergeSlot>();

    // 모든 병합 슬롯에 올려 두었거나 드래그로 들어 올린 블록 수.
    public static int TotalHeldBlockCount
    {
        get
        {
            int count = 0;
            foreach (var slot in instances)
            {
                if (slot != null)
                {
                    count += slot.HeldBlockCount;
                }
            }

            return count;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instances.Clear();
    }

    // 모든 병합 슬롯에 올려 둔 블록을 창고로 돌려보낸다. 병합 화면을 나갈 때 UIManager가 부른다. (🧱 블록 병합 7장)
    // 오브젝트가 꺼지는 중에는 블록의 부모를 바꿀 수 없으므로, OnDisable이 아니라 화면을 끄기 전에 불러야 한다.
    public static void ReturnAllToStorage()
    {
        Storage storage = Storage.Instance;
        if (storage == null)
        {
            return;
        }

        foreach (var slot in instances)
        {
            Block block = slot != null ? slot.Block : null;
            if (block != null)
            {
                slot.RemoveBlock(block);
                storage.AddBlock(block);
            }
        }
    }

    protected override void OnInitialized()
    {
        instances.Add(this);
    }

    private void OnDestroy()
    {
        instances.Remove(this);
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        if (isTargetSlot)
        {
            Changed += ApplyStorageFilter;
            ApplyStorageFilter();
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        if (!isTargetSlot)
        {
            return;
        }

        Changed -= ApplyStorageFilter;

        if (Storage.Instance != null)
        {
            Storage.Instance.SetMaterialFilter(null);
        }

        if (messagePopup != null && messagePopup.IsOpen)
        {
            messagePopup.Close();
        }
    }

    // 병합할 블록(target)의 재료로 쓸 수 있는 블록인지. 종류별 조건(스탯 또는 스킬·속성)이 맞고,
    // 병합하지 않은 원본 블록이며, 즐겨찾기 블록이 아니어야 한다. 인접 여부는 배치에 따라 달라 보지 않는다.
    public static bool IsMaterialFor(Block target, Block candidate)
    {
        return target != null && candidate != null && candidate != target
            && !candidate.IsFavorite
            && !candidate.IsMerged
            && target.GetMergeMismatch(candidate) == Block.MergeMismatch.None;
    }

    private void ApplyStorageFilter()
    {
        Storage storage = Storage.Instance;
        if (storage == null)
        {
            return;
        }

        Block target = Block;
        storage.SetMaterialFilter(target != null ? candidate => IsMaterialFor(target, candidate) : null);
    }

    private static bool HasRemainingMerges(Block block)
    {
        return BlockManager.Instance != null && BlockManager.Instance.GetRemainingMerges(block) > 0;
    }

    public Block Block
    {
        get
        {
            foreach (var pair in PlacedBlocks)
            {
                return pair.Key;
            }

            return null;
        }
    }

    // 블록의 코어 조각이 놓인 칸.
    public Vector2Int CoreCell => Block != null ? PlacedBlocks[Block] : default;

    // 즐겨찾기 블록은 병합 재료로 쓸 수 없어 두 슬롯(병합할 블록, 소모 블록) 모두 받지 않는다.
    // false를 반환하면 블록은 드래그를 시작한 곳(창고, 가방)으로 돌아간다.
    public override bool TryAccept(Block block, PointerEventData eventData)
    {
        if (block.IsFavorite)
        {
            return false;
        }

        Vector2Int cell = GetCellAtWorldPoint(block.CoreWorldPosition);

        // 액티브 블록은 두 슬롯 모두 받지 않는다. 코어 조각이 이 슬롯 위에 있을 때만 팝업을 띄운다.
        if (!block.IsMergeable)
        {
            if (IsInBounds(cell))
            {
                ShowMessage(NotMergeableKey);
            }

            return false;
        }

        // 남은 병합 횟수가 없으면 어떤 재료로도 병합할 수 없으므로 병합할 블록 슬롯에 넣지 않는다.
        // 드롭할 때 모든 대상에 차례로 묻기 때문에, 코어 조각이 이 슬롯 위에 있을 때만 팝업을 띄운다.
        // 슬롯에 있던 블록을 바꾸기 전에 검사해, 기존 블록은 그대로 둔다.
        if (isTargetSlot && !HasRemainingMerges(block))
        {
            if (IsInBounds(cell) && messagePopup != null)
            {
                messagePopup.Show(LocaleTable.Get(NoRemainingCountKey));
            }

            return false;
        }

        Block existing = Block;
        if (existing == null || existing == block)
        {
            return base.TryAccept(block, eventData);
        }

        if (Storage.Instance == null)
        {
            return false;
        }

        // 기존 블록을 뺀 상태로 들어갈 수 있는지 확인하고, 안 되면 기존 블록을 그대로 둔다.
        Vector2Int existingCell = PlacedBlocks[existing];
        RemoveBlock(existing);

        if (!CanPlaceBlock(block, cell))
        {
            PlaceBlock(existing, existingCell);
            return false;
        }

        PlaceBlock(block, cell);
        Storage.Instance.AddBlock(existing);
        return true;
    }

    // 안내 팝업은 병합할 블록 슬롯에만 연결되어 있으므로, 이 슬롯에 없으면 다른 병합 슬롯의 팝업을 쓴다.
    private void ShowMessage(string key)
    {
        MessagePopup popup = messagePopup;
        foreach (var slot in instances)
        {
            if (popup == null && slot != null)
            {
                popup = slot.messagePopup;
            }
        }

        if (popup != null)
        {
            popup.Show(LocaleTable.Get(key));
        }
    }

    // 슬롯의 블록을 없앤다. 병합 재료로 소모될 때 쓴다.
    public void ClearBlock()
    {
        Block block = Block;
        if (block == null)
        {
            return;
        }

        RemoveBlock(block);
        Destroy(block.gameObject);
    }
}