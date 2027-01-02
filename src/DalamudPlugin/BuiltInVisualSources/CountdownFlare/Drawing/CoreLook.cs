using System;
using System.Collections.Generic;
using static CountdownFlare.Drawing.Motion;

namespace CountdownFlare.Drawing;

/// <summary>「光のコア」。光が輪を1周し、弧が素早く回る。残り5秒から外側の区切りが1つずつ灯り、START で1本の光が横へ走る。</summary>
internal sealed class CoreLook : ILook
{
    /// <summary>輪の中で数字が使える幅。</summary>
    private const float Room = 1.18f;

    private readonly NumberLine now = new();
    private readonly NumberLine old = new();
    private readonly List<Glyph> word = [];

    public void Draw(Ink ink, GlyphSheet sheet, Palette p, in Scene scene, float s)
    {
        if (scene.IsStart) DrawStart(ink, sheet.Widths, p, scene, s);
        else DrawCount(ink, sheet.Widths, p, scene, s);
    }

    /// <summary>残り5秒から、1秒ごとに強くなる度合い。</summary>
    private static float LevelOf(in Scene scene) => scene.IsStart ? 1f : scene.Beat <= 5 ? (6 - scene.Beat) / 5f : 0f;

    private void DrawCount(Ink ink, GlyphWidth[] widths, Palette p, in Scene scene, float s)
    {
        var (a, u, power, level, beat) = (scene.AgeMs, s * 0.92f, scene.Power, LevelOf(scene), scene.HasBeat);
        var intro = OutCubic(Part(scene.IntroMs, 0f, 560f));

        // 最後の一瞬だけ、力をためるように縮む。
        var charge = scene.Beat == 1 ? InCubic(Part(a, 740f, 1000f)) : 0f;
        Effects.Plate(ink, s, u, intro);
        ink.Blob(0f, 0f, s * (2.2f + level), s * (2.2f + level), p.Glow, (intro * (0.10f + (0.26f * level) + (0.4f * charge))) + (beat ? 0.5f * power * (1f - Part(a, 0f, 420f)) : 0f));

        ink.Save();
        ink.Fade(intro);
        ink.Zoom(Lerp(0.82f, 1f, intro) * (1f - (0.15f * charge)));
        DrawRings(ink, p, scene, s);
        ink.Restore();

        if (beat)
        {
            var (wide, late) = (Part(a, 0f, 620f), Part(a, 90f, 760f));
            Effects.Ring(ink, Lerp(u * 0.9f, s * (1.35f + (0.55f * level)), OutCubic(wide)), s * 0.034f * (1f - wide), p.Pale, (1f - wide) * power);
            if (a > 90f) Effects.Ring(ink, Lerp(u * 0.9f, s * (1.2f + (0.5f * level)), OutCubic(late)), s * 0.02f * (1f - late), p.Accent, 0.9f * (1f - late) * power);
            Effects.Burst(ink, Round(Lerp(14f, 34f, level)), a, 460f, u, s * (1.5f + (0.5f * level)), s, p, power, (scene.Beat * 13) + 2);
            Effects.Pixels(ink, Round(Lerp(12f, 30f, level)), a, 720f, u * 0.95f, s * 0.75f, s, p, (scene.Beat * 29) + 4, 1.1f);
        }

        DrawNumbers(ink, widths, p, scene, s);
        if (beat) Effects.Streak(ink, 0f, 0f, s * Lerp(3f, 6f, level) * OutExpo(Part(a, 0f, 220f)), s * 0.045f * (1f - Part(a, 40f, 420f)), p.Main, (1f - Part(a, 60f, 420f)) * power * 0.8f);
    }

    /// <summary>光のコアの輪。START では、これを左右に割って使う。</summary>
    private static void DrawRings(Ink ink, Palette p, in Scene scene, float s)
    {
        var (a, u, start, level, beat) = (scene.AgeMs, s * 0.92f, scene.IsStart, LevelOf(scene), scene.HasBeat);
        var n = scene.First - scene.Beat;
        var ease = beat ? OutExpo(Part(a, 0f, 640f)) : 1f;
        float Turn(float step, float drift) => ((step * (n - 1 + ease)) + (drift * (n + (Math.Min(a, 1000f) / 1000f)))) * Degree;
        if (!start) DrawWake(ink, p, u * 0.90f, Top + (Tau * a / 1000f), Math.Min(1.5f, Tau * scene.IntroMs / 1000f));

        // 内側から、点線、光の輪、区切りのある弧、5つの区切り。
        for (var i = 0; i < 40; i++)
        {
            var t = Turn(-36f, -16f) + (i / 40f * Tau);
            ink.Arc(u * 0.74f, t, t + 0.07f, s * 0.014f, p.Main, i % 10 != 0 ? 0.5f : 1f);
        }

        ink.Arc(u * 0.90f, 0f, Tau, s * 0.012f, p.Main, 0.4f);
        var rush = beat ? MathF.Sin(MathF.PI * OutCubic(Part(a, 0f, 480f))) * scene.Power : 0f;
        for (var i = 0; i < 3; i++) Effects.Blocks(ink, s, u * 1.015f, Turn(120f, 10f) + (i * Tau / 3f), (54f + (46f * rush)) * Degree, 6, s * 0.052f, p, 0.95f, new Flicker(rush, 0.55f, 0.45f, 3f, a / 160f));
        for (var i = 0; i < 2; i++)
        {
            var from = Turn(-75f, -22f) + (i * MathF.PI);
            Effects.FineArc(ink, p, s, u * 0.82f, from, from + ((64f + (50f * rush)) * Degree), s * 0.018f, 0.95f);
            var tip = Effects.Polar(from, u * 0.82f);
            ink.Blob(tip.X, tip.Y, s * 0.10f, s * 0.10f, Rgb.White, 1f);
        }

        var newest = Round(level * 5f) - 1;
        for (var i = 0; i < 5; i++)
        {
            var middle = Top + ((i + 0.5f) * Tau / 5f);
            var on = start ? 1f : Math.Clamp((level * 5f) - i, 0f, 1f) * (i == newest ? Part(a, 0f, 160f) : 1f);
            const float half = 31f * Degree;
            ink.Arc(u * 1.125f, middle - half, middle + half, s * 0.016f, p.Main, 0.35f);
            if (on > 0f) Effects.FineArc(ink, p, s, u * 1.125f, middle - (half * on), middle + (half * on), s * 0.034f, on);
        }

        if (!start) Effects.Comet(ink, u * 0.90f, a, s, p, 2.3f + (0.9f * level), s * Lerp(0.040f, 0.070f, level), scene.IntroMs);
    }

    /// <summary>光を追いかける、うすい扇形。</summary>
    private static void DrawWake(Ink ink, Palette p, float r, float end, float wide)
    {
        const int parts = 22;
        Span<Shade> middle = stackalloc Shade[parts + 1];
        Span<Shade> rim = stackalloc Shade[parts + 1];
        for (var i = 0; i <= parts; i++)
        {
            var near = 1f - (i / (float)parts);
            var opacity = 0.20f * near * near;
            middle[i] = new Shade(default, p.Main, opacity);
            rim[i] = new Shade(Effects.Polar(end - (wide * i / parts), r), p.Main, opacity);
        }

        ink.Strip(middle, rim);

        // 先頭のふちだけは目立つので、なめらかにする。
        var ahead = Effects.Polar(end + (MathF.PI / 2f), 1f);
        ink.Strip([middle[0], rim[0]], [new(ahead, p.Main, 0f), new(rim[0].At + ahead, p.Main, 0f)]);
    }

    /// <summary>数字は、横にずれた影がそろって1つになる。前の数字は、逆にずれて消える。</summary>
    private void DrawNumbers(Ink ink, GlyphWidth[] widths, Palette p, in Scene scene, float s)
    {
        var (a, start, beat) = (scene.AgeMs, scene.IsStart, scene.HasBeat);
        if (scene.Old is { } last && a < 150f)
        {
            old.Set(widths, last.Label, scene.Decimals);
            var (z, t) = (PlainNumbers.Fit(old, s, Room), a / 150f);
            Effects.Glitch(ink, start ? old.All : old.Integers, z, start ? 0f : old.IntegerX * z, Lerp(0.04f, 0.34f, t) * scene.Power, a, (scene.Beat * 9) + 1, 1f - t, 0f, 1f, p);
        }

        if (start) return;
        now.Set(widths, scene.Label, scene.Decimals);
        var size = PlainNumbers.Fit(now, s, Room);
        var enter = beat ? Part(a, 30f, 330f) : Part(scene.IntroMs, 0f, 420f);
        var apart = 1f - OutCubic(enter);
        if(scene.LiveCurrentOnly)
        {
            // Keep the original current beat's flash/scale and all ring/comet
            // layers, but do not hide or split the authoritative body numeral.
            ink.DrawLiveNumber(now,size,.45f,.9f*(1f-Part(a,60f,380f)),scale:1f+(.10f*scene.Power*apart));
            return;
        }
        Effects.Glitch(ink, now.Integers, size, now.IntegerX * size, 0.26f * apart * Lerp(0.6f, 1f, scene.Power), a, (scene.Beat * 9) + 5, Part(enter, 0f, 0.3f), 0.9f * (1f - Part(a, 60f, 380f)), 1f + (0.10f * scene.Power * apart), p);
        ink.Stamp(now.Decimals, Coat.Body, size, Part(scene.IntroMs, 60f, 320f));
    }

    /// <summary>輪は中央で左右に割れ、文字を挟む括弧になる。1本の光が左右へ走り、上下に開いて文字が出る。最後は1本に閉じる。</summary>
    private void DrawStart(Ink ink, GlyphWidth[] widths, Palette p, in Scene scene, float s)
    {
        var (a, u) = (scene.AgeMs, s * 0.92f);
        var leaving = Part(a, 1400f, 1760f);
        var width = Typesetter.Arrange(widths, "START!", 0.04f, word);
        var size = s * 0.76f * Math.Min(1f, 4.2f / width);
        var half = width * size / 2f;
        var open = OutExpo(Part(a, 30f, 600f));
        var shift = ((half + (s * 0.14f) - (u * 0.86f)) * open) + (s * 0.6f * InCubic(leaving));
        ink.Blob(0f, 0f, half * 3.1f, s * 2.2f, Effects.Dark, 0.40f * Part(a, 60f, 320f) * (1f - leaving));
        ink.Blob(0f, 0f, s * 3.4f, s * 2.8f, p.Glow, 0.8f * (1f - Part(a, 0f, 340f)));
        DrawLines(ink, p, a, leaving, s);

        var live = 1f - Part(a, 150f, 480f);
        for (var side = -1; side <= 1; side += 2)
        {
            var middle = side > 0 ? 0f : MathF.PI;
            var spread = Lerp(88f, 34f, open) * Degree;
            ink.Save();
            ink.Move(side * shift, 0f);
            if (live > 0f)
            {
                ink.Clip(side > 0 ? 0f : -s * 2f, -s * 2f, side > 0 ? s * 2f : 0f, s * 2f);
                ink.Save();
                ink.Fade(live);
                ink.Zoom(Lerp(0.85f, 1f, OutBack(Part(a, 0f, 260f))));
                DrawRings(ink, p, scene, s);
                ink.Restore();
                ink.Unclip();
            }

            Effects.FineArc(ink, p, s, u, middle - spread, middle + spread, s * 0.026f, 1f - leaving);
            Effects.Blocks(ink, s, u * 1.12f, middle, 52f * Degree, 9, s * 0.05f, p, open * (1f - leaving), new Flicker(0f, 0.5f, 0.5f, 7f, -a / 90f));
            ink.Restore();
        }

        DrawNumbers(ink, widths, p, scene, s);

        ink.Save();
        ink.Zoom(Lerp(1.10f, 1f, OutCubic(Part(a, 100f, 500f))), Lerp(0.03f, 1f, OutBack(Part(a, 100f, 400f))) * (1f - (0.97f * InCubic(leaving))));
        Effects.Glitch(ink, word, size, 0f, 0.10f * (1f - OutCubic(Part(a, 100f, 420f))), a, 300, Part(a, 90f, 170f) * (1f - Part(leaving, 0.85f, 1f)), 1f - Part(a, 200f, 620f), 1f, p);
        ink.Restore();

        DrawFlare(ink, p, a, leaving, s);
    }

    /// <summary>文字の後ろの光。左右へ走る帯と、上下に開く2本の線。</summary>
    private static void DrawLines(Ink ink, Palette p, float a, float leaving, float s)
    {
        var open = OutCubic(Part(a, 100f, 420f)) * (1f - InCubic(leaving));
        var reach = s * 5.8f * OutExpo(Part(a, 0f, 460f));
        ink.Beam(0f, 0f, reach, s * 1.15f, p.Glow, 0.85f * (1f - Part(a, 80f, 900f)));
        ink.Beam(0f, 0f, reach * 0.8f, s * 0.42f, p.Main, 0.8f * (1f - Part(a, 80f, 640f)));
        for (var side = -1; side <= 1; side += 2)
        {
            var y = side * s * 0.52f * open;
            var length = s * Lerp(2.7f, 3.2f, Part(a, 640f, 1400f)) * OutExpo(Part(a, 40f, 700f)) * Lerp(1f, 0.5f, leaving);
            var on = Part(a, 60f, 160f) * (1f - Part(leaving, 0.8f, 1f));
            ink.Beam(0f, y, length, s * 0.11f, p.Glow, 0.7f * on);
            ink.Beam(0f, y, length, s * 0.026f, p.Pale, on);
            var run = Part(a, 240f, 1340f);
            for (var way = -1; way <= 1; way += 2) ink.Beam(way * s * 3.0f * OutCubic(run), y, s * 0.8f, s * 0.06f, Rgb.White, on * MathF.Sin(MathF.PI * run));
        }
    }

    /// <summary>文字の前の光。最初の1本の光と、横へ流れる光の玉と粒、最後に閉じる光。</summary>
    private static void DrawFlare(Ink ink, Palette p, float a, float leaving, float s)
    {
        ink.Beam(0f, 0f, s * 6.4f * OutExpo(Part(a, 0f, 380f)), s * 0.13f * (1f - (0.8f * Part(a, 90f, 640f))), Rgb.White, 1f - Part(a, 220f, 640f));
        var (run, fade) = (OutExpo(Part(a, 0f, 620f)), 0.75f * (1f - Part(a, 120f, 760f)));
        for (var way = -1; way <= 1; way += 2)
        {
            ink.Blob(way * 1.5f * s * run, 0f, s * 0.5f, s * 0.5f, p.Accent, fade);
            ink.Blob(way * 2.6f * s * run, 0f, s * 0.75f, s * 0.75f, p.Glow, fade);
            ink.Blob(way * 3.8f * s * run, 0f, s * 0.4f, s * 0.4f, p.Main, fade);
        }

        Effects.Drift(ink, 44, a - 60f, 1000f, s, 4.2f, 0.55f, p, 41);
        if (leaving <= 0f) return;
        var close = Part(leaving, 0.35f, 1f);
        ink.Beam(0f, 0f, s * 4.4f * (1f - OutCubic(close)), s * 0.08f, Rgb.White, MathF.Sin(MathF.PI * close));
    }

    private static int Round(float value) => (int)MathF.Floor(value + 0.5f);
}
