using UnityEngine;

// 즐겨찾기 별 스프라이트. 속이 빈 테두리 별과 속이 찬 별 두 가지를 실행 중에 한 번만 만든다.
// 둘 다 흰색이며, 색은 Image.color로 입힌다. 같은 크기와 위치로 만들어 겹쳐 그리면 테두리가 있는 별이 된다.
public static class StarSprite
{
    // 텍스처의 한 변 픽셀 수.
    private const int TextureSize = 128;
    // 바깥 꼭짓점 반지름(텍스처 한 변 대비). 테두리가 텍스처 밖으로 잘리지 않도록 여백을 둔다.
    private const float OuterRadiusRatio = 0.46f;
    // 안쪽 꼭짓점 반지름(바깥 반지름 대비). 작을수록 뾰족하다.
    private const float InnerRadiusRatio = 0.48f;
    // 테두리 두께(픽셀).
    private const float OutlineWidth = 9f;

    private static Sprite outline;
    private static Sprite filled;

    public static Sprite Outline => outline != null ? outline : outline = Create("StarOutline", true);
    public static Sprite Filled => filled != null ? filled : filled = Create("StarFilled", false);

    private static Sprite Create(string name, bool outlineOnly)
    {
        var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };

        Vector2[] points = GetStarPoints();
        var pixels = new Color32[TextureSize * TextureSize];
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                var point = new Vector2(x + 0.5f, y + 0.5f);
                float distance = DistanceToEdges(point, points);

                // 경계에서 1픽셀 폭으로 알파를 섞어 가장자리를 부드럽게 한다.
                float alpha = outlineOnly
                    ? Mathf.Clamp01(OutlineWidth * 0.5f + 0.5f - distance)
                    : (IsInside(point, points) ? Mathf.Clamp01(distance + 0.5f) : Mathf.Clamp01(0.5f - distance));

                pixels[y * TextureSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        return Sprite.Create(texture, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), TextureSize);
    }

    // 위쪽 꼭짓점부터 바깥, 안쪽을 번갈아 10개. 위아래 폭의 가운데가 텍스처 가운데에 오도록 중심을 조금 내린다.
    private static Vector2[] GetStarPoints()
    {
        float outerRadius = TextureSize * OuterRadiusRatio;
        float innerRadius = outerRadius * InnerRadiusRatio;
        float bottom = outerRadius * Mathf.Cos(36f * Mathf.Deg2Rad);
        var center = new Vector2(TextureSize * 0.5f, TextureSize * 0.5f - (outerRadius - bottom) * 0.5f);

        var points = new Vector2[10];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = (90f + i * 36f) * Mathf.Deg2Rad;
            float radius = i % 2 == 0 ? outerRadius : innerRadius;
            points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        return points;
    }

    private static float DistanceToEdges(Vector2 point, Vector2[] points)
    {
        float min = float.MaxValue;
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % points.Length];
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude);
            min = Mathf.Min(min, Vector2.Distance(point, a + ab * t));
        }

        return min;
    }

    private static bool IsInside(Vector2 point, Vector2[] points)
    {
        bool inside = false;
        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[j];
            if ((a.y > point.y) != (b.y > point.y) && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
            {
                inside = !inside;
            }
        }

        return inside;
    }
}
