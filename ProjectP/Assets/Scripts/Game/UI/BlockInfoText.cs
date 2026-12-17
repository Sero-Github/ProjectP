using System.Text;
using UnityEngine;

// 블록 설명 창(BlockTooltip)에 쓸 문구를 만든다. 문구는 LocaleTable(Resources/LocaleTable.csv)에서 읽는다.
// - 상태: 원본 / 병합 n회 / 병합 완료(병합 횟수를 다 썼고 강화 전) / 강화 +n
// - 스탯 블록: 스탯, 스탯 수치, 블록 점수
// - 스킬 블록: 속성(효과 이름), 스킬, 타격 우선순위, 블록 점수
// - 액티브 블록: 스킬, 스킬 레벨, 사용 조건, 블록 점수
public static class BlockInfoText
{
    // ✨ 액티브 스킬 2장: 블록 점수 5점마다 1레벨, 3장: 최대 10레벨.
    public const int ActiveScorePerLevel = 5;
    public const int ActiveMaxLevel = 10;
    // ✨ 액티브 스킬 3장의 값. 설정 에셋(ActiveSkillSettings)을 읽을 수 없을 때만 쓴다.
    private const int HealCooldownSeconds = 30;
    private const int BombUsesPerRound = 1;

    private static ActiveSkillSettings ActiveSettings => ActiveSkillManager.Instance != null ? ActiveSkillManager.Instance.Settings : null;

    // 값이 없을 때 쓰는 표시
    private const string None = "-";

    public static string GetKindName(Block block)
    {
        switch (block)
        {
            case StatBlock _: return LocaleTable.Get("BLOCK_KIND_STAT");
            case SkillBlock _: return LocaleTable.Get("BLOCK_KIND_SKILL");
            case ActiveSkillBlock _: return LocaleTable.Get("BLOCK_KIND_ACTIVE");
            default: return LocaleTable.Get("BLOCK_KIND_DEFAULT");
        }
    }

    // 강화는 병합 횟수를 모두 쓴 뒤에만 할 수 있으므로 강화 여부를 먼저 본다.
    public static string GetStateText(Block block)
    {
        if (block.EnhanceLevel > 0)
        {
            return LocaleTable.Format("BLOCK_STATE_ENHANCED", block.EnhanceLevel);
        }

        if (block.MergeCount <= 0)
        {
            return LocaleTable.Get("BLOCK_STATE_ORIGINAL");
        }

        int remaining = BlockManager.Instance != null ? BlockManager.Instance.GetRemainingMerges(block) : 0;
        return remaining > 0
            ? LocaleTable.Format("BLOCK_STATE_MERGED", block.MergeCount)
            : LocaleTable.Get("BLOCK_STATE_MERGE_DONE");
    }

    // 한 줄에 "이름<pos>값" 형태로 쓴다. 이름은 흐린 색으로 칠한다.
    public static string GetBody(Block block, string labelColor, float valuePosition)
    {
        var sb = new StringBuilder();
        void Row(string labelKey, string value) => AppendRow(sb, LocaleTable.Get(labelKey), value, labelColor, valuePosition);

        switch (block)
        {
            case StatBlock stat:
                Row("UI_TOOLTIP_STAT", GetStatName(stat.Stat));
                Row("UI_TOOLTIP_STAT_VALUE", GetStatValueText(stat));
                break;
            case SkillBlock skill:
                Row("UI_TOOLTIP_ELEMENT", GetElementName(skill.Element));
                Row("UI_TOOLTIP_SKILL", GetSkillName(skill.Skill));
                Row("UI_TOOLTIP_TARGET_PRIORITY", GetTargetPriorityName(skill.TargetPriority));
                break;
            case ActiveSkillBlock active:
                Row("UI_TOOLTIP_SKILL", GetActiveSkillName(active.ActiveSkill));
                Row("UI_TOOLTIP_SKILL_LEVEL", $"Lv.{GetActiveLevel(active)} / {ActiveMaxLevel}");
                Row("UI_TOOLTIP_USAGE", GetActiveUsageText(active.ActiveSkill));
                break;
        }

        Row("UI_TOOLTIP_BLOCK_SCORE", block.Score.ToString("N0"));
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
            return LocaleTable.Format("STAT_ELEMENT_ATTACK", GetElementName(element));
        }

        switch (stat)
        {
            case StatType.Hp: return LocaleTable.Get("STAT_HP");
            case StatType.HealIncrease: return LocaleTable.Get("STAT_HEAL_INCREASE");
            case StatType.Defense: return LocaleTable.Get("STAT_DEFENSE");
            case StatType.Attack: return LocaleTable.Get("STAT_ATTACK");
            case StatType.DamageIncrease: return LocaleTable.Get("STAT_DAMAGE_INCREASE");
            case StatType.CooldownReduction: return LocaleTable.Get("STAT_COOLDOWN_REDUCTION");
            case StatType.SkillDurationIncrease: return LocaleTable.Get("STAT_SKILL_DURATION_INCREASE");
            case StatType.SkillRangeIncrease: return LocaleTable.Get("STAT_SKILL_RANGE_INCREASE");
            default: return None;
        }
    }

    // 속성은 색 대신 효과 이름으로 표시한다. 색은 블록 색으로 보인다.
    public static string GetElementName(Element element)
    {
        switch (element)
        {
            case Element.Red: return LocaleTable.Get("ELEMENT_RED");
            case Element.Orange: return LocaleTable.Get("ELEMENT_ORANGE");
            case Element.Yellow: return LocaleTable.Get("ELEMENT_YELLOW");
            case Element.Green: return LocaleTable.Get("ELEMENT_GREEN");
            case Element.Blue: return LocaleTable.Get("ELEMENT_BLUE");
            case Element.Purple: return LocaleTable.Get("ELEMENT_PURPLE");
            case Element.Gray: return LocaleTable.Get("ELEMENT_GRAY");
            default: return None;
        }
    }

    public static string GetSkillName(SkillType skill)
    {
        switch (skill)
        {
            case SkillType.Bullet: return LocaleTable.Get("SKILL_BULLET");
            case SkillType.Area: return LocaleTable.Get("SKILL_AREA");
            case SkillType.Support: return LocaleTable.Get("SKILL_SUPPORT");
            default: return None;
        }
    }

    public static string GetTargetPriorityName(TargetPriority priority)
    {
        switch (priority)
        {
            case TargetPriority.Nearest: return LocaleTable.Get("TARGET_NEAREST");
            case TargetPriority.Farthest: return LocaleTable.Get("TARGET_FARTHEST");
            case TargetPriority.HighestHp: return LocaleTable.Get("TARGET_HIGHEST_HP");
            default: return None;
        }
    }

    public static string GetActiveSkillName(ActiveSkillType skill)
    {
        switch (skill)
        {
            case ActiveSkillType.Heal: return LocaleTable.Get("ACTIVE_HEAL");
            case ActiveSkillType.Bomb: return LocaleTable.Get("ACTIVE_BOMB");
            default: return None;
        }
    }

    public static string GetActiveUsageText(ActiveSkillType skill)
    {
        switch (skill)
        {
            // 씬에 ActiveSkillManager가 있으면 설정 에셋 값을, 없으면 기획 기본값을 보여준다.
            case ActiveSkillType.Heal:
                return LocaleTable.Format("UI_ACTIVE_COOLDOWN", ActiveSettings != null ? Mathf.RoundToInt(ActiveSettings.HealCooldown) : HealCooldownSeconds);
            case ActiveSkillType.Bomb:
                return LocaleTable.Format("UI_ACTIVE_PER_ROUND", ActiveSettings != null ? ActiveSettings.BombUsesPerRound : BombUsesPerRound);
            default: return None;
        }
    }
}
