using System.Collections.Generic;
using UnityEngine;

// 속성 주입 효과의 수치. ⚡ 속성 문서 3장을 따른다.
// 효과의 세기는 속성 공격력(속성 공격력 스탯 + 스킬 점수로 얻은 속성 공격력)으로 계산한다.
// 노랑 감전 공격의 대상 수만 타격의 블록 점수(ElementHit.BlockScore)로 계산한다.
// "기본 N% + 속성 공격력 100당 M%"는 100 단위로 버림하며, 스택이 여럿이면 스택마다 계산해 더한 뒤 최대치로 제한한다.
[CreateAssetMenu(fileName = "ElementSettings", menuName = "ProjectP/Skill/Element Settings")]
public class ElementSettings : ScriptableObject
{
    // 속성 공격력 이 값마다 증가량을 한 번 더한다.
    private const int AttackUnit = 100;

    [Tooltip("독 대미지를 주는 간격(초)")]
    [Min(0.05f)]
    [SerializeField] private float tickInterval = 1f;

    [Header("빨강(폭발)")]
    [Tooltip("폭발 반경(유닛). 폭발 대미지는 속성 공격력과 같습니다.")]
    [Min(0f)]
    [SerializeField] private float explosionRadius = 1.5f;

    [Header("주황(강화)")]
    [Tooltip("주황 타격으로 초록, 파랑 효과를 추가로 중첩할 수 있는 횟수")]
    [Min(0)]
    [SerializeField] private int orangeExtraStacks = 1;

    [Tooltip("회색 속성을 가진 적을 주황으로 타격할 때 넉백 거리 배율")]
    [Min(0f)]
    [SerializeField] private float orangeKnockbackMultiplier = 1.5f;

    [Header("노랑(감전 공격)")]
    [Tooltip("감전 공격 대미지 계수. 노랑 속성 공격력에 곱합니다.")]
    [Min(0f)]
    [SerializeField] private float shockDamageRatio = 0.35f;

    [Tooltip("감전 공격 기본 대상 수. 처음 맞은 적을 포함합니다.")]
    [Min(1)]
    [SerializeField] private int shockBaseTargets = 3;

    [Tooltip("노랑 블록 점수가 이 값마다 감전 공격 대상이 1명 늘어납니다.")]
    [Min(1)]
    [SerializeField] private int shockTargetScoreUnit = 100;

    [Tooltip("감전 공격 최대 대상 수")]
    [Min(1)]
    [SerializeField] private int shockMaxTargets = 10;

    [Tooltip("감전 공격이 다음 적으로 이어지는 반경(유닛). 마지막으로 맞은 적 기준입니다.")]
    [Min(0f)]
    [SerializeField] private float shockChainRadius = 1.5f;

    [Tooltip("노랑 속성이 주입된 동안 감전 공격을 다시 하는 간격(초)")]
    [Min(0.05f)]
    [SerializeField] private float shockInterval = 3f;

    [Header("초록(둔화)")]
    [Tooltip("이동 속도 둔화 기본값(%)")]
    [Min(0f)]
    [SerializeField] private float moveSlowBase = 10f;

    [Tooltip("속성 공격력 100당 추가되는 이동 속도 둔화(%)")]
    [Min(0f)]
    [SerializeField] private float moveSlowPer100 = 5f;

    [Tooltip("이동 속도 둔화 최대치(%)")]
    [Range(0f, 100f)]
    [SerializeField] private float moveSlowMax = 40f;

    [Header("파랑(방어력 감소)")]
    [Tooltip("방어력 감소 기본값(%)")]
    [Min(0f)]
    [SerializeField] private float defenseReductionBase = 10f;

    [Tooltip("속성 공격력 100당 추가되는 방어력 감소(%)")]
    [Min(0f)]
    [SerializeField] private float defenseReductionPer100 = 10f;

    [Tooltip("방어력 감소 최대치(%)")]
    [Range(0f, 100f)]
    [SerializeField] private float defenseReductionMax = 100f;

    [Tooltip("파랑 속성을 잃은 뒤에도 방어력 감소가 유지되는 시간(초)")]
    [Min(0f)]
    [SerializeField] private float defenseReductionLinger = 5f;

    [Header("보라(독)")]
    [Tooltip("독 대미지. 틱마다 스택별 속성 공격력의 N%")]
    [Min(0f)]
    [SerializeField] private float poisonDamagePercent = 10f;

    [Tooltip("독 최대 중첩 수")]
    [Min(1)]
    [SerializeField] private int poisonMaxStacks = 5;

    [Header("회색(넉백)")]
    [Tooltip("넉백 거리. 몬스터 이동 속도의 N배")]
    [Min(0f)]
    [SerializeField] private float knockbackDistanceMultiplier = 3f;

    [Tooltip("넉백되는 데 걸리는 시간(초). 이 동안에는 이동과 근접 공격을 멈춥니다.")]
    [Min(0.01f)]
    [SerializeField] private float knockbackDuration = 0.2f;

    public float TickInterval => tickInterval;
    public float ExplosionRadius => explosionRadius;
    public int OrangeExtraStacks => orangeExtraStacks;
    public float OrangeKnockbackMultiplier => orangeKnockbackMultiplier;
    public float DefenseReductionLinger => defenseReductionLinger;
    public int PoisonMaxStacks => poisonMaxStacks;
    public float KnockbackDistanceMultiplier => knockbackDistanceMultiplier;
    public float KnockbackDuration => knockbackDuration;
    public float ShockChainRadius => shockChainRadius;
    public float ShockInterval => shockInterval;

    // 감전 공격 대미지. 소수점 이하는 버린다.
    public int GetShockDamage(int elementAttack)
    {
        // 100 * 0.35가 34.999...로 계산되어 34가 되지 않도록 작은 오차를 더한다.
        return Mathf.FloorToInt(Mathf.Max(0, elementAttack) * shockDamageRatio + 0.0001f);
    }

    // 감전 공격 대상 수(처음 맞은 적 포함). 노랑 블록 점수 100당 1명씩 늘고 최대치로 제한한다.
    public int GetShockTargetCount(int blockScore)
    {
        return Mathf.Min(shockBaseTargets + Mathf.Max(0, blockScore) / shockTargetScoreUnit, shockMaxTargets);
    }

    // 스택별 독 대미지의 합. 소수점 이하는 버린다.
    public int GetPoisonDamage(IReadOnlyList<int> stacks)
    {
        return SumPercentDamage(stacks, poisonDamagePercent);
    }

    // 이동 속도 둔화 비율(0~1). 속성 공격력 150이면 10% + 5% = 15%이다.
    public float GetMoveSlow(IReadOnlyList<int> stacks)
    {
        return SumScaledPercent(stacks, moveSlowBase, moveSlowPer100, moveSlowMax);
    }

    // 방어력 감소 비율(0~1).
    public float GetDefenseReduction(IReadOnlyList<int> stacks)
    {
        return SumScaledPercent(stacks, defenseReductionBase, defenseReductionPer100, defenseReductionMax);
    }

    // 몬스터마다 물리 스텝, 타격마다 불리므로 인터페이스 foreach(열거자 박싱으로 매번 GC 할당) 대신 인덱스로 순회한다.
    private static int SumPercentDamage(IReadOnlyList<int> stacks, float percent)
    {
        int total = 0;
        for (int i = 0; i < stacks.Count; i++)
        {
            // 10 * 0.1이 0.999...로 계산되어 0이 되지 않도록 작은 오차를 더한다.
            total += Mathf.FloorToInt(Mathf.Max(0, stacks[i]) * percent * 0.01f + 0.0001f);
        }

        return total;
    }

    private static float SumScaledPercent(IReadOnlyList<int> stacks, float basePercent, float per100Percent, float maxPercent)
    {
        float total = 0f;
        for (int i = 0; i < stacks.Count; i++)
        {
            total += basePercent + per100Percent * (Mathf.Max(0, stacks[i]) / AttackUnit);
        }

        return Mathf.Min(total, maxPercent) * 0.01f;
    }
}