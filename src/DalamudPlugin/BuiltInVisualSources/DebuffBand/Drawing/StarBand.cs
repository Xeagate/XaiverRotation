using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;

namespace DebuffBand.Drawing;

/// <summary>
/// 「星の光」。光の線が走り込み、上下に開いて帯になる。消えるときは線に戻り、流れ星のように抜ける。
/// 名前の横の数字と、下の線を左へ動く光の点が残り時間。
/// </summary>
internal sealed class StarBand(BandWords words, Func<IArtSheet, CancellationToken, Task<IDalamudTextureWrap>> upload, Action<Exception> onError) : IBandDesign
{
    private const float BandWidth = 512f;
    private const float Lead = 22f;
    private const float Pad = 22f;

    /// <summary>帯の左に付ける、薄く消えていく部分。</summary>
    private const float Before = 60f;

    private static readonly Vector3 Edge = new(0.031f, 0.055f, 0.102f);
    private static readonly Vector3 Night = new(0.055f, 0.075f, 0.106f);

    // 左の端を 0、右の端を 1 とした位置と、そこの濃さ。
    private static readonly (float At, float Alpha)[] BandFade = [(0f, 0f), (0.08f, 0.28f), (0.18f, 0.92f), (0.5f, 1f), (0.76f, 0.8f), (1f, 0f)];
    private static readonly (float At, float Alpha)[] LineFade = [(0f, 0f), (0.18f, 0.8f), (0.6f, 1f), (1f, 0f)];
    private static readonly (float At, float Alpha)[] RailFade = [(0f, 0f), (0.1f, 1f), (0.9f, 1f), (1f, 0f)];
    private static readonly (float At, float Alpha)[] LeftFade = [(0f, 0f), (0.3f, 0.75f), (1f, 1f)];

    private readonly ArtStore<StarSheet> store = new(StarArt.Paint, upload, onError);
    private (StarSheet Sheet, IDalamudTextureWrap Texture)? art;

    public float Width => BandWidth;

    public float Space => 9f;

    public bool TimeBesideName => true;

    public bool Prepare(float scale) => (art = store.Use(scale)) is not null;

    public int HeightOf(BandShape shape, float scale) => (int)MathF.Round((MathF.Max(shape.Icon, shape.TextHeight) + Pad) * scale);

    public float TextLeftOf(BandShape shape) => shape.TextAfter(Lead);

    public void Dispose() => store.Dispose();

    public void Draw(ImDrawListPtr draw, in BandRow band, float x, float cy, float s)
    {
        if (art is not { } ready) return;
        var (row, shape, age, gone) = (band.Row, band.Shape, band.Age, band.Gone);
        var show = Motion.Part(age, 0, 200) * (1f - Motion.Part(gone, 330, 620));
        if (show <= 0f) return;

        x = MathF.Round(x);
        cy = MathF.Round(cy);
        var (width, height) = (band.Width, (float)HeightOf(shape, s));
        var open = Motion.OutQuint(Motion.Part(age, 130, 520)) * (1f - Motion.InOutCubic(Motion.Part(gone, 40, 300)));

        // 線は、入るときは From の側から走り込み、消えるときは To の側へ抜ける。
        var slip = band.From * 260f * s * (1f - Motion.OutQuint(Motion.Part(age, 0, 700)));
        slip += band.To * 420f * s * Motion.InCubic(Motion.Part(gone, 220, 620));
        var (top, bottom) = (MathF.Round(cy - (height * open / 2f)), MathF.Round(cy + (height * open / 2f)));
        var stamp = new Stamp(draw, ready.Sheet, ready.Texture);
        var light = band.Color.Light;

        if (open > 0f && bottom > top)
        {
            var (left, whole, thick) = (x - (Before * s), width + (Before * s), MathF.Min(1f, open * 1.4f));
            Paint.Fade(draw, left, whole, top, bottom, BandFade, Night, 0.87f * thick);
            Paint.Fade(draw, left, whole, top, bottom, BandFade, band.Color.Main, 0.19f * thick);
            draw.PushClipRect(new Vector2(left, top), new Vector2(x + width, bottom), true);
            stamp.Center(ready.Sheet.Glow, new Vector2(x + ((Lead + (shape.IconWidth / 2f)) * s), cy), 88f * s, band.Color.Main, 0.5f * thick);
            draw.PopClipRect();
        }

        // 上の2本の線。光の点の場所は、デバフごとに少しずつ違う。
        var first = 0.1f + (0.16f * Noise(row.Id));
        var second = first + 0.05f + (0.06f * Noise(row.Id + 40));
        var gap = 5f * s * open;
        Line(stamp, ready.Sheet, x - (24f * s) + slip, x + (width * 0.52f) + slip, top, s, light, 0.95f * show, x + (width * first) + (slip * 1.35f), 1f);
        Line(stamp, ready.Sheet, x + (width * 0.1f) + (slip * 0.7f), x + (width * 0.86f) + (slip * 0.7f), top + gap, s, light, 0.7f * show, x + (width * second) + slip, 0.85f);
        Rail(stamp, ready.Sheet, band, x, width, bottom, s, slip, gap, show);

        var visible = Motion.Part(age, 260, 520) * (1f - Motion.Part(gone, 0, 170));
        if (visible > 0f)
        {
            var settle = Motion.OutCubic(Motion.Part(age, 240, 560));
            Paint.Icon(draw, band, new Vector2(x + ((Lead + (shape.IconWidth / 2f)) * s), cy), shape.Icon * s * (1f + (0.25f * (1f - settle))), visible);
            var textTop = cy - (shape.TextHeight * s / 2f);
            words.Draw(draw, band, x + (TextLeftOf(shape) * s) + (Motion.TextSlip(band.From, 22f) * s * (1f - Motion.OutCubic(Motion.Part(age, 240, 640)))), textTop, s, visible, Edge, beside: true);
        }

        // 付いたときと付け直されたときに、小さな星がまたたく。
        Twinkles(stamp, ready.Sheet, row.Id, x, width, cy, height, s, age - 220);
        Twinkles(stamp, ready.Sheet, row.Id + 7, x, width, cy, height, s, band.Again);
        if (gone >= 0)
            stamp.Center(ready.Sheet.Star, new Vector2(x + (width * (band.To > 0 ? 0.5f : 0.3f)) + slip, cy), 18f * s, Paint.White, MathF.Sin(MathF.PI * Motion.Part(gone, 180, 600)));
    }

    /// <summary>下の線。明るいところの長さが残り時間で、先に光の点が付く。</summary>
    private static void Rail(in Stamp stamp, StarSheet sheet, in BandRow band, float x, float width, float y, float s, float slip, float gap, float show)
    {
        var light = band.Color.Light;
        var (left, whole) = (x + (width * 0.05f), width * 0.88f);
        var length = whole * band.Ratio;
        var thin = MathF.Max(1f, MathF.Round(s));
        Paint.Fade(stamp.List, left + (slip * 0.5f), whole, y, y + thin, RailFade, light, 0.26f * show);

        // 時間の決まっていないデバフは、端まで光ったままで、点は付かない。
        if (band.Row.Total <= 0f)
        {
            Paint.Fade(stamp.List, left + (slip * 0.5f), whole, y, y + thin, RailFade, light, 0.8f * show);
            return;
        }

        var at = left + length;
        if (length > 1f) Paint.Fade(stamp.List, left + (slip * 0.5f), length, y - (thin / 2f), y + (thin * 1.5f), LeftFade, light, show);
        Line(stamp, sheet, at - (70f * s) + (slip * 0.7f), at + (34f * s) + (slip * 0.7f), y + gap, s, light, 0.55f * show, at - (22f * s) + (slip * 0.7f), 0.7f);
        Line(stamp, sheet, at - (26f * s) + (slip * 0.9f), at + (60f * s) + (slip * 0.9f), y, s, light, 0.9f * show, at + (slip * 0.9f), 1f);
    }

    /// <summary>両端が消えていく細い線と、その上の光の点。</summary>
    private static void Line(in Stamp stamp, StarSheet sheet, float left, float right, float y, float s, Vector3 color, float alpha, float node, float nodeAlpha)
    {
        if (alpha <= 0f || right - left < 1f) return;
        var thin = MathF.Max(1f, MathF.Round(s));
        Paint.Fade(stamp.List, left, right - left, y, y + thin, LineFade, color, alpha);
        var at = new Vector2(node, y + (thin / 2f));
        stamp.Center(sheet.Glow, at, 16f * s, color, 0.8f * alpha * nodeAlpha);
        stamp.Center(sheet.Glow, at, 6.5f * s, Paint.White, alpha * nodeAlpha);
        stamp.List.AddCircleFilled(at, 2.2f * s, Paint.Color(Paint.White, alpha * nodeAlpha));
    }

    private static void Twinkles(in Stamp stamp, StarSheet sheet, uint seed, float x, float width, float cy, float height, float s, double ms)
    {
        if (ms is < 0 or > 900) return;
        for (var i = 0u; i < 6; i++)
        {
            var part = Motion.Part(ms, i * 95, (i * 95) + 420);
            if (part is <= 0f or >= 1f) continue;
            var edge = i % 2 == 0 ? -1f : 1f;
            var at = new Vector2(
                x + (width * (0.06f + (0.72f * Noise(seed + (i * 13) + 3)))),
                cy + (edge * ((height / 2f) - (((Noise(seed + (i * 5)) * 12f) - 4f) * s))));
            stamp.Center(sheet.Star, at, (8f + (7f * Noise(seed + i + 90))) * s, Paint.White, MathF.Sin(MathF.PI * part));
        }
    }


    /// <summary>番号から決まる、0〜1 のばらつき。</summary>
    private static float Noise(uint seed)
    {
        seed = (seed ^ 61) ^ (seed >> 16);
        seed *= 9;
        seed ^= seed >> 4;
        seed *= 0x27D4EB2D;
        seed ^= seed >> 15;
        return (seed & 0xFFFF) / 65535f;
    }
}
