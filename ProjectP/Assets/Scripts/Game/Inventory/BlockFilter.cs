using System;

// 창고 필터의 조건 묶음. 한 묶음 안에서는 하나만 맞아도 되고, 묶음끼리는 모두 맞아야 한다.
public enum BlockFilterGroup
{
    Element,         // 속성. 값은 Element 번호이다. BlockFilter.StatBlockValue(0)는 스탯 블록이다.
    Skill,           // 스킬. 값은 SkillType 번호이다.
    TargetPriority,  // 타격 우선순위. 값은 TargetPriority 번호이다.
    Stat,            // 스탯 블록의 스탯. 값은 StatType 번호이다. 속성 공격력 7종은 BlockFilter.ElementAttackValue 하나로 묶는다.
}

// 플레이어가 고른 창고 필터. 창고(Storage)가 하나 가지며, 필터 창의 버튼이 조건을 켜고 끈다.
// - 아무 조건도 고르지 않은 묶음은 따지지 않는다. 예: 빨강·파랑 + 탄환 → 빨강 탄환과 파랑 탄환
// - 스탯 블록(속성 공격력 포함)은 속성 묶음의 흰색 버튼(StatBlockValue)을 켰을 때만 남는다.
//   스킬과 우선순위가 없으므로 그 묶음에 고른 조건이 있으면 숨긴다. 액티브 블록은 조건이 하나라도 있으면 숨긴다.
// - 스탯 묶음은 흰색 버튼을 켰을 때만 고를 수 있고, 흰색 버튼을 끄면 함께 풀린다. 스탯을 고르면 스킬 블록은 숨긴다.
//   속성 공격력은 속성 묶음에 고른 색이 있으면 그 속성만 남긴다. 다른 스탯은 색을 따지지 않는다.
// - 가방·병합·분해 화면을 오가도 유지하며, 저장하지 않는다.
public class BlockFilter
{
    // 속성 묶음에서 스탯 블록을 뜻하는 값. Element.None과 같아 색상 목록에서도 스탯 블록 색(0번)이 된다.
    public const int StatBlockValue = (int)Element.None;
    // 스탯 묶음에서 속성 공격력 7종을 뜻하는 값.
    public const int ElementAttackValue = (int)StatType.ElementAttack_1;

    // 묶음마다 고른 값을 비트로 담는다. 0이면 고른 조건이 없다.
    private readonly int[] masks = new int[Enum.GetValues(typeof(BlockFilterGroup)).Length];

    // 조건이 바뀌었을 때 호출된다.
    public event Action Changed;

    public bool IsActive
    {
        get
        {
            foreach (int mask in masks)
            {
                if (mask != 0)
                {
                    return true;
                }
            }

            return false;
        }
    }

    // 스탯 블록 버튼이 켜져 있는지. 켜져 있을 때만 필터 창에 스탯 줄이 보인다.
    public bool IsStatBlockOn => IsOn(BlockFilterGroup.Element, StatBlockValue);

    public bool IsOn(BlockFilterGroup group, int value)
    {
        return (masks[(int)group] & (1 << value)) != 0;
    }

    public void Toggle(BlockFilterGroup group, int value)
    {
        masks[(int)group] ^= 1 << value;

        // 스탯 줄이 접히면 고른 스탯이 보이지 않으므로 함께 푼다.
        if (!IsStatBlockOn)
        {
            masks[(int)BlockFilterGroup.Stat] = 0;
        }

        Changed?.Invoke();
    }

    public void Clear()
    {
        if (!IsActive)
        {
            return;
        }

        Array.Clear(masks, 0, masks.Length);
        Changed?.Invoke();
    }

    public bool Matches(Block block)
    {
        if (!IsActive)
        {
            return true;
        }

        if (block is StatBlock statBlock)
        {
            return IsStatBlockOn
                && masks[(int)BlockFilterGroup.Skill] == 0
                && masks[(int)BlockFilterGroup.TargetPriority] == 0
                && MatchesStat(statBlock);
        }

        return block is SkillBlock skillBlock
            && masks[(int)BlockFilterGroup.Stat] == 0
            && MatchesGroup(BlockFilterGroup.Element, (int)skillBlock.Element)
            && MatchesGroup(BlockFilterGroup.Skill, (int)skillBlock.Skill)
            && MatchesGroup(BlockFilterGroup.TargetPriority, (int)skillBlock.TargetPriority);
    }

    private bool MatchesStat(StatBlock block)
    {
        if (masks[(int)BlockFilterGroup.Stat] == 0)
        {
            return true;
        }

        if (block.StatElement == Element.None)
        {
            return IsOn(BlockFilterGroup.Stat, (int)block.Stat);
        }

        int colors = masks[(int)BlockFilterGroup.Element] & ~(1 << StatBlockValue);
        return IsOn(BlockFilterGroup.Stat, ElementAttackValue)
            && (colors == 0 || IsOn(BlockFilterGroup.Element, (int)block.StatElement));
    }

    private bool MatchesGroup(BlockFilterGroup group, int value)
    {
        return masks[(int)group] == 0 || IsOn(group, value);
    }
}
