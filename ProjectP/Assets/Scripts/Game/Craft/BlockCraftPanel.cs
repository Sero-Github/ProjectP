using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 블록 제작 화면. 🧱 블록 제작 문서를 따른다.
// - 스탯 블록과 스킬 블록 중 하나를 고르면 그 종류의 옵션과 칸 수가 나온다. 옵션은 묶음마다 하나만 고르며, 다시 누르면 풀린다.
// - 해금 전 스킬·속성도 보여 주지만 고를 수 없다. 화면을 연 동안 해금되면 바로 고를 수 있게 바뀐다.
// - 큐브가 부족하면 안내 문구를 보여 주고 제작 버튼을 끈다. 전투가 이어지며 큐브가 바뀌면 바로 다시 확인한다.
// - 제작하면 성공 문구를 보여 주고 고른 것을 모두 풀어 처음 상태로 돌아간다. 문구는 다음 선택을 시작하면 사라진다.
// - 다른 화면으로 가면(화면이 꺼지면) 고른 것을 초기화한다.
public class BlockCraftPanel : MonoBehaviour
{
    // LocaleTable 키
    private const string NotEnoughCubeKey = "SYSTEM_CRAFT_NOT_ENOUGH_CUBE";
    private const string SuccessKey = "SYSTEM_CRAFT_SUCCESS";
    private const string SelectKindKey = "UI_CRAFT_SELECT_KIND";
    private const string RandomHintKey = "UI_CRAFT_RANDOM_HINT";
    private const string CellCountKey = "UI_CRAFT_CELL_COUNT"; // {0} 칸 수
    private const string CostKey = "UI_CUBE_COST";             // {0} 필요 큐브

    [Tooltip("비워 두면 Storage.Instance를 씁니다.")]
    [SerializeField] private Storage storage;
    [Tooltip("옵션 버튼의 견본. 꺼 둔 채로 복제해 씁니다.")]
    [SerializeField] private CraftOptionButton optionTemplate;

    [Header("종류별로 켜고 끄는 묶음")]
    [SerializeField] private GameObject statSection;
    [SerializeField] private GameObject skillSection;
    [SerializeField] private GameObject cellSection;

    [Header("옵션 버튼을 넣을 자리")]
    [SerializeField] private RectTransform kindOptions;
    [SerializeField] private RectTransform statOptions;
    [SerializeField] private RectTransform skillOptions;
    [SerializeField] private RectTransform elementOptions;
    [SerializeField] private RectTransform priorityOptions;
    [SerializeField] private RectTransform cellOptions;

    [Header("비용과 제작")]
    [SerializeField] private Button craftButton;
    [SerializeField] private TMP_Text costText;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Color normalColor = new Color(0.19607843f, 0.19607843f, 0.19607843f, 1f);
    [SerializeField] private Color notEnoughColor = new Color(0.86f, 0.27f, 0.27f, 1f);
    [SerializeField] private Color successColor = new Color(0.1f, 0.45f, 0.2f, 1f);

    private readonly BlockCraftRequest request = new BlockCraftRequest();
    private readonly List<CraftOptionButton> buttons = new List<CraftOptionButton>();
    private readonly List<SkillType> unlockedSkills = new List<SkillType>();
    private readonly List<Element> unlockedElements = new List<Element>();
    private bool showSuccess;

    // 스킬과 속성이 하나씩은 해금되어야 스킬 블록을 만들 수 있다.
    private bool IsSkillBlockUnlocked => unlockedSkills.Count > 0 && unlockedElements.Count > 0;

    private void OnEnable()
    {
        CubeWallet.Changed += OnCubesChanged;
        RoundManager.RoundStarted += OnRoundStarted;
        RoundManager.RoundEnded += OnRoundEnded;
        LocaleTable.LanguageChanged += Refresh;

        BuildButtons();
        ResetSelection();
        RefreshUnlocks();
    }

    private void OnDisable()
    {
        CubeWallet.Changed -= OnCubesChanged;
        RoundManager.RoundStarted -= OnRoundStarted;
        RoundManager.RoundEnded -= OnRoundEnded;
        LocaleTable.LanguageChanged -= Refresh;
    }

    // 제작 버튼 OnClick에 연결한다.
    public void OnClickCraft()
    {
        Block block = BlockCrafter.Craft(request, storage != null ? storage : Storage.Instance);
        if (block == null)
        {
            Refresh();
            return;
        }

        ResetSelection();
        showSuccess = true;
        Refresh();
    }

    private void ResetSelection()
    {
        request.Clear();
        showSuccess = false;
    }

    private void OnCubesChanged(int amount)
    {
        Refresh();
    }

    private void OnRoundStarted(int stage, int round)
    {
        RefreshUnlocks();
    }

    private void OnRoundEnded(int stage, int round, bool victory)
    {
        RefreshUnlocks();
    }

    private void RefreshUnlocks()
    {
        if (BlockManager.Instance != null)
        {
            BlockManager.Instance.GetUnlocked(unlockedSkills, unlockedElements);
        }

        Refresh();
    }

    // 처음 켜질 때 한 번만 만든다. 스탯·스킬·속성·우선순위·칸 수는 드롭과 같은 목록을 쓴다.
    private void BuildButtons()
    {
        BlockManager manager = BlockManager.Instance;
        if (buttons.Count > 0 || manager == null)
        {
            return;
        }

        AddButton(kindOptions, () => LocaleTable.Get("BLOCK_KIND_STAT"), () => request.Kind == BlockKind.Stat, null, null,
            () => SelectKind(BlockKind.Stat));
        AddButton(kindOptions, () => LocaleTable.Get("BLOCK_KIND_SKILL"), () => request.Kind == BlockKind.Skill, () => IsSkillBlockUnlocked, null,
            () => SelectKind(BlockKind.Skill));

        foreach (StatType stat in BlockStatData.DropStats)
        {
            AddButton(statOptions, () => BlockInfoText.GetStatName(stat), () => request.Stat == stat, null, null,
                () => request.Stat = request.Stat == stat ? StatType.None : stat);
        }

        foreach (SkillType skill in (SkillType[])Enum.GetValues(typeof(SkillType)))
        {
            if (skill != SkillType.None)
            {
                AddButton(skillOptions, () => BlockInfoText.GetSkillName(skill), () => request.Skill == skill, () => unlockedSkills.Contains(skill), null,
                    () => request.Skill = request.Skill == skill ? SkillType.None : skill);
            }
        }

        foreach (Element element in (Element[])Enum.GetValues(typeof(Element)))
        {
            if (element != Element.None)
            {
                AddButton(elementOptions, () => BlockInfoText.GetElementName(element), () => request.Element == element,
                    () => unlockedElements.Contains(element), manager.GetColorForCore((int)element),
                    () => request.Element = request.Element == element ? Element.None : element);
            }
        }

        foreach (TargetPriority priority in SkillBlock.DropTargetPriorities)
        {
            AddButton(priorityOptions, () => BlockInfoText.GetTargetPriorityName(priority), () => request.Priority == priority, null, null,
                () => request.Priority = request.Priority == priority ? null : priority);
        }

        foreach (int cells in manager.GetDropCellCounts())
        {
            AddButton(cellOptions, () => LocaleTable.Format(CellCountKey, cells), () => request.Cells == cells, null, null,
                () => request.Cells = request.Cells == cells ? 0 : cells);
        }
    }

    private void SelectKind(BlockKind kind)
    {
        if (request.Kind != kind)
        {
            request.SetKind(kind);
        }
    }

    // unlocked가 null이면 항상 고를 수 있다.
    private void AddButton(RectTransform parent, Func<string> label, Func<bool> selected, Func<bool> unlocked, Color? color, Action select)
    {
        CraftOptionButton option = Instantiate(optionTemplate, parent);
        option.name = $"Option {parent.childCount}";
        option.Setup(label, selected, unlocked ?? (() => true), color, () =>
        {
            showSuccess = false;
            select();
            Refresh();
        });
        option.gameObject.SetActive(true);
        buttons.Add(option);
    }

    private void Refresh()
    {
        statSection.SetActive(request.Kind == BlockKind.Stat);
        skillSection.SetActive(request.Kind == BlockKind.Skill);
        cellSection.SetActive(request.Kind.HasValue);

        foreach (CraftOptionButton option in buttons)
        {
            option.Refresh();
        }

        int cost = BlockCrafter.GetCost(request);
        bool canCraft = BlockCrafter.CanCraft(request);
        bool notEnough = cost >= 0 && !canCraft;

        craftButton.interactable = canCraft;
        costText.text = cost >= 0 ? LocaleTable.Format(CostKey, cost) : string.Empty;
        costText.color = notEnough ? notEnoughColor : normalColor;

        string messageKey = showSuccess ? SuccessKey
            : notEnough ? NotEnoughCubeKey
            : request.Kind.HasValue ? RandomHintKey : SelectKindKey;
        messageText.text = LocaleTable.Get(messageKey);
        messageText.color = showSuccess ? successColor : notEnough ? notEnoughColor : normalColor;
    }
}
