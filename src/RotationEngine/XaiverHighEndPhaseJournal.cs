namespace XaiverRotation.Engine;

/// <summary>Passive phase-local cast journal. No phase authority, effect/recipient proof,
/// plan, actions, clock mutation or fallback execution. M9S P1 only.</summary>
public sealed class XaiverHighEndPhaseJournal
{
    public readonly record struct Shape(uint Aid,uint Oid,int Cast100ms,int CastType,int Range,int Radius,uint Attack,uint Category,bool Self,bool Ground)
    {
        public bool Match(uint oid,uint aid,float total,uint row,bool pvp,bool player,bool ground,uint category,
            int cast100ms,int castType,int range,int radius,uint attack,bool self,bool hostile)=>
            Oid==oid&&Aid==aid&&row==aid&&!pvp&&!player&&Ground==ground&&Category==category&&
            Cast100ms==cast100ms&&CastType==castType&&Range==range&&Radius==radius&&Attack==attack&&Self==self&&!hostile&&
            float.IsFinite(total)&&Math.Abs(total-Cast100ms/10f)<=.15f;
    }
    private static readonly Shape[] Shapes=
    [
        new(45898,0x4ADF,41,1,100,0,0,4,false,true),
        new(45941,0x4C2F,10,2,0,8,5,4,true,false),
        new(45875,0x4ADF,50,1,0,0,5,4,true,false),
        new(46853,0x4AE0,45,1,0,0,0,4,true,false),
        // 46854's exact Action row is known, but actor binding is not yet source-confirmed.
    ];
    public static Shape? ForShape(uint territory,uint aid,uint oid)=>territory==1321?
        Shapes.Where(s=>s.Aid==aid&&s.Oid==oid).Select(s=>(Shape?)s).SingleOrDefault():null;
    public enum Stage { Idle, AwaitThird, ThirdCasting, AwaitCohort, AwaitFifth, FifthCasting, AwaitBoundary, Stopped }
    public readonly record struct Witness(uint Aid,uint Oid,ulong Actor,long Start,long End,long LastSample,bool Retained);
    public readonly record struct Candidate(uint Aid,uint Oid,ulong Actor,long At,string Kind);
    public Stage State { get; private set; }
    public bool Started=>State!=Stage.Idle;
    public Witness? Third {get;private set;}
    public Witness? Fifth {get;private set;}
    public IReadOnlyList<Witness> Cohort=>cohort.Values.ToArray();
    public IReadOnlyList<Candidate> BoundaryCandidates=>boundaries.ToArray();
    public string Note {get;private set;}="";
    private readonly Dictionary<ulong,Witness> cohort=new();
    private readonly List<Candidate> boundaries=[];
    private ulong primary;
    private long pull,secondEnd;
    private long previous=-1;
    private readonly Dictionary<ulong,bool> priorTargetable=new();
    public void Reset()
    {
        State=Stage.Idle;Third=Fifth=null;cohort.Clear();boundaries.Clear();priorTargetable.Clear();
        primary=0;pull=secondEnd=0;previous=-1;Note="";
    }
    public void Begin(ulong actor,long end,long pullStart)
    {
        Reset();primary=actor;secondEnd=end;pull=pullStart;State=Stage.AwaitThird;Note="等原王第三個實際讀條，禁止跨未知機制預估。";
    }
    public void Stop(string note)
    {
        if(State==Stage.ThirdCasting) Third=null;
        if(State==Stage.FifthCasting) Fifth=null;
        // Unfinished cohort reads are not retained after a gap/cancel.
        foreach(var key in cohort.Where(kv=>!kv.Value.Retained).Select(kv=>kv.Key).ToArray())cohort.Remove(key);
        State=Stage.Stopped;Note=note;
    }
    private static bool Identity(XaiverHighEndNativeCalibration.Actor a)=>a.Instance!=0&&a.Instance!=0xE0000000&&(a.IdentityValid||a.Eligible);
    private static bool Exact(XaiverHighEndNativeCalibration.Actor a,Shape s)=>
        Identity(a)&&a.Casting&&a.Aid==s.Aid&&a.Oid==s.Oid&&a.NativeAction&&a.ShapeValid&&!a.Interruptible&&
        Math.Abs(a.DurationMs-s.Cast100ms*100L)<=150&&a.ProgressMs>=0&&a.ProgressMs<=a.DurationMs&&
        (s.Ground||a.Target==0||a.Target==0xE0000000||a.Target==a.Instance);
    private static bool Same(Witness old,XaiverHighEndNativeCalibration.Actor a,long elapsed)=>
        ForShape(1321,old.Aid,old.Oid) is { } s&&Exact(a,s)&&a.Instance==old.Actor&&
        Math.Abs(elapsed-a.ProgressMs-old.Start)<=150&&Math.Abs(a.DurationMs-(old.End-old.Start))<=150;
    private static Witness Read(XaiverHighEndNativeCalibration.Actor a,long elapsed)=>
        new(a.Aid,a.Oid,a.Instance,elapsed-a.ProgressMs,elapsed-a.ProgressMs+a.DurationMs,elapsed,false);
    private static bool Fresh(XaiverHighEndNativeCalibration.Actor a,long elapsed,long after)=>
        a.ProgressMs<=Math.Min(900,a.DurationMs-100)&&elapsed-a.ProgressMs>=after-150;
    private void AddCandidate(Candidate c)
    {
        if(boundaries.Count<8&&!boundaries.Any(x=>x.Actor==c.Actor&&x.Aid==c.Aid&&x.Kind==c.Kind))boundaries.Add(c);
    }
    public void Observe(XaiverHighEndNativeCalibration.Frame f)
    {
        if(State is Stage.Idle or Stage.Stopped)return;
        long elapsed=f.Tick-pull;
        if(f.Territory!=1321||!f.Safe||!f.InCombat||elapsed<0||previous>=0&&(elapsed<=previous||elapsed-previous>250))
        {Stop("本場取樣中斷；不補後段。");return;}
        previous=elapsed;
        var actors=f.Actors;
        // Exact role identity and unique instance. Helper casts have their own
        // cohort, never masquerade as the original boss or a source ordinal.
        var boss=actors.Where(a=>a.Oid==0x4ADF&&a.Instance!=0).Take(2).ToArray();
        bool unique=actors.Where(Identity).GroupBy(a=>a.Instance).All(g=>g.Count()==1);
        if(f.OtherActiveHostile&&!actors.Any(a=>a.Oid!=0x4ADF&&Identity(a)&&a.InCombat)||
            !unique||boss.Length!=1||boss[0].Instance!=primary||!Identity(boss[0])||
            actors.Any(a=>a.InCombat&&a.Oid is not (0x4ADF or 0x233C or 0x4C2F or 0x4AE0)))
        {Stop("原王實例或額外角色身分歧義；停止後段。");return;}
        var main=boss[0];
        if(State!=Stage.AwaitBoundary&&(!main.Eligible||!main.InCombat||f.PhaseBoundary||
            actors.Any(a=>a.Oid==0x4AE0&&Identity(a)&&(a.Targetable||a.Casting))))
        {Stop("在首段順序確認前發現停戰或轉場候選；不補後段。");return;}
        if(State==Stage.ThirdCasting&&Third is { } t)
        {
            if(Same(t,main,elapsed)){Third=t with{LastSample=elapsed};}
            else if(elapsed>=t.End-150&&(!main.Casting||main.Aid!=t.Aid))
            {Third=t with{Retained=true};State=Stage.AwaitCohort;Note="第三讀條已觀察；等待不同 Vampette 實例的 45941 候選。";}
            else {Stop("第三讀條中斷或不一致。");return;}
        }
        if(State==Stage.AwaitThird&&main.Casting)
        {
            if(!Exact(main,Shapes[0])||!Fresh(main,elapsed,secondEnd)||
                actors.Any(a=>a.Instance!=primary&&a.Casting&&a.Aid==45898))
            {Stop("第三讀條不是唯一原王的正向證據。");return;}
            Third=Read(main,elapsed);State=Stage.ThirdCasting;
            Note="已見 #45898 原王定位讀條開始，未觀察目標位置或命中。";
        }
        if(State is Stage.ThirdCasting or Stage.AwaitCohort or Stage.AwaitFifth)
        {
            if(actors.Any(a=>a.Casting&&a.Aid==45941&&a.Oid!=0x4C2F))
            {Stop("45941 角色來源不符。");return;}
            foreach(var a in actors.Where(a=>a.Oid==0x4C2F&&a.Casting&&a.Aid==45941))
            {
                if(!Exact(a,Shapes[1])||Third is not { } third)
                {Stop("Vampette 讀條身分或形狀不符。");return;}
                if(cohort.TryGetValue(a.Instance,out var prior))
                {
                    if(prior.Retained||!Same(prior,a,elapsed))
                    {Stop("同實例 cohort 重複或取樣不一致；不猜輪次。");return;}
                    cohort[a.Instance]=prior with{LastSample=elapsed};
                }
                else
                {
                    if(cohort.Count>=36||!Fresh(a,elapsed,third.Start))
                    {Stop("Vampette 起點不完整或數量歧義。");return;}
                    cohort.Add(a.Instance,Read(a,elapsed));
                }
            }
            foreach(var pair in cohort.Where(kv=>!kv.Value.Retained).ToArray())
            {
                if(actors.Any(a=>a.Instance==pair.Key&&Same(pair.Value,a,elapsed)))continue;
                if(elapsed<pair.Value.End-150)
                {Stop("Vampette 讀條中斷或角色遺失，不推後續。");return;}
                cohort[pair.Key]=pair.Value with{Retained=true};
            }
            if(State==Stage.AwaitCohort&&cohort.Values.Any(w=>w.Retained))
            {State=Stage.AwaitFifth;Note="已觀察 Vampette 群組候選，來源單列不能對應個別輪次。";}
            if(State is Stage.AwaitCohort or Stage.AwaitFifth)
            {
                if(main.Casting)
                {
                    if(State!=Stage.AwaitFifth||cohort.Values.Any(w=>!w.Retained)||!Exact(main,Shapes[2])||
                        !Fresh(main,elapsed,cohort.Values.Max(w=>w.End))||
                        actors.Any(a=>a.Instance!=primary&&a.Casting&&a.Aid==45875))
                    {Stop("後續讀條缺必要原王/群組證據；不猜。");return;}
                    Fifth=Read(main,elapsed);State=Stage.FifthCasting;Note="已觀察後續 #45875 原王讀條，未確認所有群組效果或相位。";
                }
            }
        }
        else if(State==Stage.FifthCasting&&Fifth is { } fifth)
        {
            if(Same(fifth,main,elapsed))Fifth=fifth with{LastSample=elapsed};
            else if(elapsed>=fifth.End-150&&(!main.Casting||main.Aid!=fifth.Aid))
            {Fifth=fifth with{Retained=true};State=Stage.AwaitBoundary;Note="等待轉場候選，P2 尚未核定。";}
            else {Stop("後續原王讀條取消或變更。");return;}
        }
        if(State==Stage.AwaitBoundary)
        {
            var adds=actors.Where(a=>a.Oid==0x4AE0&&Identity(a)).Take(2).ToArray();
            if(adds.Length>1||actors.Any(a=>a.Casting&&a.Aid==46853&&a.Oid!=0x4AE0))
            {Stop("Coffinmaker 實例或來源歧義；不確認轉場。");return;}
            foreach(var a in adds)
            {
                if(Exact(a,Shapes[3])&&Fifth is { } f5&&Fresh(a,elapsed,f5.End))
                    AddCandidate(new(46853,a.Oid,a.Instance,elapsed-a.ProgressMs,"來源主轉場讀條候選"));
                if(a.Targetable&&priorTargetable.TryGetValue(a.Instance,out var was)&&!was)
                    AddCandidate(new(0,a.Oid,a.Instance,elapsed,"實際可選取上升邊沿候選"));
            }
            foreach(var a in actors.Where(a=>Identity(a)&&a.Casting&&a.Aid==46854&&a.NativeAction&&
                a.ProgressMs>=0&&a.ProgressMs<=900&&Math.Abs(a.DurationMs-5000)<=150))
                AddCandidate(new(46854,a.Oid,a.Instance,elapsed,"候補讀條訊號（未核定來源角色）"));
            if(boundaries.Count>0)
                Note="已記錄本場轉場候選（不等於 P2 時計）；原始機制完成和 actor 關係仍未證實，不校準下一相。";
            if(main.Casting&&main.Aid!=45875)
                Stop("原王另有讀條；保留歷史候選，停止後段。");
        }
        priorTargetable.Clear();
        foreach(var a in actors.Where(a=>a.Oid==0x4AE0&&Identity(a)))priorTargetable[a.Instance]=a.Targetable;
    }

    public string? Project(XaiverTimelineDraft draft,XaiverHighEndTimelines.Detail detail)
    {
        // Only unique pinned P1 source rows. No projection for the cohort or transition.
        Witness? witness=detail.SourceId switch{"sync-p1-2"=>Third,"sync-p1-4"=>Fifth,_=>null};
        if(witness is not { } w||detail.PhaseId!="p1"||detail.SourceClock!="m9s"||
            XaiverHighEndTimelines.Source(draft) is not {Id:"m9s"} encounter||
            XaiverHighEndTimelines.SourceHash(encounter)!="7c1850512c2a1225e4073e95a4e8d2058fa9f17a3c13be3b9151e8c8041bb140"||
            draft.Root["Anchors"] is not System.Text.Json.Nodes.JsonArray anchors||
            draft.Root["Entries"] is not System.Text.Json.Nodes.JsonArray entries)return null;
        var phase=anchors.OfType<System.Text.Json.Nodes.JsonObject>().Where(a=>XaiverTimelineDraft.Flag(a,"IsPhaseAnchor")&&
            XaiverTimelineDraft.Text(a,"xaiverHighEndPhase")=="p1").Take(2).ToArray();
        if(phase.Length!=1||!XaiverTimelineDraft.Enabled(phase[0])||XaiverTimelineDraft.Seconds(phase[0],"Time")!=0||
            XaiverTimelineDraft.Text(phase[0]["Sync"] as System.Text.Json.Nodes.JsonObject,"Type")!="InCombat")return null;
        // All five source sync rows must remain unchanged/unique, since the observed
        // chain and the original phase clock are the only mapping basis.
        long[] offsets=[6142,16304,26464,38131,55976];
        for(int i=0;i<offsets.Length;i++)
        {
            var id=$"sync-p1-{i}";
            var rows=entries.OfType<System.Text.Json.Nodes.JsonObject>().Where(a=>
                XaiverTimelineDraft.Text(a["xaiverUltimateCue"] as System.Text.Json.Nodes.JsonObject,"factId")==id).Take(2).ToArray();
            if(rows.Length!=1||!XaiverTimelineDraft.Enabled(rows[0])||
                !XaiverTimelineDraft.SameGuid(XaiverTimelineDraft.Text(rows[0],"StartAnchorGuid"),XaiverTimelineDraft.Text(phase[0],"Guid"))||
                XaiverHighEndTimelines.Describe(draft,phase[0],rows[0]) is not {Kind:"參考同步",SourceClock:"m9s"}||
                XaiverTimelineDraft.Text(rows[0]["xaiverUltimateCue"] as System.Text.Json.Nodes.JsonObject,"sourceClock")!="m9s"||
                !double.IsFinite(XaiverTimelineDraft.Seconds(rows[0],"Offset"))||
                Math.Abs(XaiverTimelineDraft.Seconds(rows[0],"Offset")*1000-offsets[i])>.001||
                !double.IsFinite(XaiverTimelineDraft.Seconds(rows[0]["xaiverUltimateCue"]!.AsObject(),"sourceSeconds"))||
                Math.Abs(XaiverTimelineDraft.Seconds(rows[0]["xaiverUltimateCue"]!.AsObject(),"sourceSeconds")*1000-offsets[i])>.001)return null;
        }
        return $"【本場原王讀條 {w.Start/1000d:0.###}s；來源段對照】";
    }
}
