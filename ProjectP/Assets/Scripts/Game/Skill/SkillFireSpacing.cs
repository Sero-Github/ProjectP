using UnityEngine;

// 같은 스킬의 다른 속성이 연달아 나갈 때 사이에 두는 간격. ⚔️ 스킬 문서 3장을 따른다.
// "같은 스킬 중 다른 속성의 스킬이 사용되어야 하는 경우 재사용 대기 시간의 10% 간격으로 텀을 둔다."
// 스킬마다 하나씩 두어, 탄환은 탄환끼리, 광역 지대는 광역 지대끼리, 지원은 지원끼리만 간격을 잰다.
// 같은 속성끼리(예: 같은 속성 지원 크리쳐 여러 마리)는 간격을 두지 않는다.
public class SkillFireSpacing
{
    // 재사용 대기 시간에 대한 간격 비율.
    public const float CooldownRatio = 0.1f;

    private bool hasFired;
    private float lastFireTime;
    private Element lastElement;

    // element가 지금 나가려면 더 기다려야 하는 시간(초). 0이면 바로 나갈 수 있다.
    // cooldown은 나가려는 쪽의 실제 재사용 대기 시간(쿨타임 감소 적용 후)이다.
    public float GetWait(Element element, float cooldown)
    {
        if (!hasFired || element == lastElement)
        {
            return 0f;
        }

        float wait = cooldown * CooldownRatio - (Time.time - lastFireTime);
        return Mathf.Max(0f, wait);
    }

    // element가 나갔음을 기록한다. 다음에 다른 속성이 나갈 때 이 시각부터 간격을 잰다.
    public void Record(Element element)
    {
        hasFired = true;
        lastFireTime = Time.time;
        lastElement = element;
    }
}
