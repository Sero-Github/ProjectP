using UnityEngine;

// 블록 제작 규칙. 🧱 블록 제작 문서를 따른다.
// - 큐브가 충분하면 고른 옵션대로 블록을 만들어 창고에 넣는다. 블록을 만들지 못하면 큐브를 쓰지 않는다.
// - 창고가 최대 칸을 넘어도 넣는다. 제작 화면을 연 동안에도 전투가 이어져, 고르는 사이에 창고가 찰 수 있기 때문이다.
public static class BlockCrafter
{
    private static BlockCraftSettings Settings
    {
        get
        {
            BlockManager manager = BlockManager.Instance;
            return manager != null && manager.Settings != null ? manager.Settings.CraftSettings : null;
        }
    }

    // 필요한 큐브. 종류를 고르지 않았거나 설정 에셋이 없으면 -1이다.
    public static int GetCost(BlockCraftRequest request)
    {
        BlockCraftSettings settings = Settings;
        return settings != null && request.Kind.HasValue ? settings.GetCost(request) : -1;
    }

    public static bool CanCraft(BlockCraftRequest request)
    {
        int cost = GetCost(request);
        return cost >= 0 && CubeWallet.CanAfford(cost);
    }

    // 제작한 블록. 제작하지 못했으면 null이며 아무것도 바뀌지 않는다.
    public static Block Craft(BlockCraftRequest request, Storage storage)
    {
        if (storage == null || !CanCraft(request))
        {
            return null;
        }

        int cost = GetCost(request);
        Block block = BlockManager.Instance.CreateCraftedBlock(request);
        if (block == null)
        {
            return null;
        }

        storage.AddBlock(block);
        CubeWallet.TrySpend(cost);

        // 비용이 0이면 큐브가 바뀌지 않아 저장되지 않으므로 직접 요청한다.
        if (RoundManager.Instance != null)
        {
            RoundManager.Instance.RequestSave();
        }

        return block;
    }
}
