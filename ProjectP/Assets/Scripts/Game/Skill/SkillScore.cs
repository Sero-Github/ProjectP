using UnityEngine;

// 공격 스킬의 스킬 점수 보너스 횟수. ⚔️ 스킬 문서 3-1, 3-2, 3-4의 "블록 점수에 따른 보너스"를 따른다.
// 스킬 점수는 속성과 관계없이 같은 스킬 블록의 블록 점수를 모두 더한 값이다(SkillManager.GetSkillScore).
// - 탄환, 지원: 10점마다 [공격력 → 쿨타임 → 공격력 → 쿨타임 → 개수]를 반복한다. 50점째에는 개수만 늘어난다.
// - 파동: 10점마다 [공격력 → 쿨타임 → 지속 시간·범위]를 반복한다.
// 여기서는 각 보너스를 몇 번 얻었는지만 계산하며, 보너스 수치는 스킬 데이터(BulletData, WaveData, SupportData)에 있다.
public readonly struct SkillScore
{
    private const int ScorePerBonus = 10;

    // 스킬 점수(음수면 0).
    public readonly int score;

    public SkillScore(SkillType skill, int skillScore)
    {
        score = Mathf.Max(0, skillScore);
        int bonusCount = score / ScorePerBonus;

        if (skill == SkillType.Wave)
        {
            AttackBonusCount = (bonusCount + 2) / 3;
            CooldownBonusCount = (bonusCount + 1) / 3;
            SkillBonusCount = bonusCount / 3;
        }
        else
        {
            // 50점(보너스 5번)마다 공격력 2번, 쿨타임 2번, 개수 1번이다.
            int cycles = bonusCount / 5;
            int rest = bonusCount % 5;
            AttackBonusCount = cycles * 2 + (rest + 1) / 2;
            CooldownBonusCount = cycles * 2 + rest / 2;
            SkillBonusCount = cycles;
        }
    }

    // 공격력 증가 보너스를 얻은 횟수. 스킬 타격의 공격력에만 더하고 속성 효과에는 쓰지 않는다.
    public int AttackBonusCount { get; }
    // 쿨타임 감소 보너스를 얻은 횟수.
    public int CooldownBonusCount { get; }
    // 스킬마다 다른 보너스를 얻은 횟수. 탄환은 탄환 수, 지원은 크리쳐 수, 파동은 지속 시간·범위가 오른다.
    public int SkillBonusCount { get; }
}
