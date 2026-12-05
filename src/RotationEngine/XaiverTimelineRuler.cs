namespace XaiverRotation.Engine;

/// <summary>Index a dense tenth-second ruler without materializing every empty mark.</summary>
public sealed class XaiverTimelineRuler
{
    private readonly (int Row, int Entry)[] markers;
    public int RowCount { get; }
    public int StepMs { get; }

    public XaiverTimelineRuler(int spanMs, int stepMs, IEnumerable<(int Entry, int OffsetMs)> groups)
    {
        if (spanMs is < 1 or > 3_600_000 || stepMs is < 100 or > 10_000)
            throw new ArgumentOutOfRangeException(nameof(spanMs));
        StepMs = stepMs;
        var ticks = (spanMs - 1) / stepMs + 1;
        markers = groups.Where(x => x.OffsetMs >= 0 && x.OffsetMs < spanMs)
            .OrderBy(x => x.OffsetMs).Select((x, i) => (x.OffsetMs / stepMs + i + 1, x.Entry)).ToArray();
        RowCount = ticks + markers.Length;
    }

    public (int TickMs, int? Entry) At(int row)
    {
        if (row < 0 || row >= RowCount) throw new ArgumentOutOfRangeException(nameof(row));
        var lo = 0;
        var hi = markers.Length;
        while (lo < hi)
        {
            var mid = lo + (hi - lo) / 2;
            if (markers[mid].Row < row) lo = mid + 1;
            else hi = mid;
        }
        return lo < markers.Length && markers[lo].Row == row
            ? (-1, markers[lo].Entry)
            : ((row - lo) * StepMs, null);
    }

    public static int SpanMs(double start, double end)
    {
        var left = ExactOffsetMs(start);
        var right = ExactOffsetMs(end);
        return left >= 0 && right > left ? right - left : -1;
    }

    public static int ExactOffsetMs(double seconds) => double.IsFinite(seconds) && seconds is >= 0 and <= 3600
        ? (int)Math.Round(seconds * 1000, MidpointRounding.AwayFromZero) : -1;
}
