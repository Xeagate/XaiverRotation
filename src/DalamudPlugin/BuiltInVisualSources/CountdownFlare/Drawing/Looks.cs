namespace CountdownFlare.Drawing;

/// <summary>演出の選択。番号は設定に保存されるので、変えない。並びは、選択欄に出す順。</summary>
public enum CountLook
{
    /// <summary>シンプル。</summary>
    Simple = 0,

    /// <summary>回る弧。</summary>
    Arcs = 1,

    /// <summary>光のコア。</summary>
    Core = 2,

    /// <summary>時計盤。</summary>
    Dial = 3,

    /// <summary>打ち込み。</summary>
    Slam = 4,

    /// <summary>静かな光。</summary>
    Quiet = 5,
}

/// <summary>1つの演出。見本は「決定版.html」。了承された見た目なので、断りなく変えない。</summary>
internal interface ILook
{
    /// <summary>s は大きさの基準(ピクセル)。</summary>
    void Draw(Ink ink, GlyphSheet sheet, Palette p, in Scene scene, float s);
}

/// <summary>演出ごとの、おまかせの書体と色、数字の質感、使う画像。NumberSize は、大きさの基準に対する、いちばん大きい数字。</summary>
internal sealed record LookStyle(NumberFace Face, CountColor Color, float NumberSize, bool Metal = false, bool Plain = false, bool Numerals = false, bool Breaks = false)
{
    private static readonly LookStyle[] All =
    [
        new(NumberFace.Angular, CountColor.Silver, PlainNumbers.Size),
        new(NumberFace.Angular, CountColor.Blue, PlainNumbers.Size),
        new(NumberFace.Angular, CountColor.Sky, PlainNumbers.Size, Plain: true),
        new(NumberFace.Stone, CountColor.Blue, DialLook.NumberSize, Metal: true, Numerals: true),
        new(NumberFace.Stone, CountColor.Gold, 1f, Metal: true, Breaks: true),
        new(NumberFace.Stone, CountColor.Silver, QuietLook.NumberSize, Metal: true),
    ];

    public static LookStyle Of(CountLook look) => All[(int)look];

    public static ILook[] CreateAll() => [new SimpleLook(), new ArcsLook(), new CoreLook(), new DialLook(), new SlamLook(), new QuietLook()];
}
