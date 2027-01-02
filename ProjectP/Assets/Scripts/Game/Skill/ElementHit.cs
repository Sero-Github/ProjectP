// 공격 스킬이 적에게 주는 한 번의 타격.
// 타격 대미지는 (공격력 + 속성 공격력) * 스킬 대미지 계수 * (1 + 대미지 증가%)이며, 속성 대미지(폭발, 감전, 독)는
// 속성 공격력 * 속성 대미지 계수 * (1 + 대미지 증가%)이다(📊 스탯 3-3). 파랑 체력 비례 대미지는 이 식을 쓰지 않는다. 스킬 대미지 계수는 속성 대미지에 적용하지 않는다. 무속성 타격은 Element.None, 속성 공격력 0이다.
public readonly struct ElementHit
{
    public ElementHit(int damage, Element element, int elementAttack, int damageIncrease, int blockScore, SkillType skill)
        : this(damage, element, elementAttack, damageIncrease, blockScore, skill, DamageKind.Skill)
    {
    }

    public ElementHit(int damage, Element element, int elementAttack, int damageIncrease, int blockScore, SkillType skill, DamageKind kind)
    {
        Damage = damage;
        Element = element;
        ElementAttack = elementAttack;
        DamageIncrease = damageIncrease;
        BlockScore = blockScore;
        Skill = skill;
        Kind = kind;
    }

    public int Damage { get; }
    public Element Element { get; }
    // 속성 공격력 스탯과 속성 점수(1점당 1)의 합. 스킬 점수 보너스로 얻은 공격력은 넣지 않는다.
    public int ElementAttack { get; }
    // 타격할 때의 대미지 증가 스탯(%). Damage에는 이미 적용되어 있으며, 속성 대미지(폭발, 감전, 독)를 계산할 때 쓴다.
    public int DamageIncrease { get; }
    // 이 타격과 같은 속성인 스킬 블록 점수의 합(모든 스킬, 강화 반영). 스탯 블록 점수는 넣지 않는다.
    // 블록 점수에 따라 세지는 속성 효과(노랑 감전 대상 수, 초록 둔화, 파랑 체력 비례 대미지)에 쓴다. 액티브 스킬 폭탄은 주 속성의 점수이다.
    public int BlockScore { get; }
    // 이 타격을 만든 공격 스킬. 대미지 집계(Enemy.DamageTaken)에서 출처를 나눌 때 쓴다. 액티브 스킬(폭탄)은 None이다.
    public SkillType Skill { get; }
    // 대미지 집계용 출처 종류. 공격 스킬은 Skill, 액티브 스킬 폭탄은 ActiveBomb이다.
    public DamageKind Kind { get; }
}
