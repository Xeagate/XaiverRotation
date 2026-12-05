namespace XaiverRotation.Engine;

public readonly record struct XaiverActionTraceEntry(uint Row, string Name, long Tick, bool IsItem = false);

public sealed class XaiverActionTrace
{
    private readonly Queue<XaiverActionTraceEntry> entries = new();
    private readonly int capacity;
    private readonly Action<XaiverActionTraceEntry>? onAccepted;

    public XaiverActionTrace(int capacity = 6, Action<XaiverActionTraceEntry>? onAccepted = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        this.capacity = capacity;
        this.onAccepted = onAccepted;
    }

    public long LatestAcceptedAt { get; private set; }

    public void Clear()
    {
        entries.Clear();
        LatestAcceptedAt = 0;
    }

    public void Accepted(uint row, string name, long now, bool isItem = false)
    {
        if (row == 0 || string.IsNullOrWhiteSpace(name)) return;
        if (entries.Count == capacity) entries.Dequeue();
        var entry = new XaiverActionTraceEntry(row, name, now, isItem);
        entries.Enqueue(entry);
        LatestAcceptedAt = Math.Max(LatestAcceptedAt, now);
        onAccepted?.Invoke(entry);
    }

    public IReadOnlyList<XaiverActionTraceEntry> NewestFirst() => entries.Reverse().ToArray();
}

/// <summary>Time-only visual response to an action accepted for submission, not an input event.</summary>
public readonly record struct XaiverSkillPressFrame(float Press, float Flash)
{
    public static XaiverSkillPressFrame Sample(long now, long submittedAt)
    {
        if (submittedAt <= 0 || now < submittedAt) return default;
        var age = now - submittedAt;
        return age is >= 0 and < 340
            ? new(Math.Clamp(1 - age / 95f, 0, 1), Math.Clamp(1 - age / 340f, 0, 1))
            : default;
    }
}
