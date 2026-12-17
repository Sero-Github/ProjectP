using System;
using System.Collections.Generic;
using UnityEngine;

// 액티브 스킬 폭탄 연출과 타격 시점. ✨ 액티브 스킬 3-2를 따른다.
// 1. 흰 배경이 backgroundFadeTime(0.2초) 동안 주 속성 색으로 서서히 바뀐다(화면을 덮는 사각형을 몬스터 뒤에 그린다).
// 2. 플레이어를 중심으로 흰 원이 waveDuration 동안 화면 끝(또는 가장 먼 적)까지 퍼진다. 원에 닿은 적은 그 순간 타격된다.
// 3. 원이 다 퍼지면 화면이 다시 흰색이므로 배경과 원을 끈다. 그때까지 맞지 않은 적(화면 밖에서 막 나온 적 등)도 모두 타격한다.
// 원 스프라이트(CircleSprite)와 배경 스프라이트는 실행 중에 만들며, 처음 쓸 때 오브젝트가 자동으로 생긴다.
public class BombEffect : MonoBehaviour
{
    private static BombEffect instance;
    private static Sprite squareSprite;

    private readonly HashSet<Enemy> hitEnemies = new HashSet<Enemy>();
    private readonly List<Enemy> targets = new List<Enemy>();

    private SpriteRenderer background;
    private SpriteRenderer wave;
    private Action<Enemy> onHit;
    private Vector2 center;
    private Color color;
    private float fadeTime;
    private float waveDuration;
    private float maxRadius;
    private float elapsed;
    private bool playing;

    public static bool IsPlaying => instance != null && instance.playing;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        background = CreateRenderer("BombBackground", GetSquareSprite());
        wave = CreateRenderer("BombWave", CircleSprite.Get());
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    // center에서 퍼지는 폭탄. 원에 닿은 적마다 onHit을 한 번씩 부른다.
    public static void Play(Vector2 center, Color color, ActiveSkillSettings settings, Action<Enemy> onHit)
    {
        if (instance == null)
        {
            new GameObject(nameof(BombEffect)).AddComponent<BombEffect>();
        }

        instance.Begin(center, color, settings, onHit);
    }

    private void Begin(Vector2 waveCenter, Color waveColor, ActiveSkillSettings settings, Action<Enemy> hit)
    {
        // 앞의 폭탄이 아직 퍼지는 중이면 남은 적을 마저 때리고 새로 시작한다.
        if (playing)
        {
            Finish();
        }

        center = waveCenter;
        color = waveColor;
        onHit = hit;
        fadeTime = settings.BackgroundFadeTime;
        waveDuration = settings.WaveDuration;
        background.sortingOrder = settings.SortingOrder;
        wave.sortingOrder = settings.SortingOrder + 1;
        elapsed = 0f;
        hitEnemies.Clear();
        playing = true;

        Camera cam = Camera.main;
        Vector2 camCenter = cam != null ? (Vector2)cam.transform.position : center;
        Vector2 halfView = cam != null ? new Vector2(cam.orthographicSize * cam.aspect, cam.orthographicSize) : new Vector2(10f, 6f);

        // 배경은 화면보다 조금 크게 덮는다.
        background.transform.position = new Vector3(camCenter.x, camCenter.y, 0f);
        background.transform.localScale = new Vector3(halfView.x * 2.2f, halfView.y * 2.2f, 1f);
        background.gameObject.SetActive(true);
        SetAlpha(background, color, 0f);

        // 원은 화면 네 모서리와 가장 먼 적 중 더 먼 곳까지 퍼진다.
        maxRadius = 0f;
        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                maxRadius = Mathf.Max(maxRadius, Vector2.Distance(center, camCenter + new Vector2(halfView.x * x, halfView.y * y)));
            }
        }

        foreach (Enemy enemy in Enemy.Actives)
        {
            maxRadius = Mathf.Max(maxRadius, Vector2.Distance(center, enemy.transform.position) + enemy.BodyRadius);
        }

        wave.transform.position = new Vector3(center.x, center.y, 0f);
        wave.transform.localScale = Vector3.zero;
        wave.color = Color.white;
        wave.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!playing)
        {
            return;
        }

        elapsed += Time.deltaTime;

        // 1. 배경이 주 속성 색으로 바뀐다.
        if (elapsed < fadeTime)
        {
            SetAlpha(background, color, elapsed / fadeTime);
            return;
        }

        SetAlpha(background, color, 1f);

        // 2. 흰 원이 퍼지며 닿은 적을 때린다.
        float t = waveDuration > 0f ? (elapsed - fadeTime) / waveDuration : 1f;
        if (t >= 1f)
        {
            Finish();
            return;
        }

        float radius = maxRadius * t;
        wave.gameObject.SetActive(true);
        wave.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
        HitEnemies(radius);
    }

    private void HitEnemies(float radius)
    {
        targets.Clear();
        targets.AddRange(Enemy.Actives);
        foreach (Enemy enemy in targets)
        {
            if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy || hitEnemies.Contains(enemy))
            {
                continue;
            }

            float reach = radius + enemy.BodyRadius;
            if (((Vector2)enemy.transform.position - center).sqrMagnitude <= reach * reach)
            {
                hitEnemies.Add(enemy);
                onHit?.Invoke(enemy);
            }
        }

        targets.Clear();
    }

    // 원이 다 퍼졌다. 맞지 않은 적을 모두 때리고 연출을 끈다.
    private void Finish()
    {
        HitEnemies(float.MaxValue / 4f);
        playing = false;
        onHit = null;
        hitEnemies.Clear();
        background.gameObject.SetActive(false);
        wave.gameObject.SetActive(false);
    }

    private SpriteRenderer CreateRenderer(string objectName, Sprite sprite)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(transform, false);
        go.SetActive(false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        return renderer;
    }

    private static void SetAlpha(SpriteRenderer renderer, Color baseColor, float alpha)
    {
        baseColor.a = Mathf.Clamp01(alpha);
        renderer.color = baseColor;
    }

    // 한 변이 1유닛인 흰 사각형.
    private static Sprite GetSquareSprite()
    {
        if (squareSprite == null)
        {
            Texture2D texture = Texture2D.whiteTexture;
            squareSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.width);
            squareSprite.name = "BombSquare";
        }

        return squareSprite;
    }
}
