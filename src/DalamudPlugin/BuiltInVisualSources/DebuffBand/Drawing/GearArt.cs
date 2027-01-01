using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace DebuffBand.Drawing;

/// <summary>「時の歯車」に使う画像。歯車は回して使うので、2倍の大きさで作っておく。</summary>
internal sealed record GearSheet(float Scale, int Width, int Height, byte[] Rgba, Rectangle Big, Rectangle Small, Rectangle Glow) : IArtSheet;

internal static class GearArt
{
    public const int BigTeeth = 20;
    public const int SmallTeeth = 11;

    /// <summary>画像の半分の大きさ。歯の先までを 1 とした比。縁取りの分だけ大きい。</summary>
    public const float Half = 1.1f;

    private const float Fine = 2f;

    public static GearSheet Paint(float scale)
    {
        Bitmap[] images =
        [
            Gear(BigTeeth, 72f, 11f, GearLayout.Radius * scale * Fine),
            Gear(SmallTeeth, 40f, 17f, GearLayout.SmallRadius * scale * Fine),
            PlateArt.PaintGlow((int)MathF.Ceiling(48f * scale)),
        ];
        try
        {
            var (places, width, height) = PlateArt.Arrange([.. images.Select(image => image.Size)]);
            var pixels = new byte[width * height * 4];
            for (var i = 0; i < images.Length; i++) PlateArt.Copy(images[i], i == 2, pixels, width, places[i]);
            return new GearSheet(scale, width, height, pixels, places[0], places[1], places[2]);
        }
        finally
        {
            foreach (var image in images) image.Dispose();
        }
    }

    /// <summary>真ん中に穴のある歯車。歯の先までを 100 とした寸法で描く。inner は穴の半径、tooth は歯の高さ。</summary>
    private static Bitmap Gear(int teeth, float inner, float tooth, float radius)
    {
        var size = (int)MathF.Ceiling(radius * Half * 2f);
        return PlateArt.Draw(size, size, g =>
        {
            g.TranslateTransform(size / 2f, size / 2f);
            g.ScaleTransform(size / (200f * Half), size / (200f * Half));

            using var shape = new GraphicsPath(FillMode.Alternate);
            var step = MathF.PI * 2f / teeth;
            var root = 100f - tooth;
            shape.AddPolygon([.. Enumerable.Range(0, teeth).SelectMany(i => new[] { (-0.30f, root), (-0.19f, 100f), (0.19f, 100f), (0.30f, root) }.Select(p =>
            {
                var (sin, cos) = MathF.SinCos((i + p.Item1) * step);
                return new PointF(cos * p.Item2, sin * p.Item2);
            }))]);
            Circle(shape.AddEllipse, inner);

            using var edge = new Pen(Color.FromArgb(235, 12, 9, 6), 7f) { LineJoin = LineJoin.Round };
            using var metal = new LinearGradientBrush(new PointF(-95f, -107f), new PointF(85f, 107f), Color.White, Color.Black)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = [Rgb(0xF0D9A4), Rgb(0xF0D9A4), Rgb(0xB98D47), Rgb(0x6C4A22), Rgb(0xA57A3A), Rgb(0xE2C284), Rgb(0xE2C284)],
                    Positions = [0f, 0.08f, 0.31f, 0.54f, 0.75f, 0.92f, 1f],
                },
                WrapMode = WrapMode.TileFlipXY,
            };
            using var shine = new Pen(Color.FromArgb(140, 255, 240, 205), 1.6f) { LineJoin = LineJoin.Round };
            using var groove = new Pen(Color.FromArgb(166, 40, 26, 10), 2f);
            using var ridge = new Pen(Color.FromArgb(90, 255, 236, 190), 2f);
            g.DrawPath(edge, shape);
            g.FillPath(metal, shape);
            g.DrawPath(shine, shape);
            var middle = (inner + root) / 2f;
            Circle((x, y, w, h) => g.DrawEllipse(groove, x, y, w, h), middle + 3f);
            Circle((x, y, w, h) => g.DrawEllipse(ridge, x, y, w, h), middle + 1f);
        });
    }

    private static void Circle(Action<float, float, float, float> draw, float radius) => draw(-radius, -radius, radius * 2f, radius * 2f);

    private static Color Rgb(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
}
