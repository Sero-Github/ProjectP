using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.Serialization;

// 가방에 배치된 탄환, 파동 스킬 블록의 (스킬, 속성)마다 따로 공격한다. ⚔️ 스킬 문서 3-1, 3-2와 2026-12-06 회의록 1-1을 따른다.
// 탄환은 적에게 탄환을 쏘고, 파동은 플레이어 위치에서 빈 고리를 퍼뜨린다(화면에 적이 있을 때만).
// 같은 스킬의 다른 속성끼리는 쿨타임의 10% 간격을 두고 나간다(SkillFireSpacing). 탄환과 파동은 서로 간격을 재지 않는다.
// 공격 스킬 블록(지원 포함)이 하나도 없으면 무속성 탄환만 쏘고, 하나라도 배치되면 무속성 탄환은 멈춘다.
// 무속성 탄환은 basicData, 속성 탄환은 elementData, 파동은 waveData의 수치를 쓴다. 지원은 SupportShooter가 맡는다.
public class BulletShooter : MonoBehaviour
{
    // (스킬, 속성) 하나의 발사 상태. 쿨타임은 lane마다 따로 흐른다. 무속성 탄환은 (Bullet, None)이다.
    private class Lane
    {
        public Lane(SkillType skill, Element element)
        {
            Skill = skill;
            Element = element;
        }

        public SkillType Skill { get; }
        public Element Element { get; }
        // 같은 스킬, 같은 속성 블록의 스킬 점수 합계. 무속성은 0이다.
        public int Score { get; set; }
        // 같은 스킬, 같은 속성 블록들의 우선순위별 점수 합계가 가장 높은 타격 우선순위. 무속성은 기본 값인 근거리다.
        // 파동은 적을 조준하지 않으므로 쓰지 않는다.
        public TargetPriority Priority { get; set; } = TargetPriority.Nearest;
        public float CooldownTimer { get; set; }
    }

    // 조준할 적 후보와 정렬 기준. 정렬 중에 바뀌지 않으므로 모을 때 한 번만 계산한다.
    // 정렬 비교 델리게이트를 하나만 두기 위해 이번 조준의 타격 우선순위도 후보마다 같이 넣는다.
    private readonly struct TargetCandidate
    {
        public TargetCandidate(Enemy enemy, bool targeted, float sqrDistance, int maxHp, TargetPriority priority)
        {
            Enemy = enemy;
            Targeted = targeted;
            SqrDistance = sqrDistance;
            MaxHp = maxHp;
            Priority = priority;
        }

        public Enemy Enemy { get; }
        // 이번 프레임에 다른 lane이 이미 조준한 적이면 true.
        public bool Targeted { get; }
        public float SqrDistance { get; }
        public int MaxHp { get; }
        public TargetPriority Priority { get; }
    }

    // 메서드 그룹을 Sort에 바로 넘기면 호출마다 델리게이트가 할당되므로 한 번만 만들어 둔다.
    private static readonly System.Comparison<TargetCandidate> CandidateComparison = CompareCandidates;

    // 쿨타임 감소 상한선이 정해지기 전까지, 매 프레임 발사되지 않도록 최소 쿨타임만 둡니다.
    private const float MinCooldown = 0.05f;

    // 탄환 스킬 점수 보너스(📊 스탯 4-1). 10점마다 [속성 공격력 +10 → 쿨타임 감소 5% → 탄환 개수 +1]을 반복합니다.
    private const int BulletBonusElementAttack = 10;
    private const float BulletBonusCooldownMultiplier = 0.95f;
    private const int BulletBonusProjectileCount = 1;

    // 파동 스킬 점수 보너스(📊 스탯 4-2). 10점마다 [속성 공격력 +5 → 쿨타임 감소 5% → 지속 시간, 범위 +5%]를 반복합니다.
    private const int WaveBonusElementAttack = 5;
    private const float WaveBonusCooldownMultiplier = 0.95f;
    private const int WaveBonusDurationPercent = 5;
    private const int WaveBonusRangePercent = 5;

    [Tooltip("무속성 탄환. 공격 스킬 블록이 없을 때만 쏩니다.")]
    [FormerlySerializedAs("data")]
    [SerializeField] private BulletData basicData;
    [Tooltip("속성 탄환. 탄환 스킬 블록의 속성마다 쏩니다.")]
    [SerializeField] private BulletData elementData;
    [Tooltip("파동. 파동 스킬 블록의 속성마다 플레이어 위치에서 퍼뜨립니다.")]
    [FormerlySerializedAs("areaData")]
    [SerializeField] private WaveData waveData;
    [SerializeField] private Bullet bulletPrefab;
    [SerializeField] private Transform bulletParent;
    [SerializeField] private Camera targetCamera;

    private readonly List<Enemy> targets = new List<Enemy>();
    private readonly List<TargetCandidate> candidates = new List<TargetCandidate>();
    // 이번 프레임에 다른 lane이 이미 조준한 적. 같은 프레임에 쏘는 lane끼리는 가능하면 다른 적을 노린다.
    private readonly HashSet<Enemy> targetedThisFrame = new HashSet<Enemy>();
    // 공격 스킬 블록이 없으면 무속성 lane 하나만 있다.
    private readonly List<Lane> lanes = new List<Lane> { new Lane(SkillType.Bullet, Element.None) };
    // 같은 스킬의 다른 속성끼리 쿨타임의 10% 간격을 둔다. 탄환과 파동은 서로 간격을 재지 않는다.
    private readonly SkillFireSpacing bulletSpacing = new SkillFireSpacing();
    private readonly SkillFireSpacing waveSpacing = new SkillFireSpacing();
    // 화면 밖으로 나가거나 관통을 다 쓴 탄환은 비활성화되어 여기로 돌아오고, 다음 발사 때 재사용된다.
    private ObjectPool<Bullet> pool;

    private void Awake()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        pool = CreatePool();

        // 데이터가 빠진 lane은 조용히 쏘지 않으므로, 어떤 탄환이 빠졌는지 시작할 때 알린다.
        if (basicData == null)
        {
            Debug.LogWarning($"{name}: 무속성 탄환 데이터(basicData)가 연결되지 않아 무속성 탄환을 쏘지 않습니다.", this);
        }

        if (elementData == null)
        {
            Debug.LogWarning($"{name}: 속성 탄환 데이터(elementData)가 연결되지 않아 속성 탄환을 쏘지 않습니다.", this);
        }

        if (waveData == null)
        {
            Debug.LogWarning($"{name}: 파동 데이터(waveData)가 연결되지 않아 파동을 만들지 않습니다.", this);
        }
    }

    private void Start()
    {
        // 구독 전에 SkillManager가 이미 상태를 만든 경우를 반영합니다.
        if (SkillManager.Instance != null)
        {
            RebuildLanes(SkillManager.Instance);
        }
    }

    private void OnEnable()
    {
        SkillManager.Changed += RebuildLanes;
    }

    private void OnDisable()
    {
        SkillManager.Changed -= RebuildLanes;
    }

    // 비활성화된 탄환이 있으면 꺼내 쓰고, 없을 때만 새로 만든다.
    // 위치를 옮긴 뒤 켜야 이전 위치에서 보간되지 않으므로, 꺼내고 돌려줄 때 켜고 끄는 것은 Fire와 Bullet이 맡는다.
    private ObjectPool<Bullet> CreatePool()
    {
        ObjectPool<Bullet> bulletPool = null;
        bulletPool = new ObjectPool<Bullet>(
            createFunc: () =>
            {
                Bullet bullet = Instantiate(bulletPrefab, bulletParent);
                bullet.gameObject.SetActive(false);
                bullet.SetPool(bulletPool);
                return bullet;
            },
            actionOnDestroy: bullet =>
            {
                if (bullet != null)
                {
                    Destroy(bullet.gameObject);
                }
            },
            // Bullet이 사라질 때 한 번만 돌려주므로 중복 반환 검사(매번 풀 전체 탐색)는 끈다.
            collectionCheck: false);
        return bulletPool;
    }

    // 배치된 탄환, 파동 블록의 (스킬, 속성)마다 lane을 둔다. 이미 있던 lane은 남은 쿨타임을 유지한다.
    private void RebuildLanes(SkillManager skillManager)
    {
        var previous = new List<Lane>(lanes);
        lanes.Clear();

        // SkillManager.Skills는 (스킬, 속성)마다 하나씩이므로 같은 lane이 두 번 생기지 않는다.
        foreach (SkillManager.SkillState state in skillManager.Skills)
        {
            if (state.Skill != SkillType.Bullet && state.Skill != SkillType.Wave)
            {
                continue;
            }

            Lane lane = previous.Find(l => l.Skill == state.Skill && l.Element == state.Element)
                ?? new Lane(state.Skill, state.Element);
            lane.Score = state.Score;
            lane.Priority = state.TargetPriority;
            lanes.Add(lane);
        }

        // 지원을 포함해 공격 스킬 블록이 하나도 없으면 무속성 탄환을 쏜다.
        if (skillManager.Skills.Count == 0)
        {
            lanes.Add(previous.Find(l => l.Element == Element.None) ?? new Lane(SkillType.Bullet, Element.None));
        }
    }

    private void Update()
    {
        if (targetCamera == null)
        {
            return;
        }

        targetedThisFrame.Clear();
        foreach (Lane lane in lanes)
        {
            UpdateLane(lane);
        }
    }

    private void UpdateLane(Lane lane)
    {
        // 파동은 탄환을 쓰지 않으므로 탄환 프리팹이 없어도 만든다.
        if (lane.Skill == SkillType.Bullet && bulletPrefab == null)
        {
            return;
        }

        if (!TryGetBaseCooldown(lane, out float baseCooldown))
        {
            return;
        }

        lane.CooldownTimer -= Time.deltaTime;
        if (lane.CooldownTimer > 0f)
        {
            return;
        }

        var skillScore = new SkillScore(lane.Score);
        bool isWave = lane.Skill == SkillType.Wave;

        // 대미지와 쿨타임은 발사 순간의 블록 스탯으로 정해 탄환에 넘기므로, 날아가는 중에 블록이 바뀌어도 영향받지 않습니다.
        BlockStatTotals blockStats = SkillManager.Instance != null ? SkillManager.Instance.Stats : BlockStatTotals.Empty;
        float cooldownMultiplier = Mathf.Pow(isWave ? WaveBonusCooldownMultiplier : BulletBonusCooldownMultiplier, skillScore.CooldownBonusCount);
        float cooldown = Mathf.Max(MinCooldown, blockStats.ApplyCooldown(baseCooldown) * cooldownMultiplier);

        // 같은 스킬의 다른 속성이 방금 나갔으면 쿨타임의 10%가 지날 때까지 기다립니다(⚔️ 스킬 문서 3장).
        SkillFireSpacing spacing = isWave ? waveSpacing : bulletSpacing;
        float wait = spacing.GetWait(lane.Element, cooldown);
        if (wait > 0f)
        {
            lane.CooldownTimer = wait;
            return;
        }

        // 파동은 적을 조준하지 않으므로, 화면 안에 적이 한 마리라도 있는지만 확인한다.
        int projectileCount = isWave
            ? 1
            : GetBulletData(lane).ProjectileCount + BulletBonusProjectileCount * skillScore.SkillBonusCount;
        CollectTargets(projectileCount, lane.Priority);
        if (targets.Count == 0)
        {
            // 화면에 적이 없으면 쿨타임은 흐르지 않고, 적이 들어오는 즉시 발사(파동은 생성)합니다.
            lane.CooldownTimer = 0f;
            return;
        }

        if (isWave)
        {
            SpawnWave(lane, skillScore, blockStats);
        }
        else
        {
            FireBullets(lane, skillScore, blockStats);
        }

        spacing.Record(lane.Element);
        lane.CooldownTimer = cooldown;
    }

    // lane이 쓸 데이터가 연결되어 있으면 그 기본 쿨타임을 돌려준다.
    private bool TryGetBaseCooldown(Lane lane, out float cooldown)
    {
        if (lane.Skill == SkillType.Wave)
        {
            cooldown = waveData != null ? waveData.Cooldown : 0f;
            return waveData != null;
        }

        BulletData data = GetBulletData(lane);
        cooldown = data != null ? data.Cooldown : 0f;
        return data != null;
    }

    private BulletData GetBulletData(Lane lane)
    {
        return lane.Element == Element.None ? basicData : elementData;
    }

    // 속성 효과는 대미지 증가가 적용되지 않은 속성 공격력과 블록 점수(스킬 점수)로 계산하므로 타격 대미지와 함께 넘깁니다.
    private static ElementHit CreateHit(Lane lane, BlockStatTotals blockStats, int baseAttack, float damageCoefficient, int bonusElementAttack)
    {
        int elementAttack = blockStats.GetElementAttack(lane.Element) + bonusElementAttack;
        return new ElementHit(blockStats.ApplyDamage(baseAttack, elementAttack, damageCoefficient), lane.Element, elementAttack, lane.Score, lane.Skill);
    }

    private void FireBullets(Lane lane, SkillScore skillScore, BlockStatTotals blockStats)
    {
        BulletData data = GetBulletData(lane);
        ElementHit hit = CreateHit(lane, blockStats, data.Attack, data.DamageCoefficient,
            skillScore.score + BulletBonusElementAttack * skillScore.ElementAttackBonusCount);

        foreach (Enemy target in targets)
        {
            Bullet bullet = Spawn(target, out Vector2 direction);
            bullet.Launch(direction, data.MoveSpeed, data.Pierce, hit, targetCamera);
            targetedThisFrame.Add(target);
        }
    }

    // 플레이어 위치를 중심으로 파동을 하나 만든다. 특정 적을 조준하지 않으므로 다른 lane의 조준 대상에 넣지 않는다.
    // 파동의 최대 지름과 커지는 시간은 생성 순간의 범위, 지속 시간 증가 스탯과 스킬 점수 보너스로 정합니다.
    private void SpawnWave(Lane lane, SkillScore skillScore, BlockStatTotals blockStats)
    {
        ElementHit hit = CreateHit(lane, blockStats, waveData.Attack, waveData.DamageCoefficient,
            skillScore.score + WaveBonusElementAttack * skillScore.ElementAttackBonusCount);
        float radius = blockStats.ApplyRange(waveData.WaveDiameter * 0.5f, WaveBonusRangePercent * skillScore.SkillBonusCount);
        float duration = blockStats.ApplyDuration(waveData.WaveDuration, WaveBonusDurationPercent * skillScore.SkillBonusCount);

        WaveSystem.Spawn(transform.position, radius, duration, waveData.RingWidth, hit);
    }

    // 화면 안의 적 중 타격 우선순위(⚔️ 스킬 문서 4장)에 맞는 순으로 최대 count마리를 중복 없이 고릅니다.
    // 이번 프레임에 다른 lane이 이미 조준한 적은 뒤로 미뤄, 적이 충분하면 서로 다른 적을 노리고 모자라면 겹쳐 노립니다.
    // 정렬 기준(조준 여부, 거리, 최대 HP)은 후보마다 한 번만 계산해 두고, 비교할 때마다 transform.position과 HashSet을 읽지 않습니다.
    private void CollectTargets(int count, TargetPriority priority)
    {
        targets.Clear();
        candidates.Clear();

        Vector2 origin = transform.position;
        // 인터페이스 foreach는 열거자 박싱으로 매번 GC 할당이 생기므로 인덱스로 순회한다.
        IReadOnlyList<Enemy> enemies = Enemy.Actives;
        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy enemy = enemies[i];
            Vector3 position = enemy.transform.position;
            if (IsOnScreen(position))
            {
                candidates.Add(new TargetCandidate(enemy, targetedThisFrame.Contains(enemy), ((Vector2)position - origin).sqrMagnitude, enemy.MaxHp, priority));
            }
        }

        candidates.Sort(CandidateComparison);

        int taken = Mathf.Min(count, candidates.Count);
        for (int i = 0; i < taken; i++)
        {
            targets.Add(candidates[i].Enemy);
        }

        candidates.Clear();
    }

    // 조준하지 않은 적이 먼저, 같으면 타격 우선순위에 맞는 적이 먼저다. 한 번의 정렬에서 후보의 우선순위는 모두 같다.
    private static int CompareCandidates(TargetCandidate a, TargetCandidate b)
    {
        if (a.Targeted != b.Targeted)
        {
            return a.Targeted ? 1 : -1;
        }

        return TargetPriorityRules.Compare(a.Priority, a.SqrDistance, a.MaxHp, b.SqrDistance, b.MaxHp);
    }

    private bool IsOnScreen(Vector3 position)
    {
        Vector3 viewport = targetCamera.WorldToViewportPoint(position);
        return viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
    }

    // 풀에서 탄환을 꺼내 플레이어 위치에 켜고, target을 향하는 방향을 돌려줍니다.
    private Bullet Spawn(Enemy target, out Vector2 direction)
    {
        Vector2 origin = transform.position;
        direction = ((Vector2)target.transform.position - origin).normalized;
        if (direction == Vector2.zero)
        {
            direction = Vector2.right;
        }

        // 회전은 Launch에서 발사 방향으로 맞춘다.
        Bullet bullet = pool.Get();
        bullet.transform.SetPositionAndRotation(origin, Quaternion.identity);
        bullet.gameObject.SetActive(true);
        return bullet;
    }
}
