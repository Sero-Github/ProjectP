using System;
using System.Collections.Generic;
using UnityEngine;

// 드롭 블록의 스킬·속성 해금 시점. 🏰 스테이지 6장을 따른다. 기획자가 이 에셋만 수정해 해금 순서를 바꾼다.
// 시점은 인게임에 표기되는 스테이지 - 라운드이다. (예: 2 - 3은 2스테이지 3라운드)
// 최고 도달 라운드가 해금 시점과 같거나 앞서 있으면 해금된다. 그래서 이전 라운드로 돌아가도 계속 드롭된다.
// 표에 없는 스킬·속성은 해금되지 않는다. 인스펙터에서는 BlockUnlockSettingsEditor가 한 줄에 한 시점씩 그린다.
[CreateAssetMenu(fileName = "BlockUnlockSettings", menuName = "ProjectP/Block/Block Unlock Settings")]
public class BlockUnlockSettings : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [Min(1)] public int stage = 1;
        [Min(1)] public int round = 1;
        // 이 시점에 해금할 스킬과 속성. 없으면 None이다.
        public SkillType skill;
        public Element element;
    }

    // BlockUnlockSettingsEditor가 SerializedProperty로 찾을 필드 이름.
    public const string EntriesField = nameof(entries);

    [SerializeField] private List<Entry> entries = new List<Entry>();

    public IReadOnlyList<Entry> Entries => entries;

    // 최고 도달 라운드(bestStage - bestRound)까지 해금된 스킬과 속성을 목록에 채운다.
    public void GetUnlocked(int bestStage, int bestRound, List<SkillType> skills, List<Element> elements)
    {
        skills.Clear();
        elements.Clear();

        foreach (Entry entry in entries)
        {
            if (StageTable.Compare(bestStage, bestRound, entry.stage, entry.round) < 0)
            {
                continue;
            }

            // 같은 종류를 두 번 적어도 뽑힐 확률이 늘지 않게 한 번만 넣는다.
            if (entry.skill != SkillType.None && !skills.Contains(entry.skill))
            {
                skills.Add(entry.skill);
            }

            if (entry.element != Element.None && !elements.Contains(entry.element))
            {
                elements.Add(entry.element);
            }
        }
    }
}
