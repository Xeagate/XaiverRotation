namespace XaiverRotation.Engine;

public enum XaiverDsrRescueStage { Stopped, WaitingForSpear, WaitingForSpearTerminal, WaitingForThordan, P5Available, RewindFailed }
public readonly record struct XaiverDsrRescueActor(ulong Id, uint Oid, bool Targetable, bool Dead, bool ObservedDestroyed = false);

/// <summary>Offline evidence for the DSR rescue/P5 handoff, not a runtime or action gate.
/// An outer encounter state must verify entry to rescue. No absence, cast, or timer substitutes for evidence.</summary>
public sealed class XaiverDsrRescueEvidence
{
    // Proven identities: PR a2caabed... DSW2 encounter L538-L544, Endwalker catalog L17.
    public const uint Spear = 0x2E22, ThordanP5 = XaiverDsrRaidPreview.ThordanP5, Checkpoint = XaiverDsrRaidPreview.Thordan;
    private ulong generation, stamp, spear;
    private bool sessionOpen;

    public XaiverDsrRescueStage Stage { get; private set; }
    public ulong ThordanInstance { get; private set; }

    public bool BeginAfterVerifiedRescueEntry(uint territory, ulong pull)
    {
        if (territory != XaiverDsrRaidPreview.Territory || pull == 0 || pull <= generation) return false;
        generation = pull;
        Reset();
        sessionOpen = true;
        Stage = XaiverDsrRescueStage.WaitingForSpear;
        return true;
    }

    public void Reset()
    {
        sessionOpen = false;
        stamp = spear = ThordanInstance = 0;
        Stage = XaiverDsrRescueStage.Stopped;
    }

    public void Observe(ulong pull, ulong sequence, IReadOnlyList<XaiverDsrRescueActor> actors)
    {
        if (!sessionOpen || pull != generation || sequence == 0 || sequence <= stamp) return;
        stamp = sequence;
        if (Stage is XaiverDsrRescueStage.Stopped or XaiverDsrRescueStage.RewindFailed or XaiverDsrRescueStage.P5Available)
            return;
        // A positively witnessed alive and targetable checkpoint actor blocks rescue completion.
        // Same-pull absence or a dead stale object is not reappearance.
        if (actors.Any(a => a.Id != 0 && a.Oid == Checkpoint && a.Targetable && !a.Dead && !a.ObservedDestroyed))
        {
            Stage = XaiverDsrRescueStage.RewindFailed;
            return;
        }
        if (Stage == XaiverDsrRescueStage.WaitingForSpear)
        {
            var ready = actors.Where(a => a.Id != 0 && a.Oid == Spear && a.Targetable && !a.Dead && !a.ObservedDestroyed)
                .Select(a => a.Id).Distinct().Take(2).ToArray();
            if (ready.Length != 1 || actors.Any(a => a.Id == ready[0] && a.Oid == Spear && (a.Dead || a.ObservedDestroyed)))
                return;
            spear = ready[0];
            Stage = XaiverDsrRescueStage.WaitingForSpearTerminal;
            return;
        }
        if (Stage == XaiverDsrRescueStage.WaitingForSpearTerminal)
        {
            if (actors.Any(a => a.Id == spear && a.Oid == Spear && (a.Dead || a.ObservedDestroyed)) &&
                !actors.Any(a => a.Id == spear && a.Oid == Spear && !a.Dead && !a.ObservedDestroyed))
                Stage = XaiverDsrRescueStage.WaitingForThordan;
            return;
        }
        var candidate = actors.Where(a => a.Id != 0 && a.Oid == ThordanP5 && a.Targetable && !a.Dead && !a.ObservedDestroyed)
            .Select(a => a.Id).Distinct().Take(2).ToArray();
        if (candidate.Length != 1 ||
            actors.Any(a => a.Id == candidate[0] && a.Oid == ThordanP5 && (!a.Targetable || a.Dead || a.ObservedDestroyed)))
            return;
        ThordanInstance = candidate[0];
        Stage = XaiverDsrRescueStage.P5Available;
    }
}
