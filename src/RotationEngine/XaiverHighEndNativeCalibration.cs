namespace XaiverRotation.Engine;

/// <summary>Read-only opening-cast evidence. This class has no plan, queue,
/// skill policy, target changes, effect listener or runtime authority.</summary>
public sealed class XaiverHighEndNativeCalibration
{
    public readonly record struct Spec(string Encounter,uint Territory,uint ContentFinder,uint BossOid,uint Aid,int Radius,uint AttackType,uint Category,string EventId,string? SyncId,long ReferenceMs)
    {
        // Individually validated source tuples, deliberately NOT registered in the ordinary native event registry.
        public XaiverNativeDamageEventSpec Shape => new(Territory,BossOid,Aid,XaiverNativeDamageKind.Raidwide,50,2,0,Radius,AttackType,Category,true,false,8);
    }
    private static readonly Spec[] Specs =
    [
        new("m9s",1321,1069,0x4ADF,45956,60,5,4,"p1_45956_1","sync-p1-0",6142),
        new("ex75",1362,1116,0x4DC1,50049,40,5,2,"p1_50049_1","sync-p1-0",9887),
        // M11S P1 source has no sync point. Physical AttackType3 is observation only.
        new("m11s",1325,1073,0x4AEC,46086,60,3,3,"p1_46086_1",null,5929),
        // M10S 46520 follows actual HotImpact and later machinery; not the opening primary cast.
        // Do not accept it in this opening-only model or skip those missing phase witnesses.
    ];
    public static Spec? For(uint territory)=>Specs.Where(s=>s.Territory==territory).Select(s=>(Spec?)s).SingleOrDefault();

    public enum Status { Idle, AwaitPrepull, Ready, AwaitFirstCast, ObservedStart, RetainedStart, Invalidated }
    public readonly record struct Actor(ulong Instance,uint Oid,bool Eligible,bool InCombat,bool Casting,uint Aid,
        bool NativeAction,bool ShapeValid,bool Interruptible,ulong Target,long ProgressMs,long DurationMs);
    public readonly record struct Frame(long Tick,uint Territory,uint ContentFinder,ulong LocalActor,bool Safe,bool InCombat,
        IReadOnlyList<Actor> Actors,bool OtherActiveHostile=false);
    public readonly record struct Readbar(Spec Spec,ulong Boss,ulong Target,long Start,long End,long FirstSample,long LastSample);
    public Status State { get; private set; }
    public Spec? Selected {get;private set;}
    public Readbar? Evidence {get;private set;}
    public string Note {get;private set;}="";
    private ulong self,boss;
    private long prior=-1,pull=-1;
    private Actor[] priorActors=[];
    private bool priorCombat,priorCompetitor;
    private const long MaxGap=250,Resample=150,FreshStart=900;

    public bool Prepare(uint territory,uint contentFinder,ulong localActor,bool safe,bool inCombat)
    {
        Reset();
        if(For(territory) is not { } spec||spec.ContentFinder!=contentFinder||localActor==0||!safe||inCombat)
        {Note="只能在對應副本安全脫戰時預備唯讀觀察。";return false;}
        Selected=spec;self=localActor;State=Status.AwaitPrepull;
        Note="等待脫戰的唯一原王實例；不依歷史秒數。";return true;
    }
    public void Reset()
    {
        Selected=null;Evidence=null;State=Status.Idle;Note="";self=boss=0;prior=pull=-1;priorActors=[];priorCombat=priorCompetitor=false;
    }
    private void Fail(string reason)
    {
        State=Status.Invalidated;Evidence=null;Note=reason;
    }
    public void Observe(Frame f)
    {
        if(Selected is not { } spec||State is Status.Idle or Status.Invalidated)return;
        if(f.Territory!=spec.Territory||f.ContentFinder!=spec.ContentFinder||!f.Safe||f.LocalActor!=self)
        {Reset();return;}
        if(f.Tick<0||prior>=0&&f.Tick<prior){Fail("取樣順序異常，不補首輪。");return;}
        if(f.Tick==prior)
        {
            if(priorCombat!=f.InCombat||priorCompetitor!=f.OtherActiveHostile||!priorActors.SequenceEqual(f.Actors))
                Fail("同刻取樣衝突，不校準。");
            return;
        }
        if(prior>=0&&f.Tick-prior>MaxGap&&State!=Status.AwaitPrepull)
        {Fail("取樣中斷，不補首輪。");return;}
        prior=f.Tick;priorActors=f.Actors.ToArray();priorCombat=f.InCombat;priorCompetitor=f.OtherActiveHostile;
        // A retained start remains historical only within this same continuously
        // observed combat. No subsequent phase/cast reuses the first ordinal.
        if(State==Status.RetainedStart)
        {
            if(!f.InCombat){Reset();return;}
            return;
        }
        var candidates=f.Actors.Where(a=>a.Oid==spec.BossOid&&a.Instance!=0).Take(2).ToArray();
        bool valid=candidates.Length==1&&candidates[0].Eligible&&
            f.Actors.Count(a=>a.Instance==candidates[0].Instance)==1&&
            !f.Actors.Any(a=>a.Instance!=candidates[0].Instance&&a.Casting&&a.Aid==spec.Aid)&&!f.OtherActiveHostile;
        if(State==Status.AwaitPrepull)
        {
            if(f.InCombat){Fail("未觀察到安全脫戰原王，不補首輪。");return;}
            if(!valid||candidates[0].InCombat||candidates[0].Casting)return;
            boss=candidates[0].Instance;State=Status.Ready;
            Note="已鎖定脫戰原王，等待本場進戰邊沿。";return;
        }
        if(!f.InCombat&&State is not Status.Ready){Reset();return;}
        if(!valid||candidates[0].Instance!=boss)
        {Fail("原王遺失、換實例或多王讀條歧義，不校準。");return;}
        var a=candidates[0];
        if(State==Status.Ready)
        {
            if(!f.InCombat)
            {
                if(a.Casting||a.InCombat)Fail("脫戰原王已有讀條或進戰，邊沿不明。");
                return;
            }
            if(!a.InCombat){Fail("玩家進戰但原王進戰未確認。");return;}
            pull=f.Tick;State=Status.AwaitFirstCast;
            Note="已觀察本場進戰，等待原王第一個原生讀條。";
        }
        if(!f.InCombat||!a.InCombat){Fail("本場原王戰鬥訊號中斷。");return;}
        bool centered=a.Target==0||a.Target==0xE0000000||a.Target==boss;
        bool exact=a.Casting&&a.Aid==spec.Aid&&a.NativeAction&&a.ShapeValid&&!a.Interruptible&&centered&&
            a.DurationMs is >=4850 and <=5150&&a.ProgressMs>=0&&a.ProgressMs<=a.DurationMs;
        if(State==Status.AwaitFirstCast)
        {
            if(!a.Casting)return;
            if(!exact||a.ProgressMs>FreshStart||f.Tick-a.ProgressMs<pull)
            {Fail("第一個王讀條與首輪來源不符或起點不完整；不套後輪。");return;}
            long start=f.Tick-a.ProgressMs;
            Evidence=new(spec,boss,a.Target,start-pull,start+a.DurationMs-pull,f.Tick-pull,f.Tick-pull);
            State=Status.ObservedStart;
            Note="已觀察第一個實際王讀條；尚無 ActionEffect 命中證據。";return;
        }
        if(State!=Status.ObservedStart||Evidence is not { } read)return;
        long elapsed=f.Tick-pull;
        bool stillSame=exact&&a.Target==read.Target&&Math.Abs(elapsed-a.ProgressMs-read.Start)<=Resample&&
            Math.Abs(a.DurationMs-(read.End-read.Start))<=Resample;
        if(stillSame)
        {
            Evidence=read with{LastSample=elapsed};return;
        }
        if(elapsed>=read.End-Resample&&(!a.Casting||a.Aid!=spec.Aid))
        {
            State=Status.RetainedStart;Note="保留已觀察讀條開始；讀條消失不代表效果命中。";return;
        }
        Fail("讀條中斷、變更或取樣不一致；不以取消讀條補校準。");
    }

    public string? Project(XaiverTimelineDraft draft,XaiverHighEndTimelines.Detail detail)
    {
        if(Evidence is not { } e||State is not (Status.ObservedStart or Status.RetainedStart)||
            XaiverHighEndTimelines.Source(draft) is not { } encounter||encounter.Id!=e.Spec.Encounter||
            detail.PhaseId!="p1"||detail.SourceClock!=e.Spec.Encounter||
            detail.SourceId!=e.Spec.EventId&&detail.SourceId!=e.Spec.SyncId)return null;
        if(draft.Root["Anchors"] is not System.Text.Json.Nodes.JsonArray anchors||
            draft.Root["Entries"] is not System.Text.Json.Nodes.JsonArray entries)return null;
        var phase=anchors.OfType<System.Text.Json.Nodes.JsonObject>().Where(a=>XaiverTimelineDraft.Flag(a,"IsPhaseAnchor")&&
            XaiverTimelineDraft.Text(a,"xaiverHighEndPhase")=="p1").Take(2).ToArray();
        if(phase.Length!=1||!XaiverTimelineDraft.Enabled(phase[0]))return null;
        var matches=entries.OfType<System.Text.Json.Nodes.JsonObject>().Where(row=>
            row["xaiverUltimateCue"] is System.Text.Json.Nodes.JsonObject cue&&
            XaiverTimelineDraft.Text(cue,"factId")==detail.SourceId).Take(2).ToArray();
        if(matches.Length!=1||!XaiverTimelineDraft.Enabled(matches[0])||
            !XaiverTimelineDraft.SameGuid(XaiverTimelineDraft.Text(matches[0],"StartAnchorGuid"),XaiverTimelineDraft.Text(phase[0],"Guid")))return null;
        return $"【本場首輪讀條 {e.Start/1000d:0.###}s】";
    }
}
