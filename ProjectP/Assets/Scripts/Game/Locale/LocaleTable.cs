using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// 로케일 키로 화면 문구를 찾는 표. 💬 로케일 키 문서를 따른다.
// - 표 파일은 Assets/Resources/LocaleTable.csv이며, 씬 참조 없이 어디서든 LocaleTable.Get(키)로 쓴다. 처음 쓸 때 한 번 읽는다.
// - 첫 줄은 머리글이다. Key 열과 언어 열(ko 등)을 머리글 이름으로 찾으며, 그 밖의 열(Note 등)은 무시한다.
// - 빈 줄과 #으로 시작하는 줄은 무시한다. 쉼표가 든 문구는 큰따옴표로 감싸고, 문구 안의 큰따옴표는 ""로 쓴다.
// - 문구 안의 \n은 줄바꿈으로 바꾼다.
// - 키가 없으면 키 이름을 그대로 돌려주고 경고를 한 번 남긴다. 화면에 키가 보이면 표에 빠진 것이다.
public static class LocaleTable
{
    public const string ResourcePath = "LocaleTable";
    public const string DefaultLanguage = "ko";

    private const string KeyColumn = "Key";

    private static Dictionary<string, string> texts;
    private static readonly HashSet<string> missingKeys = new HashSet<string>();
    private static string language = DefaultLanguage;

    // 언어가 바뀌면 호출된다. LocalizedText가 글자를 다시 채운다.
    public static event Action LanguageChanged;

    // 지금 언어. 바꾸면 다음 Get에서 표를 다시 읽는다.
    public static string Language
    {
        get => language;
        set
        {
            if (string.IsNullOrEmpty(value) || value == language)
            {
                return;
            }

            language = value;
            texts = null;
            missingKeys.Clear();
            LanguageChanged?.Invoke();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        texts = null;
        missingKeys.Clear();
        language = DefaultLanguage;
        LanguageChanged = null;
    }

    public static string Get(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return string.Empty;
        }

        EnsureLoaded();
        if (texts.TryGetValue(key, out string text))
        {
            return text;
        }

        if (missingKeys.Add(key))
        {
            Debug.LogWarning($"LocaleTable에 {key} 키가 없습니다. ({language})");
        }

        return key;
    }

    // 문구를 string.Format의 서식으로 쓴다. 예: "큐브 {0:N0}개"
    public static string Format(string key, params object[] args)
    {
        return string.Format(Get(key), args);
    }

    public static bool Contains(string key)
    {
        EnsureLoaded();
        return key != null && texts.ContainsKey(key);
    }

    private static void EnsureLoaded()
    {
        if (texts != null)
        {
            return;
        }

        var csv = Resources.Load<TextAsset>(ResourcePath);
        if (csv == null)
        {
            Debug.LogError($"Resources/{ResourcePath}.csv를 찾지 못했습니다. 로케일 키가 그대로 표시됩니다.");
            texts = new Dictionary<string, string>();
            return;
        }

        texts = Parse(csv.text, language, csv.name, out List<string> errors);
        foreach (string error in errors)
        {
            Debug.LogError(error, csv);
        }
    }

    // 콘솔에 로그를 남기지 않고 errors에 모은다.
    public static Dictionary<string, string> Parse(string text, string lang, string sourceName, out List<string> errors)
    {
        errors = new List<string>();
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        string[] lines = (text ?? string.Empty).Replace("\r", string.Empty).Split('\n');
        if (lines.Length == 0)
        {
            errors.Add($"{sourceName}: 내용이 없습니다.");
            return result;
        }

        List<string> header = SplitLine(lines[0]);
        int keyColumn = header.FindIndex(cell => cell.Trim() == KeyColumn);
        int textColumn = header.FindIndex(cell => cell.Trim() == lang);
        if (keyColumn < 0 || textColumn < 0)
        {
            errors.Add($"{sourceName}: 머리글에 {KeyColumn} 열과 {lang} 열이 있어야 합니다. ({lines[0]})");
            return result;
        }

        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith("#"))
            {
                continue;
            }

            List<string> cells = SplitLine(line);
            if (cells.Count <= Math.Max(keyColumn, textColumn))
            {
                errors.Add($"{sourceName} {i + 1}번째 줄: 열이 부족합니다. ({line})");
                continue;
            }

            string key = cells[keyColumn].Trim();
            if (key.Length == 0)
            {
                continue;
            }

            if (result.ContainsKey(key))
            {
                errors.Add($"{sourceName} {i + 1}번째 줄: {key} 키가 중복되어 나중 값으로 덮어씁니다.");
            }

            result[key] = cells[textColumn].Replace("\\n", "\n");
        }

        return result;
    }

    // 쉼표로 나눈다. 큰따옴표로 감싼 칸 안의 쉼표는 나누지 않고, ""는 큰따옴표 하나로 읽는다.
    private static List<string> SplitLine(string line)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        cell.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else
                {
                    cell.Append(c);
                }
            }
            else if (c == '"')
            {
                quoted = true;
            }
            else if (c == ',')
            {
                cells.Add(cell.ToString());
                cell.Clear();
            }
            else
            {
                cell.Append(c);
            }
        }

        cells.Add(cell.ToString());
        return cells;
    }
}
