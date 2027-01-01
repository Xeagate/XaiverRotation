using System;
using System.Numerics;

namespace DebuffBand.Drawing;

/// <summary>帯に使う3段階の色。0〜1。</summary>
internal readonly record struct BandColor(Vector3 Main, Vector3 Light, Vector3 Deep)
{
    /// <summary>色の付いていないアイコンと、アイコンを読めなかったときの色。</summary>
    public static readonly BandColor Neutral = new(new(0.73f, 0.70f, 0.82f), new(0.94f, 0.92f, 1f), new(0.21f, 0.19f, 0.29f));

    private const int Bins = 36;

    /// <summary>
    /// アイコンの絵の中で、いちばん目立つ色から決める。bgra は1ピクセル4バイト。
    /// デバフのアイコンの枠はほとんどが赤なので、枠のある外側は見ない。
    /// </summary>
    public static BandColor FromIcon(ReadOnlySpan<byte> bgra, int width, int height)
    {
        if (width < 8 || height < 8 || bgra.Length < width * height * 4) return Neutral;

        Span<float> weights = stackalloc float[Bins];
        weights.Clear();
        var (left, right, top, bottom) = (width * 24 / 100, width * 76 / 100, height * 22 / 100, height * 70 / 100);
        var total = 0f;
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                var at = ((y * width) + x) * 4;
                if (bgra[at + 3] < 128) continue;
                var (hue, saturation, value) = ToHsv(bgra[at + 2] / 255f, bgra[at + 1] / 255f, bgra[at] / 255f);
                total += 1f;
                weights[(int)(hue * Bins) % Bins] += saturation * saturation * value;
            }
        }

        if (total == 0f) return Neutral;

        // となりの色もまとめて数え、いちばん多いところを選ぶ。
        var (best, most, all) = (0, 0f, 0f);
        for (var i = 0; i < Bins; i++)
        {
            var near = weights[(i + Bins - 1) % Bins] + weights[i] + weights[(i + 1) % Bins];
            all += weights[i];
            if (near > most) (best, most) = (i, near);
        }

        if (all / total < 0.05f) return Neutral;
        var (before, after) = (weights[(best + Bins - 1) % Bins], weights[(best + 1) % Bins]);
        var h = (best + 0.5f + ((after - before) / most)) / Bins;
        h -= MathF.Floor(h);
        return new BandColor(FromHsv(h, 0.60f, 1f), FromHsv(h, 0.22f, 1f), FromHsv(h, 0.72f, 0.40f));
    }

    private static (float Hue, float Saturation, float Value) ToHsv(float r, float g, float b)
    {
        var max = MathF.Max(r, MathF.Max(g, b));
        var span = max - MathF.Min(r, MathF.Min(g, b));
        if (span <= 0f) return (0f, 0f, max);
        var hue = max == r ? ((g - b) / span) + 6f : max == g ? ((b - r) / span) + 2f : ((r - g) / span) + 4f;
        return (hue / 6f % 1f, span / max, max);
    }

    private static Vector3 FromHsv(float hue, float saturation, float value)
    {
        float Channel(float shift)
        {
            var k = (shift + (hue * 6f)) % 6f;
            return value * (1f - (saturation * MathF.Max(0f, MathF.Min(MathF.Min(k, 4f - k), 1f))));
        }

        return new Vector3(Channel(5f), Channel(3f), Channel(1f));
    }
}
