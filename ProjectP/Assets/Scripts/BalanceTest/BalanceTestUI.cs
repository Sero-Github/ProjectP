using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using W = BalanceTestWidgets;

// 밸런스 테스트 씬의 조절 UI. 씬에는 Canvas만 두고 패널, 버튼, 줄은 실행할 때 코드로 만든다.
// - 왼쪽: 몬스터 구성(스테이지·라운드, 종류별 개수, 소환 시간), 가방 블록 목록
// - 오른쪽: 실행(시작·정지, 무적, 배속), 결과, 스킬별 대미지, 프리셋
// 문구는 테스트 전용이라 로케일 표에 넣지 않는다. 스킬·속성·스탯 이름만 게임과 같은 로케일 문구를 쓴다.
public class BalanceTestUI : MonoBehaviour
{
    private class BlockRow
    {
        public BalanceTestController.BlockSetting Setting;
        public Image Swatch;
        public TextMeshProUGUI Header;
        public TextMeshProUGUI Skill;
        public TextMeshProUGUI Element;
        public TextMeshProUGUI Priority;
        public TextMeshProUGUI Stat;
        public TextMeshProUGUI Score;
        public TextMeshProUGUI Detail;
    }

    private const float LeftWidth = 660f;
    private const float RightWidth = 580f;
    private const float Margin = 10f;
    private const float RefreshInterval = 0.2f;
    private static readonly float[] Speeds = { 1f, 2f, 4f };

    [SerializeField] private BalanceTestController controller;
    [Tooltip("패널을 만들어 넣을 Canvas")]
    [SerializeField] private RectTransform root;

    private readonly List<BlockRow> blockRows = new List<BlockRow>();
    private readonly List<Button> speedButtons = new List<Button>();
    private readonly StringBuilder builder = new StringBuilder();

    private GameObject leftPanel;
    private GameObject rightPanel;
    private GameObject showButton;
    private TextMeshProUGUI stageText;
    private TextMeshProUGUI roundText;
    private TextMeshProUGUI levelText;
    private TextMeshProUGUI durationText;
    private TextMeshProUGUI totalText;
    private readonly List<TextMeshProUGUI> countTexts = new List<TextMeshProUGUI>();
    private RectTransform blockList;
    private Button invincibleButton;
    private TextMeshProUGUI resultText;
    private TextMeshProUGUI damageText;
    private TMP_InputField presetNameField;
    private RectTransform presetList;
    private TextMeshProUGUI presetMessage;
    private float refreshTimer;

    private void Start()
    {
        if (controller == null || root == null)
        {
            Debug.LogError($"{name}: BalanceTestController 또는 Canvas가 연결되지 않았습니다.", this);
            enabled = false;
            return;
        }

        leftPanel = BuildLeftPanel();
        rightPanel = BuildRightPanel();
        showButton = W.Button(root, "UI 보이기 (Tab)", () => SetPanelsVisible(true)).gameObject;
        var showRect = (RectTransform)showButton.transform;
        showRect.anchorMin = showRect.anchorMax = new Vector2(0.5f, 1f);
        showRect.pivot = new Vector2(0.5f, 1f);
        showRect.sizeDelta = new Vector2(220f, W.RowHeight);
        showRect.anchoredPosition = new Vector2(0f, -Margin);
        showButton.SetActive(false);

        controller.SettingsChanged += OnSettingsChanged;
        controller.StateChanged += OnStateChanged;

        RebuildBlockRows();
        RefreshPresetList();
        RefreshAll();
    }

    private void OnDestroy()
    {
        if (controller != null)
        {
            controller.SettingsChanged -= OnSettingsChanged;
            controller.StateChanged -= OnStateChanged;
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.tabKey.wasPressedThisFrame && (presetNameField == null || !presetNameField.isFocused))
        {
            SetPanelsVisible(!leftPanel.activeSelf);
        }

        // 배속과 관계없이 일정한 간격으로 결과를 다시 쓴다.
        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f)
        {
            refreshTimer = RefreshInterval;
            RefreshResults();
        }
    }

    private void SetPanelsVisible(bool visible)
    {
        leftPanel.SetActive(visible);
        rightPanel.SetActive(visible);
        showButton.SetActive(!visible);
    }

    private void OnSettingsChanged(bool blockListChanged)
    {
        if (blockListChanged)
        {
            RebuildBlockRows();
        }

        RefreshAll();
    }

    private void OnStateChanged(BalanceTestController.TestState state)
    {
        RefreshResults();
    }

    // ---------- 패널 만들기 ----------

    private RectTransform CreatePanel(string panelName, bool left, float width)
    {
        RectTransform panel = W.CreateRect(panelName, root);
        float x = left ? 0f : 1f;
        panel.anchorMin = new Vector2(x, 0f);
        panel.anchorMax = new Vector2(x, 1f);
        panel.pivot = new Vector2(x, 0.5f);
        panel.sizeDelta = new Vector2(width, -Margin * 2f);
        panel.anchoredPosition = new Vector2(left ? Margin : -Margin, 0f);
        return panel;
    }

    private GameObject BuildLeftPanel()
    {
        RectTransform panel = CreatePanel("[Panel] BalanceTestLeft", true, LeftWidth);
        RectTransform content = W.ScrollArea(panel, W.PanelColor, 8f, 12);
        W.Stretch((RectTransform)content.parent.parent);

        W.Paragraph(content, "<size=18>Shift + 버튼: 10배씩 변경 · Tab: UI 숨기기 · 블록 변경은 진행 중에도 바로 적용</size>");

        // 몬스터 구성
        W.Title(content, "몬스터 구성");

        RectTransform row = W.Row(content);
        W.Text(row, "스테이지", 100f);
        stageText = W.Selector(row, dir => controller.StepStage(dir), 60f);
        W.Text(row, "", 20f);
        W.Text(row, "라운드", 80f);
        roundText = W.Selector(row, dir => controller.StepRound(dir), 60f);
        levelText = W.Text(row, string.Empty, -1f, W.FontSize, TextAlignmentOptions.MidlineRight);

        row = W.Row(content);
        W.Button(row, "CSV 개수 다시 불러오기", () => controller.ReloadRoundCounts(), 300f);

        countTexts.Clear();
        IReadOnlyList<EnemyDefinition> enemies = controller.Enemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            int index = i;
            row = W.Row(content);
            W.Text(row, GetEnemyName(enemies[i]), 160f);
            countTexts.Add(W.Stepper(row, step => controller.SetCount(index, controller.Counts[index] + step), 90f));
        }

        row = W.Row(content);
        W.Text(row, "소환 시간", 160f);
        durationText = W.Stepper(row, step => controller.SetSpawnDuration(controller.SpawnDuration + step * 10f), 90f);
        totalText = W.Text(row, string.Empty, -1f, W.FontSize - 2f, TextAlignmentOptions.MidlineRight);

        // 가방 블록
        W.Title(content, "가방 블록");

        row = W.Row(content);
        W.Button(row, "+ 스킬 블록", () => controller.AddSkillBlock(), 150f);
        W.Button(row, "+ 스탯 블록", () => controller.AddStatBlock(), 150f);
        W.Button(row, "+ 액티브 블록", () => controller.AddActiveBlock(), 160f);
        W.Text(row, string.Empty);
        W.Button(row, "모두 삭제", () => controller.ClearBlocks(), 110f);

        blockList = W.Column("BlockList", content, 8f, 0);
        return panel.gameObject;
    }

    private GameObject BuildRightPanel()
    {
        RectTransform panel = CreatePanel("[Panel] BalanceTestRight", false, RightWidth);
        RectTransform content = W.ScrollArea(panel, W.PanelColor, 8f, 12);
        W.Stretch((RectTransform)content.parent.parent);

        // 실행
        W.Title(content, "실행");

        RectTransform row = W.Row(content, W.RowHeight + 8f);
        W.Button(row, "시작", () => controller.StartTest(), -1f, W.FontSize + 2f);
        W.Button(row, "정지", () => controller.StopTest(), -1f, W.FontSize + 2f);

        row = W.Row(content);
        W.Text(row, "플레이어 무적", 180f);
        invincibleButton = W.Button(row, string.Empty, () => controller.SetInvincible(!controller.Invincible));

        row = W.Row(content);
        W.Text(row, "배속", 180f);
        speedButtons.Clear();
        foreach (float speed in Speeds)
        {
            float value = speed;
            speedButtons.Add(W.Button(row, $"{speed:0}x", () => controller.SetSpeed(value)));
        }

        row = W.Row(content);
        W.Button(row, "UI 숨기기 (Tab)", () => SetPanelsVisible(false));

        // 결과
        W.Title(content, "결과");
        resultText = W.Paragraph(content, string.Empty);

        W.Title(content, "스킬별 대미지");
        damageText = W.Paragraph(content, string.Empty, W.FontSize - 2f);

        // 프리셋
        W.Title(content, "프리셋");
        W.Paragraph(content, "<size=18>저장 위치: Assets/Data/Test/</size>");
        row = W.Row(content);
        presetNameField = W.InputField(row, "프리셋 이름");
        W.Button(row, "저장", SavePreset, 90f);
        presetMessage = W.Paragraph(content, string.Empty, W.FontSize - 2f);
        presetList = W.Column("PresetList", content, 6f, 0);
        return panel.gameObject;
    }

    // ---------- 블록 줄 ----------

    private void RebuildBlockRows()
    {
        for (int i = blockList.childCount - 1; i >= 0; i--)
        {
            Destroy(blockList.GetChild(i).gameObject);
        }

        blockRows.Clear();
        IReadOnlyList<BalanceTestController.BlockSetting> settings = controller.Blocks;
        for (int i = 0; i < settings.Count; i++)
        {
            blockRows.Add(CreateBlockRow(settings[i]));
        }
    }

    private BlockRow CreateBlockRow(BalanceTestController.BlockSetting setting)
    {
        var blockRow = new BlockRow { Setting = setting };
        RectTransform box = W.Column("BlockRow", blockList, 4f, 8, W.BoxColor);

        RectTransform row = W.Row(box);
        blockRow.Swatch = W.Swatch(row, 24f);
        blockRow.Header = W.Text(row, string.Empty);
        blockRow.Detail = W.Text(row, string.Empty, 220f, W.FontSize - 2f, TextAlignmentOptions.MidlineRight);
        W.Button(row, "삭제", () => controller.RemoveBlock(setting), 80f);

        if (setting.Kind == BlockKind.Skill)
        {
            row = W.Row(box);
            W.Text(row, "스킬", 60f);
            blockRow.Skill = W.Selector(row, dir => controller.StepSkill(setting, dir), 150f);
            W.Text(row, string.Empty, 10f);
            W.Text(row, "속성", 60f);
            blockRow.Element = W.Selector(row, dir => controller.StepElement(setting, dir), 150f);

            row = W.Row(box);
            W.Text(row, "타격", 60f);
            blockRow.Priority = W.Selector(row, dir => controller.StepPriority(setting, dir), 150f);
        }
        else if (setting.Kind == BlockKind.ActiveSkill)
        {
            row = W.Row(box);
            W.Text(row, "스킬", 60f);
            blockRow.Skill = W.Selector(row, dir => controller.StepActiveSkill(setting, dir), 150f);
        }
        else
        {
            row = W.Row(box);
            W.Text(row, "스탯", 60f);
            blockRow.Stat = W.Selector(row, dir => controller.StepStat(setting, dir), 260f);
            row = W.Row(box);
        }

        W.Text(row, string.Empty, 10f);
        W.Text(row, "점수", 60f);
        blockRow.Score = W.Stepper(row, step => controller.SetScore(setting, setting.Score + step * controller.ScoreStep), 70f);
        return blockRow;
    }

    private void RefreshBlockRow(BlockRow blockRow, int number)
    {
        BalanceTestController.BlockSetting setting = blockRow.Setting;
        BlockManager blockManager = BlockManager.Instance;

        if (setting.Kind == BlockKind.Skill)
        {
            blockRow.Header.text = $"<b>스킬 블록 {number}</b>";
            blockRow.Skill.text = BlockInfoText.GetSkillName(setting.Skill);
            blockRow.Element.text = BlockInfoText.GetElementName(setting.Element);
            blockRow.Priority.text = BlockInfoText.GetTargetPriorityName(setting.Priority);
            blockRow.Swatch.color = blockManager != null ? blockManager.GetColorForCore((int)setting.Element) : Color.white;

            // 스킬이 같거나 속성이 같은 블록은 SkillManager가 점수를 합쳐 쓴다.
            SkillManager skillManager = SkillManager.Instance;
            int skillScore = skillManager != null ? skillManager.GetSkillScore(setting.Skill) : setting.Score;
            int elementScore = skillManager != null ? skillManager.GetElementBlockScore(setting.Element) : setting.Score;
            blockRow.Detail.text = skillScore != setting.Score || elementScore != setting.Score
                ? $"합산 스킬 {skillScore}·속성 {elementScore}"
                : string.Empty;
        }
        else if (setting.Kind == BlockKind.ActiveSkill)
        {
            blockRow.Header.text = $"<b>액티브 블록 {number}</b>";
            blockRow.Skill.text = BlockInfoText.GetActiveSkillName(setting.ActiveSkill);
            blockRow.Swatch.color = blockManager != null ? blockManager.GetColorForCore(0) : Color.white;

            // 같은 종류가 여럿이면 점수가 가장 높은 블록 하나만 쓴다.
            ActiveSkillBlock used = SkillManager.Instance != null ? SkillManager.Instance.GetActiveSkillBlock(setting.ActiveSkill) : null;
            string key = GetActiveKey(setting.ActiveSkill);
            blockRow.Detail.text = used != null && used != setting.Block
                ? "<color=#888888>미사용 (더 높은 블록 있음)</color>"
                : $"Lv.{(setting.Block != null ? BlockInfoText.GetActiveLevel(setting.Block) : 0)} · {key} 키";
        }
        else
        {
            blockRow.Header.text = $"<b>스탯 블록 {number}</b>";
            blockRow.Stat.text = BlockInfoText.GetStatName(setting.Stat);
            blockRow.Swatch.color = blockManager != null ? blockManager.GetColorForCore(0) : Color.white;

            BlockStatData statData = blockManager != null && blockManager.Settings != null ? blockManager.Settings.StatData : null;
            blockRow.Detail.text = $"수치 +{BlockStatData.GetValueOrDefault(statData, setting.Stat, setting.Score)}";
        }

        blockRow.Score.text = setting.Score.ToString();
    }

    // ---------- 갱신 ----------

    private void RefreshAll()
    {
        stageText.text = controller.Stage.ToString();
        roundText.text = controller.Round.ToString();
        levelText.text = $"몬스터 레벨 {controller.Level}";

        for (int i = 0; i < countTexts.Count && i < controller.Counts.Count; i++)
        {
            countTexts[i].text = controller.Counts[i].ToString();
        }

        int total = controller.TotalCount;
        durationText.text = $"{controller.SpawnDuration:0}초";
        totalText.text = total > 0 ? $"합계 {total}마리 · 간격 {controller.SpawnDuration / total:0.00}초" : "합계 0마리";

        for (int i = 0; i < blockRows.Count; i++)
        {
            RefreshBlockRow(blockRows[i], i + 1);
        }

        W.SetButtonLabel(invincibleButton, controller.Invincible ? "켜짐" : "꺼짐");
        W.SetButtonColor(invincibleButton, controller.Invincible ? W.AccentColor : W.ButtonColor);

        for (int i = 0; i < speedButtons.Count; i++)
        {
            W.SetButtonColor(speedButtons[i], Mathf.Approximately(Speeds[i], controller.Speed) ? W.AccentColor : W.ButtonColor);
        }

        RefreshResults();
    }

    private void RefreshResults()
    {
        if (resultText == null)
        {
            return;
        }

        Player player = Player.Instance;
        float elapsed = controller.Elapsed;

        builder.Clear();
        builder.Append("상태: ").AppendLine(GetStateText(controller.State));
        builder.Append("경과 시간: ").Append(elapsed.ToString("0.0")).AppendLine("초");
        builder.Append("소환: ").Append(controller.SpawnedCount).Append(" / ").Append(controller.SpawnTotal).AppendLine();
        builder.Append("처치: ").Append(controller.Kills).Append("  (남은 몬스터 ").Append(Enemy.Actives.Count).AppendLine(")");
        if (player != null)
        {
            builder.Append("플레이어 체력: ").Append(player.CurrentHp).Append(" / ").Append(player.MaxHp).AppendLine();
        }

        builder.Append("총 대미지: ").Append(controller.TotalDamage);
        if (elapsed > 0f)
        {
            builder.Append("  (초당 ").Append((controller.TotalDamage / elapsed).ToString("0.0")).Append(')');
        }

        resultText.text = builder.ToString();

        builder.Clear();
        IReadOnlyList<BalanceTestController.DamageRecord> records = controller.DamageRecords;
        if (records.Count == 0)
        {
            builder.Append("<color=#888888>기록 없음</color>");
        }
        else
        {
            builder.Append("<b>출처<pos=30%>대미지<pos=47%>막힌 대미지<pos=70%>비율<pos=84%>DPS</b>");
            foreach (BalanceTestController.DamageRecord record in records)
            {
                float share = controller.TotalDamage > 0 ? record.Total * 100f / controller.TotalDamage : 0f;
                float dps = elapsed > 0f ? record.Total / elapsed : 0f;
                builder.AppendLine();
                builder.Append(GetSourceName(record.Source))
                    .Append("<pos=30%>").Append(record.Total)
                    .Append("<pos=47%>").Append(record.Blocked)
                    .Append("<pos=70%>").Append(share.ToString("0.0")).Append('%')
                    .Append("<pos=84%>").Append(dps.ToString("0.0"));
            }
        }

        damageText.text = builder.ToString();
    }

    // ---------- 프리셋 ----------

    private void SavePreset()
    {
        string presetName = BalanceTestPreset.SanitizeName(presetNameField.text);
        if (string.IsNullOrEmpty(presetName))
        {
            presetMessage.text = "<color=#C04040>프리셋 이름을 입력하세요.</color>";
            return;
        }

        bool overwrite = BalanceTestPreset.Exists(presetName);
        BalanceTestPreset.Save(presetName, controller.CreatePreset());
        presetNameField.text = presetName;
        presetMessage.text = overwrite ? $"'{presetName}'을(를) 덮어썼습니다." : $"'{presetName}'을(를) 저장했습니다.";
        RefreshPresetList();
    }

    private void LoadPreset(string presetName)
    {
        BalanceTestPreset preset = BalanceTestPreset.Load(presetName);
        if (preset == null)
        {
            presetMessage.text = $"<color=#C04040>'{presetName}'을(를) 불러오지 못했습니다.</color>";
            RefreshPresetList();
            return;
        }

        controller.ApplyPreset(preset);
        presetNameField.text = presetName;
        presetMessage.text = $"'{presetName}'을(를) 불러왔습니다. 몬스터 구성은 다음 시작부터 적용됩니다.";
    }

    private void RefreshPresetList()
    {
        for (int i = presetList.childCount - 1; i >= 0; i--)
        {
            Destroy(presetList.GetChild(i).gameObject);
        }

        List<string> names = BalanceTestPreset.ListNames();
        if (names.Count == 0)
        {
            W.Paragraph(presetList, "<color=#888888>저장된 프리셋 없음</color>", W.FontSize - 2f);
            return;
        }

        foreach (string presetName in names)
        {
            string captured = presetName;
            RectTransform row = W.Row(presetList);
            W.Text(row, presetName);
            W.Button(row, "불러오기", () => LoadPreset(captured), 120f);
        }
    }

    // ---------- 이름 ----------

    private static string GetEnemyName(EnemyDefinition enemy)
    {
        switch (enemy != null ? enemy.Id : null)
        {
            case "Circle": return "원형";
            case "Triangle": return "삼각형";
            case "Square": return "사각형";
            case "Pentagon": return "오각형";
            default: return enemy != null ? enemy.Id : "?";
        }
    }

    private static string GetStateText(BalanceTestController.TestState state)
    {
        switch (state)
        {
            case BalanceTestController.TestState.Running: return "<color=#3070C0>진행 중</color>";
            case BalanceTestController.TestState.Victory: return "<color=#30A050><b>승리</b></color>";
            case BalanceTestController.TestState.Defeat: return "<color=#C04040><b>패배</b></color>";
            case BalanceTestController.TestState.Stopped: return "정지";
            default: return "대기";
        }
    }

    private static string GetActiveKey(ActiveSkillType skill)
    {
        ActiveSkillSettings settings = ActiveSkillManager.Instance != null ? ActiveSkillManager.Instance.Settings : null;
        if (settings == null)
        {
            return "?";
        }

        return (skill == ActiveSkillType.Heal ? settings.HealKey : settings.BombKey).ToString();
    }

    private static string GetSourceName(DamageSource source)
    {
        switch (source.Kind)
        {
            case DamageKind.ActiveBomb:
                return source.Element == Element.None
                    ? $"{BlockInfoText.GetActiveSkillName(ActiveSkillType.Bomb)} (무속성)"
                    : $"{BlockInfoText.GetActiveSkillName(ActiveSkillType.Bomb)} · {BlockInfoText.GetElementName(source.Element)}";
            case DamageKind.Skill:
                return source.Element == Element.None
                    ? "기본 탄환"
                    : $"{BlockInfoText.GetSkillName(source.Skill)} · {BlockInfoText.GetElementName(source.Element)}";
            default:
                return $"{BlockInfoText.GetElementName(source.Element)} 효과";
        }
    }
}
