using System;
using System.Collections.Generic;

namespace CountdownFlare.Drawing;

/// <summary>整数と小数を並べたもの。長さは文字の大きさに対する比で、全体の左右の中央が原点。IntegerX は、整数の部分の中央。</summary>
internal sealed class NumberLine
{
    /// <summary>整数の文字。位置は、整数の部分の中央から測る。</summary>
    public List<Glyph> Integers { get; } = [];

    /// <summary>小数の文字。位置は、全体の中央から測る。</summary>
    public List<Glyph> Decimals { get; } = [];

    /// <summary>整数と小数をまとめたもの。位置は、全体の中央から測る。</summary>
    public List<Glyph> All { get; } = [];

    public float IntegerX { get; private set; }

    public float Width { get; private set; }

    /// <summary>小数は1文字ごとの幅を決めて、数字が変わっても揺れないようにする。</summary>
    public void Set(GlyphWidth[] widths, string integers, string decimals)
    {
        const float gap = 0.05f;
        const float small = GlyphSheet.SmallScale;
        Decimals.Clear();
        All.Clear();
        var whole = Typesetter.Arrange(widths, integers, 0f, Integers);
        (IntegerX, Width) = (0f, whole);
        if (decimals.Length > 0)
        {
            var cell = Typesetter.DigitCell(widths) * small;
            var dot = widths[Outlines.Characters.IndexOf('.')].Advance * small;
            Width = whole + gap + dot + (cell * (decimals.Length - 1));
            IntegerX = (whole - Width) / 2f;
            var x = IntegerX + (whole / 2f) + gap;
            foreach (var c in decimals)
            {
                var index = Outlines.Characters.IndexOf(c);
                var width = widths[index];
                var room = c == '.' ? dot : cell;
                Decimals.Add(new Glyph(index, x + ((room - ((width.Left + width.Right) * small)) / 2f) + (width.Left * small), true));
                x += room;
            }
        }

        foreach (var glyph in Integers) All.Add(glyph with { X = glyph.X + IntegerX });
        All.AddRange(Decimals);
    }
}

internal static class Typesetter
{
    /// <summary>文字を並べ、見えている部分の左右の中央を原点にする。返すのは、見えている部分の幅。track は、文字の間に足す長さ。</summary>
    public static float Arrange(GlyphWidth[] widths, string text, float track, List<Glyph> into)
    {
        into.Clear();
        if (text.Length == 0) return 0f;
        var x = 0f;
        foreach (var c in text)
        {
            var index = Outlines.Characters.IndexOf(c);
            into.Add(new Glyph(index, x, false));
            x += widths[index].Advance + track;
        }

        var left = into[0].X - widths[into[0].Index].Left;
        var right = into[^1].X + widths[into[^1].Index].Right;
        for (var i = 0; i < into.Count; i++) into[i] = into[i] with { X = into[i].X - ((left + right) / 2f) };
        return right - left;
    }

    /// <summary>いちばん幅の広い数字の幅。</summary>
    public static float DigitCell(GlyphWidth[] widths)
    {
        var widest = 0f;
        for (var i = 0; i < 10; i++) widest = Math.Max(widest, widths[i].Advance);
        return widest;
    }
}