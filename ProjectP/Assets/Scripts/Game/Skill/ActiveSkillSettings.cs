using UnityEngine;
using UnityEngine.InputSystem;

// 액티브 스킬(회복, 폭탄) 수치와 연출 설정. ✨ 액티브 스킬 문서 3장을 따른다.
// 레벨은 블록 점수 / 5(최대 10)이며 BlockInfoText.GetActiveLevel로 계산한다.
[CreateAssetMenu(fileName = "ActiveSkillSettings", menuName = "ProjectP/Skill/Active Skill Settings")]
public class ActiveSkillSettings : ScriptableObject
{
    [Header("회복")]
    [Tooltip("사용 키")]
    [SerializeField] private Key healKey = Key.R;

    [Tooltip("쿨타임(초). 쿨타임 감소 스탯의 영향을 받지 않습니다. 라운드가 바뀌어도 이어서 줄어듭니다.")]
    [Min(0f)]
    [SerializeField] private float healCooldown = 30f;

    [Tooltip("레벨 1당 회복량(최대 체력 비율). Lv.10이면 이 값 × 10. 회복 증가 스탯은 따로 곱해집니다.")]
    [Min(0f)]
    [SerializeField] private float healPercentPerLevel = 0.05f;

    [Header("폭탄")]
    [Tooltip("사용 키")]
    [SerializeField] private Key bombKey = Key.T;

    [Tooltip("라운드당 사용 횟수")]
    [Min(1)]
    [SerializeField] private int bombUsesPerRound = 1;

    [Tooltip("폭탄 기본 공격력. 속성 탄환(Bullet_Element)의 기본 공격력과 같은 값으로 시작합니다.")]
    [Min(0)]
    [SerializeField] private int bombBaseAttack = 10;

    [Tooltip("주 속성 대미지 계수 = 기본 계수 + 레벨 × 레벨당 계수. 기획은 3.0 + 0.3 × 레벨(Lv.10이면 6.0)입니다.")]
    [Min(0f)]
    [SerializeField] private float bombBaseCoefficient = 3f;

    [Min(0f)]
    [SerializeField] private float bombCoefficientPerLevel = 0.3f;

    [Header("폭탄 연출")]
    [Tooltip("배경이 흰색에서 주 속성 색으로 바뀌는 시간(초). 기획은 0.2초 안입니다.")]
    [Min(0f)]
    [SerializeField] private float backgroundFadeTime = 0.2f;

    [Tooltip("흰 원이 플레이어에서 화면 끝(또는 가장 먼 적)까지 퍼지는 시간(초)")]
    [Min(0.05f)]
    [SerializeField] private float waveDuration = 0.6f;

    [Tooltip("배경과 원을 그릴 Sorting Order. 몬스터(0)와 공격 지대보다 뒤에 그립니다.")]
    [SerializeField] private int sortingOrder = -100;

    public Key HealKey => healKey;
    public float HealCooldown => healCooldown;
    public float HealPercentPerLevel => healPercentPerLevel;
    public Key BombKey => bombKey;
    public int BombUsesPerRound => bombUsesPerRound;
    public int BombBaseAttack => bombBaseAttack;
    public float BackgroundFadeTime => backgroundFadeTime;
    public float WaveDuration => waveDuration;
    public int SortingOrder => sortingOrder;

    public float GetBombCoefficient(int level)
    {
        return bombBaseCoefficient + bombCoefficientPerLevel * level;
    }

    // 회복량 = 최대 체력 × 레벨 1당 비율 × 레벨. 소수점 이하는 버린다.
    public int GetHealAmount(int maxHp, int level)
    {
        return Mathf.FloorToInt(maxHp * healPercentPerLevel * level + 0.0001f);
    }
}
