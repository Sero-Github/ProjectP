using UnityEngine;

// 광역 지대 수치. ⚔️ 스킬 문서 3-2와 2026-12-06 회의록 1-1을 따른다.
// 쿨타임마다 플레이어 위치를 중심으로 원형의 공격 지대를 만들고, 대미지는 공격 지대가 준다.
// 여러 속성이면 지대가 쉬지 않고 나올 수 있으므로 공격력은 약하게 둔다.
[CreateAssetMenu(fileName = "AreaData", menuName = "ProjectP/Skill/Area Data")]
public class AreaData : ScriptableObject
{
    [Tooltip("재사용 대기 시간(초). 공격 지대가 생성된 시점부터 흐릅니다.")]
    [Min(0.05f)]
    [SerializeField] private float cooldown = 7f;

    [Tooltip("공격 지대 유지 시간(초). 생성된 시점부터 흐르며, 끝나면 작아지며 사라집니다.")]
    [Min(0f)]
    [SerializeField] private float zoneDuration = 2f;

    [Tooltip("공격 지대 지름(유닛)")]
    [Min(0f)]
    [SerializeField] private float zoneDiameter = 2f;

    [Tooltip("공격 지대가 작은 원에서 지름까지 커지는 시간(초). 유지 시간에 포함됩니다.")]
    [Min(0f)]
    [SerializeField] private float zoneGrowTime = 0.2f;

    [Tooltip("유지 시간이 끝난 뒤 공격 지대가 작아지며 사라지는 시간(초)")]
    [Min(0f)]
    [SerializeField] private float zoneShrinkTime = 0.2f;

    [Tooltip("기본 공격력. 가방 블록의 공격력과 대미지 증가가 더해져 공격 지대 안의 적에게 대미지를 줍니다.")]
    [Min(0)]
    [SerializeField] private int attack = 10;

    public float Cooldown => cooldown;
    public float ZoneDuration => zoneDuration;
    public float ZoneDiameter => zoneDiameter;
    public float ZoneGrowTime => zoneGrowTime;
    public float ZoneShrinkTime => zoneShrinkTime;
    public int Attack => attack;
}
