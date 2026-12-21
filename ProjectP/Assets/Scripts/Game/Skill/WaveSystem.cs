using System.Collections.Generic;
using UnityEngine;

// 파동을 관리한다. ⚔️ 스킬 문서 3-2(파동)와 2026-12-18 회의록 1-2를 따른다.
// - 파동은 플레이어 위치의 점에서 시작한 빈 고리가 일정한 속도로 최대 지름까지 커진다.
// - 고리는 커지는 동안 함께 연해져, 최대 지름에 닿는 순간 사라진다. 그 뒤에는 대미지를 주지 않는다.
// - 고리 선이 지나가는 몬스터는 파동마다 한 번만 맞는다. 다른 파동(다른 속성 포함)에는 따로 맞으므로 대미지가 겹친다.
// 씬에 배치하면 인스펙터 값으로 조정할 수 있고, 없으면 처음 파동이 생길 때 기본값으로 자동 생성된다.
public class WaveSystem : MonoBehaviour
{
    private class Wave
    {
        public readonly HashSet<Enemy> HitEnemies = new HashSet<Enemy>();
        public ElementHit Hit;
        public Color Color;
        public Vector2 Center;
        public float MaxRadius;
        public float Duration;
        public float HalfWidth;
        public float Elapsed;
        // 지난 프레임의 반경. 지난 프레임과 이번 프레임 반경 사이를 고리가 쓸고 지나간 것으로 보고 판정한다.
        public float PreviousRadius;
        public float Radius;
        public LineRenderer Line;
    }

    // 고리를 이루는 선분 수.
    private const int Segments = 64;
    // 고리는 폭발 연출(-1)과 몬스터(0)보다 아래에 그린다.
    private const int RingSortingOrder = -2;

    private static WaveSystem instance;
    // 원 위의 점(반경 1). 고리를 그릴 때 반경을 곱해 쓴다.
    private static Vector3[] unitCircle;

    [Tooltip("파동이 생길 때 고리의 불투명도. 커지는 동안 0까지 연해집니다.")]
    [Range(0f, 1f)]
    [SerializeField] private float startAlpha = 0.9f;

    private readonly List<Wave> waves = new List<Wave>();
    private readonly Stack<Wave> wavePool = new Stack<Wave>();
    private readonly Stack<LineRenderer> linePool = new Stack<LineRenderer>();
    // 타격하다 몬스터가 죽어 Enemy.Actives가 바뀌어도 순회가 깨지지 않도록 복사해 쓴다.
    private readonly List<Enemy> enemyBuffer = new List<Enemy>();
    private readonly Vector3[] linePositions = new Vector3[Segments];
    private Material lineMaterial;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    private void OnEnable()
    {
        Enemy.Killed += OnEnemyRemoved;
        Enemy.Despawned += OnEnemyRemoved;
    }

    private void OnDisable()
    {
        Enemy.Killed -= OnEnemyRemoved;
        Enemy.Despawned -= OnEnemyRemoved;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }

        if (lineMaterial != null)
        {
            Destroy(lineMaterial);
        }
    }

    // 플레이어 위치에 파동을 하나 만든다. duration 동안 반경 0에서 maxRadius까지 커지며 연해지고, 끝나면 사라진다.
    public static void Spawn(Vector2 center, float maxRadius, float duration, float ringWidth, ElementHit hit)
    {
        if (maxRadius <= 0f || duration <= 0f)
        {
            return;
        }

        WaveSystem system = GetInstance();
        Wave wave = system.wavePool.Count > 0 ? system.wavePool.Pop() : new Wave();
        wave.HitEnemies.Clear();
        wave.Hit = hit;
        wave.Color = GetElementColor(hit.Element);
        wave.Center = center;
        wave.MaxRadius = maxRadius;
        wave.Duration = duration;
        wave.HalfWidth = ringWidth * 0.5f;
        wave.Elapsed = 0f;
        wave.PreviousRadius = 0f;
        wave.Radius = 0f;
        wave.Line = system.TakeLine(center, ringWidth);
        system.waves.Add(wave);
        system.ApplyVisual(wave);
    }

    private static WaveSystem GetInstance()
    {
        if (instance == null)
        {
            new GameObject(nameof(WaveSystem)).AddComponent<WaveSystem>();
        }

        return instance;
    }

    private void Update()
    {
        if (waves.Count == 0)
        {
            return;
        }

        enemyBuffer.Clear();
        enemyBuffer.AddRange(Enemy.Actives);

        for (int i = waves.Count - 1; i >= 0; i--)
        {
            Wave wave = waves[i];
            wave.Elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(wave.Elapsed / wave.Duration);
            wave.PreviousRadius = wave.Radius;
            wave.Radius = wave.MaxRadius * progress;

            // 최대 지름에 닿는 프레임까지는 그 사이를 쓸고 지나간 몬스터를 맞히고, 그 뒤에는 대미지 없이 사라진다.
            HitEnemies(wave);

            if (progress >= 1f)
            {
                waves.RemoveAt(i);
                ReleaseWave(wave);
                continue;
            }

            ApplyVisual(wave);
        }

        enemyBuffer.Clear();
    }

    // 이번 프레임에 고리가 쓸고 지나간 띠(지난 반경 ~ 이번 반경, 선 두께 포함)에 몸이 걸친 몬스터를 맞힌다.
    // 띠로 판정하므로 프레임이 떨어져 고리가 크게 움직여도 몬스터를 건너뛰지 않고, 이미 지나간 안쪽 몬스터는 다시 맞지 않는다.
    private void HitEnemies(Wave wave)
    {
        float inner = wave.PreviousRadius - wave.HalfWidth;
        float outer = wave.Radius + wave.HalfWidth;

        foreach (Enemy enemy in enemyBuffer)
        {
            // 앞서 다른 몬스터나 다른 파동의 타격으로 죽었을 수 있다.
            if (enemy.IsDead || !enemy.isActiveAndEnabled || wave.HitEnemies.Contains(enemy))
            {
                continue;
            }

            float distance = ((Vector2)enemy.transform.position - wave.Center).magnitude;
            float bodyRadius = enemy.BodyRadius;
            if (distance - bodyRadius > outer || distance + bodyRadius < inner)
            {
                continue;
            }

            // 타격으로 죽으면 OnEnemyRemoved에서 기록이 지워지므로 타격 전에 기록한다.
            wave.HitEnemies.Add(enemy);
            enemy.TakeHit(wave.Hit);
        }
    }

    // 죽거나 사라진 몬스터는 재사용될 수 있으므로, 새 몬스터로 나왔을 때 같은 파동에 맞을 수 있도록 기록을 지운다.
    private void OnEnemyRemoved(Enemy enemy)
    {
        foreach (Wave wave in waves)
        {
            wave.HitEnemies.Remove(enemy);
        }
    }

    // 반경에 맞춰 고리를 다시 그리고, 커진 정도만큼 연하게 한다.
    private void ApplyVisual(Wave wave)
    {
        Vector3[] circle = GetUnitCircle();
        for (int i = 0; i < Segments; i++)
        {
            linePositions[i] = circle[i] * wave.Radius;
        }

        wave.Line.SetPositions(linePositions);

        Color color = wave.Color;
        color.a = startAlpha * (1f - wave.Elapsed / wave.Duration);
        wave.Line.startColor = color;
        wave.Line.endColor = color;
    }

    private LineRenderer TakeLine(Vector2 center, float ringWidth)
    {
        LineRenderer line = linePool.Count > 0 ? linePool.Pop() : CreateLine();
        line.transform.position = center;
        line.widthMultiplier = ringWidth;
        line.gameObject.SetActive(true);
        return line;
    }

    private void ReleaseWave(Wave wave)
    {
        wave.Line.gameObject.SetActive(false);
        linePool.Push(wave.Line);
        wave.Line = null;
        wave.HitEnemies.Clear();
        wavePool.Push(wave);
    }

    private LineRenderer CreateLine()
    {
        var go = new GameObject("WaveRing");
        go.transform.SetParent(transform, false);
        go.SetActive(false);

        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = Segments;
        line.numCornerVertices = 0;
        line.numCapVertices = 0;
        line.alignment = LineAlignment.View;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sortingOrder = RingSortingOrder;
        line.sharedMaterial = GetLineMaterial();
        return line;
    }

    // LineRenderer는 기본 머티리얼이 없으므로 스프라이트 기본 셰이더(Always Included Shaders에 포함)로 만든다.
    private Material GetLineMaterial()
    {
        if (lineMaterial == null)
        {
            lineMaterial = new Material(Shader.Find("Sprites/Default")) { name = "WaveRing" };
        }

        return lineMaterial;
    }

    private static Vector3[] GetUnitCircle()
    {
        if (unitCircle != null)
        {
            return unitCircle;
        }

        unitCircle = new Vector3[Segments];
        for (int i = 0; i < Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            unitCircle[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        }

        return unitCircle;
    }

    // 속성 색은 탄환, 블록과 같은 core 색을 쓴다.
    private static Color GetElementColor(Element element)
    {
        return BlockManager.Instance != null ? BlockManager.Instance.GetColorForCore((int)element) : Color.white;
    }
}
