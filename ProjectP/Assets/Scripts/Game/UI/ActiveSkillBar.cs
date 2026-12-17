using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 전투 화면 아래 가운데의 액티브 스킬 아이콘. ✨ 액티브 스킬 5장을 따른다.
// - 가방에 액티브 블록이 있는 스킬만 정사각형 아이콘으로 보여주고, 아이콘을 클릭하거나 키(R, T)를 누르면 쓴다.
// - 쓰고 나면 아이콘을 반투명 검은색(#80000000)으로 덮고, 쿨타임이 지나며 덮개가 위에서 아래로 사라진다. 남은 시간을 숫자로 보여준다.
// - 폭탄은 라운드당 1번이라 쓰고 나면 다음 라운드까지 덮여 있고 "라운드당 1회"를 보여준다.
// - 액티브 블록을 얻으면 아이콘 위에 잠시 안내 문구를 띄운다.
// Canvas 아래 빈 RectTransform에 붙이면 아이콘은 실행할 때 코드로 만든다.
public class ActiveSkillBar : MonoBehaviour
{
    private class Slot
    {
        public ActiveSkillType Skill;
        public GameObject Root;
        public Image Background;
        public RectTransform Cover;
        public TextMeshProUGUI Name;
        public TextMeshProUGUI Level;
        public TextMeshProUGUI Count;
    }

    private static readonly Color CoverColor = new Color(0f, 0f, 0f, 0x80 / 255f);
    private static readonly Color IconColor = new Color(1f, 1f, 1f, 0.95f);
    private static readonly Color DisabledIconColor = new Color(0.85f, 0.85f, 0.85f, 0.95f);
    private static readonly Color TextColor = new Color(0.12f, 0.12f, 0.12f, 1f);

    [Tooltip("아이콘 한 변(px)")]
    [SerializeField] private float iconSize = 96f;
    [Tooltip("아이콘 사이 간격(px)")]
    [SerializeField] private float spacing = 16f;
    [Tooltip("화면 아래에서 아이콘까지의 거리(px)")]
    [SerializeField] private float bottomMargin = 24f;
    [Tooltip("액티브 블록 획득 안내를 보여주는 시간(초, 배속 무관)")]
    [SerializeField] private float noticeDuration = 3f;

    private readonly List<Slot> slots = new List<Slot>();
    private TextMeshProUGUI notice;
    private float noticeTimer;

    // ActiveSkillManager(키 설정)가 Awake에서 준비된 뒤에 만든다.
    private void Start()
    {
        var rect = (RectTransform)transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, bottomMargin);
        rect.sizeDelta = new Vector2(iconSize * 2f + spacing, iconSize);

        var layout = gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.LowerCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        slots.Add(CreateSlot(ActiveSkillType.Heal));
        slots.Add(CreateSlot(ActiveSkillType.Bomb));
        notice = CreateNotice();
    }

    private void OnEnable()
    {
        BlockDropper.ActiveBlockObtained += OnActiveBlockObtained;
    }

    private void OnDisable()
    {
        BlockDropper.ActiveBlockObtained -= OnActiveBlockObtained;
    }

    private void Update()
    {
        ActiveSkillManager manager = ActiveSkillManager.Instance;
        foreach (Slot slot in slots)
        {
            Refresh(slot, manager);
        }

        if (noticeTimer > 0f && notice != null)
        {
            noticeTimer -= Time.unscaledDeltaTime;
            if (noticeTimer <= 0f)
            {
                notice.gameObject.SetActive(false);
            }
        }
    }

    private void Refresh(Slot slot, ActiveSkillManager manager)
    {
        ActiveSkillBlock block = ActiveSkillManager.GetPlacedBlock(slot.Skill);
        bool placed = manager != null && block != null;
        if (slot.Root.activeSelf != placed)
        {
            slot.Root.SetActive(placed);
        }

        if (!placed)
        {
            return;
        }

        slot.Level.text = LocaleTable.Format("UI_ACTIVE_LEVEL", BlockInfoText.GetActiveLevel(block));
        slot.Background.color = manager.CanUseNow() ? IconColor : DisabledIconColor;

        float cover = 0f;
        string count = string.Empty;
        if (slot.Skill == ActiveSkillType.Heal)
        {
            float cooldown = manager.Settings.HealCooldown;
            float remaining = manager.HealCooldownRemaining;
            if (remaining > 0f && cooldown > 0f)
            {
                cover = remaining / cooldown;
                count = Mathf.CeilToInt(remaining).ToString();
            }
        }
        else if (manager.BombUsesLeft <= 0)
        {
            cover = 1f;
            count = LocaleTable.Format("UI_ACTIVE_PER_ROUND", manager.Settings.BombUsesPerRound);
        }

        // 덮개는 아래에 붙어 있고 높이가 줄어들어, 위에서부터 걷힌다.
        slot.Cover.anchorMax = new Vector2(1f, Mathf.Clamp01(cover));
        slot.Cover.gameObject.SetActive(cover > 0f);
        slot.Count.text = count;
    }

    private void OnActiveBlockObtained(ActiveSkillType skill, bool disassembled)
    {
        if (notice == null)
        {
            return;
        }

        string skillName = BlockInfoText.GetActiveSkillName(skill);
        notice.text = LocaleTable.Format(disassembled ? "UI_ACTIVE_OBTAINED_DISASSEMBLED" : "UI_ACTIVE_OBTAINED", skillName);
        notice.gameObject.SetActive(true);
        noticeTimer = noticeDuration;
    }

    private Slot CreateSlot(ActiveSkillType skill)
    {
        var slot = new Slot { Skill = skill };

        RectTransform root = CreateRect($"[Button] Active_{skill}", transform);
        root.sizeDelta = new Vector2(iconSize, iconSize);
        slot.Root = root.gameObject;

        slot.Background = root.gameObject.AddComponent<Image>();
        slot.Background.color = IconColor;
        var outline = root.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
        outline.effectDistance = new Vector2(2f, -2f);

        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = slot.Background;
        ActiveSkillType captured = skill;
        button.onClick.AddListener(() =>
        {
            if (ActiveSkillManager.Instance != null)
            {
                ActiveSkillManager.Instance.TryUse(captured);
            }
        });

        slot.Name = CreateText(root, BlockInfoText.GetActiveSkillName(skill), 26f, TextAlignmentOptions.Center);
        Stretch(slot.Name.rectTransform, 0f, 0.3f, 1f, 0.8f);

        slot.Level = CreateText(root, string.Empty, 18f, TextAlignmentOptions.Bottom);
        Stretch(slot.Level.rectTransform, 0f, 0.04f, 1f, 0.3f);

        ActiveSkillSettings settings = ActiveSkillManager.Instance != null ? ActiveSkillManager.Instance.Settings : null;
        Key key = settings != null ? (skill == ActiveSkillType.Heal ? settings.HealKey : settings.BombKey) : default;
        TextMeshProUGUI keyText = CreateText(root, settings != null ? key.ToString() : string.Empty, 18f, TextAlignmentOptions.TopLeft);
        Stretch(keyText.rectTransform, 0.07f, 0.6f, 1f, 0.95f);
        keyText.fontStyle = FontStyles.Bold;

        slot.Cover = CreateRect("Cover", root);
        slot.Cover.anchorMin = Vector2.zero;
        slot.Cover.anchorMax = Vector2.one;
        slot.Cover.offsetMin = slot.Cover.offsetMax = Vector2.zero;
        var coverImage = slot.Cover.gameObject.AddComponent<Image>();
        coverImage.color = CoverColor;
        coverImage.raycastTarget = false;
        slot.Cover.gameObject.SetActive(false);

        slot.Count = CreateText(root, string.Empty, 26f, TextAlignmentOptions.Center);
        Stretch(slot.Count.rectTransform, 0f, 0f, 1f, 1f);
        slot.Count.color = Color.white;
        slot.Count.fontStyle = FontStyles.Bold;
        slot.Count.textWrappingMode = TextWrappingModes.Normal;

        root.gameObject.SetActive(false);
        return slot;
    }

    // 아이콘 줄 위에 띄우는 안내 문구. 레이아웃에 들어가지 않도록 무시 설정을 한다.
    private TextMeshProUGUI CreateNotice()
    {
        TextMeshProUGUI text = CreateText(transform, string.Empty, 24f, TextAlignmentOptions.Bottom);
        text.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform rect = text.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(900f, 40f);
        rect.anchoredPosition = new Vector2(0f, 12f);
        text.gameObject.SetActive(false);
        return text;
    }

    private static RectTransform CreateRect(string objectName, Transform parent)
    {
        var go = new GameObject(objectName, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string text, float size, TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect("Text", parent);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.color = TextColor;
        label.alignment = alignment;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
    }

    private static void Stretch(RectTransform rect, float minX, float minY, float maxX, float maxY)
    {
        rect.anchorMin = new Vector2(minX, minY);
        rect.anchorMax = new Vector2(maxX, maxY);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
