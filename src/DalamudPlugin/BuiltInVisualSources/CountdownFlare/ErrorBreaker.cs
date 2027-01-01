namespace CountdownFlare;

/// <summary>
/// エラーが短い間に続いたら切れる安全装置。切れたら、プラグインを読み込み直すまで戻らない。
/// </summary>
internal sealed class ErrorBreaker
{
    public const int Limit = 5;
    public const double WindowMs = 60_000;

    // 直近 Limit 件の時刻。古いものから順に上書きする。
    private readonly double[] times = new double[Limit];
    private int count;

    public bool Tripped { get; private set; }

    /// <summary>エラーを1件数える。今回で切れたときだけ true。</summary>
    public bool Report(double nowMs)
    {
        if (Tripped) return false;

        times[count % Limit] = nowMs;
        count++;
        var oldest = times[count % Limit];
        Tripped = count >= Limit && nowMs - oldest <= WindowMs;
        return Tripped;
    }
}