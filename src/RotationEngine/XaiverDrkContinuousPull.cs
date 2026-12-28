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
    internal static bool Supports(XaiverTimelinePlan? plan)=>plan is { IsUcobDrkStMitigation:true,ReferenceOnly:false,ExecutesOpener:false,
        Job:32,Territory:733,UcobDrkReferenceCueCount:68,UcobDrkChartAnchors.Count:8,UcobDrkStAssignments.Count:23 } &&
        plan.UcobDrkStAssignments.Any(XaiverUcobDrkMitigation.IsGoldenSolo)&&
        !plan.HasJobOptionNodes&&!plan.HasNativePartyRaidwideIntents&&plan.RaidBindings.Count==0;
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
