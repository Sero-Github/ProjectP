using System;
using UnityEngine;

// 플레이어가 가진 큐브. 💎 큐브 문서를 따른다.
// - 블록 분해로만 얻고, 블록 병합, 블록 강화, 블록 제작, 가방 레벨업, 인벤토리 확장에 쓴다.
// - 씬 오브젝트 없이 어디서나 쓰도록 정적 클래스로 둔다. 저장과 불러오기는 RoundManager가 SaveData.cubes로 맡는다.
public static class CubeWallet
{
    public static int Amount { get; private set; }

    // 보유량이 바뀔 때 호출된다. 인자는 바뀐 뒤의 보유량이다.
    public static event Action<int> Changed;

    // 도메인 리로드를 끈 채 플레이 모드에 들어가도 이전 플레이의 보유량과 구독이 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Amount = 0;
        Changed = null;
    }

    // 저장된 보유량으로 바꾼다. 음수는 0으로 읽는다.
    public static void Load(int amount)
    {
        SetAmount(Mathf.Max(0, amount));
    }

    public static void Add(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        // 보유량이 int 범위를 넘지 않게 한다.
        long total = (long)Amount + amount;
        SetAmount(total > int.MaxValue ? int.MaxValue : (int)total);
    }

    public static bool CanAfford(int cost)
    {
        return cost <= 0 || Amount >= cost;
    }

    // 큐브가 충분하면 쓰고 true를 반환한다. 부족하면 쓰지 않고 false를 반환한다.
    public static bool TrySpend(int cost)
    {
        if (cost <= 0)
        {
            return true;
        }

        if (Amount < cost)
        {
            return false;
        }

        SetAmount(Amount - cost);
        return true;
    }

    private static void SetAmount(int amount)
    {
        if (Amount == amount)
        {
            return;
        }

        Amount = amount;
        Changed?.Invoke(Amount);
    }
}
