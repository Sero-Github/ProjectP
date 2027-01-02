// 몬스터가 받은 대미지의 출처. Enemy.DamageTaken으로 알리며, 밸런스 테스트 씬이 출처별 대미지를 모을 때 쓴다.
public enum DamageKind
{
    Skill,      // 공격 스킬의 직접 타격 (탄환, 파동, 지원)
    Explosion,  // 빨강 폭발
    Shock,      // 노랑 감전 공격
    Poison,     // 보라 독 지속 대미지
    ActiveBomb, // 액티브 스킬 폭탄
    MaxHpRatio, // 파랑 체력 비례 대미지
}

public readonly struct DamageSource
{
    public DamageSource(DamageKind kind, SkillType skill, Element element)
    {
        Kind = kind;
        Skill = skill;
        Element = element;
    }

    public DamageKind Kind { get; }
    // 직접 타격일 때의 공격 스킬. 속성 효과 대미지는 None이다.
    public SkillType Skill { get; }
    // 직접 타격은 타격 속성, 속성 효과는 그 효과의 속성이다.
    public Element Element { get; }

    public static DamageSource FromHit(ElementHit hit)
    {
        return new DamageSource(hit.Kind, hit.Skill, hit.Element);
    }
}
