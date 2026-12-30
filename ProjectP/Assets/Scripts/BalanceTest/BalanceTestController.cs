using System;
using System.Collections.Generic;
using UnityEngine;

// 밸런스 테스트 씬의 진행. 몬스터 구성과 가방 블록을 UI(BalanceTestUI)로 정하고 한 라운드씩 시험한다.
// - 몬스터: 스테이지·라운드를 고르면 그 레벨과 스테이지 CSV의 종류별 개수를 불러온다. 개수와 소환 시간은 따로 바꿀 수 있다.
// - 가방: 가방 대신 이 목록의 블록을 SkillManager에 넘긴다(SetBlockOverride). 블록은 화면에 보이지 않는 1칸 블록이다.
//   실제 게임과 달리 같은 스킬·속성 블록을 여러 개 넣을 수 있고, SkillManager가 점수를 합쳐 하나의 스킬로 쓴다.
// - 시작하면 남은 몬스터를 지우고 플레이어를 되살린 뒤 소환한다. 소환이 끝나고 몬스터를 모두 잡으면 승리, 플레이어가 죽으면 패배이다.
//   다음 라운드로 넘어가지 않고, 저장 파일(save.json)과 블록 드롭은 쓰지 않는다.
// - 진행 중에 몬스터가 받은 대미지와 방어력에 막힌 대미지를 출처(스킬·속성, 속성 효과)별로 모은다.
public class BalanceTestController : MonoBehaviour
{
    public enum TestState
    {
        Ready,    // 아직 시작하지 않음
        Running,  // 진행 중
        Victory,  // 승리
        Defeat,   // 패배
        Stopped,  // 중간에 정지
    }

    // 가방 블록 하나의 세팅. Kind에 따라 스킬 블록은 Skill·Element·Priority를, 스탯 블록은 Stat을, 액티브 블록은 ActiveSkill을 쓴다.
    public class BlockSetting
    {
        public BlockKind Kind;
        public SkillType Skill = SkillType.Bullet;
        public Element Element = Element.Red;
        public TargetPriority Priority = TargetPriority.Nearest;
        public StatType Stat = StatType.Attack;
        public ActiveSkillType ActiveSkill = ActiveSkillType.Heal;
        public int Score;
        // SkillManager에 넘기는 블록. 세팅이 바뀔 때마다 이 블록의 값을 바꾼다.
        public Block Block;
    }

    // 출처 하나의 대미지 기록.
    public class DamageRecord
    {
        public DamageRecord(DamageSource source)
        {
            Source = source;
        }

        public DamageSource Source { get; }
        // 방어력을 뚫고 실제로 깎은 체력
        public long Total { get; set; }
        // 방어력에 막힌 대미지
        public long Blocked { get; set; }
        public int Hits { get; set; }
    }

    public const int MaxCount = 9999;
    public const float MinSpawnDuration = 1f;
    public const float MaxSpawnDuration = 3600f;
    public const int MaxScore = 9999;

    private static readonly SkillType[] SkillTypes = { SkillType.Bullet, SkillType.Wave, SkillType.Support };
    private static readonly Element[] Elements = { Element.Red, Element.Orange, Element.Yellow, Element.Green, Element.Blue, Element.Purple, Element.Gray };
    private static readonly TargetPriority[] Priorities = (TargetPriority[])Enum.GetValues(typeof(TargetPriority));
    private static readonly StatType[] StatTypes = Array.FindAll((StatType[])Enum.GetValues(typeof(StatType)), type => type != StatType.None);
    private static readonly ActiveSkillType[] ActiveSkillTypes = { ActiveSkillType.Heal, ActiveSkillType.Bomb };
    // 새 액티브 블록의 점수. 5칸 원본 블록과 같은 25점(Lv.5)이다.
    private const int ActiveBlockCells = 5;

    [SerializeField] private EnemySpawner spawner;
    [Tooltip("스테이지 CSV와 기본 소환 시간을 읽을 라운드 설정")]
    [SerializeField] private StageSettings roundSettings;

    // 몬스터 구성, 블록 목록 등 세팅이 바뀌었을 때. 블록 목록 자체가 바뀌면(추가, 삭제, 프리셋) blockListChanged가 true이다.
    public event Action<bool> SettingsChanged;
    public event Action<TestState> StateChanged;

    private readonly List<BlockSetting> blocks = new List<BlockSetting>();
    private readonly List<Block> blockObjects = new List<Block>();
    private readonly Dictionary<(DamageKind, SkillType, Element), DamageRecord> damageRecords = new Dictionary<(DamageKind, SkillType, Element), DamageRecord>();
    private readonly List<DamageRecord> damageList = new List<DamageRecord>();
    private StageTable table;
    private int[] counts = Array.Empty<int>();
    private Transform blockHolder;

    public IReadOnlyList<EnemyDefinition> Enemies => spawner != null ? spawner.Enemies : Array.Empty<EnemyDefinition>();
    public IReadOnlyList<int> Counts => counts;
    public int TotalCount
    {
        get
        {
            int total = 0;
            foreach (int count in counts)
            {
                total += count;
            }

            return total;
        }
    }

    public int Stage { get; private set; } = 1;
    public int Round { get; private set; } = 1;
    // 몬스터 스탯 레벨. 1스테이지 10라운드는 10, 2스테이지 1라운드는 11이다. (👿 몬스터 3-1)
    public int Level => Mathf.Max(1, (Stage - 1) * StageTable.RoundsPerStage + Round);
    public float SpawnDuration { get; private set; } = 100f;
    public IReadOnlyList<BlockSetting> Blocks => blocks;

    public TestState State { get; private set; } = TestState.Ready;
    // 미사용: 지금은 쓰는 곳이 없어 주석 처리함.
    // public bool IsRunning => State == TestState.Running;
    // 이번 테스트를 시작하고 지난 시간(게임 시간). 끝나면 멈춘다.
    public float Elapsed { get; private set; }
    public int Kills { get; private set; }
    public int SpawnedCount => spawner != null ? spawner.SpawnedCount : 0;
    public int SpawnTotal { get; private set; }
    public long TotalDamage { get; private set; }
    // 대미지가 많은 순서. 같으면 막힌 대미지가 많은 순서
    public IReadOnlyList<DamageRecord> DamageRecords => damageList;

    public bool Invincible { get; private set; }
    public float Speed { get; private set; } = 1f;

    // 블록 점수 한 단계. 기본은 칸당 점수(5점)이다.
    public int ScoreStep
    {
        get
        {
            BlockSettings settings = BlockManager.Instance != null ? BlockManager.Instance.Settings : null;
            return settings != null && settings.ScorePerCell > 0 ? settings.ScorePerCell : 5;
        }
    }

    private void Awake()
    {
        if (spawner == null || roundSettings == null)
        {
            Debug.LogError($"{name}: EnemySpawner 또는 StageSettings가 연결되지 않았습니다.", this);
            enabled = false;
            return;
        }

        counts = new int[spawner.Enemies.Count];
        SpawnDuration = roundSettings.RoundDuration;

        table = StageTable.Parse(roundSettings.StageCsv, spawner.Enemies, roundSettings.StageGrowth);
        if (!table.IsEmpty)
        {
            Stage = table.FirstStage;
            Round = table.GetFirstRound(Stage);
            LoadRoundCounts();
        }

        blockHolder = new GameObject("TestBlocks").transform;
        blockHolder.SetParent(transform, false);
    }

    private void Start()
    {
        // 블록이 하나도 없어도 가방 대신 빈 목록을 쓰도록 넘긴다.
        ApplyBlocks();
    }

    private void OnEnable()
    {
        Player.Died += OnPlayerDied;
        Enemy.Killed += OnEnemyKilled;
        Enemy.DamageTaken += OnDamageTaken;
    }

    private void OnDisable()
    {
        Player.Died -= OnPlayerDied;
        Enemy.Killed -= OnEnemyKilled;
        Enemy.DamageTaken -= OnDamageTaken;
    }

    private void OnDestroy()
    {
        // 배속은 씬을 나가도 남으므로 되돌린다.
        Time.timeScale = 1f;
    }

    private void Update()
    {
        if (State != TestState.Running)
        {
            return;
        }

        Elapsed += Time.deltaTime;

        Player player = Player.Instance;
        if (!spawner.IsSpawning && Enemy.Actives.Count == 0 && player != null && !player.IsDead)
        {
            EndTest(TestState.Victory);
        }
    }

    // ---------- 몬스터 구성 ----------

    // 스테이지를 dir 방향으로 옮긴다. 같은 라운드 번호가 없으면 그 스테이지의 마지막 라운드로 간다. 개수는 CSV 값으로 다시 불러온다.
    public void StepStage(int dir)
    {
        if (table == null || table.IsEmpty)
        {
            return;
        }

        int stage = dir > 0 ? table.GetNextStage(Stage) : table.GetPreviousStage(Stage);
        if (stage <= 0)
        {
            return;
        }

        Stage = stage;
        if (!table.Contains(Stage, Round))
        {
            Round = Mathf.Min(Round, table.GetLastRound(Stage));
            if (!table.Contains(Stage, Round))
            {
                Round = table.GetFirstRound(Stage);
            }
        }

        LoadRoundCounts();
        NotifySettings(false);
    }

    // 라운드를 dir 방향으로 옮긴다. 스테이지 끝을 넘으면 이웃 스테이지로 간다. 개수는 CSV 값으로 다시 불러온다.
    public void StepRound(int dir)
    {
        if (table == null || table.IsEmpty)
        {
            return;
        }

        int round = dir > 0 ? table.GetNextRound(Stage, Round) : table.GetPreviousRound(Stage, Round);
        if (round > 0)
        {
            Round = round;
        }
        else
        {
            int stage = dir > 0 ? table.GetNextStage(Stage) : table.GetPreviousStage(Stage);
            if (stage <= 0)
            {
                return;
            }

            Stage = stage;
            Round = dir > 0 ? table.GetFirstRound(stage) : table.GetLastRound(stage);
        }

        LoadRoundCounts();
        NotifySettings(false);
    }

    // 고른 스테이지·라운드의 CSV 개수를 다시 불러온다.
    public void ReloadRoundCounts()
    {
        LoadRoundCounts();
        NotifySettings(false);
    }

    public void SetCount(int enemyIndex, int count)
    {
        if (enemyIndex < 0 || enemyIndex >= counts.Length)
        {
            return;
        }

        counts[enemyIndex] = Mathf.Clamp(count, 0, MaxCount);
        NotifySettings(false);
    }

    public void SetSpawnDuration(float duration)
    {
        SpawnDuration = Mathf.Clamp(duration, MinSpawnDuration, MaxSpawnDuration);
        NotifySettings(false);
    }

    private void LoadRoundCounts()
    {
        if (table == null || !table.TryGet(Stage, Round, out RoundSpawnData data))
        {
            return;
        }

        for (int i = 0; i < counts.Length; i++)
        {
            counts[i] = data.GetCount(i);
        }
    }

    // ---------- 가방 블록 ----------

    public BlockSetting AddSkillBlock()
    {
        return AddBlock(new BlockSetting { Kind = BlockKind.Skill, Score = ScoreStep });
    }

    public BlockSetting AddStatBlock()
    {
        return AddBlock(new BlockSetting { Kind = BlockKind.Stat, Score = ScoreStep });
    }

    // 액티브 블록. 액티브 스킬은 키(R, T)나 화면 아래 아이콘으로 쓴다. 같은 종류가 여럿이면 점수가 가장 높은 블록을 쓴다.
    public BlockSetting AddActiveBlock()
    {
        return AddBlock(new BlockSetting { Kind = BlockKind.ActiveSkill, Score = ScoreStep * ActiveBlockCells });
    }

    public void StepActiveSkill(BlockSetting setting, int dir)
    {
        setting.ActiveSkill = Cycle(ActiveSkillTypes, setting.ActiveSkill, dir);
        UpdateBlock(setting);
    }

    public void RemoveBlock(BlockSetting setting)
    {
        if (!blocks.Remove(setting))
        {
            return;
        }

        DestroyBlockObject(setting);
        ApplyBlocks();
        NotifySettings(true);
    }

    public void ClearBlocks()
    {
        foreach (BlockSetting setting in blocks)
        {
            DestroyBlockObject(setting);
        }

        blocks.Clear();
        ApplyBlocks();
        NotifySettings(true);
    }

    public void StepSkill(BlockSetting setting, int dir)
    {
        setting.Skill = Cycle(SkillTypes, setting.Skill, dir);
        UpdateBlock(setting);
    }

    public void StepElement(BlockSetting setting, int dir)
    {
        setting.Element = Cycle(Elements, setting.Element, dir);
        UpdateBlock(setting);
    }

    public void StepPriority(BlockSetting setting, int dir)
    {
        setting.Priority = Cycle(Priorities, setting.Priority, dir);
        UpdateBlock(setting);
    }

    public void StepStat(BlockSetting setting, int dir)
    {
        setting.Stat = Cycle(StatTypes, setting.Stat, dir);
        UpdateBlock(setting);
    }

    public void SetScore(BlockSetting setting, int score)
    {
        setting.Score = Mathf.Clamp(score, 0, MaxScore);
        UpdateBlock(setting);
    }

    private BlockSetting AddBlock(BlockSetting setting)
    {
        if (!CreateBlockObject(setting))
        {
            return null;
        }

        blocks.Add(setting);
        ApplyBlocks();
        NotifySettings(true);
        return setting;
    }

    private bool CreateBlockObject(BlockSetting setting)
    {
        BlockManager blockManager = BlockManager.Instance;
        if (blockManager == null)
        {
            Debug.LogError("BlockManager가 없어 테스트 블록을 만들 수 없습니다.", this);
            return false;
        }

        switch (setting.Kind)
        {
            case BlockKind.Stat:
                setting.Block = blockManager.CreateTestBlock<StatBlock>();
                break;
            case BlockKind.ActiveSkill:
                setting.Block = blockManager.CreateTestBlock<ActiveSkillBlock>();
                break;
            default:
                setting.Block = blockManager.CreateTestBlock<SkillBlock>();
                break;
        }

        if (setting.Block == null)
        {
            Debug.LogError("테스트 블록을 만들지 못했습니다. BlockSettings의 조각 프리팹을 확인하세요.", this);
            return false;
        }

        // 캔버스 밖에 두어 화면에는 보이지 않는다.
        setting.Block.transform.SetParent(blockHolder, false);
        WriteToBlock(setting);
        return true;
    }

    private static void DestroyBlockObject(BlockSetting setting)
    {
        if (setting.Block != null)
        {
            Destroy(setting.Block.gameObject);
            setting.Block = null;
        }
    }

    private void UpdateBlock(BlockSetting setting)
    {
        WriteToBlock(setting);
        ApplyBlocks();
        NotifySettings(false);
    }

    private static void WriteToBlock(BlockSetting setting)
    {
        switch (setting.Block)
        {
            case SkillBlock skillBlock:
                skillBlock.SetSkill(setting.Element, setting.Skill, setting.Priority);
                break;
            case StatBlock statBlock:
                statBlock.SetStat(setting.Stat);
                break;
            case ActiveSkillBlock activeBlock:
                activeBlock.SetActiveSkill(setting.ActiveSkill);
                break;
        }

        BlockManager.Instance.SetTestScore(setting.Block, setting.Score);
    }

    // 지금 블록 목록으로 SkillManager의 스탯·스킬 상태를 다시 만든다. 진행 중에도 바로 반영된다.
    private void ApplyBlocks()
    {
        blockObjects.Clear();
        foreach (BlockSetting setting in blocks)
        {
            if (setting.Block != null)
            {
                blockObjects.Add(setting.Block);
            }
        }

        if (SkillManager.Instance != null)
        {
            SkillManager.Instance.SetBlockOverride(blockObjects);
        }
    }

    private static T Cycle<T>(T[] values, T current, int dir)
    {
        int index = Array.IndexOf(values, current);
        if (index < 0)
        {
            return values[0];
        }

        int step = dir >= 0 ? 1 : -1;
        return values[(index + step + values.Length) % values.Length];
    }

    // ---------- 실행 ----------

    public void StartTest()
    {
        spawner.StopSpawning();
        spawner.DespawnAll(false);

        Elapsed = 0f;
        Kills = 0;
        TotalDamage = 0;
        damageRecords.Clear();
        damageList.Clear();

        Player player = Player.Instance;
        if (player != null)
        {
            player.Invincible = Invincible;
            player.Revive();
        }

        List<int> sequence = SpawnSequence.Build(counts, spawner.Enemies);
        SpawnTotal = sequence.Count;
        spawner.StartRound(sequence, SpawnDuration, Level);
        SetState(TestState.Running);
    }

    // 진행 중인 테스트를 멈추고 남은 몬스터를 지운다. 지금까지의 결과는 그대로 둔다.
    public void StopTest()
    {
        if (State != TestState.Running)
        {
            return;
        }

        spawner.StopSpawning();
        spawner.DespawnAll(false);
        SetState(TestState.Stopped);
    }

    public void SetInvincible(bool invincible)
    {
        Invincible = invincible;
        if (Player.Instance != null)
        {
            Player.Instance.Invincible = invincible;
        }

        NotifySettings(false);
    }

    public void SetSpeed(float speed)
    {
        Speed = Mathf.Max(0.1f, speed);
        Time.timeScale = Speed;
        NotifySettings(false);
    }

    private void EndTest(TestState result)
    {
        SetState(result);
    }

    private void SetState(TestState state)
    {
        State = state;
        StateChanged?.Invoke(state);
    }

    private void OnPlayerDied()
    {
        if (State != TestState.Running)
        {
            return;
        }

        spawner.StopSpawning();
        // 실제 게임과 같이 몬스터가 모두 터지며 사라진다.
        spawner.DespawnAll(true);
        EndTest(TestState.Defeat);
    }

    private void OnEnemyKilled(Enemy enemy)
    {
        if (State == TestState.Running)
        {
            Kills++;
        }
    }

    private void OnDamageTaken(DamageSource source, int applied, int blocked)
    {
        if (State != TestState.Running)
        {
            return;
        }

        var key = (source.Kind, source.Skill, source.Element);
        if (!damageRecords.TryGetValue(key, out DamageRecord record))
        {
            record = new DamageRecord(source);
            damageRecords.Add(key, record);
            damageList.Add(record);
        }

        record.Total += applied;
        record.Blocked += blocked;
        record.Hits++;
        TotalDamage += applied;
        damageList.Sort((a, b) => a.Total != b.Total ? b.Total.CompareTo(a.Total) : b.Blocked.CompareTo(a.Blocked));
    }

    // ---------- 프리셋 ----------

    public BalanceTestPreset CreatePreset()
    {
        var preset = new BalanceTestPreset
        {
            stage = Stage,
            round = Round,
            counts = new List<int>(counts),
            spawnDuration = SpawnDuration,
        };

        foreach (BlockSetting setting in blocks)
        {
            preset.blocks.Add(BalanceTestPreset.ToData(setting));
        }

        return preset;
    }

    // 프리셋의 몬스터 구성과 블록 목록으로 바꾼다. 스테이지 CSV에 없는 스테이지·라운드면 레벨만 지금 값을 유지한다.
    public void ApplyPreset(BalanceTestPreset preset)
    {
        if (preset == null)
        {
            return;
        }

        if (table != null && table.Contains(preset.stage, preset.round))
        {
            Stage = preset.stage;
            Round = preset.round;
        }

        for (int i = 0; i < counts.Length; i++)
        {
            counts[i] = preset.counts != null && i < preset.counts.Count ? Mathf.Clamp(preset.counts[i], 0, MaxCount) : 0;
        }

        SpawnDuration = Mathf.Clamp(preset.spawnDuration > 0f ? preset.spawnDuration : roundSettings.RoundDuration, MinSpawnDuration, MaxSpawnDuration);

        foreach (BlockSetting setting in blocks)
        {
            DestroyBlockObject(setting);
        }

        blocks.Clear();
        if (preset.blocks != null)
        {
            foreach (BalanceTestPreset.BlockData data in preset.blocks)
            {
                BlockSetting setting = BalanceTestPreset.FromData(data);
                // 테스트 씬에서 고를 수 없는 값(None 등)은 기본값으로 바꾼다.
                setting.Skill = Array.IndexOf(SkillTypes, setting.Skill) >= 0 ? setting.Skill : SkillTypes[0];
                setting.ActiveSkill = Array.IndexOf(ActiveSkillTypes, setting.ActiveSkill) >= 0 ? setting.ActiveSkill : ActiveSkillTypes[0];
                setting.Element = Array.IndexOf(Elements, setting.Element) >= 0 ? setting.Element : Elements[0];
                setting.Stat = Array.IndexOf(StatTypes, setting.Stat) >= 0 ? setting.Stat : StatType.Attack;
                setting.Score = Mathf.Clamp(setting.Score, 0, MaxScore);
                if (CreateBlockObject(setting))
                {
                    blocks.Add(setting);
                }
            }
        }

        ApplyBlocks();
        NotifySettings(true);
    }

    private void NotifySettings(bool blockListChanged)
    {
        SettingsChanged?.Invoke(blockListChanged);
    }
}
