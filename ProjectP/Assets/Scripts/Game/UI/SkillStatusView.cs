using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// SkillManager가 가진 스탯과 스킬(속성별) 상태를 텍스트로 보여준다. 블록 배치 결과를 테스트 중에 바로 확인하는 용도이다.
// 인벤토리 패널이 꺼졌다 켜지면 OnEnable에서 최신 상태로 다시 그린다.
// 스킬 줄의 타격 우선순위에는 적용 중인 우선순위(점수 합계가 가장 높은 것) 하나만 쓴다.
// 같은 스킬·속성 안에 다른 타격 우선순위를 가진 블록이 섞여 있을 때만, 그 글자에 마우스를 올리면 설명 창(BlockTooltip)에 우선순위별 점수 합계를 높은 순으로 "가까운 적(15)·멀리 있는 적(10)"처럼 보여 준다.
// 글자는 TMP 링크(<link>)로 감싸 두고, 패널 안에 마우스가 있는 동안 매 프레임 커서 아래 링크를 찾는다.
// 마우스 진입은 이 패널의 자식(스크롤 Viewport의 Image)이 받아도 부모인 이 오브젝트까지 전달된다.
public class SkillStatusView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    // 링크 ID는 접두사 + SkillManager.Skills의 순번이다.
    private const string PriorityLinkPrefix = "priority:";

    [SerializeField] private TMP_Text text;

    private readonly StringBuilder builder = new StringBuilder();
    private bool pointerInside;
    // 설명 창에 띄운 스킬의 순번. 띄우지 않았으면 -1.
    private int shownSkillIndex = -1;

    private void OnEnable()
    {
        SkillManager.Changed += Refresh;
        Refresh(SkillManager.Instance);
    }

    private void OnDisable()
    {
        SkillManager.Changed -= Refresh;
        pointerInside = false;
        HideTooltip();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        pointerInside = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pointerInside = false;
        HideTooltip();
    }

    private void LateUpdate()
    {
        if (!pointerInside)
        {
            return;
        }

        int skillIndex = FindHoveredSkill();
        if (skillIndex < 0)
        {
            HideTooltip();
        }
        else if (skillIndex != shownSkillIndex || !BlockTooltip.IsShowing(this))
        {
            ShowTooltip(skillIndex);
        }
    }

    private void Refresh(SkillManager skillManager)
    {
        if (text == null)
        {
            return;
        }

        // 블록 배치가 바뀌면 줄 순서와 점수가 달라지므로 띄운 설명 창을 닫고, 아직 마우스가 올라가 있으면 LateUpdate에서 다시 띄운다.
        HideTooltip();

        if (skillManager == null)
        {
            text.text = "SkillManager가 씬에 없습니다.";
            return;
        }

        builder.Clear();
        AppendStats(skillManager.Stats);
        builder.AppendLine();
        AppendSkills(skillManager.Skills);

        text.text = builder.ToString();
    }

    private void AppendStats(BlockStatTotals stats)
    {
        builder.AppendLine("<b>[스탯]</b>");

        var lines = new List<string>();
        AddStat(lines, stats, StatType.Hp, "체력", false);
        AddStat(lines, stats, StatType.Defense, "방어력", false);
        AddStat(lines, stats, StatType.HealIncrease, "회복 증가", true);
        AddStat(lines, stats, StatType.Attack, "공격력", false);

        for (Element element = Element.Red; element <= Element.Gray; element++)
        {
            // 예) [방어력 하락] 속성 공격력 +45
            AddStat(lines, stats, StatType.ElementAttack_1 + (element - Element.Red), $"{ColorElementTag(element)} 속성 공격력", false);
        }

        AddStat(lines, stats, StatType.DamageIncrease, "대미지 증가", true);

        // 쿨타임 감소는 곱 적용이므로 합계 대신 실제로 줄어드는 비율을 보여준다.
        if (stats.Get(StatType.CooldownReduction) > 0)
        {
            float reduction = (1f - stats.ApplyCooldown(1f)) * 100f;
            lines.Add($"쿨타임 감소 -{reduction:0.#}%");
        }

        AddStat(lines, stats, StatType.SkillDurationIncrease, "스킬 지속 시간 증가", true);
        AddStat(lines, stats, StatType.SkillRangeIncrease, "스킬 범위 증가", true);

        AppendLines(lines);
    }

    private void AppendSkills(IReadOnlyList<SkillManager.SkillState> skills)
    {
        builder.AppendLine("<b>[스킬]</b>");

        // 블록 오버레이와 같은 이름(속성 효과 이름, 스킬, 타격 우선순위)으로 쓴다.
        // 예) [강화] 종류: 탄환, 가까운 적, 점수: 15
        var lines = new List<string>();
        for (int i = 0; i < skills.Count; i++)
        {
            SkillManager.SkillState skill = skills[i];
            string skillName = BlockInfoText.GetSkillName(skill.Skill);
            string priorityName = BlockInfoText.GetTargetPriorityName(skill.TargetPriority);
            // 다른 타격 우선순위를 가진 블록이 섞여 있을 때만 링크로 감싸 설명 창을 띄운다. 하나뿐이면 보여 줄 내용이 없다.
            if (skill.PriorityScores.Count > 1)
            {
                priorityName = $"<link=\"{PriorityLinkPrefix}{i}\">{priorityName}</link>";
            }

            lines.Add($"{ColorElementTag(skill.Element)} 종류: {skillName}, {priorityName}, 점수: {skill.Score:N0}{GetSharedScoreText(skill)}");
        }

        AppendLines(lines);
    }

    // 다른 블록과 공유해 합친 점수가 이 조합의 점수와 다를 때만 붙인다. 예)  (스킬 50, 속성 40)
    private static string GetSharedScoreText(SkillManager.SkillState skill)
    {
        SkillManager skillManager = SkillManager.Instance;
        if (skillManager == null)
        {
            return string.Empty;
        }

        int skillScore = skillManager.GetSkillScore(skill.Skill);
        int elementScore = skillManager.GetElementBlockScore(skill.Element);
        return skillScore != skill.Score || elementScore != skill.Score
            ? $" (스킬 {skillScore:N0}, 속성 {elementScore:N0})"
            : string.Empty;
    }

    // 커서 아래 타격 우선순위 글자의 스킬 순번. 없으면 -1.
    // 스크롤로 Viewport 밖에 가려진 글자는 보이지 않으므로, 커서가 Viewport(글자의 부모) 안에 있을 때만 찾는다.
    private int FindHoveredSkill()
    {
        Pointer pointer = Pointer.current;
        if (text == null || pointer == null)
        {
            return -1;
        }

        Vector2 screenPoint = pointer.position.ReadValue();
        Canvas canvas = text.canvas;
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

        if (text.rectTransform.parent is RectTransform viewport
            && !RectTransformUtility.RectangleContainsScreenPoint(viewport, screenPoint, cam))
        {
            return -1;
        }

        int linkIndex = TMP_TextUtilities.FindIntersectingLink(text, screenPoint, cam);
        if (linkIndex < 0)
        {
            return -1;
        }

        string linkId = text.textInfo.linkInfo[linkIndex].GetLinkID();
        if (!linkId.StartsWith(PriorityLinkPrefix, System.StringComparison.Ordinal) || !int.TryParse(linkId.Substring(PriorityLinkPrefix.Length), out int skillIndex))
        {
            return -1;
        }

        SkillManager skillManager = SkillManager.Instance;
        return skillManager != null && skillIndex < skillManager.Skills.Count ? skillIndex : -1;
    }

    // 제목은 "타격 우선순위", 상태는 "[강화] 탄환"처럼 어느 스킬인지, 본문은 우선순위별 점수 합계를 높은 순으로 쓴다.
    private void ShowTooltip(int skillIndex)
    {
        SkillManager.SkillState skill = SkillManager.Instance.Skills[skillIndex];
        string state = $"{ColorElementTag(skill.Element)} {BlockInfoText.GetSkillName(skill.Skill)}";
        BlockTooltip.ShowBody(this, LocaleTable.Get("UI_TOOLTIP_TARGET_PRIORITY"), state, GetPriorityScoresText(skill.PriorityScores));
        shownSkillIndex = skillIndex;
    }

    private void HideTooltip()
    {
        shownSkillIndex = -1;
        BlockTooltip.Hide(this);
    }

    // 예) 가까운 적(15)·멀리 있는 적(10). PriorityScores는 점수가 높은 순으로 정렬되어 있다.
    private static string GetPriorityScoresText(IReadOnlyList<SkillManager.PriorityScore> scores)
    {
        var parts = new List<string>(scores.Count);
        foreach (var score in scores)
        {
            parts.Add($"{BlockInfoText.GetTargetPriorityName(score.Priority)}({score.Score:N0})");
        }

        return string.Join("·", parts);
    }

    private static void AddStat(List<string> lines, BlockStatTotals stats, StatType type, string label, bool percent)
    {
        int value = stats.Get(type);
        if (value != 0)
        {
            lines.Add(percent ? $"{label} +{value}%" : $"{label} +{value}");
        }
    }

    private void AppendLines(List<string> lines)
    {
        if (lines.Count == 0)
        {
            builder.AppendLine("없음");
            return;
        }

        foreach (var line in lines)
        {
            builder.AppendLine(line);
        }
    }

    // 속성을 블록 오버레이와 같은 효과 이름으로 "[강화]"처럼 쓰고 블록 색으로 칠한다.
    private static string ColorElementTag(Element element)
    {
        string text = $"[{BlockInfoText.GetElementName(element)}]";
        if (BlockManager.Instance == null)
        {
            return text;
        }

        string color = ColorUtility.ToHtmlStringRGB(BlockManager.Instance.GetColorForCore((int)element));
        return $"<color=#{color}>{text}</color>";
    }
}