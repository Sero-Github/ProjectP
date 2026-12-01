using System;
using System.Collections.Generic;
using UnityEngine;

// 블록 분해 규칙. 🧱 블록 분해 문서 2장을 따른다.
// - 분해 블록의 점수 합이 최솟값, 분해 블록 개수 + 점수 합이 최댓값이며, 그 사이(양 끝 포함)에서 랜덤으로 큐브를 지급한다.
//   예: 5점 블록 2개 → 10 ~ 12 큐브
// - 점수는 강화가 반영된 최종 블록 점수(Block.Score)를 쓴다.
// - 수동 분해(BlockDisassemblePanel)와 창고가 가득 찼을 때의 자동 분해(BlockDropper)가 같은 계산을 쓴다.
public static class BlockDisassembler
{
    // 분해를 마쳤을 때 호출된다. (분해한 블록 수, 지급한 큐브)
    public static event Action<int, int> Disassembled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Disassembled = null;
    }

    // 얻을 수 있는 최소 큐브 = 점수 합.
    public static int GetMinCubes(IEnumerable<Block> blocks)
    {
        long total = 0;
        foreach (var block in blocks)
        {
            if (block != null)
            {
                total += block.Score;
            }
        }

        return ClampToInt(total);
    }

    // 얻을 수 있는 최대 큐브 = 블록 개수 + 점수 합.
    public static int GetMaxCubes(IEnumerable<Block> blocks)
    {
        long total = 0;
        foreach (var block in blocks)
        {
            if (block != null)
            {
                total += block.Score + 1L;
            }
        }

        return ClampToInt(total);
    }

    // 블록을 분해해 큐브를 지급하고 블록을 없앤다. 지급한 큐브 수를 반환한다.
    // 창고나 그리드(가방, 병합 칸)에 있는 블록은 거기서 빼고 없애므로, 호출자가 따로 빼지 않아도 된다.
    // 즐겨찾기 블록은 분해하지 않고 건너뛴다. 선택 단계에서 이미 막지만, 다른 경로로 들어와도 없어지지 않게 한 번 더 거른다.
    public static int Disassemble(IReadOnlyCollection<Block> blocks)
    {
        if (blocks == null || blocks.Count == 0)
        {
            return 0;
        }

        var targets = new List<Block>(blocks.Count);
        foreach (var block in blocks)
        {
            if (block == null)
            {
                continue;
            }

            if (block.IsFavorite)
            {
                Debug.LogWarning($"즐겨찾기 블록 {block.name}은(는) 분해하지 않습니다.", block);
                continue;
            }

            targets.Add(block);
        }

        if (targets.Count == 0)
        {
            return 0;
        }

        int min = GetMinCubes(targets);
        int max = GetMaxCubes(targets);
        int cubes = max > min ? UnityEngine.Random.Range(min, max + 1) : min;

        int count = 0;
        foreach (var block in targets)
        {
            Detach(block);
            UnityEngine.Object.Destroy(block.gameObject);
            count++;
        }

        CubeWallet.Add(cubes);
        Disassembled?.Invoke(count, cubes);
        return cubes;
    }

    private static void Detach(Block block)
    {
        switch (block.CurrentTarget)
        {
            case Storage storage:
                storage.RemoveBlock(block);
                break;
            case BlockGrid grid:
                grid.RemoveBlock(block);
                break;
        }

        block.AttachTo(null);
    }

    private static int ClampToInt(long value)
    {
        return value > int.MaxValue ? int.MaxValue : (int)Math.Max(0L, value);
    }
}
