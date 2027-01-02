using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;
using DebuffBand.Reading;

namespace DebuffBand.Drawing;

/// <summary>アイコンの画像の中身。1ピクセル4バイトで、B, G, R, A の順。</summary>
internal readonly record struct IconPixels(byte[] Bgra, int Width, int Height);

/// <summary>
/// デバフの一覧。上下の中心をいつも同じ位置に保つ。
/// 新しい行はいちばん下に加わり、場所が開きながら入ってくる。消える行は、出ていったあとで場所が閉じる。
/// </summary>
internal sealed class BandList : IDisposable
{
    /// <summary>消えた行を、動き終わるまで残しておく時間。動きの速さが 100 % のとき。</summary>
    public const double LeavingMs = 640;

    /// <summary>「ほか2件」の行の高さ。拡大率 1 のとき。</summary>
    private const float MoreHeight = 24f;

    private readonly Func<uint, DebuffInfo?> infoOf;
    private readonly IListFonts fonts;
    private readonly Func<uint, IDalamudTextureWrap?> iconOf;
    private readonly Func<uint, IconPixels?> pixelsOf;
    private readonly BandWords words;
    private readonly IBandDesign[] designs;
    private readonly Dictionary<uint, (DebuffInfo Info, string[] Lines, float Width)> broken = [];
    private readonly Dictionary<uint, BandColor> colors = [];
    private readonly List<(BandRow Row, float Middle)> placed = [];
    private (float Scale, int Lines) brokenFor;

    /// <summary>一覧の幅。拡大率 1 のとき。</summary>
    public float WidthOf(BandDesign design) => designs[(int)design].Width;

    /// <summary>前の <see cref="Draw"/> で、書体と画像がそろっていたか。行がないだけのときも true。</summary>
    public bool Ready { get; private set; }

    public BandList(
        DebuffBook book, IListFonts fonts, Func<uint, IDalamudTextureWrap?> iconOf, Func<uint, IconPixels?> pixelsOf,
        Func<IArtSheet, CancellationToken, Task<IDalamudTextureWrap>> upload, Action<Exception> onError, Func<uint, DebuffInfo?>? infoOf = null)
    {
        this.infoOf = infoOf ?? book.Find;
        this.fonts = fonts;
        this.iconOf = iconOf;
        this.pixelsOf = pixelsOf;
        words = new BandWords(fonts);
        designs =
        [
            new PlateBand(fonts, words, upload, onError), new StarBand(words, upload, onError),
            new GearBand(words, upload, onError), new LineBand(words, upload, onError),
        ];
    }

    /// <summary>
    /// anchor を中心に描き、一覧の左上と右下を返す。まだ描けないときと、行がないときは null。
    /// more があれば、下に「ほか2件」のように書く。
    /// 行がなくても毎フレーム呼ぶ。初めてのデバフに間に合うよう、書体と画像を前もって用意するため。
    /// </summary>
    public (Vector2 Min, Vector2 Max)? Draw(ImDrawListPtr draw, Vector2 anchor, float scale, in BandLook look, IReadOnlyList<DebuffRow> rows, double nowMs, MoreNote? more = null)
    {
        fonts.Use(scale);
        var design = designs[(int)look.Design];
        Ready = design.Prepare(scale) && fonts.Ready;
        if (!Ready || rows.Count == 0) return null;
        if (brokenFor != (scale, look.Lines))
        {
            broken.Clear();
            brokenFor = (scale, look.Lines);
        }

        placed.Clear();
        var total = 0f;
        foreach (var row in rows)
        {
            var gone = row.HiddenMs is { } hidden ? (nowMs - hidden) * look.Speed : -1.0;
            if (gone >= LeavingMs || infoOf(row.Id) is not { } info) continue;
            var (lines, effectWidth) = LinesOf(info, scale, look.Lines);
            var band = new BandRow(row, info, lines, ColorOf(info), iconOf(info.IconFor(row.Stacks)))
            {
                Shape = new BandShape(lines.Length, look.Lines == 0),
                Width = design.Width * scale,
                From = look.From,
                To = look.To,
                WithTime = look.WithTime && row.DisplayRemaining.HasValue,
                Age = (nowMs - row.ShownMs) * look.Speed,
                Gone = gone,
                Again = (nowMs - row.ExtendedMs) * look.Speed,
                Bumped = (nowMs - row.StackedMs) * look.Speed,
            };
            if (look.Centered) band = band with { Width = FitOf(design, band, effectWidth, scale) };

            var room = (design.HeightOf(band.Shape, scale) + (design.Space * scale)) * OpenOf(band);
            placed.Add((band, total + (room / 2f)));
            total += room;
        }

        if (placed.Count == 0) return null;
        var moreOpen = more is { } note ? OpenOf(note, look.Speed, nowMs) : 0f;
        var moreTop = total;
        total += MoreHeight * scale * moreOpen;

        // 消えていく行を先に描き、残っている行の文字を隠さないようにする。
        var half = design.Width * scale / 2f;
        var (left, top) = (anchor.X - half, anchor.Y - (total / 2f));
        for (var pass = 0; pass < 2; pass++)
        {
            foreach (var (band, middle) in placed)
            {
                if (band.Gone >= 0 == (pass == 0)) design.Draw(draw, band, look.Centered ? anchor.X - (band.Width / 2f) : left, top + middle, scale);
            }
        }

        if (moreOpen > 0f)
        {
            var x = look.Centered ? anchor.X : left + (design.TextLeftOf(new BandShape(0, look.Lines == 0)) * scale);
            words.DrawMore(draw, more!.Value.Count, x, top + moreTop + (MoreHeight * scale * 0.45f), look.Centered, scale, moreOpen);
        }

        return (new Vector2(left, top), new Vector2(anchor.X + half, top + total));
    }

    public void Dispose()
    {
        foreach (var design in designs) design.Dispose();
    }

    /// <summary>行の場所がどれだけ開いているか。</summary>
    private static float OpenOf(in BandRow band)
        => Motion.OutCubic(Motion.Part(band.Age, 0, 280)) * (band.Gone >= 0 ? 1f - Motion.InOutCubic(Motion.Part(band.Gone, 230, LeavingMs - 20)) : 1f);

    private static float OpenOf(in MoreNote more, float speed, double nowMs)
        => Motion.OutCubic(Motion.Part((nowMs - more.ShownMs) * speed, 0, 280)) * (more.HiddenMs is { } hidden ? 1f - Motion.InOutCubic(Motion.Part((nowMs - hidden) * speed, 0, 320)) : 1f);

    /// <summary>文字の長さに合わせた帯の幅。残り時間が減っても幅が変わらないよう、数字は決まった幅で数える。</summary>
    private float FitOf(IBandDesign design, in BandRow band, float effectWidth, float scale)
    {
        var text = MathF.Max(effectWidth, words.NameWidthOf(band, scale, band.WithTime && design.TimeBesideName));
        return MathF.Min(design.Width * scale, text + ((design.Width - BandLayout.EffectWidth - (BandLayout.IconWidth - band.Shape.IconWidth)) * scale));
    }

    private (string[] Lines, float Width) LinesOf(DebuffInfo info, float scale, int most)
    {
        // 伏せられていた名前と効果が分かると、中身の違う info に替わる。
        if (broken.TryGetValue(info.Id, out var known) && ReferenceEquals(known.Info, info)) return (known.Lines, known.Width);
        using (fonts.Push(ListFont.Effect))
        {
            var lines = info.Effect.Length == 0 || most == 0
                ? []
                : LineBreaker.Break(info.Effect, BandLayout.EffectWidth * scale, most, letter => ImGui.CalcTextSize(letter.ToString()).X);
            var width = lines.Length == 0 ? 0f : lines.Max(line => ImGui.CalcTextSize(line).X);
            broken[info.Id] = (info, lines, width);
            return (lines, width);
        }
    }

    private BandColor ColorOf(DebuffInfo info)
    {
        if (colors.TryGetValue(info.Icon, out var known)) return known;
        return colors[info.Icon] = pixelsOf(info.Icon) is { } pixels ? BandColor.FromIcon(pixels.Bgra, pixels.Width, pixels.Height) : BandColor.Neutral;
    }
}
