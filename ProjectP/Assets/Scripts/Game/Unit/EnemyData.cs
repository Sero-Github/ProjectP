using UnityEngine;

// 몬스터 유형(원형, 삼각형, 사각형, 오각형)별 스탯. 수식은 👿 몬스터 문서를 따른다.
// 스탯 = 고정 값 + 배율 * 레벨 (소수점 이하 버림)
// 레벨 = (스테이지 - 1) * 스테이지당 라운드 수 + 라운드
[CreateAssetMenu(fileName = "EnemyData", menuName = "ProjectP/Battle/Enemy Data")]
public class EnemyData : ScriptableObject
{
    [Header("체력")]
    [Tooltip("고정 HP")]
    [Min(0f)]
    [SerializeField] private float baseHp = 1f;

    [Tooltip("HP 배율. 레벨마다 이 값만큼 체력이 늘어납니다.")]
    [Min(0f)]
    [SerializeField] private float hpMultiplier = 1f;

    [Header("공격력")]
    [Tooltip("고정 공격력")]
    [Min(0f)]
    [SerializeField] private float baseAttack = 1f;

    [Tooltip("공격력 배율. 레벨마다 이 값만큼 공격력이 늘어납니다.")]
    [Min(0f)]
    [SerializeField] private float attackMultiplier = 1f;

    [Header("방어력")]
    [Tooltip("고정 방어력")]
    [Min(0f)]
    [SerializeField] private float baseDefense = 0f;

    [Tooltip("방어력 배율. 레벨마다 이 값만큼 방어력이 늘어납니다.")]
    [Min(0f)]
    [SerializeField] private float defenseMultiplier = 0f;

    [Header("속도")]
    [Tooltip("이동 속도(유닛/초)")]
    [Min(0f)]
    [SerializeField] private float moveSpeed = 1f;

    [Tooltip("근접 공격 쿨타임(초). 플레이어와 닿아 있는 동안 이 간격으로 대미지를 줍니다.")]
    [Min(0.05f)]
    [SerializeField] private float contactInterval = 1f;

    [Header("외형")]
    [Tooltip("한 바퀴 회전하는 데 걸리는 시간(초). 그림만 돌고 충돌 판정은 돌지 않습니다. 0이면 회전하지 않습니다.")]
    [Min(0f)]
    [SerializeField] private float rotationPeriod = 2f;

    [Header("액티브 블록 드롭")]
    [Tooltip("보스 라운드에서 처치했을 때 액티브 블록을 드롭할 확률(0~1). 그 스테이지 보스를 처음 처치한 뒤부터 적용합니다. 🧱 블록 4-2")]
    [Range(0f, 1f)]
    [SerializeField] private float activeBlockDropChance;

    [Header("이동 방식")]
    [Tooltip("직선: 플레이어를 향해 곧게 이동합니다. 대각선: 직선으로 오다가 주기마다 비스듬히 일정 거리를 이동합니다(삼각형).")]
    [SerializeField] private EnemyMovement movement = EnemyMovement.Straight;

    [Tooltip("대각선 이동 주기(초). 대각선 이동이 끝난 뒤 직선으로 이만큼 이동하면 다시 대각선으로 갑니다.")]
    [Min(0.1f)]
    [SerializeField] private float coolMovement = 5f;

    [Tooltip("한 번의 대각선 이동 거리(유닛)")]
    [Min(0f)]
    [SerializeField] private float distanceMovement = 2f;

    [Tooltip("대각선 이동 속도 배율. 회피 이동이라 평소 이동 속도(범위 버프, 속성 둔화 적용)에 이 값을 곱해 더 빠르게 움직입니다.")]
    [Min(0f)]
    [SerializeField] private float diagonalSpeedMultiplier = 3f;

    [Tooltip("대각선 각도의 최솟값(도). 플레이어를 향하는 방향에서 왼쪽 또는 오른쪽으로 이 범위 안의 랜덤 각도만큼 꺾습니다.")]
    [Range(0f, 90f)]
    [SerializeField] private float minDiagonalAngle = 30f;

    [Tooltip("대각선 각도의 최댓값(도)")]
    [Range(0f, 90f)]
    [SerializeField] private float maxDiagonalAngle = 60f;

    [Header("범위 버프 (사각형)")]
    [Tooltip("켜면 소환될 때 이동 속도 버프와 방어력 버프 중 하나를 랜덤으로 가지고, 주변 몬스터에게 겁니다.")]
    [SerializeField] private bool providesBuff;

    [Tooltip("버프 반경(유닛). 이 몬스터의 중심에서 다른 몬스터의 중심까지의 거리로 판정합니다.")]
    [Min(0f)]
    [SerializeField] private float buffDistance = 2f;

    [Tooltip("이동 속도 버프 배율")]
    [Min(0f)]
    [SerializeField] private float buffMoveSpeedMultiplier = 1.5f;

    [Tooltip("방어력 버프 배율")]
    [Min(0f)]
    [SerializeField] private float buffDefenceMultiplier = 1.2f;

    public float MoveSpeed => moveSpeed;
    public float ContactInterval => contactInterval;
    public float RotationPeriod => rotationPeriod;
    public float ActiveBlockDropChance => activeBlockDropChance;
    public EnemyMovement Movement => movement;
    public float CoolMovement => coolMovement;
    public float DistanceMovement => distanceMovement;
    public float DiagonalSpeedMultiplier => diagonalSpeedMultiplier;
    public float MinDiagonalAngle => Mathf.Min(minDiagonalAngle, maxDiagonalAngle);
    public float MaxDiagonalAngle => Mathf.Max(minDiagonalAngle, maxDiagonalAngle);
    public bool ProvidesBuff => providesBuff;
    public float BuffDistance => buffDistance;
    public float BuffMoveSpeedMultiplier => buffMoveSpeedMultiplier;
    public float BuffDefenceMultiplier => buffDefenceMultiplier;

    public UnitStats CreateStats(int level)
    {
        return new UnitStats(Evaluate(baseHp, hpMultiplier, level), Evaluate(baseDefense, defenseMultiplier, level));
    }

    public int GetAttack(int level)
    {
        return Evaluate(baseAttack, attackMultiplier, level);
    }

    // 소수점 이하는 버린다. 2.1 * 10이 20.999...로 계산되어 20이 되지 않도록 작은 오차를 더한다.
    private static int Evaluate(float baseValue, float multiplier, int level)
    {
        return Mathf.FloorToInt(baseValue + multiplier * level + 0.0001f);
    }
}
