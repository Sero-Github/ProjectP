// 블록 제작 화면에서 고른 옵션. 고르지 않은 옵션(None, null, 0)은 제작할 때 무작위로 정한다. 🧱 블록 제작 문서 2장을 따른다.
public class BlockCraftRequest
{
    // 스탯 블록 또는 스킬 블록. 반드시 골라야 하며, 고르기 전에는 null이다.
    public BlockKind? Kind;
    public StatType Stat;
    public SkillType Skill;
    public Element Element;
    // 우선순위는 0번도 실제 값(가까운 적)이라 null로 "고르지 않음"을 나타낸다.
    public TargetPriority? Priority;
    // 칸 수. 고르지 않으면 0이다.
    public int Cells;

    public void Clear()
    {
        SetKind(null);
        Cells = 0;
    }

    // 종류를 바꾸면 이전 종류에서 고른 옵션은 푼다. 칸 수는 두 종류가 함께 쓰므로 남긴다.
    public void SetKind(BlockKind? kind)
    {
        Kind = kind;
        Stat = StatType.None;
        Skill = SkillType.None;
        Element = Element.None;
        Priority = null;
    }
}
