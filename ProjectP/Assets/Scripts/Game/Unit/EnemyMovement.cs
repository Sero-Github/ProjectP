// 몬스터 이동 방식. 👿 몬스터 문서 2-2 표의 이동 방식과 4장을 따른다.
public enum EnemyMovement
{
    Straight,  // 플레이어를 향해 직선 이동 (원형, 사각형, 오각형)
    Diagonal,  // 직선으로 오다가 주기마다 비스듬히 일정 거리를 이동 (삼각형)
}

// 사각형 몬스터가 주변 몬스터에게 거는 범위 버프. 👿 몬스터 문서 4-3을 따른다.
// 저장하지 않으며, 값 순서는 버프 아이콘을 나란히 놓는 순서이다.
public enum EnemyBuffType
{
    None,       // 버프 없음
    MoveSpeed,  // 이동 속도 증가
    Defense,    // 방어력 증가
}
