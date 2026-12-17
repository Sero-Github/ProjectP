using System.Collections.Generic;
using UnityEngine;

// 가방에 배치된 지원 스킬 블록의 속성마다 지원 크리쳐를 거느린다. ⚔️ 스킬 문서 3-4와 2026-12-06 회의록 1-2를 따르며 플레이어 오브젝트에 붙인다.
// 크리쳐는 각자 쿨타임을 가지고, 쿨타임이 끝날 때마다 다음 몬스터를 골라 출격시킨다.
// 타격한 크리쳐는 쿨타임 동안 플레이어에게 돌아와 플레이어 주위를 돌고, 적이 없을 때도 그렇게 기다린다.
// 타겟은 블록의 타격 우선순위로 고르되, 거리는 플레이어가 아니라 크리쳐의 지금 위치에서 잰다.
// 쿨타임은 출격하는 순간의, 타격은 부딪치는 순간의 블록 스탯으로 정한다. 다른 속성의 크리쳐끼리는 쿨타임의 10% 간격을 두고 출격한다(SkillFireSpacing).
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
        // 같은 속성 지원 블록의 스킬 점수 합계.
        public int Score { get; set; }
        // 같은 속성 지원 블록들의 타격 우선순위(중복 없음). 여러 개면 크리쳐마다 번갈아 맡는다.
        public List<TargetPriority> Priorities { get; } = new List<TargetPriority>();
        public List<SupportCreature> Creatures { get; } = new List<SupportCreature>();

        public TargetPriority GetPriority(int creatureIndex)
        {
            return Priorities.Count > 0 ? Priorities[creatureIndex % Priorities.Count] : TargetPriority.Nearest;
        }
    }

    // 쿨타임 감소 상한선이 정해지기 전까지, 매 프레임 출격하지 않도록 최소 쿨타임만 둡니다.
    private const float MinCooldown = 0.05f;

    // 지원 스킬 점수 보너스(📊 스탯 4-4). 10점마다 [속성 공격력 +5 → 쿨타임 감소 5% → 크리쳐 +1]을 반복합니다.
    private const int BonusElementAttack = 5;
    private const float BonusCooldownMultiplier = 0.95f;
    private const int BonusCreatureCount = 1;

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
            lane.Score = state.Score;
            lane.Priorities.Clear();
            lane.Priorities.AddRange(state.TargetPriorities);
            lanes.Add(lane);

            var skillScore = new SkillScore(lane.Score);
            int count = data.CreatureCount + BonusCreatureCount * skillScore.SkillBonusCount;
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
        foreach (Lane lane in lanes)
        {
            var skillScore = new SkillScore(lane.Score);
            // 크리쳐는 쿨타임과 관계없이 부딪친 적에게 대미지를 주므로, 타격은 매 프레임 지금 블록 스탯으로 정합니다.
            // 속성 효과는 대미지 증가가 적용되지 않은 속성 공격력으로 계산하므로 타격 대미지와 함께 넘깁니다.
            int elementAttack = blockStats.GetElementAttack(lane.Element) + skillScore.score + BonusElementAttack * skillScore.ElementAttackBonusCount;
            var hit = new ElementHit(blockStats.ApplyDamage(data.Attack, elementAttack), lane.Element, elementAttack, SkillType.Support);

            for (int i = 0; i < lane.Creatures.Count; i++)
            {
                SupportCreature creature = lane.Creatures[i];
                if (creature.NeedsTarget)
                {
                    TryLaunch(lane, i, creature, blockStats, skillScore);
                }

                creature.Tick(deltaTime, transform.position, hit);
            }
        }
    }

    // 쿨타임이 끝난 크리쳐에게 다음 타겟을 정해 출격시킨다.
    private void TryLaunch(Lane lane, int creatureIndex, SupportCreature creature, BlockStatTotals blockStats, SkillScore skillScore)
    {
        // 돌진 중 타격한 뒤의 쿨타임은 출격하는 순간의 블록 스탯으로 정합니다.
        float cooldown = Mathf.Max(MinCooldown,
            blockStats.ApplyCooldown(data.Cooldown) * Mathf.Pow(BonusCooldownMultiplier, skillScore.CooldownBonusCount));

        // 다른 속성의 지원 크리쳐가 방금 출격했으면 쿨타임의 10%가 지날 때까지 기다립니다(⚔️ 스킬 문서 3장).
        float wait = spacing.GetWait(lane.Element, cooldown);
        if (wait > 0f)
        {
            creature.CooldownTimer = wait;
            return;
        }

        // 아직 나타나지 않은 크리쳐는 플레이어 위치에서 나타나므로 거리도 플레이어에서 잰다.
        Vector2 origin = creature.IsHidden ? (Vector2)transform.position : (Vector2)creature.transform.position;
        Enemy target = FindTarget(lane, lane.GetPriority(creatureIndex), origin);
        if (target == null)
        {
            // 쏠 대상이 없으면 플레이어 주위를 돌며 기다리고, 적이 들어오는 즉시 출격합니다.
            creature.CooldownTimer = 0f;
            return;
        }

        creature.Launch(transform.position, target, cooldown);
        spacing.Record(lane.Element);
    }

    // 화면 안의 적 중 우선순위에 맞는 적. 거리는 origin(크리쳐 위치)에서 잰다.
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
                || (bestAvoided == avoided && IsBetter(priority, distance, maxHp, bestDistance, bestMaxHp)))
            {
                best = enemy;
                bestAvoided = avoided;
                bestDistance = distance;
                bestMaxHp = maxHp;
            }
        }

        return best;
    }

    // ⚔️ 스킬 문서 4장. 위협 우선은 최대 HP가 같으면 가까운 적을 고른다.
    private static bool IsBetter(TargetPriority priority, float distance, int maxHp, float bestDistance, int bestMaxHp)
    {
        switch (priority)
        {
            case TargetPriority.Farthest:
                return distance > bestDistance;
            case TargetPriority.HighestHp:
                return maxHp > bestMaxHp || (maxHp == bestMaxHp && distance < bestDistance);
            default:
                return distance < bestDistance;
        }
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
