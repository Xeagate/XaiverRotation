namespace XaiverRotation.Engine;

/// <summary>Shows the first admissible proposal on a frame, never records an action submission.</summary>
public sealed class XaiverTrainingHint
{
    public const long MaximumAgeMilliseconds = 850;
    private XaiverActionTraceEntry? last;
    private bool proposedThisFrame;

    public bool ProposedThisFrame => proposedThisFrame;

    public void BeginFrame() => proposedThisFrame = false;

    public void Observe(uint row, string label, long now)
    {
        if (proposedThisFrame || row == 0 || string.IsNullOrWhiteSpace(label) || now < 0) return;
        last = new(row, label, now);
        proposedThisFrame = true;
    }

    public XaiverActionTraceEntry? Read(long now) =>
        last is { } entry && now >= entry.Tick && now - entry.Tick <= MaximumAgeMilliseconds ? entry : null;

    public void Clear()
    {
        last = null;
        proposedThisFrame = false;
    }
}
