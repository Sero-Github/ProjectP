using System.Collections.Generic;
using UnityEngine;

// 가방에 배치된 지원 스킬 블록의 속성마다 지원 크리쳐를 거느린다. ⚔️ 스킬 문서 3-4와 2026-12-06 회의록 1-2를 따르며 플레이어 오브젝트에 붙인다.
// 크리쳐는 각자 쿨타임을 가지고, 쿨타임이 끝날 때마다 다음 몬스터를 골라 출격시킨다.
// 타격한 크리쳐는 쿨타임 동안 플레이어에게 돌아와 플레이어 주위를 돌고, 적이 없을 때도 그렇게 기다린다.
// 타겟은 같은 속성 지원 블록들의 우선순위별 점수 합계가 가장 높은 타격 우선순위(SkillState.TargetPriority)로 고르되,
// 거리는 근거리·위협 우선(동점 처리)은 크리쳐의 지금 위치에서, 원거리는 플레이어 위치에서 잰다(GetOrigin). 한 속성의 크리쳐는 모두 같은 우선순위를 쓴다.
// 쿨타임은 출격하는 순간의, 타격은 부딪치는 순간의 블록 스탯으로 정한다. 다른 속성의 크리쳐끼리는 쿨타임의 10% 간격을 두고 출격한다(SkillFireSpacing).
// 여러 속성이 출격을 기다리면 가장 오래 기다린 속성부터 나간다.
// 플레이어가 죽으면(게임 오버) 크리쳐도 터지며 사라지고, 다음 라운드 시작 때 플레이어가 되살아나면(Player.Revived) 다시 나타난다.
// 크리쳐는 프리팹 없이 코드로 만들고, 블록이 빠져 남는 크리쳐는 비활성화해 두었다가 다시 쓴다.
public class SupportShooter : MonoBehaviour
{
    // 속성 하나의 지원 상태.
    private class Lane
    {
        public Lane(Element element)
        {
            Element = element;
        }

        public Element Element { get; }
        // 지원 블록의 점수 합계(속성이 달라도 공유). 점수 보너스를 정한다.
        public int SkillScore { get; set; }
        // 같은 속성 스킬 블록의 점수 합계(스킬이 달라도 공유). 속성 공격력과 속성 효과에 쓴다.
        public int ElementScore { get; set; }
        // 같은 속성 지원 블록들의 우선순위별 점수 합계가 가장 높은 타격 우선순위.
        public TargetPriority Priority { get; set; } = TargetPriority.Nearest;
        public List<SupportCreature> Creatures { get; } = new List<SupportCreature>();
        // 출격할 수 있는 크리쳐가 기다리기 시작한 시각(Time.time). 기다리는 크리쳐가 없으면 음수다.
        public float WaitingSince { get; set; } = -1f;
    }

    // 데이터의 쿨타임을 아주 짧게 넣어도 매 프레임 출격하지 않도록 두는 최소 쿨타임. 쿨타임 감소 상한은 BlockStatTotals가 적용합니다.
    private const float MinCooldown = 0.05f;

    [SerializeField] private SupportData data;
    [SerializeField] private Camera targetCamera;

    [Tooltip("크리쳐를 그릴 Sorting Order. 몬스터(0)보다 위에 그립니다.")]
    [SerializeField] private int sortingOrder = 2;

    private readonly List<Lane> lanes = new List<Lane>();
    // 다른 속성의 지원 크리쳐끼리 쿨타임의 10% 간격을 두고 출격한다. 같은 속성 크리쳐끼리는 간격을 두지 않는다.
    private readonly SkillFireSpacing spacing = new SkillFireSpacing();
    private readonly Stack<SupportCreature> creaturePool = new Stack<SupportCreature>();
    // 플레이어가 죽어 다음 라운드를 기다리는 중. 이때 블록을 바꿔 새로 생긴 크리쳐도 나타나지 않는다.
    private bool playerDown;

    private void Awake()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (data == null)
        {
            Debug.LogWarning($"{name}: 지원 데이터(data)가 연결되지 않아 지원 크리쳐가 나오지 않습니다.", this);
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
        Player.Died += OnPlayerDied;
        Player.Revived += OnPlayerRevived;
    }

    private void OnDisable()
    {
        SkillManager.Changed -= RebuildLanes;
        Player.Died -= OnPlayerDied;
        Player.Revived -= OnPlayerRevived;
    }

    // 게임 오버: 플레이어, 몬스터와 함께 크리쳐도 터지며 사라진다(🏰 스테이지 5).
    private void OnPlayerDied()
    {
        playerDown = true;
        foreach (Lane lane in lanes)
        {
            foreach (SupportCreature creature in lane.Creatures)
            {
                creature.Explode();
            }
        }
    }

    // 플레이어가 되살아나면(다음 라운드 시작) 크리쳐도 플레이어 위치에서 다시 나타난다.
    private void OnPlayerRevived()
    {
        if (!playerDown)
        {
            return;
        }

        playerDown = false;
        foreach (Lane lane in lanes)
        {
            foreach (SupportCreature creature in lane.Creatures)
            {
                creature.Respawn();
            }
        }
    }

    // 배치된 지원 블록의 속성마다 lane을 두고, 점수에 맞는 수의 크리쳐를 유지한다.
    // 이미 있던 lane의 크리쳐는 쿨타임과 출격 상태를 그대로 이어간다.
    private void RebuildLanes(SkillManager skillManager)
    {
        if (data == null)
        {
            return;
        }

        var previous = new List<Lane>(lanes);
        lanes.Clear();

        foreach (SkillManager.SkillState state in skillManager.Skills)
        {
            if (state.Skill != SkillType.Support)
            {
                continue;
            }

            Lane lane = previous.Find(l => l.Element == state.Element) ?? new Lane(state.Element);
            previous.Remove(lane);
            lane.SkillScore = skillManager.GetSkillScore(SkillType.Support);
            lane.ElementScore = skillManager.GetElementBlockScore(state.Element);
            lane.Priority = state.TargetPriority;
            lanes.Add(lane);

            var skillScore = new SkillScore(SkillType.Support, lane.SkillScore);
            int count = data.CreatureCount + data.BonusCreatureCount * skillScore.SkillBonusCount;
            ResizeCreatures(lane, count);
        }

        // 블록이 빠진 속성의 크리쳐는 출격 중이어도 바로 거둔다.
        foreach (Lane removed in previous)
        {
            ResizeCreatures(removed, 0);
        }
    }

    private void ResizeCreatures(Lane lane, int count)
    {
        while (lane.Creatures.Count > count)
        {
            int last = lane.Creatures.Count - 1;
            SupportCreature creature = lane.Creatures[last];
            lane.Creatures.RemoveAt(last);
            creature.gameObject.SetActive(false);
            creaturePool.Push(creature);
        }

        Color color = BlockManager.Instance != null ? BlockManager.Instance.GetColorForCore((int)lane.Element) : Color.white;
        while (lane.Creatures.Count < count)
        {
            SupportCreature creature = creaturePool.Count > 0 ? creaturePool.Pop() : CreateCreature();
            creature.Initialize(data, color, sortingOrder);
            // 처음 생긴 크리쳐는 바로 출격할 수 있다.
            creature.CooldownTimer = 0f;
            creature.gameObject.SetActive(true);
            if (playerDown)
            {
                creature.Explode();
            }

            lane.Creatures.Add(creature);
        }
    }

    private SupportCreature CreateCreature()
    {
        var go = new GameObject(nameof(SupportCreature));
        go.SetActive(false);
        return go.AddComponent<SupportCreature>();
    }

    private void Update()
    {
        if (data == null || targetCamera == null)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        BlockStatTotals blockStats = SkillManager.Instance != null ? SkillManager.Instance.Stats : BlockStatTotals.Empty;
        LaunchLongestWaitingLane(blockStats);

        foreach (Lane lane in lanes)
        {
            var skillScore = new SkillScore(SkillType.Support, lane.SkillScore);
            // 크리쳐는 쿨타임과 관계없이 부딪친 적에게 대미지를 주므로, 타격은 매 프레임 지금 블록 스탯으로 정합니다.
            // 속성 효과는 속성 공격력, 대미지 증가, 속성 점수로 따로 계산하므로 타격 대미지와 함께 넘깁니다.
            int elementAttack = blockStats.GetElementAttack(lane.Element) + lane.ElementScore;
            int skillAttack = data.Attack + data.BonusAttack * skillScore.AttackBonusCount;
            var hit = new ElementHit(blockStats.ApplyDamage(skillAttack, elementAttack, data.DamageCoefficient), lane.Element, elementAttack,
                blockStats.Get(StatType.DamageIncrease), lane.ElementScore, SkillType.Support);

            for (int i = 0; i < lane.Creatures.Count; i++)
            {
                lane.Creatures[i].Tick(deltaTime, transform.position, hit);
            }
        }
    }

    // 쿨타임이 끝난 크리쳐가 있는 속성 가운데 가장 오래 기다린 속성을 출격시킨다. 같은 시각이면 속성 순서가 앞선 쪽이 먼저다.
    // 속성 순서대로 출격시키면 크리쳐가 많을 때 앞 속성이 간격을 계속 차지해 뒤 속성(회색 등)이 거의 나가지 못한다.
    // 같은 이유로, 방금 출격한 속성도 더 오래 기다린 다른 속성이 있으면 먼저 나가지 않는다.
    private void LaunchLongestWaitingLane(BlockStatTotals blockStats)
    {
        Lane next = null;
        foreach (Lane lane in lanes)
        {
            if (!HasReadyCreature(lane))
            {
                lane.WaitingSince = -1f;
                continue;
            }

            if (lane.WaitingSince < 0f)
            {
                lane.WaitingSince = Time.time;
            }

            if (next == null || lane.WaitingSince < next.WaitingSince)
            {
                next = lane;
            }
        }

        if (next == null)
        {
            return;
        }

        // 돌진 중 타격한 뒤의 쿨타임은 출격하는 순간의 블록 스탯으로 정합니다.
        var skillScore = new SkillScore(SkillType.Support, next.SkillScore);
        float cooldown = Mathf.Max(MinCooldown,
            blockStats.ApplyCooldown(data.Cooldown, Mathf.Pow(1f - data.BonusCooldownPercent * 0.01f, skillScore.CooldownBonusCount)));

        // 다른 속성의 지원 크리쳐가 방금 출격했으면 쿨타임의 10%가 지날 때까지 기다립니다(⚔️ 스킬 문서 3장).
        if (spacing.GetWait(next.Element, cooldown) > 0f)
        {
            return;
        }

        // 같은 속성끼리는 간격을 두지 않으므로, 기다리던 크리쳐가 모두 함께 출격합니다.
        foreach (SupportCreature creature in next.Creatures)
        {
            if (!creature.NeedsTarget)
            {
                continue;
            }

            Enemy target = FindTarget(next, next.Priority, GetOrigin(next.Priority, creature));
            if (target == null)
            {
                // 쏠 대상이 없으면 플레이어 주위를 돌며 기다리고, 적이 들어오는 즉시 출격합니다.
                return;
            }

            creature.Launch(transform.position, target, cooldown);
            spacing.Record(next.Element);
        }

        next.WaitingSince = -1f;
    }

    private static bool HasReadyCreature(Lane lane)
    {
        foreach (SupportCreature creature in lane.Creatures)
        {
            if (creature.NeedsTarget)
            {
                return true;
            }
        }

        return false;
    }

    // 타겟을 고를 때 거리를 재는 기준점.
    // 근거리·위협 우선(최대 HP가 같을 때)은 크리쳐 위치: 가까운 적을 쳐서 날아가는 거리를 줄인다.
    // 원거리는 플레이어 위치: 크리쳐 기준이면 원 위의 크리쳐에게 가장 먼 적이 뒤쪽 줄이 아닌 플레이어 반대편 적이 되기 때문이다.
    // 아직 나타나지 않은 크리쳐는 플레이어 위치에서 나타나므로 늘 플레이어에서 잰다.
    private Vector2 GetOrigin(TargetPriority priority, SupportCreature creature)
    {
        return priority == TargetPriority.Farthest || creature.IsHidden
            ? (Vector2)transform.position
            : (Vector2)creature.transform.position;
    }

    // 화면 안의 적 중 우선순위에 맞는 적. 거리는 origin(GetOrigin)에서 잰다.
    // 같은 lane의 다른 크리쳐가 돌진 중인 적은 다른 적이 없을 때만 고른다.
    private Enemy FindTarget(Lane lane, TargetPriority priority, Vector2 origin)
    {
        Enemy best = null;
        bool bestAvoided = true;
        float bestDistance = 0f;
        int bestMaxHp = 0;
        // 대상이 없으면 매 프레임 불리므로 인터페이스 foreach(열거자 박싱으로 GC 할당) 대신 인덱스로 순회한다.
        IReadOnlyList<Enemy> enemies = Enemy.Actives;
        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy enemy = enemies[i];
            if (enemy.IsDead)
            {
                continue;
            }

            Vector3 position = enemy.transform.position;
            if (!IsOnScreen(position))
            {
                continue;
            }

            bool avoided = IsTargeted(lane, enemy);
            float distance = ((Vector2)position - origin).sqrMagnitude;
            int maxHp = enemy.MaxHp;
            if (best == null || (bestAvoided && !avoided)
                || (bestAvoided == avoided && TargetPriorityRules.Compare(priority, distance, maxHp, bestDistance, bestMaxHp) < 0))
            {
                best = enemy;
                bestAvoided = avoided;
                bestDistance = distance;
                bestMaxHp = maxHp;
            }
        }

        return best;
    }

    private static bool IsTargeted(Lane lane, Enemy enemy)
    {
        foreach (SupportCreature creature in lane.Creatures)
        {
            if (creature.Target == enemy)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsOnScreen(Vector3 position)
    {
        Vector3 viewport = targetCamera.WorldToViewportPoint(position);
        return viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
    }
}
