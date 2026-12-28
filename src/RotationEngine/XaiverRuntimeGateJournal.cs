namespace XaiverRotation.Engine;

// Separate frame and controller journals avoid interleaved checkpoint spam. Only
// immutable, non-identifying state is retained. Normal candidate/receipt data stays in its own ring.
public readonly record struct XaiverRuntimeGateState(uint Job, XaiverFloatingMode Mode,
    bool Training, bool InCombat, bool ControlsVisible, bool TimelineActive, bool TimelineOwnsActions,
    string Gate);

public sealed class XaiverRuntimeGateJournal
{
    private XaiverRuntimeGateState? last;
    private long next;
    public bool ShouldRecord(XaiverRuntimeGateState state, long now)
    {
        if (state.Job == 0 || now < 0) return false;
        if (last == state && now < next) return false;
        last = state;
        next = now + 5000;
        return true;
    }
}
