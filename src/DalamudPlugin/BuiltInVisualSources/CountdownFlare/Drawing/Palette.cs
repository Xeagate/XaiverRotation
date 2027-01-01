using System;

namespace CountdownFlare.Drawing;

/// <summary>色の選択。番号は設定に保存されるので、変えない。</summary>
public enum CountColor
{
    /// <summary>演出ごとに決めた色。</summary>
    Auto = 0,
    Sky = 1,
    Violet = 2,
    Gold = 3,
    Blue = 4,
    Red = 5,
    Silver = 6,
}

/// <summary>0xRRGGBB の色。</summary>
internal readonly record struct Rgb(byte R, byte G, byte B)
{
    public static readonly Rgb White = new(255, 255, 255);
    public static readonly Rgb Black = new(0, 0, 0);

    public static Rgb From(uint hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);

    public static Rgb Mix(Rgb a, Rgb b, float p) => new(Blend(a.R, b.R, p), Blend(a.G, b.G, p), Blend(a.B, b.B, p));

    private static byte Blend(byte a, byte b, float p) => (byte)MathF.Round(a + ((b - a) * Math.Clamp(p, 0f, 1f)));

    /// <summary>ImGui の色(下の桁から R, G, B, A)。</summary>
    public uint Pack(float alpha) => R | ((uint)G << 8) | ((uint)B << 16) | ((uint)MathF.Round(Math.Clamp(alpha, 0f, 1f) * 255f) << 24);
}

/// <summary>
/// 1つの色の組。Edge は字のふち、Glow は光、Main は線、Pale は明るい線と数字の下のほう、Deep は暗い面、Accent は差し色。
/// Metal は、金属の質感の数字の濃淡を上から並べたもの。
/// </summary>
internal sealed record Palette(Rgb[] Metal, Rgb Edge, Rgb Glow, Rgb Main, Rgb Pale, Rgb Deep, Rgb Accent)
{
    private static readonly Rgb[] BlueMetal = Colors(0xFFFFFF, 0xD8F2FF, 0x86CAF6, 0x2F6DBD, 0xA2DEFF, 0xF4FCFF);
    private static readonly Rgb[] SilverMetal = Colors(0xFFFFFF, 0xF3F6FB, 0xCCD5E3, 0x8F9CB3, 0xE6ECF5, 0xFFFFFF);

    private static readonly Palette Sky = new(BlueMetal, C(0x03131D), C(0x12B0FF), C(0x5FE0FF), C(0xE8FBFF), C(0x062B45), C(0xFF4FA0));
    private static readonly Palette Violet = new(SilverMetal, C(0x0E0522), C(0x6D3CFF), C(0xB698FF), C(0xF3EDFF), C(0x22104F), C(0x35E6FF));
    private static readonly Palette Gold = new(Colors(0xFFFDF2, 0xFFE7A3, 0xE0A23C, 0x8F5512, 0xEDBD5A, 0xFFF2C6), C(0x2A1604), C(0xFF9A28), C(0xFFCF6B), C(0xFFF1C9), C(0x5A3508), C(0xFF5A3C));
    private static readonly Palette Blue = new(BlueMetal, C(0x061A35), C(0x2B96FF), C(0x7FCBFF), C(0xE2F6FF), C(0x0D3466), C(0xFF5FB0));
    private static readonly Palette Red = new(Colors(0xFFF8F4, 0xFFCDBC, 0xFF6D55, 0xB2141F, 0xFF917A, 0xFFE6DA), C(0x2C0407), C(0xFF2838), C(0xFF7A66), C(0xFFE0D6), C(0x5E0A12), C(0xFFB13C));
    private static readonly Palette Silver = new(SilverMetal, C(0x0F141E), C(0xA9C3F2), C(0xDBE5F6), C(0xFFFFFF), C(0x3A465C), C(0x5FD0FF));

    public static Palette Of(CountColor color) => color switch
    {
        CountColor.Sky => Sky,
        CountColor.Violet => Violet,
        CountColor.Gold => Gold,
        CountColor.Blue => Blue,
        CountColor.Red => Red,
        _ => Silver,
    };

    private static Rgb C(uint hex) => Rgb.From(hex);

    private static Rgb[] Colors(params uint[] hex) => Array.ConvertAll(hex, Rgb.From);
}