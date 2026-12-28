using System.Text.Json;
using System.Text.Json.Serialization;

namespace XaiverRotation.Engine;

/// <summary>Manually prepared, one-pull, passive observation export. Raw identity is
/// only an in-memory consistency key; exported rows use pull-local anonymous tokens.
/// No phase authority, ActionEffect, action selection, save, send or automatic export.</summary>
public sealed class XaiverPhaseEvidenceCapture
{
    public enum CaptureState { Idle, AwaitPrepull, Ready, Recording, Stopped }
    public enum StopReason { None, Manual, Scope, Roster, MissingPrepull, Gap, Ambiguous, Duration, Capacity, Wipe, Exception, CombatEnded }
    public enum Kind { Pull, FirstSeen, Missing, TargetableRise, TargetableFall, ReadbarObserved, ReadbarDisappeared, StatusPresent, StatusAbsent, StatusParamChanged, UnlistedPrimaryReadbar, PrimaryTankTarget, PartyMember, UnlistedActiveHostile }
    public readonly record struct Status(uint Id,uint Param);
    public sealed record Party(ulong Object,uint Entity,uint MemberEntity,uint Job,bool Alive,bool Friendly,IReadOnlyList<Status> Statuses);
    public sealed record Actor(ulong Object,uint Entity,uint Oid,bool Identity,bool Alive,bool InCombat,bool Targetable,
        bool Casting,uint Aid,bool Native,bool ShapeValid,bool Interruptible,ulong Target,long ProgressMs,long DurationMs,IReadOnlyList<Status> Statuses);
    public sealed record Frame(long Tick,uint Territory,uint ContentFinder,ulong Local,bool Safe,bool InCombat,bool Alliance,
        IReadOnlyList<Party> Party,IReadOnlyList<Actor> Actors,bool OtherActiveHostile=false);
    // Export DTOs explicitly contain no raw actors, names, positions, arbitrary strings, clocks or actions to use.
    public readonly record struct Row(long Ms,Kind Event,int Token=0,uint Oid=0,uint Aid=0,uint Sid=0,uint Param=0,
        long ProgressMs=0,long DurationMs=0,bool? Positive=null,int TargetToken=0,bool? Targetable=null,bool? Native=null,bool? Interruptible=null,
        bool? ShapeMatch=null,bool? Tank=null,bool? Local=null);
    public enum ActKind { CastOnly, CastCorroborated, EffectAnnouncement, StatusGain, StatusLose, HeadMarker, MapEffect }
    public readonly record struct ActRow(long Ms,ActKind Event,int Token=0,uint Oid=0,uint Id=0,uint Value=0,
        long DurationMs=0,int TargetToken=0,bool? TargetAgrees=null,long? NativeStartMs=null);
    public sealed record Report(int Schema,uint Territory,uint ContentFinder,CaptureState State,StopReason StoppedBy,IReadOnlyList<Row> Rows,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<ActRow>? ActRows=null);
    public const int Limit=512;
    public const long MaxDurationMs=180_000,MaxGapMs=250;
    public static bool Supports(uint territory,uint finder)=> (territory,finder) is (1321,1069) or (1323,1071);
    public static bool ActorAllowed(uint territory,uint oid)=>territory switch
    {
        1321=>oid is 0x4ADF or 0x233C or 0x4C2F or 0x4AE0,
        1323=>oid is 0x4B57 or 0x4B58 or 0x233C,
        _=>false,
    };
    public static bool AidAllowed(uint territory,uint aid)=>territory switch
    {
        1321=>aid is 45956 or 45914 or 45951 or 45952 or 45898 or 45940 or 45941 or 45942 or 45955 or
            45926 or 45875 or 46853 or 46854 or 45927 or 45928 or 45929 or 45930 or 45886,
        1323=>aid is 46518 or 46522 or 46528 or 46530 or 46537 or 46520 or 46539 or 46541 or 46540 or 46519 or 46521,
        _=>false,
    };
    public static bool StatusAllowed(uint territory,uint oid,uint sid)=>territory==1321&&
        (oid==0&&sid==4729||oid==0x4ADF&&sid==4727||oid==0x4C2F&&sid==1957);
    public static bool HotImpactShape(uint oid,uint aid,uint row,float total,bool native,bool interruptible,
        bool pvp,bool player,bool ground,uint category,int cast100ms,int castType,int range,int radius,uint attack,bool self,bool hostile)=>
        oid==0x4B57&&aid==46518&&row==46518&&native&&!interruptible&&!pvp&&!player&&!ground&&category==3&&
        cast100ms==50&&castType==2&&range==100&&radius==6&&attack==3&&!self&&hostile&&float.IsFinite(total)&&Math.Abs(total-5f)<=.15f;

    public CaptureState State {get;private set;}
    public StopReason StoppedBy {get;private set;}
    public uint Territory {get;private set;}
    public uint ContentFinder {get;private set;}
    public int Count=>rows.Count;
    public int ActCount=>actRows.Count;
    public int ActCorroborated=>actRows.Count(r=>r.Event==ActKind.CastCorroborated);
    public const int ActLimit=128;
    public bool Active=>State is CaptureState.AwaitPrepull or CaptureState.Ready or CaptureState.Recording;
    private readonly List<Row> rows=[];
    private readonly List<ActRow> actRows=[];
    private readonly List<(XaiverActPhaseEvidence.Event Event,long Ms,int Token,uint Oid,int TargetToken)> pendingAct=[];
    private readonly List<XaiverActPhaseEvidence.Event> actSeen=[];
    private XaiverActSelfStatus.Scope? actScope;
    private DateTimeOffset? pullUtc;
    private readonly Dictionary<ulong,int> tokens=[];
    private readonly Dictionary<ulong,Actor> previousActors=[];
    private readonly Dictionary<ulong,Party> roster=[];
    private readonly Dictionary<ulong,(uint Entity,uint Oid)> seenIdentity=[];
    private readonly Dictionary<ulong,Dictionary<uint,uint>> previousStatus=[];
    private ulong local,primary;
    private long prepared=-1,pull=-1,previous=-1;
    private bool firstPrimarySeen,firstPrimaryUncertain,priorOther;
    private uint PrimaryOid=>Territory==1321?0x4ADFu:0x4B57u;
    private static bool Known(ulong id)=>id is not (0 or 0xE0000000);
    public bool Prepare(uint territory,uint finder,ulong owner,bool safe,bool inCombat,long now)
    {
        if(!Supports(territory,finder)||!Known(owner)||!safe||inCombat||now<0)return false;
        Territory=territory;ContentFinder=finder;local=owner;primary=0;prepared=now;pull=previous=-1;
        rows.Clear();actRows.Clear();ClearActPending();pullUtc=null;tokens.Clear();previousActors.Clear();roster.Clear();seenIdentity.Clear();previousStatus.Clear();
        firstPrimarySeen=firstPrimaryUncertain=priorOther=false;StoppedBy=StopReason.None;State=CaptureState.AwaitPrepull;return true;
    }
    public void Stop(StopReason reason=StopReason.Manual)
    {
        if(!Active)return;
        StoppedBy=reason;State=CaptureState.Stopped;
        // Drop raw consistency keys when stopped; the anonymized rows remain in RAM.
        tokens.Clear();previousActors.Clear();roster.Clear();seenIdentity.Clear();previousStatus.Clear();
        local=primary=0;ClearActPending();pullUtc=null;
    }
    public string Export()=>JsonSerializer.Serialize(new Report(actRows.Count==0?1:2,Territory,ContentFinder,State,StoppedBy,
        rows.ToArray(),actRows.Count==0?null:actRows.ToArray()));
    public void InvalidateAct()=>ClearActPending();
    private void ClearActPending(){pendingAct.Clear();actSeen.Clear();actScope=null;}
    private void AddAct(ActRow row)
    {
        if(actRows.Count<ActLimit&&!actRows.Contains(row))actRows.Add(row);
    }
    private (int Token,uint Oid) ResolveActActor(uint entity)
    {
        var actors=previousActors.Values.Where(a=>a.Entity==entity&&a.Identity&&a.Alive).Take(2).ToArray();
        if(actors.Length==1&&tokens.TryGetValue(actors[0].Object,out int token))return(token,actors[0].Oid);
        var party=roster.Values.Where(p=>p.Entity==entity).Take(2).ToArray();
        return party.Length==1&&tokens.TryGetValue(party[0].Object,out token)?(token,0u):(0,0u);
    }
    /// <summary>Only during the same explicitly prepared native pull. No clock/skill mutation.
    /// Match unique named-source IDs to already observed native actors; retain anonymous tokens only in the report.</summary>
    public void ObserveAct(long tick,DateTimeOffset utcNow,XaiverActLiveSession.Snapshot? snapshot)
    {
        if(State!=CaptureState.Recording||tick<pull||tick-pull>MaxDurationMs)return;
        pullUtc??=utcNow.AddMilliseconds(pull-tick);
        if(snapshot is not {Link:XaiverActLiveSession.LinkState.Receiving,StatusScope:{ } scope}||
            scope.Territory!=Territory||!roster.TryGetValue(local,out var me)||me.Entity!=scope.EntityId)
        {ClearActPending();return;}
        if(!ReferenceEquals(actScope,scope)){ClearActPending();actScope=scope;}
        actSeen.RemoveAll(e=>utcNow-e.At>XaiverActPhaseEvidence.Lifetime);
        if(snapshot.PhaseEvents is { } events)
        foreach(var e in events)
        {
            if(e.At<pullUtc.Value||e.At<scope.ValidSince||utcNow-e.At>XaiverActPhaseEvidence.Lifetime||
                e.At-utcNow>TimeSpan.FromMilliseconds(250)||actSeen.Any(x=>XaiverActPhaseEvidence.Same(x,e)))continue;
            long ms=(long)Math.Round((e.At-pullUtc.Value).TotalMilliseconds);
            if(ms<0||ms>tick-pull+250||ms>MaxDurationMs)continue;
            var actor=ResolveActActor(e.Source);var target=ResolveActActor(e.Target);
            if(e.Type is XaiverActPhaseEvidence.Kind.Cast or XaiverActPhaseEvidence.Kind.EffectAnnouncement)
            {
                if(actor.Token==0||actor.Oid==0||!AidAllowed(Territory,e.Id))continue;
                if(e.Type==XaiverActPhaseEvidence.Kind.Cast)
                {
                    if(pendingAct.Count>=ActLimit)continue;
                    pendingAct.Add((e,ms,actor.Token,actor.Oid,target.Token));
                    AddAct(new(ms,ActKind.CastOnly,actor.Token,actor.Oid,e.Id,DurationMs:e.DurationMs,TargetToken:target.Token));
                }
                else AddAct(new(ms,ActKind.EffectAnnouncement,actor.Token,actor.Oid,e.Id));
            }
            else if(e.Type is XaiverActPhaseEvidence.Kind.StatusGain or XaiverActPhaseEvidence.Kind.StatusLose)
            {
                if(target.Token==0||!StatusAllowed(Territory,target.Oid,e.Id))continue;
                AddAct(new(ms,e.Type==XaiverActPhaseEvidence.Kind.StatusGain?ActKind.StatusGain:ActKind.StatusLose,
                    target.Token,target.Oid,e.Id));
            }
            else if(e.Type==XaiverActPhaseEvidence.Kind.HeadMarker&&Territory==1321&&target.Token!=0&&target.Oid==0)
                AddAct(new(ms,ActKind.HeadMarker,target.Token,Id:e.Id));
            else if(e.Type==XaiverActPhaseEvidence.Kind.MapEffect&&Territory==1321)
                AddAct(new(ms,ActKind.MapEffect,Id:e.Id,Value:e.Value));
            else continue;
            if(actSeen.Count>=ActLimit)actSeen.RemoveAt(0);
            actSeen.Add(e);
        }
        foreach(var c in pendingAct.ToArray())
        {
            if(utcNow-c.Event.At>XaiverActPhaseEvidence.Lifetime){pendingAct.Remove(c);continue;}
            var candidates=rows.Where(r=>r.Event==Kind.ReadbarObserved&&r.Token==c.Token&&r.Oid==c.Oid&&
                r.Aid==c.Event.Id&&r.Native==true&&r.Positive==true&&Math.Abs(r.Ms-r.ProgressMs-c.Ms)<=1000&&
                Math.Abs(r.DurationMs-c.Event.DurationMs)<=250).Take(2).ToArray();
            if(candidates.Length!=1)continue;
            var n=candidates[0];bool? agrees=n.TargetToken>0&&c.TargetToken>0?n.TargetToken==c.TargetToken:null;
            if(agrees==false)continue;
            AddAct(new(c.Ms,ActKind.CastCorroborated,c.Token,c.Oid,c.Event.Id,DurationMs:c.Event.DurationMs,
                TargetToken:c.TargetToken,TargetAgrees:agrees,NativeStartMs:n.Ms-n.ProgressMs));
            pendingAct.Remove(c);
        }
    }
    private int Token(ulong id)
    {
        if(!tokens.TryGetValue(id,out int token))
        {if(tokens.Count>=128){Stop(StopReason.Capacity);return 0;}tokens[id]=token=tokens.Count+1;}
        return token;
    }
    private void Add(Row row)
    {
        if(!Active)return;
        if(rows.Count>=Limit){Stop(StopReason.Capacity);return;}
        rows.Add(row);
    }
    private static bool PartyValid(Frame f)=>!f.Alliance&&f.Party.Count==8&&f.Party.All(p=>
        Known(p.Object)&&Known(p.Entity)&&p.Entity==p.MemberEntity&&p.Job!=0&&p.Alive&&p.Friendly)&&
        f.Party.Select(p=>p.Object).Distinct().Count()==8&&f.Party.Select(p=>p.Entity).Distinct().Count()==8&&
        f.Party.Count(p=>p.Object==f.Local)==1&&f.Party.Count(p=>XaiverTankDefensePolicy.Supported(p.Job))==2;
    private bool SameRoster(Frame f)=>roster.Count==8&&f.Party.All(p=>roster.TryGetValue(p.Object,out var old)&&
        old.Entity==p.Entity&&old.Job==p.Job);
    private static bool Fresh(Actor a)=>a.ProgressMs>=0&&a.ProgressMs<=900&&a.ProgressMs<=a.DurationMs&&a.DurationMs>0&&a.DurationMs<=60_000;
    private static bool SameRead(Actor previous,Actor current,long delta)=>previous.Casting&&current.Casting&&
        previous.Aid==current.Aid&&previous.Native==current.Native&&previous.Target==current.Target&&
        Math.Abs(current.DurationMs-previous.DurationMs)<=150&&
        Math.Abs(current.ProgressMs-previous.ProgressMs-delta)<=150&&current.ProgressMs>=0;
    private void Statuses(long at,ulong actor,uint oid,IReadOnlyList<Status> statuses)
    {
        var allowed=statuses.Where(x=>StatusAllowed(Territory,oid,x.Id)).ToArray();
        if(allowed.GroupBy(x=>x.Id).Any(g=>g.Count()!=1)){Stop(StopReason.Ambiguous);return;}
        var token=Token(actor);
        var now=allowed.ToDictionary(x=>x.Id,x=>x.Param);
        if(previousStatus.TryGetValue(actor,out var old))
        {
            foreach(var status in old.Keys.Except(now.Keys))Add(new(at,Kind.StatusAbsent,token,oid,Sid:status));
            foreach(var status in now)
                if(!old.TryGetValue(status.Key,out uint param))Add(new(at,Kind.StatusPresent,token,oid,Sid:status.Key,Param:status.Value));
                else if(param!=status.Value)Add(new(at,Kind.StatusParamChanged,token,oid,Sid:status.Key,Param:status.Value));
        }
        else foreach(var status in now)Add(new(at,Kind.StatusPresent,token,oid,Sid:status.Key,Param:status.Value));
        if(Active)previousStatus[actor]=now;
    }
    public void Observe(Frame f)
    {
        if(!Active)return;
        if(!f.Safe||f.Territory!=Territory||f.ContentFinder!=ContentFinder||f.Local!=local)
        {Stop(StopReason.Scope);return;}
        if(f.Tick<prepared||previous>=0&&(f.Tick<=previous||f.Tick-previous>MaxGapMs))
        {Stop(StopReason.Gap);return;}
        if(f.Tick-prepared>MaxDurationMs){Stop(StopReason.Duration);return;}
        if(!PartyValid(f)){Stop(StopReason.Roster);return;}
        if(roster.Count==0)foreach(var p in f.Party)roster[p.Object]=p;
        else if(!SameRoster(f)){Stop(StopReason.Roster);return;}
        if(f.Actors.Count>96){Stop(StopReason.Capacity);return;}
        if(f.Actors.Any(a=>!ActorAllowed(Territory,a.Oid)||!Known(a.Object)||!Known(a.Entity))||
            f.Actors.GroupBy(a=>a.Object).Any(g=>g.Count()>1)||
            f.Actors.GroupBy(a=>a.Entity).Any(g=>g.Count()>1)||
            f.Actors.Any(a=>roster.ContainsKey(a.Object)))
        {Stop(StopReason.Ambiguous);return;}
        long delta=previous<0?0:f.Tick-previous;previous=f.Tick;
        var bosses=f.Actors.Where(a=>a.Oid==PrimaryOid).Take(2).ToArray();
        if(State==CaptureState.AwaitPrepull)
        {
            if(f.InCombat){Stop(StopReason.MissingPrepull);return;}
            if(bosses.Length==1&&bosses[0] is {Identity:true,Alive:true,Targetable:true,InCombat:false,Casting:false}&&!f.OtherActiveHostile)
            {primary=bosses[0].Object;State=CaptureState.Ready;}
            return;
        }
        if(State==CaptureState.Ready)
        {
            if(bosses.Length!=1||bosses[0].Object!=primary||!bosses[0].Identity||!bosses[0].Alive||
               (!f.InCombat&&(bosses[0].Casting||bosses[0].InCombat||f.OtherActiveHostile)))
            {Stop(StopReason.MissingPrepull);return;}
            if(!f.InCombat)return;
            if(!bosses[0].InCombat){Stop(StopReason.MissingPrepull);return;}
            pull=f.Tick;State=CaptureState.Recording;
            foreach(var p in f.Party)
                Add(new(0,Kind.PartyMember,Token(p.Object),Tank:XaiverTankDefensePolicy.Supported(p.Job),Local:p.Object==local));
            Add(new(0,Kind.Pull,Token(primary),PrimaryOid));
        }
        if(!f.InCombat){Stop(StopReason.CombatEnded);return;}
        if(f.Tick-pull>MaxDurationMs){Stop(StopReason.Duration);return;}
        long at=f.Tick-pull;
        if(f.OtherActiveHostile!=priorOther){Add(new(at,Kind.UnlistedActiveHostile,Positive:f.OtherActiveHostile));priorOther=f.OtherActiveHostile;}
        if(bosses.Length!=1||bosses[0].Object!=primary||!bosses[0].Identity||!bosses[0].Alive||f.OtherActiveHostile)
            firstPrimaryUncertain=true;
        foreach(var p in f.Party)
        {Statuses(at,p.Object,0,p.Statuses);if(!Active)return;}
        foreach(var old in previousActors.Values.Where(a=>!f.Actors.Any(n=>n.Object==a.Object)).ToArray())
        {
            Add(new(at,Kind.Missing,Token(old.Object),old.Oid));
            // Missing actor is not a despawn, cast finish, status loss or targetable fall.
            previousActors.Remove(old.Object);previousStatus.Remove(old.Object);
        }
        foreach(var a in f.Actors)
        {
            if(!Active)return;
            if(seenIdentity.TryGetValue(a.Object,out var known)&&(known.Entity!=a.Entity||known.Oid!=a.Oid))
            {Stop(StopReason.Ambiguous);return;}
            if(seenIdentity.Any(kv=>kv.Key!=a.Object&&kv.Value.Entity==a.Entity))
            {Stop(StopReason.Ambiguous);return;}
            seenIdentity[a.Object]=(a.Entity,a.Oid);
            int token=Token(a.Object);if(!Active)return;
            bool had=previousActors.TryGetValue(a.Object,out var old);
            if(!had)Add(new(at,Kind.FirstSeen,token,a.Oid,Positive:a.Identity&&a.Alive,Targetable:a.Identity&&a.Alive?a.Targetable:null));
            else if(old!.Identity&&a.Identity&&old.Alive&&a.Alive&&old.Targetable!=a.Targetable)
                Add(new(at,a.Targetable?Kind.TargetableRise:Kind.TargetableFall,token,a.Oid));
            if(had&&old!.Casting&&(!a.Casting||!SameRead(old,a,delta))&&AidAllowed(Territory,old.Aid))
                Add(new(at,Kind.ReadbarDisappeared,token,a.Oid,old.Aid));
            if(a.Casting&&(!had||!SameRead(old!,a,delta)))
            {
                bool allowed=AidAllowed(Territory,a.Aid);
                if(allowed)
                {
                    int target=roster.ContainsKey(a.Target)?Token(a.Target):a.Target==a.Object?token:0;
                    Add(new(at,Kind.ReadbarObserved,token,a.Oid,a.Aid,ProgressMs:Math.Clamp(a.ProgressMs,-1,60_000),
                        DurationMs:Math.Clamp(a.DurationMs,0,60_000),Positive:a.Identity&&a.Alive&&a.Native&&Fresh(a)&&at>=a.ProgressMs,TargetToken:target,
                        Native:a.Native,Interruptible:a.Interruptible,ShapeMatch:Territory==1323&&a.Aid==46518?a.ShapeValid:null));
                    if(Territory==1323&&a.Object==primary&&!firstPrimarySeen&&!firstPrimaryUncertain&&
                        a.Aid==46518&&a.ShapeValid&&a.Native&&!a.Interruptible&&a.Identity&&a.InCombat&&a.Alive&&
                        a.Targetable&&Fresh(a)&&a.DurationMs is >=4850 and <=5150&&at>=a.ProgressMs&&
                        bosses.Length==1&&!f.OtherActiveHostile&&
                        !f.Actors.Any(n=>n.Object!=primary&&n.Casting&&n.Aid==46518)&&
                        f.Party.SingleOrDefault(p=>p.Object==a.Target) is { } p&&XaiverTankDefensePolicy.Supported(p.Job))
                        Add(new(at,Kind.PrimaryTankTarget,token,a.Oid,a.Aid,ProgressMs:a.ProgressMs,DurationMs:a.DurationMs,
                            Positive:true,TargetToken:target));
                }
                else if(a.Object==primary)Add(new(at,Kind.UnlistedPrimaryReadbar,token,a.Oid));
                if(a.Object==primary)firstPrimarySeen=true;
            }
            if(a.Identity&&a.Alive)Statuses(at,a.Object,a.Oid,a.Statuses);
            else previousStatus.Remove(a.Object);
            if(Active)previousActors[a.Object]=a;
        }
    }
}
