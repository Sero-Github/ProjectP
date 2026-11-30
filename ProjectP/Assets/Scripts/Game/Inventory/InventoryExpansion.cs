using System;
using UnityEngine;

// 인벤토리를 확장한 횟수. 인벤토리 패널이 꺼져 있어도 값이 있어야 해서 CubeWallet처럼 정적 클래스로 둔다.
// 확장 처리(큐브 사용, 최대 확장 검사)는 Storage.TryExpand가 맡고, 저장과 불러오기는 RoundManager가 SaveData.inventoryExpansions로 맡는다.
public static class InventoryExpansion
{
    public static int Count { get; private set; }

    // 확장 횟수가 바뀔 때 호출된다. 인자는 바뀐 뒤의 횟수이다.
    public static event Action<int> Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Count = 0;
        Changed = null;
    }

    // 저장된 횟수로 바꾼다. 음수는 0으로 읽는다.
    public static void Load(int count)
    {
        SetCount(Mathf.Max(0, count));
    }

    public static void Increase()
    {
        SetCount(Count + 1);
    }

    private static void SetCount(int count)
    {
        if (Count == count)
        {
            return;
        }

        Count = count;
        Changed?.Invoke(Count);
    }
}
