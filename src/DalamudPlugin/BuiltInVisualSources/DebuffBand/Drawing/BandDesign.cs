using System;
using System.Drawing;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;
using DebuffBand.Reading;

namespace DebuffBand.Drawing;

/// <summary>帯のデザイン。番号は設定に保存されるので、変えない。</summary>
public enum BandDesign
{
    Plate = 0,
    Star = 1,
    Gear = 2,
    Line = 3,
}

/// <summary>どのデザインでも同じ寸法。拡大率 1 のときのピクセル。</summary>
internal static class BandLayout
{
    public const int MaxLines = 3;
    public const float EffectWidth = 360f;

    /// <summary>名前がこれより長ければ、文字を小さくして収める。日本語と英語の名前は、どれもこれより短い。</summary>
    public const float NameWidth = 345f;

    public const float Icon = 50f;
    public const float IconWidth = Icon * 0.75f;

    /// <summary>効果を出さないときの、小さいアイコン。</summary>
    public const float SmallIcon = 38f;
    public const float NameHeight = 28f;
    public const float LineHeight = 20f;
}

/// <summary>行の形。効果の行数と、効果を出さない小さい形か。</summary>
internal readonly record struct BandShape(int Lines, bool Small)
{
    /// <summary>ありうる形のすべて。<see cref="Index"/> の順。</summary>
    public static readonly BandShape[] All = [new(0, false), new(1, false), new(2, false), new(3, false), new(0, true)];

    public int Index => Small ? BandLayout.MaxLines + 1 : Lines;

    public float Icon => Small ? BandLayout.SmallIcon : BandLayout.Icon;

    public float IconWidth => Icon * 0.75f;

    /// <summary>左の端からアイコンまでが lead のときの、文字の始まり。</summary>
    public float TextAfter(float lead) => lead + IconWidth + 12f;

    /// <summary>名前と効果を合わせた高さ。</summary>
    public float TextHeight => BandLayout.NameHeight + (Lines * BandLayout.LineHeight);
}

/// <summary>描く行1つ分の材料。</summary>
internal readonly record struct BandRow(DebuffRow Row, DebuffInfo Info, string[] Lines, BandColor Color, IDalamudTextureWrap? Icon)
{
    public BandShape Shape { get; init; }

    /// <summary>帯の幅。画面のピクセル。</summary>
    public float Width { get; init; }

    /// <summary>入ってくる側。右なら 1、左なら -1。</summary>
    public int From { get; init; }

    /// <summary>出ていく側。右なら 1、左なら -1。</summary>
    public int To { get; init; }

    /// <summary>残り時間の数字を出すか。</summary>
    public bool WithTime { get; init; }

    // 動きの経過時間。動きの速さを掛けたミリ秒。

    /// <summary>入り始めてから。</summary>
    public double Age { get; init; }

    /// <summary>出始めてから。まだなら -1。</summary>
    public double Gone { get; init; }

    /// <summary>付け直されてから。</summary>
    public double Again { get; init; }

    /// <summary>スタック数が変わってから。</summary>
    public double Bumped { get; init; }

    /// <summary>ゲージの長さ。0〜1。</summary>
    public float Ratio => Row.RatioAfter(Again);
}

/// <summary>1つのデザイン。行の並びと場所の開け閉めは <see cref="BandList"/> が受け持つ。</summary>
internal interface IBandDesign : IDisposable
{
    /// <summary>一覧の幅。拡大率 1 のとき。</summary>
    float Width { get; }

    /// <summary>行と行の間。拡大率 1 のとき。</summary>
    float Space { get; }

    /// <summary>残り時間の数字を、名前の横に出すデザインか。</summary>
    bool TimeBesideName { get; }

    /// <summary>飾りの画像を用意する。使えるようになったら true。毎フレーム呼ぶ。</summary>
    bool Prepare(float scale);

    /// <summary>行の高さ。画像と文字がにじまないよう、整数にする。</summary>
    int HeightOf(BandShape shape, float scale);

    /// <summary>帯の左の端から、文字の始まりまで。拡大率 1 のとき。</summary>
    float TextLeftOf(BandShape shape);

    /// <summary>x は左の端、cy は行の上下の中心。</summary>
    void Draw(ImDrawListPtr draw, in BandRow band, float x, float cy, float s);
}

/// <summary>1枚に並べた飾りの画像から、切り出して描く。</summary>
internal readonly struct Stamp(ImDrawListPtr list, IArtSheet sheet, IDalamudTextureWrap art)
{
    private readonly ImTextureID picture = art.Handle;

    public ImDrawListPtr List => list;

    /// <summary>at を中心に描く。half を省くと、作ったときの大きさのまま描く。</summary>
    public void Center(Rectangle from, Vector2 at, float? half, Vector3 color, float alpha)
    {
        if (alpha <= 0f) return;
        var size = half is { } h ? new Vector2(h) : new Vector2(from.Width, from.Height) / 2f;
        Draw(from, at - size, at + size, color, alpha);
    }

    public void Draw(RectangleF from, Vector2 min, Vector2 max, Vector3 color, float alpha)
        => list.AddImage(picture, min, max, Uv(from.Left, from.Top), Uv(from.Right, from.Bottom), Paint.Color(color, alpha));

    /// <summary>at を中心に、angle だけ右へ回して描く。half は画像の半分の大きさ。</summary>
    public void Turn(Rectangle from, Vector2 at, float half, float angle, Vector3 color, float alpha)
    {
        if (alpha <= 0f) return;
        var (sin, cos) = MathF.SinCos(angle);
        var (across, down) = (new Vector2(cos, sin) * half, new Vector2(-sin, cos) * half);
        list.AddImageQuad(
            picture, at - across - down, at + across - down, at + across + down, at - across + down,
            Uv(from.Left, from.Top), Uv(from.Right, from.Top), Uv(from.Right, from.Bottom), Uv(from.Left, from.Bottom), Paint.Color(color, alpha));
    }

    private Vector2 Uv(float px, float py) => new(px / sheet.Width, py / sheet.Height);
}

/// <summary>色と、暗い縁取りの付いた文字。</summary>
internal static class Paint
{
    public static readonly Vector3 White = Vector3.One;

    /// <summary>残りが少ないときの数字の色。</summary>
    public static readonly Vector3 Warning = new(1f, 0.831f, 0.361f);

    /// <summary>この秒数以下になったら、数字の色を変える。</summary>
    public const float WarningSeconds = 5f;

    public static uint Color(Vector3 rgb, float alpha) => ImGui.ColorConvertFloat4ToU32(new Vector4(rgb, Math.Clamp(alpha, 0f, 1f)));

    /// <summary>今の書体で書く。</summary>
    public static void Text(ImDrawListPtr draw, Vector2 at, Vector3 color, string text, float alpha, float radius, Vector3 edge, float? size = null)
    {
        var font = ImGui.GetFont();
        var px = size ?? ImGui.GetFontSize();
        var dark = Color(edge, alpha * 0.42f);
        for (var i = 0; i < 8; i++)
        {
            var (sin, cos) = MathF.SinCos(i * MathF.PI / 4f);
            draw.AddText(font, px, at + (new Vector2(cos, sin) * radius), dark, text);
        }

        draw.AddText(font, px, at, Color(color, alpha), text);
    }

    /// <summary>左右の位置で濃さの変わる四角。stops は、左の端を 0、右の端を 1 とした位置と、そこの濃さ。</summary>
    public static void Fade(ImDrawListPtr draw, float left, float width, float top, float bottom, (float At, float Alpha)[] stops, Vector3 color, float alpha)
    {
        for (var i = 1; i < stops.Length; i++)
        {
            var (a, b) = (Color(color, stops[i - 1].Alpha * alpha), Color(color, stops[i].Alpha * alpha));
            draw.AddRectFilledMultiColor(new Vector2(left + (width * stops[i - 1].At), top), new Vector2(left + (width * stops[i].At), bottom), a, b, b, a);
        }
    }

    public static void Icon(ImDrawListPtr draw, in BandRow band, Vector2 center, float height, float alpha)
    {
        if (band.Icon is not { } icon || alpha <= 0f) return;
        center = new Vector2(MathF.Round(center.X), MathF.Round(center.Y));
        var half = new Vector2(height * 0.75f, height) / 2f;
        draw.AddImage(icon.Handle, center - half, center + half, Vector2.Zero, Vector2.One, Color(White, alpha));
    }
}
