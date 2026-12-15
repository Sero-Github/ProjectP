using UnityEngine;

// 점선 스프라이트. 한 칸(점 하나 + 빈칸 하나)짜리 흰색 텍스처를 실행 중에 한 번만 만든다.
// Image.type을 Tiled로 두면 길이만큼 반복되어 점선이 되며, 색은 Image.color로 입힌다.
// 가로선용과 세로선용 두 가지가 있다. 같은 블록 안 조각 사이의 경계선에 쓴다.
public static class DashedLineSprite
{
    // 점 하나의 길이와 점 사이 빈칸 길이(픽셀). 스프라이트의 pixelsPerUnit이 100이라
    // 캔버스 기준(referencePixelsPerUnit 100)에서 UI 단위와 같은 길이로 그려진다.
    private const int DashLength = 4;
    private const int GapLength = 4;
    private const float PixelsPerUnit = 100f;

    private static Sprite horizontal;
    private static Sprite vertical;

    public static Sprite Horizontal => horizontal != null ? horizontal : horizontal = Create("DashedLineHorizontal", true);
    public static Sprite Vertical => vertical != null ? vertical : vertical = Create("DashedLineVertical", false);

    private static Sprite Create(string name, bool isHorizontal)
    {
        int length = DashLength + GapLength;
        int width = isHorizontal ? length : 1;
        int height = isHorizontal ? 1 : length;

        // Tiled 이미지가 UV를 반복해서 쓰도록 Repeat, 점 경계가 번지지 않도록 Point로 둔다.
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Point,
        };

        var pixels = new Color32[length];
        for (int i = 0; i < length; i++)
        {
            byte alpha = i < DashLength ? (byte)255 : (byte)0;
            pixels[i] = new Color32(255, 255, 255, alpha);
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), PixelsPerUnit);
    }
}
