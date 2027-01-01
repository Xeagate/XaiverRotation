using System;
using System.Collections.Generic;
using static CountdownFlare.Drawing.Motion;

namespace CountdownFlare.Drawing;

/// <summary>「シンプル」。細い輪を光が1秒で1周し、1周した輪は外へほどけて消える。</summary>
internal sealed class SimpleLook : ILook
{
    /// <summary>輪の中で数字が使える幅。</summary>
    private const float Room = 1.34f;

    private readonly PlainNumbers numbers = new();
    private readonly List<Glyph> word = [];

    public void Draw(Ink ink, GlyphSheet sheet, Palette p, in Scene scene, float s)
    {
        var (a, r, widths) = (scene.AgeMs, s * 0.92f, sheet.Widths);
        if (scene.IsStart)
        {
            DrawStart(ink, widths, p, scene, s, r);
            return;
        }

        var intro = OutCubic(Part(scene.IntroMs, 0f, 420f));
        Effects.Plate(ink, s, r, intro);

        ink.Save();
        ink.Fade(intro);
        ink.Zoom(Lerp(0.9f, 1f, intro));
        ink.Arc(r, 0f, Tau, s * 0.012f, p.Main, 0.34f);
        var end = Top + (Tau * a / 1000f);
        Effects.FineArc(ink, p, s, r, Top, end, s * 0.026f, 1f);
        for (var i = 0; i < 14; i++)
        {
            var near = 1f - (i / 14f);
            ink.Arc(r, Math.Max(Top, end - ((i + 1.2f) * 0.05f)), Math.Max(Top, end - (i * 0.05f)), s * 0.05f * near, p.Pale, 0.8f * near);
        }

        var head = Effects.Polar(end, r);
        ink.Blob(head.X, head.Y, s * 0.34f, s * 0.34f, p.Glow, 0.9f);
        ink.Blob(head.X, head.Y, s * 0.11f, s * 0.11f, Rgb.White, 1f);
        ink.Restore();

        if (scene.Old is not null)
        {
            var t = Part(a, 0f, 640f);
            Effects.FineArc(ink, p, s, Lerp(r, r * (1.12f + (0.26f * scene.Power)), OutCubic(t)), 0f, Tau, s * 0.026f * (1f - (0.8f * t)), (1f - t) * Lerp(0.6f, 1f, scene.Power));
        }

        DrawNumbers(ink, widths, scene, s);
    }

    /// <summary>輪が左右に分かれ、文字を挟む括弧になる。</summary>
    private void DrawStart(Ink ink, GlyphWidth[] widths, Palette p, in Scene scene, float s, float r)
    {
        var a = scene.AgeMs;
        var leaving = Part(a, 1380f, 1740f);
        var settled = Typesetter.Arrange(widths, "START!", 0.04f, word);
        var size = s * 0.72f * Math.Min(1f, 4.4f / settled);
        var half = settled * size / 2f;
        var open = OutExpo(Part(a, 40f, 620f));
        ink.Blob(0f, 0f, half * 3.1f, s * 2.1f, Effects.Dark, 0.36f * (1f - leaving));
        ink.Blob(0f, 0f, s * 3.4f, s * 2.6f, p.Glow, 0.5f * (1f - Part(a, 0f, 420f)));
        DrawNumbers(ink, widths, scene, s);
        for (var side = -1; side <= 1; side += 2)
        {
            var middle = side > 0 ? 0f : MathF.PI;
            var spread = Lerp(90f, 34f, open) * Degree;
            ink.Save();
            ink.Move(side * (((half + (s * 0.16f) - (r * 0.86f)) * open) + (s * 0.5f * InCubic(leaving))), 0f);
            Effects.FineArc(ink, p, s, r, middle - spread, middle + spread, s * Lerp(0.03f, 0.022f, open), 1f - leaving);
            ink.Restore();
        }

        Typesetter.Arrange(widths, "START!", Lerp(-0.10f, 0.04f, OutQuint(Part(a, 60f, 700f))), word);
        ink.Put(word, size, 0f, 0f, 1f, Part(a, 90f, 300f) * (1f - leaving), 0.35f, 0.8f * (1f - Part(a, 150f, 460f)));
    }

    /// <summary>前の数字は少し広がりながら消え、今の数字は少し小さいところから現れる。</summary>
    private void DrawNumbers(Ink ink, GlyphWidth[] widths, in Scene scene, float s)
    {
        var (a, gone) = (scene.AgeMs, Part(scene.AgeMs, 0f, 200f));
        numbers.Draw(ink, widths, scene, s, Room, new Pose(0f, 1f + (0.14f * OutCubic(gone)), 1f - gone), new Pose(0f, Lerp(0.88f, 1f, OutCubic(Part(a, 30f, 330f))), Part(a, 30f, 210f)));
    }
}
