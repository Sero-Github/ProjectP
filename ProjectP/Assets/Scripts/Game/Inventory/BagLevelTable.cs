using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// 가방 레벨 한 줄. Cube는 이 레벨로 올릴 때 드는 큐브이고, Sizes는 가방별 해금 크기(가로, 세로)이다. 없는 가방은 (0, 0)이다.
public class BagLevelData
{
    public int Level { get; }
    public int Cube { get; }
    public IReadOnlyList<Vector2Int> Sizes { get; }
    public int BagCount { get; }

    public BagLevelData(int level, int cube, Vector2Int[] sizes)
    {
        Level = level;
        Cube = cube;
        Sizes = sizes;

        int count = 0;
        foreach (var size in sizes)
        {
            if (size.x > 0 && size.y > 0)
            {
                count++;
            }
        }

        BagCount = count;
    }

    // bagIndex번째 가방의 해금 크기. 없는 가방이면 (0, 0)이다.
    public Vector2Int GetSize(int bagIndex)
    {
        return bagIndex >= 0 && bagIndex < Sizes.Count ? Sizes[bagIndex] : Vector2Int.zero;
    }
}

// 가방 레벨 CSV를 읽은 표. 📦 가방 2장을 따른다.
// 열: Level, Cube, Bag1W, Bag1H, Bag2W, Bag2H, Bag3W, Bag3H. 첫 줄은 머리글이고, 빈 줄과 #으로 시작하는 줄은 무시한다.
// 검사: 레벨은 1부터 빠짐없이 이어진다. 가방 하나는 최대 크기(7×5)를 넘지 않는다. 앞 가방 없이 뒤 가방만 있을 수 없다.
//       레벨이 올라도 가방 크기가 줄지 않는다(줄면 배치한 블록이 잠긴 칸에 남는다).
// 규칙을 어긴 줄은 쓰지 않고, 그 앞 레벨까지만 쓴다.
public class BagLevelTable
{
    private const int FirstBagColumn = 2;

    private readonly List<BagLevelData> levels = new List<BagLevelData>();
    private readonly List<string> errors = new List<string>();

    public IReadOnlyList<string> Errors => errors;
    public int MaxLevel => levels.Count;

    public static BagLevelTable Parse(TextAsset csv, int maxBags, Vector2Int maxSize)
    {
        if (csv == null)
        {
            Debug.LogError("가방 레벨 CSV가 연결되지 않았습니다. 가방은 기본 크기 하나로 동작합니다.");
            return new BagLevelTable();
        }

        BagLevelTable table = Parse(csv.text, maxBags, maxSize, csv.name);
        foreach (string error in table.errors)
        {
            Debug.LogError(error, csv);
        }

        return table;
    }

    // 콘솔에 로그를 남기지 않고 Errors에 모은다.
    public static BagLevelTable Parse(string text, int maxBags, Vector2Int maxSize, string sourceName = "BagLevelTable")
    {
        var table = new BagLevelTable();
        string[] lines = (text ?? string.Empty).Split('\n');
        int columnCount = FirstBagColumn + maxBags * 2;

        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("#"))
            {
                continue;
            }

            string where = $"{sourceName} {i + 1}번째 줄";
            string[] cells = line.Split(',');
            if (cells.Length < columnCount)
            {
                table.errors.Add($"{where}: 열이 {columnCount}개 필요합니다. 이 줄부터 쓰지 않습니다. ({line})");
                break;
            }

            var values = new int[columnCount];
            bool parsed = true;
            for (int c = 0; c < columnCount; c++)
            {
                parsed &= int.TryParse(cells[c].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out values[c]);
            }

            if (!parsed)
            {
                table.errors.Add($"{where}: 정수가 아닌 값이 있습니다. 이 줄부터 쓰지 않습니다. ({line})");
                break;
            }

            var sizes = new Vector2Int[maxBags];
            for (int b = 0; b < maxBags; b++)
            {
                sizes[b] = new Vector2Int(values[FirstBagColumn + b * 2], values[FirstBagColumn + b * 2 + 1]);
            }

            var data = new BagLevelData(values[0], values[1], sizes);
            if (!table.Validate(data, maxSize, where, out string error))
            {
                table.errors.Add($"{error} 이 줄부터 쓰지 않습니다. ({line})");
                break;
            }

            table.levels.Add(data);
        }

        if (table.levels.Count == 0)
        {
            table.errors.Add($"{sourceName}: 가방 레벨 데이터가 없습니다.");
        }

        return table;
    }

    private bool Validate(BagLevelData data, Vector2Int maxSize, string where, out string error)
    {
        int expected = levels.Count + 1;
        if (data.Level != expected)
        {
            error = $"{where}: {expected}레벨이 와야 합니다.";
            return false;
        }

        if (data.Cube < 0)
        {
            error = $"{where}: 필요 큐브는 0 이상이어야 합니다.";
            return false;
        }

        BagLevelData previous = levels.Count > 0 ? levels[levels.Count - 1] : null;
        bool closed = false;
        for (int b = 0; b < data.Sizes.Count; b++)
        {
            Vector2Int size = data.Sizes[b];
            bool open = size.x > 0 && size.y > 0;
            if (!open && (size.x != 0 || size.y != 0))
            {
                error = $"{where}: 가방 {b + 1}의 가로, 세로는 둘 다 0이거나 둘 다 1 이상이어야 합니다.";
                return false;
            }

            if (open && closed)
            {
                error = $"{where}: 가방 {b}이 없는데 가방 {b + 1}이 있습니다.";
                return false;
            }

            closed |= !open;
            if (size.x > maxSize.x || size.y > maxSize.y)
            {
                error = $"{where}: 가방 {b + 1}의 크기 {size.x}×{size.y}가 최대 {maxSize.x}×{maxSize.y}를 넘습니다.";
                return false;
            }

            if (previous != null)
            {
                Vector2Int before = previous.GetSize(b);
                if (size.x < before.x || size.y < before.y)
                {
                    error = $"{where}: 가방 {b + 1}이 이전 레벨({before.x}×{before.y})보다 작아집니다.";
                    return false;
                }
            }
        }

        error = null;
        return true;
    }

    public bool TryGet(int level, out BagLevelData data)
    {
        data = level >= 1 && level <= levels.Count ? levels[level - 1] : null;
        return data != null;
    }
}
