using System.Text;
using UnityEngine;

// 블록 설명 창(BlockTooltip)에 쓸 문구를 만든다. 이름 표는 추후 StringTable로 옮긴다.
// - 상태: 원본 / 병합 n회 / 병합 완료(병합 횟수를 다 썼고 강화 전) / 강화 +n
// - 스탯 블록: 스탯, 스탯 수치, 블록 점수, 분해 시 큐브
// - 스킬 블록: 속성(효과 이름), 스킬, 타격 우선순위, 블록 점수, 분해 시 큐브
// - 액티브 블록: 스킬, 스킬 레벨, 사용 조건, 블록 점수, 분해 시 큐브
public static class BlockInfoText
{
    // ✨ 액티브 스킬 2장: 블록 점수 5점마다 1레벨, 3장: 최대 10레벨.
    public const int ActiveScorePerLevel = 5;
    public const int ActiveMaxLevel = 10;

    public static string GetKindName(Block block)
    {
        switch (block)
        {
            case StatBlock _: return "스탯 블록";
            case SkillBlock _: return "스킬 블록";
            case ActiveSkillBlock _: return "액티브 블록";
            default: return "블록";
        }
    }

    // 강화는 병합 횟수를 모두 쓴 뒤에만 할 수 있으므로 강화 여부를 먼저 본다.
    public static string GetStateText(Block block)
    {
        if (block.EnhanceLevel > 0)
        {
            return $"강화 +{block.EnhanceLevel}";
        }

        if (block.MergeCount <= 0)
        {
            return "원본";
        }

        int remaining = BlockManager.Instance != null ? BlockManager.Instance.GetRemainingMerges(block) : 0;
        return remaining > 0 ? $"병합 {block.MergeCount}회" : "병합 완료";
    }

    // 한 줄에 "이름<pos>값" 형태로 쓴다. 이름은 흐린 색으로 칠한다.
    public static string GetBody(Block block, string labelColor, float valuePosition)
    {
        var sb = new StringBuilder();
        void Row(string label, string value) => AppendRow(sb, label, value, labelColor, valuePosition);

        switch (block)
        {
            case StatBlock stat:
                Row("스탯", GetStatName(stat.Stat));
                Row("스탯 수치", GetStatValueText(stat));
                break;
            case SkillBlock skill:
                Row("속성", GetElementName(skill.Element));
                Row("스킬", GetSkillName(skill.Skill));
                Row("타격 우선순위", GetTargetPriorityName(skill.TargetPriority));
                break;
            case ActiveSkillBlock active:
                Row("스킬", GetActiveSkillName(active.ActiveSkill));
                Row("스킬 레벨", $"Lv.{GetActiveLevel(active)} / {ActiveMaxLevel}");
                Row("사용 조건", GetActiveUsageText(active.ActiveSkill));
                break;
        }

        Row("블록 점수", block.Score.ToString("N0"));

        var single = new[] { block };
        Row("분해 시 큐브", $"{BlockDisassembler.GetMinCubes(single):N0} ~ {BlockDisassembler.GetMaxCubes(single):N0}");
        return sb.ToString();
    }

    // 설명 창 본문 한 줄을 붙인다. 이름은 labelColor로 칠하고, 값은 가로 valuePosition% 위치에서 시작한다.
    public static void AppendRow(StringBuilder sb, string label, string value, string labelColor, float valuePosition)
    {
        if (sb.Length > 0)
        {
            sb.Append('\n');
        }

        sb.Append("<color=").Append(labelColor).Append('>').Append(label).Append("</color>")
          .Append("<pos=").Append(valuePosition.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append("%>")
          .Append(value);
    }

    public static int GetActiveLevel(Block block)
    {
        return Mathf.Clamp(block.Score / ActiveScorePerLevel, 1, ActiveMaxLevel);
    }

    private static string GetStatValueText(StatBlock block)
    {
        BlockStatData data = BlockManager.Instance != null && BlockManager.Instance.Settings != null
            ? BlockManager.Instance.Settings.StatData
            : null;
        int value = BlockStatData.GetValueOrDefault(data, block.Stat, block.Score);
        return IsPercentStat(block.Stat) ? $"+{value:N0}%" : $"+{value:N0}";
    }

    // 📊 스탯 문서에서 %로 적용하는 스탯. BlockStatTotals의 계산식과 같다.
    private static bool IsPercentStat(StatType stat)
    {
        switch (stat)
        {
            case StatType.HealIncrease:
            case StatType.DamageIncrease:
            case StatType.CooldownReduction:
            case StatType.SkillDurationIncrease:
            case StatType.SkillRangeIncrease:
                return true;
            default:
                return false;
        }
    }

    public static string GetStatName(StatType stat)
    {
        if (stat >= StatType.ElementAttack_1 && stat <= StatType.ElementAttack_7)
        {
            Element element = (Element)(stat - StatType.ElementAttack_1 + (int)Element.Red);
            return $"속성 공격력 ({GetElementName(element)})";
        }

        switch (stat)
        {
            case StatType.Hp: return "체력";
            case StatType.HealIncrease: return "회복 증가";
            case StatType.Defense: return "방어력";
            case StatType.Attack: return "공격력";
            case StatType.DamageIncrease: return "대미지 증가";
            case StatType.CooldownReduction: return "쿨타임 감소";
            case StatType.SkillDurationIncrease: return "스킬 지속 시간 증가";
            case StatType.SkillRangeIncrease: return "스킬 범위 증가";
            default: return "-";
        }
    }

    // 속성은 색 대신 효과 이름으로 표시한다. 색은 블록 색으로 보인다.
    public static string GetElementName(Element element)
    {
        switch (element)
        {
            case Element.Red: return "폭발";
            case Element.Orange: return "강화";
            case Element.Yellow: return "감전";
            case Element.Green: return "둔화";
            case Element.Blue: return "방어력 하락";
            case Element.Purple: return "독";
            case Element.Gray: return "넉백";
            default: return "-";
        }
    }

    public static string GetSkillName(SkillType skill)
    {
        switch (skill)
        {
            case SkillType.Bullet: return "탄환";
            case SkillType.AreaBullet: return "광역 탄환";
            case SkillType.Support: return "지원";
            default: return "-";
        }
    }

    public static string GetTargetPriorityName(TargetPriority priority)
    {
        switch (priority)
        {
            case TargetPriority.Nearest: return "가까운 적";
            case TargetPriority.Farthest: return "멀리 있는 적";
            case TargetPriority.HighestHp: return "체력 높은 적";
            default: return "-";
        }
    }

    public static string GetActiveSkillName(ActiveSkillType skill)
    {
        switch (skill)
        {
            case ActiveSkillType.Heal: return "회복";
            case ActiveSkillType.Bomb: return "폭탄";
            default: return "-";
        }
    }

    // ✨ 액티브 스킬 3장의 값. 액티브 스킬 데이터가 생기면 그 값을 읽도록 바꾼다.
    public static string GetActiveUsageText(ActiveSkillType skill)
    {
        switch (skill)
        {
            case ActiveSkillType.Heal: return "쿨타임 30초";
            case ActiveSkillType.Bomb: return "라운드당 1회";
            default: return "-";
        }
    }
}
