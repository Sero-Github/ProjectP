using UnityEngine;

// 지원 크리쳐의 흰 화살촉 스프라이트. 색은 SpriteRenderer.color로 입힌다.
// 마우스 포인터처럼 끝은 30도로 뾰족하고, 뒤쪽 두 꼭짓점 사이가 안쪽으로 파여 있다.
// 끝이 +X(오른쪽)를 향하므로, Z 회전을 이동 방향의 각도로 맞추면 진행 방향을 가리킨다.
// 길이(끝에서 뒤쪽 꼭짓점까지)가 1유닛이며, 실행 중에 한 번만 만든다.
public static class PointerSprite
{
    // 텍스처의 가로 픽셀 수. 길이가 1유닛이 되도록 Pixels Per Unit도 같은 값을 쓴다.
    private const int TextureWidth = 128;
    // 뾰족한 끝의 각도(도)
    private const float TipAngle = 30f;
    // 뒤쪽 가운데가 파인 깊이. 길이에 대한 비율이다.
    private const float NotchDepth = 0.25f;
    // 가장자리를 부드럽게 하려고 한 픽셀을 가로세로 이만큼씩 나눠 덮인 비율을 잰다.
    private const int SuperSample = 4;
    // 바깥 여백(픽셀). 가장자리가 텍스처 끝에서 잘리지 않게 한다.
    private const float Margin = 1f;

    private static Sprite sprite;

    // 끝에서 뒤쪽 꼭짓점까지의 길이(픽셀).
    private static float ShapeLength => TextureWidth - Margin * 2f;

    // 뒤쪽 가운데 파인 점의 X 위치(유닛). 회전 중심(텍스처 가운데)에서 잰 값이며, 끝(+X)의 반대쪽이라 음수이다.
    // 지원 크리쳐의 꼬리가 이 점에서 나온다. 스프라이트를 확대하면 같은 비율로 곱한다.
    public static float NotchX => (Margin + ShapeLength * NotchDepth - TextureWidth * 0.5f) / TextureWidth;

    // 파인 점과 같은 X 위치에서 좌우 바깥 변 사이의 폭(유닛). 꼬리 시작 폭을 여기에 맞추면 몸체 밖으로 삐져나오지 않는다.
    public static float WidthAtNotch => 2f * ShapeLength * (1f - NotchDepth) * Mathf.Tan(TipAngle * 0.5f * Mathf.Deg2Rad) / TextureWidth;

    public static Sprite Get()
    {
        if (sprite != null)
        {
            return sprite;
        }

        float length = TextureWidth - Margin * 2f;
        float halfWidth = length * Mathf.Tan(TipAngle * 0.5f * Mathf.Deg2Rad);
        int textureHeight = Mathf.CeilToInt(halfWidth * 2f + Margin * 2f);
        float centerY = textureHeight * 0.5f;

        // 끝 → 위쪽 뒤 꼭짓점 → 파인 곳 → 아래쪽 뒤 꼭짓점 순서의 오목한 사각형
        Vector2[] polygon =
        {
            new Vector2(Margin + length, centerY),
            new Vector2(Margin, centerY + halfWidth),
            new Vector2(Margin + length * NotchDepth, centerY),
            new Vector2(Margin, centerY - halfWidth),
        };

        var texture = new Texture2D(TextureWidth, textureHeight, TextureFormat.RGBA32, false)
        {
            name = "Pointer",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };

        var pixels = new Color32[TextureWidth * textureHeight];
        const float sampleCount = SuperSample * SuperSample;
        for (int y = 0; y < textureHeight; y++)
        {
            for (int x = 0; x < TextureWidth; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < SuperSample; sy++)
                {
                    for (int sx = 0; sx < SuperSample; sx++)
                    {
                        var point = new Vector2(x + (sx + 0.5f) / SuperSample, y + (sy + 0.5f) / SuperSample);
                        if (Contains(polygon, point))
                        {
                            inside++;
                        }
                    }
                }

                byte alpha = (byte)(inside / sampleCount * 255f);
                pixels[y * TextureWidth + x] = new Color32(255, 255, 255, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        // 회전축은 텍스처 가운데(길이의 절반 지점)이다.
        sprite = Sprite.Create(texture, new Rect(0f, 0f, TextureWidth, textureHeight), new Vector2(0.5f, 0.5f), TextureWidth);
        return sprite;
    }

    // 오목한 다각형도 판정할 수 있도록 점에서 오른쪽으로 그은 반직선이 변을 몇 번 지나는지 센다.
    private static bool Contains(Vector2[] polygon, Vector2 point)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[j];
            if ((a.y > point.y) != (b.y > point.y)
                && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
            {
                inside = !inside;
            }
        }

        return inside;
    }
}
