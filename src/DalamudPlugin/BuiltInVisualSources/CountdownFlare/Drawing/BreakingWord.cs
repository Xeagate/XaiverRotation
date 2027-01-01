using System;
using System.Collections.Generic;
using System.Numerics;
using static CountdownFlare.Drawing.Motion;

namespace CountdownFlare.Drawing;

/// <summary>
/// 「打ち込み」の START。打ち込まれた文字が中央から割れ、破片が浮いて穴が空き、最後に四方へ飛び散る。
/// 時間はすべて、START になってからのミリ秒。
/// </summary>
internal sealed class BreakingWord
{
    /// <summary>飛び散る時刻。</summary>
    public const float BurstMs = 755f;

    private const float LandMs = SlamLook.LandMs;

    /// <summary>着いてから、ヒビが端まで届くまで。</summary>
    private const float RunMs = 520f;

    /// <summary>飛び散ってから、破片が消えるまで。</summary>
    private const float AfterMs = 820f;

    /// <summary>溜めの間に、破片が浮き上がる距離と、浮き上がる範囲。</summary>
    private const float Float = 0.42f;
    private const float FloatRange = 0.75f * 1.25f;

    /// <summary>破片の今の場所と向き。Loose は、もう動き始めたか。Hot は、割れ目の奥の光の強さ。</summary>
    private readonly record struct Pose(bool Loose, Vector2 At, float Zoom, float Tilt, float Roll, float Opacity, float Hot, float Flash);

    private Pose[] poses = [];
    private readonly List<(Vector2 From, Vector2 To, int Level)> seen = [];

    /// <summary>溜めの進み具合。</summary>
    public static float ChargeAt(float a) => Part(a, LandMs + (RunMs * 0.6f), BurstMs);

    /// <summary>ヒビの先頭が、中央からどこまで届いたか。</summary>
    private static float FrontAt(float a) => 2.5f * Part(a, LandMs, LandMs + RunMs);

    /// <summary>着いたあとの文字と破片を描く。size は文字の大きさ(ピクセル)。</summary>
    public void Draw(Ink ink, BrokenWord word, Palette p, float a, float size)
    {
        var (hit, boom, charge, front) = (a - LandMs, a - BurstMs, ChargeAt(a), FrontAt(a));
        var shards = word.Cracks.Shards;
        if (poses.Length != shards.Length) poses = new Pose[shards.Length];
        var (moving, away) = (false, 0f);
        for (var i = 0; i < shards.Length; i++)
        {
            var pose = poses[i] = PoseOf(shards[i], a, front);
            moving |= pose.Loose;
            if (pose.Loose && shards[i].Distance > away && (pose.Opacity <= 0f || Vector2.Distance(pose.At, shards[i].Center) > 0.06f)) away = shards[i].Distance;
        }

        // 破片が離れたところは、まわりの光も丸く抜いて空ける。
        var glow = boom < 0f ? 0.75f + (0.5f * MathF.Exp(-hit / 260f)) + (0.3f * charge) : 0.9f * (1f - Part(boom, 0f, 160f));
        if (away > 0f) ink.PictureWithHole(word.Glow, size, away * 0.8f, away * 1.08f, glow);
        else ink.Picture(word.Glow, size, glow);

        var flash = Math.Max(1f - Part(hit, 0f, 420f), boom < 0f ? 0.30f * InCubic(charge) : 0f);
        if (boom < 0f)
        {
            // 溜めるほど、色のずれた影が左右に出る。
            var off = 0.028f * InCubic(charge);
            DrawStill(ink, word, word.Fill, size, moving, 0.55f * charge, p.Accent, -off);
            DrawStill(ink, word, word.Fill, size, moving, 0.55f * charge, p.Main, off);
            DrawStill(ink, word, word.Body, size, moving, 1f);
            if (front > 0f) DrawCracks(ink, word, p, size, hit, front, charge);
            DrawStill(ink, word, word.Fill, size, moving, flash);
        }
        else if (boom is > 0f and < 260f)
        {
            // 飛び出した直後は、少し前の姿をうすく重ねて、速さを出す。
            foreach (var (back, opacity) in (ReadOnlySpan<(float, float)>)[(34f, 0.18f), (17f, 0.34f)])
            {
                if (boom <= back) continue;
                for (var i = 0; i < shards.Length; i++)
                {
                    var pose = PoseOf(shards[i], a - back, front);
                    DrawTrail(ink, word, i, pose, size, p, pose.Opacity * opacity * (1f - (boom / 260f)));
                }
            }
        }

        for (var i = 0; i < shards.Length; i++)
            if (poses[i].Loose) DrawShard(ink, word, i, poses[i], size, flash, p);
    }

    private static Pose PoseOf(Shard s, float a, float front)
    {
        var late = s.Distance * 45f;
        var boom = a - BurstMs - late;

        // 溜めの間に、中央の破片から少しずつ浮き上がる。
        var free = LandMs + (RunMs * Lerp(0.25f, 1f, Math.Clamp(s.Distance / 2f, 0f, 1f)));
        var rise = Part(Math.Min(a, BurstMs + late), free, BurstMs);
        var near = Math.Clamp(1f - (s.Distance / FloatRange), 0f, 1f);
        var loose = near > 0f && front > s.Distance && rise > 0f;
        if (!loose && boom <= 0f && a < BurstMs) return default;
        var lift = loose ? Float * near * MathF.Pow(rise, 0.7f) * s.Loft : 0f;
        var pose = new Pose(true, s.Center + (s.Way * lift), 1f, s.Spin * lift * 1.5f, s.Roll * lift * 1.2f, 1f, loose && a < BurstMs ? Math.Max(0f, 1f - (lift / 0.10f)) : 0f, 0f);
        if (boom <= 0f) return pose;

        // 飛び出しは速く、そのあとは漂うように遅くなる。
        var q = boom / (AfterMs * s.Life);
        if (q >= 1f) return new Pose(true, default, 0f, 0f, 0f, 0f, 0f, 0f);
        var e = 1f - MathF.Pow(1f - q, 3.6f);
        var reach = s.Reach * (1.2f - (0.25f * Math.Clamp(s.Distance / 1.9f, 0f, 1f))) * e;
        return pose with
        {
            At = pose.At + (s.Way * new Vector2(1f, 0.95f) * reach) + new Vector2(0f, 0.55f * q * q),
            Zoom = (1f + (1.5f * s.Near * e)) * (1f - (0.25f * q)),
            Tilt = pose.Tilt + (s.Spin * e),
            Roll = pose.Roll + (s.Roll * e),
            Opacity = 1f - MathF.Pow(Part(q, 0.42f, 1f), 1.4f),
            Flash = 1f - Part(boom, 0f, 170f),
        };
    }

    /// <summary>まだ動いていないところだけを描く。x は、横へのずれ。</summary>
    private void DrawStill(Ink ink, BrokenWord word, in Sprite sprite, float size, bool moving, float opacity, Rgb? tint = null, float x = 0f)
    {
        if (opacity <= 0.01f) return;
        ink.Save();
        ink.Move(x * size, 0f);
        if (!moving)
        {
            ink.Picture(sprite, size, opacity, tint);
            ink.Restore();
            return;
        }

        for (var i = 0; i < poses.Length; i++)
            if (!poses[i].Loose) ink.PictureInside(sprite, size, word.Cracks.Shards[i].Corners, false, opacity, tint);

        // 割る範囲の外にはみ出す、文字の影。
        var (half, min, max, picture) = (word.Cracks.Half, sprite.Offset, sprite.Offset + sprite.Size, sprite);
        if (min.X < -half.X || min.Y < -half.Y)
        {
            Border(min.X, min.Y, max.X, -half.Y);
            Border(min.X, half.Y, max.X, max.Y);
            Border(min.X, -half.Y, -half.X, half.Y);
            Border(half.X, -half.Y, max.X, half.Y);
        }

        ink.Restore();
        void Border(float left, float top, float right, float bottom) => ink.PictureInside(picture, size, [new(left, top), new(right, top), new(right, bottom), new(left, bottom)], false, opacity, tint);
    }

    /// <summary>ヒビ。暗い線、奥からの光、明るい線を重ねる。大きいヒビが先に走り、細かいヒビは、溜めている間に増えていく。</summary>
    private void DrawCracks(Ink ink, BrokenWord word, Palette p, float size, float hit, float front, float charge)
    {
        seen.Clear();
        foreach (var crack in word.Cracks.Cracks)
        {
            var far = Math.Clamp((front - (crack.Level * 0.06f) - crack.Near) / (crack.Far - crack.Near), 0f, 1f);
            if (crack.Wait > 0f) far = Math.Min(far, Math.Clamp((charge - crack.Wait) / 0.12f, 0f, 1f));
            if (far <= 0f) continue;

            // 両側の破片がどちらも離れたところには、もうヒビがない。
            float? from = null;
            var to = 0f;
            foreach (var part in crack.Parts)
            {
                var gone = IsLoose(part.One) && IsLoose(part.Other);
                if (gone || part.From >= far)
                {
                    Keep();
                    if (part.From >= far) break;
                    continue;
                }

                from ??= part.From;
                to = Math.Min(far, part.To);
            }

            Keep();
            void Keep()
            {
                if (from is { } start && to > start) seen.Add((Vector2.Lerp(crack.Start, crack.End, start), Vector2.Lerp(crack.Start, crack.End, to), crack.Level));
                from = null;
            }
        }

        var heat = Math.Min(1f, (0.85f * MathF.Exp(-Math.Max(0f, hit) / 150f)) + 0.25f + (0.75f * InCubic(charge)));
        Lines(0.036f, p.Edge, 0.85f);
        Lines(0.046f, p.Glow, 0.7f * heat);
        Lines(0.015f, p.Pale, 0.35f + (0.65f * heat));

        bool IsLoose(int shard) => shard < 0 || poses[shard].Loose;

        void Lines(float width, Rgb color, float opacity)
        {
            Span<Vector2> band = stackalloc Vector2[4];
            foreach (var (a, b, level) in seen)
            {
                var side = Vector2.Normalize(new Vector2(a.Y - b.Y, b.X - a.X)) * width * Math.Max(0.45f, 1.25f - (level * 0.13f)) / 2f;
                (band[0], band[1], band[2], band[3]) = (a - side, b - side, b + side, a + side);
                ink.PictureInside(word.Cover, size, band, true, opacity, color);
            }
        }
    }

    private static void DrawShard(Ink ink, BrokenWord word, int index, in Pose o, float size, float flash, Palette p)
    {
        var mask = word.Masks[index];
        if (o.Opacity <= 0f || mask.Size.X <= 0f) return;
        if (o.Hot > 0f)
        {
            var center = word.Cracks.Shards[index].Center * size;
            ink.Save();
            ink.Move(center.X, center.Y);
            ink.Picture(mask, size, o.Hot, p.Pale);
            ink.Restore();
        }

        var turn = Turned(ink, word, index, o, size);
        ink.Picture(word.Pieces[index], size, o.Opacity);

        // 向きによって、暗くなったり、きらっと光ったりする。
        ink.Picture(mask, size, o.Opacity * (turn < 0f ? 0.30f + (0.3f * (1f + turn)) : 0.5f * (1f - turn)), Rgb.Black);
        var glint = MathF.Abs(o.Tilt) > 0.35f ? 0.85f * MathF.Pow(Math.Max(0f, MathF.Cos(o.Tilt - 0.7f)), 12f) : 0f;
        ink.Picture(mask, size, o.Opacity * Math.Max(Math.Max(flash, o.Flash), glint));
        ink.Restore();
    }

    private static void DrawTrail(Ink ink, BrokenWord word, int index, in Pose o, float size, Palette p, float opacity)
    {
        if (opacity <= 0f || word.Masks[index].Size.X <= 0f) return;
        Turned(ink, word, index, o, size);
        ink.Picture(word.Masks[index], size, opacity, p.Pale);
        ink.Restore();
    }

    /// <summary>破片の場所と向きに合わせる。奥行きのある回り方は、1つの向きだけをつぶして見せる。返すのは、正面をどれだけ向いているか(裏なら負)。</summary>
    private static float Turned(Ink ink, BrokenWord word, int index, in Pose o, float size)
    {
        var turn = MathF.Cos(o.Tilt);
        var axis = word.Cracks.Shards[index].Axis;
        ink.Save();
        ink.Move(o.At.X * size, o.At.Y * size);
        ink.Zoom(o.Zoom);
        ink.Turn(o.Roll + axis);
        ink.Zoom(1f, (turn < 0f ? -1f : 1f) * Math.Max(0.07f, MathF.Abs(turn)));
        ink.Turn(-axis);
        return turn;
    }
}
