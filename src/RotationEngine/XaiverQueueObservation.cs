namespace XaiverRotation.Engine;

/// <summary>UI-only projection of the submitted trace. It does not infer hits or manual casts.</summary>
public static class XaiverQueueObservation
{
    public static IReadOnlyList<XaiverActionTraceEntry> Submitted(
        IReadOnlyList<XaiverActionTraceEntry> newestFirst, long now, uint stillQueuedRow, bool queuedIsItem = false)
    {
        // The latest successful call may have placed the skill in the client's queue.
        // Keep older occurrences of that same skill; they are independent submissions.
        return newestFirst
            .Skip(stillQueuedRow != 0 && newestFirst.Count > 0 && newestFirst[0].Row == stillQueuedRow &&
                newestFirst[0].IsItem == queuedIsItem && now - newestFirst[0].Tick is >= 0 and <= 1000 ? 1 : 0)
            .Where(entry => entry.Tick <= now && now - entry.Tick <= 10000)
            .ToArray();
    }

    public static IReadOnlyList<XaiverActionTraceEntry> Weaves(
        IReadOnlyList<XaiverActionTraceEntry> submitted, long now, float? gcdElapsed,
        Func<uint, bool> isAbility)
    {
        if (gcdElapsed is not { } elapsed || !float.IsFinite(elapsed) || elapsed <= 0)
            return [];
        var start = now - (long)Math.Floor(elapsed * 1000d);
        return submitted.Where(entry => entry.Tick >= start && entry.Tick <= now && !entry.IsItem && isAbility(entry.Row))
            .Reverse().ToArray();
    }
}
