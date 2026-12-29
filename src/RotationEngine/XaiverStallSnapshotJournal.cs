namespace XaiverRotation.Engine;

/// <summary>Read-only capture of an unusually long absence of accepted plugin actions.
/// A pause can be intentional (mechanic, downtime, user input); never infer a bug or allow an action.
/// Retain independent latest pause/explicit-stop snapshots for the selected job, in memory only.</summary>
public sealed class XaiverStallSnapshotJournal
{
    public const long PauseMs = 8000;
    public const int MaxSnapshots = 4;
    private readonly object gate = new();
    private uint job;
    private long lastSample = -1, since = -1, lastAccepted = -1;
    private bool captured;
    private readonly Dictionary<uint, Queue<string>> pauses = new(), stops = new();
    public bool Observe(XaiverRuntimeGateState state, long now, long acceptedAt, bool enabled)
    {
        lock (gate) return ObserveLocked(state, now, acceptedAt, enabled);
    }
    private bool ObserveLocked(XaiverRuntimeGateState state, long now, long acceptedAt, bool enabled)
    {
        if (!enabled || state.Job == 0 || state.Mode == XaiverFloatingMode.Off || state.Training || !state.InCombat ||
            now < 0 || acceptedAt > now)
        {
            job = 0; lastSample = since = lastAccepted = -1; captured = false;
            return false;
        }
        if (job != state.Job || lastSample < 0 || now < lastSample || now - lastSample > 3000 ||
            acceptedAt < lastAccepted)
        {
            job = state.Job; since = now; captured = false;
        }
        if (acceptedAt > lastAccepted && acceptedAt >= since)
        {
            since = acceptedAt; captured = false;
        }
        lastAccepted = acceptedAt;
        lastSample = now;
        if (captured || now - since < PauseMs) return false;
        captured = true;
        return true;
    }
    public void Remember(uint row, string anonymousJson, bool stopped = false)
    {
        if (row == 0 || string.IsNullOrEmpty(anonymousJson) || anonymousJson.Length > 128_000) return;
        lock (gate)
        {
            var map = stopped ? stops : pauses;
            // Keep memory bounded even for an unexpected set of job rows.
            if (!map.TryGetValue(row, out var history))
            {
                if (map.Count >= 32) map.Clear();
                map[row] = history = new Queue<string>();
            }
            if (history.Count >= MaxSnapshots) history.Dequeue();
            history.Enqueue(anonymousJson);
        }
    }
    public string? Latest(uint row, bool stopped = false)
    { lock (gate) return (stopped ? stops : pauses).TryGetValue(row, out var history) ? history.LastOrDefault() : null; }
    public IReadOnlyList<string> History(uint row, bool stopped = false)
    {
        lock (gate) return (stopped ? stops : pauses).TryGetValue(row, out var history)
            ? history.Reverse().ToArray() : Array.Empty<string>();
    }
    public void Clear()
    {
        lock (gate) { pauses.Clear(); stops.Clear(); job = 0; lastSample = since = lastAccepted = -1; captured = false; }
    }
}
