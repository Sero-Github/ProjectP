using UnityEditor;
using UnityEngine;

// 플레이 중 창고에 액티브 블록을 넣는 디버그 메뉴. 액티브 블록은 보스 최초 처치와 1% 드롭으로만 얻어 시험하기 어렵기 때문에 둔다.
// 창고 최대 칸을 넘더라도 넣는다. 모양은 4·5칸 50종 중 랜덤이다.
public static class ActiveBlockMenu
{
    private const string MenuRoot = "ProjectP/Debug/Add Active Block/";

    [MenuItem(MenuRoot + "Heal")]
    private static void AddHeal()
    {
        Add(ActiveSkillType.Heal);
    }

    [MenuItem(MenuRoot + "Bomb")]
    private static void AddBomb()
    {
        Add(ActiveSkillType.Bomb);
    }

    [MenuItem(MenuRoot + "Heal", true)]
    [MenuItem(MenuRoot + "Bomb", true)]
    private static bool CanAdd()
    {
        return Application.isPlaying && Storage.Instance != null && BlockManager.Instance != null;
    }

    private static void Add(ActiveSkillType skill)
    {
        if (!CanAdd())
        {
            Debug.LogWarning("플레이 중 Game 씬에서 인벤토리를 한 번 연 뒤에 쓸 수 있습니다.");
            return;
        }

        ActiveSkillBlock block = BlockManager.Instance.CreateActiveBlock(skill);
        if (block == null)
        {
            return;
        }

        Storage.Instance.AddBlock(block);
        if (RoundManager.Instance != null)
        {
            RoundManager.Instance.RequestSave();
        }

        Debug.Log($"창고에 액티브 블록 추가: {skill}, 점수 {block.Score}, Lv.{BlockInfoText.GetActiveLevel(block)}");
    }
}
