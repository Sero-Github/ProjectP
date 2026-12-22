using UnityEngine;

// 회복 연출에 쓰는 십자 스프라이트. 안쪽은 흰색이라 SpriteRenderer.color로 색을 입히고,
// 흰 배경에서도 보이도록 바깥에 어두운 테두리를 넣는다. 테두리는 회색이라 입힌 색의 어두운 색으로 보인다.
// 실행 중에 한 번만 만들며, 스프라이트 한 변이 1유닛이다.
public static class CrossSprite
{
    // 텍스처의 한 변 픽셀 수. Pixels Per Unit도 같은 값을 써서 한 변이 1유닛이 된다.
    private const int TextureSize = 64;
    // 십자 팔의 두께(한 변 대비 비율)와 테두리 두께(픽셀).
    private const float ArmRatio = 0.36f;
    private const float OutlinePixels = 5f;
    // 테두리의 밝기. 입힌 색에 곱해지므로 0.45면 입힌 색의 45% 밝기로 보인다.
    private const float OutlineBrightness = 0.45f;

    private static Sprite sprite;

    public static Sprite Get()
    {
        if (sprite != null)
        {
            return sprite;
        }

        var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            name = "Cross",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };

        var pixels = new Color32[TextureSize * TextureSize];
        float center = TextureSize * 0.5f;
        float halfArm = TextureSize * ArmRatio * 0.5f;
        float halfLength = center;
        byte outline = (byte)(OutlineBrightness * 255f);
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                // 픽셀 중심에서 십자 바깥 가장자리까지의 거리. 안쪽이면 음수다.
                float distance = CrossDistance(x + 0.5f - center, y + 0.5f - center, halfArm, halfLength);
                // 바깥 1픽셀과 테두리 안쪽 1픽셀은 계단 현상이 없도록 흐린다.
                float alpha = Mathf.Clamp01(0.5f - distance);
                float inner = Mathf.Clamp01(-distance - OutlinePixels + 0.5f);
                byte shade = (byte)Mathf.Lerp(outline, 255f, inner);
                pixels[y * TextureSize + x] = new Color32(shade, shade, shade, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        sprite = Sprite.Create(texture, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), TextureSize);
        sprite.name = "Cross";
        return sprite;
    }

    // 가로 막대와 세로 막대 중 더 가까운 쪽 가장자리까지의 부호 있는 거리(픽셀). 1픽셀 여백을 두어 텍스처 끝에서 잘리지 않게 한다.
    private static float CrossDistance(float x, float y, float halfArm, float halfLength)
    {
        float length = halfLength - 1f;
        float horizontal = BoxDistance(x, y, length, halfArm);
        float vertical = BoxDistance(x, y, halfArm, length);
        return Mathf.Min(horizontal, vertical);
    }

    private static float BoxDistance(float x, float y, float halfWidth, float halfHeight)
    {
        float dx = Mathf.Abs(x) - halfWidth;
        float dy = Mathf.Abs(y) - halfHeight;
        float outside = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude;
        float inside = Mathf.Min(Mathf.Max(dx, dy), 0f);
        return outside + inside;
    }
}
