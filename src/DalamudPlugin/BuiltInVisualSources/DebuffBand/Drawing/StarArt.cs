using System;
using System.Drawing;

namespace DebuffBand.Drawing;

/// <summary>「星の光」に使う画像。どちらも白で、描くときに色を付ける。</summary>
internal sealed record StarSheet(float Scale, int Width, int Height, byte[] Rgba, Rectangle Glow, Rectangle Star) : IArtSheet;

internal static class StarArt
{
    private const int Size = 128;
    private const int Gap = 2;

    public static StarSheet Paint(float scale)
    {
        var width = (Size * 2) + Gap;
        var pixels = new byte[width * Size * 4];
        Array.Fill(pixels, (byte)255);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var alpha = x < Size ? GlowAt(x, y) : x < Size + Gap ? 0f : StarAt(x - Size - Gap, y);
                pixels[(((y * width) + x) * 4) + 3] = (byte)((alpha * 255f) + 0.5f);
            }
        }

        return new StarSheet(scale, width, Size, pixels, new Rectangle(0, 0, Size, Size), new Rectangle(Size + Gap, 0, Size, Size));
    }

    /// <summary>中心が明るく、外へなめらかに消える丸い光。</summary>
    private static float GlowAt(int x, int y)
    {
        var far = MathF.Sqrt(Square(From(x)) + Square(From(y)));
        if (far >= 1f) return 0f;
        return far < 0.35f ? float.Lerp(1f, 0.42f, far / 0.35f) : 0.42f * Square(1f - ((far - 0.35f) / 0.65f));
    }

    /// <summary>縦に長い、4つの角のある星。</summary>
    private static float StarAt(int x, int y)
    {
        const int Steps = 4;
        var sum = 0f;
        for (var i = 0; i < Steps * Steps; i++)
        {
            var across = MathF.Abs(From(x + (((i % Steps) + 0.5f) / Steps) - 0.5f)) / 0.62f;
            var along = MathF.Abs(From(y + (((i / Steps) + 0.5f) / Steps) - 0.5f));
            var inside = 1f - MathF.Pow(across, 0.36f) - MathF.Pow(along, 0.36f);
            sum += Math.Clamp(inside / 0.08f, 0f, 1f);
        }

        return sum / (Steps * Steps);
    }

    /// <summary>画像の中心を 0、端を 1 とした位置。</summary>
    private static float From(float pixel) => ((pixel + 0.5f) / (Size / 2f)) - 1f;

    private static float Square(float value) => value * value;
}
