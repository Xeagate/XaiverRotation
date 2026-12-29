namespace XaiverRotation.Engine;

/// <summary>One native prequeue attempt per observed common recast cycle. A denial never occupies the normal-ready lane.</summary>
public sealed class XaiverOrdinaryGcdQueueReceipt
{
    private ulong actor;
    private uint job;
    private int group = -1;
    private float previousElapsed;
    public bool Attempted { get; private set; }
    public void Observe(ulong actorId, uint jobId, int recastGroup, bool active, float elapsed)
    {
        if (actor != actorId || job != jobId || group != recastGroup || !active ||
            XaiverWeaveBudget.ObservedNewCycle(previousElapsed, elapsed)) Attempted = false;
        actor = actorId; job = jobId; group = recastGroup;
        if (float.IsFinite(elapsed) && elapsed >= 0) previousElapsed = elapsed;
    }
    public bool TryMark()
    {
        if (Attempted) return false;
        Attempted = true;
        return true;
    }
    public void Reset() { actor = job = 0; group = -1; previousElapsed = 0; Attempted = false; }
}
