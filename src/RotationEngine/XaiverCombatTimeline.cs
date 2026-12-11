namespace XaiverRotation.Engine;

public readonly record struct XaiverCombatTimelineEntry(uint Row, string Name, long ElapsedMilliseconds);

public sealed record XaiverCombatTimelineSnapshot(bool InCombat, IReadOnlyList<XaiverCombatTimelineEntry> Entries);

/// <summary>Recent accepted Xaiver submissions in the current or just-completed observed PvE fight.</summary>
public sealed class XaiverCombatTimeline(int capacity = 512)
{
    private readonly int limit = Math.Max(1, capacity);
    private readonly Queue<XaiverCombatTimelineEntry> entries = new();
    private readonly object sync = new();
    private ulong actor;
    private uint territory;
    private bool active;
    private bool openerClaimed;
    private long started;

    public void ObserveCombat(ulong actorId, uint territoryId, bool inCombat, long now)
    {
        lock (sync)
        {
            if (actorId == 0 || territoryId == 0 || actor != actorId || territory != territoryId)
            {
                entries.Clear();
                active = false;
                actor = actorId;
                territory = territoryId;
            }
            if (actorId == 0 || territoryId == 0) return;
            if (inCombat && !active)
            {
                entries.Clear();
                started = now;
                openerClaimed = false;
            }
            active = inCombat;
        }
    }

    public long? Elapsed(ulong actorId, uint territoryId, long now)
    {
        lock (sync)
            return active && actorId == actor && territoryId == territory && now >= started ? now - started : null;
    }

    // One in-combat entry per observed encounter, even if the executor is stopped/restarted or
    // the target changes. The attempt is local and does not submit an action.
    public bool TryClaimOpener(ulong actorId, uint territoryId, long now)
    {
        lock (sync)
        {
            if (!active || openerClaimed || actorId != actor || territoryId != territory ||
                now < started || now - started > XaiverInCombatOpener.LatestStartMilliseconds)
                return false;
            openerClaimed = true;
            return true;
        }
    }

    public void RecordAccepted(XaiverActionTraceEntry action)
    {
        lock (sync)
        {
            if (!active || action.Tick < started || action.Row == 0 || string.IsNullOrWhiteSpace(action.Name)) return;
            if (entries.Count == limit) entries.Dequeue();
            entries.Enqueue(new(action.Row, action.Name, action.Tick - started));
        }
    }

    public XaiverCombatTimelineSnapshot Snapshot()
    {
        lock (sync)
            return new(active, entries.Reverse().ToArray());
    }
}
