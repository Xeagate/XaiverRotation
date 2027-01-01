using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace CountdownFlare.Drawing;

/// <summary>
/// 書体の輪郭から、光、ふち、色まで済ませた画像を作る。
/// 重いので別スレッドで行い、描画中は並べるだけにする。
/// </summary>
internal static class GlyphPainter
{
    /// <summary>大きい文字の画像の大きさの上限。これより大きく描くときは引き伸ばす。</summary>
    public const int MaxEm = 400;

    /// <summary>ゲームの動きに響かないよう、使うコアは半分までにする。</summary>
    internal static readonly ParallelOptions Workers = new() { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 6) };

    private const int BlobSize = 128;
    private const int BeamWidth = 256;
    private const int BeamHeight = 64;
    private const int SheetWidth = 2048;
    private const int Supersample = 3;

    /// <summary>光を作るときに輪郭に沿って引く線の幅。</summary>
    private const float HaloLine = 0.05f;

    private static readonly Rgb Shadow = Rgb.From(0x03060E);

    /// <summary>金属の質感の数字で、色の変わる高さ。上が 0、下が 1。</summary>
    private static readonly float[] MetalStops = [0f, 0.22f, 0.5f, 0.56f, 0.82f, 1f];

    /// <summary>1枚の絵。Offset は、原点から見た左上の位置(ピクセル)。Em は、この絵を作ったときの文字の大きさ。</summary>
    internal sealed record Layer(int Width, int Height, byte[] Rgba, Vector2 Offset, float Em);

    /// <summary>folder は、書体のファイルのあるフォルダ。</summary>
    public static GlyphSheet Build(string folder, SheetOrder order)
    {
        using var outlines = Outlines.Load(folder, order.Face);
        var (style, palette) = (LookStyle.Of(order.Look), Palette.Of(order.Color));
        var sprites = new Sprite[GlyphSheet.CountOf(Outlines.Characters.Length)];
        var numerals = style.Numerals ? new Sprite[Outlines.Numerals.Length] : [];
        Sprite blob = default, beam = default;
        var jobs = new List<(Func<Layer> Paint, Action<Sprite> Keep)> { (PaintBlob, s => blob = s), (PaintBeam, s => beam = s) };
        for (var glyph = 0; glyph < Outlines.Characters.Length; glyph++)
        {
            foreach (var small in new[] { false, true })
            {
                // 小さいほうは小数だけに使う。
                if (small && Outlines.Characters[glyph] is not (>= '0' and <= '9' or '.')) continue;
                var em = small ? order.Em * GlyphSheet.SmallScale : order.Em;
                foreach (var coat in Enum.GetValues<Coat>())
                {
                    if (coat == Coat.Plain && !style.Plain) continue;

                    // GDI+ の輪郭は同時に使えないので、写しを渡す。
                    var (path, join, index) = ((GraphicsPath)outlines.Paths[glyph].Clone(), outlines.Joins[glyph], GlyphSheet.IndexOf(glyph, coat, small));
                    jobs.Add((() => Paint(path, join, coat, style.Metal, em, palette), s => sprites[index] = s));
                }
            }
        }

        if (style.Numerals)
        {
            var em = order.Em / DialLook.NumberSize * DialLook.Radius * DialLook.NumeralSize;
            var paths = Outlines.LoadNumerals(folder);
            for (var i = 0; i < paths.Length; i++)
            {
                var (path, index) = (paths[i], i);
                jobs.Add((() => Paint(path, LineJoin.Round, Coat.Plain, false, em, palette), s => numerals[index] = s));
            }
        }

        BrokenWord? broken = null;
        if (style.Breaks) broken = WordPainter.Prepare(outlines, order.Em, palette, jobs);

        var layers = new Layer[jobs.Count];
        Parallel.For(0, jobs.Count, Workers, i => layers[i] = jobs[i].Paint());
        var (width, height, rgba) = Pack(layers, [.. jobs.Select(j => j.Keep)]);
        return new GlyphSheet(order, width, height, rgba, sprites, outlines.Widths, blob, beam, numerals, broken);
    }
    /// <summary>1文字を描く。path は使い終わったら破棄する。shadow が false なら、金属の数字のまわりの黒い影を付けない。</summary>
    internal static Layer Paint(GraphicsPath path, LineJoin join, Coat coat, bool metal, float em, Palette palette, bool shadow = true)
    {
        using (path)
        {
            // まわりの光はぼけているので、粗く作っても見た目が変わらない。
            if (coat == Coat.Glow && em >= 96f) em /= 2f;
            var margin = coat switch { Coat.Glow => 0.48f, Coat.White => 0.25f, Coat.Plain => 2f / em, _ => 0.16f };
            var bounds = path.GetBounds();
            var left = (int)MathF.Floor((bounds.Left - margin) * em);
            var top = (int)MathF.Floor((bounds.Top - margin) * em);
            var width = (int)MathF.Ceiling((bounds.Right + margin) * em) - left;
            var height = (int)MathF.Ceiling((bounds.Bottom + margin) * em) - top;
            var fill = Cover(path, null, em, left, top, width, height);
            var line = Stroke(HaloLine);
            var rgba = new byte[width * height * 4];
            switch (coat)
            {
                case Coat.Glow:
                {
                    var light = Halo([(0.15f, 0.9f), (0.06f, 0.9f)]);
                    for (var i = 0; i < light.Length; i++) Write(rgba, i, palette.Glow, light[i]);
                    break;
                }

                case Coat.White:
                {
                    var light = Halo([(0.07f, 0.9f)]);
                    for (var i = 0; i < light.Length; i++) Write(rgba, i, Rgb.White, 1f - ((1f - light[i]) * (1f - fill[i])));
                    break;
                }

                case Coat.Plain:
                {
                    for (var i = 0; i < fill.Length; i++) Write(rgba, i, Rgb.White, fill[i]);
                    break;
                }

                case Coat.Body when metal:
                {
                    var dark = Halo([(0.035f, 0.85f)]);
                    var edge = Stroke(0.062f);
                    for (var i = 0; i < fill.Length; i++)
                    {
                        // 下から、影、ふち、金属の濃淡。上のふちだけを明るくして、彫ったように見せる。
                        var pixel = Over(Of(Rgb.Black, shadow ? dark[i] : 0f), Of(palette.Edge, edge[i]));
                        pixel = Over(pixel, Of(MetalAt(palette, Down(i)), fill[i]));
                        pixel = Over(pixel, Of(Rgb.White, 0.75f * fill[i] * (1f - Above(i, 0.016f * em))));
                        Write(rgba, i, pixel);
                    }

                    break;
                }

                default:
                {
                    var dark = Halo([(0.04f, 0.8f)]);
                    var edge = Stroke(0.02f);
                    for (var i = 0; i < fill.Length; i++)
                    {
                        // 下から、影、ふち、上が白く下がわずかに色づいた面。
                        var pixel = Over(Of(Shadow, dark[i]), Of(palette.Edge, edge[i] * 0.55f));
                        pixel = Over(pixel, Vector4.Lerp(Of(Rgb.White, 1f), Of(palette.Pale, 1f), Down(i)) * fill[i]);
                        Write(rgba, i, pixel);
                    }

                    break;
                }
            }

            return new Layer(width, height, rgba, new Vector2(left, top), em);

            // 「0」の上の端を 0、下の端を 1 とした高さ。
            float Down(int i) => Math.Clamp(((((i / width) + top + 0.5f) / em) + Outlines.Cap) / Outlines.Cap, 0f, 1f);

            // その点から rows だけ上の、面の濃さ。
            float Above(int i, float rows)
            {
                var (whole, part) = ((int)rows, rows - (int)rows);
                float At(int up) => i - (up * width) is >= 0 and var k ? fill[k] : 0f;
                return float.Lerp(At(whole), At(whole + 1), part);
            }

            float[] Stroke(float lineWidth)
            {
                using var pen = new Pen(Color.White, lineWidth) { LineJoin = join };
                return Cover(path, pen, em, left, top, width, height);
            }

            // 線と面のそれぞれを、決めたぼかしで光らせて重ねる。
            float[] Halo((float Sigma, float Alpha)[] lights)
            {
                var clear = new float[fill.Length];
                Array.Fill(clear, 1f);
                foreach (var (sigma, alpha) in lights)
                {
                    foreach (var mask in new[] { line, fill })
                    {
                        var soft = Blur(mask, width, height, sigma * em);
                        for (var i = 0; i < clear.Length; i++) clear[i] *= 1f - (alpha * soft[i]);
                    }
                }

                for (var i = 0; i < clear.Length; i++) clear[i] = 1f - clear[i];
                return clear;
            }
        }
    }

    private static Rgb MetalAt(Palette palette, float down)
    {
        for (var i = 1; i < MetalStops.Length; i++)
            if (down <= MetalStops[i]) return Rgb.Mix(palette.Metal[i - 1], palette.Metal[i], (down - MetalStops[i - 1]) / (MetalStops[i] - MetalStops[i - 1]));
        return palette.Metal[^1];
    }

    /// <summary>両端と上下が、なめらかに薄くなる横長の光。色は描くときに付ける。</summary>
    private static Layer PaintBeam()
    {
        var rgba = new byte[BeamWidth * BeamHeight * 4];
        for (var y = 0; y < BeamHeight; y++)
        {
            for (var x = 0; x < BeamWidth; x++)
            {
                var along = Math.Abs(x + 0.5f - (BeamWidth / 2f)) / (BeamWidth / 2f);
                var across = Math.Abs(y + 0.5f - (BeamHeight / 2f)) / (BeamHeight / 2f);
                var end = Math.Clamp((1f - along) / 0.62f, 0f, 1f);
                Write(rgba, (y * BeamWidth) + x, Rgb.White, end * end * (3f - (2f * end)) * MathF.Exp(-across * across * 7f) * (1f - (across * across)));
            }
        }

        return new Layer(BeamWidth, BeamHeight, rgba, Vector2.Zero, BeamWidth);
    }

    /// <summary>中心から外へ、なめらかに薄くなる丸い光。色は描くときに付ける。</summary>
    private static Layer PaintBlob()
    {
        var rgba = new byte[BlobSize * BlobSize * 4];
        for (var y = 0; y < BlobSize; y++)
        {
            for (var x = 0; x < BlobSize; x++)
            {
                var r = new Vector2(x + 0.5f - (BlobSize / 2f), y + 0.5f - (BlobSize / 2f)).Length() / (BlobSize / 2f);
                var alpha = r switch
                {
                    < 0.25f => float.Lerp(1f, 0.62f, r / 0.25f),
                    < 0.55f => float.Lerp(0.62f, 0.20f, (r - 0.25f) / 0.30f),
                    < 1f => float.Lerp(0.20f, 0f, (r - 0.55f) / 0.45f),
                    _ => 0f,
                };
                Write(rgba, (y * BlobSize) + x, Rgb.White, alpha);
            }
        }

        return new Layer(BlobSize, BlobSize, rgba, Vector2.Zero, BlobSize);
    }

    /// <summary>輪郭の内側(pen があれば線の上)を、どれだけ覆うか。</summary>
    internal static float[] Cover(GraphicsPath path, Pen? pen, float em, int left, int top, int width, int height)
    {
        using var bitmap = new Bitmap(width * Supersample, height * Supersample, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TranslateTransform(-left * Supersample, -top * Supersample);
            g.ScaleTransform(em * Supersample, em * Supersample);
            if (pen is null) g.FillPath(Brushes.White, path);
            else g.DrawPath(pen, path);
        }

        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var bytes = new byte[data.Stride * data.Height];
        Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
        bitmap.UnlockBits(data);
        var result = new float[width * height];
        for (var y = 0; y < bitmap.Height; y++)
            for (var x = 0; x < bitmap.Width; x++) result[((y / Supersample) * width) + (x / Supersample)] += bytes[(y * data.Stride) + (x * 4) + 3];
        for (var i = 0; i < result.Length; i++) result[i] /= 255f * Supersample * Supersample;
        return result;
    }

    private static float[] Blur(float[] source, int width, int height, float sigma)
    {
        var radius = Math.Max(1, (int)MathF.Ceiling(sigma * 3f));
        var kernel = new float[(radius * 2) + 1];
        for (var i = -radius; i <= radius; i++) kernel[i + radius] = MathF.Exp(-(i * i) / (2f * sigma * sigma));
        var sum = kernel.Sum();
        for (var i = 0; i < kernel.Length; i++) kernel[i] /= sum;

        // 1点ずつではなく、ずらした行をまとめて足す。
        var across = new float[source.Length];
        var result = new float[source.Length];
        for (var y = 0; y < height; y++)
        {
            for (var k = Math.Max(-radius, 1 - width); k <= Math.Min(radius, width - 1); k++)
            {
                var length = width - Math.Abs(k);
                AddScaled(source.AsSpan((y * width) + Math.Max(0, k), length), kernel[k + radius], across.AsSpan((y * width) + Math.Max(0, -k), length));
            }
        }

        for (var y = 0; y < height; y++)
            for (var k = Math.Max(-radius, -y); k <= Math.Min(radius, height - 1 - y); k++) AddScaled(across.AsSpan((y + k) * width, width), kernel[k + radius], result.AsSpan(y * width, width));
        return result;
    }

    private static void AddScaled(ReadOnlySpan<float> source, float scale, Span<float> target)
    {
        var from = MemoryMarshal.Cast<float, Vector<float>>(source);
        var to = MemoryMarshal.Cast<float, Vector<float>>(target);
        for (var i = 0; i < to.Length; i++) to[i] += from[i] * scale;
        for (var i = to.Length * Vector<float>.Count; i < target.Length; i++) target[i] += source[i] * scale;
    }

    /// <summary>アルファを掛けた色。</summary>
    private static Vector4 Of(Rgb color, float alpha) => new(color.R / 255f * alpha, color.G / 255f * alpha, color.B / 255f * alpha, alpha);

    internal static Vector4 Over(Vector4 back, Vector4 front) => front + (back * (1f - front.W));

    internal static void Write(byte[] rgba, int index, Rgb color, float alpha)
        => (rgba[index * 4], rgba[(index * 4) + 1], rgba[(index * 4) + 2], rgba[(index * 4) + 3]) = (color.R, color.G, color.B, ToByte(alpha));

    /// <summary>透明な点にも影の色を入れる。引き伸ばしたときに、違う色がにじまない。</summary>
    internal static void Write(byte[] rgba, int index, Vector4 pixel)
    {
        if (pixel.W < 1f / 512f) Write(rgba, index, Shadow, 0f);
        else Write(rgba, index, new Rgb(ToByte(pixel.X / pixel.W), ToByte(pixel.Y / pixel.W), ToByte(pixel.Z / pixel.W)), pixel.W);
    }

    private static byte ToByte(float value) => (byte)((Math.Clamp(value, 0f, 1f) * 255f) + 0.5f);

    /// <summary>1枚に並べる。隣の絵がにじまないよう、周りを1ピクセル空ける。keep には、それぞれの場所を渡す。</summary>
    private static (int Width, int Height, byte[] Rgba) Pack(Layer[] layers, Action<Sprite>[] keep)
    {
        const int gap = 1;
        var width = Math.Max(SheetWidth, layers.Max(l => l.Width) + (gap * 2));
        var places = new Point[layers.Length];
        int x = gap, y = gap, row = 0;
        foreach (var i in Enumerable.Range(0, layers.Length).OrderByDescending(i => layers[i].Height))
        {
            if (x + layers[i].Width + gap > width) (x, y, row) = (gap, y + row + gap, 0);
            places[i] = new Point(x, y);
            x += layers[i].Width + gap;
            row = Math.Max(row, layers[i].Height);
        }

        var height = y + row + gap;
        var rgba = new byte[width * height * 4];
        for (var i = 0; i < layers.Length; i++)
        {
            var (layer, place) = (layers[i], places[i]);
            for (var line = 0; line < layer.Height; line++) Array.Copy(layer.Rgba, line * layer.Width * 4, rgba, (((place.Y + line) * width) + place.X) * 4, layer.Width * 4);
            var (origin, size, sheet) = (new Vector2(place.X, place.Y), new Vector2(layer.Width, layer.Height), new Vector2(width, height));
            keep[i](new Sprite(layer.Offset / layer.Em, size / layer.Em, origin / sheet, (origin + size) / sheet));
        }

        return (width, height, rgba);
    }
}