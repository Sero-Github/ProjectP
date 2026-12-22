using UnityEngine;

// 지원 수치. ⚔️ 스킬 문서 3-4와 2026-12-06 회의록 1-2(지원 리메이크)를 따른다.
// 지원 크리쳐는 쿨타임이 끝날 때마다 다음 몬스터를 골라 날아가 직접 타격하고,
// 적의 뒤로 지나간 뒤 둥글게 돌아 플레이어에게 돌아와, 쿨타임 동안 플레이어 주위를 원으로 돈다.
// 몸체는 언제나 충돌 판정이 있어 쿨타임 중에도 부딪친 적에게 대미지를 준다.
// 날아갈 때는 점점 빨라지고, 타격한 뒤에는 점점 느려진다. 이동 방향을 가리키는 화살촉 모양에 짧은 꼬리가 붙는다.
[CreateAssetMenu(fileName = "SupportData", menuName = "ProjectP/Skill/Support Data")]
public class SupportData : ScriptableObject
{
    [Tooltip("재사용 대기 시간(초). 크리쳐마다 따로 흐르며, 몬스터를 타격한 순간부터 흐릅니다. 끝나면 다음 몬스터를 타겟팅합니다.")]
    [Min(0.05f)]
    [SerializeField] private float cooldown = 10f;

    [Tooltip("크리쳐 최고 속도(유닛/초). 몬스터에게 날아갈 때 원을 돌던 속도에서 이 속도까지 빨라집니다.")]
    [Min(0.01f)]
    [SerializeField] private float moveSpeed = 5f;

    [Tooltip("기본 크리쳐 수. 스킬 점수 보너스로 늘어납니다.")]
    [Min(1)]
    [SerializeField] private int creatureCount = 1;

    [Tooltip("기본 공격력. 가방 블록의 공격력과 대미지 증가가 더해져, 크리쳐가 부딪친 적에게 대미지를 줍니다.")]
    [Min(0)]
    [SerializeField] private int attack = 10;

    [Tooltip("지원 대미지 계수. 대미지 = (공격력 + 속성 공격력) × 이 값 × (1 + 대미지 증가%). 속성 효과(폭발, 감전, 독 등)에는 적용되지 않습니다.")]
    [Min(0f)]
    [SerializeField] private float damageCoefficient = 0.8f;

    [Header("스킬 점수 보너스 (10점마다 차례로)")]
    [Tooltip("공격력 증가 보너스 한 번의 수치. 스킬 타격에만 더하고 속성 효과에는 더하지 않습니다.")]
    [Min(0)]
    [SerializeField] private int bonusAttack = 10;

    [Tooltip("쿨타임 감소 보너스 한 번의 수치(%). 곱 적용합니다.")]
    [Range(0f, 100f)]
    [SerializeField] private float bonusCooldownPercent = 5f;

    [Tooltip("50점마다 늘어나는 크리쳐 수")]
    [Min(0)]
    [SerializeField] private int bonusCreatureCount = 1;

    [Header("임시값 (문서에 수치 없음)")]
    [Tooltip("크리쳐 크기(유닛). 화살촉 모양의 뾰족한 끝에서 뒤쪽 꼭짓점까지의 길이입니다.")]
    [Min(0.01f)]
    [SerializeField] private float creatureSize = 0.4f;

    [Tooltip("몬스터에게 날아갈 때 빨라지는 정도(유닛/초²)")]
    [Min(0.01f)]
    [SerializeField] private float dashAcceleration = 8f;

    [Tooltip("타격한 뒤 원을 도는 속도까지 느려지는 정도(유닛/초²)")]
    [Min(0.01f)]
    [SerializeField] private float returnDeceleration = 3f;

    [Tooltip("타격하고 적을 지나간 뒤 플레이어 쪽으로 둥글게 돌아올 때의 회전 반지름(유닛). 클수록 크게 돕니다.")]
    [Min(0.05f)]
    [SerializeField] private float turnRadius = 0.5f;

    [Header("플레이어 주위 회전 (쿨타임 중, 적이 없을 때)")]
    [Tooltip("플레이어 중심에서 크리쳐가 도는 원까지의 반지름(유닛). 플레이어 크기는 1이고, 옛 광역 지대(지름 2)보다 바깥을 돌도록 2로 두었습니다.")]
    [Min(0.05f)]
    [SerializeField] private float orbitRadius = 2f;

    [Tooltip("원을 도는 속도(유닛/초). 가장 느린 속도이며, 몬스터에게 날아가기 시작할 때도 이 속도에서 출발합니다. 반시계 방향으로 돕니다.")]
    [Min(0.01f)]
    [SerializeField] private float orbitSpeed = 1.5f;

    [Header("꼬리 (TrailRenderer)")]
    [Tooltip("꼬리가 남는 시간(초). 꼬리 길이는 속도 × 이 시간이라, 빠르면 길게 늘어지고 느리면 짧아집니다. " +
             "0.15초면 최고 속도 5에서 0.75, 원을 도는 속도 1.5에서 약 0.23 유닛입니다.")]
    [Min(0f)]
    [SerializeField] private float tailTime = 0.15f;

    [Tooltip("꼬리 시작 부분의 불투명도. 크리쳐 모양이 뚜렷하게 보이도록 속성 색을 옅게 쓰며, 꼬리 끝으로 갈수록 투명해집니다.")]
    [Range(0f, 1f)]
    [SerializeField] private float tailAlpha = 0.4f;

    public float Cooldown => cooldown;
    public float MoveSpeed => moveSpeed;
    public int CreatureCount => creatureCount;
    public int Attack => attack;
    public float DamageCoefficient => damageCoefficient;
    public int BonusAttack => bonusAttack;
    public float BonusCooldownPercent => bonusCooldownPercent;
    public int BonusCreatureCount => bonusCreatureCount;
    public float CreatureSize => creatureSize;
    public float DashAcceleration => dashAcceleration;
    public float ReturnDeceleration => returnDeceleration;
    public float TurnRadius => turnRadius;
    public float OrbitRadius => orbitRadius;
    public float OrbitSpeed => orbitSpeed;
    public float TailTime => tailTime;
    public float TailAlpha => tailAlpha;
}
