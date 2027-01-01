using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

namespace DebuffBand.Drawing;

/// <summary>
/// 1つの高さの銘板。横は左右の端と、のばして使う真ん中に分かれる。
/// Cap は端の幅、Margin は形の外側の余白。
/// </summary>
internal readonly record struct PlateImages(Rectangle Base, Rectangle Mask, Rectangle Frame, Rectangle Shine, int Cap, int Margin);

/// <summary>「金の銘板」に使う画像を1枚に並べたもの。ByShape は BandShape.Index の順。Rgba は R, G, B, A の順で、アルファは乗算しない。</summary>
internal sealed record PlateSheet(float Scale, int Width, int Height, byte[] Rgba, PlateImages[] ByShape, Rectangle GemRim, Rectangle GemCore, Rectangle Glow) : IArtSheet;

/// <summary>「金の銘板」の画像を描く。飾りはすべてここで作り、ゲームの画像は使わない。</summary>
internal static class PlateArt
{
    private const int Middle = 4;
    private const int Gap = 2;

    public static PlateSheet Paint(float scale)
    {
        var painted = new List<(Bitmap Image, bool White)>();
        var plates = new List<(int Cap, int Margin)>();
        foreach (var shape in BandShape.All)
        {
            var height = PlateLayout.HeightOf(shape, scale);
            var cap = (int)MathF.Ceiling(height * 0.42f * 1.2f) + 2;
            var margin = (int)MathF.Ceiling(9f * scale);
            plates.Add((cap, margin));
            Bitmap New(Action<Graphics, Func<float, GraphicsPath>> draw) => Draw((cap * 2) + Middle + (margin * 2), height + (margin * 2), g =>
            {
                g.TranslateTransform(margin, margin);
                draw(g, inset => Ogee((cap * 2) + Middle, height, inset));
            });

            painted.Add((New((g, path) => PaintBase(g, path, height, scale)), false));
            painted.Add((New((g, path) =>
            {
                using var outline = path(0f);
                g.FillPath(Brushes.White, outline);
            }), true));
            painted.Add((New((g, path) => PaintFrame(g, path, height, scale)), false));
            painted.Add((New((g, path) =>
            {
                using var outline = path(0f);
                using var pen = new Pen(Color.White, 3.6f * scale) { LineJoin = LineJoin.Round };
                g.DrawPath(pen, outline);
            }), true));
        }

        painted.Add((PaintGem(scale, rim: true), false));
        painted.Add((PaintGem(scale, rim: false), true));
        painted.Add((PaintGlow((int)MathF.Ceiling(48f * scale)), true));
        try
        {
            var (places, width, height) = Arrange([.. painted.Select(p => p.Image.Size)]);
            var pixels = new byte[width * height * 4];
            for (var i = 0; i < painted.Count; i++) Copy(painted[i].Image, painted[i].White, pixels, width, places[i]);
            return new PlateSheet(
                scale, width, height, pixels,
                [.. plates.Select((p, i) => new PlateImages(places[i * 4], places[(i * 4) + 1], places[(i * 4) + 2], places[(i * 4) + 3], p.Cap, p.Margin))],
                places[^3], places[^2], places[^1]);
        }
        finally
        {
            foreach (var (image, _) in painted) image.Dispose();
        }
    }

    /// <summary>両端がとがり、肩にくぼみのある枠の形。</summary>
    private static GraphicsPath Ogee(float width, float height, float inset)
    {
        var (x, y, w, h) = (inset * 1.5f, inset, width - (inset * 3f), height - (inset * 2f));
        var r = h * 0.42f;
        var c = y + (h / 2f);
        var path = new GraphicsPath();
        var at = new PointF(x, c);
        void Curve(float controlX, float controlY, float toX, float toY)
        {
            // 2次の曲線を、GDI+ が使える3次の曲線にする。
            path.AddBezier(
                at,
                new PointF(at.X + ((controlX - at.X) * 2f / 3f), at.Y + ((controlY - at.Y) * 2f / 3f)),
                new PointF(toX + ((controlX - toX) * 2f / 3f), toY + ((controlY - toY) * 2f / 3f)),
                new PointF(toX, toY));
            at = new PointF(toX, toY);
        }

        void Line(float toX, float toY)
        {
            path.AddLine(at, new PointF(toX, toY));
            at = new PointF(toX, toY);
        }

        var right = x + w;
        Curve(x + (r * 0.42f), c - (h * 0.07f), x + (r * 0.46f), c - (h * 0.27f));
        Curve(x + (r * 0.5f), y, x + (r * 1.15f), y);
        Line(right - (r * 1.15f), y);
        Curve(right - (r * 0.5f), y, right - (r * 0.46f), c - (h * 0.27f));
        Curve(right - (r * 0.42f), c - (h * 0.07f), right, c);
        Curve(right - (r * 0.42f), c + (h * 0.07f), right - (r * 0.46f), c + (h * 0.27f));
        Curve(right - (r * 0.5f), y + h, right - (r * 1.15f), y + h);
        Line(x + (r * 1.15f), y + h);
        Curve(x + (r * 0.5f), y + h, x + (r * 0.46f), c + (h * 0.27f));
        Curve(x + (r * 0.42f), c + (h * 0.07f), x, c);
        path.CloseFigure();
        return path;
    }

    private static void PaintBase(Graphics g, Func<float, GraphicsPath> path, float height, float scale)
    {
        using var shape = path(0f);
        using (var shadow = (GraphicsPath)shape.Clone())
        using (var down = new Matrix(1f, 0f, 0f, 1f, 0f, 3f * scale))
        using (var pen = new Pen(Color.FromArgb(72, 0, 0, 0), 8f * scale) { LineJoin = LineJoin.Round })
        {
            shadow.Transform(down);
            g.DrawPath(pen, shadow);
        }

        using var fill = Vertical(height, (0f, Color.FromArgb(242, 50, 45, 41)), (0.48f, Color.FromArgb(240, 27, 24, 23)), (0.5f, Color.FromArgb(240, 17, 15, 16)), (1f, Color.FromArgb(242, 26, 22, 20)));
        g.CompositingMode = CompositingMode.SourceCopy;
        g.FillPath(fill, shape);
        g.CompositingMode = CompositingMode.SourceOver;
    }

    /// <summary>暗い縁、金、明るい線、内側の細い線の順に重ねる。</summary>
    private static void PaintFrame(Graphics g, Func<float, GraphicsPath> path, float height, float scale)
    {
        using var shape = path(0f);
        using var inner = path(5f * scale);
        using var gold = Vertical(height, (0f, Hex(0xF8E6B4)), (0.2f, Hex(0xCFA251)), (0.55f, Hex(0x7A5220)), (0.82f, Hex(0xB58840)), (1f, Hex(0xE9CC8C)));
        using var edge = new Pen(Hex(0x0E0905), 5.6f * scale) { LineJoin = LineJoin.Round };
        using var body = new Pen(gold, 3.4f * scale) { LineJoin = LineJoin.Round };
        using var light = new Pen(Color.FromArgb(140, 255, 246, 216), scale) { LineJoin = LineJoin.Round };
        using var thin = new Pen(Color.FromArgb(97, 214, 178, 104), scale) { LineJoin = LineJoin.Round };
        g.DrawPath(edge, shape);
        g.DrawPath(body, shape);
        g.DrawPath(light, shape);
        g.DrawPath(thin, inner);
    }

    /// <summary>両端の宝石。中は、あとで色を付けられるように白の濃淡で描く。</summary>
    private static Bitmap PaintGem(float scale, bool rim)
    {
        var r = 4.6f * scale;
        var size = (int)MathF.Ceiling(r * 4.2f);
        var c = size / 2f;
        return Draw(size, size, g =>
        {
            PointF[] shape = [new(c, c - (r * 1.35f)), new(c + r, c), new(c, c + (r * 1.35f)), new(c - r, c)];
            if (rim)
            {
                using var dark = new Pen(Hex(0x120C06), r * 0.95f) { LineJoin = LineJoin.Miter };
                using var gold = new Pen(Hex(0xE3C07A), r * 0.5f) { LineJoin = LineJoin.Miter };
                g.DrawPolygon(dark, shape);
                g.DrawPolygon(gold, shape);
                return;
            }

            using var all = new SolidBrush(Color.FromArgb(150, 150, 150));
            using var upper = new SolidBrush(Color.FromArgb(235, 235, 235));
            using var shine = new SolidBrush(Color.White);
            g.FillPolygon(all, shape);
            g.FillPolygon(upper, [shape[0], shape[1], new PointF(c, c), shape[3]]);
            g.FillPolygon(shine, [shape[0], new PointF(c, c), shape[3]]);
        });
    }

    /// <summary>中心が明るく、外へ消える丸い光。</summary>
    internal static Bitmap PaintGlow(int size)
    {
        var image = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        var c = (size - 1) / 2f;
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var far = MathF.Sqrt(((x - c) * (x - c)) + ((y - c) * (y - c))) / (size / 2f);
                var alpha = far >= 1f ? 0f : far < 0.35f ? float.Lerp(1f, 0.42f, far / 0.35f) : float.Lerp(0.42f, 0f, (far - 0.35f) / 0.65f);
                image.SetPixel(x, y, Color.FromArgb((int)(alpha * 255f), 255, 255, 255));
            }
        }

        return image;
    }

    internal static Bitmap Draw(int width, int height, Action<Graphics> draw)
    {
        var image = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        draw(g);
        return image;
    }

    private static LinearGradientBrush Vertical(float height, params (float At, Color Color)[] stops)
    {
        // 端の色がくり返して出ないよう、少し外側まで広げた範囲で作る。
        const float Outside = 8f;
        var whole = height + (Outside * 2f);
        return new LinearGradientBrush(new RectangleF(0f, -Outside, 10f, whole), Color.Black, Color.White, LinearGradientMode.Vertical)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = [stops[0].Color, .. stops.Select(s => s.Color), stops[^1].Color],
                Positions = [0f, .. stops.Select(s => (Outside + (s.At * height)) / whole), 1f],
            },
        };
    }

    private static Color Hex(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

    /// <summary>1列に4つずつ、上から詰める。</summary>
    internal static (Rectangle[] Places, int Width, int Height) Arrange(Size[] sizes)
    {
        var places = new Rectangle[sizes.Length];
        var (x, y, row, width) = (0, 0, 0, 0);
        for (var i = 0; i < sizes.Length; i++)
        {
            if (i % 4 == 0)
            {
                y += row;
                (x, row) = (0, 0);
            }

            places[i] = new Rectangle(new Point(x, y), sizes[i]);
            x += sizes[i].Width + Gap;
            row = Math.Max(row, sizes[i].Height + Gap);
            width = Math.Max(width, x);
        }

        return (places, width, y + row);
    }

    /// <summary>white の画像は、透明なところも白にする。ずらして描いたときに、縁が黒ずむのを防ぐ。</summary>
    internal static void Copy(Bitmap image, bool white, byte[] pixels, int width, Rectangle place)
    {
        var bits = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var line = new byte[image.Width * 4];
        for (var y = 0; y < image.Height; y++)
        {
            Marshal.Copy(bits.Scan0 + (y * bits.Stride), line, 0, line.Length);
            for (var x = 0; x < image.Width; x++)
            {
                var (from, to) = (x * 4, (((place.Y + y) * width) + place.X + x) * 4);
                var clear = white && line[from + 3] == 0;
                pixels[to] = clear ? (byte)255 : line[from + 2];
                pixels[to + 1] = clear ? (byte)255 : line[from + 1];
                pixels[to + 2] = clear ? (byte)255 : line[from];
                pixels[to + 3] = line[from + 3];
            }
        }

        image.UnlockBits(bits);
    }
}
