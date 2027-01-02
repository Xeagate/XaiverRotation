using System;
using static CountdownFlare.Drawing.Motion;

namespace CountdownFlare.Drawing;

/// <summary>場面を決めるのに使う設定。</summary>
internal readonly record struct SceneOptions(int From, int Decimals, bool Calm, bool Start)
{
    public static SceneOptions Of(Settings s) => new(s.From, s.Decimals, s.Calm, s.Start);
}

/// <summary>前の数字。</summary>
internal readonly record struct OldNumber(string Label, float Power, float Size);

/// <summary>
/// ある瞬間の場面。残り時間だけから決まるので、どの時点でも同じ絵になる。
/// Beat は今の1秒の番号(残り秒数の切り上げ)、AgeMs はその1秒になってからの時間、IntroMs は表示を始めてからの時間。
/// Power は動きの強さ、Size は数字の大きさ、Ratio は残りの割合。
/// </summary>
internal readonly record struct Scene(bool IsStart, int First, int Beat, float AgeMs, float IntroMs, string Label, string Decimals, int Number, float Ratio, float Power, float Size, OldNumber? Old, float Alpha)
{
    /// <summary>START が出てから消えるまで。</summary>
    public const float StartMs = 1800f;

    /// <summary>START を出さないときに、最後の数字が消えるまで。</summary>
    public const float LeaveMs = 300f;

    /// <summary>中止されたときに、数字が消えるまで。</summary>
    public const float CancelMs = 300f;

    // Xaiver live frames keep the same true animation phase, without showing
    // a previous numeric glyph. Preview remains the original scene.
    public bool LiveCurrentOnly { get; init; }
    public bool LiveBeat { get; init; }
    public bool HasBeat => Old is not null || LiveBeat;

    private static readonly string[] Numbers = Build(100, i => i.ToString());
    private static readonly string[] Tenths = Build(10, i => $".{i}");
    private static readonly string[] Hundredths = Build(100, i => $".{i:00}");

    /// <summary>total はカウントの長さ、left は残り秒数(0秒を過ぎたら負)、cancelledMs は中止されてからの時間。何も出さないなら null。</summary>
    public static Scene? At(int total, float left, in SceneOptions options, float? cancelledMs = null)
    {
        var alpha = cancelledMs is { } since ? 1f - Part(since, 0f, CancelMs) : 1f;
        if (left <= 0f && !options.Start)
        {
            // START を出さないときは、最後の数字がそのまま薄くなって消える。
            alpha *= 1f - Part(-left * 1000f, 0f, LeaveMs);
            left = 0.0001f;
        }

        var first = Math.Min(total, options.From);
        if (left > first || alpha <= 0f) return null;
        var intro = (first - left) * 1000f;
        var decimals = options.Decimals;
        if (left > 0f)
        {
            var beat = Math.Max(1, (int)MathF.Ceiling(left));
            var inside = Math.Min(0.99999f, left - (beat - 1));
            var (power, size) = Look(beat, options);
            OldNumber? old = null;
            if (beat < first)
            {
                var (oldPower, oldSize) = Look(beat + 1, options);
                old = new OldNumber(LabelOf(beat + 1, decimals), oldPower, oldSize);
            }

            var small = decimals switch { 0 => string.Empty, 1 => Tenths[(int)(inside * 10f)], _ => Hundredths[(int)(inside * 100f)] };
            return new Scene(false, first, beat, (beat - left) * 1000f, intro, LabelOf(beat, decimals), small, decimals > 0 ? beat - 1 : beat, left / first, power, size, old, alpha);
        }

        var age = -left * 1000f;
        if (age > StartMs) return null;
        var zeros = decimals switch { 0 => string.Empty, 1 => Tenths[0], _ => Hundredths[0] };
        return new Scene(true, first, 0, age, intro, string.Empty, zeros, 0, 0f, 1f, 1f, new OldNumber(LabelOf(1, decimals), 1f, 1f), alpha);
    }

    /// <summary>小数を出すときは本当の残り時間、出さないときは標準と同じ切り上げ。</summary>
    private static string LabelOf(int beat, int decimals) => Numbers[Math.Clamp(decimals > 0 ? beat - 1 : beat, 0, Numbers.Length - 1)];

    private static (float Power, float Size) Look(int beat, in SceneOptions options) => beat <= 5 || !options.Calm ? (1f, 1f) : (0.4f, 0.76f);

    private static string[] Build(int count, Func<int, string> make)
    {
        var made = new string[count];
        for (var i = 0; i < count; i++) made[i] = make(i);
        return made;
    }
}