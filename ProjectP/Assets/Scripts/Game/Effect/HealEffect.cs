using System.Collections.Generic;
using UnityEngine;

// 액티브 스킬 회복 연출. 기획서에 연출 정의가 없어 2026-12-22 사용자 결정을 따른다.
// 플레이어 몸 주변에서 초록 십자 여러 개가 조금씩 시차를 두고 나타나, 위로 올라가며 사라진다.
// - 십자는 몸 너비 안에서 겹치지 않게 칸을 나눠 무작위로 놓고, 몸 아래쪽~가운데 높이에서 나온다.
// - 나올 때 작게 시작해 커지고(처음 15%), 점점 느려지며 올라가고, 수명 후반 절반 동안 옅어진다.
// 십자 스프라이트(CrossSprite)는 실행 중에 만들고, 사라진 십자는 비활성화해 두었다가 다음 회복에 재사용한다.
// 처음 쓸 때 오브젝트가 자동으로 생긴다. 값은 ActiveSkillSettings의 "회복 연출"에서 조정한다.
public class HealEffect : MonoBehaviour
{
    private class Cross
    {
        public SpriteRenderer Renderer;
        public Vector2 Start;
        public Color Color;
        public float Size;
        public float Rise;
        public float Lifetime;
        // 나오기까지 남은 시간(초). Shown이 false인 동안 줄어든다.
        public float Delay;
        public bool Shown;
        public float Elapsed;
    }

    // 나올 때 커지는 구간과 사라지기 시작하는 시점(수명 비율).
    private const float PopInRatio = 0.15f;
    private const float FadeStartRatio = 0.5f;

    private static HealEffect instance;

    private readonly List<Cross> actives = new List<Cross>();
    private readonly Stack<Cross> inactives = new Stack<Cross>();
    private readonly List<int> slots = new List<int>();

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

    // body는 플레이어 몸체의 월드 범위다. 그 주변에서 십자가 올라간다.
    public static void Play(Bounds body, ActiveSkillSettings settings)
    {
        if (settings == null || settings.HealCrossCount <= 0)
        {
            return;
        }

        if (instance == null)
        {
            new GameObject(nameof(HealEffect)).AddComponent<HealEffect>();
        }

        instance.Emit(body, settings);
    }

    private void Emit(Bounds body, ActiveSkillSettings settings)
    {
        int count = settings.HealCrossCount;
        Vector2 center = body.center;
        Vector2 extents = body.extents;

        // 몸 너비를 개수만큼 칸으로 나누고 칸 순서를 섞어, 십자가 한쪽에 몰리지 않으면서 무작위로 나오게 한다.
        slots.Clear();
        for (int i = 0; i < count; i++)
        {
            slots.Add(i);
        }

        for (int i = count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (slots[i], slots[j]) = (slots[j], slots[i]);
        }

        float interval = count > 1 ? settings.HealCrossSpawnTime / (count - 1) : 0f;
        for (int i = 0; i < count; i++)
        {
            Cross cross = inactives.Count > 0 ? inactives.Pop() : CreateCross();
            float slotX = (slots[i] + Random.Range(0.15f, 0.85f)) / count;
            cross.Start = new Vector2(
                center.x + Mathf.Lerp(-extents.x, extents.x, slotX) * 0.9f,
                center.y + Random.Range(-0.6f, 0.2f) * extents.y);
            cross.Color = settings.HealColor;
            cross.Size = Random.Range(settings.HealCrossMinSize, settings.HealCrossMaxSize);
            cross.Rise = settings.HealCrossRise;
            cross.Lifetime = settings.HealCrossLifetime;
            cross.Delay = interval * i;
            cross.Shown = false;
            cross.Elapsed = 0f;
            cross.Renderer.sortingOrder = settings.HealCrossSortingOrder;
            cross.Renderer.gameObject.SetActive(false);
            actives.Add(cross);
        }
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        for (int i = actives.Count - 1; i >= 0; i--)
        {
            Cross cross = actives[i];
            if (!cross.Shown)
            {
                cross.Delay -= deltaTime;
                if (cross.Delay > 0f)
                {
                    continue;
                }

                // 나올 차례가 된 프레임에 넘친 시간만큼 이미 지난 것으로 친다.
                cross.Elapsed = -cross.Delay;
                cross.Shown = true;
                cross.Renderer.gameObject.SetActive(true);
            }
            else
            {
                cross.Elapsed += deltaTime;
            }

            float t = cross.Elapsed / cross.Lifetime;
            if (t >= 1f)
            {
                cross.Renderer.gameObject.SetActive(false);
                actives.RemoveAt(i);
                inactives.Push(cross);
                continue;
            }

            Apply(cross, t);
        }
    }

    private static void Apply(Cross cross, float t)
    {
        // 점점 느려지며 올라간다.
        float eased = 1f - (1f - t) * (1f - t);
        cross.Renderer.transform.position = new Vector3(cross.Start.x, cross.Start.y + cross.Rise * eased, 0f);

        float pop = Mathf.Clamp01(t / PopInRatio);
        float scale = cross.Size * Mathf.Lerp(0.3f, 1f, 1f - (1f - pop) * (1f - pop));
        cross.Renderer.transform.localScale = new Vector3(scale, scale, 1f);

        Color color = cross.Color;
        color.a *= 1f - Mathf.Clamp01((t - FadeStartRatio) / (1f - FadeStartRatio));
        cross.Renderer.color = color;
    }

    private Cross CreateCross()
    {
        var go = new GameObject("HealCross");
        go.transform.SetParent(transform, false);
        go.SetActive(false);

        var spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = CrossSprite.Get();

        return new Cross { Renderer = spriteRenderer };
    }
}
