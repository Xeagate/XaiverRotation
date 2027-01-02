using System;
using System.Collections.Generic;
using System.Numerics;
using static CountdownFlare.Drawing.Motion;

namespace CountdownFlare.Drawing;

/// <summary>「時計盤」。ローマ数字の輪と歯車が1秒ごとに進む。盤を回る光が1秒の進み、外側の線が残り時間。START では盤が大きく開いて消える。</summary>
internal sealed class DialLook : ILook
{
    /// <summary>大きさの基準に対する、数字の大きさ。</summary>
    public const float NumberSize = 0.86f;

    /// <summary>大きさの基準に対する、盤の半径。</summary>
    public const float Radius = 0.98f;

    /// <summary>盤の半径に対する、いちばん大きいローマ数字の大きさ。</summary>
    public const float NumeralSize = 0.15f;

    private const int RimPoints = 96;

    private readonly NumberLine now = new();
    private readonly NumberLine old = new();
    private readonly List<Glyph> word = [];

    public void Draw(Ink ink, GlyphSheet sheet, Palette p, in Scene scene, float s)
    {
        var (a, start, u) = (scene.AgeMs, scene.IsStart, s * Radius);
        var open = start ? OutCubic(Part(a, 0f, 760f)) : 0f;
        var intro = OutCubic(Part(scene.IntroMs, 0f, 480f));
        var beat = scene.HasBeat ? OutBack(Part(a, 0f, 430f)) : 1f;
        ink.Blob(0f, 0f, u * 3.1f, u * 2.7f, Effects.Dark, 0.45f * (start ? 1f - Part(a, 1350f, 1700f) : intro));

        var seen = intro * (1f - Part(open, 0.12f, 0.9f));
        if (seen > 0f)
        {
            ink.Save();
            ink.Fade(seen);
            ink.Zoom(Lerp(0.86f, 1f, intro) * (1f + (1.25f * open)));
            DrawClock(ink, p, scene, u, open, intro, beat);
            ink.Restore();
        }

        if (!start && scene.HasBeat && scene.Power == 1f)
        {
            var t = Part(a, 0f, 620f);
            Effects.Ring(ink, u * Lerp(0.67f, 1.42f, OutCubic(t)), u * 0.022f * (1f - t), p.Pale, 0.8f * (1f - t));
        }

        // 数字は、目盛りが進むのに合わせて少し回って入れ替わる。
        if (scene.Old is { } last && open < 1f)
        {
            old.Set(sheet.Widths, last.Label, scene.Decimals);
            var (z, t) = (Fit(old, s, u), Part(a, 0f, 190f));
            ink.Put(start ? old.All : old.Integers, z, start ? 0f : old.IntegerX * z, 0f, 1f - (0.2f * t), 1f - t, 0.5f, 0f, 26f * Degree * t);
        }

        if (start)
        {
            DrawStart(ink, sheet.Widths, p, a, s, u);
            return;
        }

        now.Set(sheet.Widths, scene.Label, scene.Decimals);
        var size = Fit(now, s, u);
        if(scene.LiveCurrentOnly)
        {
            ink.DrawLiveNumber(now,size,.8f,.7f*(1f-Part(a,60f,360f))*scene.Power,
                scale:Lerp(.86f,1f,Part(a,0f,260f)),turn:-26f*Degree*(1f-beat));
            return;
        }
        ink.Put(now.Integers, size, now.IntegerX * size, 0f, Lerp(0.86f, 1f, Part(a, 0f, 260f)), Part(a, 0f, 150f), 0.8f, 0.7f * (1f - Part(a, 60f, 360f)) * scene.Power, -26f * Degree * (1f - beat));
        ink.Stamp(now.Decimals, Coat.Body, size, intro);
    }

    private static float Fit(NumberLine line, float s, float u) => Math.Min(s * NumberSize, u * 1.12f / line.Width);

    private static void DrawClock(Ink ink, Palette p, in Scene scene, float u, float open, float intro, float beat)
    {
        var (a, start) = (scene.AgeMs, scene.IsStart);
        var steps = start ? scene.First + (open * 6f) : scene.First - scene.Beat + (beat - 1f);
        DrawGear(ink, p, -u * (0.92f + (0.5f * open)), u * 0.62f, u * 0.40f, 14, (steps * Tau / 14f) + 0.1f, 0.85f);
        DrawGear(ink, p, u * (0.95f + (0.5f * open)), -u * 0.58f, u * 0.32f, 11, -steps * Tau / 11f, 0.85f);
        DrawGear(ink, p, u * (1.02f + (0.6f * open)), u * 0.22f, u * 0.19f, 8, (steps * Tau / 8f) + 0.2f, 0.75f);

        // 盤の面は、中央がわずかに色づいて、外へ暗くなる。
        DrawBand(ink, 0f, u * 0.1f, p.Deep, 0.82f, p.Deep, 0.82f);
        DrawBand(ink, u * 0.1f, u * 0.678f, p.Deep, 0.82f, Effects.Face, 0.86f);
        DrawBand(ink, u * 0.678f, u * 0.95f, Effects.Face, 0.86f, Effects.Face, 0.94f);
        ink.Arc(u * 0.95f, 0f, Tau, u * 0.03f, p.Main, 1f);
        ink.Arc(u * 0.962f, 0f, Tau, u * 0.008f, p.Pale, 1f);
        ink.Arc(u * 0.67f, 0f, Tau, u * 0.01f, p.Main, 0.7f);
        for (var i = 0; i < 60; i++)
        {
            var (angle, big) = (Top + (i / 60f * Tau), i % 5 == 0);
            ink.Line(Effects.Polar(angle, u * 0.92f), Effects.Polar(angle, u * (big ? 0.885f : 0.9f)), u * (big ? 0.014f : 0.006f), p.Main, big ? 0.9f : 0.5f);
        }

        // 文字の輪は1秒に1目盛り進み、今の数字がいちばん上に来る。
        var wheel = start ? open * 200f * Degree : (-(scene.Number + (1f - beat)) * 30f * Degree) - ((1f - intro) * 50f * Degree);
        for (var i = 0; i < 12; i++)
        {
            var lit = !start && i == scene.Number % 12 ? Part(a, 60f, 260f) : 0f;
            ink.Save();
            ink.Turn(wheel + (i * 30f * Degree));
            ink.Move(0f, -u * 0.775f);
            ink.Blob(0f, 0f, u * 0.5f, u * 0.34f, p.Glow, 0.9f * lit);
            ink.Numeral(i, u * Lerp(0.115f, NumeralSize, lit), lit > 0f ? p.Pale : p.Main, lit > 0f ? 1f : 0.62f);
            ink.Restore();
        }

        // 外側の線は残り時間。盤を回る光は1秒で1周する。
        if (!start)
        {
            ink.Arc(u * 1.02f, Top, Top + (Tau * scene.Ratio), u * 0.06f, p.Glow, 0.35f);
            ink.Arc(u * 1.02f, Top, Top + (Tau * scene.Ratio), u * 0.028f, p.Pale, 1f);
            const int parts = 26;
            var end = Top + (a / 1000f * Tau);
            var tail = Math.Min(scene.IntroMs / 1000f * Tau, 1.9f);
            for (var i = 0; i < parts; i++)
            {
                var near = 1f - (i / (float)parts);
                ink.Arc(u * 0.67f, end - (tail * (i + 1.15f) / parts), end - (tail * i / parts), u * 0.03f, p.Main, 0.8f * near * near);
            }

            var head = Effects.Polar(end, u * 0.67f);
            Effects.Glint(ink, head.X, head.Y, u * 0.16f, p.Glow, 1f);
        }

        // いちばん上の、今の数字を指す三角。
        ink.Fill([new(new(0f, -u * 0.885f), p.Pale, 1f), new(new(-u * 0.045f, -u), p.Pale, 1f), new(new(u * 0.045f, -u), p.Pale, 1f)]);
    }

    /// <summary>内側から外側へ色が変わる、輪の形の面。</summary>
    private static void DrawBand(Ink ink, float r0, float r1, Rgb color0, float opacity0, Rgb color1, float opacity1)
    {
        Span<Shade> inner = stackalloc Shade[RimPoints + 1];
        Span<Shade> outer = stackalloc Shade[RimPoints + 1];
        for (var i = 0; i <= RimPoints; i++)
        {
            var way = Effects.Polar(Tau * i / RimPoints, 1f);
            (inner[i], outer[i]) = (new Shade(way * r0, color0, opacity0), new Shade(way * r1, color1, opacity1));
        }

        ink.Strip(inner, outer);
    }

    private static void DrawGear(Ink ink, Palette p, float x, float y, float r, int teeth, float turn, float opacity)
    {
        const int points = 5;
        const int hubPoints = 20;
        ink.Save();
        ink.Move(x, y);
        ink.Turn(turn);
        ink.Fade(opacity);

        // 歯1つにつき、谷、山の両端、次の谷と、その間の点。
        Span<Vector2> edge = stackalloc Vector2[teeth * points];
        Span<Shade> rim = stackalloc Shade[edge.Length + 1];
        Span<Shade> hole = stackalloc Shade[edge.Length + 1];
        var step = Tau / teeth;
        for (var i = 0; i < teeth; i++)
        {
            var from = i * step;
            var tooth = edge.Slice(i * points, points);
            (tooth[0], tooth[1], tooth[2], tooth[3]) = (Effects.Polar(from, r * 0.86f), Effects.Polar(from + (step * 0.14f), r), Effects.Polar(from + (step * 0.40f), r), Effects.Polar(from + (step * 0.54f), r * 0.86f));
            tooth[4] = (tooth[3] + Effects.Polar(from + step, r * 0.86f)) / 2f;
        }

        for (var i = 0; i <= edge.Length; i++)
        {
            var at = edge[i % edge.Length];
            (rim[i], hole[i]) = (Metal(at), Metal(Vector2.Normalize(at) * r * 0.62f));
        }

        ink.Strip(hole, rim);
        var line = Math.Max(1f, r * 0.035f);
        ink.Outline(edge, line, p.Edge, 0.9f);
        ink.Arc(r * 0.62f, 0f, Tau, line, p.Edge, 0.9f);
        for (var i = 0; i < 3; i++)
        {
            var end = Effects.Polar(i / 3f * MathF.PI, r * 0.64f);
            ink.Line(end, -end, r * 0.1f, p.Deep, 1f);
        }

        ink.Disc(r * 0.17f, p.Deep, 1f);
        for (var i = 0; i <= hubPoints; i++) (hole[i], rim[i]) = (Metal(default), Metal(Effects.Polar(Tau * i / hubPoints, r * 0.17f)));
        ink.Strip(hole[..(hubPoints + 1)], rim[..(hubPoints + 1)]);
        ink.Restore();

        // 左上と右下が明るく、間が暗い。
        Shade Metal(Vector2 at)
        {
            var t = Math.Clamp(((at.X + at.Y) / (4f * r)) + 0.5f, 0f, 1f);
            return new Shade(at, Rgb.Mix(p.Deep, p.Main, MathF.Abs((t * 2f) - 1f)), 1f);
        }
    }

    private void DrawStart(Ink ink, GlyphWidth[] widths, Palette p, float a, float s, float u)
    {
        var stay = 1f - Part(a, 1380f, 1720f);
        var size = s * NumberSize * Math.Min(1f, 4.3f / Typesetter.Arrange(widths, "START!", 0.05f, word));
        var width = Typesetter.Arrange(widths, "START!", Lerp(-0.12f, 0.05f, OutQuint(Part(a, 40f, 620f))) + (0.1f * InCubic(Part(a, 1350f, 1720f))), word);
        var fade = 1f - Part(a, 100f, 800f);
        Effects.Ring(ink, u * Lerp(0.6f, 3.2f, OutCubic(Part(a, 0f, 800f))), u * 0.04f * fade, p.Pale, fade);
        ink.Blob(0f, 0f, s * 6f * OutExpo(Part(a, 0f, 400f)), s * 2.6f, p.Glow, 0.8f * (1f - Part(a, 60f, 700f)));
        for (var side = -1; side <= 1; side += 2) Effects.Streak(ink, 0f, side * s * 0.56f, s * 5.2f * OutQuint(Part(a, 160f, 700f)), s * 0.022f, p.Main, Part(a, 160f, 320f) * stay);
        ink.Put(word, size, 0f, 0f, Lerp(0.7f, 1f, OutBack(Part(a, 40f, 420f))), Part(a, 40f, 220f) * stay, 0.9f, 1f - Part(a, 80f, 460f));
        Effects.Sheen(ink, word, size, width, Part(a, 640f, 1160f));
    }
}
