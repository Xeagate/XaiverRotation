namespace XaiverRotation.Engine;

/// <summary>
/// DMU P4 decision gate only. Callers must supply locally verified event identities;
/// actor snapshots, status IDs, timers and uncorrelated hints cannot mint an Instance.
/// No input, targeting, game hooks, or action side effects are wired here.
/// </summary>
public sealed class XaiverDmuBombDecisionGate
{
    public enum Mode { Unknown, Move, Stay }
    public enum Signal { ObserveOnly, KeepMoving, KeepStill, ConfirmedRelease }
    public enum EndReason { None, VerifiedNormalRemoval, Death, Transition, LostEvidence }
    public readonly record struct Instance(ulong Encounter, ulong Player, ulong Source, ulong Wave);
    public readonly record struct Frame(
        uint Territory, uint Duty, bool P4Confirmed, bool AliveAndInCombat,
        Instance Key, long TickMs, long ExpectedEndMs, int MatchingEffects,
        Mode Assigned, bool AssignmentVerified,
        EndReason End = EndReason.None, bool ControllerAppliedForInstance = false);

    private ulong epoch, lastWave;
    private long lastTick = -1, deadline;
    private Instance active;
    private Mode mode;

    public Signal Step(Frame f)
    {
        // Encounter is an upstream generation identifier, not zone ID or time.
        // Do not allow a late frame from a prior pull to reopen a lease.
        if (f.Key.Encounter < epoch || f.Key.Encounter == 0)
            return Signal.ObserveOnly;
        if (f.Key.Encounter > epoch)
        {
            epoch = f.Key.Encounter;
            lastTick = -1;
            lastWave = 0;
            Clear();
        }
        if (f.TickMs < 0 || f.TickMs <= lastTick)
        {
            Clear();
            return Signal.ObserveOnly;
        }
        var gap = lastTick >= 0 && f.TickMs - lastTick > 400;
        lastTick = f.TickMs;

        if (f.Territory != 1363 || f.Duty != 1094 || !f.P4Confirmed || !f.AliveAndInCombat ||
            f.Key.Player is 0 or >= 0x40000000UL ||
            f.Key.Source is < 0x40000000UL or >= 0x50000000UL || f.Key.Wave == 0)
        {
            Clear();
            return Signal.ObserveOnly;
        }
        if (gap || f.End is EndReason.Death or EndReason.Transition or EndReason.LostEvidence)
        {
            lastWave = Math.Max(lastWave, f.Key.Wave);
            Clear();
            return Signal.ObserveOnly;
        }
        if (f.End == EndReason.VerifiedNormalRemoval)
        {
            // A verified removal for a different or overlapping wave must not release our controls.
            var release = active == f.Key && mode != Mode.Unknown && f.MatchingEffects == 0 &&
                f.ControllerAppliedForInstance && f.ExpectedEndMs == deadline && f.TickMs - deadline <= 250;
            lastWave = Math.Max(lastWave, f.Key.Wave);
            Clear();
            return release ? Signal.ConfirmedRelease : Signal.ObserveOnly;
        }

        if (f.MatchingEffects != 1 || !f.AssignmentVerified ||
            f.Assigned is not (Mode.Move or Mode.Stay) ||
            f.ExpectedEndMs <= f.TickMs || f.ExpectedEndMs - f.TickMs > 180_000)
        {
            lastWave = Math.Max(lastWave, f.Key.Wave);
            Clear();
            return Signal.ObserveOnly;
        }
        if (active != default && (active != f.Key || mode != f.Assigned || deadline != f.ExpectedEndMs))
        {
            lastWave = Math.Max(lastWave, f.Key.Wave);
            Clear();
            return Signal.ObserveOnly;
        }
        if (active == default)
        {
            if (f.Key.Wave <= lastWave) return Signal.ObserveOnly;
            lastWave = f.Key.Wave;
            active = f.Key;
            mode = f.Assigned;
            deadline = f.ExpectedEndMs;
        }
        return mode == Mode.Move ? Signal.KeepMoving : Signal.KeepStill;
    }

    private void Clear()
    {
        active = default;
        mode = Mode.Unknown;
        deadline = 0;
    }
}
