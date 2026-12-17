using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// 밸런스 테스트 씬의 세팅(몬스터 구성, 가방 블록 목록). Assets/Data/Test/에 이름별 JSON 파일로 저장한다.
// 열거형은 순서가 바뀌어도 읽을 수 있도록 이름으로 저장한다.
[Serializable]
public class BalanceTestPreset
{
    [Serializable]
    public class BlockData
    {
        public string kind;            // BlockKind 이름 (Stat, Skill, ActiveSkill)
        public string skill;           // SkillType 이름
        public string element;         // Element 이름
        public string targetPriority;  // TargetPriority 이름
        public string stat;            // StatType 이름
        public string activeSkill;     // ActiveSkillType 이름
        public int score;
    }

    public int stage;
    public int round;
    // EnemySpawnSettings 목록 순서의 몬스터 종류별 개수
    public List<int> counts = new List<int>();
    public float spawnDuration;
    public List<BlockData> blocks = new List<BlockData>();

    public const string Folder = "Data/Test";
    private const string Extension = ".json";

    // 프로젝트의 Assets/Data/Test 폴더. 테스트 씬은 에디터에서만 쓰므로 Application.dataPath(= Assets) 아래에 둔다.
    public static string FolderPath => Path.Combine(Application.dataPath, Folder);

    public static BlockData ToData(BalanceTestController.BlockSetting setting)
    {
        return new BlockData
        {
            kind = setting.Kind.ToString(),
            skill = setting.Skill.ToString(),
            element = setting.Element.ToString(),
            targetPriority = setting.Priority.ToString(),
            stat = setting.Stat.ToString(),
            activeSkill = setting.ActiveSkill.ToString(),
            score = setting.Score,
        };
    }

    public static BalanceTestController.BlockSetting FromData(BlockData data)
    {
        return new BalanceTestController.BlockSetting
        {
            Kind = ParseEnum(data.kind, BlockKind.Skill),
            Skill = ParseEnum(data.skill, SkillType.Bullet),
            Element = ParseEnum(data.element, Element.Red),
            Priority = ParseEnum(data.targetPriority, TargetPriority.Nearest),
            Stat = ParseEnum(data.stat, StatType.Attack),
            ActiveSkill = ParseEnum(data.activeSkill, ActiveSkillType.Heal),
            Score = data.score,
        };
    }

    // 파일 이름으로 쓸 수 없는 글자를 지운다. 남는 글자가 없으면 빈 문자열이다.
    public static string SanitizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        foreach (char c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c.ToString(), string.Empty);
        }

        return name.Trim();
    }

    // 저장된 프리셋 이름 목록(확장자 제외). 이름 순으로 정렬한다.
    public static List<string> ListNames()
    {
        var names = new List<string>();
        if (!Directory.Exists(FolderPath))
        {
            return names;
        }

        foreach (string file in Directory.GetFiles(FolderPath, "*" + Extension))
        {
            names.Add(Path.GetFileNameWithoutExtension(file));
        }

        names.Sort(StringComparer.Ordinal);
        return names;
    }

    public static bool Exists(string name)
    {
        return File.Exists(GetPath(name));
    }

    public static void Save(string name, BalanceTestPreset preset)
    {
        Directory.CreateDirectory(FolderPath);
        File.WriteAllText(GetPath(name), JsonUtility.ToJson(preset, true));
#if UNITY_EDITOR
        // Auto Refresh가 꺼져 있어도 프로젝트 창에 바로 보이도록 가져온다.
        UnityEditor.AssetDatabase.Refresh();
#endif
    }

    public static BalanceTestPreset Load(string name)
    {
        string path = GetPath(name);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonUtility.FromJson<BalanceTestPreset>(File.ReadAllText(path));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"프리셋 {name}을(를) 읽지 못했습니다: {e.Message}");
            return null;
        }
    }

    private static string GetPath(string name)
    {
        return Path.Combine(FolderPath, name + Extension);
    }

    private static T ParseEnum<T>(string value, T fallback) where T : struct
    {
        return !string.IsNullOrEmpty(value) && Enum.TryParse(value, out T result) ? result : fallback;
    }
}
