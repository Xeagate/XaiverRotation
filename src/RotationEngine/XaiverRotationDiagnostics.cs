namespace XaiverRotation.Engine;

public enum XaiverDecisionStage { Activation, RotationGate, Candidate, Submission }
public enum XaiverDecisionReason
{
    HostUnavailable, JobDisabled, SkillData, TargetUnavailable, WaitingForCombat, Recovery,
    ClientBusy, AnimationLock, Recast, SkillDisabled, NativeNotReady, NoCandidate, Training, NativeRejected, Accepted, BurstHeldByJob, InsufficientAoeTargets, RuntimeCheckpoint, RotationStopped,
    BossModGaze, BossModNoAttack, BossModCastWindow, BossModTargetBlocked, BossModUnsafeAction,
    EncounterTargetImmune, EncounterOwnStatusStop, NativeOwnStatusRestricted, NativeRangeOrSightRejected,
    NativeTargetMissing, NativeQueuePending, NativeCasting, NativeConfirmationPending, NativeInvalidAnimationLock,
    NoWeaveWindow, PlannerRangeGate, RangedFallbackUnavailable, BossModPositionWait, VisibleTargetRelation
}

/// <summary>Typed, anonymous explanations of existing gates. Never grants or blocks actions.</summary>
public static class XaiverDiagnosticReasonPolicy
{
    public static XaiverDecisionReason? FromBossMod(int code) => code switch
    {
        1 => XaiverDecisionReason.BossModGaze,
        2 => XaiverDecisionReason.BossModNoAttack,
        3 => XaiverDecisionReason.BossModCastWindow,
        4 => XaiverDecisionReason.BossModTargetBlocked,
        5 => XaiverDecisionReason.BossModUnsafeAction,
        _ => null,
    };

    public static bool IsExplicitWait(XaiverDecisionReason reason) => reason is
        XaiverDecisionReason.BossModGaze or XaiverDecisionReason.BossModNoAttack or
        XaiverDecisionReason.BossModCastWindow or XaiverDecisionReason.BossModTargetBlocked or XaiverDecisionReason.BossModUnsafeAction or
        XaiverDecisionReason.EncounterTargetImmune or XaiverDecisionReason.EncounterOwnStatusStop or XaiverDecisionReason.NativeOwnStatusRestricted or
        XaiverDecisionReason.NativeRangeOrSightRejected or XaiverDecisionReason.NativeTargetMissing or
        XaiverDecisionReason.NativeQueuePending or XaiverDecisionReason.NativeCasting or XaiverDecisionReason.NativeConfirmationPending or
        XaiverDecisionReason.NativeInvalidAnimationLock or XaiverDecisionReason.NoWeaveWindow or
        XaiverDecisionReason.PlannerRangeGate or XaiverDecisionReason.RangedFallbackUnavailable or XaiverDecisionReason.BossModPositionWait;
}

// Deliberately no actor IDs, action IDs, names, coordinates, or raw status lists.
public enum XaiverObservedTargetRelation { Unobserved, Absent, EnemySelf, LocalPlayer, PartyLiving, PartyUnavailable, Other }
public enum XaiverObservedCastRelation { Unobserved, NoActiveCast, ActiveActionCast, InvalidOrUnknown }
public enum XaiverVisibleSelectionKind { None, BattleNpc, Other }
public readonly record struct XaiverTargetRelationSnapshot(XaiverVisibleSelectionKind Selection,
    bool? Targetable,bool? Alive,bool? NpcInCombat,bool? AutoEligible,
    XaiverObservedTargetRelation EnemyTarget,XaiverObservedCastRelation CastObservation,
    XaiverObservedTargetRelation CastTarget);

public readonly record struct XaiverRotationDiagnostic(
    uint Job, XaiverDecisionStage Stage, XaiverDecisionReason Reason, uint Row, uint NativeStatus, string Detail, long Tick)
{
    public XaiverAnonymousCheckpoint? Checkpoint { get; init; }
    public XaiverTargetRelationSnapshot? TargetObservation { get; init; }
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
                a.Reason == entry.Reason && a.Row == entry.Row && a.NativeStatus == entry.NativeStatus && a.Detail == entry.Detail &&
                a.TargetObservation == entry.TargetObservation);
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
