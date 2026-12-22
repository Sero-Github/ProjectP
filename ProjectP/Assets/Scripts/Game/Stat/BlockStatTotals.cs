using System.Collections.Generic;
using UnityEngine;

// 블록들의 스탯을 종류별로 합산한 값. SkillManager가 가방에 배치된 블록으로 만들어 가지며,
// 플레이어와 공격 스킬이 참조한다.
// 블록 하나의 스탯 수치는 블록 점수 × 점수 1당 수치(BlockStatData)이다. 수식은 📊 스탯 문서를 따른다.
public class BlockStatTotals
{
    // 쿨타임 감소는 가장 높은 값 20개만 적용한다.
    public const int MaxCooldownReductionCount = 20;
    // 쿨타임은 최대 80%까지 줄어든다(📊 스탯 3-4). 스킬 점수 보너스로 얻은 감소도 포함한다.
    public const float MaxCooldownReduction = 0.8f;

    public static readonly BlockStatTotals Empty = new BlockStatTotals(null, null);

    private readonly Dictionary<StatType, int> totals = new Dictionary<StatType, int>();
    // 쿨타임 감소는 곱 적용이므로 합산 값과 별개로 블록별 값을 높은 순으로 둔다. 병합 블록은 합친 점수로 계산한 하나의 값이다.
    private readonly List<int> cooldownReductions = new List<int>();

    // statData가 없으면 기획 기본 계수로 계산한다.
    public BlockStatTotals(IEnumerable<Block> blocks, BlockStatData statData)
    {
        if (blocks == null)
        {
            return;
        }

        foreach (var block in blocks)
        {
            if (block is not StatBlock statBlock || statBlock.Stat == StatType.None)
            {
                continue;
            }

            StatType type = statBlock.Stat;
            int value = BlockStatData.GetValueOrDefault(statData, type, block.Score);
            totals[type] = Get(type) + value;

            if (type == StatType.CooldownReduction)
            {
                cooldownReductions.Add(value);
            }
        }

        cooldownReductions.Sort((a, b) => b.CompareTo(a));
    }

    public int Get(StatType type)
    {
        return totals.TryGetValue(type, out int value) ? value : 0;
    }

    // 속성 공격력 스탯. 속성이 없으면 0이다.
    public int GetElementAttack(Element element)
    {
        if (element < Element.Red || element > Element.Gray)
        {
            return 0;
        }

        return Get(StatType.ElementAttack_1 + (element - Element.Red));
    }

    // 실제 적용 대미지 = (공격력 + 속성 공격력) * 스킬 대미지 계수 * (1 + 대미지 증가%). 공격력은 스킬 기본 공격력에 공격력 스탯을 더한 값이다.
    // elementAttack은 속성 공격력 스탯과 스킬 점수로 얻은 속성 공격력의 합이며, 무속성 공격은 0이다.
    // 소수점 이하는 마지막에 한 번만 버린다.
    public int ApplyDamage(int baseAttack, int elementAttack = 0, float coefficient = 1f)
    {
        int attack = baseAttack + Get(StatType.Attack) + elementAttack;
        // 10 * 1.1이 10.999...로 계산되어 10이 되지 않도록 작은 오차를 더한다. 큰 대미지에서도 맞도록 double로 계산한다.
        double damage = attack * (double)coefficient * (100 + Get(StatType.DamageIncrease)) / 100;
        return (int)System.Math.Floor(damage + 0.0001);
    }

    // 실제 스킬 쿨타임 = 스킬 쿨타임 * ([1 - 쿨타임 감소1] * [1 - 쿨타임 감소2] ...)
    // bonusMultiplier는 스킬 점수 보너스로 줄어든 쿨타임의 배율이며, 곱한 뒤 상한(MaxCooldownReduction)을 적용한다.
    public float ApplyCooldown(float cooldown, float bonusMultiplier = 1f)
    {
        float multiplier = 1f;
        int count = Mathf.Min(cooldownReductions.Count, MaxCooldownReductionCount);
        for (int i = 0; i < count; i++)
        {
            multiplier *= 1f - Mathf.Clamp01(cooldownReductions[i] * 0.01f);
        }

        return cooldown * Mathf.Max(multiplier * bonusMultiplier, 1f - MaxCooldownReduction);
    }

    // 실제 스킬 지속 시간 = 스킬 지속 시간 * (1 + 지속 시간 증가%). extraPercent는 스킬 점수 보너스로 얻은 증가량이며 합 적용한다.
    public float ApplyDuration(float duration, int extraPercent = 0)
    {
        return duration * (1f + (Get(StatType.SkillDurationIncrease) + extraPercent) * 0.01f);
    }

    // 실제 스킬 범위 = 스킬 범위 * (1 + 범위 증가%). extraPercent는 스킬 점수 보너스로 얻은 증가량이며 합 적용한다.
    public float ApplyRange(float range, int extraPercent = 0)
    {
        return range * (1f + (Get(StatType.SkillRangeIncrease) + extraPercent) * 0.01f);
    }
}