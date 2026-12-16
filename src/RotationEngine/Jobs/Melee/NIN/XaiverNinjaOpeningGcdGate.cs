namespace XaiverRotation.Engine;

/// <summary>Do not consume a ready Phantom proc before two confirmed opener GCDs on an observed pull.</summary>
public sealed class XaiverNinjaOpeningGcdGate(bool observedPull)
{
    private int completed;
    private int? pendingSequence;
    public bool Ready => !observedPull || completed >= 2;

    public void Submitted(int previousSequence, int sequence)
    {
        if (!Ready && sequence != previousSequence) pendingSequence = sequence;
    }

    public void Observe(int handledSequence)
    {
        if (Ready || pendingSequence != handledSequence) return;
        pendingSequence = null;
        completed++;
    }
}
