using System.Collections.Generic;
using UnityEngine;

// 플레이어를 지원하는 작은 화살촉 모양 크리쳐. ⚔️ 스킬 문서 3-4와 2026-12-06 회의록 1-2(지원 리메이크)를 따른다.
// 1. 등장: 풀에서 꺼낸 다음 프레임에 플레이어 위치에서 나타나 플레이어 주위의 원으로 간다.
// 2. 돌진: SupportShooter가 고른 타겟을 향해 지금 위치에서 날아간다. 원을 돌던 느린 속도에서 최고 속도까지 점점 빨라진다.
//    새로 부딪친 적을 타격하면 쿨타임이 시작된다. 출격할 때 이미 타겟에 닿아 있으면 그 자리에서 바로 타격한다.
// 3. 통과: 같은 방향으로 적의 몸을 빠져나갈 만큼 더 날아간다.
// 4. 복귀: 왼쪽(반시계)으로 일정한 반지름의 원호를 그리며 돌아, 플레이어 주위 원의 조금 앞쪽을 향해 날아간다.
// 5. 회전: 원에 닿으면 플레이어를 중심으로 반시계 방향으로 돈다.
// 타격한 뒤(3~5)에는 원을 도는 속도까지 점점 느려진다. 쿨타임이 끝나면 SupportShooter가 다음 타겟을 골라 2로 보낸다.
// 화면에 적이 없으면 계속 돌며 기다린다. 돌진 중 타겟이 먼저 죽으면 쿨타임 없이 바로 다음 타겟을 고르고, 없으면 원으로 돌아간다.
// 몸체는 언제나 충돌 판정이 있어, 쿨타임 중에도 지나가다 부딪친 적에게 대미지를 준다.
// 적 하나는 닿을 때 한 번만 맞고, 떨어졌다가 다시 닿거나 닿은 채로 다시 타겟이 되면 또 맞는다. 쿨타임을 시작하는 것은 돌진 중의 타격뿐이다.
// 플레이어가 죽으면(게임 오버) 몬스터와 같은 파티클로 터지며 사라지고, 다음 라운드가 시작되면 다시 나타난다.
// 끝이 이동 방향을 가리키는 몸체(PointerSprite)에 속성 색을 옅게 입힌 꼬리(TrailRenderer)가 따라온다.
// 꼬리는 지나간 자리를 일정 시간 남기므로 빠를수록 길고 느릴수록 짧다. 이동은 SupportShooter가 매 프레임 Tick으로 진행한다.
public class SupportCreature : MonoBehaviour
{
    private enum State
    {
        Hidden,
        Dash,
        Pass,
        Return,
        Circle,
        // 게임 오버로 터져 사라진 상태. Respawn 전까지 움직이지 않는다.
        Destroyed,
    }

    // 이번 프레임에 지나간 선분에 닿은 적. t는 선분 위에서 처음 닿은 위치의 비율(0~1)이다.
    private struct Contact
    {
        public Enemy Enemy;
        public float T;
        public Vector2 Point;
        public float Reach;
    }

    // 몸체 판정 반지름. 화살촉 길이에 대한 비율이며 폭의 절반 정도이다.
    private const float HitRadiusRatio = 0.25f;
    // 꼬리 점을 새로 찍는 최소 이동 거리(유닛). 작을수록 원호가 매끄럽다.
    private const float TailMinVertexDistance = 0.02f;
    // 복귀할 때 노리는 지점. 플레이어 주위 원에서 크리쳐가 있는 방향보다 이만큼(라디안) 반시계 쪽 앞이라, 원에 비스듬히 들어가 그대로 돈다.
    private const float ReturnLeadAngle = 0.5f;
    // 원으로 돌아갈 방향이 거의 정반대(이 각도 이상)이면 원을 도는 방향과 같은 왼쪽으로 돈다.
    private const float ForceLeftTurnAngle = 170f;
    // 몸체가 이동 방향을 따라 도는 최대 속도(도/초). 출격할 때나 원에 올라탈 때 방향이 갑자기 바뀌어도 부드럽게 돈다.
    private const float FaceTurnSpeed = 720f;

    // 지금 몸체에 닿아 있는 적. 여기에 있는 동안은 다시 타겟이 되어 돌진할 때 말고는 맞지 않는다.
    private readonly HashSet<Enemy> touching = new HashSet<Enemy>();
    private readonly List<Contact> contacts = new List<Contact>();

    private SupportData data;
    // 몸체는 자식에 두어 회전·크기를 몸체에만 준다.
    private Transform body;
    private SpriteRenderer bodyRenderer;
    // 꼬리는 크기가 없는 자식 오브젝트에 붙이고, 매 프레임 몸체의 뒤쪽 파인 점으로 옮긴다.
    private TrailRenderer trail;
    private Color color;
    private State state;

    private Enemy target;
    // 부딪친 적에게 줄 타격. SupportShooter가 매 프레임 지금 블록 스탯으로 정해 넘긴다.
    private ElementHit hit;
    // 돌진 중 타격한 뒤 흐를 쿨타임. 출격할 때 그 순간의 블록 스탯으로 정해진다.
    private float sortieCooldown;
    // 돌진하다 이번 프레임에 타격했으면, 같은 프레임에 통과 상태의 판정을 한 번 더 하지 않는다.
    private bool dashStruckThisFrame;

    // 지금 속도(유닛/초)와, 통과·복귀 중의 진행 방향(라디안).
    private float speed;
    private float heading;
    private float passRemaining;
    // 복귀 중 플레이어와의 거리 - 원 반지름. 부호가 바뀌면 원을 지난 것이다.
    private float radialOffset;
    private bool hasRadialOffset;
    // 플레이어 주위 원 위의 각도(라디안).
    private float circleAngle;
    // 몸체가 향하려는 각도(도).
    private float facingAngle;

    public bool IsHidden => state == State.Hidden;
    // 쿨타임이 끝났고 돌진 중이 아니면 다음 타겟이 필요하다. 터져 사라진 동안에는 출격하지 않는다.
    public bool NeedsTarget => state != State.Dash && state != State.Destroyed && CooldownTimer <= 0f;
    // 돌진 중인 타겟. 같은 속성의 다른 크리쳐는 가능하면 이 적을 피한다.
    public Enemy Target => state == State.Dash ? target : null;
    // 돌진 중이 아닐 때 흐른다.
    public float CooldownTimer { get; set; }

    // 풀에서 꺼낼 때마다 호출된다. 출격 중이던 상태는 모두 버리고, 다음 Tick에 플레이어 위치에서 나타난다.
    public void Initialize(SupportData supportData, Color elementColor, int sortingOrder)
    {
        data = supportData;
        color = elementColor;

        if (body == null)
        {
            var bodyObject = new GameObject("Body");
            bodyObject.transform.SetParent(transform, false);
            body = bodyObject.transform;
            bodyRenderer = bodyObject.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = PointerSprite.Get();
        }

        bodyRenderer.sortingOrder = sortingOrder;
        bodyRenderer.color = color;
        body.localScale = new Vector3(data.CreatureSize, data.CreatureSize, 1f);
        SetupTrail(sortingOrder - 1);

        Hide();
    }

    // origin은 아직 나타나지 않았을 때 나타날 위치(플레이어)이다. 보이는 중이면 지금 위치와 속도에서 이어서 출발한다.
    // cooldown은 돌진 중 타격한 뒤 흐를 쿨타임이다.
    public void Launch(Vector2 origin, Enemy enemy, float cooldown)
    {
        if (state == State.Hidden)
        {
            Appear(origin);
        }

        target = enemy;
        sortieCooldown = cooldown;
        state = State.Dash;
    }

    // 게임 오버: 몬스터와 같은 사망 파티클을 내고 사라진다. 아직 나타나지 않았으면 조용히 멈춘다.
    public void Explode()
    {
        if (state == State.Destroyed)
        {
            return;
        }

        if (state != State.Hidden)
        {
            EnemyDeathParticles.Play(bodyRenderer);
            bodyRenderer.enabled = false;
            // 남은 꼬리는 지우지 않고 그대로 옅어지게 둔다.
            trail.emitting = false;
        }

        state = State.Destroyed;
        target = null;
        touching.Clear();
    }

    // 다음 라운드 시작: 다음 Tick에 플레이어 위치에서 다시 나타나며, 바로 출격할 수 있다.
    public void Respawn()
    {
        Hide();
        CooldownTimer = 0f;
    }

    // home은 플레이어 위치, contactHit은 부딪친 적에게 줄 지금 블록 스탯의 타격이다.
    public void Tick(float deltaTime, Vector2 home, ElementHit contactHit)
    {
        if (state == State.Destroyed)
        {
            return;
        }

        hit = contactHit;
        if (state != State.Dash && CooldownTimer > 0f)
        {
            CooldownTimer -= deltaTime;
        }

        Vector2 from = transform.position;
        switch (state)
        {
            case State.Hidden:
                Appear(home);
                StartReturn();
                from = home;
                break;
            case State.Dash:
                UpdateDash(deltaTime);
                break;
            case State.Pass:
                UpdatePass(deltaTime);
                break;
            case State.Return:
                UpdateReturn(deltaTime, home);
                break;
            case State.Circle:
                UpdateCircle(deltaTime, home);
                break;
        }

        // 돌진 중의 타격은 UpdateDash에서 처리한다. 그 밖에는 지나간 선분에 새로 닿은 적을 모두 타격한다.
        if (state != State.Dash && !dashStruckThisFrame)
        {
            HitContacts(from, transform.position);
        }

        dashStruckThisFrame = false;
        UpdateVisual(deltaTime);
    }

    private void Hide()
    {
        SetVisible(false);
        state = State.Hidden;
        target = null;
        touching.Clear();
    }

    private void Appear(Vector2 position)
    {
        transform.position = position;
        speed = data.OrbitSpeed;
        heading = 0f;
        facingAngle = 0f;
        body.rotation = Quaternion.identity;
        PlaceTrailAtNotch(0f);
        SetVisible(true);
    }

    private void UpdateDash(float deltaTime)
    {
        if (target == null || target.IsDead || !target.isActiveAndEnabled)
        {
            // 타겟을 잃었다. 쿨타임이 없으므로 SupportShooter가 다음 프레임에 새 타겟을 고르고, 없으면 원으로 돌아간다.
            target = null;
            StartReturn();
            return;
        }

        speed = Mathf.Min(data.MoveSpeed, speed + data.DashAcceleration * deltaTime);

        Vector2 from = transform.position;
        Vector2 to = Vector2.MoveTowards(from, target.transform.position, speed * deltaTime);
        Vector2 step = to - from;
        if (step.sqrMagnitude > 0.000001f)
        {
            heading = Mathf.Atan2(step.y, step.x);
        }

        // 빠르게 움직여도 적을 건너뛰지 않도록 이번 프레임에 지나는 선분으로 잰다.
        // 이미 닿아 있던 적을 빼고 가장 먼저 새로 닿는 적에서 멈춰 타격한다. 그 뒤의 적은 통과하며 다음 프레임에 맞는다.
        // 타겟에 이미 닿아 있으면 새로 닿을 수 없어 타겟에 붙은 채 돌진이 끝나지 않으므로, 지금 자리에서 바로 타격한다.
        CollectContacts(from, to);
        int strikeIndex = -1;
        for (int i = 0; i < contacts.Count; i++)
        {
            Contact contact = contacts[i];
            if (touching.Contains(contact.Enemy))
            {
                if (contact.Enemy != target)
                {
                    continue;
                }

                contact.T = 0f;
                contact.Point = from;
                contacts[i] = contact;
                strikeIndex = i;
                break;
            }

            if (strikeIndex < 0 || contact.T < contacts[strikeIndex].T)
            {
                strikeIndex = i;
            }
        }

        if (strikeIndex < 0)
        {
            Move(to);
            RefreshTouching();
            return;
        }

        Contact strike = contacts[strikeIndex];
        Move(strike.Point);

        // 이미 닿아 있던 적(T가 -1)과 멈춘 지점까지 닿은 적만 닿아 있는 것으로 남긴다.
        RefreshTouching();
        foreach (Contact contact in contacts)
        {
            if (contact.T > strike.T)
            {
                touching.Remove(contact.Enemy);
            }
        }

        Strike(strike.Enemy, strike.Reach);
    }

    // 돌진 중 타격: 쿨타임을 시작하고 적을 지나 둥글게 돌아 플레이어 주위를 돈다.
    // reach는 부딪친 거리(적 반지름 + 크리쳐 판정 반지름)이며, 그 두 배를 더 가 적의 반대편으로 빠져나간다.
    private void Strike(Enemy enemy, float reach)
    {
        target = null;
        CooldownTimer = sortieCooldown;
        passRemaining = reach * 2f;
        state = State.Pass;
        dashStruckThisFrame = true;

        enemy.TakeHit(hit);
    }

    // 선분 from → to에 새로 닿은 적을 모두 타격하고, 닿아 있는 적 목록을 이번 프레임 것으로 바꾼다.
    private void HitContacts(Vector2 from, Vector2 to)
    {
        CollectContacts(from, to);
        RefreshTouching();

        // 타격으로 적이 죽거나 폭발해 Enemy.Actives가 바뀌어도 되도록, 모은 뒤에 타격한다.
        foreach (Contact contact in contacts)
        {
            if (contact.T >= 0f && !contact.Enemy.IsDead)
            {
                contact.Enemy.TakeHit(hit);
            }
        }
    }

    // 닿아 있는 적 목록을 이번 프레임 접촉으로 바꾼다. 새로 닿은 적은 T를 그대로, 이미 닿아 있던 적은 T를 -1로 표시해 둔다.
    private void RefreshTouching()
    {
        for (int i = 0; i < contacts.Count; i++)
        {
            Contact contact = contacts[i];
            if (touching.Contains(contact.Enemy))
            {
                contact.T = -1f;
                contacts[i] = contact;
            }
        }

        touching.Clear();
        foreach (Contact contact in contacts)
        {
            touching.Add(contact.Enemy);
        }
    }

    private void CollectContacts(Vector2 from, Vector2 to)
    {
        contacts.Clear();
        Vector2 segment = to - from;
        float lengthSquared = segment.sqrMagnitude;
        float hitRadius = data.CreatureSize * HitRadiusRatio;

        IReadOnlyList<Enemy> enemies = Enemy.Actives;
        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy enemy = enemies[i];
            if (enemy.IsDead || !enemy.isActiveAndEnabled)
            {
                continue;
            }

            Vector2 center = enemy.transform.position;
            float t = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(center - from, segment) / lengthSquared) : 0f;
            Vector2 closest = from + segment * t;
            float reach = enemy.BodyRadius + hitRadius;
            if ((center - closest).sqrMagnitude <= reach * reach)
            {
                contacts.Add(new Contact { Enemy = enemy, T = t, Point = closest, Reach = reach });
            }
        }
    }

    private void UpdatePass(float deltaTime)
    {
        SlowDown(deltaTime);

        float step = Mathf.Min(passRemaining, speed * deltaTime);
        passRemaining -= step;
        Move((Vector2)transform.position + Direction(heading) * step);

        if (passRemaining <= 0f)
        {
            StartReturn();
        }
    }

    private void StartReturn()
    {
        hasRadialOffset = false;
        state = State.Return;
    }

    // 진행 방향을 최대 speed / turnRadius(라디안/초)씩만 틀어 원호를 그리며 플레이어 주위 원으로 간다.
    // 원을 지나는 순간 원에 올라탄다.
    private void UpdateReturn(float deltaTime, Vector2 home)
    {
        SlowDown(deltaTime);

        Vector2 position = transform.position;
        Vector2 fromHome = position - home;
        float angleFromHome = fromHome.sqrMagnitude > 0.000001f ? Mathf.Atan2(fromHome.y, fromHome.x) : heading;
        Vector2 aim = home + Direction(angleFromHome + ReturnLeadAngle) * data.OrbitRadius;
        Vector2 toAim = aim - position;

        float desired = Mathf.Atan2(toAim.y, toAim.x) * Mathf.Rad2Deg;
        float turn = Mathf.DeltaAngle(heading * Mathf.Rad2Deg, desired);
        if (Mathf.Abs(turn) >= ForceLeftTurnAngle)
        {
            turn = Mathf.Abs(turn);
        }

        float maxTurn = speed / data.TurnRadius * deltaTime * Mathf.Rad2Deg;
        heading += Mathf.Clamp(turn, -maxTurn, maxTurn) * Mathf.Deg2Rad;

        Vector2 next = position + Direction(heading) * (speed * deltaTime);
        Move(next);

        float offset = (next - home).magnitude - data.OrbitRadius;
        if (hasRadialOffset && (offset == 0f || (offset > 0f) != (radialOffset > 0f)))
        {
            Vector2 fromHomeNext = next - home;
            circleAngle = Mathf.Atan2(fromHomeNext.y, fromHomeNext.x);
            state = State.Circle;
            return;
        }

        radialOffset = offset;
        hasRadialOffset = true;
    }

    // 플레이어를 중심으로 반시계 방향으로 돈다. 타격 뒤 아직 빠르면 원을 도는 속도까지 마저 느려진다.
    private void UpdateCircle(float deltaTime, Vector2 home)
    {
        SlowDown(deltaTime);

        circleAngle += speed / data.OrbitRadius * deltaTime;
        circleAngle = Mathf.Repeat(circleAngle, Mathf.PI * 2f);
        heading = circleAngle + Mathf.PI * 0.5f;
        Move(home + Direction(circleAngle) * data.OrbitRadius);
    }

    private void SlowDown(float deltaTime)
    {
        speed = Mathf.Max(data.OrbitSpeed, speed - data.ReturnDeceleration * deltaTime);
    }

    private static Vector2 Direction(float angle)
    {
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    // 움직인 방향을 몸체가 향할 방향으로 삼는다. 움직이지 않은 프레임에는 마지막 방향을 그대로 둔다.
    private void Move(Vector2 next)
    {
        Vector2 direction = next - (Vector2)transform.position;
        if (direction.sqrMagnitude > 0.000001f)
        {
            facingAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }

        transform.position = next;
    }

    // 몸체를 이동 방향으로 돌리고 꼬리 시작점을 따라 옮긴다.
    private void UpdateVisual(float deltaTime)
    {
        float bodyAngle = Mathf.MoveTowardsAngle(body.eulerAngles.z, facingAngle, FaceTurnSpeed * deltaTime);
        body.rotation = Quaternion.Euler(0f, 0f, bodyAngle);
        PlaceTrailAtNotch(bodyAngle);
    }

    // 꼬리는 TrailRenderer로 그린다. 지나간 자리가 tailTime초 동안 남아, 꼬리 길이가 속도에 비례한다.
    // 시작 폭은 몸체의 파인 점 위치 폭과 같고, 끝으로 갈수록 0까지 가늘어진다. 불투명도도 tailAlpha에서 0으로 옅어진다.
    // 재질은 몸체 스프라이트와 같은 기본 스프라이트 재질을 써서 2D 렌더러에서 같은 방식으로 그린다.
    private void SetupTrail(int sortingOrder)
    {
        if (trail == null)
        {
            var trailObject = new GameObject("Tail");
            trailObject.transform.SetParent(transform, false);
            trail = trailObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = bodyRenderer.sharedMaterial;
            trail.minVertexDistance = TailMinVertexDistance;
            // 시작 끝을 둥글게 하면 파인 점보다 앞(몸체 안쪽)으로 튀어나오므로 끝은 평평하게 둔다.
            trail.numCapVertices = 0;
            trail.numCornerVertices = 2;
            trail.autodestruct = false;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        }

        trail.time = data.TailTime;
        // 시작 폭을 파인 점 위치에서 화살촉 좌우 바깥 변 사이의 폭에 맞춰, 꼬리가 몸체 옆으로 삐져나오지 않게 한다.
        trail.widthMultiplier = data.CreatureSize * PointerSprite.WidthAtNotch;
        trail.sortingOrder = sortingOrder;

        Color tailStart = color;
        tailStart.a = data.TailAlpha;
        Color tailEnd = tailStart;
        tailEnd.a = 0f;
        trail.startColor = tailStart;
        trail.endColor = tailEnd;
    }

    // 꼬리가 나오는 점을 몸체의 뒤쪽 파인 점으로 옮긴다. bodyAngle은 몸체의 Z 회전(도)이다.
    private void PlaceTrailAtNotch(float bodyAngle)
    {
        float notchDistance = data.CreatureSize * PointerSprite.NotchX;
        float radians = bodyAngle * Mathf.Deg2Rad;
        trail.transform.localPosition = new Vector3(Mathf.Cos(radians) * notchDistance, Mathf.Sin(radians) * notchDistance, 0f);
    }

    // 숨길 때와 다시 나타날 때 남은 꼬리를 지워, 플레이어 위치로 옮겨 가며 생기는 긴 선이 그려지지 않게 한다.
    private void SetVisible(bool visible)
    {
        bodyRenderer.enabled = visible;
        trail.Clear();
        trail.emitting = visible;
    }
}
