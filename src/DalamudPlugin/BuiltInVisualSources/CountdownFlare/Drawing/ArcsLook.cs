using System;
using System.Collections.Generic;
using static CountdownFlare.Drawing.Motion;

namespace CountdownFlare.Drawing;

/// <summary>「回る弧」。長さの違う3本の弧が、1秒ごとに素早く回って止まる。いちばん外の弧は、残り時間に合わせて短くなる。</summary>
internal sealed class ArcsLook : ILook
{
    /// <summary>輪の中で数字が使える幅。</summary>
    private const float Room = 1.16f;

    /// <summary>半径、太さ、長さ、1秒ごとに回る角度、ゆっくり流れる角度。</summary>
    private static readonly (float Radius, float Width, float Length, float Step, float Drift)[] Arcs =
    [
        (0.98f, 0.014f, 250f, 90f, 9f), (0.865f, 0.044f, 104f, -135f, -14f), (0.765f, 0.012f, 170f, 60f, 20f),
    ];

    private readonly PlainNumbers numbers = new();
    private readonly List<Glyph> word = [];
    private readonly List<Glyph> letter = [];

    public void Draw(Ink ink, GlyphSheet sheet, Palette p, in Scene scene, float s)
    {
        var (a, start) = (scene.AgeMs, scene.IsStart);
        var intro = OutCubic(Part(scene.IntroMs, 0f, 520f));
        Effects.Plate(ink, s, s * 0.98f, start ? 1f - Part(a, 0f, 300f) : intro);
        if (!start || a < 760f) DrawArcs(ink, p, scene, s, intro);
        if (start) DrawStart(ink, sheet.Widths, p, scene, s);
        else DrawNumbers(ink, sheet.Widths, scene, s);
    }

    private static void DrawArcs(Ink ink, Palette p, in Scene scene, float s, float intro)
    {
        var (a, start, beat) = (scene.AgeMs, scene.IsStart, scene.Old is not null);
        var n = scene.First - scene.Beat;
        var ease = beat ? OutExpo(Part(a, 0f, 720f)) : 1f;
        var stretch = beat ? MathF.Sin(MathF.PI * OutCubic(Part(a, 0f, 460f))) * Lerp(0.5f, 1f, scene.Power) : 0f;
        for (var i = 0; i < Arcs.Length; i++)
        {
            var arc = Arcs[i];
            var way = MathF.Sign(arc.Step);

            // START では、輪になりながら外へ広がって消える。
            var open = start ? OutCubic(Part(a, i * 60f, 560f + (i * 80f))) : 0f;
            var turn = ((arc.Step * (n - 1 + ease)) + (arc.Drift * (n + (Math.Min(a, 1000f) / 1000f))) + (open * 220f * way) - (70f * way * (1f - intro))) * Degree;
            var length = i == 0 && !start ? 30f + (300f * scene.Ratio) : arc.Length;
            length = Math.Min(359.9f, Lerp((length * intro) + (stretch * 70f), 359.9f, OutCubic(Part(open, 0f, 0.6f)))) * Degree;
            var from = Top + turn + (way > 0 ? -length : 0f);
            Effects.FineArc(ink, p, s, s * arc.Radius * (1f + (open * (0.75f + (i * 0.5f)))), from, from + length, s * arc.Width * (1f - (0.7f * open)), (i == 1 ? 0.95f : 0.8f) * intro * (1f - open));
            if (start || i == 1) continue;
            var tip = Effects.Polar(way > 0 ? from + length : from, s * arc.Radius);
            ink.Blob(tip.X, tip.Y, s * 0.10f, s * 0.10f, Rgb.White, intro);
        }
    }

    private void DrawStart(Ink ink, GlyphWidth[] widths, Palette p, in Scene scene, float s)
    {
        var a = scene.AgeMs;
        var leaving = Part(a, 1380f, 1740f);
        var width = Typesetter.Arrange(widths, "START!", 0.04f, word);
        var size = s * 0.74f * Math.Min(1f, 4.7f / width);
        ink.Blob(0f, 0f, width * size * 1.6f, s * 2.1f, Effects.Dark, 0.36f * Part(a, 0f, 200f) * (1f - leaving));
        DrawNumbers(ink, widths, scene, s);

        // 上下の細い線が、互いに逆へゆっくり流れて文字を挟む。
        var grown = OutExpo(Part(a, 140f, 760f));
        for (var side = -1; side <= 1; side += 2)
        {
            var x = side * ((width * size * (0.19f - (0.30f * (1f - grown)))) + (s * 0.10f * Part(a, 140f, 1740f)));
            Effects.FineLine(ink, p, x, side * s * 0.50f, width * size * 0.62f * grown * (1f - InCubic(leaving)), s * 0.020f, 0.3f * grown);
        }

        // 中央から外へ順に、下からすっと上がって出る。
        for (var i = 0; i < word.Count; i++)
        {
            var late = MathF.Abs(i - 2.5f) * 45f;
            var rise = OutExpo(Part(a, 90f + late, 560f + late));
            letter.Clear();
            letter.Add(word[i]);
            ink.Put(letter, size, 0f, size * ((0.42f * (1f - rise)) - (0.30f * InCubic(leaving))), 1f, Part(a, 90f + late, 260f + late) * (1f - leaving), 0.35f, 0.7f * (1f - Part(a, 200f + late, 560f + late)));
        }
    }

    /// <summary>前の数字は上へ抜け、今の数字は下から上がってくる。</summary>
    private void DrawNumbers(Ink ink, GlyphWidth[] widths, in Scene scene, float s)
    {
        var (a, gone) = (scene.AgeMs, Part(scene.AgeMs, 0f, 180f));
        numbers.Draw(ink, widths, scene, s, Room, new Pose(-0.24f * OutCubic(gone), 1f, 1f - gone), new Pose(0.26f * (1f - OutExpo(Part(a, 40f, 420f))), 1f, Part(a, 40f, 190f)));
    }
}
