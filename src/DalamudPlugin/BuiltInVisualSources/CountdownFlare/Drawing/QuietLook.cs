using System;
using System.Collections.Generic;
using static CountdownFlare.Drawing.Motion;

namespace CountdownFlare.Drawing;

/// <summary>「静かな光」。数字が静かに入れ替わる。下の線が残り時間。</summary>
internal sealed class QuietLook : ILook
{
    /// <summary>大きさの基準に対する、数字の大きさ。</summary>
    public const float NumberSize = 0.86f;

    private static readonly Rgb LineShadow = Rgb.From(0x06090F);

    private readonly NumberLine now = new();
    private readonly NumberLine old = new();
    private readonly List<Glyph> word = [];
    private readonly List<Glyph> letter = [];

    public void Draw(Ink ink, GlyphSheet sheet, Palette p, in Scene scene, float s)
    {
        var (a, start, widths) = (scene.AgeMs, scene.IsStart, sheet.Widths);
        if (scene.Old is { } last)
        {
            old.Set(widths, last.Label, scene.Decimals);
            var (z, t) = (s * NumberSize * last.Size, Part(a, 0f, 280f));
            ink.Put(start ? old.All : old.Integers, z, start ? 0f : old.IntegerX * z, -s * 0.07f * OutCubic(t), 1f, 1f - t, 0.35f);
        }

        var (y, thick) = (s * 0.60f, Math.Max(1.2f, s * 0.012f));
        if (start)
        {
            DrawStart(ink, widths, p, a, s, y, thick);
            return;
        }

        now.Set(widths, scene.Label, scene.Decimals);
        var size = s * NumberSize * scene.Size;
        var intro = OutCubic(Part(scene.IntroMs, 0f, 600f));
        ink.Blob(0f, 0f, size * (2.2f + (now.Width * 0.6f)), size * 1.7f, Effects.Dark, 0.36f * intro);
        if(scene.LiveCurrentOnly)
            ink.DrawLiveNumber(now,size,.4f+(.25f*(1f-Part(a,300f,900f))),y:s*.07f*(1f-OutCubic(Part(a,60f,420f))));
        else
        {
            ink.Put(now.Integers, size, now.IntegerX * size, s * 0.07f * (1f - OutCubic(Part(a, 60f, 420f))), 1f, Part(a, 60f, 340f), 0.4f + (0.25f * (1f - Part(a, 300f, 900f))));
            ink.Stamp(now.Decimals, Coat.Body, size, intro);
        }
        FadingLine(ink, y, s * 1.55f * intro * Lerp(0.12f, 1f, scene.Ratio), thick, p.Main, 0.95f * intro);
        Effects.Glint(ink, 0f, y, s * (0.13f + (0.15f * MathF.Sin(MathF.PI * Part(a, 0f, 520f)) * scene.Power)), p.Glow, intro);
    }

    /// <summary>文字が1つずつ現れ、線が左右へのびる。</summary>
    private void DrawStart(Ink ink, GlyphWidth[] widths, Palette p, float a, float s, float y, float thick)
    {
        var stay = 1f - Part(a, 1350f, 1750f);
        var size = s * 0.74f * Math.Min(1f, 5.1f / Typesetter.Arrange(widths, "START!", 0.12f, word));
        Typesetter.Arrange(widths, "START!", 0.05f + (0.07f * OutCubic(Part(a, 0f, 1700f))), word);
        ink.Blob(0f, 0f, s * 5.4f, s * 1.8f, Effects.Dark, 0.36f * stay * Part(a, 0f, 200f));
        for (var i = 0; i < word.Count; i++)
        {
            var late = i * 55f;
            var t = Part(a, 90f + late, 430f + late);
            letter.Clear();
            letter.Add(word[i]);
            ink.Put(letter, size, 0f, s * 0.06f * (1f - OutCubic(t)), 1f, t * stay, 0.45f + (0.4f * (1f - Part(a, 450f + late, 1000f))));
        }

        FadingLine(ink, y, s * 2.5f * Lerp(0.08f, 1f, OutQuint(Part(a, 40f, 760f))), thick, p.Main, 0.95f * stay);
        var run = OutCubic(Part(a, 60f, 700f));
        for (var side = -1; side <= 1; side += 2) Effects.Glint(ink, side * s * 1.9f * run, y, s * 0.2f * (1f - Part(a, 300f, 900f)), p.Glow, stay);
    }

    /// <summary>両端が薄くなる横線。half は長さの半分。</summary>
    private static void FadingLine(Ink ink, float y, float half, float thick, Rgb color, float opacity)
    {
        if (half <= 0f || opacity <= 0f) return;
        ink.Box(-half * 0.85f, y - (thick * 1.5f), half * 1.7f, thick * 3f, LineShadow, 0.35f * opacity);

        // 上下のふちの1ピクセルは、なめらかに薄くする。
        ReadOnlySpan<(float Y, float Strength)> rows = [((-thick / 2f) - 0.5f, 0f), ((-thick / 2f) + 0.5f, 1f), ((thick / 2f) - 0.5f, 1f), ((thick / 2f) + 0.5f, 0f)];
        ReadOnlySpan<(float X, float Strength)> columns = [(-1f, 0f), (-0.64f, 1f), (0.64f, 1f), (1f, 0f)];
        Span<Shade> above = stackalloc Shade[columns.Length];
        Span<Shade> below = stackalloc Shade[columns.Length];
        for (var row = 0; row < rows.Length; row++)
        {
            for (var i = 0; i < columns.Length; i++) below[i] = new Shade(new(columns[i].X * half, y + rows[row].Y), color, opacity * columns[i].Strength * rows[row].Strength);
            if (row > 0) ink.Strip(above, below);
            below.CopyTo(above);
        }
    }
}
