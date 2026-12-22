using UnityEngine;
using UnityEngine.Serialization;

// 파동 수치. ⚔️ 스킬 문서 3-2(파동)와 2026-12-18 회의록 1-2를 따른다.
// 쿨타임마다 플레이어 위치에서 점으로 시작하는 빈 고리가 지름까지 커지며, 고리가 지나가는 몬스터에게 한 번씩 대미지를 준다.
// 고리는 커지는 동안 함께 연해져, 지름에 닿는 순간 사라진다.
[CreateAssetMenu(fileName = "WaveData", menuName = "ProjectP/Skill/Wave Data")]
public class WaveData : ScriptableObject
{
    [Tooltip("재사용 대기 시간(초). 파동이 생성된 시점부터 흐릅니다.")]
    [Min(0.05f)]
    [SerializeField] private float cooldown = 8f;

    [Tooltip("파동이 점에서 지름까지 커지는 시간(초). 커지는 동안 고리가 연해져 이 시간이 끝나면 사라집니다.")]
    [Min(0.05f)]
    [FormerlySerializedAs("zoneDuration")]
    [SerializeField] private float waveDuration = 1.5f;

    [Tooltip("파동의 최대 지름(유닛)")]
    [Min(0f)]
    [FormerlySerializedAs("zoneDiameter")]
    [SerializeField] private float waveDiameter = 5f;

    [Tooltip("고리 선의 두께(유닛). 보이는 두께이자 충돌 판정 두께입니다.")]
    [Min(0.01f)]
    [SerializeField] private float ringWidth = 0.05f;

    [Tooltip("기본 공격력. 가방 블록의 공격력과 대미지 증가가 더해져 고리에 닿은 적에게 대미지를 줍니다.")]
    [Min(0)]
    [SerializeField] private int attack = 10;

    [Tooltip("파동 대미지 계수. 대미지 = (공격력 + 속성 공격력) × 이 값 × (1 + 대미지 증가%). 속성 효과(폭발, 감전, 독 등)에는 적용되지 않습니다.")]
    [Min(0f)]
    [SerializeField] private float damageCoefficient = 0.8f;

    [Header("스킬 점수 보너스 (10점마다 차례로)")]
    [Tooltip("공격력 증가 보너스 한 번의 수치. 스킬 타격에만 더하고 속성 효과에는 더하지 않습니다.")]
    [Min(0)]
    [SerializeField] private int bonusAttack = 5;

    [Tooltip("쿨타임 감소 보너스 한 번의 수치(%). 곱 적용합니다.")]
    [Range(0f, 100f)]
    [SerializeField] private float bonusCooldownPercent = 5f;

    [Tooltip("지속 시간 증가 보너스 한 번의 수치(%)")]
    [Min(0)]
    [SerializeField] private int bonusDurationPercent = 5;

    [Tooltip("범위 증가 보너스 한 번의 수치(%). 지속 시간 증가와 함께 얻습니다.")]
    [Min(0)]
    [SerializeField] private int bonusRangePercent = 5;

    public float Cooldown => cooldown;
    public float WaveDuration => waveDuration;
    public float WaveDiameter => waveDiameter;
    public float RingWidth => ringWidth;
    public int Attack => attack;
    public float DamageCoefficient => damageCoefficient;
    public int BonusAttack => bonusAttack;
    public float BonusCooldownPercent => bonusCooldownPercent;
    public int BonusDurationPercent => bonusDurationPercent;
    public int BonusRangePercent => bonusRangePercent;
}
