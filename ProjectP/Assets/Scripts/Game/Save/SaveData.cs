using System;
using System.Collections.Generic;

// 자동 저장되는 진행 상황과 블록. JsonUtility로 직렬화하므로 필드는 public이다.
// 라운드가 끝날 때, 그리고 큐브 보유량이 바뀌거나 블록을 분해했을 때 RoundManager가 저장한다.
[Serializable]
public class SaveData
{
    // 다음에 시작할 스테이지, 라운드. 0이면 저장된 진행이 없는 것으로 보고 첫 라운드부터 시작한다.
    public int stage;
    public int round;
    // 최고 도달 스테이지, 라운드(시작해 본 가장 앞선 라운드). 사망하면 이 라운드의 이전 라운드로 간다.
    // 이 필드가 생기기 전 저장 파일은 0이며, RoundManager가 시작할 때 현재 라운드로 채운다.
    public int bestStage;
    public int bestRound;
    // 보스(마지막 라운드)를 한 번이라도 처치한 스테이지. 최초 처치 보상은 한 번만 준다.
    public List<int> bossClearedStages = new List<int>();
    // 가지고 있는 큐브. 이 필드가 생기기 전 저장 파일은 0이다.
    public int cubes;
    // 인벤토리 확장 횟수. 이 필드가 생기기 전 저장 파일은 0(확장 안 함)이다.
    public int inventoryExpansions;
    // 가방 레벨. 이 필드가 생기기 전 저장 파일은 0이며 1레벨로 읽는다.
    public int bagLevel;
    // 가지고 있는 블록(창고, 가방). 병합 슬롯에 올려 둔 블록은 창고에 있는 것으로 저장한다.
    public List<BlockSaveData> blocks = new List<BlockSaveData>();

    public bool HasProgress => stage > 0 && round > 0;
    public bool HasBest => bestStage > 0 && bestRound > 0;

    public bool IsBossCleared(int stageNumber) => bossClearedStages.Contains(stageNumber);
}