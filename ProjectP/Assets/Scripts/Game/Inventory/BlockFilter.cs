using System;

// 창고 필터의 조건 묶음. 한 묶음 안에서는 하나만 맞아도 되고, 묶음끼리는 모두 맞아야 한다.
public enum BlockFilterGroup
{
    Element,         // 속성. 값은 Element 번호이다.
    Skill,           // 스킬. 값은 SkillType 번호이다.
    TargetPriority,  // 타격 우선순위. 값은 TargetPriority 번호이다.
}

// 플레이어가 고른 창고 필터. 창고(Storage)가 하나 가지며, 필터 창의 버튼이 조건을 켜고 끈다.
// - 아무 조건도 고르지 않은 묶음은 따지지 않는다. 예: 빨강·파랑 + 탄환 → 빨강 탄환과 파랑 탄환
// - 조건이 하나라도 있으면 스킬 블록만 남는다. 스탯 블록(속성 공격력 포함)과 액티브 블록은 속성·스킬·우선순위가 없어 숨긴다.
// - 가방·병합·분해 화면을 오가도 유지하며, 저장하지 않는다.
public class BlockFilter
{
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

    public bool IsOn(BlockFilterGroup group, int value)
    {
        return (masks[(int)group] & (1 << value)) != 0;
    }

    public void Toggle(BlockFilterGroup group, int value)
    {
        masks[(int)group] ^= 1 << value;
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

        return block is SkillBlock skillBlock
            && MatchesGroup(BlockFilterGroup.Element, (int)skillBlock.Element)
            && MatchesGroup(BlockFilterGroup.Skill, (int)skillBlock.Skill)
            && MatchesGroup(BlockFilterGroup.TargetPriority, (int)skillBlock.TargetPriority);
    }

    private bool MatchesGroup(BlockFilterGroup group, int value)
    {
        return masks[(int)group] == 0 || IsOn(group, value);
    }
}
