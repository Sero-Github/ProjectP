using UnityEngine;

[CreateAssetMenu(fileName = "BulletData", menuName = "ProjectP/Skill/Bullet Data")]
public class BulletData : ScriptableObject
{
    [Tooltip("재사용 대기 시간(초). 탄환이 사출된 시점부터 흐릅니다.")]
    [Min(0.05f)]
    [SerializeField] private float cooldown = 1f;

    [Tooltip("탄환 이동 속도(유닛/초)")]
    [Min(0f)]
    [SerializeField] private float moveSpeed = 8f;

    [Tooltip("동시 발사 개수. 가까운 적부터 중복 없이 한 발씩 타게팅합니다.")]
    [Min(1)]
    [SerializeField] private int projectileCount = 1;

    [Tooltip("관통력. N이면 N마리의 적을 관통하고, N+1번째 적에 맞으면 소멸합니다.")]
    [Min(0)]
    [SerializeField] private int pierce = 0;

    [Tooltip("기본 공격력. 가방 블록의 공격력과 대미지 증가가 더해져 적중한 적에게 대미지를 줍니다.")]
    [Min(0)]
    [SerializeField] private int attack = 10;

    [Tooltip("탄환 대미지 계수. 대미지 = (공격력 + 속성 공격력) × 이 값 × (1 + 대미지 증가%). 속성 효과(폭발, 감전, 독 등)에는 적용되지 않습니다.")]
    [Min(0f)]
    [SerializeField] private float damageCoefficient = 1f;

    [Header("스킬 점수 보너스 (10점마다 차례로)")]
    [Tooltip("공격력 증가 보너스 한 번의 수치. 스킬 타격에만 더하고 속성 효과에는 더하지 않습니다.")]
    [Min(0)]
    [SerializeField] private int bonusAttack = 10;

    [Tooltip("쿨타임 감소 보너스 한 번의 수치(%). 곱 적용합니다.")]
    [Range(0f, 100f)]
    [SerializeField] private float bonusCooldownPercent = 5f;

    [Tooltip("50점마다 늘어나는 동시 발사 개수")]
    [Min(0)]
    [SerializeField] private int bonusProjectileCount = 1;

    public float Cooldown => cooldown;
    public float MoveSpeed => moveSpeed;
    public int ProjectileCount => projectileCount;
    public int Pierce => pierce;
    public int Attack => attack;
    public float DamageCoefficient => damageCoefficient;
    public int BonusAttack => bonusAttack;
    public float BonusCooldownPercent => bonusCooldownPercent;
    public int BonusProjectileCount => bonusProjectileCount;
}