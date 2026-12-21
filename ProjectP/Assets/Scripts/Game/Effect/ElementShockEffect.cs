using System.Collections.Generic;
using UnityEngine;

// 노랑(감전 공격) 속성이 이어진 경로를 보여주는 임시 연출. 문서에 연출 정의가 없어 맞은 적들을 순서대로 지그재그 선으로 잇고 사라지게만 한다.
// 선은 흰 사각형 스프라이트를 늘이고 돌려서 그리며, 사라진 선은 비활성화해 두었다가 다음 감전 공격에 재사용한다.
// 씬에 배치하면 인스펙터 값으로 조정할 수 있고, 없으면 처음 감전 공격할 때 기본값으로 자동 생성된다.
public class ElementShockEffect : MonoBehaviour
{
    private class Bolt
    {
        public readonly List<SpriteRenderer> Segments = new List<SpriteRenderer>();
        public Color Color;
        public float Elapsed;
    }

    private static ElementShockEffect instance;
    private static Sprite squareSprite;

    [Tooltip("선이 사라지는 시간(초)")]
    [Min(0.05f)]
    [SerializeField] private float duration = 0.25f;

    [Tooltip("선 두께(유닛)")]
    [Min(0.005f)]
    [SerializeField] private float thickness = 0.06f;

    [Tooltip("적과 적 사이를 나누는 꺾임 조각 수. 1이면 직선입니다.")]
    [Min(1)]
    [SerializeField] private int jagCount = 3;

    [Tooltip("꺾이는 점이 직선에서 벗어나는 최대 거리(유닛)")]
    [Min(0f)]
    [SerializeField] private float jagOffset = 0.12f;

    [Tooltip("몬스터(Sorting Order 0) 기준으로 그릴 Sorting Order")]
    [SerializeField] private int sortingOrder = 1;

    private readonly List<Bolt> actives = new List<Bolt>();
    private readonly Stack<Bolt> inactiveBolts = new Stack<Bolt>();
    private readonly Stack<SpriteRenderer> inactiveSegments = new Stack<SpriteRenderer>();
    private readonly List<Vector2> joints = new List<Vector2>();

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    // points를 순서대로 잇는 선을 그린다. 점이 2개보다 적으면 그리지 않는다.
    public static void Play(IReadOnlyList<Vector2> points, Color color)
    {
        if (points == null || points.Count < 2)
        {
            return;
        }

        if (instance == null)
        {
            new GameObject(nameof(ElementShockEffect)).AddComponent<ElementShockEffect>();
        }

        instance.Emit(points, color);
    }

    private void Emit(IReadOnlyList<Vector2> points, Color color)
    {
        Bolt bolt = inactiveBolts.Count > 0 ? inactiveBolts.Pop() : new Bolt();
        bolt.Color = color;
        bolt.Elapsed = 0f;

        // 적과 적 사이를 jagCount 조각으로 나누고, 안쪽 꺾임 점을 선과 수직으로 무작위만큼 비튼다.
        joints.Clear();
        joints.Add(points[0]);
        for (int i = 1; i < points.Count; i++)
        {
            Vector2 from = points[i - 1];
            Vector2 to = points[i];
            Vector2 normal = Vector2.Perpendicular(to - from).normalized;
            for (int j = 1; j < jagCount; j++)
            {
                float t = (float)j / jagCount;
                joints.Add(Vector2.Lerp(from, to, t) + normal * Random.Range(-jagOffset, jagOffset));
            }

            joints.Add(to);
        }

        for (int i = 1; i < joints.Count; i++)
        {
            SpriteRenderer segment = inactiveSegments.Count > 0 ? inactiveSegments.Pop() : CreateSegment();
            Place(segment.transform, joints[i - 1], joints[i]);
            segment.gameObject.SetActive(true);
            bolt.Segments.Add(segment);
        }

        Apply(bolt, 0f);
        actives.Add(bolt);
    }

    private void Update()
    {
        for (int i = actives.Count - 1; i >= 0; i--)
        {
            Bolt bolt = actives[i];
            bolt.Elapsed += Time.deltaTime;

            float t = bolt.Elapsed / duration;
            if (t >= 1f)
            {
                foreach (SpriteRenderer segment in bolt.Segments)
                {
                    segment.gameObject.SetActive(false);
                    inactiveSegments.Push(segment);
                }

                bolt.Segments.Clear();
                actives.RemoveAt(i);
                inactiveBolts.Push(bolt);
                continue;
            }

            Apply(bolt, t);
        }
    }

    // 처음에는 진하게 보이다가 빠르게 옅어진다.
    private static void Apply(Bolt bolt, float t)
    {
        Color color = bolt.Color;
        color.a = (1f - t) * (1f - t);
        foreach (SpriteRenderer segment in bolt.Segments)
        {
            segment.color = color;
        }
    }

    // 1유닛 정사각형을 from에서 to까지 늘이고 돌린다.
    private void Place(Transform segment, Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        segment.position = (from + to) * 0.5f;
        segment.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        // 꺾이는 점에서 선이 끊어져 보이지 않도록 두께만큼 겹친다.
        segment.localScale = new Vector3(delta.magnitude + thickness, thickness, 1f);
    }

    private SpriteRenderer CreateSegment()
    {
        var go = new GameObject("ShockSegment");
        go.transform.SetParent(transform, false);
        go.SetActive(false);

        var spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = GetSquareSprite();
        spriteRenderer.sortingOrder = sortingOrder;
        return spriteRenderer;
    }

    // 한 변이 1유닛인 흰 정사각형. 색은 SpriteRenderer.color로 입힌다.
    private static Sprite GetSquareSprite()
    {
        if (squareSprite == null)
        {
            Texture2D texture = Texture2D.whiteTexture;
            squareSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.width);
        }

        return squareSprite;
    }
}
