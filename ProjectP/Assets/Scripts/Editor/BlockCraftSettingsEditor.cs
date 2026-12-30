using System;
using UnityEditor;
using UnityEngine;

// BlockCraftSettings를 비용 배율, 무작위 확률, 비용 미리보기로 나눠 보여준다. 가중치를 고치면 확률(%)이 바로 바뀐다.
[CustomEditor(typeof(BlockCraftSettings))]
public class BlockCraftSettingsEditor : Editor
{
    private const float LabelWidth = 170f;
    private const float ValueWidth = 70f;
    private const float Gap = 8f;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("비용", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("제작 비용 = 기본 비용 × 고른 옵션의 배율을 모두 곱한 값(마지막에 반올림)\n1을 입력하면 그 옵션은 추가 비용이 없습니다.", MessageType.None);
        DrawField(BlockCraftSettings.BaseCostField, "기본 비용 (큐브)");
        DrawField(BlockCraftSettings.StatMultiplierField, "스탯 선택 배율");
        DrawField(BlockCraftSettings.SkillMultiplierField, "스킬 선택 배율");
        DrawField(BlockCraftSettings.ElementMultiplierField, "속성 선택 배율");
        DrawField(BlockCraftSettings.PriorityMultiplierField, "타격 우선순위 선택 배율");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("무작위 확률", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "플레이어가 고르지 않은 옵션을 정할 때 씁니다. 가중치가 클수록 자주 나오고, 0이면 무작위로는 나오지 않습니다.\n" +
            "확률은 모두 해금했을 때의 값입니다. 해금 전 스킬·속성은 빼고 다시 나눕니다. 몬스터 드롭 확률은 바뀌지 않습니다.",
            MessageType.None);
        DrawCells(serializedObject.FindProperty(BlockCraftSettings.CellRowsField));
        DrawWeights("스탯", BlockCraftSettings.StatWeightsField, value => BlockInfoText.GetStatName((StatType)value));
        DrawWeights("스킬", BlockCraftSettings.SkillWeightsField, value => BlockInfoText.GetSkillName((SkillType)value));
        DrawWeights("속성", BlockCraftSettings.ElementWeightsField, value => BlockInfoText.GetElementName((Element)value));
        DrawWeights("타격 우선순위", BlockCraftSettings.PriorityWeightsField, value => BlockInfoText.GetTargetPriorityName((TargetPriority)value));

        serializedObject.ApplyModifiedProperties();
        DrawCostPreview((BlockCraftSettings)target);
    }

    private void DrawField(string field, string label)
    {
        EditorGUILayout.PropertyField(serializedObject.FindProperty(field), new GUIContent(label));
    }

    private static void DrawCells(SerializedProperty rows)
    {
        EditorGUILayout.Space();
        Rect header = EditorGUILayout.GetControlRect();
        EditorGUI.LabelField(Column(header, -1), "칸 수", EditorStyles.miniBoldLabel);
        EditorGUI.LabelField(Column(header, 0), "비용 배율", EditorStyles.centeredGreyMiniLabel);
        EditorGUI.LabelField(Column(header, 1), "가중치", EditorStyles.centeredGreyMiniLabel);
        EditorGUI.LabelField(Column(header, 2), "확률", EditorStyles.centeredGreyMiniLabel);

        float total = GetTotalWeight(rows);
        for (int i = 0; i < rows.arraySize; i++)
        {
            SerializedProperty row = rows.GetArrayElementAtIndex(i);
            SerializedProperty weight = row.FindPropertyRelative(nameof(BlockCraftSettings.CellRow.weight));
            Rect rect = EditorGUILayout.GetControlRect();
            EditorGUI.LabelField(Column(rect, -1), $"{row.FindPropertyRelative(nameof(BlockCraftSettings.CellRow.cells)).intValue}칸");
            DrawNumber(Column(rect, 0), row.FindPropertyRelative(nameof(BlockCraftSettings.CellRow.costMultiplier)));
            DrawNumber(Column(rect, 1), weight);
            EditorGUI.LabelField(Column(rect, 2), GetPercent(weight.floatValue, total, rows.arraySize), EditorStyles.centeredGreyMiniLabel);
        }

        DrawZeroWarning(total);
    }

    private void DrawWeights(string title, string field, Func<int, string> getName)
    {
        SerializedProperty rows = serializedObject.FindProperty(field);

        EditorGUILayout.Space();
        Rect header = EditorGUILayout.GetControlRect();
        EditorGUI.LabelField(Column(header, -1), title, EditorStyles.miniBoldLabel);
        EditorGUI.LabelField(Column(header, 0), "가중치", EditorStyles.centeredGreyMiniLabel);
        EditorGUI.LabelField(Column(header, 1), "확률", EditorStyles.centeredGreyMiniLabel);

        float total = GetTotalWeight(rows);
        for (int i = 0; i < rows.arraySize; i++)
        {
            SerializedProperty row = rows.GetArrayElementAtIndex(i);
            SerializedProperty weight = row.FindPropertyRelative(nameof(BlockCraftSettings.WeightRow.weight));
            Rect rect = EditorGUILayout.GetControlRect();
            EditorGUI.LabelField(Column(rect, -1), getName(row.FindPropertyRelative(nameof(BlockCraftSettings.WeightRow.value)).intValue));
            DrawNumber(Column(rect, 0), weight);
            EditorGUI.LabelField(Column(rect, 1), GetPercent(weight.floatValue, total, rows.arraySize), EditorStyles.centeredGreyMiniLabel);
        }

        DrawZeroWarning(total);
    }

    // 자주 고르는 조합의 비용을 칸 수별로 보여준다.
    private static void DrawCostPreview(BlockCraftSettings settings)
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("비용 미리보기 (큐브)", EditorStyles.boldLabel);

        Rect header = EditorGUILayout.GetControlRect();
        string[] columns = { "칸 수 무작위", "1칸", "2칸", "3칸" };
        for (int i = 0; i < columns.Length; i++)
        {
            EditorGUI.LabelField(Column(header, i), columns[i], EditorStyles.centeredGreyMiniLabel);
        }

        DrawCostRow(settings, "옵션 선택 안 함", new BlockCraftRequest { Kind = BlockKind.Stat });
        DrawCostRow(settings, "스탯", new BlockCraftRequest { Kind = BlockKind.Stat, Stat = StatType.Attack });
        DrawCostRow(settings, "스킬", new BlockCraftRequest { Kind = BlockKind.Skill, Skill = SkillType.Bullet });
        DrawCostRow(settings, "속성", new BlockCraftRequest { Kind = BlockKind.Skill, Element = Element.Red });
        DrawCostRow(settings, "우선순위", new BlockCraftRequest { Kind = BlockKind.Skill, Priority = TargetPriority.Nearest });
        DrawCostRow(settings, "스킬 + 속성", new BlockCraftRequest { Kind = BlockKind.Skill, Skill = SkillType.Bullet, Element = Element.Red });
        DrawCostRow(settings, "스킬 + 속성 + 우선순위", new BlockCraftRequest
        {
            Kind = BlockKind.Skill, Skill = SkillType.Bullet, Element = Element.Red, Priority = TargetPriority.Nearest,
        });
    }

    private static void DrawCostRow(BlockCraftSettings settings, string label, BlockCraftRequest request)
    {
        Rect rect = EditorGUILayout.GetControlRect();
        EditorGUI.LabelField(Column(rect, -1), label);
        for (int cells = 0; cells <= 3; cells++)
        {
            request.Cells = cells;
            EditorGUI.LabelField(Column(rect, cells), settings.GetCost(request).ToString("N0"), EditorStyles.centeredGreyMiniLabel);
        }
    }

    private static void DrawNumber(Rect rect, SerializedProperty property)
    {
        EditorGUI.BeginChangeCheck();
        float value = EditorGUI.FloatField(rect, property.floatValue);
        if (EditorGUI.EndChangeCheck())
        {
            property.floatValue = Mathf.Max(0f, value);
        }
    }

    private static void DrawZeroWarning(float total)
    {
        if (total <= 0f)
        {
            EditorGUILayout.HelpBox("가중치가 모두 0이라 같은 확률로 고릅니다.", MessageType.Warning);
        }
    }

    private static float GetTotalWeight(SerializedProperty rows)
    {
        float total = 0f;
        for (int i = 0; i < rows.arraySize; i++)
        {
            total += rows.GetArrayElementAtIndex(i).FindPropertyRelative(nameof(BlockCraftSettings.WeightRow.weight)).floatValue;
        }

        return total;
    }

    private static string GetPercent(float weight, float total, int count)
    {
        return $"{(total > 0f ? weight / total : 1f / count) * 100f:0.#}%";
    }

    // -1은 이름 칸, 0부터는 값 칸이다.
    private static Rect Column(Rect rect, int index)
    {
        return index < 0
            ? new Rect(rect.x, rect.y, LabelWidth, rect.height)
            : new Rect(rect.x + LabelWidth + index * (ValueWidth + Gap), rect.y, ValueWidth, rect.height);
    }
}
