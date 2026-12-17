using System.Collections.Generic;
using UnityEngine;

// 액티브 블록 모양(4칸 17종, 5칸 33종). 🧱 블록 문서 3장 블록 종류 그림의 순서를 따른다.
// 블록 번호는 1~3칸 9종 다음인 10부터 매긴다(4칸 10~26, 5칸 27~59). 저장 파일은 이 번호로 모양을 다시 찾는다.
// 1~3칸 블록은 BlockShape 프리팹으로 두지만, 액티브 블록은 종류가 많아 칸 배열로 정의한다.
// 한 줄이 3칸이고 '/'로 줄을 나눈다. X는 칸, .은 빈칸이며 코어는 읽는 순서로 첫 칸(가장 위 줄의 가장 왼쪽 칸)이다.
public static class ActiveBlockShapes
{
    public const int FirstBlockId = 10;

    private static readonly string[] Patterns =
    {
        // 4칸 (블록 번호 10~26)
        "XX./.XX/...", ".X./XX./X..", ".XX/XX./...", "X../XX./.X.", ".X./XXX/...", "X../XX./X..", "XXX/.X./...", ".X./XX./.X.",
        "..X/XXX/...", "X../X../XX.", "XXX/X../...", "XX./.X./.X.", "X../XXX/...", "XX./X../X..", "XXX/..X/...", ".X./.X./XX.",
        "XX./XX./...",
        // 5칸 (블록 번호 27~59)
        ".XX/XX./.X.", ".X./XXX/..X", ".X./.XX/XX.", "X../XXX/.X.", ".X./XX./.XX", ".X./XXX/X..", "XX./.XX/.X.", "..X/XXX/.X.",
        "XX./XX./X..", "XXX/.XX/...", ".X./XX./XX.", "XX./XXX/...", "XX./XX./.X.", ".XX/XXX/...", "X../XX./XX.", "XXX/XX./...",
        "XXX/.X./.X.", "..X/XXX/..X", ".X./.X./XXX", "X../XXX/X..", "XXX/X.X/...", "XX./.X./XX.", "X.X/XXX/...", "XX./X../XX.",
        // 이 줄의 4번째(블록 번호 52)는 문서 그림에서 1번째와 같은 모양(XXX/X../X..)으로 그려진 오타라, 빠진 V자 회전(..X/..X/XXX)으로 바꿨다.
        "XXX/X../X..", "XXX/..X/..X", "X../X../XXX", "..X/..X/XXX", "X../XX./.XX", ".XX/XX./X..", "XX./.XX/..X", "..X/.XX/XX.",
        ".X./XXX/.X.",
    };

    public static int Count => Patterns.Length;

    public static bool IsActiveBlockId(int blockId)
    {
        int index = blockId - FirstBlockId;
        return index >= 0 && index < Patterns.Length;
    }

    // index(0부터) 모양의 칸 목록과 코어 칸. 좌상단이 (0,0)이고 y는 아래쪽이 +이다.
    public static List<Vector2Int> GetCells(int index, out Vector2Int coreCell)
    {
        var cells = new List<Vector2Int>(5);
        coreCell = Vector2Int.zero;
        if (index < 0 || index >= Patterns.Length)
        {
            return cells;
        }

        string[] rows = Patterns[index].Split('/');
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                if (rows[y][x] == 'X')
                {
                    cells.Add(new Vector2Int(x, y));
                }
            }
        }

        // 빈 첫 줄·첫 열이 있으면 좌상단으로 당긴다.
        int minX = int.MaxValue, minY = int.MaxValue;
        foreach (Vector2Int cell in cells)
        {
            minX = Mathf.Min(minX, cell.x);
            minY = Mathf.Min(minY, cell.y);
        }

        for (int i = 0; i < cells.Count; i++)
        {
            cells[i] -= new Vector2Int(minX, minY);
        }

        coreCell = cells.Count > 0 ? cells[0] : Vector2Int.zero;
        return cells;
    }
}
