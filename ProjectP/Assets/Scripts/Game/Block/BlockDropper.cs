using UnityEngine;

// 적을 처치하면 일정 확률로 무작위 블록을 만들어 창고에 넣는다. 창고가 가득 차 있으면 자동 분해해 큐브로 바꾼다.
public class BlockDropper : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float dropChance = 0.3f;
    // 인벤토리 패널이 꺼져 있으면 Storage.Instance가 아직 없으므로 인스펙터에서 연결해 둔다.
    [SerializeField] private Storage storage;

    private void OnEnable()
    {
        Enemy.Killed += OnEnemyKilled;
    }

    private void OnDisable()
    {
        Enemy.Killed -= OnEnemyKilled;
    }

    private void OnEnemyKilled(Enemy enemy)
    {
        if (Random.value >= dropChance)
        {
            return;
        }

        Storage target = storage != null ? storage : Storage.Instance;
        if (target == null || BlockManager.Instance == null)
        {
            return;
        }

        Block block = BlockManager.Instance.CreateBlock();
        if (block == null)
        {
            return;
        }

        // 창고가 가득 차 있으면(불러온 블록 때문에 최대 칸을 넘은 경우 포함) 드롭 블록을 바로 분해한다. (🧱 블록 4-2)
        // 이미 가진 블록은 건드리지 않으므로, 플레이어가 직접 분해해 칸이 비면 다시 창고에 들어온다.
        if (target.IsFull)
        {
            BlockDisassembler.Disassemble(new[] { block });
            return;
        }

        target.AddBlock(block);
    }
}
