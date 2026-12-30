using System;
using UnityEngine;

// 가방 레벨. 📦 가방 2장을 따른다. 인벤토리 패널이 꺼져 있어도 값이 있어야 해서 CubeWallet처럼 정적 클래스로 둔다.
// 레벨이 바뀌면 각 Backpack이 해금 크기를 다시 적용한다. 저장과 불러오기는 RoundManager가 SaveData.bagLevel로 맡는다.
public static class BackpackLevel
{
    public const int FirstLevel = 1;

    public static int Level { get; private set; } = FirstLevel;

    // 레벨이 바뀔 때 호출된다. 인자는 바뀐 뒤의 레벨이다.
    public static event Action<int> Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Level = FirstLevel;
        Changed = null;
    }

    // 저장된 레벨로 바꾼다. 1보다 작으면(필드가 없던 옛 저장 파일은 0) 1레벨로 읽는다.
    public static void Load(int level)
    {
        SetLevel(Mathf.Max(FirstLevel, level));
    }

    // 다음 레벨 비용. 최대 레벨이면 -1이다.
    public static int GetNextCost(StorageSettings settings)
    {
        if (settings == null || !settings.BagLevels.TryGet(Level + 1, out BagLevelData next))
        {
            return -1;
        }

        return next.Cube;
    }

    public static bool CanLevelUp(StorageSettings settings)
    {
        int cost = GetNextCost(settings);
        return cost >= 0 && CubeWallet.CanAfford(cost);
    }

    // 큐브를 써서 한 레벨 올린다. 최대 레벨이거나 큐브가 모자라면 아무것도 바꾸지 않고 false를 반환한다.
    // 큐브가 줄면 RoundManager가 저장한다.
    public static bool TryLevelUp(StorageSettings settings)
    {
        int cost = GetNextCost(settings);
        if (cost < 0 || !CubeWallet.TrySpend(cost))
        {
            return false;
        }

        SetLevel(Level + 1);
        return true;
    }

    private static void SetLevel(int level)
    {
        if (Level == level)
        {
            return;
        }

        Level = level;
        Changed?.Invoke(Level);
    }
}
