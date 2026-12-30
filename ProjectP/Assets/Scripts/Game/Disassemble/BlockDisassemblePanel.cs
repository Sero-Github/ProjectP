using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 수동 블록 분해 화면. 🧱 블록 분해 문서 2장, 3장을 따른다.
// - 화면이 켜지면 창고를 선택 모드로 바꾸고, 슬롯을 클릭할 때마다 분해 블록 선택을 토글한다.
// - 1개 이상 선택하면 분해 버튼이 켜지고, 누르면 선택한 블록을 한 번에 분해해 큐브를 지급한다.
// - 선택에 액티브 블록이 있으면 확인 팝업(SYSTEM_ACTIVE_SKILL_CONSUME)에서 예를 골라야 분해한다. (✨ 액티브 스킬 4장)
// - 다른 화면으로 가면(화면이 꺼지면) 선택을 초기화한다.
// - 즐겨찾기 블록은 클릭이나 모두 선택으로 고를 수 없고, 선택한 블록을 즐겨찾기하면 선택에서 빠진다.
// - 창고 필터로 숨긴 블록도 이미 골랐다면 선택을 유지한다. 모두 선택은 보이는 블록만 고른다.
// 드래그 선택은 이후 작업에서 추가한다.
public class BlockDisassemblePanel : MonoBehaviour
{
    // LocaleTable 서식. {0} 선택한 블록 수 / {0} 최소, {1} 최대 큐브
    private const string SelectionFormatKey = "UI_DISASSEMBLE_SELECTED";
    private const string CubeRangeFormatKey = "UI_DISASSEMBLE_CUBE_RANGE";

    [Tooltip("비워 두면 Storage.Instance를 씁니다.")]
    [SerializeField] private Storage storage;
    [Tooltip("분해 실행 버튼. 1개 이상 선택했을 때만 누를 수 있습니다.")]
    [SerializeField] private Button disassembleButton;
    [Tooltip("선택한 블록 수(선택)")]
    [SerializeField] private TMP_Text selectionText;
    [Tooltip("얻을 수 있는 큐브 범위(선택)")]
    [SerializeField] private TMP_Text cubeRangeText;
    [Tooltip("액티브 블록 분해 확인 팝업")]
    [SerializeField] private ConfirmPopup confirmPopup;

    // 선택 순서는 의미가 없지만, 같은 블록이 두 번 들어가지 않도록 집합으로 둔다.
    private readonly HashSet<Block> selection = new HashSet<Block>();
    private Storage boundStorage;

    // 미사용: 지금은 쓰는 곳이 없어 주석 처리함.
    // public int SelectedCount => selection.Count;

    private void OnEnable()
    {
        boundStorage = storage != null ? storage : Storage.Instance;
        if (boundStorage == null)
        {
            Debug.LogError($"{name}: 창고(Storage)를 찾지 못했습니다.", this);
            Refresh();
            return;
        }

        boundStorage.SetSelecting(true);
        boundStorage.BlockClicked += Toggle;
        boundStorage.BlockRemoved += OnBlockRemoved;
        Block.FavoriteChanged += OnBlockFavoriteChanged;
        Refresh();
    }

    private void OnDisable()
    {
        if (confirmPopup != null && confirmPopup.IsOpen)
        {
            confirmPopup.Close();
        }

        Block.FavoriteChanged -= OnBlockFavoriteChanged;

        if (boundStorage != null)
        {
            boundStorage.BlockClicked -= Toggle;
            boundStorage.BlockRemoved -= OnBlockRemoved;
            // 선택 모드를 끄면 창고가 선택 표시를 모두 지운다.
            boundStorage.SetSelecting(false);
        }

        selection.Clear();
        boundStorage = null;
    }

    // [모두 선택] 버튼: 창고에 보이는 블록(필터 결과) 중 즐겨찾기 블록을 뺀 모든 블록을 더 선택한다.
    public void OnClickSelectAll()
    {
        if (boundStorage == null)
        {
            return;
        }

        foreach (var block in boundStorage.GetShownBlocks())
        {
            Select(block, true);
        }

        Refresh();
    }

    // [선택 해제] 버튼
    public void OnClickClearSelection()
    {
        ClearSelection();
        Refresh();
    }

    // [분해] 버튼
    public void OnClickDisassemble()
    {
        if (selection.Count == 0)
        {
            return;
        }

        if (!ContainsActiveSkillBlock())
        {
            DisassembleSelection();
            return;
        }

        if (confirmPopup == null)
        {
            Debug.LogError($"{name}: 액티브 블록 확인 팝업이 연결되지 않아 분해하지 않았습니다.", this);
            return;
        }

        confirmPopup.Show(LocaleTable.Get("SYSTEM_ACTIVE_SKILL_CONSUME"), DisassembleSelection);
    }

    private void Toggle(Block block)
    {
        Select(block, !selection.Contains(block));
        Refresh();
    }

    private void Select(Block block, bool selected)
    {
        // 즐겨찾기 블록은 분해할 수 없으므로 고를 수 없다. 선택 해제는 막지 않는다.
        if (block == null || (selected && block.IsFavorite))
        {
            return;
        }

        bool changed = selected ? selection.Add(block) : selection.Remove(block);
        if (changed && boundStorage != null)
        {
            boundStorage.SetSelected(block, selected);
        }
    }

    private void ClearSelection()
    {
        foreach (var block in selection)
        {
            if (boundStorage != null)
            {
                boundStorage.SetSelected(block, false);
            }
        }

        selection.Clear();
    }

    private void DisassembleSelection()
    {
        // 분해 중 창고에서 빠질 때 BlockRemoved로 selection이 바뀌므로 복사본을 넘긴다.
        var blocks = new List<Block>(selection);
        selection.Clear();
        BlockDisassembler.Disassemble(blocks);
        Refresh();
    }

    private void OnBlockRemoved(Block block)
    {
        if (selection.Remove(block))
        {
            Refresh();
        }
    }

    // 분해 화면에서 선택해 둔 블록을 즐겨찾기하면 선택에서 뺀다.
    private void OnBlockFavoriteChanged(Block block)
    {
        if (block.IsFavorite && selection.Contains(block))
        {
            Select(block, false);
            Refresh();
        }
    }

    private bool ContainsActiveSkillBlock()
    {
        foreach (var block in selection)
        {
            if (block is ActiveSkillBlock)
            {
                return true;
            }
        }

        return false;
    }

    private void Refresh()
    {
        if (disassembleButton != null)
        {
            disassembleButton.interactable = selection.Count > 0;
        }

        if (selectionText != null)
        {
            selectionText.text = LocaleTable.Format(SelectionFormatKey, selection.Count);
        }

        if (cubeRangeText != null)
        {
            cubeRangeText.text = LocaleTable.Format(CubeRangeFormatKey,
                BlockDisassembler.GetMinCubes(selection), BlockDisassembler.GetMaxCubes(selection));
        }
    }
}
