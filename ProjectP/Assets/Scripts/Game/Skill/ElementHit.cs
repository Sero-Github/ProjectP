// 공격 스킬이 적에게 주는 한 번의 타격.
// 타격 대미지는 (공격력 + 속성 공격력) * 스킬 대미지 계수 * (1 + 대미지 증가%)이며, 속성 효과(폭발, 감전, 둔화, 방어력 감소, 독)는
// 스킬 대미지 계수와 대미지 증가가 적용되지 않은 속성 공격력만으로 계산한다. 무속성 타격은 Element.None, 속성 공격력 0이다.
public readonly struct ElementHit
{
    public ElementHit(int damage, Element element, int elementAttack, int blockScore, SkillType skill)
        : this(damage, element, elementAttack, blockScore, skill, DamageKind.Skill)
    {
    }

    public ElementHit(int damage, Element element, int elementAttack, int blockScore, SkillType skill, DamageKind kind)
    {
        Damage = damage;
        Element = element;
        ElementAttack = elementAttack;
        BlockScore = blockScore;
        Skill = skill;
        Kind = kind;
    }

    public int Damage { get; }
    public Element Element { get; }
    // 속성 공격력 스탯과 스킬 점수로 얻은 속성 공격력의 합.
    public int ElementAttack { get; }
    // 이 타격을 만든 블록들의 블록 점수 합(강화 반영). 블록 점수에 따라 세지는 속성 효과(노랑 감전 공격 대상 수)에 쓴다.
    // 공격 스킬은 그 스킬·속성 조합의 스킬 점수이고, 액티브 스킬 폭탄은 주 속성 스킬 블록 점수의 합이다. 스탯 블록 점수는 넣지 않는다.
    public int BlockScore { get; }
    // 이 타격을 만든 공격 스킬. 대미지 집계(Enemy.DamageTaken)에서 출처를 나눌 때 쓴다. 액티브 스킬(폭탄)은 None이다.
    public SkillType Skill { get; }
    // 대미지 집계용 출처 종류. 공격 스킬은 Skill, 액티브 스킬 폭탄은 ActiveBomb이다.
    public DamageKind Kind { get; }
}
