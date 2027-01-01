using System;
using System.Drawing;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;

namespace DebuffBand.Drawing;

/// <summary>「時の歯車」の寸法。拡大率 1 のときのピクセル。</summary>
internal static class GearLayout
{
    public const float Radius = 38f;
    public const float SmallRadius = Radius * 0.34f;
    public const float Width = 526f;

    /// <summary>左の端から、歯車の中心まで。</summary>
    public const float Center = 48f;
    public const float TextLeft = 98f;
    public const float Pad = 16f;
}

/// <summary>
/// 「時の歯車」。歯車が転がり込んで帯を引き出し、消えるときは帯をしまって転がって出ていく。
/// 歯車は1秒ごとに1目盛り回る。名前の横の数字と、アイコンを囲む輪が残り時間。
/// </summary>
internal sealed class GearBand(BandWords words, Func<IArtSheet, CancellationToken, Task<IDalamudTextureWrap>> upload, Action<Exception> onError) : IBandDesign
{
    private const float Roll = 300f;
    private const float Step = MathF.PI * 2f / GearArt.BigTeeth;

    private static readonly Vector3 Edge = new(0.024f, 0.027f, 0.039f);
    private static readonly Vector3 Shade = new(0.031f, 0.024f, 0.016f);
    private static readonly Vector3 Gold = new(0.886f, 0.761f, 0.518f);
    private static readonly Vector3 DarkGold = new(0.69f, 0.533f, 0.282f);
    private static readonly Vector3 Lamp = new(1f, 0.941f, 0.784f);
    private static readonly Vector3 Face = new(0.074f, 0.086f, 0.106f);

    private readonly ArtStore<GearSheet> store = new(GearArt.Paint, upload, onError);
    private (GearSheet Sheet, IDalamudTextureWrap Texture)? art;

    public float Width => GearLayout.Width;

    public float Space => 14f;

    public bool TimeBesideName => true;

    public bool Prepare(float scale) => (art = store.Use(scale)) is not null;

    public int HeightOf(BandShape shape, float scale) => (int)MathF.Round((MathF.Max(shape.Icon, shape.TextHeight) + GearLayout.Pad) * scale);

    public float TextLeftOf(BandShape shape) => GearLayout.TextLeft * shape.Icon / BandLayout.Icon;

    public void Dispose() => store.Dispose();

    public void Draw(ImDrawListPtr draw, in BandRow band, float x, float cy, float s)
    {
        if (art is not { } ready) return;
        var (row, age, gone) = (band.Row, band.Age, band.Gone);
        var alpha = Motion.Part(age, 0, 200) * (1f - Motion.Part(gone, 420, 620));
        if (alpha <= 0f) return;

        x = MathF.Round(x);
        cy = MathF.Round(cy);

        // 小さい形では、歯車もアイコンに合わせて小さくする。
        var g = s * band.Shape.Icon / BandLayout.Icon;
        var radius = GearLayout.Radius * g;
        var travel = band.From * Roll * s * (1f - Motion.OutCubic(Motion.Part(age, 0, 480)));
        travel += band.To * Roll * s * Motion.InCubic(Motion.Part(gone, 230, 620));

        // 転がった分だけ回る。付け直されたら、1回転して巻き直す。
        var angle = Tick(row.Total > 0f ? row.Remaining : 0f) + (travel / radius) + (MathF.PI * 2f * Motion.OutCubic(Motion.Part(band.Again, 0, 800)));
        var stamp = new Stamp(draw, ready.Sheet, ready.Texture);
        var center = new Vector2(x + (GearLayout.Center * g), cy);
        var pull = Motion.OutQuint(Motion.Part(age, 330, 760)) * (1f - Motion.InOutCubic(Motion.Part(gone, 0, 260)));
        if (pull > 0f) Panel(stamp, ready.Sheet, band, center, x + band.Width, HeightOf(band.Shape, s), radius, s, alpha, angle, pull);
        Wheel(stamp, ready.Sheet, band, center + new Vector2(travel, 0f), g, alpha, angle);

        var visible = alpha * Motion.Part(age, 460, 720) * (1f - Motion.Part(gone, 0, 140));
        var top = cy - (band.Shape.TextHeight * s / 2f);
        words.Draw(draw, band, x + (GearLayout.TextLeft * g) - (18f * s * (1f - Motion.OutCubic(Motion.Part(age, 440, 800)))), top, s, visible, Edge, beside: true);
    }

    /// <summary>1秒ごとに1目盛り。回り始めに少し行き過ぎてから落ち着く。</summary>
    private static float Tick(float remaining)
    {
        var whole = MathF.Ceiling(remaining);
        return -Step * (whole + 1f - Motion.OutBack(Math.Clamp((whole - remaining) / 0.2f, 0f, 1f)));
    }

    /// <summary>歯車から引き出される帯。center は、転がり終わったときの歯車の中心。</summary>
    private static void Panel(in Stamp stamp, GearSheet sheet, in BandRow band, Vector2 center, float end, float height, float radius, float s, float alpha, float angle, float pull)
    {
        var draw = stamp.List;
        var (left, top) = (center.X, MathF.Round(center.Y - (height / 2f)));
        var bottom = top + height;
        var tip = left + ((end - left) * pull);
        var notch = 9f * s;
        var flat = end - notch;
        draw.PushClipRect(new Vector2(left, top - (4f * s)), new Vector2(tip, bottom + (4f * s)), true);

        // 右へ薄くなる黒い面。右の端は角を落とす。
        var turn = float.Lerp(left, end, 0.62f);
        Across(draw, left, turn, top, bottom, Face, alpha * 0.93f, alpha * 0.87f);
        Across(draw, turn, flat, top, bottom, Face, alpha * 0.87f, alpha * 0.32f);
        Corner(draw, flat, end, top, bottom, notch, Face, alpha * 0.32f);
        var fade = float.Lerp(left, end, 0.55f);
        Across(draw, left, fade, top, bottom, band.Color.Main, alpha * 0.34f, alpha * 0.1f);
        Across(draw, fade, flat, top, bottom, band.Color.Main, alpha * 0.1f, 0f);

        // 奥でかみ合う、うすい歯車。
        draw.PushClipRect(new Vector2(left, top), new Vector2(flat, bottom), true);
        stamp.Turn(sheet.Big, new Vector2(end - (62f * s), center.Y + (16f * s)), 60f * s * GearArt.Half, -angle * 0.5f, Paint.White, alpha * 0.13f);
        stamp.Turn(sheet.Small, new Vector2(end - (132f * s), center.Y - (24f * s)), 30f * s * GearArt.Half, angle * GearArt.BigTeeth / GearArt.SmallTeeth, Paint.White, alpha * 0.13f);
        draw.PopClipRect();

        // 上下の金の線と、上の線に並ぶ目盛り。
        var (line, dark) = (MathF.Max(1f, MathF.Round(1.5f * s)), MathF.Max(1f, MathF.Round(s)));
        foreach (var y in new[] { top - dark, bottom - line })
        {
            draw.AddRectFilled(new Vector2(left, y - dark), new Vector2(flat, y + line + dark), Paint.Color(Shade, alpha * 0.55f));
            var (light, middle, last) = (Paint.Color(Gold, alpha * 0.95f), Paint.Color(DarkGold, alpha * 0.8f), Paint.Color(DarkGold, alpha * 0.15f));
            draw.AddRectFilledMultiColor(new Vector2(left, y), new Vector2(turn, y + line), light, middle, middle, light);
            draw.AddRectFilledMultiColor(new Vector2(turn, y), new Vector2(flat, y + line), middle, last, last, middle);
        }

        var first = left + radius + (12f * s);
        for (var i = 0; i < 14; i++)
        {
            var at = MathF.Round(first + (i * 11f * s));
            if (at + dark > flat) break;
            draw.AddRectFilled(new Vector2(at, top + line), new Vector2(at + dark, top + line + ((i % 5 == 0 ? 6f : 3f) * s)), Paint.Color(Gold, alpha * 0.5f));
        }

        // 引き出される先と、付け直されたときに走る光。
        if (pull < 0.995f) Across(draw, tip - (70f * s), tip, top, bottom, Lamp, 0f, alpha * 0.75f);
        var again = Motion.Part(band.Again, 60, 760);
        if (again is > 0f and < 1f)
        {
            var at = left + ((end - left + (90f * s)) * Motion.OutCubic(again));
            var strength = alpha * 0.5f * (1f - again);
            Across(draw, at - (90f * s), at, top, bottom, Lamp, 0f, strength);
            Across(draw, at, at + (36f * s), top, bottom, Lamp, strength, 0f);
        }

        draw.PopClipRect();
    }

    /// <summary>歯車と、その中のアイコン、残り時間の輪。</summary>
    private static void Wheel(in Stamp stamp, GearSheet sheet, in BandRow band, Vector2 center, float s, float alpha, float angle)
    {
        var (draw, row) = (stamp.List, band.Row);
        var radius = GearLayout.Radius * s;
        var small = center + (new Vector2(-0.93f, 0.74f) * radius);
        stamp.Turn(sheet.Small, small, GearLayout.SmallRadius * s * GearArt.Half, (-angle * GearArt.BigTeeth / GearArt.SmallTeeth) + 0.1f, Paint.White, alpha);
        draw.AddCircleFilled(small, radius * 0.13f, Paint.Color(new Vector3(0.082f, 0.067f, 0.047f), alpha));
        draw.AddCircle(small, radius * 0.13f, Paint.Color(new Vector3(0.851f, 0.722f, 0.451f), alpha), 0, MathF.Max(1f, 1.2f * s));

        draw.AddCircleFilled(center, radius * 0.75f, Paint.Color(new Vector3(0.09f, 0.102f, 0.125f), alpha), 48);
        draw.AddCircleFilled(center, radius * 0.75f, Paint.Color(band.Color.Main, alpha * 0.22f), 48);
        stamp.Turn(sheet.Big, center, radius * GearArt.Half, angle, Paint.White, alpha);

        // 輪は真上から右回り。時間の決まっていないデバフは、輪を閉じたままにする。
        var ring = radius * 0.7f;
        draw.AddCircle(center, ring, Paint.Color(new Vector3(0.024f, 0.024f, 0.031f), alpha * 0.85f), 48, 4.6f * s);
        var turn = MathF.PI * 2f * band.Ratio * Motion.OutCubic(Motion.Part(band.Age, 380, 760));
        if (turn > 0.02f)
        {
            draw.PathClear();
            draw.PathArcTo(center, ring, -MathF.PI / 2f, turn - (MathF.PI / 2f), 48);
            draw.PathStroke(Paint.Color(band.Color.Main, alpha), ImDrawFlags.None, 3.1f * s);
            var (sin, cos) = MathF.SinCos(turn);
            if (row.Total > 0f) stamp.Center(sheet.Glow, center + (new Vector2(sin, -cos) * ring), 9f * s, band.Color.Light, alpha * 0.95f);
        }

        Paint.Icon(draw, band, center, 41f * s, alpha);
    }

    /// <summary>左右で濃さの変わる四角。</summary>
    private static void Across(ImDrawListPtr draw, float left, float right, float top, float bottom, Vector3 color, float from, float to)
    {
        var (a, b) = (Paint.Color(color, from), Paint.Color(color, to));
        draw.AddRectFilledMultiColor(new Vector2(left, top), new Vector2(right, bottom), a, b, b, a);
    }

    /// <summary>角を落とした右の端。となりの面とのつなぎ目が見えないよう、1ピクセルずつの帯で描く。</summary>
    private static void Corner(ImDrawListPtr draw, float left, float right, float top, float bottom, float notch, Vector3 color, float alpha)
    {
        for (var at = left; at < right; at += 1f)
        {
            var cut = notch * (at - left) / (right - left);
            draw.AddRectFilled(new Vector2(at, top + cut), new Vector2(MathF.Min(right, at + 1f), bottom - cut), Paint.Color(color, alpha));
        }
    }
}
