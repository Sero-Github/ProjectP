using System.Collections.Generic;
using UnityEngine;

// 속성 주입 효과의 수치. ⚡ 속성 문서 3장을 따른다.
// 대미지(폭발, 감전, 독)는 속성 공격력(속성 공격력 스탯 + 속성 점수) * 속성 대미지 계수 * (1 + 대미지 증가%)이다(📊 스탯 3-3).
// 파랑 대미지는 몬스터 최대 체력 * 비율이며 속성 공격력, 대미지 증가, 방어력을 적용하지 않는다.
// 노랑 감전 대상 수, 초록 둔화, 파랑 체력 비례 대미지 비율은 그 속성 스킬 블록의 점수 합(ElementHit.BlockScore)으로 계산한다.
// 초록 둔화의 "기본 N% + 블록 점수 100당 M%"는 100 단위로 버림하며, 스택이 여럿이면 스택마다 계산해 더한 뒤 최대치로 제한한다.
[CreateAssetMenu(fileName = "ElementSettings", menuName = "ProjectP/Skill/Element Settings")]
public class ElementSettings : ScriptableObject
{
    // 블록 점수 이 값마다 증가량을 한 번 더한다.
    private const int ScoreUnit = 100;

    [Tooltip("독 대미지를 주는 간격(초)")]
    [Min(0.05f)]
    [SerializeField] private float tickInterval = 1f;

    [Header("빨강(폭발)")]
    [Tooltip("폭발 반경(유닛)")]
    [Min(0f)]
    [SerializeField] private float explosionRadius = 1.5f;

    [Tooltip("폭발 대미지 계수. 빨강 속성 공격력에 곱합니다.")]
    [Min(0f)]
    [SerializeField] private float explosionDamageRatio = 0.5f;

    [Header("주황(강화)")]
    [Tooltip("주황 타격으로 초록 효과를 추가로 중첩할 수 있는 횟수")]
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

    [Tooltip("초록 블록 점수 100당 추가되는 이동 속도 둔화(%)")]
    [Min(0f)]
    [SerializeField] private float moveSlowPer100 = 5f;

    [Tooltip("이동 속도 둔화 최대치(%)")]
    [Range(0f, 100f)]
    [SerializeField] private float moveSlowMax = 40f;

    [Header("파랑(체력 비례 대미지)")]
    [Tooltip("체력 비례 대미지 기본값. 몬스터 최대 체력의 N%")]
    [Min(0f)]
    [SerializeField] private float maxHpDamageBase = 1.5f;

    [Tooltip("파랑 블록 점수가 필요 점수를 채울 때마다 추가되는 체력 비례 대미지(%)")]
    [Min(0f)]
    [SerializeField] private float maxHpDamageIncrease = 1.5f;

    [Tooltip("체력 비례 대미지가 한 번 늘어나는 데 필요한 파랑 블록 점수")]
    [Min(1)]
    [SerializeField] private int maxHpDamageScoreUnit = 75;

    [Tooltip("체력 비례 대미지 최대치(%)")]
    [Range(0f, 100f)]
    [SerializeField] private float maxHpDamageMax = 10f;

    [Tooltip("파랑 타격을 받지 않으면 파랑 속성을 잃는 시간(초). 파랑으로 다시 맞으면 처음부터 셉니다.")]
    [Min(0.05f)]
    [SerializeField] private float blueDuration = 3f;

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
    public float BlueDuration => blueDuration;
    public int PoisonMaxStacks => poisonMaxStacks;
    public float KnockbackDistanceMultiplier => knockbackDistanceMultiplier;
    public float KnockbackDuration => knockbackDuration;
    public float ShockChainRadius => shockChainRadius;
    public float ShockInterval => shockInterval;

    // 폭발 대미지. 소수점 이하는 버린다.
    public int GetExplosionDamage(ElementStack stack)
    {
        return CalculateDamage(stack, explosionDamageRatio);
    }

    // 감전 공격 대미지. 소수점 이하는 버린다.
    public int GetShockDamage(ElementStack stack)
    {
        return CalculateDamage(stack, shockDamageRatio);
    }

    // 감전 공격 대상 수(처음 맞은 적 포함). 노랑 블록 점수 100당 1명씩 늘고 최대치로 제한한다.
    public int GetShockTargetCount(int blockScore)
    {
        return Mathf.Min(shockBaseTargets + Mathf.Max(0, blockScore) / shockTargetScoreUnit, shockMaxTargets);
    }

    // 스택별 독 대미지의 합. 스택마다 소수점 이하는 버린다.
    public int GetPoisonDamage(IReadOnlyList<ElementStack> stacks)
    {
        int total = 0;
        for (int i = 0; i < stacks.Count; i++)
        {
            total += CalculateDamage(stacks[i], poisonDamagePercent, 100);
        }

        return total;
    }

    // 속성 공격력 * (coefficient / divisor) * (1 + 대미지 증가%). 소수점 이하는 마지막에 한 번만 버린다.
    private static int CalculateDamage(ElementStack stack, float coefficient, int divisor = 1)
    {
        // float 0.35를 그대로 double로 바꾸면 0.34999...가 되므로 decimal을 거쳐 에셋에 적은 값으로 되돌린다.
        // 작은 오차는 100 * 0.35가 34.999...로 계산되어 34가 되지 않도록 더한다.
        double damage = Mathf.Max(0, stack.ElementAttack) * (double)(decimal)coefficient * (100 + stack.DamageIncrease) / (100.0 * divisor);
        return (int)System.Math.Floor(damage + 0.0001);
    }

    // 이동 속도 둔화 비율(0~1). 초록 블록 점수 150이면 10% + 5% = 15%이다.
    public float GetMoveSlow(IReadOnlyList<ElementStack> stacks)
    {
        return SumScaledPercent(stacks, moveSlowBase, moveSlowPer100, moveSlowMax);
    }

    // 파랑 체력 비례 대미지 비율(%). 블록 점수 75 단위로 버림하며 최대치로 제한한다.
    public float GetMaxHpDamagePercent(int blockScore)
    {
        return Mathf.Min(maxHpDamageBase + maxHpDamageIncrease * (Mathf.Max(0, blockScore) / maxHpDamageScoreUnit), maxHpDamageMax);
    }

    // 파랑 체력 비례 대미지. 소수점 이하는 버리므로 최대 체력이 낮으면 0일 수 있다.
    public static int GetMaxHpDamage(int maxHp, float percent)
    {
        return (int)System.Math.Floor(maxHp * (double)(decimal)percent / 100.0 + 0.0001);
    }

    // 몬스터마다 물리 스텝마다 불리므로 인터페이스 foreach(열거자 박싱으로 매번 GC 할당) 대신 인덱스로 순회한다.
    private static float SumScaledPercent(IReadOnlyList<ElementStack> stacks, float basePercent, float per100Percent, float maxPercent)
    {
        float total = 0f;
        for (int i = 0; i < stacks.Count; i++)
        {
            total += basePercent + per100Percent * (Mathf.Max(0, stacks[i].BlockScore) / ScoreUnit);
        }

        return Mathf.Min(total, maxPercent) * 0.01f;
    }
}