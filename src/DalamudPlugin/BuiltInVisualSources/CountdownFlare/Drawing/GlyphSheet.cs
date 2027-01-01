using System;
using System.Numerics;

namespace CountdownFlare.Drawing;

/// <summary>1文字に重ねる画像の種類。番号は、画像の並びにそのまま使う。</summary>
internal enum Coat
{
    /// <summary>まわりの光。</summary>
    Glow,

    /// <summary>数字の本体。平らな白か金属かは、演出で決まる。</summary>
    Body,

    /// <summary>白く光った形。</summary>
    White,

    /// <summary>描くときに色を付ける、平らな形。使う演出のときだけ作る。</summary>
    Plain,
}

/// <summary>画像の中の1枚。Offset と Size は、文字の大きさに対する比。Offset は、文字の原点から見た左上の位置。</summary>
internal readonly record struct Sprite(Vector2 Offset, Vector2 Size, Vector2 UvMin, Vector2 UvMax);

/// <summary>何の画像か。Em は、大きい文字を何ピクセルで作るか。</summary>
internal readonly record struct SheetOrder(CountLook Look, NumberFace Face, CountColor Color, int Em);

/// <summary>使う文字と光を1枚に並べた画像。Rgba のアルファは乗算しない。Numerals は時計盤の、Broken は打ち込みのときだけ中身がある。</summary>
internal sealed record GlyphSheet(SheetOrder Order, int Width, int Height, byte[] Rgba, Sprite[] Sprites, GlyphWidth[] Widths, Sprite Blob, Sprite Beam, Sprite[] Numerals, BrokenWord? Broken)
{
    public static readonly int CoatCount = Enum.GetValues<Coat>().Length;

    /// <summary>小数に使う小さい文字の、大きい文字に対する大きさ。</summary>
    public const float SmallScale = 0.5f;

    /// <summary>small は、小数に使う小さい画像。</summary>
    public Sprite Get(int glyph, Coat coat, bool small) => Sprites[IndexOf(glyph, coat, small)];

    public static int IndexOf(int glyph, Coat coat, bool small) => (((glyph * CoatCount) + (int)coat) * 2) + (small ? 1 : 0);

    public static int CountOf(int glyphs) => glyphs * CoatCount * 2;
}
