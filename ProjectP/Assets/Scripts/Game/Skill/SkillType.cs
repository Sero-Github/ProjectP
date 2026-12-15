// 속성 블록이 가지는 공격 스킬 종류. ⚔️ 스킬 문서의 공격 스킬을 따른다.
// 지형은 기획상 보류되어 제외한다. 탄환, 광역 지대는 BulletShooter가, 지원은 SupportShooter가 맡는다.
// 저장 파일에는 이름으로 저장되므로, 이름을 바꾸면 BlockSaveData에 옛 이름을 이어 주어야 한다.
public enum SkillType
{
    None,        // 스킬 없음(스탯 블록)
    Bullet,      // 탄환
    Area,        // 광역 지대. 플레이어 위치에 공격 지대를 만든다. 옛 이름은 AreaBullet(광역 탄환)이다.
    Support,     // 지원
}
