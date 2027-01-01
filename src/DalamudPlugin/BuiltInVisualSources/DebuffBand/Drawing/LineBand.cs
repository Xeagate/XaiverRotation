using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;

namespace DebuffBand.Drawing;

/// <summary>
/// 「シンプル」。飾りの少ない帯。すべり込むと上下を細い光の線が縁取り、消えるときはすべりながら薄くなる。
/// 名前の横の数字と、下の線の光る先端が残り時間。
/// </summary>
internal sealed class LineBand(BandWords words, Func<IArtSheet, CancellationToken, Task<IDalamudTextureWrap>> upload, Action<Exception> onError) : IBandDesign
{
    private const float BandWidth = 506f;
    private const float Lead = 16f;
    private const float Pad = 16f;
    private const float Slide = 110f;

    /// <summary>帯の左に付ける、薄く消えていく部分。</summary>
    private const float Before = 26f;

    /// <summary>ゲージの右の端から、帯の右の端まで。</summary>
    private const float After = 34f;

    private static readonly Vector3 Edge = new(0.024f, 0.027f, 0.039f);
    private static readonly Vector3 Night = new(0.043f, 0.051f, 0.071f);
    private static readonly Vector3 Groove = new(0.02f, 0.027f, 0.043f);

    // 左の端を 0、右の端を 1 とした位置と、そこの濃さ。
    private static readonly (float At, float Alpha)[] BandFade = [(0f, 0f), (0.07f, 0.8f), (0.14f, 1f), (0.55f, 0.92f), (0.78f, 0.7f), (1f, 0f)];
    private static readonly (float At, float Alpha)[] ThreadFade = [(0f, 0f), (0.12f, 1f), (0.5f, 0.7f), (1f, 0f)];
    private static readonly (float At, float Alpha)[] GrooveFade = [(0f, 0f), (0.05f, 1f), (0.85f, 0.84f), (1f, 0f)];
    private static readonly (float At, float Alpha)[] TailFade = [(0f, 0f), (1f, 1f)];
    private static readonly (float At, float Alpha)[] EndlessFade = [(0f, 1f), (0.6f, 0.8f), (1f, 0f)];

    // 丸い光は「星の光」と同じ画像を使う。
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
        var (shape, age, gone) = (band.Shape, band.Age, band.Gone);
        var alpha = Motion.Part(age, 0, 260) * (1f - Motion.Part(gone, 40, 340));
        if (alpha <= 0f) return;

        x += band.From * Slide * s * (1f - Motion.OutQuint(Motion.Part(age, 0, 520)));
        x += band.To * Slide * s * Motion.InCubic(Motion.Part(gone, 40, 360));
        x = MathF.Round(x);
        var height = HeightOf(shape, s);
        var top = MathF.Round(cy - (height / 2f));
        var bottom = top + height;
        cy = top + (height / 2f);
        var iconAt = new Vector2(x + ((Lead + (shape.IconWidth / 2f)) * s), cy);
        var stamp = new Stamp(draw, ready.Sheet, ready.Texture);

        var (left, right) = (x - (Before * s), x + band.Width);
        Paint.Fade(draw, left, right - left, top, bottom, BandFade, Night, 0.86f * alpha);
        Paint.Fade(draw, left, right - left, top, bottom, BandFade, band.Color.Main, 0.13f * alpha);
        draw.PushClipRect(new Vector2(left, top), new Vector2(right, bottom), true);
        stamp.Center(ready.Sheet.Glow, iconAt, 60f * s, band.Color.Main, 0.5f * alpha);
        draw.PopClipRect();

        // 上下の線は、付いたときに、アイコンの側から右へのびる。
        var grow = Motion.OutCubic(Motion.Part(age, 120, 640));
        Threads(stamp, ready.Sheet, band.Color.Light, left + (8f * s), right, top, bottom, s, alpha, grow);
        Gauge(stamp, ready.Sheet, band, x + (Lead * s), right - (After * s), bottom, s, alpha, grow);

        // 付け直されたときは、上の線をもう一度光が走る。
        var again = Motion.Part(band.Again, 0, 620);
        if (again is > 0f and < 1f) Runner(stamp, ready.Sheet, band.Color.Light, left + (8f * s), right, top, s, alpha * (1f - (again * again)), Motion.OutCubic(again));

        var pop = 1f + (0.28f * (1f - Motion.OutCubic(Motion.Part(age, 60, 420))));
        Paint.Icon(draw, band, iconAt, shape.Icon * s * pop, alpha);
        var textTop = cy - (shape.TextHeight * s / 2f);
        words.Draw(draw, band, x + (TextLeftOf(shape) * s) + (Motion.TextSlip(band.From, 24f) * s * (1f - Motion.OutCubic(Motion.Part(age, 90, 560)))), textTop, s, alpha, Edge, beside: true);
    }

    private static void Threads(in Stamp stamp, StarSheet sheet, Vector3 light, float left, float right, float top, float bottom, float s, float alpha, float grow)
    {
        if (grow <= 0f) return;
        var draw = stamp.List;
        var thin = MathF.Max(1f, MathF.Round(s));
        var end = left + ((right - left) * grow);
        draw.PushClipRect(new Vector2(left, top), new Vector2(end, bottom), true);
        Paint.Fade(draw, left, right - left, top, top + thin, ThreadFade, light, 0.62f * alpha);
        Paint.Fade(draw, left, right - left, bottom - thin, bottom, ThreadFade, light, 0.26f * alpha);
        draw.PopClipRect();
        if (grow < 1f) stamp.Center(sheet.Glow, new Vector2(end, top + (thin / 2f)), 16f * s, light, 0.9f * alpha * (1f - grow));
    }

    /// <summary>線の上を走る光。part は、左の端を 0、右の端を 1 とした位置。</summary>
    private static void Runner(in Stamp stamp, StarSheet sheet, Vector3 light, float left, float right, float y, float s, float alpha, float part)
    {
        var thin = MathF.Max(1f, MathF.Round(s));
        var at = left + ((right - left) * part);
        var tail = MathF.Min(150f * s, at - left);
        if (tail > 1f) Paint.Fade(stamp.List, at - tail, tail, y, y + thin, TailFade, Paint.White, alpha);
        stamp.Center(sheet.Glow, new Vector2(at, y + (thin / 2f)), 14f * s, light, 0.9f * alpha);
    }

    /// <summary>下の線。明るいところの長さが残り時間。明るい景色でも見えるよう、暗い溝の上に描く。</summary>
    private static void Gauge(in Stamp stamp, StarSheet sheet, in BandRow band, float left, float right, float y, float s, float alpha, float grow)
    {
        var draw = stamp.List;
        var (thin, around) = (MathF.Max(1f, MathF.Round(s)), MathF.Max(1f, MathF.Round(1.4f * s)));
        Paint.Fade(draw, left, right - left + (20f * s), y - thin - around, y + thin + around, GrooveFade, Groove, 0.72f * alpha);

        // 時間の決まっていないデバフは、端まで光ったままで、光る先端は付かない。
        if (band.Row.Total <= 0f)
        {
            if (grow > 0f) Paint.Fade(draw, left, (right - left) * grow, y - thin, y + thin, EndlessFade, band.Color.Light, 0.8f * alpha);
            return;
        }

        var length = (right - left) * band.Ratio * grow;
        if (length < 1f) return;
        var (dim, bright) = (Paint.Color(band.Color.Main, 0.75f * alpha), Paint.Color(band.Color.Light, alpha));
        draw.AddRectFilledMultiColor(new Vector2(left, y - thin), new Vector2(left + length, y + thin), dim, bright, bright, dim);
        var tip = new Vector2(left + length, y);
        stamp.Center(sheet.Glow, tip, 10f * s, band.Color.Light, 0.85f * alpha);
        draw.AddCircleFilled(tip, 1.8f * s, Paint.Color(Paint.White, alpha));
    }
}
