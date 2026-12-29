namespace XaiverRotation.Engine;

/// <summary>Session-only authorization, not persisted settings or a skill sender.
/// Roster is an internal identity fingerprint, never UI/log/export material.</summary>
public readonly record struct XaiverDrkContinuousScope(XaiverTimelineContext Context,uint Entity,uint Level,
    uint Duty,string Roster)
{
    public bool Valid => XaiverUcobDrkMitigation.Scope(Context.Job,Context.Territory,Level) &&
        XaiverUcobDrkMitigation.HasKnownTarget(Context.Actor) && Entity!=0 && Duty==280 && !string.IsNullOrEmpty(Roster);
}
public enum XaiverDrkContinuousStage { AwaitInitialIdle, ActivePull, AwaitWipeAfterDeath, AwaitWipeAfterCombatEnd, AwaitRotationAfterWipe, Intermission }
internal enum XaiverDrkContinuousDecision { Hold, Arm, ResetCurrentPull, Revoke }
internal sealed class XaiverDrkContinuousPull(XaiverDrkContinuousScope scope,XaiverTimelinePlan plan,long grant)
{
    internal XaiverDrkContinuousStage Stage { get; private set; }=XaiverDrkContinuousStage.AwaitInitialIdle;
    private long last=grant;
    private long stageSince=grant;
    private long idleAt=-1;
    private bool postWipeIdleObserved;
    internal bool Matches(XaiverDrkContinuousScope? current,XaiverTimelinePlan? loaded,long tick)=>
        current is { Valid:true } actual&&actual==scope&&ReferenceEquals(loaded,plan)&&tick>=last;
    internal static bool Supports(XaiverTimelinePlan? plan)
    {
        if(plan is not { IsUcobDrkStMitigation:true,ReferenceOnly:false,ExecutesOpener:false,Job:32,Territory:733 } ||
            plan.HasJobOptionNodes||plan.HasNativePartyRaidwideIntents||plan.RaidBindings.Count!=0)return false;
        var rows=plan.UcobDrkStAssignments;
        if(rows.All(r=>!r.TeamPlan))
            return plan.UcobDrkReferenceCueCount==68&&plan.UcobDrkChartAnchors.Count==8&&rows.Count==23&&
                rows.Any(XaiverUcobDrkMitigation.IsGoldenSolo);
        // The V4 full profile must contain every team division before its
        // continuous same-duty authorization may be offered.
        if(rows.Any(r=>!r.TeamPlan)||plan.UcobDrkReferenceCueCount!=65||
            plan.UcobDrkChartAnchors.Count!=25||rows.Count is not (25 or 29))return false;
        if(rows.Count==29 && !new[]{1,2}.All(n=>new uint[]{9897,9910}.All(c=>
            rows.Any(r=>XaiverUcobDrkMitigation.IsTeamP4Pair(r)&&r.Ordinal==n&&r.Cast==c&&r.Action==XaiverUcobDrkMitigation.Tbn)&&
            rows.Any(r=>XaiverUcobDrkMitigation.IsTeamP4Big(r)&&r.Ordinal==n&&r.Cast==c))))return false;
        bool Has(int n,uint cast,uint action,XaiverRaidMitigationRecipient recipient)=>
            rows.Any(r=>r.Phase==5&&r.Ordinal==n&&r.Cast==cast&&r.Action==action&&r.Recipient==recipient);
        if(!Enumerable.Range(1,5).All(n=>Has(n,9964,n%2==1?XaiverUcobDrkMitigation.Reprisal:XaiverUcobDrkMitigation.DarkMissionary,
            XaiverRaidMitigationRecipient.Party))||
            !Has(4,9962,XaiverUcobDrkMitigation.LivingDead,XaiverRaidMitigationRecipient.Self))return false;
        foreach(int n in new[]{1,3})
            foreach(uint a in n==1?new uint[]{7531,3634,7393}:new uint[]{3636,7531,3634,7393})
                if(!Has(n,9962,a,XaiverRaidMitigationRecipient.SharedTank))return false;
        return true;
    }
    internal bool MayAwaitWipe=>Stage is XaiverDrkContinuousStage.AwaitWipeAfterDeath or XaiverDrkContinuousStage.AwaitWipeAfterCombatEnd;
    internal bool MayWaitRotation=>Stage is XaiverDrkContinuousStage.AwaitRotationAfterWipe or XaiverDrkContinuousStage.Intermission or XaiverDrkContinuousStage.AwaitWipeAfterDeath or XaiverDrkContinuousStage.AwaitWipeAfterCombatEnd;

    internal bool ConfirmWipe(XaiverDrkContinuousScope? current,XaiverTimelinePlan? loaded,long tick)
    {
        if(!Matches(current,loaded,tick)||Stage==XaiverDrkContinuousStage.AwaitInitialIdle||
            MayAwaitWipe&&tick-stageSince>30_000)return false;
        if(Stage==XaiverDrkContinuousStage.AwaitRotationAfterWipe)
        { // A duplicate true notification must still require another idle sample.
            last=tick;idleAt=-1;postWipeIdleObserved=false;return true;
        }
        Stage=XaiverDrkContinuousStage.AwaitRotationAfterWipe;
        stageSince=last=tick;idleAt=-1;postWipeIdleObserved=false;
        return true;
    }

    internal XaiverDrkContinuousDecision Observe(XaiverDrkContinuousScope? current,XaiverTimelinePlan? loaded,
        bool inCombat,bool alive,bool rotationEnabled,bool recognizedIntermission,long tick)
    {
        if(!Matches(current,loaded,tick))return XaiverDrkContinuousDecision.Revoke;
        last=tick;
        if(Stage==XaiverDrkContinuousStage.AwaitWipeAfterDeath)
            return alive||tick-stageSince>30_000?XaiverDrkContinuousDecision.Revoke:XaiverDrkContinuousDecision.Hold;
        if(Stage==XaiverDrkContinuousStage.AwaitWipeAfterCombatEnd)
            return inCombat||tick-stageSince>30_000?XaiverDrkContinuousDecision.Revoke:XaiverDrkContinuousDecision.Hold;
        if(Stage==XaiverDrkContinuousStage.ActivePull||Stage==XaiverDrkContinuousStage.Intermission)
        {
            if(!alive)
            {
                Stage=XaiverDrkContinuousStage.AwaitWipeAfterDeath;stageSince=tick;
                return XaiverDrkContinuousDecision.ResetCurrentPull;
            }
            if(recognizedIntermission)
            {
                if(Stage!=XaiverDrkContinuousStage.Intermission)stageSince=tick;
                Stage=XaiverDrkContinuousStage.Intermission;
                return tick-stageSince>90_000?XaiverDrkContinuousDecision.Revoke:XaiverDrkContinuousDecision.Hold;
            }
            if(Stage==XaiverDrkContinuousStage.Intermission)
            {
                if(tick-stageSince>90_000)return XaiverDrkContinuousDecision.Revoke;
                if(!rotationEnabled)return XaiverDrkContinuousDecision.Hold;
                Stage=XaiverDrkContinuousStage.ActivePull;
            }
            if(!rotationEnabled)return XaiverDrkContinuousDecision.Revoke;
            if(!inCombat)
            {
                Stage=XaiverDrkContinuousStage.AwaitWipeAfterCombatEnd;stageSince=tick;
                return XaiverDrkContinuousDecision.ResetCurrentPull;
            }
            return XaiverDrkContinuousDecision.Hold;
        }
        if(Stage==XaiverDrkContinuousStage.AwaitRotationAfterWipe)
        {
            if(!alive)return XaiverDrkContinuousDecision.Hold;
            if(!inCombat)
            {
                postWipeIdleObserved=true;
                idleAt=rotationEnabled?tick:-1;
                return XaiverDrkContinuousDecision.Hold;
            }
            if(!postWipeIdleObserved)return XaiverDrkContinuousDecision.Hold; // old combat flag after confirmed wipe
            if(!rotationEnabled||idleAt<0||tick-idleAt>500)return XaiverDrkContinuousDecision.Revoke;
        }
        else
        {
            if(!alive||!rotationEnabled||recognizedIntermission)return XaiverDrkContinuousDecision.Revoke;
            if(!inCombat){idleAt=tick;return XaiverDrkContinuousDecision.Hold;}
            if(idleAt<0||tick-idleAt>500)return XaiverDrkContinuousDecision.Revoke;
        }
        Stage=XaiverDrkContinuousStage.ActivePull;stageSince=tick;idleAt=-1;
        return XaiverDrkContinuousDecision.Arm;
    }
}

/// <summary>Only an explicit load/apply creates this inert intent. Bind the duty's
/// complete native roster before granting a live lease. ContentId never leaves memory.</summary>
public readonly record struct XaiverDrkLoadContext(ulong ContentId,uint Job,uint Territory,uint Duty,
    bool LoggedIn,bool Blocked,bool Transitioning,uint Level=0)
{
    public bool InDuty => Territory == 733 && Duty == 280;
    public bool CanRequest => LoggedIn && !Blocked && !Transitioning && ContentId != 0 && Job == 32 &&
        Territory != 0 && (Duty == 0 || InDuty && Level==70);
}
internal enum XaiverDrkPendingDecision { Hold, Bind, Revoke }
internal sealed class XaiverDrkPendingLoad(XaiverDrkLoadContext origin, XaiverTimelinePlan plan, long grant)
{
    private long last = grant;
    private bool arrived = origin.InDuty;
    private XaiverDrkContinuousScope? bound;
    internal bool AllowsTerritoryChange(uint territory)
    {
        if(territory==733) { arrived=true;return true; }
        return !arrived && territory==origin.Territory;
    }
    internal XaiverDrkPendingDecision Observe(XaiverDrkLoadContext current, XaiverDrkContinuousScope? scope,
        XaiverTimelinePlan? loaded,long tick)
    {
        if (!ReferenceEquals(loaded,plan) || tick < last || !current.LoggedIn || current.Blocked ||
            current.ContentId != origin.ContentId && !(current.Transitioning && current.ContentId == 0))
            return XaiverDrkPendingDecision.Revoke;
        last=tick;
        if (current.Transitioning) return XaiverDrkPendingDecision.Hold;
        if (current.Job != 32) return XaiverDrkPendingDecision.Revoke;
        if (!current.InDuty)
            return !arrived && current.Duty == 0 && current.Territory == origin.Territory
                ? XaiverDrkPendingDecision.Hold : XaiverDrkPendingDecision.Revoke;
        arrived=true;
        if(current.Level!=70)return XaiverDrkPendingDecision.Revoke;
        if (scope is not { Valid:true } actual)
            return bound.HasValue ? XaiverDrkPendingDecision.Revoke : XaiverDrkPendingDecision.Hold;
        if (bound.HasValue && bound.Value != actual) return XaiverDrkPendingDecision.Revoke;
        bound=actual;
        return XaiverDrkPendingDecision.Bind;
    }
}

// A scoped cutscene pauses the existing armed ordinary controller. This is
// never an authorization to start a stopped controller or replay an opener.
public enum XaiverDrkIntermissionRotationDecision { None, Wait, Resume, Stop }
public sealed class XaiverDrkIntermissionRotationHold
{
    private XaiverDrkContinuousScope? scope;
    private XaiverTimelinePlan? plan;
    public bool Pending => scope.HasValue;
    public void Reset() { scope=null;plan=null; }
    public bool Suspend(XaiverDrkContinuousScope? current, XaiverTimelinePlan? loaded,
        XaiverDrkContinuousStage? stage,bool modeEnabled,bool alive,bool controlsVisible,bool armedSameContext)
    {
        if(current is not { Valid:true } verified || loaded is null ||
            stage!=XaiverDrkContinuousStage.Intermission || !modeEnabled || !alive ||
            !controlsVisible || !armedSameContext ||
            Pending && (scope!=verified || !ReferenceEquals(plan,loaded))) return false;
        scope=verified;plan=loaded;
        return true;
    }

    public XaiverDrkIntermissionRotationDecision Observe(XaiverDrkContinuousScope? current,
        XaiverTimelinePlan? loaded,XaiverDrkContinuousStage? stage,bool modeEnabled,bool alive,
        bool controlsVisible,bool armedSameContext,bool inCombat,bool verifiedTarget)
    {
        if(!Pending)return XaiverDrkIntermissionRotationDecision.None;
        if(current!=scope || !ReferenceEquals(loaded,plan) ||
            stage is not (XaiverDrkContinuousStage.Intermission or XaiverDrkContinuousStage.ActivePull) ||
            !modeEnabled || !alive || !controlsVisible || !armedSameContext)
        {
            Reset();return XaiverDrkIntermissionRotationDecision.Stop;
        }
        if(stage!=XaiverDrkContinuousStage.ActivePull || !inCombat || !verifiedTarget)
            return XaiverDrkIntermissionRotationDecision.Wait;
        Reset();return XaiverDrkIntermissionRotationDecision.Resume;
    }
}
