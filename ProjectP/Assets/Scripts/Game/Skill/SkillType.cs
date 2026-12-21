// 속성 블록이 가지는 공격 스킬 종류. ⚔️ 스킬 문서의 공격 스킬을 따른다.
// 지형은 기획상 보류되어 제외한다. 탄환, 파동은 BulletShooter가, 지원은 SupportShooter가 맡는다.
// 저장 파일에는 이름으로 저장되므로, 이름을 바꾸면 BlockSaveData에 옛 이름을 이어 주어야 한다.
public enum SkillType
{
    None,        // 스킬 없음(스탯 블록)
    Bullet,      // 탄환
    Wave,        // 파동. 플레이어 위치에서 빈 고리가 퍼져 나간다. 옛 이름은 AreaBullet(광역 탄환), Area(광역 지대)이다.
    Support,     // 지원
}
