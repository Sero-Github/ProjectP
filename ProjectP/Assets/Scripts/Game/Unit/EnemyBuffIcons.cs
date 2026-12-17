using System;
using UnityEngine;

// 범위 버프 아이콘 설정. EnemySpawnSettings에 두고 스포너가 몬스터를 만들 때 넘긴다.
[Serializable]
public class EnemyBuffIconSettings
{
    [Tooltip("이동 속도 버프 아이콘 (신발)")]
    [SerializeField] private Sprite moveSpeedIcon;

    [Tooltip("방어력 버프 아이콘 (방패)")]
    [SerializeField] private Sprite defenseIcon;

    [Tooltip("아이콘 색. 알파는 아래 불투명도로 덮어씁니다.")]
    [SerializeField] private Color color = new Color(0.15f, 0.15f, 0.15f, 1f);

    [Tooltip("아이콘 불투명도")]
    [Range(0f, 1f)]
    [SerializeField] private float alpha = 0.8f;

    [Tooltip("아이콘 한 변의 크기(유닛). 몬스터 크기와 관계없이 화면에서 이 크기로 보입니다.")]
    [Min(0.01f)]
    [SerializeField] private float size = 0.3f;

    [Tooltip("몬스터 몸체 위쪽 끝에서 아이콘 아래쪽까지의 간격(유닛)")]
    [Min(0f)]
    [SerializeField] private float gap = 0.05f;

    [Tooltip("두 아이콘을 나란히 놓을 때의 간격(유닛)")]
    [Min(0f)]
    [SerializeField] private float spacing = 0.04f;

    public Sprite MoveSpeedIcon => moveSpeedIcon;
    public Sprite DefenseIcon => defenseIcon;
    public Color Color => new Color(color.r, color.g, color.b, alpha);
    public float Size => size;
    public float Gap => gap;
    public float Spacing => spacing;
}

// 몬스터 머리 위에 받고 있는 범위 버프 아이콘을 보여준다. 👿 몬스터 4-3
// 몬스터의 자식 SpriteRenderer 두 개로 만들고, 받은 버프만 켠다. 두 버프를 함께 받으면 이동 속도, 방어력 순으로 나란히 놓는다.
// 몬스터 프리팹 크기(스케일)와 관계없이 설정한 크기로 보이도록 자식의 로컬 크기를 부모 스케일로 나눈다.
public class EnemyBuffIcons
{
    private readonly Transform owner;
    private readonly EnemyBuffIconSettings settings;
    private readonly SpriteRenderer moveSpeedRenderer;
    private readonly SpriteRenderer defenseRenderer;
    private bool shownMoveSpeed;
    private bool shownDefense;
    private float shownTop = float.NaN;

    public EnemyBuffIcons(Transform owner, SpriteRenderer body, EnemyBuffIconSettings settings)
    {
        this.owner = owner;
        this.settings = settings;
        moveSpeedRenderer = CreateRenderer("BuffIcon_MoveSpeed", settings.MoveSpeedIcon, body);
        defenseRenderer = CreateRenderer("BuffIcon_Defense", settings.DefenseIcon, body);
    }

    public void Hide()
    {
        Show(false, false, 0f);
    }

    // bodyTop은 몬스터 위치에서 몸체 위쪽 끝까지의 높이(월드 유닛)이다. 상태가 바뀌었을 때만 다시 배치한다.
    public void Show(bool moveSpeed, bool defense, float bodyTop)
    {
        bool changed = moveSpeed != shownMoveSpeed || defense != shownDefense;
        if (!changed && (!(moveSpeed || defense) || Mathf.Abs(bodyTop - shownTop) < 0.001f))
        {
            return;
        }

        shownMoveSpeed = moveSpeed;
        shownDefense = defense;
        shownTop = bodyTop;

        SetActive(moveSpeedRenderer, moveSpeed);
        SetActive(defenseRenderer, defense);
        if (!moveSpeed && !defense)
        {
            return;
        }

        float size = settings.Size;
        float y = bodyTop + settings.Gap + size * 0.5f;
        if (moveSpeed && defense)
        {
            float offset = (size + settings.Spacing) * 0.5f;
            Place(moveSpeedRenderer, -offset, y);
            Place(defenseRenderer, offset, y);
        }
        else
        {
            Place(moveSpeed ? moveSpeedRenderer : defenseRenderer, 0f, y);
        }
    }

    private SpriteRenderer CreateRenderer(string name, Sprite sprite, SpriteRenderer body)
    {
        if (sprite == null)
        {
            return null;
        }

        var go = new GameObject(name);
        go.transform.SetParent(owner, false);
        go.SetActive(false);

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = settings.Color;
        if (body != null)
        {
            renderer.sortingLayerID = body.sortingLayerID;
            renderer.sortingOrder = body.sortingOrder + 1;
        }

        return renderer;
    }

    // 월드 기준 오프셋(x, y)과 크기를 부모 스케일로 나눠 로컬 값으로 넣는다. 몬스터는 회전하지 않는다.
    private void Place(SpriteRenderer renderer, float x, float y)
    {
        if (renderer == null)
        {
            return;
        }

        Vector3 parentScale = owner.lossyScale;
        float sx = Mathf.Approximately(parentScale.x, 0f) ? 1f : parentScale.x;
        float sy = Mathf.Approximately(parentScale.y, 0f) ? 1f : parentScale.y;
        Vector2 spriteSize = renderer.sprite.bounds.size;
        float spriteWidth = spriteSize.x > 0f ? spriteSize.x : 1f;
        float spriteHeight = spriteSize.y > 0f ? spriteSize.y : 1f;

        Transform t = renderer.transform;
        t.localPosition = new Vector3(x / sx, y / sy, 0f);
        t.localRotation = Quaternion.identity;
        t.localScale = new Vector3(settings.Size / spriteWidth / sx, settings.Size / spriteHeight / sy, 1f);
    }

    private static void SetActive(SpriteRenderer renderer, bool active)
    {
        if (renderer != null && renderer.gameObject.activeSelf != active)
        {
            renderer.gameObject.SetActive(active);
        }
    }
}
