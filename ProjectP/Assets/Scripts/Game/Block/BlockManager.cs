using System;
using System.Collections.Generic;
using UnityEngine;

// 블록을 만든다. 드롭, 제작, 병합, 불러오기 모두 빈 오브젝트에 블록 종류에 맞는 클래스(StatBlock, SkillBlock, ActiveSkillBlock)를 붙이고
// 조각 프리팹으로 모양을 조립하는 같은 방식을 쓴다. 블록 모양은 BlockSettings의 BlockShape 프리팹에서 읽는다.
public class BlockManager : MonoBehaviour
{
    public static BlockManager Instance { get; private set; }

    [Tooltip("블록 모양 프리팹, 코어 색상, 스탯 계수 등 블록 생성 설정")]
    [SerializeField] private BlockSettings settings;

    // 드롭하거나 제작할 때마다 해금된 스킬과 속성을 담는 목록.
    private readonly List<SkillType> unlockedSkills = new List<SkillType>();
    private readonly List<Element> unlockedElements = new List<Element>();

    // 연결되지 않았으면 null이다.
    public BlockSettings Settings => settings;

    private void Awake()
    {
        Instance = this;

        if (settings == null)
        {
            Debug.LogError($"{name}: BlockSettings가 연결되지 않았습니다.", this);
        }
        else if (settings.UnlockSettings == null)
        {
            Debug.LogError($"{settings.name}: BlockUnlockSettings가 연결되지 않아 스탯 블록만 드롭됩니다.", settings);
        }
    }

    // 액티브 블록을 만든다. 모양은 4·5칸 50종(ActiveBlockShapes) 중 하나를 같은 확률로 고른다.
    // skill이 None이면 회복·폭탄 중 하나를 같은 확률로 고른다. 점수는 칸 수 × 칸당 점수(4칸 20, 5칸 25)이다.
    public ActiveSkillBlock CreateActiveBlock(ActiveSkillType skill = ActiveSkillType.None)
    {
        int shapeIndex = UnityEngine.Random.Range(0, ActiveBlockShapes.Count);
        List<Vector2Int> cells = ActiveBlockShapes.GetCells(shapeIndex, out Vector2Int coreCell);
        var block = CreateBlockObject<ActiveSkillBlock>($"Block_Active_{shapeIndex + 1}", cells, coreCell);
        if (block == null)
        {
            return null;
        }

        if (skill == ActiveSkillType.None)
        {
            skill = UnityEngine.Random.value < 0.5f ? ActiveSkillType.Heal : ActiveSkillType.Bomb;
        }

        block.SetActiveSkill(skill);
        block.SetBlockId(ActiveBlockShapes.FirstBlockId + shapeIndex);
        SetScore(block, BlockScore.FromCells(block.PieceCount, settings.ScorePerCell), 0);
        ApplyColor(block);
        return block;
    }

    // 드롭 블록을 만든다. 모양은 블록 종류 9개 중 하나를 같은 확률로 고른다.
    // 종류는 스탯과 해금된 스킬 중 하나를 같은 확률로 고르고, 스킬이면 해금된 속성 중 하나를 같은 확률로 고른다. (🧱 블록 4-2)
    // 액티브 블록은 보스 처치 보상이라 여기서 만들지 않는다(CreateActiveBlock).
    public Block CreateBlock()
    {
        if (settings == null || settings.BlockShapes.Count == 0)
        {
            return null;
        }

        int shapeIndex = UnityEngine.Random.Range(0, settings.BlockShapes.Count);
        SkillType skill = PickDropSkill();
        return skill == SkillType.None
            ? CreateStatBlock(shapeIndex, BlockStatData.GetRandomStatType())
            : CreateSkillBlock(shapeIndex, skill, unlockedElements[UnityEngine.Random.Range(0, unlockedElements.Count)], SkillBlock.GetRandomTargetPriority());
    }

    // 블록 제작 화면에서 고른 옵션으로 블록을 만든다. (🧱 블록 제작)
    // 고르지 않은 옵션은 드롭될 수 있는 것 중에서 BlockCraftSettings의 가중치로 고른다. 모양은 칸 수가 같은 모양 중 같은 확률로 고른다.
    // 해금되지 않은 옵션이 들어오면 만들지 않고 null을 돌려준다.
    public Block CreateCraftedBlock(BlockCraftRequest request)
    {
        BlockCraftSettings craft = settings != null ? settings.CraftSettings : null;
        List<int> cellCounts = GetDropCellCounts();
        if (craft == null || request == null || cellCounts.Count == 0)
        {
            return null;
        }

        int cellCount = request.Cells > 0 ? request.Cells : craft.PickCells(cellCounts);
        int shapeIndex = PickShape(cellCount);
        if (shapeIndex < 0)
        {
            return null;
        }

        if (request.Kind == BlockKind.Stat)
        {
            return CreateStatBlock(shapeIndex, request.Stat != StatType.None ? request.Stat : craft.PickStat(BlockStatData.DropStats));
        }

        GetUnlocked(unlockedSkills, unlockedElements);
        if (request.Kind != BlockKind.Skill || unlockedSkills.Count == 0 || unlockedElements.Count == 0
            || (request.Skill != SkillType.None && !unlockedSkills.Contains(request.Skill))
            || (request.Element != Element.None && !unlockedElements.Contains(request.Element)))
        {
            return null;
        }

        return CreateSkillBlock(shapeIndex,
            request.Skill != SkillType.None ? request.Skill : craft.PickSkill(unlockedSkills),
            request.Element != Element.None ? request.Element : craft.PickElement(unlockedElements),
            request.Priority ?? craft.PickPriority(SkillBlock.DropTargetPriorities));
    }

    // 드롭되는 모양의 칸 수 목록(작은 순). 지금은 1, 2, 3칸이다.
    public List<int> GetDropCellCounts()
    {
        var counts = new List<int>();
        if (settings != null)
        {
            foreach (BlockShape shape in settings.BlockShapes)
            {
                if (shape != null && shape.PieceCount > 0 && !counts.Contains(shape.PieceCount))
                {
                    counts.Add(shape.PieceCount);
                }
            }
        }

        counts.Sort();
        return counts;
    }

    // 칸 수가 같은 모양 중 하나의 번호. 없으면 -1이다.
    private int PickShape(int cellCount)
    {
        var indices = new List<int>();
        for (int i = 0; i < settings.BlockShapes.Count; i++)
        {
            if (settings.BlockShapes[i] != null && settings.BlockShapes[i].PieceCount == cellCount)
            {
                indices.Add(i);
            }
        }

        return indices.Count > 0 ? indices[UnityEngine.Random.Range(0, indices.Count)] : -1;
    }

    // 스탯 수치는 블록 점수 × BlockStatData 계수로 계산하므로 종류만 정한다.
    private Block CreateStatBlock(int shapeIndex, StatType stat)
    {
        var block = CreateShapeObject<StatBlock>(shapeIndex);
        if (block == null)
        {
            return null;
        }

        block.SetStat(stat);
        return FinishOriginalBlock(block, shapeIndex);
    }

    // 스킬 점수는 블록 점수를 쓰므로 스킬 종류, 속성, 타격 우선순위만 정한다.
    private Block CreateSkillBlock(int shapeIndex, SkillType skill, Element element, TargetPriority priority)
    {
        var block = CreateShapeObject<SkillBlock>(shapeIndex);
        if (block == null)
        {
            return null;
        }

        block.SetSkill(element, skill, priority);
        return FinishOriginalBlock(block, shapeIndex);
    }

    private T CreateShapeObject<T>(int shapeIndex) where T : Block
    {
        BlockShape shape = settings.BlockShapes[shapeIndex];
        if (shape == null)
        {
            return null;
        }

        List<Vector2Int> cells = shape.GetCells(out Vector2Int coreCell);
        return CreateBlockObject<T>(shape.name, cells, coreCell);
    }

    // 병합·강화하지 않은 원본 블록의 번호, 점수, 색을 정한다.
    private Block FinishOriginalBlock(Block block, int shapeIndex)
    {
        block.SetBlockId(shapeIndex + 1);
        SetScore(block, BlockScore.FromCells(block.PieceCount, settings.ScorePerCell), 0);
        ApplyColor(block);
        return block;
    }

    // 스탯(None)과 해금된 스킬 중 하나를 고른다. 해금 기준은 최고 도달 라운드이다.
    // 스킬과 속성 중 하나라도 해금된 것이 없으면 스킬 블록을 만들 수 없으므로 스탯이다.
    private SkillType PickDropSkill()
    {
        GetUnlocked(unlockedSkills, unlockedElements);
        if (unlockedSkills.Count == 0 || unlockedElements.Count == 0)
        {
            return SkillType.None;
        }

        int pick = UnityEngine.Random.Range(0, unlockedSkills.Count + 1);
        return pick == 0 ? SkillType.None : unlockedSkills[pick - 1];
    }

    // 지금 드롭될 수 있는(해금된) 스킬과 속성을 목록에 채운다. 설정이나 RoundManager가 없으면 비운다.
    public void GetUnlocked(List<SkillType> skills, List<Element> elements)
    {
        skills.Clear();
        elements.Clear();

        RoundManager round = RoundManager.Instance;
        if (settings != null && settings.UnlockSettings != null && round != null)
        {
            settings.UnlockSettings.GetUnlocked(round.BestStage, round.BestRound, skills, elements);
        }
    }

    // 밸런스 테스트 씬용 블록을 만든다. 가방에 넣지 않고 SkillManager.SetBlockOverride로 넘기며, 모양은 1칸이다.
    // 종류별 정보와 점수는 만든 뒤 SetStat·SetSkill, SetTestScore로 바꾼다.
    public T CreateTestBlock<T>() where T : Block
    {
        var block = CreateBlockObject<T>("Block_Test", new[] { Vector2Int.zero }, Vector2Int.zero);
        if (block != null)
        {
            SetScore(block, 0, 0);
        }

        return block;
    }

    // 강화하지 않은(0강) 블록의 점수를 바꾼다. 밸런스 테스트 씬에서 쓴다.
    public void SetTestScore(Block block, int baseScore)
    {
        if (block != null)
        {
            SetScore(block, baseScore, 0);
        }
    }

    // 병합 결과 블록을 만든다. 병합할 블록(target)과 같은 클래스이며 종류별 정보도 target을 따른다.
    // cells는 어떤 좌표계여도 되며 좌상단 기준으로 정렬된다. baseScore는 강화하지 않은 원본 점수이며, 만들어진 블록은 0강이다.
    public Block CreateMergedBlock(Block target, int mergeCount, int baseScore, IReadOnlyList<Vector2Int> cells, Vector2Int coreCell)
    {
        if (target == null)
        {
            return null;
        }

        Block block = CreateBlockObject(target.GetType(), "Block_Merged", cells, coreCell);
        if (block == null)
        {
            return null;
        }

        block.CopyKindDataFrom(target);
        block.SetMergeCount(mergeCount);
        SetScore(block, baseScore, 0);
        ApplyColor(block);
        return block;
    }

    // 저장된 블록을 다시 만든다. 블록 번호에 맞는 모양 프리팹이 있으면 그 모양으로, 없으면(병합 블록) 저장된 조각 오프셋으로 조립한다.
    public Block CreateBlock(BlockSaveData data)
    {
        if (data == null)
        {
            return null;
        }

        BlockShape shape = settings != null ? settings.GetBlockShape(data.blockId) : null;
        List<Vector2Int> cells;
        Vector2Int coreCell;
        if (shape != null)
        {
            cells = shape.GetCells(out coreCell);
        }
        else if (ActiveBlockShapes.IsActiveBlockId(data.blockId))
        {
            cells = ActiveBlockShapes.GetCells(data.blockId - ActiveBlockShapes.FirstBlockId, out coreCell);
        }
        else if (data.pieces != null && data.pieces.Count > 0)
        {
            // 저장된 조각 오프셋은 코어 칸이 (0,0)이다.
            cells = data.pieces;
            coreCell = Vector2Int.zero;
        }
        else
        {
            Debug.LogWarning($"저장된 블록(번호 {data.blockId})의 모양 정보가 없어 불러오지 못했습니다.");
            return null;
        }

        string objectName = shape != null ? shape.name
            : ActiveBlockShapes.IsActiveBlockId(data.blockId) ? $"Block_Active_{data.blockId - ActiveBlockShapes.FirstBlockId + 1}" : "Block_Merged";
        Block block = CreateBlockObject(GetBlockType(data.Kind), objectName, cells, coreCell);
        if (block == null)
        {
            return null;
        }

        block.SetBlockId(data.blockId);
        block.SetMergeCount(data.mergeCount);
        block.LoadFavorite(data.favorite);
        block.ReadKindData(data);
        SetScore(block, GetSavedBaseScore(data), data.enhanceLevel);
        ApplyColor(block);
        return block;
    }

    private static Type GetBlockType(BlockKind kind)
    {
        switch (kind)
        {
            case BlockKind.Skill:
                return typeof(SkillBlock);
            case BlockKind.ActiveSkill:
                return typeof(ActiveSkillBlock);
            default:
                return typeof(StatBlock);
        }
    }

    private T CreateBlockObject<T>(string objectName, IReadOnlyList<Vector2Int> cells, Vector2Int coreCell) where T : Block
    {
        return (T)CreateBlockObject(typeof(T), objectName, cells, coreCell);
    }

    // 빈 UI 오브젝트에 blockType 클래스를 붙이고 조각을 조립한다. cells는 좌상단 기준으로 정렬한다.
    private Block CreateBlockObject(Type blockType, string objectName, IReadOnlyList<Vector2Int> cells, Vector2Int coreCell)
    {
        GameObject blockPiecePrefab = settings != null ? settings.BlockPiecePrefab : null;
        if (blockPiecePrefab == null || cells == null || cells.Count == 0)
        {
            return null;
        }

        int minX = int.MaxValue, minY = int.MaxValue;
        foreach (var cell in cells)
        {
            minX = Mathf.Min(minX, cell.x);
            minY = Mathf.Min(minY, cell.y);
        }

        var min = new Vector2Int(minX, minY);
        var normalizedCells = new List<Vector2Int>(cells.Count);
        foreach (var cell in cells)
        {
            normalizedCells.Add(cell - min);
        }

        var go = new GameObject(objectName, typeof(RectTransform));
        go.layer = blockPiecePrefab.layer;
        var block = (Block)go.AddComponent(blockType);
        block.Build(normalizedCells, coreCell - min, blockPiecePrefab);
        return block;
    }

    // 저장된 원본 점수. 점수 필드가 없던 옛 저장 파일은 0으로 읽히므로 옛 값으로 바꿔 읽는다.
    // 스탯 블록은 옛 스탯 값이 이미 점수와 같은 단위이고, 스킬 블록의 옛 스킬 점수는 칸 수의 합이다.
    // 저장 형식 버전(M0-2)이 생기면 버전 0인 파일에만 적용하도록 옮긴다.
    private int GetSavedBaseScore(BlockSaveData data)
    {
        if (data.baseScore > 0)
        {
            return data.baseScore;
        }

        int scorePerCell = settings != null ? settings.ScorePerCell : 0;
        return data.core == 0 ? data.statValue : data.skillScore * scorePerCell;
    }

    // 최종 점수의 강화 계산은 BlockSettings의 1강당 증가율을 쓴다.
    private void SetScore(Block block, int baseScore, int enhanceLevel)
    {
        int enhanceRatePercent = settings != null ? settings.EnhanceRatePercent : 0;
        block.SetScore(baseScore, enhanceLevel, enhanceRatePercent);
    }

    private void ApplyColor(Block block)
    {
        block.ApplyColor(GetColorForCore(block.ColorIndex));
    }

    // 남은 병합 횟수 = 최대 합 − 합. 병합할 수 없는 종류(액티브 블록)는 0이다. 블록은 설정 에셋을 모르므로 최대 합은 BlockSettings에서 가져온다.
    // 블록 설정이 없으면 0이며, 이때는 병합 블록을 조립할 조각 프리팹도 없어 병합할 수 없다.
    public int GetRemainingMerges(Block block)
    {
        if (block == null || settings == null || !block.IsMergeable)
        {
            return 0;
        }

        return BlockScore.GetRemainingMerges(block.MergeCount, settings.MaxMergeCount);
    }

    public Color GetColorForCore(int coreId)
    {
        return settings != null ? settings.GetCoreColor(coreId) : Color.white;
    }

    // 미사용: 지금은 쓰는 곳이 없어 주석 처리함.
    // public IReadOnlyList<Block> GetAllBlocks()
    // {
    //     return UnityEngine.Object.FindObjectsByType<Block>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
    // }
    //
    // public IReadOnlyList<Block> GetBlocksInBag()
    // {
    //     // 꺼진 탭의 가방 블록도 포함한다.
    //     return Backpack.GetAllPlacedBlocks();
    // }
    //
    // public IReadOnlyList<Block> GetBlocksInStorage()
    // {
    //     return Storage.Instance != null ? Storage.Instance.RectTransform.GetComponentsInChildren<Block>() : Array.Empty<Block>();
    // }
}
