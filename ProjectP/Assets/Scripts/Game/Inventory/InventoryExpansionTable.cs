using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// 인벤토리 확장 CSV를 읽은 표. 🎒 인벤토리 2장을 따른다.
// 첫 줄은 머리글(Expansion,Cube)이다. 빈 줄과 #으로 시작하는 줄은 무시한다.
// 확장 횟수는 1부터 빠짐없이 이어져야 하며, 빠진 횟수가 있으면 그 앞까지만 쓴다. 마지막 확장 횟수가 최대 확장 횟수이다.
public class InventoryExpansionTable
{
    private const int ExpansionColumn = 0;
    private const int CubeColumn = 1;

    // 확장 횟수 -> 필요 큐브
    private readonly SortedDictionary<int, int> costs = new SortedDictionary<int, int>();
    private readonly List<string> errors = new List<string>();
    private readonly List<string> warnings = new List<string>();

    public IReadOnlyList<string> Errors => errors;
    public IReadOnlyList<string> Warnings => warnings;
    // 할 수 있는 최대 확장 횟수. 표가 비어 있으면 0이다.
    public int MaxExpansions { get; private set; }

    public static InventoryExpansionTable Parse(TextAsset csv)
    {
        if (csv == null)
        {
            Debug.LogError("인벤토리 확장 CSV가 연결되지 않았습니다. 인벤토리를 확장할 수 없습니다.");
            return new InventoryExpansionTable();
        }

        InventoryExpansionTable table = Parse(csv.text, csv.name);
        foreach (string error in table.errors)
        {
            Debug.LogError(error, csv);
        }

        foreach (string warning in table.warnings)
        {
            Debug.LogWarning(warning, csv);
        }

        return table;
    }

    // 콘솔에 로그를 남기지 않고 Errors, Warnings에 모은다.
    public static InventoryExpansionTable Parse(string text, string sourceName = "InventoryExpansionTable")
    {
        var table = new InventoryExpansionTable();
        string[] lines = (text ?? string.Empty).Split('\n');

        // 0번 줄은 머리글
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("#"))
            {
                continue;
            }

            string[] cells = line.Split(',');
            if (cells.Length < 2
                || !int.TryParse(cells[ExpansionColumn].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int expansion)
                || !int.TryParse(cells[CubeColumn].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int cube))
            {
                table.errors.Add($"{sourceName} {i + 1}번째 줄: 확장 횟수와 필요 큐브는 정수여야 합니다. ({line})");
                continue;
            }

            if (expansion < 1 || cube < 0)
            {
                table.errors.Add($"{sourceName} {i + 1}번째 줄: 확장 횟수는 1 이상, 필요 큐브는 0 이상이어야 합니다. ({line})");
                continue;
            }

            if (table.costs.ContainsKey(expansion))
            {
                table.warnings.Add($"{sourceName} {i + 1}번째 줄: 확장 {expansion}회가 중복되어 나중 값으로 덮어씁니다.");
            }

            table.costs[expansion] = cube;
        }

        table.Validate(sourceName);
        return table;
    }

    private void Validate(string sourceName)
    {
        int expected = 1;
        foreach (int expansion in costs.Keys)
        {
            if (expansion != expected)
            {
                warnings.Add($"{sourceName}: 확장 {expected}회가 없어 {expected - 1}회까지만 확장할 수 있습니다.");
                break;
            }

            expected++;
        }

        MaxExpansions = expected - 1;
        if (MaxExpansions == 0)
        {
            errors.Add($"{sourceName}: 확장 데이터가 없습니다.");
        }
    }

    // expansion번째 확장에 필요한 큐브. 최대 확장 횟수를 넘으면 false이다.
    public bool TryGetCost(int expansion, out int cubes)
    {
        cubes = 0;
        return expansion >= 1 && expansion <= MaxExpansions && costs.TryGetValue(expansion, out cubes);
    }
}
