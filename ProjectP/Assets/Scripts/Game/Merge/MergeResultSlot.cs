using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 병합 결과 미리보기. 두 병합 슬롯의 블록을 칸 좌표 그대로 합친 모양을 보여준다.
// 드롭 대상으로 등록하지 않고, 미리보기 블록은 raycast를 꺼서 직접 조작할 수 없다.
public class MergeResultSlot : BlockGrid
{
    // 병합 불가 메시지는 LocaleTable(Resources/LocaleTable.csv)의 SYSTEM_MERGE_* 키로 읽는다.

    // 병합할 블록(좌측). 결과 블록의 종류와 종류별 정보는 이 블록을 따른다.
    [SerializeField] private MergeSlot targetSlot;
    // 소모 블록(우측).
    [SerializeField] private MergeSlot materialSlot;
    // 병합이 불가능할 때 켤 경고 메시지(선택).
    [SerializeField] private GameObject invalidMessage;
    // 경고 메시지 텍스트(선택).
    [SerializeField] private TMP_Text invalidMessageText;
    // 병합 실행 버튼. 병합할 수 있을 때만 누를 수 있다.
    [SerializeField] private Button mergeButton;
    // 소모 블록이 액티브 블록이면 병합 전에 띄울 확인 팝업 (✨ 액티브 스킬 4장)
    [SerializeField] private ConfirmPopup confirmPopup;

    private static readonly Vector2Int[] NeighborDirections =
    {
        Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right
    };

    private Block previewBlock;
    private bool canMerge;

    // base를 호출하지 않아 BlockDropTargets에 등록되지 않는다.
    protected override void OnEnable()
    {
        if (targetSlot != null)
        {
            targetSlot.Changed += RefreshPreview;
        }

        if (materialSlot != null)
        {
            materialSlot.Changed += RefreshPreview;
        }

        RefreshPreview();
    }

    protected override void OnDisable()
    {
        if (targetSlot != null)
        {
            targetSlot.Changed -= RefreshPreview;
        }

        if (materialSlot != null)
        {
            materialSlot.Changed -= RefreshPreview;
        }
    }

    public override bool TryAccept(Block block, PointerEventData eventData)
    {
        return false;
    }

    // message가 null이면 경고 메시지를 숨긴다.
    private void SetInvalidMessage(string message)
    {
        if (invalidMessageText != null && message != null)
        {
            invalidMessageText.text = message;
        }

        if (invalidMessage != null)
        {
            invalidMessage.SetActive(message != null);
        }
    }

    public void RefreshPreview()
    {
        UpdatePreview();
        SetMergeButtonInteractable(canMerge);
    }

    // 미리보기 블록을 다시 만들고, 만들어졌으면 canMerge를 켠다.
    private void UpdatePreview()
    {
        ClearPreview();
        canMerge = false;

        Block target = targetSlot != null ? targetSlot.Block : null;
        Block material = materialSlot != null ? materialSlot.Block : null;

        if (target == null || material == null)
        {
            SetInvalidMessage(null);
            return;
        }

        HashSet<Vector2Int> cells = GetMergedCells(target, material);

        string invalidReason = GetMergeInvalidReason(target, material, cells);
        SetInvalidMessage(invalidReason);
        if (invalidReason != null)
        {
            return;
        }

        previewBlock = CreateResultBlock(target, material, cells);
        if (previewBlock == null)
        {
            return;
        }

        PlaceBlock(previewBlock, targetSlot.CoreCell);
        previewBlock.SetInteractable(false);
        canMerge = true;
    }

    // [병합] 버튼: 두 슬롯의 블록을 소모하고 병합된 블록을 창고로 보낸다.
    // 소모 블록이 액티브 블록이면 얻기 어려운 블록이므로 확인 팝업에서 [예]를 눌러야 병합한다.
    public void OnClickMerge()
    {
        if (!canMerge || Storage.Instance == null || BlockManager.Instance == null)
        {
            return;
        }

        if (materialSlot.Block is ActiveSkillBlock)
        {
            if (confirmPopup == null)
            {
                Debug.LogError($"{name}: 액티브 블록 확인 팝업이 연결되지 않아 병합하지 않았습니다.", this);
                return;
            }

            confirmPopup.Show(LocaleTable.Get("SYSTEM_ACTIVE_SKILL_CONSUME"), Merge);
            return;
        }

        Merge();
    }

    private void Merge()
    {
        if (!canMerge || Storage.Instance == null || BlockManager.Instance == null)
        {
            return;
        }

        Block target = targetSlot.Block;
        Block material = materialSlot.Block;
        HashSet<Vector2Int> cells = GetMergedCells(target, material);

        // 미리보기 블록은 raycast를 꺼 두었으므로 결과 블록은 새로 만든다.
        Block result = CreateResultBlock(target, material, cells);
        if (result == null)
        {
            return;
        }

        // 슬롯이 비면서 Changed로 미리보기와 버튼 상태가 갱신된다.
        targetSlot.ClearBlock();
        materialSlot.ClearBlock();

        Storage.Instance.AddBlock(result);
    }

    // 결과 블록은 병합할 블록과 같은 종류이고 종류별 정보(스탯, 속성·스킬·타격 우선순위 등)도 병합할 블록을 따른다.
    // 병합 횟수가 1 오르며, 원본 블록 점수는 두 블록의 원본 점수를 더한다.
    private Block CreateResultBlock(Block target, Block material, HashSet<Vector2Int> cells)
    {
        BlockManager blockManager = BlockManager.Instance;
        if (blockManager == null)
        {
            return null;
        }

        int baseScore = target.BaseScore + material.BaseScore;
        return blockManager.CreateMergedBlock(target, target.MergeCount + 1, baseScore, new List<Vector2Int>(cells), targetSlot.CoreCell);
    }

    // 두 블록이 슬롯에서 차지한 칸을 같은 좌표계로 합친다.
    private HashSet<Vector2Int> GetMergedCells(Block target, Block material)
    {
        var cells = new HashSet<Vector2Int>(targetSlot.GetOccupiedCells(target));
        cells.UnionWith(materialSlot.GetOccupiedCells(material));
        return cells;
    }

    private void SetMergeButtonInteractable(bool interactable)
    {
        if (mergeButton != null)
        {
            mergeButton.interactable = interactable;
        }
    }

    // 블록 종류별 조건(Block.GetMergeMismatch)이 맞고, 소모 블록이 원본 블록이고,
    // 병합할 블록에 남은 병합 횟수(최대 합 − 합)가 있으며, 합친 칸이 하나로 이어져 있어야 병합할 수 있다.
    // 큐브 비용 조건은 데이터가 생기면 추가한다.
    // 병합할 수 있으면 null, 없으면 경고 메시지를 반환한다.
    private string GetMergeInvalidReason(Block target, Block material, HashSet<Vector2Int> cells)
    {
        string mismatchMessage = GetMismatchMessage(target.GetMergeMismatch(material));
        if (mismatchMessage != null)
        {
            return mismatchMessage;
        }

        if (material.IsMerged)
        {
            return LocaleTable.Get("SYSTEM_MERGE_MATERIAL_NOT_ORIGINAL");
        }

        int remainingMerges = BlockManager.Instance != null ? BlockManager.Instance.GetRemainingMerges(target) : 0;
        if (remainingMerges <= 0)
        {
            return LocaleTable.Get("SYSTEM_MERGE_NO_REMAINING_COUNT");
        }

        if (!IsConnected(cells))
        {
            return LocaleTable.Get("SYSTEM_MERGE_NO_ATTACH_BLOCK");
        }

        return null;
    }

    // 종류와 속성이 다르면 지금처럼 코어 불일치 메시지를 쓴다. 맞으면 null이다.
    private static string GetMismatchMessage(Block.MergeMismatch mismatch)
    {
        switch (mismatch)
        {
            case Block.MergeMismatch.None:
                return null;
            case Block.MergeMismatch.DifferentStat:
                return LocaleTable.Get("SYSTEM_MERGE_NOT_SYNC_STAT");
            case Block.MergeMismatch.DifferentSkill:
                return LocaleTable.Get("SYSTEM_MERGE_NOT_SYNC_SKILL");
            case Block.MergeMismatch.NotMergeable:
                return LocaleTable.Get("SYSTEM_MERGE_NOT_MERGEABLE");
            default:
                return LocaleTable.Get("SYSTEM_MERGE_NOT_SYNC_CORE");
        }
    }

    private static bool IsConnected(HashSet<Vector2Int> cells)
    {
        if (cells.Count == 0)
        {
            return false;
        }

        var visited = new HashSet<Vector2Int>();
        var queue = new Queue<Vector2Int>();

        foreach (var cell in cells)
        {
            queue.Enqueue(cell);
            visited.Add(cell);
            break;
        }

        while (queue.Count > 0)
        {
            Vector2Int cell = queue.Dequeue();
            foreach (var direction in NeighborDirections)
            {
                Vector2Int next = cell + direction;
                if (cells.Contains(next) && visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return visited.Count == cells.Count;
    }

    private void ClearPreview()
    {
        if (previewBlock == null)
        {
            return;
        }

        RemoveBlock(previewBlock);
        Destroy(previewBlock.gameObject);
        previewBlock = null;
    }
}