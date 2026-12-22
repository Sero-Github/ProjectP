using System;
using System.Collections.Generic;
using UnityEngine;

// 스테이지 CSV에 없는 이후 스테이지의 몬스터 수를 정하는 증가율. RoundSettings에 연결하며 StageTable이 쓴다.
// CSV의 마지막 스테이지를 기준으로, 같은 라운드의 몬스터 수에 배율을 곱한다. 소수점 이하는 버린다.
// 배율 = 1 + 증가율 * (스테이지 - CSV 마지막 스테이지). 유형별 최대 배율을 넘지 않는다.
[CreateAssetMenu(fileName = "StageGrowthSettings", menuName = "ProjectP/Stage/Stage Growth Settings")]
public class StageGrowthSettings : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [Tooltip("몬스터 유형. 스테이지 CSV 머리글의 열 이름과 같아야 합니다. (예: Circle)")]
        public string enemyId;

        [Tooltip("스테이지당 증가율(%). CSV 마지막 스테이지에서 한 스테이지 넘어갈 때마다 기준 수의 이 비율만큼 늘어납니다. 0이면 늘지 않습니다.")]
        [Min(0f)]
        public float growthPercent = 10f;

        [Tooltip("최대 배율. 몬스터 수가 기준 수의 이 배율을 넘지 않습니다.")]
        [Min(1f)]
        public float maxMultiplier = 3f;
    }

    [Tooltip("유형별 증가율. 목록에 없는 유형은 CSV 마지막 스테이지와 같은 수로 나옵니다.")]
    [SerializeField] private List<Entry> entries = new List<Entry>();

    public bool HasEntry(string enemyId) => Find(enemyId) != null;

    // baseCount는 CSV 마지막 스테이지의 수, stagesPast는 그 스테이지에서 넘어간 스테이지 수이다.
    public int GetCount(string enemyId, int baseCount, int stagesPast)
    {
        Entry entry = Find(enemyId);
        if (entry == null || stagesPast <= 0)
        {
            return baseCount;
        }

        double multiplier = Math.Min(1.0 + entry.growthPercent * 0.01 * stagesPast, Math.Max(1.0, entry.maxMultiplier));
        // 80 * 1.1이 87.999...로 계산되어 87이 되지 않도록 작은 오차를 더한다.
        return (int)Math.Floor(baseCount * multiplier + 0.0001);
    }

    // 대소문자는 구분하지 않는다. 같은 id가 여러 개면 처음 항목을 쓴다.
    private Entry Find(string enemyId)
    {
        foreach (Entry entry in entries)
        {
            if (entry != null && string.Equals(entry.enemyId?.Trim(), enemyId, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }
}
