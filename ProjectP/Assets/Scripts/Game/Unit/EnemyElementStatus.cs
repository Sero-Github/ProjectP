using System.Collections.Generic;

// 속성 효과 스택 하나의 세기.
public readonly struct ElementStack
{
    public ElementStack(int elementAttack, int damageIncrease, int blockScore)
    {
        ElementAttack = elementAttack;
        DamageIncrease = damageIncrease;
        BlockScore = blockScore;
    }

    // 대미지(폭발, 감전, 독)를 계산할 속성 공격력.
    public int ElementAttack { get; }
    // 타격할 때의 대미지 증가 스탯(%). 폭발, 감전, 독 대미지에 적용한다.
    public int DamageIncrease { get; }
    // 노랑 감전 대상 수, 초록 둔화, 파랑 체력 비례 대미지를 계산할 블록 점수. 주입된 속성의 점수이며 주황 점수는 넣지 않는다.
    public int BlockScore { get; }
}

// 몬스터 한 마리의 속성 주입 상태. ⚡ 속성 문서를 따르며 Enemy가 하나씩 가진다.
// - 다른 속성에 맞으면 그 속성이 주입되고, 이전 속성의 스택은 사라진다. 같은 속성에 맞으면 주입이 아니다.
//   단, 파랑의 체력 비례 대미지는 이미 파랑인 적을 파랑으로 맞혀도 매번 발생한다.
// - 파랑은 파랑 타격을 일정 시간 받지 않으면 사라진다. 다른 속성은 다른 속성이 주입될 때까지 유지된다.
// - 주황은 주입되지 않고, 주입된 속성의 효과를 (주입된 속성 공격력 + 주황 속성 공격력)의 세기로 한 번 더 발생시킨다.
//   블록 점수로 정하는 효과(감전 대상 수, 둔화, 체력 비례 대미지)는 주입된 속성의 블록 점수만 쓴다.
// - 스택은 효과를 계산할 속성 공격력, 대미지 증가, 블록 점수를 하나씩 가진다. 첫 스택은 주입한 타격의 값이다.
// 대미지를 주거나 몬스터를 움직이는 일은 Enemy가 Apply, Tick의 결과와 배율 값을 보고 처리한다.
public class EnemyElementStatus
{
    // Apply로 생긴 즉시 효과. 대미지나 배율이 0이면 해당 효과가 없다.
    public readonly struct HitResult
    {
        public HitResult(bool injected, int explosionDamage, float knockbackMultiplier, ShockAttack shock, float maxHpDamagePercent = 0f)
        {
            Injected = injected;
            ExplosionDamage = explosionDamage;
            KnockbackMultiplier = knockbackMultiplier;
            Shock = shock;
            MaxHpDamagePercent = maxHpDamagePercent;
        }

        // 속성이 바뀌어 몬스터 색을 바꿔야 하면 true.
        public bool Injected { get; }
        // 빨강 폭발 대미지. 주변 몬스터에게 속성 주입 없이 준다.
        public int ExplosionDamage { get; }
        // 회색 넉백 거리 배율.
        public float KnockbackMultiplier { get; }
        // 노랑 감전 공격. 대상 수가 0이면 없다.
        public ShockAttack Shock { get; }
        // 파랑 체력 비례 대미지(최대 체력의 %). 맞은 몬스터에게 방어력을 무시하고 준다.
        public float MaxHpDamagePercent { get; }
    }

    // 노랑 감전 공격 한 번. 이 몬스터부터 시작해 가장 가깝고 아직 안 맞은 적으로 이어 가며 TargetCount명에게 Damage를 준다.
    public readonly struct ShockAttack
    {
        public ShockAttack(int damage, int targetCount)
        {
            Damage = damage;
            TargetCount = targetCount;
        }

        public int Damage { get; }
        // 처음 맞은 적(이 몬스터)을 포함한 대상 수.
        public int TargetCount { get; }
        public bool Exists => TargetCount > 0;
    }

    // Tick으로 생긴 시간 효과.
    public readonly struct TickResult
    {
        public TickResult(int poisonDamage, ShockAttack shock, bool expired = false)
        {
            PoisonDamage = poisonDamage;
            Shock = shock;
            Expired = expired;
        }

        // 보라 독 대미지. 0이면 이번 프레임에 독 틱이 없다.
        public int PoisonDamage { get; }
        // 노랑 감전 공격(주입된 동안 일정 간격으로 반복).
        public ShockAttack Shock { get; }
        // 시간이 지나 속성(파랑)을 잃어 몬스터 색을 되돌려야 하면 true.
        public bool Expired { get; }
    }

    private readonly ElementSettings settings;
    private readonly List<ElementStack> stacks = new List<ElementStack>();
    private float tickTimer;
    private float shockTimer;
    private float blueTimer;

    public EnemyElementStatus(ElementSettings settings)
    {
        this.settings = settings;
    }

    public Element Element { get; private set; }
    // 스택별 속성 공격력, 대미지 증가, 블록 점수. 속성이 없으면 비어 있다.
    public IReadOnlyList<ElementStack> Stacks => stacks;
    // 노랑을 주입한(또는 마지막으로 다시 맞힌) 타격의 블록 점수. 감전 공격 대상 수를 정한다. 노랑이 아니면 0이다.
    public int ShockBlockScore => Element == Element.Yellow ? stacks[0].BlockScore : 0;
    // 다음 감전 공격까지 남은 시간(초). 노랑이 아니면 의미 없다.
    public float ShockTimeRemaining => shockTimer;
    // 파랑 속성을 잃을 때까지 남은 시간(초). 파랑이 아니면 0이다.
    public float BlueTimeRemaining => Element == Element.Blue ? blueTimer : 0f;

    // 초록 속성을 가진 동안 이동 속도가 느려진다.
    public float MoveSpeedMultiplier => Element == Element.Green ? 1f - settings.GetMoveSlow(stacks) : 1f;

    // 속성을 지운다. 풀에서 다시 꺼내질 때와 시간이 지나 속성을 잃을 때 부른다.
    public void Reset()
    {
        Element = Element.None;
        stacks.Clear();
        tickTimer = 0f;
        shockTimer = 0f;
        blueTimer = 0f;
    }

    public HitResult Apply(ElementHit hit)
    {
        if (hit.Element == Element.None)
        {
            return default;
        }

        if (hit.Element == Element.Orange)
        {
            return Reinforce(hit);
        }

        if (hit.Element == Element)
        {
            // 같은 속성은 주입이 아니다. 첫 스택만 최신 타격의 값으로 갱신하고, 보라는 독이 중첩된다.
            // 노랑은 감전 공격을 새로 하지 않고 반복 타이머도 그대로 둔다.
            stacks[0] = CreateStack(hit);
            if (Element == Element.Purple)
            {
                AddStack(stacks[0], settings.PoisonMaxStacks);
            }
            else if (Element == Element.Blue)
            {
                // 파랑은 맞을 때마다 체력 비례 대미지를 주고, 속성을 잃는 시간을 처음부터 다시 센다.
                blueTimer = settings.BlueDuration;
                return CreateMaxHpDamage(false);
            }

            return default;
        }

        Inject(hit.Element, CreateStack(hit));

        switch (hit.Element)
        {
            case Element.Red:
                return new HitResult(true, settings.GetExplosionDamage(stacks[0]), 0f, default);
            case Element.Yellow:
                // 주입되는 즉시 감전 공격을 한다.
                return new HitResult(true, 0, 0f, CreateShock(stacks[0]));
            case Element.Blue:
                return CreateMaxHpDamage(true);
            case Element.Gray:
                return new HitResult(true, 0, 1f, default);
            default:
                return new HitResult(true, 0, 0f, default);
        }
    }

    // 독 대미지를 틱 간격마다, 감전 공격을 반복 간격마다 돌려주고, 시간이 지난 파랑 속성을 없앤다. 이번 프레임에 없으면 0이다.
    public TickResult Tick(float deltaTime)
    {
        if (Element == Element.Purple)
        {
            tickTimer -= deltaTime;
            int damage = 0;
            while (tickTimer <= 0f)
            {
                tickTimer += settings.TickInterval;
                damage += settings.GetPoisonDamage(stacks);
            }

            return new TickResult(damage, default);
        }

        if (Element == Element.Yellow)
        {
            shockTimer -= deltaTime;
            if (shockTimer <= 0f)
            {
                // 한 프레임이 간격보다 길어도 감전 공격은 한 번만 한다.
                shockTimer = settings.ShockInterval;
                return new TickResult(0, CreateShock(stacks[0]));
            }
        }

        if (Element == Element.Blue)
        {
            blueTimer -= deltaTime;
            if (blueTimer <= 0f)
            {
                Reset();
                return new TickResult(0, default, true);
            }
        }

        return default;
    }

    private void Inject(Element element, ElementStack stack)
    {
        Element = element;
        stacks.Clear();
        stacks.Add(stack);
        // 주입된 순간이 아니라 한 틱 뒤부터 독 대미지를 준다.
        tickTimer = settings.TickInterval;
        // 감전 공격은 주입될 때 한 번 하고, 반복 간격 뒤에 다시 한다.
        shockTimer = settings.ShockInterval;
        blueTimer = settings.BlueDuration;
    }

    // 주황 타격. 주입된 속성의 효과를 (주입된 속성 공격력 + 주황 속성 공격력)의 세기로 한 번 더 발생시킨다.
    // 대미지 증가는 주황 타격의 값을 쓴다.
    private HitResult Reinforce(ElementHit orange)
    {
        if (Element == Element.None)
        {
            return default;
        }

        var reinforced = new ElementStack(stacks[0].ElementAttack + orange.ElementAttack, orange.DamageIncrease, stacks[0].BlockScore);
        switch (Element)
        {
            case Element.Red:
                return new HitResult(false, settings.GetExplosionDamage(reinforced), 0f, default);
            case Element.Yellow:
                // 감전 공격을 한 번 더 한다. 대상 수는 노랑 블록 점수로 정하고, 반복 타이머는 그대로 둔다.
                return new HitResult(false, 0, 0f, CreateShock(reinforced));
            case Element.Blue:
                // 체력 비례 대미지를 한 번 더 준다. 주황은 속성을 주입하지 않으므로 파랑을 잃는 시간은 그대로 둔다.
                return CreateMaxHpDamage(false);
            case Element.Green:
                AddStack(reinforced, 1 + settings.OrangeExtraStacks);
                return default;
            case Element.Purple:
                AddStack(reinforced, settings.PoisonMaxStacks);
                return default;
            case Element.Gray:
                return new HitResult(false, 0, settings.OrangeKnockbackMultiplier, default);
            default:
                return default;
        }
    }

    private static ElementStack CreateStack(ElementHit hit)
    {
        return new ElementStack(hit.ElementAttack, hit.DamageIncrease, hit.BlockScore);
    }

    private ShockAttack CreateShock(ElementStack stack)
    {
        return new ShockAttack(settings.GetShockDamage(stack), settings.GetShockTargetCount(ShockBlockScore));
    }

    // 비율은 마지막 파랑 타격의 블록 점수로 정한다.
    private HitResult CreateMaxHpDamage(bool injected)
    {
        return new HitResult(injected, 0, 0f, default, settings.GetMaxHpDamagePercent(stacks[0].BlockScore));
    }

    private void AddStack(ElementStack stack, int maxStacks)
    {
        if (stacks.Count < maxStacks)
        {
            stacks.Add(stack);
        }
    }
}
