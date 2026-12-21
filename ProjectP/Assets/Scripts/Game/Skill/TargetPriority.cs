// 공격 스킬이 어떤 적을 먼저 공격할지 정하는 타격 우선순위. ⚔️ 스킬 문서 4장을 따른다.
// 스킬 블록이 드롭될 때 정해지며, 플레이어는 바꿀 수 없다. 저장 파일에는 이름으로 저장한다.
// 선언 순서가 동점 순서다. 같은 스킬·속성 블록의 우선순위별 점수 합계가 같으면 앞에 선언된 쪽을 쓴다(📦 가방 2장).
public enum TargetPriority
{
    Nearest,    // 가까운 적: 가장 가까운 적. 탄환은 플레이어에서, 지원은 크리쳐에서 잰다
    Farthest,   // 멀리 있는 적: 플레이어에게서 가장 먼 적 (탄환·지원 모두 플레이어에서 잰다)
    HighestHp,  // 체력 높은 적: 최대 HP가 가장 높은 적. 같으면 가까운 적(거리 기준은 근거리와 같다)
}

// 탄환과 지원 크리쳐가 같은 기준으로 적을 고르도록 비교 규칙을 한 곳에 둔다.
public static class TargetPriorityRules
{
    // a가 b보다 먼저 노릴 적이면 음수. 거리는 제곱 거리여도 된다. 위협 우선은 최대 HP가 같으면 가까운 적이 먼저다.
    public static int Compare(TargetPriority priority, float distanceA, int maxHpA, float distanceB, int maxHpB)
    {
        switch (priority)
        {
            case TargetPriority.Farthest:
                return distanceB.CompareTo(distanceA);
            case TargetPriority.HighestHp:
                return maxHpA != maxHpB ? maxHpB.CompareTo(maxHpA) : distanceA.CompareTo(distanceB);
            default:
                return distanceA.CompareTo(distanceB);
        }
    }
}
