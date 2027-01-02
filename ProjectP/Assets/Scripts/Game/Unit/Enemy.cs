using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// 유형별 외형에 맞는 콜라이더(Circle, Polygon, Box 등)를 쓸 수 있도록 Collider2D는 강제하지 않는다.
[RequireComponent(typeof(Rigidbody2D))]
public class Enemy : Unit
{
    private static readonly List<Enemy> actives = new List<Enemy>();
    public static IReadOnlyList<Enemy> Actives => actives;

    // 폭발, 감전 공격 대상을 고를 때 쓰는 actives 복사본. 대미지로 죽은 몬스터가 actives에서 빠져도 순회가 깨지지 않게 한다.
    private static readonly List<Enemy> effectTargets = new List<Enemy>();
    // 감전 공격이 이어진 위치(맞은 순서). 연출에 넘긴다.
    private static readonly List<Vector2> shockPoints = new List<Vector2>();
    // 범위 버프를 거는 살아 있는 몬스터(사각형). 👿 몬스터 4-3
    private static readonly List<Enemy> buffProviders = new List<Enemy>();

    // 체력이 0이 되어 죽었을 때 발생합니다.
    public static event Action<Enemy> Killed;
    // 처치가 아닌 이유(플레이어 사망 등)로 사라졌을 때 발생합니다. 몬스터별 기록을 지울 때 Killed와 함께 구독합니다.
    public static event Action<Enemy> Despawned;
    // 공격 스킬이나 속성 효과의 대미지를 받았을 때 발생합니다. (출처, 깎인 체력, 방어력에 막힌 대미지) 모두 막혀 체력이 깎이지 않아도 발생합니다.
    // 밸런스 테스트 씬이 출처별 대미지를 모을 때 씁니다.
    public static event Action<DamageSource, int, int> DamageTaken;

    // 체력, 방어력, 공격력, 속도는 모두 이 데이터와 레벨로 계산합니다. 인스펙터의 Stats 값은 덮어씌워집니다.
    [SerializeField] private EnemyData data;
    // 속성 주입 효과의 수치. 없으면 속성 효과 없이 대미지만 받습니다.
    [SerializeField] private ElementSettings elementSettings;

    private Rigidbody2D rb;
    private Collider2D bodyCollider;
    // 회전하는 그림. 충돌 판정과 버프 아이콘이 함께 돌지 않도록 코드로 만든 자식 오브젝트에 있다.
    private SpriteRenderer spriteRenderer;
    // 속성이 주입되지 않았을 때의 색. 풀에서 다시 꺼내질 때 이 색으로 돌아간다.
    private Color baseColor;
    private EnemyElementStatus elementStatus;
    private Player contactTarget;
    private float contactTimer;
    private Vector2 knockbackVelocity;
    private float knockbackTimer;
    // 스포너가 만든 몬스터는 사망하면 파괴하지 않고 이 풀로 돌아간다. 씬에 직접 배치한 몬스터는 null이다.
    private IObjectPool<Enemy> pool;

    // 대각선 이동(삼각형). 남은 거리가 0보다 크면 대각선으로 이동하는 중이다. 직선으로 이동하는 동안 타이머가 줄어 0이 되면 대각선을 시작한다.
    private float diagonalTimer;
    private float diagonalRemaining;
    private Vector2 diagonalDirection;

    // 받고 있는 범위 버프의 배율. 받지 않으면 1이다. 같은 유형은 여러 사각형 범위에 있어도 한 번만(가장 큰 배율) 적용한다.
    private float buffMoveSpeedMultiplier = 1f;
    private float buffDefenseMultiplier = 1f;
    // 버프 아이콘. 스포너가 아이콘 설정을 넘겨야 만들어진다. 씬에 직접 배치한 몬스터는 null이다.
    private EnemyBuffIcons buffIcons;

    public EnemyData Data => data;
    public int Level { get; private set; }
    public int Attack { get; private set; }
    // 이 몬스터가 주변에 거는 범위 버프. 버프를 주지 않는 유형은 None이다. 소환될 때마다 랜덤으로 정한다.
    public EnemyBuffType ProvidedBuff { get; private set; }
    public bool HasMoveSpeedBuff => buffMoveSpeedMultiplier != 1f;
    public bool HasDefenseBuff => buffDefenseMultiplier != 1f;
    // 범위 버프와 속성 효과(초록 둔화)를 적용한 지금 이동 속도.
    public float CurrentMoveSpeed
    {
        get
        {
            float elementMultiplier = elementStatus != null ? elementStatus.MoveSpeedMultiplier : 1f;
            return data != null ? data.MoveSpeed * elementMultiplier * buffMoveSpeedMultiplier : 0f;
        }
    }
    // 속성 주입 상태. ElementSettings가 연결되지 않았으면 null이다.
    public EnemyElementStatus ElementStatus => elementStatus;
    // 몸체 콜라이더를 감싸는 원의 반지름. 공격 지대나 지원 크리쳐에 닿았는지 계산할 때 쓴다.
    public float BodyRadius
    {
        get
        {
            Vector3 extents = bodyCollider.bounds.extents;
            return Mathf.Max(extents.x, extents.y);
        }
    }

    protected override void Awake()
    {
        base.Awake();

        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        spriteRenderer = CreateVisual(GetComponent<SpriteRenderer>());
        baseColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
        bodyCollider = GetComponent<Collider2D>();
        bodyCollider.isTrigger = true;

        if (elementSettings != null)
        {
            elementStatus = new EnemyElementStatus(elementSettings);
        }
        else
        {
            Debug.LogWarning($"{name}: ElementSettings가 연결되지 않아 속성 효과가 적용되지 않습니다.", this);
        }

        // 씬에 직접 배치된 경우를 위해 1레벨로 초기화해 두고, 스포너가 생성 직후 다시 초기화합니다.
        Initialize(1);
    }

    // 프리팹의 SpriteRenderer를 자식 오브젝트로 옮겨 그린다. 원래 SpriteRenderer는 끈다.
    private SpriteRenderer CreateVisual(SpriteRenderer source)
    {
        if (source == null)
        {
            return null;
        }

        var go = new GameObject("Visual") { layer = gameObject.layer };
        go.transform.SetParent(transform, false);

        var visual = go.AddComponent<SpriteRenderer>();
        visual.sprite = source.sprite;
        visual.color = source.color;
        visual.sharedMaterial = source.sharedMaterial;
        visual.flipX = source.flipX;
        visual.flipY = source.flipY;
        visual.drawMode = source.drawMode;
        if (source.drawMode != SpriteDrawMode.Simple)
        {
            visual.size = source.size;
        }

        visual.maskInteraction = source.maskInteraction;
        visual.sortingLayerID = source.sortingLayerID;
        visual.sortingOrder = source.sortingOrder;
        source.enabled = false;
        return visual;
    }

    // 👿 몬스터 2-1: 모든 몬스터는 2초 동안 한 바퀴씩 계속 회전한다.
    private void RotateVisual()
    {
        if (spriteRenderer != null && data != null && data.RotationPeriod > 0f)
        {
            spriteRenderer.transform.Rotate(0f, 0f, -360f / data.RotationPeriod * Time.deltaTime);
        }
    }

    private void OnEnable()
    {
        actives.Add(this);
        // Awake의 Initialize에서 이미 넣었을 수 있으므로 중복 확인한다.
        if (ProvidedBuff != EnemyBuffType.None && !buffProviders.Contains(this))
        {
            buffProviders.Add(this);
        }
    }

    // 풀로 돌아갈 때 지난 생애의 접촉 상태가 다음 생성으로 이어지지 않게 비운다.
    private void OnDisable()
    {
        actives.Remove(this);
        buffProviders.Remove(this);
        contactTarget = null;
        contactTimer = 0f;
        knockbackTimer = 0f;
    }

    public void SetPool(IObjectPool<Enemy> enemyPool)
    {
        pool = enemyPool;
    }

    // 버프 아이콘 설정. 스포너가 몬스터를 만들 때 한 번 넘긴다.
    public void SetBuffIconSettings(EnemyBuffIconSettings settings)
    {
        if (buffIcons == null && settings != null)
        {
            buffIcons = new EnemyBuffIcons(transform, spriteRenderer, settings);
        }
    }

    // 생성되거나 풀에서 다시 꺼내질 때마다 호출되어 체력을 가득 채운다.
    public void Initialize(int level)
    {
        if (data == null)
        {
            Debug.LogError($"{name}: EnemyData가 연결되지 않았습니다.", this);
            return;
        }

        Level = Mathf.Max(1, level);
        SetStats(data.CreateStats(Level));
        Attack = data.GetAttack(Level);

        elementStatus?.Reset();
        if (spriteRenderer != null)
        {
            spriteRenderer.color = baseColor;
        }

        diagonalTimer = data.CoolMovement;
        diagonalRemaining = 0f;

        // 버프 유형은 소환될 때마다 둘 중 하나를 랜덤으로 고른다. 스포너는 켜기 전에 초기화하므로 OnEnable에서 목록에 들어간다.
        ProvidedBuff = data.ProvidesBuff
            ? (UnityEngine.Random.value < 0.5f ? EnemyBuffType.MoveSpeed : EnemyBuffType.Defense)
            : EnemyBuffType.None;
        if (gameObject.activeInHierarchy && ProvidedBuff != EnemyBuffType.None && !buffProviders.Contains(this))
        {
            buffProviders.Add(this);
        }
        else if (ProvidedBuff == EnemyBuffType.None)
        {
            buffProviders.Remove(this);
        }

        buffMoveSpeedMultiplier = 1f;
        buffDefenseMultiplier = 1f;
        buffIcons?.Hide();
    }

    // 공격 스킬의 타격. 속성을 주입(색 변경)한 뒤 대미지를 주므로, 이 타격으로 죽으면 주입된 속성 색으로 사망 파티클이 나온다.
    public void TakeHit(ElementHit hit)
    {
        if (IsDead)
        {
            return;
        }

        if (elementStatus == null)
        {
            TakeDamage(DamageSource.FromHit(hit), hit.Damage);
            return;
        }

        EnemyElementStatus.HitResult result = elementStatus.Apply(hit);
        if (result.Injected && spriteRenderer != null)
        {
            spriteRenderer.color = GetElementColor(elementStatus.Element);
        }

        // 이 타격으로 죽어 풀로 돌아가도 폭발과 감전 공격은 맞은 자리에서 일어난다.
        Vector2 position = transform.position;
        TakeDamage(DamageSource.FromHit(hit), hit.Damage);

        // 파랑 체력 비례 대미지. 방어력을 무시한다. 타격으로 이미 죽었으면 주지 않는다.
        if (result.MaxHpDamagePercent > 0f)
        {
            int maxHpDamage = ElementSettings.GetMaxHpDamage(MaxHp, result.MaxHpDamagePercent);
            TakeDamage(new DamageSource(DamageKind.MaxHpRatio, SkillType.None, Element.Blue), maxHpDamage, true);
        }

        if (result.ExplosionDamage > 0)
        {
            Explode(position, result.ExplosionDamage);
        }

        ShockChain(position, result.Shock);

        if (result.KnockbackMultiplier > 0f && !IsDead)
        {
            StartKnockback(result.KnockbackMultiplier);
        }
    }

    // 사각형의 방어력 버프를 적용한 방어력으로 대미지를 줄인다.
    protected override int ApplyDefense(int damage)
    {
        return UnitStats.ApplyDefense(damage, CurrentDefense);
    }

    // 범위 버프를 적용한 지금 방어력. 소수점 이하는 버린다.
    public int CurrentDefense => Mathf.FloorToInt(stats.Defense * buffDefenseMultiplier + 0.0001f);

    private void Update()
    {
        RotateVisual();

        if (elementStatus == null || IsDead)
        {
            return;
        }

        // 독 대미지와, 노랑이 주입된 동안 반복하는 감전 공격. 한 프레임에는 둘 중 하나만 생긴다.
        EnemyElementStatus.TickResult tick = elementStatus.Tick(Time.deltaTime);
        if (tick.Expired && spriteRenderer != null)
        {
            spriteRenderer.color = baseColor;
        }

        if (tick.PoisonDamage > 0)
        {
            TakeDamage(new DamageSource(DamageKind.Poison, SkillType.None, Element.Purple), tick.PoisonDamage);
        }

        ShockChain(transform.position, tick.Shock);
    }

    private void FixedUpdate()
    {
        if (data == null)
        {
            return;
        }

        // 넉백, 접촉 중에도 버프 범위는 계속 판정해 방어력 버프와 아이콘이 끊기지 않게 한다.
        RefreshReceivedBuffs();

        // 넉백되는 동안에는 추적과 근접 공격을 멈춘다. 화면 밖으로 밀려나도 사라지지 않고 다시 걸어온다.
        if (knockbackTimer > 0f)
        {
            float step = Mathf.Min(knockbackTimer, Time.fixedDeltaTime);
            knockbackTimer -= Time.fixedDeltaTime;
            rb.MovePosition(rb.position + knockbackVelocity * step);
            return;
        }

        // 플레이어와 닿아 있는 동안에는 멈춰서 일정 간격으로 대미지를 줍니다.
        if (contactTarget != null)
        {
            contactTimer -= Time.fixedDeltaTime;
            if (contactTimer <= 0f)
            {
                Player target = contactTarget;
                contactTimer = data.ContactInterval;

                // 대미지를 주면 살짝 밀려난다. 플레이어가 무적이거나 방어력에 모두 막혀 대미지가 0이면 밀려나지 않는다.
                // 막힌 공격도 쿨타임은 소모한다. 무적 중에 닿은 몬스터는 ContactInterval 뒤에 다시 때린다.
                // 이 대미지로 플레이어가 죽으면 모든 몬스터가 풀로 돌아가므로(비활성) 넉백하지 않는다.
                if (target.TakeDamage(Attack) > 0 && gameObject.activeSelf)
                {
                    Knockback(target.transform.position, target.ContactKnockbackDistance, target.ContactKnockbackDuration);
                }
            }
            return;
        }

        Player player = Player.Instance;
        if (player == null)
        {
            return;
        }

        float moveStep = CurrentMoveSpeed * Time.fixedDeltaTime;
        if (data.Movement == EnemyMovement.Diagonal && TryMoveDiagonal(player.transform.position, moveStep))
        {
            return;
        }

        Vector2 next = Vector2.MoveTowards(rb.position, player.transform.position, moveStep);
        rb.MovePosition(next);
    }

    // 대각선 이동(삼각형, 👿 몬스터 4-2). 직선으로 이동한 시간이 주기를 채우면, 플레이어를 향하는 방향에서
    // 왼쪽 또는 오른쪽으로 랜덤 각도만큼 꺾어 정해진 거리를 이동한다. 회피 이동이라 평소 이동 거리(step)에
    // 대각선 속도 배율을 곱한 만큼 빠르게 움직인다. 이번 프레임에 대각선으로 이동했으면 true이다.
    private bool TryMoveDiagonal(Vector2 target, float step)
    {
        if (diagonalRemaining <= 0f)
        {
            diagonalTimer -= Time.fixedDeltaTime;
            if (diagonalTimer > 0f || data.DistanceMovement <= 0f)
            {
                return false;
            }

            Vector2 toTarget = target - rb.position;
            if (toTarget.sqrMagnitude < 0.000001f)
            {
                diagonalTimer = data.CoolMovement;
                return false;
            }

            float angle = UnityEngine.Random.Range(data.MinDiagonalAngle, data.MaxDiagonalAngle);
            if (UnityEngine.Random.value < 0.5f)
            {
                angle = -angle;
            }

            diagonalDirection = Quaternion.Euler(0f, 0f, angle) * toTarget.normalized;
            diagonalRemaining = data.DistanceMovement;
        }

        float distance = Mathf.Min(step * data.DiagonalSpeedMultiplier, diagonalRemaining);
        rb.MovePosition(rb.position + diagonalDirection * distance);
        diagonalRemaining -= distance;
        if (diagonalRemaining <= 0f)
        {
            // 대각선 이동이 끝난 뒤부터 다음 주기를 센다.
            diagonalTimer = data.CoolMovement;
        }

        return true;
    }

    // 하던 대각선 이동을 그만두고 주기를 처음부터 센다. 넉백되거나 플레이어와 닿으면 부른다.
    private void CancelDiagonal()
    {
        if (diagonalRemaining > 0f)
        {
            diagonalRemaining = 0f;
            diagonalTimer = data != null ? data.CoolMovement : 0f;
        }
    }

    // 주변 사각형의 범위 버프를 다시 판정한다(👿 몬스터 4-3). 자신이 거는 버프는 받지 않고,
    // 같은 유형은 여러 사각형 범위에 있어도 가장 큰 배율 하나만 적용한다.
    private void RefreshReceivedBuffs()
    {
        float moveSpeed = 1f;
        float defense = 1f;
        Vector2 position = rb.position;

        foreach (Enemy provider in buffProviders)
        {
            if (provider == this || provider.IsDead || provider.data == null)
            {
                continue;
            }

            float distance = provider.data.BuffDistance;
            if ((provider.rb.position - position).sqrMagnitude > distance * distance)
            {
                continue;
            }

            if (provider.ProvidedBuff == EnemyBuffType.MoveSpeed)
            {
                moveSpeed = Mathf.Max(moveSpeed, provider.data.BuffMoveSpeedMultiplier);
            }
            else if (provider.ProvidedBuff == EnemyBuffType.Defense)
            {
                defense = Mathf.Max(defense, provider.data.BuffDefenceMultiplier);
            }
        }

        buffMoveSpeedMultiplier = moveSpeed;
        buffDefenseMultiplier = defense;
        buffIcons?.Show(HasMoveSpeedBuff, HasDefenseBuff, bodyCollider.bounds.max.y - position.y);
    }

    // 씬 뷰에서 사각형을 선택하면 버프 범위를 보여준다. 게임 화면에는 그리지 않는다.
    private void OnDrawGizmosSelected()
    {
        if (data == null || !data.ProvidesBuff)
        {
            return;
        }

        Gizmos.color = ProvidedBuff == EnemyBuffType.Defense ? new Color(0.3f, 0.5f, 1f) : new Color(1f, 0.6f, 0.2f);
        Gizmos.DrawWireSphere(transform.position, data.BuffDistance);
    }

    // 대미지를 받고 출처와 함께 알린다. 막힌 대미지는 방어력이 줄인 양이며, 남은 체력을 넘은 대미지는 어느 쪽에도 넣지 않는다.
    private void TakeDamage(DamageSource source, int damage, bool ignoreDefense = false)
    {
        if (IsDead || damage <= 0)
        {
            return;
        }

        // 이 대미지로 죽으면 상태가 바뀔 수 있으므로 대미지를 주기 전에 계산한다.
        int blocked = ignoreDefense ? 0 : damage - ApplyDefense(damage);
        int applied = TakeDamage(damage, ignoreDefense);
        if (applied > 0 || blocked > 0)
        {
            DamageTaken?.Invoke(source, applied, blocked);
        }
    }

    // 빨강 폭발. 반경 안의 다른 몬스터에게 속성 주입 없이 대미지를 준다.
    private void Explode(Vector2 center, int damage)
    {
        float radius = elementSettings.ExplosionRadius;
        ElementExplosionEffect.Play(center, radius, GetElementColor(Element.Red));

        effectTargets.Clear();
        effectTargets.AddRange(actives);

        float sqrRadius = radius * radius;
        foreach (Enemy enemy in effectTargets)
        {
            if (enemy != this && !enemy.IsDead && ((Vector2)enemy.transform.position - center).sqrMagnitude <= sqrRadius)
            {
                enemy.TakeDamage(new DamageSource(DamageKind.Explosion, SkillType.None, Element.Red), damage);
            }
        }

        effectTargets.Clear();
    }

    // 노랑 감전 공격(⚡ 속성 3-3). 이 몬스터가 첫 번째 대상이고, 마지막으로 맞은 적에서 반경 안의 가장 가깝고 아직 안 맞은 적으로
    // 대상 수만큼 이어 간다. 속성 주입 없이 대미지만 준다. 이 몬스터가 타격으로 이미 죽었어도 첫 대상으로 세고 맞은 자리에서 이어 간다.
    private void ShockChain(Vector2 origin, EnemyElementStatus.ShockAttack shock)
    {
        if (!shock.Exists || shock.Damage <= 0)
        {
            return;
        }

        var source = new DamageSource(DamageKind.Shock, SkillType.None, Element.Yellow);
        shockPoints.Clear();
        shockPoints.Add(origin);

        effectTargets.Clear();
        effectTargets.AddRange(actives);
        effectTargets.Remove(this);

        if (!IsDead)
        {
            TakeDamage(source, shock.Damage);
        }

        float sqrRadius = elementSettings.ShockChainRadius * elementSettings.ShockChainRadius;
        Vector2 current = origin;
        for (int count = 1; count < shock.TargetCount; count++)
        {
            int nearest = -1;
            float nearestSqr = 0f;
            for (int i = 0; i < effectTargets.Count; i++)
            {
                Enemy enemy = effectTargets[i];
                if (enemy.IsDead)
                {
                    continue;
                }

                float sqr = ((Vector2)enemy.transform.position - current).sqrMagnitude;
                if (sqr <= sqrRadius && (nearest < 0 || sqr < nearestSqr))
                {
                    nearest = i;
                    nearestSqr = sqr;
                }
            }

            if (nearest < 0)
            {
                break;
            }

            // 맞은 적은 후보에서 뺀다. 순서는 상관없으므로 마지막 항목과 바꿔 뺀다.
            Enemy target = effectTargets[nearest];
            effectTargets[nearest] = effectTargets[effectTargets.Count - 1];
            effectTargets.RemoveAt(effectTargets.Count - 1);

            // 이 대미지로 죽어 풀로 돌아가도 다음 적은 맞은 자리에서 찾는다.
            current = target.transform.position;
            shockPoints.Add(current);
            target.TakeDamage(source, shock.Damage);
        }

        effectTargets.Clear();
        ElementShockEffect.Play(shockPoints, GetElementColor(Element.Yellow));
        shockPoints.Clear();
    }

    // 회색 넉백. 플레이어 반대 방향으로 (이동 속도 * 배율 * multiplier)만큼 밀려난다.
    private void StartKnockback(float multiplier)
    {
        Player player = Player.Instance;
        if (player == null)
        {
            return;
        }

        float distance = data.MoveSpeed * elementSettings.KnockbackDistanceMultiplier * multiplier;
        Knockback(player.transform.position, distance, elementSettings.KnockbackDuration);
    }

    // origin 반대 방향으로 duration초 동안 distance만큼 밀려난다. 밀려나는 동안은 추적과 근접 공격을 멈춘다.
    public void Knockback(Vector2 origin, float distance, float duration)
    {
        if (distance <= 0f || duration <= 0f)
        {
            return;
        }

        Vector2 direction = rb.position - origin;
        direction = direction.sqrMagnitude > 0.000001f ? direction.normalized : Vector2.up;

        CancelDiagonal();
        knockbackTimer = duration;
        knockbackVelocity = direction * (distance / duration);
    }

    // 속성 색은 탄환, 블록과 같은 core 색을 쓴다. 속성이 없으면 원래 색이다.
    private Color GetElementColor(Element element)
    {
        if (element == Element.None || BlockManager.Instance == null)
        {
            return baseColor;
        }

        return BlockManager.Instance.GetColorForCore((int)element);
    }

    protected override void OnDied()
    {
        Killed?.Invoke(this);
        // 몬스터 모양과 현재 색(주입된 속성의 색)으로 조각나며 사라진다.
        EnemyDeathParticles.Play(spriteRenderer);
        ReturnToPool();
    }

    // 처치가 아닌 이유(플레이어 사망 등)로 몬스터를 없앤다. Killed를 발생시키지 않으므로 블록, 골드를 드랍하지 않는다.
    public void Despawn(bool playParticles)
    {
        if (!gameObject.activeSelf)
        {
            return;
        }

        if (playParticles)
        {
            EnemyDeathParticles.Play(spriteRenderer);
        }

        Despawned?.Invoke(this);
        ReturnToPool();
    }

    private void ReturnToPool()
    {
        if (pool != null)
        {
            gameObject.SetActive(false);
            pool.Release(this);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.TryGetComponent(out Player player))
        {
            return;
        }

        // 닿는 즉시 한 번 대미지를 주고, 이후 ContactInterval마다 줍니다.
        CancelDiagonal();
        contactTarget = player;
        contactTimer = 0f;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (contactTarget != null && other.gameObject == contactTarget.gameObject)
        {
            contactTarget = null;
        }
    }
}