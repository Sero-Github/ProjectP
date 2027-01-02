using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// 스테이지, 라운드 진행. 🏰 스테이지 문서 2, 4, 5를 따른다.
// - 라운드마다 스테이지 표(CSV, 이후 스테이지는 StageGrowth로 자동 계산)의 몬스터를 roundDuration초 동안 모두 소환하고, 다 소환한 뒤 모든 몬스터를 처치하면 승리한다.
// - 승리하면 다음 라운드(없으면 다음 스테이지 첫 라운드)로 가고, 처음 가는 라운드면 최고 도달 라운드로 기록한다.
// - 사망하면 최고 도달 라운드의 이전 라운드(없으면 이전 스테이지 마지막 라운드)로 간다. 계속 사망해도 그보다 더 밀려나지 않는다.
//   (문서 5의 "현재 이전 라운드"를 바꾼 규칙. Develop Document/history/2026-11-30 패배 시 라운드 이동 변경.md)
// - 라운드가 끝날 때마다(승리, 패배 모두) 다음에 시작할 라운드, 최고 도달 라운드, 큐브, 인벤토리 확장 횟수, 가방 레벨, 가지고 있는 블록(창고, 가방 배치)을 자동 저장한다.
// - 라운드 중에도 큐브 보유량이 바뀌거나(분해로 얻음, 확장 등에 씀) 블록을 분해하면 바로 저장한다. 이때 다음에 시작할 라운드는 지금 라운드이다.
//   같은 프레임에 여러 번 바뀌어도 다음 프레임에 한 번만 저장한다.
// - 라운드를 시작할 때마다 플레이어 체력을 가득 채운다. 사망해 사라진 플레이어는 defeatDelay초 뒤 이때 다시 나타난다.
public class RoundManager : MonoBehaviour
{
    private enum State
    {
        Idle,
        Playing,
        Transition,
    }

    public static RoundManager Instance { get; private set; }

    // (스테이지, 라운드)
    public static event Action<int, int> RoundStarted;
    // (스테이지, 라운드, 승리 여부)
    public static event Action<int, int, bool> RoundEnded;
    // 스테이지 보스(마지막 라운드)를 처음 처치했을 때. 보상 내용은 기획 미정이다.
    public static event Action<int> BossFirstCleared;

    [Tooltip("스테이지 CSV, 라운드 시간 등 라운드 진행 설정")]
    [SerializeField] private StageSettings settings;
    [SerializeField] private EnemySpawner spawner;

    private StageTable table;
    private SaveData save;
    private State state = State.Idle;
    private Coroutine transition;
    // 저장을 요청한 프레임. -1이면 요청이 없다. 분해한 블록의 Destroy가 끝난 다음 프레임에 저장한다.
    private int saveRequestFrame = -1;
    // 초기화한 뒤 씬이 다시 열릴 때까지 저장을 막는다. 지운 진행 상황이 다시 저장되지 않게 한다.
    private bool savingStopped;

    public int CurrentStage { get; private set; }
    public int CurrentRound { get; private set; }
    public bool IsPlaying => state == State.Playing;
    public bool IsBossRound => table != null && CurrentRound == table.GetLastRound(CurrentStage);

    // 최고 도달 스테이지, 라운드. 불러오기 전이면 0이다. 드롭 블록의 해금 기준이다. (🏰 스테이지 6)
    public int BestStage => save != null ? save.bestStage : 0;
    public int BestRound => save != null ? save.bestRound : 0;

    // 스테이지 보스(마지막 라운드)를 처치한 적이 있는지. 보스 최초 처치 보상 이후의 액티브 블록 드롭에 쓴다.
    public bool IsBossCleared(int stage) => save != null && save.IsBossCleared(stage);

    // 몬스터 스탯 레벨. 1스테이지 10라운드는 10, 2스테이지 1라운드는 11이다. (👿 몬스터 3-1)
    public int Level => (CurrentStage - 1) * StageTable.RoundsPerStage + CurrentRound;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnEnable()
    {
        Player.Died += OnPlayerDied;
    }

    private void OnDisable()
    {
        Player.Died -= OnPlayerDied;
    }

    private void OnDestroy()
    {
        CubeWallet.Changed -= OnCubesChanged;
        BlockDisassembler.Disassembled -= OnBlocksDisassembled;
        Block.FavoriteChanged -= OnBlockFavoriteChanged;

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        if (settings == null)
        {
            Debug.LogError($"{name}: StageSettings가 연결되지 않았습니다.", this);
            enabled = false;
            return;
        }

        if (spawner == null)
        {
            Debug.LogError($"{name}: EnemySpawner가 연결되지 않았습니다.", this);
            enabled = false;
            return;
        }

        table = StageTable.Parse(settings.StageCsv, spawner.Enemies, settings.StageGrowth);
        if (table.IsEmpty)
        {
            enabled = false;
            return;
        }

        save = SaveSystem.Load();
        if (save.HasProgress && table.Contains(save.stage, save.round))
        {
            CurrentStage = save.stage;
            CurrentRound = save.round;
        }
        else
        {
            if (save.HasProgress)
            {
                Debug.LogWarning($"저장된 {save.stage} - {save.round}가 스테이지 CSV에 없어 처음부터 시작합니다.");
            }

            CurrentStage = table.FirstStage;
            CurrentRound = table.GetFirstRound(CurrentStage);
        }

        // 최고 도달 라운드가 없는 예전 저장 파일은 현재 라운드부터 기록한다.
        UpdateBestRound();

        CubeWallet.Load(save.cubes);
        InventoryExpansion.Load(save.inventoryExpansions);
        // 가방 해금 크기가 정해진 뒤에 블록을 배치해야 하므로 블록보다 먼저 불러온다.
        BackpackLevel.Load(save.bagLevel);

        // 라운드를 시작하며 체력을 채우기 전에 가방을 채워야 블록 스탯(체력 등)이 반영된다.
        InventorySaver.Restore(save);

        // 불러온 값으로 바뀐 것은 저장하지 않도록 불러온 뒤에 구독한다.
        CubeWallet.Changed += OnCubesChanged;
        BlockDisassembler.Disassembled += OnBlocksDisassembled;
        Block.FavoriteChanged += OnBlockFavoriteChanged;

        BeginRound();
    }

    private void OnBlockFavoriteChanged(Block block)
    {
        RequestSave();
    }

    private void OnCubesChanged(int amount)
    {
        RequestSave();
    }

    private void OnBlocksDisassembled(int count, int cubes)
    {
        RequestSave();
    }

    // 다음 프레임에 지금 상태를 저장한다.
    public void RequestSave()
    {
        if (saveRequestFrame < 0)
        {
            saveRequestFrame = Time.frameCount;
        }
    }

    private void LateUpdate()
    {
        if (saveRequestFrame >= 0 && Time.frameCount > saveRequestFrame)
        {
            SaveProgress();
        }
    }

    // 모든 저장 데이터를 지우고 지금 씬을 다시 불러와 처음부터 시작한다(설정 > 초기화).
    // 지우지 못하면 게임을 그대로 이어 가고 false를 돌려준다.
    public bool ResetProgress()
    {
        if (!SaveSystem.DeleteAll())
        {
            return false;
        }

        // 씬은 다음 프레임에 바뀌므로, 그 사이에 예약된 저장이나 라운드 종료 저장이 실행되지 않게 한다.
        savingStopped = true;
        Debug.Log($"설정 > 초기화: 저장 데이터를 삭제했습니다. ({SaveSystem.FilePath})");
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        return true;
    }

    // 지금 상태를 저장한다. stage, round는 다음에 시작할 라운드이며, 라운드 중이면 지금 라운드이다.
    private void SaveProgress()
    {
        saveRequestFrame = -1;
        if (savingStopped || save == null || table == null)
        {
            return;
        }

        save.stage = CurrentStage;
        save.round = CurrentRound;
        save.cubes = CubeWallet.Amount;
        save.inventoryExpansions = InventoryExpansion.Count;
        save.bagLevel = BackpackLevel.Level;
        InventorySaver.Capture(save);
        SaveSystem.Save(save);
    }

    private void Update()
    {
        if (state != State.Playing || spawner.IsSpawning || Enemy.Actives.Count > 0)
        {
            return;
        }

        Player player = Player.Instance;
        if (player != null && !player.IsDead)
        {
            EndRound(true);
        }
    }

    private void BeginRound()
    {
        transition = null;

        if (!table.TryGet(CurrentStage, CurrentRound, out RoundSpawnData data))
        {
            Debug.LogError($"{CurrentStage} - {CurrentRound} 라운드 데이터가 없습니다.", this);
            state = State.Idle;
            return;
        }

        if (Player.Instance != null)
        {
            Player.Instance.Revive();
        }

        LogRoundInfo(data);
        spawner.StartRound(SpawnSequence.Build(data.Counts, spawner.Enemies), settings.RoundDuration, Level);
        state = State.Playing;
        RoundStarted?.Invoke(CurrentStage, CurrentRound);
    }

    // 시작하는 라운드의 정보와 나오는 몬스터의 유형별 스탯을 콘솔에 남긴다. 에디터와 개발 빌드에서만 호출된다.
    // 스탯은 소환할 때와 같은 계산을 쓰며, 범위 버프와 속성 효과를 적용하기 전의 값이다.
    [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private void LogRoundInfo(RoundSpawnData data)
    {
        int level = Level;
        var log = new StringBuilder();
        log.Append($"[스테이지 {data.Stage} - {data.Round}] ");
        if (IsBossRound)
        {
            log.Append("보스 라운드 | ");
        }

        log.Append($"몬스터 레벨 {level} | 총 {data.Total}마리 | 소환 시간 {settings.RoundDuration}초");

        IReadOnlyList<EnemyDefinition> enemies = spawner.Enemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            int count = data.GetCount(i);
            if (count <= 0)
            {
                continue;
            }

            EnemyDefinition definition = enemies[i];
            log.Append($"\n- {definition?.Id} x{count} | ");

            EnemyData enemyData = definition != null && definition.Prefab != null ? definition.Prefab.Data : null;
            if (enemyData == null)
            {
                log.Append("데이터 없음");
                continue;
            }

            UnitStats stats = enemyData.CreateStats(level);
            log.Append($"체력 {stats.MaxHp} | 공격력 {enemyData.GetAttack(level)} | 방어력 {stats.Defense}");
            log.Append($" | 이동 속도 {enemyData.MoveSpeed} | 공격 간격 {enemyData.ContactInterval}초");
        }

        Debug.Log(log.ToString(), this);
    }

    private void OnPlayerDied()
    {
        // 전환 중에 남은 몬스터에 닿아 죽은 것은 무시한다. 다음 라운드 시작 때 되살아난다.
        if (state != State.Playing)
        {
            return;
        }

        spawner.StopSpawning();
        // 몬스터가 모두 죽는 파티클 (🏰 스테이지 5)
        spawner.DespawnAll(true);
        EndRound(false);
    }

    private void EndRound(bool victory)
    {
        state = State.Transition;
        int endedStage = CurrentStage;
        int endedRound = CurrentRound;

        if (victory)
        {
            CheckBossFirstClear(endedStage, endedRound);
            MoveToNextRound();
            UpdateBestRound();
        }
        else
        {
            MoveToDefeatDestination();
        }

        SaveProgress();

        RoundEnded?.Invoke(endedStage, endedRound, victory);

        if (transition != null)
        {
            StopCoroutine(transition);
        }

        transition = StartCoroutine(BeginRoundAfterDelay(victory ? settings.TransitionDelay : settings.DefeatDelay));
    }

    private IEnumerator BeginRoundAfterDelay(float delay)
    {
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        BeginRound();
    }

    private void CheckBossFirstClear(int stage, int round)
    {
        if (round != table.GetLastRound(stage) || save.IsBossCleared(stage))
        {
            return;
        }

        save.bossClearedStages.Add(stage);
        Debug.Log($"{stage}스테이지 보스 최초 처치");
        BossFirstCleared?.Invoke(stage);
    }

    // 다음 라운드 -> 다음 스테이지 첫 라운드 -> (증가율 설정이 없고 CSV의 마지막 라운드면) 같은 라운드 반복
    private void MoveToNextRound()
    {
        int nextRound = table.GetNextRound(CurrentStage, CurrentRound);
        if (nextRound > 0)
        {
            CurrentRound = nextRound;
            return;
        }

        int nextStage = table.GetNextStage(CurrentStage);
        if (nextStage > 0)
        {
            CurrentStage = nextStage;
            CurrentRound = table.GetFirstRound(nextStage);
        }
    }

    // 최고 도달 라운드의 이전 라운드로 간다. 규칙은 StageTable.GetDefeatDestination을 따른다.
    private void MoveToDefeatDestination()
    {
        table.GetDefeatDestination(CurrentStage, CurrentRound, save.bestStage, save.bestRound, out int stage, out int round);
        CurrentStage = stage;
        CurrentRound = round;
    }

    // 현재 라운드가 최고 도달 라운드보다 앞서 있으면 갱신한다.
    private void UpdateBestRound()
    {
        if (save.HasBest && StageTable.Compare(CurrentStage, CurrentRound, save.bestStage, save.bestRound) <= 0)
        {
            return;
        }

        save.bestStage = CurrentStage;
        save.bestRound = CurrentRound;
    }
}