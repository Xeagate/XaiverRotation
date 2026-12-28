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
    public enum NextStatus { None, Estimated, Expired, ObservedStart, RetainedStart, Invalidated, UnverifiedCandidate }
    public readonly record struct NextSpec(uint Territory,uint Aid,string SyncId,long ReferenceMs,long BeforeMs,long AfterMs,
        uint TransitionOid,uint TransitionCast,uint FallbackCast,bool NativeVisualVerified,string SourceHash)
    {
        // M9's visual readbar is not a damage action. Keep its exact Action row
        // outside the native damage registry and never project the helper effect.
        public bool MatchVisual(uint territory,uint boss,uint aid,float total,uint row,bool pvp,bool player,bool ground,
            uint category,int cast100ms,int castType,int range,int radius,uint attack,bool self,bool hostile)=>
            NativeVisualVerified&&Territory==territory&&aid==Aid&&row==Aid&&!pvp&&!player&&!ground&&
            float.IsFinite(total)&&Math.Abs(total-VisualDurationMs/1000f)<=.15f&&
            (territory==1321?boss==0x4ADF&&category==4:territory==1362&&boss==0x4DC1&&category==3)&&
            cast100ms==VisualDurationMs/100&&castType==1&&range==0&&radius==0&&attack==0&&self&&!hostile;
        public long VisualDurationMs=>Territory==1362?7000:3000;
        public bool IsBoundary(uint oid,bool targetable,uint cast)=>oid==TransitionOid&&targetable||
            cast==TransitionCast||cast==FallbackCast;
    }
    // Both explicit AE source sync points use the documented default CastStart stage.
    // Cross-checked with PR's consecutive *primary* readbar sequence, not impact timing.
    private static readonly NextSpec[] NextSpecs =
    [
        new(1321,45914,"sync-p1-1",16304,3000,3000,19168,46853,46854,true,"7c1850512c2a1225e4073e95a4e8d2058fa9f17a3c13be3b9151e8c8041bb140"),
        // EX75 49975 exact local Action row 70/1/0/0/0/3, self visual.
        new(1362,49975,"sync-p1-1",22445,3000,3000,19911,49369,50013,true,"cec484937f1d40832ab1335552dfc2f500c285211c1b790a7dfceb4c6ca2aaca"),
    ];
    public static NextSpec? ForNext(uint territory)=>NextSpecs.Where(s=>s.Territory==territory).Select(s=>(NextSpec?)s).SingleOrDefault();
    public readonly record struct NextReadbar(ulong Boss,ulong Target,long Start,long End,long FirstSample,long LastSample);
    public readonly record struct NextWindow(NextSpec Spec,NextStatus State,long EstimatedStart,long Lower,long Upper,NextReadbar? Actual,string Note)
    {
        public long? ErrorMs=>Actual is { } a?a.Start-EstimatedStart:null;
    }
    public readonly record struct Actor(ulong Instance,uint Oid,bool Eligible,bool InCombat,bool Casting,uint Aid,
        bool NativeAction,bool ShapeValid,bool Interruptible,ulong Target,long ProgressMs,long DurationMs,bool IdentityValid=false,bool Targetable=false);
    public readonly record struct Frame(long Tick,uint Territory,uint ContentFinder,ulong LocalActor,bool Safe,bool InCombat,
        IReadOnlyList<Actor> Actors,bool OtherActiveHostile=false,bool PhaseBoundary=false);
    public readonly record struct Readbar(Spec Spec,ulong Boss,ulong Target,long Start,long End,long FirstSample,long LastSample);
    public Status State { get; private set; }
    public Spec? Selected {get;private set;}
    public Readbar? Evidence {get;private set;}
    public string Note {get;private set;}="";
    private NextWindow? next;
    public XaiverHighEndPhaseJournal PhaseJournal {get;}=new();
    private bool priorBoundary;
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
        Selected=null;Evidence=null;State=Status.Idle;Note="";self=boss=0;prior=pull=-1;priorActors=[];priorCombat=priorCompetitor=priorBoundary=false;next=null;PhaseJournal.Reset();
    }
    private void Fail(string reason)
    {
        State=Status.Invalidated;Evidence=null;next=null;Note=reason;
    }
    public void Observe(Frame f)
    {
        if(Selected is not { } spec||State is Status.Idle or Status.Invalidated)return;
        if(f.Territory!=spec.Territory||f.ContentFinder!=spec.ContentFinder||!f.Safe||f.LocalActor!=self)
        {Reset();return;}
        if(!f.InCombat&&PhaseJournal.Started){Reset();return;}
        if(f.Tick<0||prior>=0&&f.Tick<prior){if(PhaseJournal.Started)PhaseJournal.Stop("取樣順序異常；保留已觀察的歷史讀條。");else Fail("取樣順序異常，不補首輪。");return;}
        if(f.Tick==prior)
        {
            if(priorCombat!=f.InCombat||priorCompetitor!=f.OtherActiveHostile||priorBoundary!=f.PhaseBoundary||!priorActors.SequenceEqual(f.Actors))
                {if(PhaseJournal.Started)PhaseJournal.Stop("同刻取樣衝突。");else Fail("同刻取樣衝突，不校準。");}
            return;
        }
        if(prior>=0&&f.Tick-prior>MaxGap&&State!=Status.AwaitPrepull)
        {if(PhaseJournal.Started)PhaseJournal.Stop("取樣中斷；保留已觀察的歷史讀條。");else Fail("取樣中斷，不補首輪。");return;}
        prior=f.Tick;priorActors=f.Actors.ToArray();priorCombat=f.InCombat;priorCompetitor=f.OtherActiveHostile;priorBoundary=f.PhaseBoundary;
        // A retained start remains historical only within this same continuously
        // observed combat. No subsequent phase/cast reuses the first ordinal.
        if(State==Status.RetainedStart)
        {
            if(!f.InCombat){Reset();return;}
            ObserveNext(f,spec);
            if(spec.Territory==1321&&next is {State:NextStatus.RetainedStart,Actual:{ } second})
            {
                if(!PhaseJournal.Started)PhaseJournal.Begin(second.Boss,second.End,pull);
                PhaseJournal.Observe(f);
            }
            return;
        }
        var candidates=f.Actors.Where(a=>a.Oid==spec.BossOid&&a.Instance!=0).Take(2).ToArray();
        bool valid=candidates.Length==1&&candidates[0].Eligible&&
            f.Actors.Count(a=>a.Instance==candidates[0].Instance)==1&&
            !f.Actors.Any(a=>a.Instance!=candidates[0].Instance&&a.Casting&&a.Aid==spec.Aid)&&!f.OtherActiveHostile;
        if(State==Status.AwaitPrepull)
        {
            if(f.InCombat){Fail("未觀察到安全脫戰原王，不補首輪。");return;}
            if(!valid||candidates[0].InCombat||candidates[0].Casting||f.PhaseBoundary)return;
            boss=candidates[0].Instance;State=Status.Ready;
            Note="已鎖定脫戰原王，等待本場進戰邊沿。";return;
        }
        if(!f.InCombat&&State is not Status.Ready){Reset();return;}
        if(!valid||candidates[0].Instance!=boss)
        {Fail("原王遺失、換實例或多王讀條歧義，不校準。");return;}
        var a=candidates[0];
        if(f.PhaseBoundary&&State is Status.Ready or Status.AwaitFirstCast)
        {Fail("開場之前已出現來源分支證據，不補首輪。");return;}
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
            if(ForNext(spec.Territory) is { } n&&!f.PhaseBoundary)
            {
                long estimated=start-pull+n.ReferenceMs-spec.ReferenceMs;
                next=new(n,NextStatus.Estimated,estimated,estimated-n.BeforeMs,estimated+n.AfterMs,null,
                    "來源兩個讀條開始的相對偏移；窗口只是來源同步搜尋範圍，不是信賴區間。");
            }
            Note="已觀察第一個實際王讀條；尚無 ActionEffect 命中證據。";return;
        }
        if(State!=Status.ObservedStart||Evidence is not { } read)return;
        long elapsed=f.Tick-pull;
        bool stillSame=exact&&a.Target==read.Target&&Math.Abs(elapsed-a.ProgressMs-read.Start)<=Resample&&
            Math.Abs(a.DurationMs-(read.End-read.Start))<=Resample;
        if(stillSame)
        {
            Evidence=read with{LastSample=elapsed};
            if(f.PhaseBoundary) InvalidateNext("偵測到來源候補分支或轉場。");
            return;
        }
        if(elapsed>=read.End-Resample&&(!a.Casting||a.Aid!=spec.Aid))
        {
            State=Status.RetainedStart;Note="保留已觀察讀條開始；讀條消失不代表效果命中。";
            ObserveNext(f,spec);return;
        }
        Fail("讀條中斷、變更或取樣不一致；不以取消讀條補校準。");
    }

    private void InvalidateNext(string reason)
    {
        if(next is { State:NextStatus.Estimated or NextStatus.Expired or NextStatus.ObservedStart } n)
            next=n with{State=NextStatus.Invalidated,Actual=null,Note=reason};
    }
    private void ObserveNext(Frame f,Spec opening)
    {
        if(next is not { } n||n.State is not (NextStatus.Estimated or NextStatus.Expired or NextStatus.ObservedStart)||
            Evidence is not { } first)return;
        long elapsed=f.Tick-pull;
        var candidates=f.Actors.Where(a=>a.Oid==opening.BossOid&&a.Instance!=0).Take(2).ToArray();
        // M9's documented Hardcore helper may be active concurrently with the
        // primary visual readbar. Only explicitly sampled known helper instances
        // are exempt, never an unexplained competitor or same-AID caster.
        var others=f.Actors.Where(a=>a.Oid!=opening.BossOid&&a.InCombat).ToArray();
        bool knownM9Helpers=opening.Territory==1321&&others.Length>0&&others.All(a=>a.Oid==0x233C&&(a.IdentityValid||a.Eligible)&&
            (!a.Casting||a.Aid is 45951 or 45952));
        if(f.PhaseBoundary||f.OtherActiveHostile&&!knownM9Helpers||candidates.Length!=1||!candidates[0].Eligible||!candidates[0].InCombat||
            candidates[0].Instance!=first.Boss||f.Actors.Count(a=>a.Instance==first.Boss)!=1||
            f.Actors.Any(a=>a.Instance!=first.Boss&&a.Casting&&a.Aid==n.Spec.Aid))
        {InvalidateNext("原王／來源區段證據中斷或有分支／多王，停止下一窗估計。");return;}
        var a=candidates[0];
        if(n.State==NextStatus.Estimated&&elapsed>n.Upper)
        {
            n=n with{State=NextStatus.Expired,Note="已超過來源搜尋範圍；不再顯示未來估計。只等待獨立正向讀條證據。"};
            next=n;
        }
        bool centered=a.Target==0||a.Target==0xE0000000||a.Target==first.Boss;
        bool exact=a.Casting&&a.Aid==n.Spec.Aid&&a.NativeAction&&a.ShapeValid&&!a.Interruptible&&centered&&
            Math.Abs(a.DurationMs-n.Spec.VisualDurationMs)<=150&&a.ProgressMs>=0&&a.ProgressMs<=a.DurationMs;
        if(n.State==NextStatus.ObservedStart&&n.Actual is { } read)
        {
            bool same=exact&&a.Target==read.Target&&Math.Abs(elapsed-a.ProgressMs-read.Start)<=Resample&&
                Math.Abs(a.DurationMs-(read.End-read.Start))<=Resample;
            if(same){next=n with{Actual=read with{LastSample=elapsed}};return;}
            if(elapsed>=read.End-Resample&&(!a.Casting||a.Aid!=n.Spec.Aid))
                next=n with{State=NextStatus.RetainedStart,Note="保留已獨立觀察的第二讀條開始；沒有命中證據，不推算下一段。"};
            else InvalidateNext("第二讀條取消、變更或取樣不一致，保留原已確認首輪但停止第二校準。");
            return;
        }
        if(!a.Casting)return;
        if(a.Aid!=n.Spec.Aid)
        {InvalidateNext("出現非預期的同王下一讀條；不跳過機制或繼續估計。");return;}
        if(!n.Spec.NativeVisualVerified)
        {
            if(!a.NativeAction||!centered||a.Interruptible||a.ProgressMs<0||a.ProgressMs>FreshStart||a.DurationMs<=0||a.ProgressMs>a.DurationMs)
            {InvalidateNext("下一候選讀條沒有足夠原生觀察；停止估計。");return;}
            next=n with{State=NextStatus.UnverifiedCandidate,Note="出現來源下一技能候選；此 AID 的實際 Action row 尚未核對，不確認本場第二錨點。"};
            return;
        }
        if(!exact||a.ProgressMs>FreshStart||elapsed-a.ProgressMs<first.End-Resample)
        {InvalidateNext("第二原生讀條起點、身分或形狀不完整，不補第二錨點。");return;}
        long start=elapsed-a.ProgressMs;
        next=n with{State=NextStatus.ObservedStart,Actual=new(first.Boss,a.Target,start,start+a.DurationMs,elapsed,elapsed),
            Note="獨立觀察同一原王第二個原生讀條；來源估計只用來對照，不用來判定真實輪次。"};
    }

    // Fixed source rows identify the exact same phase-local clock. A user
    // draft that moved/deleted/duplicated anchors or rows may still be edited,
    // but is not a source-backed estimated projection.
    public NextWindow? ProjectNext(XaiverTimelineDraft draft)
    {
        if(next is not { } n||Evidence is not { } e||XaiverHighEndTimelines.Source(draft) is not { } encounter||
            encounter.Id!=e.Spec.Encounter||XaiverHighEndTimelines.SourceHash(encounter)!=n.Spec.SourceHash||e.Spec.SyncId is not { } firstSync||
            draft.Root["Anchors"] is not System.Text.Json.Nodes.JsonArray anchors||
            draft.Root["Entries"] is not System.Text.Json.Nodes.JsonArray entries)return null;
        var phase=anchors.OfType<System.Text.Json.Nodes.JsonObject>().Where(a=>XaiverTimelineDraft.Flag(a,"IsPhaseAnchor")&&
            XaiverTimelineDraft.Text(a,"xaiverHighEndPhase")=="p1").Take(2).ToArray();
        if(phase.Length!=1||!XaiverTimelineDraft.Enabled(phase[0])||XaiverTimelineDraft.Seconds(phase[0],"Time")!=0||
            XaiverTimelineDraft.Text(phase[0]["Sync"] as System.Text.Json.Nodes.JsonObject,"Type")!="InCombat")return null;
        bool Correct(string id,long offset,string kind)
        {
            var matches=entries.OfType<System.Text.Json.Nodes.JsonObject>().Where(row=>
                row["xaiverUltimateCue"] is System.Text.Json.Nodes.JsonObject cue&&
                XaiverTimelineDraft.Text(cue,"factId")==id).Take(2).ToArray();
            if(matches.Length!=1||!XaiverTimelineDraft.Enabled(matches[0])||
                !XaiverTimelineDraft.SameGuid(XaiverTimelineDraft.Text(matches[0],"StartAnchorGuid"),XaiverTimelineDraft.Text(phase[0],"Guid"))||
                matches[0]["xaiverUltimateCue"] is not System.Text.Json.Nodes.JsonObject metadata||
                XaiverTimelineDraft.Text(metadata,"sourceClock")!=encounter.Id)return false;
            double edited=XaiverTimelineDraft.Seconds(matches[0],"Offset")*1000;
            double original=XaiverTimelineDraft.Seconds(metadata,"sourceSeconds")*1000;
            if(!double.IsFinite(edited)||!double.IsFinite(original)||
                Math.Abs(edited-offset)>.001||Math.Abs(original-offset)>.001)return false;
            var detail=XaiverHighEndTimelines.Describe(draft,phase[0],matches[0]);
            return detail is not null&&detail.SourceId==id&&detail.SourceClock==encounter.Id&&detail.Kind==kind;
        }
        return Correct(e.Spec.EventId,e.Spec.ReferenceMs,"參考事件")&&Correct(firstSync,e.Spec.ReferenceMs,"參考同步")&&
            Correct(n.Spec.SyncId,n.Spec.ReferenceMs,"參考同步")?n:null;
    }

    public string? Project(XaiverTimelineDraft draft,XaiverHighEndTimelines.Detail detail)
    {
        if(PhaseJournal.Project(draft,detail) is { } phaseWitness)return phaseWitness;
        if(next is { } candidate&&detail.SourceId==candidate.Spec.SyncId&&ProjectNext(draft) is { } subsequent&&detail.PhaseId=="p1"&&
            detail.SourceClock==Evidence!.Value.Spec.Encounter)
        {
            if(subsequent.State==NextStatus.Estimated)return $"【估計下一讀條 {subsequent.EstimatedStart/1000d:0.###}s】";
            if(subsequent.Actual is { } actual&&subsequent.State is NextStatus.ObservedStart or NextStatus.RetainedStart)
                return $"【本場第二讀條 {actual.Start/1000d:0.###}s】";
        }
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
