using System.Text.Json;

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
    public sealed record Report(int Schema,uint Territory,uint ContentFinder,CaptureState State,StopReason StoppedBy,IReadOnlyList<Row> Rows);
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
    public bool Active=>State is CaptureState.AwaitPrepull or CaptureState.Ready or CaptureState.Recording;
    private readonly List<Row> rows=[];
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
        rows.Clear();tokens.Clear();previousActors.Clear();roster.Clear();seenIdentity.Clear();previousStatus.Clear();
        firstPrimarySeen=firstPrimaryUncertain=priorOther=false;StoppedBy=StopReason.None;State=CaptureState.AwaitPrepull;return true;
    }
    public void Stop(StopReason reason=StopReason.Manual)
    {
        if(!Active)return;
        StoppedBy=reason;State=CaptureState.Stopped;
        // Drop raw consistency keys when stopped; the anonymized rows remain in RAM.
        tokens.Clear();previousActors.Clear();roster.Clear();seenIdentity.Clear();previousStatus.Clear();
        local=primary=0;
    }
    public string Export()=>JsonSerializer.Serialize(new Report(1,Territory,ContentFinder,State,StoppedBy,rows.ToArray()));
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
