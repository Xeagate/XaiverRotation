using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace CountdownFlare.Drawing;

/// <summary>
/// 割れる「START!」の画像。どの絵も、並んだ文字の左右の中央と、数字の高さの中央が原点。
/// Body は文字の並び、Cover は Body と同じ形の白、Fill は字の面だけの白、Glow はまわりの光。
/// Pieces と Masks は破片ごとの絵と、その形の白で、原点は破片の中心。文字のかからない破片は、大きさが 0。
/// </summary>
internal sealed class BrokenWord(Fracture cracks, float width)
{
    public Fracture Cracks { get; } = cracks;

    /// <summary>見えている文字の幅。文字の大きさに対する比。</summary>
    public float Width { get; } = width;

    public Sprite Body { get; set; }

    public Sprite Cover { get; set; }

    public Sprite Fill { get; set; }

    public Sprite Glow { get; set; }

    public Sprite[] Pieces { get; } = new Sprite[cracks.Shards.Length];

    public Sprite[] Masks { get; } = new Sprite[cracks.Shards.Length];
}

/// <summary>割れる「START!」の画像を作る。割れ目のふちまで描いておき、あとは破片を動かすだけにする。</summary>
internal static class WordPainter
{
    public const string Text = "START!";

    /// <summary>文字のかからない破片とみなす広さ。文字の大きさの2乗に対する比。</summary>
    private const float Least = 0.0007f;

    /// <summary>並んだ文字の絵を作り、破片ごとの絵を作る仕事を jobs に足す。em は、数字の大きさ(ピクセル)。</summary>
    public static BrokenWord Prepare(Outlines outlines, float em, Palette palette, List<(Func<GlyphPainter.Layer> Paint, Action<Sprite> Keep)> jobs)
    {
        var glyphs = new List<Glyph>();
        Typesetter.Arrange(outlines.Widths, Text, 0f, glyphs);
        var width = Outlines.WordWidthOf(outlines.Face);
        var word = new BrokenWord(Fracture.Of(width), (float)width);
        em *= SlamLook.WordScale(word.Width);

        // ここでは、上下の原点を字の下の線に置く。金属の濃淡を、字の高さに合わせるため。
        // 1文字ずつ同時に作ってから、1枚に重ねる。GDI+ の輪郭は同時に使えないので、先に写しを作っておく。
        (Coat Coat, bool Shadow)[] kinds = [(Coat.Body, true), (Coat.Body, false), (Coat.Plain, false), (Coat.Glow, false)];
        GraphicsPath[] paths = [.. kinds.SelectMany(_ => glyphs).Select(glyph =>
        {
            var path = (GraphicsPath)outlines.Paths[glyph.Index].Clone();
            using var place = new Matrix(1f, 0f, 0f, 1f, glyph.X, 0f);
            path.Transform(place);
            return path;
        })];
        var letters = new GlyphPainter.Layer[paths.Length];
        Parallel.For(0, paths.Length, GlyphPainter.Workers, i =>
        {
            var (kind, letter) = Math.DivRem(i, glyphs.Count);
            letters[i] = GlyphPainter.Paint(paths[i], outlines.Joins[glyphs[letter].Index], kinds[kind].Coat, true, em, palette, kinds[kind].Shadow);
        });
        GlyphPainter.Layer Line(int kind) => Merge(letters[(kind * glyphs.Count)..((kind + 1) * glyphs.Count)]);

        var (body, clean, fill) = (Line(0), Line(1), Line(2));
        jobs.Add((() => Center(body), s => word.Body = s));
        jobs.Add((() => Center(Whiten(body)), s => word.Cover = s));
        jobs.Add((() => Center(fill), s => word.Fill = s));
        jobs.Add((() => Center(Line(3)), s => word.Glow = s));
        for (var i = 0; i < word.Cracks.Shards.Length; i++)
        {
            var (shard, index) = (word.Cracks.Shards[i], i);
            if (Covered(fill, shard) < Least) continue;
            jobs.Add((() => Cut(clean, shard, palette), s => word.Pieces[index] = s));
            jobs.Add((() => Cut(fill, shard, null), s => word.Masks[index] = s));
        }

        return word;
    }

    /// <summary>上下の原点を、字の下の線から、数字の高さの中央へ移す。</summary>
    private static GlyphPainter.Layer Center(GlyphPainter.Layer layer) => layer with { Offset = layer.Offset + new Vector2(0f, Outlines.Cap / 2f * layer.Em) };

    private static Vector2[] OnBaseline(Shard shard) => Array.ConvertAll(shard.Corners, c => c - new Vector2(0f, Outlines.Cap / 2f));

    /// <summary>同じ大きさで作った絵を、順に重ねて1枚にする。</summary>
    private static GlyphPainter.Layer Merge(GlyphPainter.Layer[] layers)
    {
        var (left, top) = ((int)layers.Min(l => l.Offset.X), (int)layers.Min(l => l.Offset.Y));
        var width = (int)layers.Max(l => l.Offset.X + l.Width) - left;
        var height = (int)layers.Max(l => l.Offset.Y + l.Height) - top;
        var pixels = new Vector4[width * height];
        foreach (var layer in layers)
        {
            for (var y = 0; y < layer.Height; y++)
            {
                for (var x = 0; x < layer.Width; x++)
                {
                    ref var pixel = ref pixels[((y + (int)layer.Offset.Y - top) * width) + x + (int)layer.Offset.X - left];
                    pixel = GlyphPainter.Over(pixel, Read(layer, x, y));
                }
            }
        }

        var rgba = new byte[pixels.Length * 4];
        for (var i = 0; i < pixels.Length; i++) GlyphPainter.Write(rgba, i, pixels[i]);
        return new GlyphPainter.Layer(width, height, rgba, new Vector2(left, top), layers[0].Em);
    }

    /// <summary>アルファを掛けた色。絵の外なら透明。</summary>
    private static Vector4 Read(GlyphPainter.Layer layer, int x, int y)
    {
        if (x < 0 || y < 0 || x >= layer.Width || y >= layer.Height) return Vector4.Zero;
        var at = ((y * layer.Width) + x) * 4;
        var alpha = layer.Rgba[at + 3] / 255f;
        return new Vector4(layer.Rgba[at] / 255f * alpha, layer.Rgba[at + 1] / 255f * alpha, layer.Rgba[at + 2] / 255f * alpha, alpha);
    }

    private static GlyphPainter.Layer Whiten(GlyphPainter.Layer layer)
    {
        var rgba = new byte[layer.Rgba.Length];
        for (var i = 0; i < rgba.Length / 4; i++) GlyphPainter.Write(rgba, i, Rgb.White, layer.Rgba[(i * 4) + 3] / 255f);
        return layer with { Rgba = rgba };
    }

    /// <summary>破片にかかる字の面の広さ。文字の大きさの2乗に対する比。</summary>
    private static float Covered(GlyphPainter.Layer fill, Shard shard)
    {
        var corners = OnBaseline(shard);
        var (min, max) = (corners.Aggregate(Vector2.Min) * fill.Em, corners.Aggregate(Vector2.Max) * fill.Em);
        var count = 0;
        for (var y = (int)MathF.Floor(min.Y); y <= max.Y; y++)
        {
            for (var x = (int)MathF.Floor(min.X); x <= max.X; x++)
                if (Read(fill, x - (int)fill.Offset.X, y - (int)fill.Offset.Y).W >= 0.5f && Inside(corners, new Vector2(x + 0.5f, y + 0.5f) / fill.Em)) count++;
        }

        return count / (fill.Em * fill.Em);
    }

    private static bool Inside(Vector2[] corners, Vector2 at)
    {
        var side = 0;
        for (var i = 0; i < corners.Length; i++)
        {
            var (p, q) = (corners[i], corners[(i + 1) % corners.Length]);
            var turn = MathF.Sign(((q.X - p.X) * (at.Y - p.Y)) - ((q.Y - p.Y) * (at.X - p.X)));
            if (turn * side < 0) return false;
            if (turn != 0) side = turn;
        }

        return true;
    }

    /// <summary>破片の形に切り抜く。edge があれば、割れた面のふちに、暗い線と明るい線を付ける。</summary>
    private static GlyphPainter.Layer Cut(GlyphPainter.Layer word, Shard shard, Palette? edge)
    {
        var (em, corners) = (word.Em, OnBaseline(shard));
        var (min, max) = (corners.Aggregate(Vector2.Min) * em, corners.Aggregate(Vector2.Max) * em);
        var (left, top) = ((int)MathF.Floor(min.X) - 1, (int)MathF.Floor(min.Y) - 1);
        var (width, height) = ((int)MathF.Ceiling(max.X) + 1 - left, (int)MathF.Ceiling(max.Y) + 1 - top);
        using var path = new GraphicsPath();
        path.AddPolygon(Array.ConvertAll(corners, c => new PointF(c.X, c.Y)));
        var inside = GlyphPainter.Cover(path, null, em, left, top, width, height);
        var (dark, light) = (Edge(0.034f), Edge(0.014f));
        var rgba = new byte[width * height * 4];
        for (var i = 0; i < inside.Length; i++)
        {
            var pixel = Read(word, (i % width) + left - (int)word.Offset.X, (i / width) + top - (int)word.Offset.Y);
            if (edge is not null)
            {
                pixel = Tint(pixel, edge.Edge, 0.55f * dark[i]);
                pixel = Tint(pixel, edge.Pale, 0.9f * light[i]);
            }

            GlyphPainter.Write(rgba, i, pixel * inside[i]);
        }

        return new GlyphPainter.Layer(width, height, rgba, new Vector2(left, top + (Outlines.Cap / 2f * em)) - (shard.Center * em), em);

        float[] Edge(float line)
        {
            if (edge is null) return [];
            using var pen = new Pen(Color.White, line) { LineJoin = LineJoin.Round };
            return GlyphPainter.Cover(path, pen, em, left, top, width, height);
        }

        // 絵のあるところだけに、色をのせる。
        static Vector4 Tint(Vector4 pixel, Rgb color, float alpha) => Vector4.Lerp(pixel, new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, 1f) * pixel.W, alpha);
    }
}
