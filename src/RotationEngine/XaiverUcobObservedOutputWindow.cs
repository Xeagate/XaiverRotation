namespace XaiverRotation.Engine;

/// <summary>Current native damage eligibility is not proof of a hit, nor a future uptime estimate.</summary>
public enum XaiverNativeDamageObservation { Unknown, Eligible, Untargetable, ConfirmedImmune }
public readonly record struct XaiverUcobTrioEvidence(ulong Boss,uint Cast,long CastStart,long CastEnd);

/// <summary>Read-only UCoB P3 native interval observations. No predicted boundary,
/// no action selection, no scheduler, and no effect on phase/ordinal ownership.</summary>
public sealed class XaiverUcobObservedOutputWindow
{
    public const long MaxSampleGapMs=250;
    public enum Status { Unknown, Eligible, VerifiedTrioUntargetable, OtherUntargetable, ConfirmedImmune }
    public readonly record struct ClosedWindow(ulong Boss,long OpenedAt,long LastEligibleAt,long StopObservedAt,
        Status StopKind,XaiverUcobTrioEvidence? Trio,long? ReturnedAt);
    public sealed record Snapshot(Status Current,long SampleAt,long? OpenedAt,
        IReadOnlyList<ClosedWindow> History)
    {
        // Always unknown: a past or currently eligible sample is no guarantee of future damage.
        public long? RemainingUntilStopMs => null;
    }
    private readonly List<ClosedWindow> history=[];
    private long lastSample=-1;
    private ulong actor;
    private long? opened;
    private long lastEligible=-1;
    private int pending=-1;
    private Status state=Status.Unknown;

    public void Reset(){history.Clear();lastSample=-1;actor=0;ClearCurrent();}
    internal void RejectOutOfOrder(){ClearCurrent();lastSample=-1;actor=0;}
    private void ClearCurrent(){opened=null;lastEligible=-1;pending=-1;state=Status.Unknown;}

    public Snapshot Read(long now) => now<lastSample||lastSample<0||now-lastSample>MaxSampleGapMs
        ? new(Status.Unknown,lastSample,null,history.ToArray()) : new(state,lastSample,opened,history.ToArray());

    // Bound and phase come only from the existing native UCoB observer, never a
    // report's actor ID or an elapsed-time guess. "Absent" is unknown.
    internal void Observe(long now,int phase,int previousPhase,ulong bound,XaiverUcobActor? sample,
        XaiverUcobTrioEvidence? trio,bool unavailable)
    {
        if(now<0||now<lastSample){RejectOutOfOrder();return;}
        if(now==lastSample)return; // a repeated frame cannot establish a new boundary
        var freshStep=lastSample>=0&&now-lastSample<=MaxSampleGapMs;
        var continuous=freshStep&&actor==bound;
        if(!continuous)ClearCurrent();
        lastSample=now;
        actor=bound;
        if(phase!=3||unavailable||bound==0||sample is not { Dead:false } boss||
            boss.Oid!=XaiverUcobRaidPreview.Bahamut||boss.Instance!=bound)
        {ClearCurrent();return;}

        var observed=boss.DamageObservation switch
        {
            XaiverNativeDamageObservation.Eligible when boss.Targetable=>Status.Eligible,
            XaiverNativeDamageObservation.ConfirmedImmune when boss.Targetable=>Status.ConfirmedImmune,
            XaiverNativeDamageObservation.Untargetable when !boss.Targetable&&trio is { } t&&t.Boss==bound&&
                t.Cast is >=9954 and <=9959&&t.CastStart>=0&&t.CastEnd>t.CastStart&&
                now>=t.CastEnd-150=>Status.VerifiedTrioUntargetable,
            XaiverNativeDamageObservation.Untargetable when !boss.Targetable=>Status.OtherUntargetable,
            _=>Status.Unknown
        };
        if(observed==Status.Unknown||observed==Status.OtherUntargetable)
        {
            // Show current positive untargetability, but do not attribute it to
            // a trio or make a complete finite interval from uncertain evidence.
            ClearCurrent();state=observed;return;
        }
        if(observed==Status.Eligible)
        {
            bool actualReturn=continuous&&state is Status.VerifiedTrioUntargetable or Status.ConfirmedImmune;
            if(actualReturn&&pending>=0&&pending<history.Count&&history[pending].Boss==bound)
                history[pending]=history[pending] with {ReturnedAt=now};
            if(actualReturn||previousPhase==2&&phase==3&&freshStep)opened=now;
            else if(state!=Status.Eligible)opened=null; // first positive sample after gap is not a known opening
            pending=-1;
            lastEligible=now;
            state=observed;
            return;
        }
        // The next positive stop is finite only AFTER it is observed. Unknown
        // or earlier target loss cannot be reconstructed using a cast-end time.
        if(continuous&&state==Status.Eligible&&opened is long start&&lastEligible>=start&&
            now>lastEligible&&history.Count<16)
        {
            pending=history.Count;
            history.Add(new(bound,start,lastEligible,now,observed,
                observed==Status.VerifiedTrioUntargetable?trio:null,null));
        }
        else if(state==Status.Eligible||!continuous)pending=-1;
        opened=null;
        lastEligible=-1;
        state=observed;
    }
}
