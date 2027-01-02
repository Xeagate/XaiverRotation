using System;
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using DebuffBand.Reading;

namespace DebuffBand.Drawing;

/// <summary>名前、スタック数、効果の文字。どのデザインでも同じ並びで書く。</summary>
internal sealed class BandWords(IListFonts fonts)
{
    private static readonly Vector3 EffectColor = new(0.905f, 0.918f, 0.94f);

    /// <summary>「ほか2件」の後ろには帯がないので、濃い縁取りにする。</summary>
    private static readonly Vector3 MoreEdge = new(0.01f, 0.013f, 0.02f);

    /// <summary>
    /// top は文字のかたまりの上の端。beside なら、名前のあとに残り時間も書く。
    /// </summary>
    public void Draw(ImDrawListPtr draw, in BandRow band, float x, float top, float s, float alpha, Vector3 edge, bool beside)
    {
        if (alpha <= 0f) return;
        x = MathF.Round(x);
        using (fonts.Push(ListFont.Name))
        {
            var ascent = ImGui.GetFont().Ascent;
            var y = MathF.Round(top + (23.5f * s) - ascent);
            var (width, shrink) = Fit(band.Info.Name, s);
            Paint.Text(draw, new Vector2(x, y + (ascent * (1f - shrink))), Paint.White, band.Info.Name, alpha, 1.6f * s, edge, ImGui.GetFontSize() * shrink);
            var next = x + width;
            if (band.Row.Stacks > 0)
            {
                // スタックが増えたら、少し大きくなってから戻る。
                var grow = 1f + (0.55f * (1f - Motion.OutBack(Motion.Part(band.Bumped, 0, 360))));
                var text = string.Create(CultureInfo.InvariantCulture, $"×{band.Row.Stacks}");
                var size = ImGui.GetFontSize() * 0.8f;
                Paint.Text(draw, new Vector2(next + (7f * s), y + ascent - (ascent * 0.8f * grow)), band.Color.Light, text, alpha, 1.5f * s, edge, size * grow);
                next += (7f * s) + (ImGui.CalcTextSize(text).X * 0.8f);
            }

            if (beside && band.WithTime && band.Row.DisplayRemaining is float remaining)
            {
                var color = remaining <= Paint.WarningSeconds ? Paint.Warning : Paint.White;
                Paint.Text(draw, new Vector2(MathF.Round(next + (15f * s)), y), color, TimeText(remaining), alpha, 1.6f * s, edge);
            }
        }

        using (fonts.Push(ListFont.Effect))
        {
            for (var i = 0; i < band.Lines.Length; i++)
            {
                var y = MathF.Round(top + ((BandLayout.NameHeight + (i * BandLayout.LineHeight) + 15.5f) * s) - ImGui.GetFont().Ascent);
                Paint.Text(draw, new Vector2(x, y), EffectColor, band.Lines[i], alpha, 1.3f * s, edge);
            }
        }
    }

    /// <summary>「ほか2件」。x は左の端で、centered なら真ん中。y は行の上下の中心。</summary>
    public void DrawMore(ImDrawListPtr draw, int count, float x, float y, bool centered, float s, float alpha)
    {
        using (fonts.Push(ListFont.Effect))
        {
            var text = Words.More(count);
            var size = ImGui.CalcTextSize(text);
            if (centered) x -= size.X / 2f;
            Paint.Text(draw, new Vector2(MathF.Round(x), MathF.Round(y - (size.Y / 2f))), EffectColor, text, alpha, 1.6f * s, MoreEdge);
        }
    }

    /// <summary>名前の行の長さ。数字は、減っていっても変わらないように、決まった桁数で数える。</summary>
    public float NameWidthOf(in BandRow band, float s, bool withTime)
    {
        using (fonts.Push(ListFont.Name))
        {
            var (width, _) = Fit(band.Info.Name, s);
            if (band.Row.Stacks > 0) width += (7f * s) + (ImGui.CalcTextSize(band.Info.MaxStacks >= 10 ? "×00" : "×0").X * 0.8f);
            if (withTime) width += (15f * s) + ImGui.CalcTextSize(band.Row.Total >= 60f ? "00" + Words.MinuteUnit : "00").X;
            return width;
        }
    }

    /// <summary>今の書体での名前の幅と、収めるための文字の縮め方。1 ならそのまま。長い名前はフランス語とドイツ語にある。</summary>
    private static (float Width, float Shrink) Fit(string name, float s)
    {
        var (width, most) = (ImGui.CalcTextSize(name).X, BandLayout.NameWidth * s);
        return width > most ? (most, most / width) : (width, 1f);
    }

    public static string TimeText(float seconds)
    {
        var (number, minutes) = DebuffDisplayTimer.Quantize(seconds);
        return minutes
            ? string.Create(CultureInfo.InvariantCulture, $"{number}{Words.MinuteUnit}")
            : number.ToString(CultureInfo.InvariantCulture);
    }
}
