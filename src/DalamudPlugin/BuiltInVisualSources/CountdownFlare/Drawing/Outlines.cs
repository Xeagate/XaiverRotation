using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;

namespace CountdownFlare.Drawing;

/// <summary>数字の書体。番号は設定に保存されるので、変えない。</summary>
public enum NumberFace
{
    /// <summary>演出ごとに決めた書体。</summary>
    Auto = 0,

    /// <summary>石碑(Cinzel Black)。</summary>
    Stone = 1,

    /// <summary>魔導書(New Rocker)。</summary>
    Grimoire = 2,

    /// <summary>角ばった文字(Zen Dots)。</summary>
    Angular = 3,

    /// <summary>丸文字(Maru Damage)。</summary>
    Round = 4,

    /// <summary>ドット(Press Start 2P)。</summary>
    Dot = 5,
}

/// <summary>1文字の幅。文字の大きさに対する比。Left と Right は、文字の原点から、字の左右の端までの長さ。</summary>
internal readonly record struct GlyphWidth(float Advance, float Left, float Right);

/// <summary>
/// 書体から取り出した、使う文字すべての輪郭。文字の大きさは 1 で、「0」の高さが、どの書体でもほぼ <see cref="Cap"/> にそろう。
/// 原点は、文字の左の原点と、「0」の下の端。
/// </summary>
internal sealed class Outlines : IDisposable
{
    /// <summary>使う文字。並びは、画像の番号にそのまま使う。</summary>
    public const string Characters = "0123456789.STAR!";

    /// <summary>「0」の高さ。文字の大きさに対する比。</summary>
    public const float Cap = 0.72f;

    /// <summary>時計盤の文字。いちばん上から時計回り。</summary>
    public static readonly string[] Numerals = ["XII", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI"];

    private const float Unit = 1000f;

    private Outlines(NumberFace face) => Face = face;

    public NumberFace Face { get; }

    public GraphicsPath[] Paths { get; } = new GraphicsPath[Characters.Length];

    public GlyphWidth[] Widths { get; } = new GlyphWidth[Characters.Length];

    public LineJoin[] Joins { get; } = new LineJoin[Characters.Length];

    public static Outlines Load(string folder, NumberFace face)
    {
        var made = new Outlines(face);
        try
        {
            // 丸文字の書体には「START」の文字がないので、合わせて作った形を使う。
            made.Fill(folder, face, c => face != NumberFace.Round || c is not (>= 'A' and <= 'Z'));
            if (face == NumberFace.Round) made.FillLetters();
            return made;
        }
        catch
        {
            made.Dispose();
            throw;
        }
    }

    /// <summary>時計盤のローマ数字の輪郭。書体は石碑。文字の大きさは書体の決めた 1 で、原点は字送りの中央と、字の高さのほぼ中央。</summary>
    public static GraphicsPath[] LoadNumerals(string folder)
    {
        using var fonts = new PrivateFontCollection();
        fonts.AddFontFile(Path.Combine(folder, FileOf(NumberFace.Stone)));
        var family = fonts.Families[0];
        var ascent = family.GetCellAscent(FontStyle.Regular) / (float)family.GetEmHeight(FontStyle.Regular);
        using var font = new Font(family, Unit, FontStyle.Regular, GraphicsUnit.Pixel);
        using var paper = new Bitmap(1, 1);
        using var graphics = Graphics.FromImage(paper);
        graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        return Array.ConvertAll(Numerals, text =>
        {
            // 見本のページは、字の下の線を、中央から 0.221 だけ下に置く。
            var path = new GraphicsPath(FillMode.Winding);
            path.AddString(text, family, (int)FontStyle.Regular, Unit, PointF.Empty, StringFormat.GenericTypographic);
            var advance = graphics.MeasureString(text, font, PointF.Empty, StringFormat.GenericTypographic).Width;
            using var fit = new Matrix(1f / Unit, 0f, 0f, 1f / Unit, -advance / 2f / Unit, 0.221f - ascent);
            path.Transform(fit);
            return path;
        });
    }

    public void Dispose()
    {
        foreach (var path in Paths) path?.Dispose();
    }

    private static string FileOf(NumberFace face) => face switch
    {
        NumberFace.Stone => "Cinzel-Black.ttf",
        NumberFace.Grimoire => "NewRocker-Regular.ttf",
        NumberFace.Round => "MaruDamage-Regular.ttf",
        NumberFace.Dot => "PressStart2P-Regular.ttf",
        _ => "ZenDots-Regular.ttf",
    };

    /// <summary>書体の大きさをそろえる倍率と、「0」が下の線からはみ出す長さ。見本のページで測った値なので、変えると了承された見た目とずれる。</summary>
    private static (float Zoom, float Drop) FitOf(NumberFace face) => face switch
    {
        NumberFace.Stone => (0.98043f, 0.01532f),
        NumberFace.Grimoire => (0.92160f, 0.02880f),
        NumberFace.Round => (0.98043f, 0.01532f),
        NumberFace.Dot => (0.82286f, -0.10286f),
        _ => (0.98043f, 0.01532f),
    };

    /// <summary>「START!」を並べた幅。これも見本のページで測った値。少し違うだけで割れ方の枝分かれが変わるので、計算し直さずに使う。</summary>
    public static double WordWidthOf(NumberFace face) => face switch
    {
        NumberFace.Stone => 3.6989004255319142,
        NumberFace.Grimoire => 3.28896,
        NumberFace.Round => 3.5743255319148939,
        NumberFace.Dot => 4.6285714285714281,
        _ => 4.8140119148936158,
    };

    private void FillLetters()
    {
        foreach (var (letter, drawn) in RoundLetters.All)
        {
            var path = new GraphicsPath(FillMode.Alternate);
            foreach (var outline in drawn.Outlines) path.AddPolygon(Array.ConvertAll(outline.Split(' '), PointOf));
            var (i, area) = (Characters.IndexOf(letter), path.GetBounds());
            (Paths[i], Joins[i], Widths[i]) = (path, LineJoin.Round, new GlyphWidth(drawn.Advance, -area.Left, area.Right));
        }

        static PointF PointOf(string text)
        {
            var comma = text.IndexOf(',');
            return new PointF(float.Parse(text.AsSpan(0, comma), CultureInfo.InvariantCulture), float.Parse(text.AsSpan(comma + 1), CultureInfo.InvariantCulture));
        }
    }

    private void Fill(string folder, NumberFace face, Func<char, bool> wanted)
    {
        using var fonts = new PrivateFontCollection();
        fonts.AddFontFile(Path.Combine(folder, FileOf(face)));
        var family = fonts.Families[0];
        using var font = new Font(family, Unit, FontStyle.Regular, GraphicsUnit.Pixel);
        using var paper = new Bitmap(1, 1);
        using var graphics = Graphics.FromImage(paper);
        graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        using var format = new StringFormat(StringFormat.GenericTypographic);
        format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;

        var (zoom, drop) = FitOf(face);
        for (var i = 0; i < Characters.Length; i++)
        {
            var c = Characters[i];
            if (!wanted(c)) continue;
            var path = face == NumberFace.Round && c == '.' ? RoundDot() : Trace(c.ToString());
            using (var fit = new Matrix(zoom / Unit, 0f, 0f, zoom / Unit, 0f, -drop)) path.Transform(fit);
            var area = path.GetBounds();
            Paths[i]?.Dispose();
            Paths[i] = path;
            Joins[i] = face == NumberFace.Dot ? LineJoin.Miter : LineJoin.Round;
            Widths[i] = new GlyphWidth(face == NumberFace.Round && c == '.' ? 0.26f : graphics.MeasureString(c.ToString(), font, PointF.Empty, format).Width * zoom / Unit, -area.Left, area.Right);
        }

        GraphicsPath Trace(string text)
        {
            var path = new GraphicsPath(FillMode.Winding);
            path.AddString(text, family, (int)FontStyle.Regular, Unit, PointF.Empty, format);
            using var down = new Matrix();
            down.Translate(0f, -Unit * family.GetCellAscent(FontStyle.Regular) / family.GetEmHeight(FontStyle.Regular));
            path.Transform(down);
            return path;
        }

        // 丸文字の書体には小数点がないので、丸で描く。
        GraphicsPath RoundDot()
        {
            var path = new GraphicsPath(FillMode.Winding);
            path.AddEllipse(0.04f * Unit / zoom, -0.18f * Unit / zoom, 0.18f * Unit / zoom, 0.18f * Unit / zoom);
            return path;
        }
    }
}