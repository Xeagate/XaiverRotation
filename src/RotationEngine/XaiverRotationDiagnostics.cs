namespace XaiverRotation.Engine;

public enum XaiverDecisionStage { Activation, RotationGate, Candidate, Submission }
public enum XaiverDecisionReason
{
    HostUnavailable, JobDisabled, SkillData, TargetUnavailable, WaitingForCombat, Recovery,
    ClientBusy, AnimationLock, Recast, SkillDisabled, NativeNotReady, NoCandidate, Training, NativeRejected, Accepted, BurstHeldByJob, InsufficientAoeTargets, RuntimeCheckpoint, RotationStopped
}

public readonly record struct XaiverRotationDiagnostic(
    uint Job, XaiverDecisionStage Stage, XaiverDecisionReason Reason, uint Row, uint NativeStatus, string Detail, long Tick)
{
    public XaiverAnonymousCheckpoint? Checkpoint { get; init; }
}

/// <summary>Bounded diagnostics. Does not infer that a rejected candidate stopped the rotation.</summary>
public sealed class XaiverRotationDiagnostics(int capacity = 96)
{
    private readonly object gate = new();
    private readonly List<XaiverRotationDiagnostic> entries = [];
    private readonly int cap = Math.Clamp(capacity, 1, 256);

    public void Record(XaiverRotationDiagnostic entry)
    {
        if (entry.Job == 0 || entry.Tick < 0) return;
        lock (gate)
        {
            var index = entries.FindLastIndex(a => a.Job == entry.Job && a.Stage == entry.Stage &&
                a.Reason == entry.Reason && a.Row == entry.Row && a.NativeStatus == entry.NativeStatus && a.Detail == entry.Detail);
            if (index >= 0)
            {
                if (index == entries.Count - 1 && entry.Tick - entries[index].Tick < 200) return;
                entries.RemoveAt(index);
            }
            else if (entries.Count >= cap) entries.RemoveAt(0);
            entries.Add(entry);
        }
    }

    public IReadOnlyList<XaiverRotationDiagnostic> Snapshot(uint job)
    {
        lock (gate) return entries.Where(x => x.Job == job).Reverse().ToArray();
    }
}
