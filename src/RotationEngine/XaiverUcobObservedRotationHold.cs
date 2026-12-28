namespace XaiverRotation.Engine;

/// <summary>Only identity and a genuine native P4→P5 handoff; no skill,
/// timer-based phase advance, or source of new action authority.</summary>
public readonly record struct XaiverUcobRotationTransition(
    ulong Twin, ulong Nael, ulong Bahamut, int Phase, bool AddsDead, bool GoldenConfirmed, long SampleAt)
{
    public bool Valid => Twin != 0 && Nael != 0 && Bahamut != 0 && Twin != Nael &&
        Twin != Bahamut && Nael != Bahamut && Phase is 4 or 5 && SampleAt >= 0;
    public bool SameActors(XaiverUcobRotationTransition other) =>
        Twin == other.Twin && Nael == other.Nael && Bahamut == other.Bahamut;
}

/// <summary>Ordinary rotation has its own strict native scope. This is not
/// the DRK continuous duty grant and cannot re-arm a stopped controller.</summary>
public readonly record struct XaiverUcobRotationScope(XaiverTimelineContext Context,
    uint Entity, uint Level, uint Duty, ulong Character, string Roster)
{
    public bool Valid => Context.IsValid && Context.Territory == 733 &&
        XaiverRoleLab.Find(Context.Job).Capability == XaiverJobCapability.ManualStart &&
        XaiverUcobDrkMitigation.HasKnownTarget(Context.Actor) && Entity != 0 && Level == 70 &&
        Duty == 280 && Character != 0 && !string.IsNullOrEmpty(Roster);
}

public readonly record struct XaiverUcobRotationWitness(XaiverTimelinePlan Plan,
    long PullStart, XaiverUcobRotationTransition Transition)
{
    // Existing playback owns the plan reference and pull epoch. Reference
    // seconds alone never produce a witness.
    public bool SamePull(XaiverUcobRotationWitness other) => ReferenceEquals(Plan,other.Plan) &&
        PullStart == other.PullStart && Transition.SameActors(other.Transition);
    public bool Fresh(long now) => Plan is not null && PullStart >= 0 && Transition.Valid &&
        Transition.SampleAt >= PullStart && now>=Transition.SampleAt && now-Transition.SampleAt<=500;
}

public enum XaiverUcobRotationHoldDecision { None, Wait, Resume, Stop }

/// <summary>Session-local handoff for a previously active ordinary loop.
/// No Start(), action sender or target write exists here.</summary>
public sealed class XaiverUcobObservedRotationHold
{
    private readonly record struct Claim(XaiverUcobRotationScope Scope, XaiverUcobRotationWitness Witness,
        XaiverFloatingMode Mode, bool Area, long Tick);
    private Claim? prior, pending;
    private XaiverUcobRotationWitness? rejectedPull;
    private long suspendedAt=-1, last=-1;
    public bool Pending => pending.HasValue;
    public void Reset() { prior=pending=null; rejectedPull=null; suspendedAt=last=-1; }

    private static bool Allowed(XaiverUcobRotationScope? scope,XaiverUcobRotationWitness? witness,
        XaiverFloatingMode mode,bool authorized,long tick) =>
        authorized && scope is {Valid:true} && witness is {} w && w.Fresh(tick) &&
        mode is XaiverFloatingMode.Auto or XaiverFloatingMode.Manual;

    private static bool Matches(Claim claim,XaiverUcobRotationScope? scope,
        XaiverUcobRotationWitness? witness,XaiverFloatingMode mode,bool area) =>
        scope==claim.Scope && witness is {} w && claim.Witness.SamePull(w) &&
        claim.Mode==mode && claim.Area==area;

    public XaiverUcobRotationHoldDecision Observe(XaiverUcobRotationScope? scope,
        XaiverUcobRotationWitness? witness,XaiverFloatingMode mode,bool area,bool authorized,
        bool activeP4Rotation,bool inCombat,bool cutscene,ulong priorActiveTarget,
        ulong verifiedGoldenSelection,long tick)
    {
        if (pending is {} held)
        {
            if(tick<last || tick-suspendedAt>90_000 ||
                !Allowed(scope,witness,mode,authorized,tick) || !Matches(held,scope,witness,mode,area) ||
                witness is not {} seen || !seen.Transition.AddsDead)
            { Reset(); return XaiverUcobRotationHoldDecision.Stop; }
            last=tick;
            if(cutscene || !inCombat || seen.Transition.Phase!=5 ||
                !seen.Transition.GoldenConfirmed || verifiedGoldenSelection!=held.Witness.Transition.Bahamut)
                return XaiverUcobRotationHoldDecision.Wait;
            Reset();return XaiverUcobRotationHoldDecision.Resume;
        }

        // A prime is only an observation of an already running loop with an
        // actual P4 enemy; no new arm when the player merely selected a mode.
        if(!Allowed(scope,witness,mode,authorized,tick) || witness is not {} current ||
            current.Transition.Phase!=4)
        {
            if(prior is {} lost)rejectedPull=lost.Witness;
            prior=null; return XaiverUcobRotationHoldDecision.None;
        }
        if(rejectedPull is {} rejected)
        {
            if(rejected.SamePull(current))return XaiverUcobRotationHoldDecision.None;
            rejectedPull=null;
        }

        if(current.Transition.AddsDead)
        {
            if(prior is not {} prime || tick<prime.Tick || tick-prime.Tick>500 ||
                !Matches(prime,scope,witness,mode,area) || !activeP4Rotation ||
                (priorActiveTarget!=prime.Witness.Transition.Twin && priorActiveTarget!=prime.Witness.Transition.Nael))
            { prior=null;return XaiverUcobRotationHoldDecision.None; }
            pending=prime;prior=null;suspendedAt=last=tick;
            return XaiverUcobRotationHoldDecision.Wait;
        }
        if(cutscene || !inCombat || !activeP4Rotation ||
            (priorActiveTarget!=current.Transition.Twin && priorActiveTarget!=current.Transition.Nael))
        { prior=null; return XaiverUcobRotationHoldDecision.None; }
        if(prior is {} existing && (!Matches(existing,scope,witness,mode,area) || tick<existing.Tick))
        { rejectedPull=existing.Witness;prior=null;return XaiverUcobRotationHoldDecision.None; }
        prior=new(scope!.Value,current,mode,area,tick);
        return XaiverUcobRotationHoldDecision.None;
    }
}
