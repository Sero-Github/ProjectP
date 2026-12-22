using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// BlockUnlockSettings를 한 줄에 "스테이지 - 라운드, 스킬, 속성"으로 보여주고, 빠지거나 겹친 스킬·속성을 알려준다.
[CustomEditor(typeof(BlockUnlockSettings))]
public class BlockUnlockSettingsEditor : Editor
{
    private SerializedProperty entries;

    private void OnEnable()
    {
        entries = serializedObject.FindProperty(BlockUnlockSettings.EntriesField);
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.HelpBox(
            "인게임에 표기되는 스테이지 - 라운드에 도달하면 해금됩니다. (예: 2 - 3은 2스테이지 3라운드)\n" +
            "스킬 블록은 스킬과 속성이 모두 해금된 조합만 드롭됩니다. 해금할 것이 없는 칸은 '없음'으로 둡니다.",
            MessageType.None);

        EditorGUILayout.PropertyField(entries, new GUIContent("해금 목록 (스테이지 - 라운드 / 스킬 / 속성)"), true);
        serializedObject.ApplyModifiedProperties();

        DrawWarnings((BlockUnlockSettings)target);
    }

    private static void DrawWarnings(BlockUnlockSettings settings)
    {
        var skills = new List<SkillType>();
        var elements = new List<Element>();
        foreach (BlockUnlockSettings.Entry entry in settings.Entries)
        {
            skills.Add(entry.skill);
            elements.Add(entry.element);
        }

        DrawWarnings("스킬", skills, BlockUnlockEntryDrawer.SkillLabels);
        DrawWarnings("속성", elements, BlockUnlockEntryDrawer.ElementLabels);
    }

    // 0번(None)은 검사하지 않는다.
    private static void DrawWarnings<T>(string kind, List<T> used, string[] labels) where T : Enum
    {
        foreach (T value in Enum.GetValues(typeof(T)))
        {
            int index = Convert.ToInt32(value);
            if (index == 0)
            {
                continue;
            }

            string label = index < labels.Length ? labels[index] : value.ToString();
            int count = used.FindAll(u => u.Equals(value)).Count;
            if (count == 0)
            {
                EditorGUILayout.HelpBox($"{kind} '{label}'이(가) 목록에 없어 해금되지 않습니다.", MessageType.Warning);
            }
            else if (count > 1)
            {
                EditorGUILayout.HelpBox($"{kind} '{label}'이(가) {count}번 있습니다. 가장 빠른 시점에 해금됩니다.", MessageType.Warning);
            }
        }
    }
}

// 해금 목록 한 줄.
[CustomPropertyDrawer(typeof(BlockUnlockSettings.Entry))]
public class BlockUnlockEntryDrawer : PropertyDrawer
{
    // 순서는 SkillType, Element의 번호와 같다.
    public static readonly string[] SkillLabels = { "없음", "탄환", "파동", "지원" };
    public static readonly string[] ElementLabels = { "없음", "빨강", "주황", "노랑", "초록", "파랑", "보라", "회색" };

    private const float NumberWidth = 40f;
    private const float DashWidth = 14f;
    private const float Gap = 8f;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUIUtility.singleLineHeight;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        SerializedProperty stage = property.FindPropertyRelative(nameof(BlockUnlockSettings.Entry.stage));
        SerializedProperty round = property.FindPropertyRelative(nameof(BlockUnlockSettings.Entry.round));
        SerializedProperty skill = property.FindPropertyRelative(nameof(BlockUnlockSettings.Entry.skill));
        SerializedProperty element = property.FindPropertyRelative(nameof(BlockUnlockSettings.Entry.element));

        int indent = EditorGUI.indentLevel;
        EditorGUI.indentLevel = 0;

        var rect = new Rect(position.x, position.y, NumberWidth, EditorGUIUtility.singleLineHeight);
        DrawNumber(rect, stage, int.MaxValue);
        rect.x += NumberWidth;
        rect.width = DashWidth;
        EditorGUI.LabelField(rect, "-", EditorStyles.centeredGreyMiniLabel);
        rect.x += DashWidth;
        rect.width = NumberWidth;
        DrawNumber(rect, round, StageTable.RoundsPerStage);

        rect.x += NumberWidth + Gap;
        rect.width = Mathf.Max(0f, (position.xMax - rect.x - Gap) * 0.5f);
        DrawPopup(rect, skill, SkillLabels);
        rect.x += rect.width + Gap;
        DrawPopup(rect, element, ElementLabels);

        EditorGUI.indentLevel = indent;
    }

    private static void DrawNumber(Rect rect, SerializedProperty property, int max)
    {
        EditorGUI.BeginChangeCheck();
        int value = EditorGUI.DelayedIntField(rect, property.intValue);
        if (EditorGUI.EndChangeCheck())
        {
            property.intValue = Mathf.Clamp(value, 1, max);
        }
    }

    private static void DrawPopup(Rect rect, SerializedProperty property, string[] labels)
    {
        EditorGUI.BeginChangeCheck();
        int value = EditorGUI.Popup(rect, property.intValue, labels);
        if (EditorGUI.EndChangeCheck())
        {
            property.intValue = value;
        }
    }
}
