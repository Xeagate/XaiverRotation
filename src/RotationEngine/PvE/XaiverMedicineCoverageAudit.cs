namespace XaiverRotation.Engine;

public readonly record struct XaiverMedicineDamagePoint(string Label, long? TickMs);
public readonly record struct XaiverMedicineCoverageResult(bool? CoveredAll, bool? NoGcdClip,
    int VerifiedPoints, IReadOnlyList<string> Missed);

/// <summary>Read-only review of observed medicine application, damage and action lock.
/// Missing evidence is unknown: a native item request being accepted is not application.</summary>
public static class XaiverMedicineCoverageAudit
{
    public static XaiverMedicineCoverageResult Evaluate(long? applicationMs, int? durationMs,
        long? nativeLockReleasedMs, long? nextGcdDueMs, IEnumerable<XaiverMedicineDamagePoint> damage)
    {
        var points = damage.ToArray();
        bool? clip = nativeLockReleasedMs is long released && nextGcdDueMs is long due
            ? released <= due : null;
        if (applicationMs is not long applied || durationMs is not int duration || duration is <= 0 or > 60_000 ||
            applied > long.MaxValue - duration || points.Length == 0)
            return new(null, clip, 0, []);
        var expires = applied + duration;
        var verified = points.Where(x => x.TickMs.HasValue).ToArray();
        var missed = verified.Where(x => x.TickMs < applied || x.TickMs >= expires).Select(x => x.Label).ToArray();
        // A verified miss is conclusive even when another hit timestamp is unknown.
        bool? all = missed.Length != 0 ? false : verified.Length == points.Length ? true : null;
        return new(all, clip, verified.Length, missed);
    }
}
