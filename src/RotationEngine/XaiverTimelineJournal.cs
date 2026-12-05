namespace XaiverRotation.Engine;

public enum XaiverTimelineJournalState
{
    WaitingForAnchor, Synced, Nominal, AnchorMissed,
    WaitingForTime, ClientBusy, AnimationLock, Unavailable, InvalidCondition, MissingTarget, WeaveWindow,
    Rejected, Accepted, Expired, MissingGcd, Cancelled, SkillDisabled
}

public readonly record struct XaiverTimelineJournalEntry(
    string Key, string Label, long PlannedAt, long? ObservedAt, XaiverTimelineJournalState State,
    string Detail = "", uint Row = 0);

/// <summary>Bounded observation, not a source of actions or permission to execute an opener.</summary>
public sealed class XaiverTimelineJournal(int limit = 256)
{
    private readonly object gate = new();
    private readonly Dictionary<string, XaiverTimelineJournalEntry> entries = new(StringComparer.Ordinal);
    private readonly LinkedList<string> order = new();
    private readonly Dictionary<string, LinkedListNode<string>> nodes = new(StringComparer.Ordinal);
    private readonly int capacity = Math.Clamp(limit, 1, 1024);

    public void Record(XaiverTimelineJournalEntry entry)
    {
        lock (gate)
        {
            if (entries.TryGetValue(entry.Key, out var old))
            {
                if (old.State == entry.State && old.Detail == entry.Detail && old.Label == entry.Label &&
                    old.PlannedAt == entry.PlannedAt && old.Row == entry.Row &&
                    (old.ObservedAt == entry.ObservedAt || entry.State is not
                        (XaiverTimelineJournalState.Synced or XaiverTimelineJournalState.Nominal)))
                    return;
                order.Remove(nodes[entry.Key]);
            }
            else if (entries.Count == capacity && order.First is { } oldest)
            {
                entries.Remove(oldest.Value);
                nodes.Remove(oldest.Value);
                order.RemoveFirst();
            }
            entries[entry.Key] = entry;
            nodes[entry.Key] = order.AddLast(entry.Key);
        }
    }

    public IReadOnlyList<XaiverTimelineJournalEntry> Snapshot()
    {
        lock (gate) return order.Reverse().Select(key => entries[key]).ToArray();
    }

    public void Clear()
    {
        lock (gate)
        {
            entries.Clear();
            order.Clear();
            nodes.Clear();
        }
    }
}
