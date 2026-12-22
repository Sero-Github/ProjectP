using System;
using System.Collections.Generic;
using UnityEngine;

// 모든 가방에 배치된 블록으로 얻는 스탯, 스킬, 속성 상태를 한 곳에서 가진다.
// 블록 조합이 바뀔 때마다 상태를 새로 만들며, 플레이어와 공격 스킬은 이 값을 참조만 한다.
// 인벤토리 패널은 꺼져 있을 수 있으므로 항상 켜진 오브젝트에 붙인다.
public class SkillManager : MonoBehaviour
{
    // 스킬 종류와 속성 조합 하나에 배치된 블록 수와 점수. 점수는 해당 블록들의 블록 점수(강화 반영) 합이다.
    // 공격에는 이 점수가 아니라 다른 조합과 공유하는 스킬 점수(GetSkillScore)와 속성 점수(GetElementBlockScore)를 쓴다.
    // 타격 우선순위는 블록마다 다를 수 있으므로 우선순위마다 블록 점수를 합산하고, 합계가 가장 높은 우선순위 하나를 쓴다(📦 가방 2장).
    // 합계가 같으면 근거리 > 원거리 > 위협 우선 순(TargetPriority 선언 순)으로 고른다.
    public class SkillState
    {
        private readonly List<PriorityScore> priorityScores = new List<PriorityScore>();

        public SkillState(SkillType skill, Element element)
        {
            Skill = skill;
            Element = element;
        }

        public SkillType Skill { get; }
        public Element Element { get; }
        public int BlockCount { get; private set; }
        public int Score { get; private set; }
        // 공격에 쓰는 타격 우선순위. 블록이 없으면 기본 값인 근거리다.
        public TargetPriority TargetPriority => priorityScores.Count > 0 ? priorityScores[0].Priority : TargetPriority.Nearest;
        // 우선순위별 점수 합계. 점수가 높은 순, 같으면 TargetPriority 선언 순으로 정렬되어 있다. 첫 항목이 TargetPriority다.
        public IReadOnlyList<PriorityScore> PriorityScores => priorityScores;

        public void Add(int score, TargetPriority priority)
        {
            BlockCount++;
            Score += score;

            int index = priorityScores.FindIndex(p => p.Priority == priority);
            if (index >= 0)
            {
                priorityScores[index] = new PriorityScore(priority, priorityScores[index].Score + score);
            }
            else
            {
                priorityScores.Add(new PriorityScore(priority, score));
            }

            priorityScores.Sort(ComparePriorityScores);
        }

        private static int ComparePriorityScores(PriorityScore a, PriorityScore b)
        {
            return a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Priority.CompareTo(b.Priority);
        }
    }

    // 스킬·속성 조합 안에서 같은 타격 우선순위를 가진 블록들의 점수 합계.
    public readonly struct PriorityScore
    {
        public PriorityScore(TargetPriority priority, int score)
        {
            Priority = priority;
            Score = score;
        }

        public TargetPriority Priority { get; }
        public int Score { get; }
    }

    public static SkillManager Instance { get; private set; }

    // 상태가 다시 만들어질 때 호출된다. Instance가 생기기 전에도 구독할 수 있도록 정적 이벤트로 둔다.
    public static event Action<SkillManager> Changed;

    private readonly List<SkillState> skills = new List<SkillState>();
    private readonly List<Element> elements = new List<Element>();
    // 가방 대신 쓸 블록 목록. null이면 가방에 배치된 블록을 쓴다. 밸런스 테스트 씬이 UI로 만든 블록을 넘길 때 쓴다.
    private IReadOnlyList<Block> blockOverride;

    // 스탯 블록의 스탯 합계. 대미지, 쿨타임 공식도 여기서 계산한다.
    public BlockStatTotals Stats { get; private set; } = BlockStatTotals.Empty;
    // 스킬 종류, 속성 순으로 정렬되어 있다. 탄환 외의 스킬은 집계만 되고 아직 동작하지 않는다.
    public IReadOnlyList<SkillState> Skills => skills;
    // 배치된 속성 블록의 속성 목록. 중복 없이 Element 순으로 정렬되어 있다.
    public IReadOnlyList<Element> Elements => elements;

    // 배치된 액티브 블록. 가방에는 종류마다 하나만 들어가지만, 밸런스 테스트 씬처럼 여럿이면 점수가 가장 높은 블록을 쓴다.
    private readonly Dictionary<ActiveSkillType, ActiveSkillBlock> activeSkills = new Dictionary<ActiveSkillType, ActiveSkillBlock>();

    // 배치된 액티브 블록. 없으면 null이다.
    public ActiveSkillBlock GetActiveSkillBlock(ActiveSkillType skill)
    {
        return activeSkills.TryGetValue(skill, out ActiveSkillBlock block) ? block : null;
    }

    // 한 속성의 속성 공격력 = 속성 공격력 스탯 + 그 속성 스킬 블록 점수의 합. 주 속성을 고를 때 쓴다.
    public int GetElementPower(Element element)
    {
        return Stats.GetElementAttack(element) + GetElementBlockScore(element);
    }

    // 한 속성의 스킬 블록 점수 합(모든 스킬). 스탯 블록은 넣지 않는다. 같은 속성이면 스킬이 달라도 공유한다(📦 가방 2장).
    // 1점당 그 속성의 속성 공격력이 1 오르고, 속성 효과의 강화 기준이 된다.
    public int GetElementBlockScore(Element element)
    {
        int score = 0;
        foreach (var state in skills)
        {
            if (state.Element == element)
            {
                score += state.Score;
            }
        }

        return score;
    }

    // 주 속성(⚡ 속성 2장): 속성 공격력(GetElementPower)이 가장 높은 속성. 같으면 Element 순서(빨강 → 주황 → 노랑 → 초록 → 파랑 → 보라 → 회색)가 앞선 속성이다.
    // 주황은 주 속성이 될 수 없으므로 빼고 고른다. 주황만 있거나 속성 공격력이 모두 0이면 빨강이다.
    public Element GetMainElement()
    {
        Element best = Element.Red;
        int bestPower = 0;

        for (Element element = Element.Red; element <= Element.Gray; element++)
        {
            int power = GetElementPower(element);
            if (element != Element.Orange && power > bestPower)
            {
                best = element;
                bestPower = power;
            }
        }

        return best;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        Backpack.BlocksChanged += Rebuild;
    }

    private void OnDisable()
    {
        Backpack.BlocksChanged -= Rebuild;
    }

    private void Start()
    {
        // 구독 전에 가방이 채워진 경우를 반영한다.
        Rebuild(null);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // 한 스킬의 블록 점수 합(모든 속성). 같은 스킬이면 속성이 달라도 공유하며(⚔️ 스킬 3장), 스킬 점수 보너스(SkillScore)의 기준이다.
    public int GetSkillScore(SkillType skill)
    {
        int score = 0;
        foreach (var state in skills)
        {
            if (state.Skill == skill)
            {
                score += state.Score;
            }
        }

        return score;
    }

    // 스킬·속성 조합 하나의 점수.
    public int GetSkillScore(SkillType skill, Element element)
    {
        SkillState state = FindSkill(skill, element);
        return state != null ? state.Score : 0;
    }

    // 스탯 계수 표. 씬에 따로 연결하지 않고 BlockManager의 블록 설정에서 가져온다. 없으면 null이며 기본 계수로 계산한다.
    private static BlockStatData GetStatData()
    {
        BlockManager blockManager = BlockManager.Instance;
        BlockSettings settings = blockManager != null ? blockManager.Settings : null;
        return settings != null ? settings.StatData : null;
    }

    // 가방 대신 blocks로 상태를 만든다. null을 넘기면 다시 가방을 쓴다. 목록 내용을 바꾼 뒤에도 다시 불러야 반영된다.
    public void SetBlockOverride(IReadOnlyList<Block> blocks)
    {
        blockOverride = blocks;
        Rebuild(null);
    }

    // 어느 가방이 바뀌어도 모든 가방(꺼진 탭 포함)의 블록으로 다시 계산한다. changed는 쓰지 않는다.
    private void Rebuild(Backpack changed)
    {
        IReadOnlyList<Block> blocks = blockOverride ?? Backpack.GetAllPlacedBlocks();
        Stats = new BlockStatTotals(blocks, GetStatData());

        skills.Clear();
        elements.Clear();
        activeSkills.Clear();

        foreach (var block in blocks)
        {
            if (block is ActiveSkillBlock active)
            {
                if (active.ActiveSkill != ActiveSkillType.None
                    && (!activeSkills.TryGetValue(active.ActiveSkill, out ActiveSkillBlock current) || active.Score > current.Score))
                {
                    activeSkills[active.ActiveSkill] = active;
                }

                continue;
            }

            if (block is not SkillBlock skillBlock)
            {
                continue;
            }

            if (!elements.Contains(skillBlock.Element))
            {
                elements.Add(skillBlock.Element);
            }

            if (skillBlock.Skill == SkillType.None)
            {
                continue;
            }

            SkillState state = FindSkill(skillBlock.Skill, skillBlock.Element);
            if (state == null)
            {
                state = new SkillState(skillBlock.Skill, skillBlock.Element);
                skills.Add(state);
            }
            state.Add(skillBlock.Score, skillBlock.TargetPriority);
        }

        skills.Sort((a, b) => a.Skill != b.Skill ? a.Skill.CompareTo(b.Skill) : a.Element.CompareTo(b.Element));
        elements.Sort();

        Changed?.Invoke(this);
    }

    private SkillState FindSkill(SkillType skill, Element element)
    {
        foreach (var state in skills)
        {
            if (state.Skill == skill && state.Element == element)
            {
                return state;
            }
        }

        return null;
    }
}