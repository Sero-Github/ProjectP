using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// 액티브 스킬(회복, 폭탄)을 발동한다. ✨ 액티브 스킬 문서를 따른다.
// - 가방에 액티브 블록을 넣으면 활성화되고, 키(회복 R, 폭탄 T)나 전투 화면 아이콘(ActiveSkillBar)으로 직접 쓴다.
// - 회복: 최대 체력 × 5% × 레벨만큼 회복한다(회복 증가 스탯 적용). 쿨타임 30초는 쿨타임 감소의 영향을 받지 않고,
//   처음에는 바로 쓸 수 있으며 라운드가 바뀌어도 이어서 줄어든다.
//   연출은 플레이어 몸체 번쩍임(Player.Flash)과 올라가는 십자(HealEffect)이며, 체력이 가득 차 있어도 보여준다.
// - 폭탄: 라운드당 1번. 화면의 모든 적에게 주 속성 대미지를 주고 주 속성을 주입한다. 연출은 BombEffect가 맡는다.
//   대미지 = (폭탄 기본 공격력 + 공격력 스탯 + 주 속성 공격력) × (1 + 대미지 증가) × (3.0 + 0.3 × 레벨)
//   주 속성 공격력은 속성 공격력 스탯과 그 속성 스킬 블록 점수의 합이다(SkillManager.GetElementPower). 속성 블록이 없으면 무속성이다.
// - 플레이어가 죽어 있거나, 라운드 진행 중이 아니거나, 일시정지 메뉴가 열려 있으면 쓸 수 없다.
// 라운드 시작은 플레이어가 되살아나는 것(Player.Revived)으로 알아, RoundManager가 없는 밸런스 테스트 씬에서도 같이 동작한다.
public class ActiveSkillManager : MonoBehaviour
{
    public static ActiveSkillManager Instance { get; private set; }

    // 액티브 스킬을 썼을 때.
    public static event Action<ActiveSkillType> Used;

    [SerializeField] private ActiveSkillSettings settings;

    private ProjectP.Game.PauseMenu pauseMenu;
    private float healCooldownRemaining;
    private int bombUsesLeft;

    public ActiveSkillSettings Settings => settings;
    public float HealCooldownRemaining => healCooldownRemaining;
    public int BombUsesLeft => bombUsesLeft;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (settings == null)
        {
            Debug.LogError($"{name}: ActiveSkillSettings가 연결되지 않았습니다.", this);
            enabled = false;
            return;
        }

        bombUsesLeft = settings.BombUsesPerRound;
    }

    private void Start()
    {
        pauseMenu = FindAnyObjectByType<ProjectP.Game.PauseMenu>(FindObjectsInactive.Include);
    }

    private void OnEnable()
    {
        Player.Revived += OnPlayerRevived;
    }

    private void OnDisable()
    {
        Player.Revived -= OnPlayerRevived;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (healCooldownRemaining > 0f)
        {
            healCooldownRemaining = Mathf.Max(0f, healCooldownRemaining - Time.deltaTime);
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || IsTypingText())
        {
            return;
        }

        if (keyboard[settings.HealKey].wasPressedThisFrame)
        {
            TryUse(ActiveSkillType.Heal);
        }

        if (keyboard[settings.BombKey].wasPressedThisFrame)
        {
            TryUse(ActiveSkillType.Bomb);
        }
    }

    // 입력 칸(밸런스 테스트 씬의 프리셋 이름 등)에 글자를 치는 중에는 키로 쓰지 않는다.
    private static bool IsTypingText()
    {
        EventSystem eventSystem = EventSystem.current;
        GameObject selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
        return selected != null && selected.TryGetComponent(out TMP_InputField field) && field.isFocused;
    }

    // 다음 라운드가 시작되면(플레이어가 되살아나면) 폭탄 사용 횟수를 되돌린다. 회복 쿨타임은 그대로 이어진다.
    private void OnPlayerRevived()
    {
        if (settings != null)
        {
            bombUsesLeft = settings.BombUsesPerRound;
        }
    }

    public static ActiveSkillBlock GetPlacedBlock(ActiveSkillType skill)
    {
        return SkillManager.Instance != null ? SkillManager.Instance.GetActiveSkillBlock(skill) : null;
    }

    public static int GetLevel(ActiveSkillType skill)
    {
        ActiveSkillBlock block = GetPlacedBlock(skill);
        return block != null ? BlockInfoText.GetActiveLevel(block) : 0;
    }

    // 가방에 있고, 쿨타임·사용 횟수가 남았는지. 플레이어·라운드·일시정지 상태는 CanUseNow로 따로 본다.
    public bool IsReady(ActiveSkillType skill)
    {
        if (GetPlacedBlock(skill) == null)
        {
            return false;
        }

        switch (skill)
        {
            case ActiveSkillType.Heal: return healCooldownRemaining <= 0f;
            case ActiveSkillType.Bomb: return bombUsesLeft > 0;
            default: return false;
        }
    }

    // 지금 전투 상태에서 액티브 스킬을 쓸 수 있는지.
    public bool CanUseNow()
    {
        Player player = Player.Instance;
        if (player == null || player.IsDead)
        {
            return false;
        }

        if (pauseMenu != null && pauseMenu.IsPaused)
        {
            return false;
        }

        // 밸런스 테스트 씬에는 RoundManager가 없다.
        RoundManager round = RoundManager.Instance;
        return round == null || round.IsPlaying;
    }

    public bool TryUse(ActiveSkillType skill)
    {
        if (!enabled || !IsReady(skill) || !CanUseNow())
        {
            return false;
        }

        int level = GetLevel(skill);
        switch (skill)
        {
            case ActiveSkillType.Heal:
                UseHeal(level);
                healCooldownRemaining = settings.HealCooldown;
                break;
            case ActiveSkillType.Bomb:
                UseBomb(level);
                bombUsesLeft--;
                break;
            default:
                return false;
        }

        Used?.Invoke(skill);
        return true;
    }

    private void UseHeal(int level)
    {
        Player player = Player.Instance;
        int healed = player.Heal(settings.GetHealAmount(player.MaxHp, level));
        Debug.Log($"액티브 스킬 회복 Lv.{level}: +{healed} HP {player.CurrentHp} / {player.MaxHp}");

        // 체력이 가득 차 회복량이 0이어도 스킬을 쓴 것이므로 연출은 항상 보여준다.
        player.Flash(settings.HealColor, settings.HealFlashDuration);
        HealEffect.Play(player.BodyBounds, settings);
    }

    private void UseBomb(int level)
    {
        SkillManager skillManager = SkillManager.Instance;
        BlockStatTotals stats = skillManager != null ? skillManager.Stats : BlockStatTotals.Empty;
        Element main = skillManager != null ? skillManager.GetMainElement() : Element.None;
        int elementAttack = main != Element.None ? skillManager.GetElementPower(main) : 0;
        int blockScore = main != Element.None ? skillManager.GetElementBlockScore(main) : 0;

        int damage = Mathf.FloorToInt(stats.ApplyDamage(settings.BombBaseAttack, elementAttack) * settings.GetBombCoefficient(level) + 0.0001f);
        var hit = new ElementHit(damage, main, elementAttack, blockScore, SkillType.None, DamageKind.ActiveBomb);

        // 무속성이면 배경을 옅은 회색으로 바꾼다.
        Color color = main != Element.None && BlockManager.Instance != null
            ? BlockManager.Instance.GetColorForCore((int)main)
            : new Color(0.85f, 0.85f, 0.85f, 1f);

        Debug.Log($"액티브 스킬 폭탄 Lv.{level}: 주 속성 {main}, 속성 공격력 {elementAttack}, 대미지 {damage}");
        BombEffect.Play(Player.Instance.transform.position, color, settings, enemy => enemy.TakeHit(hit));
    }
}
