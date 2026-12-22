using System;
using UnityEngine;

// 적을 처치하면 BlockSettings의 드롭률로 무작위 블록을 만들어 창고에 넣는다. 창고가 가득 차 있으면 자동 분해해 큐브로 바꾼다.
// 액티브 블록(🧱 블록 4-2, ✨ 액티브 스킬)은 따로 준다.
// - 스테이지 보스를 처음 처치하면 확정으로 하나 준다. 이때는 창고 최대 칸을 넘더라도 창고에 넣는다.
// - 그 뒤로는 보스 라운드에서 액티브 블록 드롭 확률(EnemyData, 오각형 1%)을 가진 적을 처치할 때 그 확률로 준다.
//   이 드롭은 일반 블록과 같이 창고가 가득 차 있으면 자동 분해한다.
public class BlockDropper : MonoBehaviour
{
    // 액티브 블록을 얻었을 때. (블록, 창고가 가득 차 자동 분해되었는지) 분해되었으면 블록은 이미 없어졌다.
    public static event Action<ActiveSkillType, bool> ActiveBlockObtained;

    // 인벤토리 패널이 꺼져 있으면 Storage.Instance가 아직 없으므로 인스펙터에서 연결해 둔다.
    [SerializeField] private Storage storage;

    private void OnEnable()
    {
        Enemy.Killed += OnEnemyKilled;
        RoundManager.BossFirstCleared += OnBossFirstCleared;
    }

    private void OnDisable()
    {
        Enemy.Killed -= OnEnemyKilled;
        RoundManager.BossFirstCleared -= OnBossFirstCleared;
    }

    private Storage Target => storage != null ? storage : Storage.Instance;

    private void OnEnemyKilled(Enemy enemy)
    {
        TryDropActiveBlock(enemy);

        BlockManager blockManager = BlockManager.Instance;
        if (blockManager == null || blockManager.Settings == null || UnityEngine.Random.value * 100f >= blockManager.Settings.DropRatePercent)
        {
            return;
        }

        Storage target = Target;
        if (target == null)
        {
            return;
        }

        Block block = blockManager.CreateBlock();
        if (block == null)
        {
            return;
        }

        AddOrDisassemble(target, block);
    }

    // 창고가 가득 차 있으면(불러온 블록 때문에 최대 칸을 넘은 경우 포함) 드롭 블록을 바로 분해한다. (🧱 블록 4-2)
    // 이미 가진 블록은 건드리지 않으므로, 플레이어가 직접 분해해 칸이 비면 다시 창고에 들어온다. 분해했으면 true이다.
    private static bool AddOrDisassemble(Storage target, Block block)
    {
        if (target.IsFull)
        {
            BlockDisassembler.Disassemble(new[] { block });
            return true;
        }

        target.AddBlock(block);
        return false;
    }

    // 보스 최초 처치 뒤의 보스 라운드에서만 확률로 액티브 블록을 준다.
    private void TryDropActiveBlock(Enemy enemy)
    {
        RoundManager round = RoundManager.Instance;
        float chance = enemy != null && enemy.Data != null ? enemy.Data.ActiveBlockDropChance : 0f;
        if (chance <= 0f || round == null || !round.IsBossRound || !round.IsBossCleared(round.CurrentStage))
        {
            return;
        }

        if (UnityEngine.Random.value >= chance)
        {
            return;
        }

        Storage target = Target;
        ActiveSkillBlock block = target != null && BlockManager.Instance != null ? BlockManager.Instance.CreateActiveBlock() : null;
        if (block == null)
        {
            return;
        }

        ActiveSkillType skill = block.ActiveSkill;
        bool disassembled = AddOrDisassemble(target, block);
        Debug.Log($"액티브 블록 드롭(보스 라운드 {chance:P0}): {skill}{(disassembled ? ", 창고가 가득 차 자동 분해" : string.Empty)}");
        ActiveBlockObtained?.Invoke(skill, disassembled);
    }

    // 스테이지 보스 최초 처치 보상. 창고 최대 칸을 넘더라도 창고에 넣는다.
    private void OnBossFirstCleared(int stage)
    {
        Storage target = Target;
        ActiveSkillBlock block = target != null && BlockManager.Instance != null ? BlockManager.Instance.CreateActiveBlock() : null;
        if (block == null)
        {
            Debug.LogError($"{name}: {stage}스테이지 보스 최초 처치 보상(액티브 블록)을 만들지 못했습니다.", this);
            return;
        }

        target.AddBlock(block);
        Debug.Log($"{stage}스테이지 보스 최초 처치 보상: 액티브 블록 {block.ActiveSkill}");
        ActiveBlockObtained?.Invoke(block.ActiveSkill, false);
    }
}
