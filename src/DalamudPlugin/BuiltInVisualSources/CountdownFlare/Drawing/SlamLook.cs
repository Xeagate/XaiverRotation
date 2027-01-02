using System;
using System.Collections.Generic;
using System.Numerics;
using static CountdownFlare.Drawing.Motion;

namespace CountdownFlare.Drawing;

/// <summary>「打ち込み」。数字が奥へ打ち込まれ、光と火花が散る。前の数字は砕ける。START の文字は中央から割れて、四方に飛び散る。</summary>
internal sealed class SlamLook : ILook
{
    /// <summary>落ち始めてから、着くまで。</summary>
    public const float LandMs = 115f;

    private readonly NumberLine now = new();
    private readonly NumberLine old = new();
    private readonly List<Glyph> word = [];
    private readonly List<Glyph> piece = [];
    private readonly BreakingWord breaking = new();

    /// <summary>数字の大きさに対する、START の文字の大きさ。width は並んだ文字の幅で、横長の書体でも同じ幅に収める。</summary>
    public static float WordScale(float width) => 0.92f * Math.Min(1f, 3.85f / width);

    public void Draw(Ink ink, GlyphSheet sheet, Palette p, in Scene scene, float s)
    {
        ink.Save();
        if (scene.IsStart) DrawStart(ink, sheet, p, scene, s);
        else DrawCount(ink, sheet.Widths, p, scene, s);
        ink.Restore();
    }

    // ------------------------------------------------------------------
    // カウント
    // ------------------------------------------------------------------

    private void DrawCount(Ink ink, GlyphWidth[] widths, Palette p, in Scene scene, float s)
    {
        var (a, power) = (scene.AgeMs, scene.Power);
        var hit = a - LandMs;
        now.Set(widths, scene.Label, scene.Decimals);
        var size = s * scene.Size;
        var x = now.IntegerX * size;

        // 着いた瞬間に、全体が短く揺れる。
        if (hit > 0f) Shake(ink, s, hit, MathF.Exp(-hit / 80f) * power);
        ink.Blob(0f, 0f, size * (2.6f + (now.Width * 0.6f)), size * 1.9f, Effects.Dark, 0.42f);
        if (hit > 0f) DrawImpact(ink, p, scene, size, x, hit);
        if (scene.Old is { } last) DrawOld(ink, widths, last, scene, s * last.Size, hit);

        var t = Part(a, 0f, LandMs);
        var press = hit > 0f ? 1f - (0.07f * power * MathF.Exp(-hit / 60f) * MathF.Cos(hit * 0.05f)) : 1f;
        var flash = hit > 0f ? (1f - Part(hit, 0f, 300f)) * Lerp(0.5f, 1f, power) : 0.5f * t;
        if(scene.LiveCurrentOnly)
            ink.DrawLiveNumber(now,size,.75f+(.5f*(hit>0f?MathF.Exp(-hit/260f):0f)),flash,
                scale:Fall(t,1.5f*power)*press);
        else
        {
            if (hit < 40f) DrawFalling(ink, now.Integers, size, x, t, 1.5f * power);
            ink.Put(now.Integers, size, x, 0f, Fall(t, 1.5f * power) * press, Part(a, 0f, 70f), 0.75f + (0.5f * (hit > 0f ? MathF.Exp(-hit / 260f) : 0f)), flash);
            ink.Stamp(now.Decimals, Coat.Body, size, Part(scene.IntroMs, 60f, 260f));
        }

        ink.Move(x, 0f);
        Effects.Sparks(ink, (int)MathF.Floor((26f * power) + 0.5f), hit, 720f, size, 1.35f, p, (scene.Beat * 53) + 7);
    }

    /// <summary>着いた瞬間の、光、放射状の線、輪、横に走る光。</summary>
    private static void DrawImpact(Ink ink, Palette p, in Scene scene, float size, float x, float hit)
    {
        var (power, more) = (scene.Power, 5 - scene.Beat);
        var fade = 1f - Part(hit, 0f, 420f);
        var grown = OutExpo(Part(hit, 0f, 520f));
        ink.Save();
        ink.Move(x, 0f);
        ink.Blob(0f, 0f, size * 3f * (0.7f + (0.5f * grown)), size * 2.4f * (0.7f + (0.5f * grown)), p.Glow, 0.75f * fade * power);
        if (scene.Size == 1f) Effects.Rays(ink, 12 + (more * 2), size * 0.2f, size * (1.5f + (more * 0.12f)) * (0.6f + (0.4f * grown)), 0.04f, p.Main, 0.6f * (1f - Part(hit, 40f, 380f)), (scene.Beat * 31) + 5, 0f);
        Effects.Ring(ink, size * Lerp(0.45f, 1.65f, grown), size * 0.05f * (1f - Part(hit, 0f, 520f)), p.Pale, 0.95f * (1f - Part(hit, 60f, 520f)) * power);
        Effects.Streak(ink, 0f, 0f, size * 5f * OutExpo(Part(hit, 0f, 260f)), size * 0.09f * (1f - Part(hit, 60f, 460f)), p.Main, (1f - Part(hit, 80f, 460f)) * power);
        ink.Restore();
    }

    // ------------------------------------------------------------------
    // START
    // ------------------------------------------------------------------

    private void DrawStart(Ink ink, GlyphSheet sheet, Palette p, in Scene scene, float s)
    {
        if (sheet.Broken is not { } broken) return;
        var a = scene.AgeMs;
        var (hit, boom, charge) = (a - LandMs, a - BreakingWord.BurstMs, BreakingWord.ChargeAt(a));
        var size = s * WordScale(broken.Width);

        // 着いたときと、飛び散るときに揺れる。
        Shake(ink, s, a, (hit > 0f ? 1.7f * MathF.Exp(-hit / 80f) : 0f) + (boom > 0f ? 1.9f * MathF.Exp(-boom / 90f) : 0f));
        ink.Blob(0f, 0f, size * 6f, size * 1.9f, Effects.Dark, 0.42f * (1f - Part(boom, 60f, 620f)));
        if (hit > 0f) DrawLanding(ink, p, size, hit);
        if (scene.Old is { } last) DrawOld(ink, sheet.Widths, last, scene, s * last.Size, hit);

        // 溜めている間、割れ目の奥から光が強くなる。
        if (hit > 0f && boom < 0f)
        {
            var heat = Math.Min(1f, (0.85f * MathF.Exp(-hit / 150f)) + 0.25f + (0.75f * InCubic(charge)));
            ink.Blob(0f, 0f, size * (1.6f + (2.6f * charge)), size * (1.1f + (0.9f * charge)), p.Glow, 0.75f * heat);
            ink.Blob(0f, 0f, size * (0.5f + charge), size * (0.4f + (0.5f * charge)), p.Pale, 0.5f * InCubic(charge));
        }

        if (boom > 0f) DrawBurst(ink, p, size, boom);

        ink.Save();
        if (hit <= 0f)
        {
            Typesetter.Arrange(sheet.Widths, WordPainter.Text, 0f, word);
            var t = Part(a, 0f, LandMs);
            DrawFalling(ink, word, size, 0f, t, 2.6f);
            ink.Put(word, size, 0f, 0f, Fall(t, 2.6f), Part(a, 0f, 70f), 0.75f, 0.5f * t);
        }
        else
        {
            // 着いた瞬間につぶれて戻り、溜めの間は小刻みに震え、飛び散る直前に少し縮む。
            var tremble = boom < 0f ? InCubic(charge) * 0.012f * size : 0f;
            ink.Move(MathF.Sin(a * 0.9f) * tremble, MathF.Cos(a * 1.3f) * tremble);
            var shrink = boom < 0f ? 0.045f * InCubic(Part(a, BreakingWord.BurstMs - 150f, BreakingWord.BurstMs)) : 0f;
            ink.Zoom((1f - (0.07f * MathF.Exp(-hit / 60f) * MathF.Cos(hit * 0.05f))) * (1f - shrink));
            breaking.Draw(ink, broken, p, a, size);
        }

        ink.Restore();
        ink.Save();
        ink.Zoom(2.3f, 1f);
        Effects.Sparks(ink, 60, hit, 950f, size, 1.5f, p, 7);
        ink.Restore();
        if (boom <= 0f) return;
        ink.Save();
        ink.Zoom(1.7f, 1f);
        Effects.Sparks(ink, 80, boom, 900f, size, 2.1f, p, 311);
        ink.Restore();
        Effects.Burst(ink, 38, boom, 420f, size * 0.5f, size * 3.4f, size, p, 0.9f, 91);
    }

    private static void DrawLanding(Ink ink, Palette p, float size, float hit)
    {
        var grown = OutExpo(Part(hit, 0f, 520f));
        ink.Blob(0f, 0f, size * 6.9f * (0.7f + (0.5f * grown)), size * 2.4f * (0.7f + (0.5f * grown)), p.Glow, 0.75f * (1f - Part(hit, 0f, 420f)));
        Effects.Rays(ink, 26, size * 0.2f, size * 3.1f * (0.6f + (0.4f * grown)), 0.045f, p.Main, 0.6f * (1f - Part(hit, 40f, 620f)), 5, hit * 0.00012f);
        Effects.Ring(ink, size * Lerp(0.45f, 3.1f, grown), size * 0.05f * (1f - Part(hit, 0f, 520f)), p.Pale, 0.95f * (1f - Part(hit, 60f, 520f)));
        Effects.Streak(ink, 0f, 0f, size * 9f * OutExpo(Part(hit, 0f, 260f)), size * 0.09f * (1f - Part(hit, 60f, 460f)), p.Main, 1f - Part(hit, 80f, 460f));
    }

    /// <summary>飛び散る瞬間の光と輪。</summary>
    private static void DrawBurst(Ink ink, Palette p, float size, float boom)
    {
        var grown = OutExpo(Part(boom, 0f, 560f));
        ink.Blob(0f, 0f, size * Lerp(3.4f, 8.6f, grown), size * Lerp(2.2f, 4.4f, grown), p.Glow, 0.95f * (1f - Part(boom, 0f, 480f)));
        ink.Blob(0f, 0f, size * Lerp(1.8f, 4.6f, grown), size * Lerp(1.2f, 2.2f, grown), Rgb.White, 0.9f * (1f - Part(boom, 0f, 210f)));
        Effects.Rays(ink, 34, size * 0.15f, size * 3.9f * (0.5f + (0.5f * grown)), 0.03f, p.Main, 0.75f * (1f - Part(boom, 20f, 460f)), 77, 0f);
        Effects.Ring(ink, size * Lerp(0.3f, 3.8f, grown), size * 0.07f * (1f - Part(boom, 0f, 560f)), p.Pale, 1f - Part(boom, 60f, 560f));
        if (boom > 50f) Effects.Ring(ink, size * Lerp(0.2f, 2.6f, OutCubic(Part(boom, 50f, 640f))), size * 0.035f, p.Main, 0.8f * (1f - Part(boom, 120f, 640f)));
    }

    // ------------------------------------------------------------------
    // 共通
    // ------------------------------------------------------------------

    private static void Shake(Ink ink, float s, float ms, float strength) => ink.Move(MathF.Sin(ms * 0.11f) * 0.04f * s * strength, MathF.Cos(ms * 0.085f) * 0.07f * s * strength);

    /// <summary>落ちてくるときの大きさ。大きいところから、速さを増しながら 1 になる。</summary>
    private static float Fall(float t, float from) => 1f + (from * (1f - InCubic(t)));

    /// <summary>落ちてくるときの、少し前の姿。</summary>
    private static void DrawFalling(Ink ink, List<Glyph> glyphs, float size, float x, float t, float from)
    {
        if (t <= 0.15f) return;
        ink.Put(glyphs, size, x, 0f, Fall(Math.Max(0f, t - 0.3f), from), 0.14f * t, 0.3f);
        ink.Put(glyphs, size, x, 0f, Fall(Math.Max(0f, t - 0.16f), from), 0.26f * t, 0.3f);
    }

    /// <summary>前の数字。新しい数字が着くまではそのまま出し、着いたら砕く。控えめのときは、薄くして消す。</summary>
    private void DrawOld(Ink ink, GlyphWidth[] widths, in OldNumber last, in Scene scene, float size, float hit)
    {
        old.Set(widths, last.Label, scene.Decimals);
        var x = old.IntegerX * size;
        if (hit <= 0f) ink.Put(scene.IsStart ? old.All : old.Integers, size, scene.IsStart ? 0f : x, 0f, 1f, 1f, 0.6f);
        else if (last.Size == 1f) Shatter(ink, widths, size, x, hit, (scene.Beat * 17) + 3);
        else ink.Put(old.Integers, size, x, 0f, 1f - (0.15f * Part(hit, 0f, 160f)), 1f - Part(hit, 0f, 160f), 0.4f);
    }

    /// <summary>1文字を8つの三角に割り、外へ飛ばしながら落とす。</summary>
    private void Shatter(Ink ink, GlyphWidth[] widths, float size, float x, float ms, int seed)
    {
        var t = Part(ms, 0f, 520f);
        if (t >= 1f) return;
        const float half = ((Outlines.Cap / 2f) + 0.06f);
        Span<Vector2> edge = stackalloc Vector2[8];
        ink.Save();
        ink.Move(x, 0f);
        for (var n = 0; n < old.Integers.Count; n++)
        {
            var glyph = old.Integers[n];
            var (width, id) = (widths[glyph.Index], seed + (n * 40));
            var (l, r, top, bottom) = ((glyph.X - width.Left - 0.06f) * size, (glyph.X + width.Right + 0.06f) * size, -half * size, half * size);
            var middle = new Vector2(Lerp(l, r, 0.35f + (0.3f * Scatter(id))), Lerp(top, bottom, 0.35f + (0.3f * Scatter(id + 1))));
            float Cut(int q) => 0.3f + (0.4f * Scatter(id + q));
            (edge[0], edge[1], edge[2], edge[3]) = (new(l, top), new(Lerp(l, r, Cut(2)), top), new(r, top), new(r, Lerp(top, bottom, Cut(3))));
            (edge[4], edge[5], edge[6], edge[7]) = (new(r, bottom), new(Lerp(r, l, Cut(4)), bottom), new(l, bottom), new(l, Lerp(bottom, top, Cut(5))));
            piece.Clear();
            piece.Add(glyph);
            for (var i = 0; i < edge.Length; i++)
            {
                var (one, two) = (edge[i], edge[(i + 1) % edge.Length]);
                var center = (middle + one + two) / 3f;
                var away = new Vector2(center.X - middle.X, center.Y);
                var go = size * (0.55f + (0.5f * Scatter(id + (i * 9)))) * OutCubic(t) / Math.Max(0.001f, away.Length());
                ink.Save();
                ink.Move(center.X + (away.X * go * 1.3f), center.Y + (away.Y * go) + (size * 0.5f * t * t));
                ink.Turn((Scatter(id + (i * 4)) - 0.5f) * 2.6f * t);
                ink.Zoom(1f - (0.25f * t));
                ink.Move(-center.X, -center.Y);
                ReadOnlySpan<Vector2> shard = [middle, one, two];
                ink.StampInside(piece, Coat.Body, size, 1f - (t * t), shard, true);
                ink.StampInside(piece, Coat.White, size, 0.8f * (1f - Part(t, 0f, 0.3f)), shard, true);
                ink.Restore();
            }
        }

        ink.Restore();
    }
}
