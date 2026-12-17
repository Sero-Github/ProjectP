using System;
using System.Collections.Generic;
using UnityEngine;

// 모든 가방에 배치된 블록으로 얻는 스탯, 스킬, 속성 상태를 한 곳에서 가진다.
// 블록 조합이 바뀔 때마다 상태를 새로 만들며, 플레이어와 공격 스킬은 이 값을 참조만 한다.
// 인벤토리 패널은 꺼져 있을 수 있으므로 항상 켜진 오브젝트에 붙인다.
public class SkillManager : MonoBehaviour
{
    // 스킬 종류와 속성 조합 하나에 배치된 블록 수와 스킬 점수. 스킬 점수는 해당 블록들의 블록 점수(강화 반영) 합이다.
    // 타격 우선순위는 블록마다 다를 수 있으므로 조합 안의 우선순위를 중복 없이 모은다.
    public class SkillState
    {
        private readonly List<TargetPriority> targetPriorities = new List<TargetPriority>();

        public SkillState(SkillType skill, Element element)
        {
            Skill = skill;
            Element = element;
        }

        public SkillType Skill { get; }
        public Element Element { get; }
        public int BlockCount { get; private set; }
        public int Score { get; private set; }
        // TargetPriority 순으로 정렬되어 있다.
        public IReadOnlyList<TargetPriority> TargetPriorities => targetPriorities;

        public void Add(int score, TargetPriority priority)
        {
            BlockCount++;
            Score += score;

            if (!targetPriorities.Contains(priority))
            {
                targetPriorities.Add(priority);
                targetPriorities.Sort();
            }
        }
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

        foreach (var block in blocks)
        {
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