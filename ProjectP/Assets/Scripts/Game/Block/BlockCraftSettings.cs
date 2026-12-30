using System;
using System.Collections.Generic;
using UnityEngine;

// 블록 제작의 비용, 배율, 확률 설정. 🧱 블록 제작 문서 3장을 따른다. 기획자가 이 에셋만 수정해 조절한다.
// - 비용 = 기본 비용 × 고른 옵션의 배율을 모두 곱한 값. 마지막에 한 번만 반올림한다.
// - 가중치는 플레이어가 고르지 않은 옵션을 무작위로 정할 때 쓴다. 확률 = 가중치 ÷ 고를 수 있는 항목의 가중치 합.
//   0이면 무작위로는 나오지 않지만 플레이어가 직접 고를 수는 있다. 몬스터 드롭 확률에는 영향을 주지 않는다.
// 인스펙터에서는 BlockCraftSettingsEditor가 한글 이름과 확률, 비용 미리보기를 함께 보여준다.
[CreateAssetMenu(fileName = "BlockCraftSettings", menuName = "ProjectP/Block/Block Craft Settings")]
public class BlockCraftSettings : ScriptableObject
{
    [Serializable]
    public class CellRow
    {
        [Min(1)] public int cells = 1;
        [Min(0f)] public float costMultiplier = 1f;
        [Min(0f)] public float weight = 1f;
    }

    // value는 묶음에 맞는 enum 번호이다.
    [Serializable]
    public class WeightRow
    {
        public int value;
        [Min(0f)] public float weight = 1f;
    }

    // BlockCraftSettingsEditor가 SerializedProperty로 찾을 필드 이름.
    public const string BaseCostField = nameof(baseCost);
    public const string StatMultiplierField = nameof(statMultiplier);
    public const string SkillMultiplierField = nameof(skillMultiplier);
    public const string ElementMultiplierField = nameof(elementMultiplier);
    public const string PriorityMultiplierField = nameof(priorityMultiplier);
    public const string CellRowsField = nameof(cellRows);
    public const string StatWeightsField = nameof(statWeights);
    public const string SkillWeightsField = nameof(skillWeights);
    public const string ElementWeightsField = nameof(elementWeights);
    public const string PriorityWeightsField = nameof(priorityWeights);

    [SerializeField, Min(0)] private int baseCost = 500;
    [SerializeField, Min(0f)] private float statMultiplier = 1.5f;
    [SerializeField, Min(0f)] private float skillMultiplier = 2f;
    [SerializeField, Min(0f)] private float elementMultiplier = 2f;
    [SerializeField, Min(0f)] private float priorityMultiplier = 1.1f;

    // 기본 가중치 1 : 2 : 6은 칸 수별 모양 개수이다. 그래서 드롭처럼 모양 9종이 같은 확률로 나온다.
    [SerializeField] private List<CellRow> cellRows = new List<CellRow>
    {
        new CellRow { cells = 1, costMultiplier = 1f, weight = 1f },
        new CellRow { cells = 2, costMultiplier = 1.2f, weight = 2f },
        new CellRow { cells = 3, costMultiplier = 1.5f, weight = 6f },
    };

    [SerializeField] private List<WeightRow> statWeights = new List<WeightRow>();
    [SerializeField] private List<WeightRow> skillWeights = new List<WeightRow>();
    [SerializeField] private List<WeightRow> elementWeights = new List<WeightRow>();
    [SerializeField] private List<WeightRow> priorityWeights = new List<WeightRow>();

    public int GetCost(BlockCraftRequest request)
    {
        double cost = baseCost;
        if (request.Kind == BlockKind.Stat)
        {
            cost *= request.Stat != StatType.None ? statMultiplier : 1f;
        }
        else if (request.Kind == BlockKind.Skill)
        {
            cost *= request.Skill != SkillType.None ? skillMultiplier : 1f;
            cost *= request.Element != Element.None ? elementMultiplier : 1f;
            cost *= request.Priority.HasValue ? priorityMultiplier : 1f;
        }

        CellRow row = request.Cells > 0 ? FindCells(request.Cells) : null;
        cost *= row != null ? row.costMultiplier : 1f;

        // float 배율의 오차(1.1f = 1.10000002...)를 없앤 뒤 반올림한다.
        cost = Math.Round(Math.Round(cost, 3), MidpointRounding.AwayFromZero);
        return cost >= int.MaxValue ? int.MaxValue : (int)Math.Max(0d, cost);
    }

    public int PickCells(IReadOnlyList<int> candidates)
    {
        return Pick(candidates, cells => FindCells(cells)?.weight ?? 1f);
    }

    public StatType PickStat(IReadOnlyList<StatType> candidates)
    {
        return Pick(candidates, stat => GetWeight(statWeights, (int)stat));
    }

    public SkillType PickSkill(IReadOnlyList<SkillType> candidates)
    {
        return Pick(candidates, skill => GetWeight(skillWeights, (int)skill));
    }

    public Element PickElement(IReadOnlyList<Element> candidates)
    {
        return Pick(candidates, element => GetWeight(elementWeights, (int)element));
    }

    public TargetPriority PickPriority(IReadOnlyList<TargetPriority> candidates)
    {
        return Pick(candidates, priority => GetWeight(priorityWeights, (int)priority));
    }

    private CellRow FindCells(int cells)
    {
        return cellRows.Find(row => row != null && row.cells == cells);
    }

    // 표에 없는 항목(새로 추가한 스탯 등)은 가중치 1로 본다.
    private static float GetWeight(List<WeightRow> rows, int value)
    {
        WeightRow row = rows.Find(r => r != null && r.value == value);
        return row != null ? row.weight : 1f;
    }

    // 가중치에 따라 하나를 고른다. 고를 수 있는 항목의 가중치가 모두 0이면 같은 확률로 고른다. candidates는 비어 있지 않아야 한다.
    private static T Pick<T>(IReadOnlyList<T> candidates, Func<T, float> getWeight)
    {
        float total = 0f;
        foreach (T candidate in candidates)
        {
            total += Mathf.Max(0f, getWeight(candidate));
        }

        if (total <= 0f)
        {
            return candidates[UnityEngine.Random.Range(0, candidates.Count)];
        }

        float roll = UnityEngine.Random.value * total;
        int last = 0;
        for (int i = 0; i < candidates.Count; i++)
        {
            float weight = Mathf.Max(0f, getWeight(candidates[i]));
            if (weight <= 0f)
            {
                continue;
            }

            last = i;
            if (roll < weight)
            {
                break;
            }

            roll -= weight;
        }

        return candidates[last];
    }

    // 가중치 표의 행을 실제 종류에 맞춘다. 새로 생긴 행은 가중치 1이다.
    private void OnValidate()
    {
        statWeights = Sync(statWeights, BlockStatData.DropStats, stat => (int)stat);
        skillWeights = Sync(skillWeights, (SkillType[])Enum.GetValues(typeof(SkillType)), skill => (int)skill, (int)SkillType.None);
        elementWeights = Sync(elementWeights, (Element[])Enum.GetValues(typeof(Element)), element => (int)element, (int)Element.None);
        priorityWeights = Sync(priorityWeights, SkillBlock.DropTargetPriorities, priority => (int)priority);
    }

    private static List<WeightRow> Sync<T>(List<WeightRow> rows, IReadOnlyList<T> values, Func<T, int> toInt, int excluded = -1)
    {
        var synced = new List<WeightRow>(values.Count);
        foreach (T item in values)
        {
            int value = toInt(item);
            if (value != excluded)
            {
                synced.Add(rows.Find(row => row != null && row.value == value) ?? new WeightRow { value = value });
            }
        }

        return synced;
    }
}
