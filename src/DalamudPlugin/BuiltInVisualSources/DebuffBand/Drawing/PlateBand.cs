using System;
using System.Drawing;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using DebuffBand.Reading;
using Dalamud.Interface.Textures.TextureWraps;

namespace DebuffBand.Drawing;

/// <summary>「金の銘板」の寸法。拡大率 1 のときのピクセル。</summary>
internal static class PlateLayout
{
    public const float Width = 520f;
    public const float Lead = 28f;
    public const float Tail = 26f;
    public const float TimeWidth = 50f;
    public const float GaugeHeight = 9f;
    private const float Pad = 20f;

    public static int HeightOf(BandShape shape, float scale)
        => (int)MathF.Round((MathF.Max(shape.Icon, shape.TextHeight + GaugeHeight) + Pad) * scale);
}

/// <summary>
/// 「金の銘板」。銘板がすべり込んで枠に沿って光が走り、消えるときは両端の宝石が光って、すべりながら薄くなる。
/// 右の数字と、下のゲージが残り時間。
/// </summary>
internal sealed class PlateBand(IListFonts fonts, BandWords words, Func<IArtSheet, CancellationToken, Task<IDalamudTextureWrap>> upload, Action<Exception> onError) : IBandDesign
{
    /// <summary>数字の、行の上端から数えた上と下の位置。文字の大きさに対する比で、書体の画像を測ったもの。</summary>
    public const float NumberTop = 0.075f;
    public const float NumberBottom = 0.825f;

    private const float SlideIn = 130f;
    private const float SlideOut = 120f;

    private static readonly Vector3 Edge = new(0.024f, 0.027f, 0.039f);
    private static readonly Vector3 NumberEdge = new(0.15f, 0.086f, 0.024f);
    private static readonly Vector3 NumberColor = new(1f, 0.953f, 0.839f);

    private readonly ArtStore<PlateSheet> store = new(PlateArt.Paint, upload, onError);
    private (PlateSheet Sheet, IDalamudTextureWrap Texture)? art;

    public float Width => PlateLayout.Width;

    public float Space => 7f;

    public bool TimeBesideName => false;

    public bool Prepare(float scale) => (art = store.Use(scale)) is not null;

    public int HeightOf(BandShape shape, float scale) => PlateLayout.HeightOf(shape, scale);

    public float TextLeftOf(BandShape shape) => shape.TextAfter(PlateLayout.Lead);

    public void Dispose() => store.Dispose();

    public void Draw(ImDrawListPtr draw, in BandRow band, float x, float cy, float s)
    {
        if (art is not { } ready) return;
        var (shape, age, gone) = (band.Shape, band.Age, band.Gone);
        var alpha = Motion.Part(age, 0, 260) * (1f - Motion.Part(gone, 80, 360));
        if (alpha <= 0f) return;

        x += band.From * SlideIn * s * (1f - Motion.OutQuint(Motion.Part(age, 0, 520)));
        x += band.To * SlideOut * s * Motion.InCubic(Motion.Part(gone, 60, 360));
        x = MathF.Round(x);
        var height = PlateLayout.HeightOf(shape, s);
        var width = MathF.Round(band.Width);
        var y = MathF.Round(cy - (height / 2f));
        cy = y + (height / 2f);
        var images = ready.Sheet.ByShape[shape.Index];
        var stamp = new Stamp(draw, ready.Sheet, ready.Texture);

        Stretch(stamp, images.Base, images, x, y, width, Paint.White, _ => alpha, 0f);
        Stretch(stamp, images.Mask, images, x, y, width, band.Color.Main, at => alpha * Tint(at / width), 4f * s);
        Stretch(stamp, images.Frame, images, x, y, width, Paint.White, _ => alpha, 0f);

        // 付いたときと付け直されたときに、枠に沿って光が走る。
        Shine(stamp, images, x, y, width, s, band.From, alpha, Motion.Part(age, 240, 980));
        Shine(stamp, images, x, y, width, s, band.From, alpha, Motion.Part(band.Again, 0, 740));

        var flare = MathF.Max(0f, 1f - (MathF.Abs((float)age - 420f) / 260f));
        flare = MathF.Max(flare, 1f - Motion.Part(band.Again, 0, 420));
        if (gone >= 0) flare = MathF.Max(flare, 1f - Motion.Part(gone, 0, 300));
        Gem(stamp, ready.Sheet, new Vector2(x + s, cy), s, band.Color, alpha, flare);
        Gem(stamp, ready.Sheet, new Vector2(x + width - s, cy), s, band.Color, alpha, flare);

        var pop = 1f + (0.4f * (1f - Motion.OutBack(Motion.Part(age, 60, 420))));
        Paint.Icon(draw, band, new Vector2(x + MathF.Round((PlateLayout.Lead + (shape.IconWidth / 2f)) * s), cy), shape.Icon * s * pop, alpha);

        var top = cy - ((shape.TextHeight + PlateLayout.GaugeHeight) * s / 2f);
        var textX = x + (TextLeftOf(shape) * s);
        words.Draw(
            draw, band, textX + (Motion.TextSlip(band.From, 26f) * s * (1f - Motion.OutCubic(Motion.Part(age, 90, 560)))), top, s,
            alpha * Motion.Part(age, 120, 400), Edge, beside: false);
        Gauge(stamp, ready.Sheet, band, textX, top + ((shape.TextHeight + 6f) * s), x + width - ((PlateLayout.TimeWidth + PlateLayout.Tail) * s), s, alpha);
        if (band.WithTime && band.Row.DisplayRemaining is float remaining)
            Number(draw, remaining, new Vector2(x + width - ((PlateLayout.Tail + (PlateLayout.TimeWidth * 0.42f)) * s), cy), s, alpha * Motion.Part(age, 200, 460));
    }

    /// <summary>左のアイコンのあたりが濃く、右へ消えていく色。</summary>
    private static float Tint(float at) => at < 0.29f ? float.Lerp(0.46f, 0.2f, at / 0.29f) : 0.2f * MathF.Max(0f, 1f - ((at - 0.29f) / 0.43f));

    private static void Shine(in Stamp stamp, in PlateImages images, float x, float y, float width, float s, int from, float alpha, float part)
    {
        if (part is <= 0f or >= 1f) return;
        var span = 130f * s;
        var travel = (width + (span * 2f)) * Motion.InOutCubic(part);
        var at = from > 0 ? width + span - travel : travel - span;
        float Near(float point) => MathF.Max(0f, 1f - (MathF.Abs(point - at) / span));
        Stretch(stamp, images.Mask, images, x, y, width, new Vector3(1f, 0.965f, 0.863f), point => alpha * 0.2f * Near(point), 8f * s);
        Stretch(stamp, images.Shine, images, x, y, width, Paint.White, point => alpha * Near(point), 8f * s);
    }

    private static void Gem(in Stamp stamp, PlateSheet sheet, Vector2 at, float s, in BandColor color, float alpha, float flare)
    {
        stamp.Center(sheet.Glow, at, 18.4f * s, color.Main, alpha * (0.35f + (0.6f * flare)));
        stamp.Center(sheet.GemRim, at, null, Paint.White, alpha);
        stamp.Center(sheet.GemCore, at, null, Vector3.Lerp(color.Main, color.Light, 0.35f + (0.65f * flare)), alpha);
    }

    private static void Gauge(in Stamp stamp, PlateSheet sheet, in BandRow band, float left, float top, float right, float s, float alpha)
    {
        var (draw, row) = (stamp.List, band.Row);
        var (thick, line) = (4.5f * s, 1.5f * s);
        var (min, max) = (new Vector2(left, MathF.Round(top)), new Vector2(right, MathF.Round(top) + thick));
        draw.AddRectFilled(min - new Vector2(line), max + new Vector2(line), Paint.Color(new Vector3(0.031f, 0.024f, 0.02f), alpha * 0.95f), (thick / 2f) + line);
        draw.AddRect(min - new Vector2(line), max + new Vector2(line), Paint.Color(new Vector3(0.745f, 0.588f, 0.322f), alpha * 0.55f), (thick / 2f) + line, ImDrawFlags.None, MathF.Max(1f, s));

        var end = min.X + ((max.X - min.X) * band.Ratio * Motion.OutCubic(Motion.Part(band.Age, 220, 620)));
        if (end - min.X < 1f) return;
        draw.AddRectFilled(min, new Vector2(MathF.Max(end, min.X + thick), max.Y), Paint.Color(band.Color.Main, alpha), thick / 2f);
        if (end - min.X > thick)
        {
            var (clear, light) = (Paint.Color(band.Color.Light, 0f), Paint.Color(band.Color.Light, alpha * ((end - min.X) / (max.X - min.X))));
            draw.AddRectFilledMultiColor(new Vector2(min.X + (thick / 2f), min.Y), new Vector2(end - (thick / 2f), max.Y), clear, light, light, clear);
        }

        if (row.Total > 0f) stamp.Center(sheet.Glow, new Vector2(end, (min.Y + max.Y) / 2f), 9f * s, band.Color.Light, alpha * 0.8f);
    }

    /// <summary>残り時間。at は数字の中心。数字の書体に「分」や「m」はないので、そこだけ効果の書体で書く。</summary>
    private void Number(ImDrawListPtr draw, float remaining, Vector2 at, float s, float alpha)
    {
        if (alpha <= 0f) return;
        var (number, minutes) = DebuffDisplayTimer.Quantize(remaining);
        var text = number.ToString(CultureInfo.InvariantCulture);
        var color = remaining <= Paint.WarningSeconds ? Paint.Warning : NumberColor;
        float digits, unit = 0f, size;
        if (minutes)
        {
            using (fonts.Push(ListFont.Effect)) unit = ImGui.CalcTextSize(Words.MinuteUnit).X;
            at.X -= unit * 0.4f;
        }

        using (fonts.Push(ListFont.Number))
        {
            size = ImGui.GetFontSize();
            digits = ImGui.CalcTextSize(text).X;
            var y = at.Y - (size * (NumberTop + NumberBottom) / 2f);
            Paint.Text(draw, new Vector2(MathF.Round(at.X - ((digits + unit) / 2f)), MathF.Round(y)), color, text, alpha, 1.8f * s, NumberEdge);
        }

        if (!minutes) return;
        using (fonts.Push(ListFont.Effect))
        {
            var bottom = at.Y + (size * (NumberBottom - NumberTop) / 2f);
            Paint.Text(draw, new Vector2(MathF.Round(at.X - ((digits + unit) / 2f) + digits), MathF.Round(bottom - ImGui.GetFont().Ascent)), color, Words.MinuteUnit, alpha, 1.5f * s, NumberEdge);
        }
    }

    /// <summary>
    /// 銘板の画像を、左右の端の形を保ったまま width にのばして描く。
    /// alphaAt は、左の端からの距離に応じた濃さ。step が 0 より大きければ、その幅ごとに濃さを変える。
    /// </summary>
    private static void Stretch(in Stamp stamp, Rectangle from, in PlateImages images, float x, float y, float width, Vector3 color, Func<float, float> alphaAt, float step)
    {
        var (cap, margin) = (images.Cap, images.Margin);
        var (start, leftEnd, rightStart, end) = (-(float)margin, (float)cap, width - cap, width + margin);
        var at = start;
        while (at < end)
        {
            var next = step > 0f ? at + step : end;
            if (at < leftEnd) next = MathF.Min(next, leftEnd);
            else if (at < rightStart) next = MathF.Min(next, rightStart);
            next = MathF.Min(next, end);

            var alpha = alphaAt((at + next) / 2f);
            if (alpha > 0.002f)
            {
                float u0, u1;
                if (at < leftEnd) (u0, u1) = (at + margin, next + margin);
                else if (at < rightStart) u0 = u1 = margin + cap + ((from.Width - (margin * 2f) - (cap * 2f)) / 2f);
                else (u0, u1) = (from.Width - (end - at), from.Width - (end - next));
                stamp.Draw(RectangleF.FromLTRB(from.Left + u0, from.Top, from.Left + u1, from.Bottom), new Vector2(x + at, y - margin), new Vector2(x + next, y - margin + from.Height), color, alpha);
            }

            at = next;
        }
    }
}
