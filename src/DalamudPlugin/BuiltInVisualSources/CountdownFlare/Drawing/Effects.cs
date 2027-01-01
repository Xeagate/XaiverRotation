using System;
using System.Collections.Generic;
using System.Numerics;
using static CountdownFlare.Drawing.Motion;

namespace CountdownFlare.Drawing;

/// <summary>区切りのある弧の、光り方の波。Least は、これより暗くしない明るさ。</summary>
internal readonly record struct Flicker(float Least, float Middle, float Swing, float Wave, float Phase)
{
    public float At(float along) => Math.Max(Least, Middle + (Swing * MathF.Sin((along * Wave) + Phase)));
}

/// <summary>いくつかの演出で使う、光と図形。s は大きさの基準。見本のページと同じ式を使う。</summary>
internal static class Effects
{
    /// <summary>数字の後ろに敷く影。</summary>
    public static readonly Rgb Dark = Rgb.From(0x04060B);

    /// <summary>円盤の面。</summary>
    public static readonly Rgb Face = Rgb.From(0x080B13);

    private static readonly Rgb LineShadow = Rgb.From(0x05070D);

    // ------------------------------------------------------------------
    // 線と光
    // ------------------------------------------------------------------

    /// <summary>数字の後ろの、うすい円盤。</summary>
    public static void Plate(Ink ink, float s, float r, float opacity)
    {
        ink.Blob(0f, 0f, s * 3f, s * 2.7f, Dark, 0.30f * opacity);
        ink.Disc(r, Face, 0.34f * opacity);
    }

    /// <summary>細い線を、明るい背景でも見えるように、うすい影と光を付けて描く。</summary>
    public static void FineArc(Ink ink, Palette p, float s, float r, float from, float to, float width, float opacity)
    {
        ink.Arc(r, from, to, width + (s * 0.022f), LineShadow, 0.32f * opacity);
        ink.Arc(r, from, to, width + (s * 0.062f), p.Glow, 0.13f * opacity);
        ink.Arc(r, from, to, width + (s * 0.030f), p.Glow, 0.24f * opacity);
        ink.Arc(r, from, to, width, p.Pale, opacity);
    }

    /// <summary>まっすぐな横線を、うすい影と光を付けて描く。</summary>
    public static void FineLine(Ink ink, Palette p, float x, float y, float length, float width, float shadow)
    {
        ink.Box(x - (length / 2f), y - width, length, width * 2f, LineShadow, shadow);
        ink.Box(x - (length / 2f), y - (width * 1.2f), length, width * 2.4f, p.Glow, 0.3f);
        ink.Box(x - (length / 2f), y - (width / 2f), length, width, p.Pale, 1f);
    }

    public static void Ring(Ink ink, float r, float width, Rgb color, float opacity)
    {
        if (opacity <= 0f || r <= 0f || width <= 0f) return;
        ink.Arc(r, 0f, Tau, width * 3f, color, 0.25f * opacity);
        ink.Arc(r, 0f, Tau, width, color, opacity);
    }

    /// <summary>横に走る光。</summary>
    public static void Streak(Ink ink, float x, float y, float length, float thick, Rgb color, float opacity)
    {
        ink.Blob(x, y, length, thick * 3f, color, opacity * 0.8f);
        ink.Blob(x, y, length * 0.8f, thick, Rgb.White, opacity);
    }

    /// <summary>十字の小さなきらめき。</summary>
    public static void Glint(Ink ink, float x, float y, float r, Rgb color, float opacity)
    {
        ink.Blob(x, y, r * 1.1f, r * 1.1f, color, opacity * 0.8f);
        ink.Blob(x, y, r * 2.4f, r * 0.16f, Rgb.White, opacity);
        ink.Blob(x, y, r * 0.16f, r * 2.4f, Rgb.White, opacity);
    }

    /// <summary>中央から外へ広がる、細い三角の光。</summary>
    public static void Rays(Ink ink, int count, float r0, float r1, float width, Rgb color, float opacity, int seed, float turn)
    {
        if (opacity <= 0f) return;
        for (var i = 0; i < count; i++)
        {
            var a = ((i + (0.7f * Scatter(seed + i))) / count * Tau) + turn;
            var length = r1 * (0.5f + (0.5f * Scatter(seed + (i * 3.3))));
            var w = width * (0.4f + Scatter(seed + (i * 7.7)));
            var end = opacity * (1f - Part(length, r0, r1));
            ink.Fill([new(Polar(a, r0), color, opacity), new(Polar(a + w, length), color, end), new(Polar(a - w, length), color, end)]);
        }
    }

    /// <summary>飛び散って落ちる火花。</summary>
    public static void Sparks(Ink ink, int count, float ms, float life, float s, float reach, Palette p, int seed)
    {
        if (ms <= 0f || ms >= life) return;
        for (var i = 0; i < count; i++)
        {
            var q = ms / life / (0.55f + (0.45f * Scatter(seed + (i * 5.3))));
            if (q >= 1f) continue;
            var (sin, cos) = MathF.SinCos(Scatter(seed + i) * Tau);
            var power = reach * s * (0.35f + (0.65f * Scatter(seed + (i * 2.1))));
            Vector2 At(float d) => new(cos * ((0.3f * s) + (power * OutCubic(d))) * 1.25f, (sin * ((0.2f * s) + (power * OutCubic(d))) * 0.8f) + (0.55f * s * d * d));
            var (tip, tail) = (At(q), At(Math.Max(0f, q - 0.07f)));
            var width = s * 0.018f * (1.3f - q);

            // 見本の線は端が丸いので、その分だけのばす。
            var along = tip - tail;
            if (along.LengthSquared() > 0.0001f) along *= 0.4f * width / along.Length();
            ink.Line(tail - along, tip + along, width, i % 3 != 0 ? p.Main : p.Pale, 1f - (q * q));
        }
    }

    // ------------------------------------------------------------------
    // SF調の部品
    // ------------------------------------------------------------------

    /// <summary>区切りのある弧。</summary>
    public static void Blocks(Ink ink, float s, float r, float middle, float span, int count, float width, Palette p, float opacity, in Flicker light)
    {
        if (opacity <= 0f) return;
        for (var i = 0; i < count; i++)
        {
            var from = middle - (span / 2f) + (span * i / count);
            var to = from + (span / count * 0.74f);
            var on = light.At(i / (float)Math.Max(1, count - 1));
            ink.Arc(r, from, to, width + (s * 0.03f), p.Glow, 0.30f * opacity * on);
            ink.Arc(r, from, to, width, on > 0.5f ? p.Pale : p.Main, opacity * Lerp(0.25f, 1f, on));
        }
    }

    /// <summary>外へ飛ぶ、短い光の線。</summary>
    public static void Burst(Ink ink, int count, float ms, float life, float r0, float r1, float s, Palette p, float opacity, int seed)
    {
        if (ms <= 0f || ms >= life || opacity <= 0f) return;
        var t = ms / life;
        for (var i = 0; i < count; i++)
        {
            var angle = (i + (0.8f * Scatter(seed + i))) / count * Tau;
            var far = Lerp(r0, r1, 0.5f + (0.5f * Scatter(seed + (i * 2.3))));
            ink.Line(Polar(angle, Lerp(r0, far, OutExpo(Math.Max(0f, t - 0.16f)))), Polar(angle, Lerp(r0, far, OutExpo(t))), s * 0.016f * (1f - (0.6f * t)), i % 4 != 0 ? p.Pale : p.Accent, opacity * (1f - t));
        }
    }

    /// <summary>渦を巻いて散る、四角い光の粒。</summary>
    public static void Pixels(Ink ink, int count, float ms, float life, float r0, float reach, float s, Palette p, int seed, float spin)
    {
        if (ms <= 0f || ms >= life) return;
        for (var i = 0; i < count; i++)
        {
            var t = ms / (life * (0.55f + (0.45f * Scatter(seed + (i * 5.1)))));
            if (t >= 1f) continue;
            var angle = (Scatter(seed + i) * Tau) + (spin * OutCubic(t));
            var z = s * 0.042f * (0.4f + (0.8f * Scatter(seed + (i * 7.3)))) * (1f - (t * 0.7f));
            ink.Save();
            ink.Turn(angle);
            ink.Move(r0 + (reach * (0.25f + (0.75f * Scatter(seed + (i * 2.9)))) * OutCubic(t)), 0f);
            ink.Box(-z, -z, z * 2f, z * 2f, p.Glow, 0.35f * (1f - t));
            ink.Box(-z / 2f, -z / 2f, z, z, i % 4 != 0 ? p.Pale : p.Accent, 1f - (t * t));
            ink.Restore();
        }
    }

    /// <summary>1周を1秒で回る光。尾を引き、後ろに粒がこぼれる。</summary>
    public static void Comet(Ink ink, float r, float a, float s, Palette p, float tail, float width, float intro)
    {
        const int parts = 9;
        var end = Top + (Tau * a / 1000f);
        var length = Math.Min(tail, Tau * intro / 1000f);
        for (var i = 1; i <= parts; i++) ink.Arc(r, end - (length * MathF.Pow(i / (float)parts, 1.4f)), end, width * (1f - (0.6f * i / parts)), p.Pale, 0.24f);
        var head = Polar(end, r);
        ink.Blob(head.X, head.Y, s * 0.46f, s * 0.46f, p.Glow, 1f);
        Glint(ink, head.X, head.Y, s * 0.17f, p.Glow, 1f);
        for (var j = 0; j < 16; j++)
        {
            var late = (j * 30f) + (a % 30f);
            if (late > intro) break;
            var id = (int)MathF.Floor(a / 30f) - j;
            var t = late / 480f;
            var at = Polar(end - (Tau * late / 1000f), r + ((Scatter(id) - 0.35f) * s * 0.34f * t));
            var z = s * 0.024f * (1f - t);
            ink.Box(at.X - (z / 2f), at.Y - (z / 2f), z, z, id % 3 != 0 ? p.Pale : p.Accent, 0.9f * (1f - t));
        }
    }

    /// <summary>左右へ流れる、横長の光の粒。</summary>
    public static void Drift(Ink ink, int count, float ms, float life, float s, float reach, float tall, Palette p, int seed)
    {
        if (ms <= 0f || ms >= life) return;
        for (var i = 0; i < count; i++)
        {
            var t = ms / (life * (0.5f + (0.5f * Scatter(seed + (i * 5.1)))));
            if (t >= 1f) continue;
            var x = (i % 2 != 0 ? 1f : -1f) * s * (0.2f + (reach * (0.25f + (0.75f * Scatter(seed + (i * 2.9)))) * OutCubic(t)));
            var y = (Scatter(seed + (i * 3.7)) - 0.5f) * s * tall;
            var l = s * (0.10f + (0.34f * Scatter(seed + i))) * (1f - t);
            var h = s * (0.014f + (0.022f * Scatter(seed + (i * 7.3))));
            ink.Box(x - (l / 2f) - h, y - (h * 1.5f), l + (h * 2f), h * 3f, p.Glow, 0.35f * (1f - t));
            ink.Box(x - (l / 2f), y - (h / 2f), l, h, i % 5 != 0 ? p.Pale : p.Accent, 1f - (t * t));
        }
    }

    // ------------------------------------------------------------------
    // 文字の効果
    // ------------------------------------------------------------------

    /// <summary>斜めの帯の形に切り抜いた白い文字を動かし、表面を光がすべるように見せる。width は、文字の大きさに対する並びの幅。</summary>
    public static void Sheen(Ink ink, List<Glyph> glyphs, float size, float width, float t)
    {
        if (t <= 0f || t >= 1f) return;
        var x = Lerp((-width / 2f) - 0.3f, (width / 2f) + 0.3f, t) * size;
        var (w, h) = (0.16f * size, 0.5f * size);
        var lean = h * 0.4f;
        ink.StampInside(glyphs, Coat.White, size, 0.75f * MathF.Sin(MathF.PI * t), [new(x - w + lean, -h), new(x + w + lean, -h), new(x + w - lean, h), new(x - w - lean, h)], true);
    }

    /// <summary>横に切った文字を左右へずらし、2色のずれた影を付ける。amount は、ずれの大きさ。</summary>
    public static void Glitch(Ink ink, List<Glyph> glyphs, float size, float x, float amount, float ms, int seed, float opacity, float flash, float scale, Palette p)
    {
        if (opacity <= 0f) return;
        ink.Save();
        ink.Move(x, 0f);
        ink.Zoom(scale);
        ink.Stamp(glyphs, Coat.Glow, size, 0.45f * opacity);
        if (amount < 0.004f)
        {
            ink.Stamp(glyphs, Coat.Body, size, opacity);
            ink.Stamp(glyphs, Coat.White, size, opacity * flash);
            ink.Restore();
            return;
        }

        const int cuts = 7;
        var top = -((Outlines.Cap / 2f) + 0.12f) * size;
        var h = (Outlines.Cap + 0.24f) * size / cuts;
        var beat = (int)MathF.Floor(ms / 42f);
        Span<Vector2> band = stackalloc Vector2[4];
        for (var i = 0; i < cuts; i++)
        {
            var (y0, y1) = (top + (h * i), top + (h * (i + 1)));
            (band[0], band[1], band[2], band[3]) = (new(-size * 20f, y0), new(size * 20f, y0), new(size * 20f, y1), new(-size * 20f, y1));
            var shift = (Scatter(seed + (i * 3.7) + (beat * 17)) - 0.5f) * 2f * amount * size;
            ink.Save();
            ink.Move(shift - (amount * 0.55f * size), 0f);
            ink.StampInside(glyphs, Coat.Plain, size, 0.8f * opacity, band, false, p.Accent);
            ink.Move(amount * 1.1f * size, 0f);
            ink.StampInside(glyphs, Coat.Plain, size, 0.8f * opacity, band, false, p.Main);
            ink.Move(-amount * 0.55f * size, 0f);
            ink.StampInside(glyphs, Coat.Body, size, opacity, band, false);
            ink.StampInside(glyphs, Coat.White, size, opacity * flash, band, false);
            ink.Restore();
        }

        ink.Restore();
    }

    public static Vector2 Polar(float angle, float radius)
    {
        var (sin, cos) = MathF.SinCos(angle);
        return new Vector2(cos, sin) * radius;
    }
}
