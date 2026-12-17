using UnityEngine;

// 액티브 블록. 스탯, 공격 스킬, 속성을 가지지 않고 액티브 스킬 하나만 가진다. ✨ 액티브 스킬 문서 2장을 따른다.
// - 모양은 4·5칸(ActiveBlockShapes)이며, 스테이지 보스 최초 처치 보상(확정)과 그 뒤 보스 라운드 오각형(1%)으로 얻는다(BlockDropper).
// - 레벨은 블록 점수 / 5(최대 10)이다(BlockInfoText.GetActiveLevel). 발동은 ActiveSkillManager가 맡는다.
// - 같은 액티브 스킬끼리 병합할 수 있다. 가방에는 액티브 스킬 종류마다 하나만 넣을 수 있다(Backpack).
public class ActiveSkillBlock : Block
{
    [SerializeField] private ActiveSkillType activeSkill;

    public ActiveSkillType ActiveSkill => activeSkill;

    public override BlockKind Kind => BlockKind.ActiveSkill;
    // 액티브 블록 색은 기획에서 정해지지 않아 스탯 블록과 같은 0번 색을 쓴다.
    public override int ColorIndex => 0;

    public void SetActiveSkill(ActiveSkillType activeSkillType)
    {
        activeSkill = activeSkillType;
    }

    // 같은 액티브 스킬(회복끼리, 폭탄끼리)만 병합한다.
    public override MergeMismatch GetMergeMismatch(Block material)
    {
        if (material is not ActiveSkillBlock other)
        {
            return MergeMismatch.DifferentKind;
        }

        return other.activeSkill == activeSkill ? MergeMismatch.None : MergeMismatch.DifferentSkill;
    }

    public override void CopyKindDataFrom(Block source)
    {
        if (source is ActiveSkillBlock other)
        {
            activeSkill = other.activeSkill;
        }
    }

    public override void WriteKindData(BlockSaveData data)
    {
        data.activeSkill = activeSkill.ToString();
    }

    public override void ReadKindData(BlockSaveData data)
    {
        activeSkill = data.ActiveSkillType;
    }
}
