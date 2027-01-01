using System;

namespace CountdownFlare.Reading;

internal enum CountPhase
{
    /// <summary>カウントしていない。</summary>
    Idle,
    Counting,

    /// <summary>0秒になった。</summary>
    Started,

    /// <summary>途中で中止された。</summary>
    Cancelled,
}

/// <summary>
/// 読んだ残り時間から、今がどの場面かを決める。
/// 残り時間は、ゲームの値が飛び飛びでもなめらかに進むよう、「0秒になる時刻」を覚えて自分の時計で数える。
/// </summary>
internal sealed class CountTracker
{
    /// <summary>残りがこれ以下でカウントが終わったら、中止ではなく、0秒になったとみなす。</summary>
    public const float EndLeft = 0.15f;

    /// <summary>ゲームの値と、これより大きくずれたら、ゲームの値に合わせ直す。</summary>
    public const double JumpMs = 100;

    /// <summary>小さなずれを、1回に縮める割合。</summary>
    private const double Follow = 0.1;

    private double endMs;

    public CountPhase Phase { get; private set; }

    /// <summary>カウントの長さ(秒)。途中から見たときは、見始めたときの残り時間の切り上げ。</summary>
    public int Total { get; private set; }

    /// <summary>0秒になった時刻か、中止された時刻。</summary>
    public double EndedMs { get; private set; }

    /// <summary>中止されたときの残り秒数。</summary>
    public float LeftAtCancel { get; private set; }

    /// <summary>ゲームの値に合わせ直した回数。記録に残す。</summary>
    public int Jumps { get; private set; }

    /// <summary>残り秒数。0秒を過ぎたら負になる。</summary>
    public float LeftAt(double nowMs) => Phase switch
    {
        CountPhase.Counting => (float)((endMs - nowMs) / 1000),
        CountPhase.Started => (float)((EndedMs - nowMs) / 1000),
        CountPhase.Cancelled => LeftAtCancel - (float)((nowMs - EndedMs) / 1000),
        _ => 0f,
    };

    /// <summary>場面が変わったら true。</summary>
    public bool Update(in SeenCount seen, double nowMs)
    {
        var before = Phase;
        if (seen.Active && seen.Left > 0f && float.IsFinite(seen.Left))
        {
            var end = nowMs + (seen.Left * 1000.0);
            if (Phase != CountPhase.Counting)
            {
                (Phase, endMs, Jumps) = (CountPhase.Counting, end, 0);
                Total = LengthOf(seen.Left);
                return true;
            }

            if (Math.Abs(end - endMs) > JumpMs)
            {
                (endMs, Jumps) = (end, Jumps + 1);
                Total = Math.Max(Total, LengthOf(seen.Left));
            }
            else
            {
                endMs += (end - endMs) * Follow;
            }
        }
        else if (Phase == CountPhase.Counting)
        {
            var left = LeftAt(nowMs);
            (Phase, EndedMs, LeftAtCancel) = left <= EndLeft || (seen.Active && seen.Left <= 0f) ? (CountPhase.Started, nowMs, 0f) : (CountPhase.Cancelled, nowMs, left);
        }

        return Phase != before;
    }

    /// <summary>見始めたときの残り時間から、カウントの長さを決める。わずかに多く読めても、1秒多くは数えない。</summary>
    private static int LengthOf(float left) => Math.Max(1, (int)MathF.Ceiling(left - 0.05f));

    /// <summary>何もなかったことにする(PvP に入ったときや、演出が終わったとき)。</summary>
    public void Clear() => Phase = CountPhase.Idle;
}