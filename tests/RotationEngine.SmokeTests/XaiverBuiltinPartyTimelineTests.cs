using System.Text.Json.Nodes;
using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;
internal static class XaiverBuiltinPartyTimelineTests
{
    public static void Run()
    {
        void Check(bool x,string msg){if(!x)throw new Exception(msg);}
        uint[] jobs=[19,20,21,22,23,24,25,27,28,30,31,32,33,34,35,37,38,39,40,41,42];
        var scopes=new (uint Territory,int[] Lines,int Cues,int Anchors)[]{(733,[321,336,355,371],262,6),(777,[172,234],221,5),(1122,[106],207,7),(1238,[41],184,6),(887,[12],207,5),(968,[19],265,8)};
        JsonObject[] TypedRows(XaiverTimelineDraft d)=>((JsonArray)d.Root["Entries"]!).OfType<JsonObject>().Where(e=>
            ((JsonArray)e["EntryGroup"]!["Actions"]!).OfType<JsonObject>().Any(a=>XaiverTimelineDraft.Text(a,"Type")=="partyMitigationByJob")).ToArray();
        JsonObject[] Actions(XaiverTimelineDraft d)=>TypedRows(d).Select(e=>((JsonArray)e["EntryGroup"]!["Actions"]!).OfType<JsonObject>().Single(a=>XaiverTimelineDraft.Text(a,"Type")=="partyMitigationByJob")).ToArray();
        XaiverTimelineDraft New(uint territory)=>XaiverUltimateTimelines.CreateFullDraft(XaiverUltimateTimelines.Encounters.Single(x=>x.Territory==territory));
        foreach(var scope in scopes)
        {
            var d=New(scope.Territory);
            var passive=d.Validate();var all=Actions(d);
            Check(passive.ReferenceOnly&&passive.IsBuiltInPartyMitigation&&!passive.CanArm&&!d.CanApplyWithoutSave(false,true)&&
                passive.CueCount==scope.Cues&&((JsonArray)d.Root["Anchors"]!).Count==scope.Anchors&&all.Length==scope.Lines.Length&&
                TypedRows(d).Select(e=>e["xaiverUltimateCue"]!["line"]!.GetValue<int>()).SequenceEqual(scope.Lines)&&
                all.All(a=>!XaiverTimelineDraft.Flag(a,"Enabled"))&&passive.ReferenceRehearsal().Count==scope.Cues,
                "Built in original exact default off source "+scope.Territory);
            // No source entries lost; disabling/removing all newly added typed rows
            // recreates the legacy full-reference JSON with original anchors intact.
            var legacy=XaiverTimelineDraft.Open(d.ToJson());
            foreach(var row in TypedRows(legacy))
            {
                var list=(JsonArray)row["EntryGroup"]!["Actions"]!;
                list.Remove(list.OfType<JsonObject>().Single(a=>XaiverTimelineDraft.Text(a,"Type")=="partyMitigationByJob"));
            }
            Check(legacy.Validate().ReferenceOnly&&!legacy.Validate().IsBuiltInPartyMitigation&&legacy.Validate().CueCount==scope.Cues&&
                JsonNode.DeepEquals(legacy.Root["Anchors"],d.Root["Anchors"]),"legacy imported reference not rewritten");

            foreach(uint job in jobs)
            {
                var copy=XaiverTimelineDraft.Open(d.ToJson());copy.Root["Meta"]!["JobId"]=job;
                foreach(var a in Actions(copy))a["Enabled"]=true;
                var plan=XaiverTimelinePlan.Parse(copy.ToJson());
                Check(copy.CanApplyWithoutSave(false,true)&&plan.CanArm&&!plan.ReferenceOnly&&plan.IsBuiltInPartyMitigation&&
                    !plan.CanAutoFollowHints&&plan.CueCount==scope.Cues&&plan.PartyRaidwideIntents.Count==scope.Lines.Length&&
                    plan.Evaluate(3_000_000,[]).Count==0,"Built-in direct apply/parser, no nominal live time "+scope.Territory+"/"+job);
                var wrong=new XaiverTimelinePlayback();wrong.Load(plan);Check(!wrong.Arm(new(9,job,999),false,useLiveSkills:true),"cross-dungeon blocked");
                if(scope.Territory==777)
                {
                    for(int round=1;round<=2;round++)
                    {
                        var (pb,_,tick,l)=XaiverUwuTypedReplay.Build(9,job,12,round,providedPlan:plan);
                        Check(l.HasValue==(job!=24)&&pb.NextLiveSkill()==null,"UWU built-in actual original parser observer");
                        if(l.HasValue)Check(pb.CompletePartyRaidwideLease(l.Value,tick)&&!pb.CompletePartyRaidwideLease(l.Value,tick),"UWU duplicate");
                    }
                }
                if(scope.Territory==1122)
                {
                    var (pb,_,tick,l)=XaiverTopTypedReplay.Build(9,job,12,providedPlan:plan);
                    Check(l.HasValue&&pb.NextLiveSkill()==null&&pb.CompletePartyRaidwideLease(l.Value,tick)&&!pb.CompletePartyRaidwideLease(l.Value,tick),"TOP built-in actual original parser observer");
                }
                if(scope.Territory==1238)
                {
                    for(int delay=5;delay<=30;delay+=25)
                    {
                        var (pb,_,tick,l)=XaiverFruTypedReplay.Build(9,job,12,downtime:delay,providedPlan:plan);
                        Check(l.HasValue&&pb.NextLiveSkill()==null&&pb.CompletePartyRaidwideLease(l.Value,tick)&&!pb.CompletePartyRaidwideLease(l.Value,tick),"FRU built-in actual parser/first round/phase/dedup");
                    }
                }
                if(scope.Territory==887)
                {
                    for(int delay=5;delay<=30;delay+=25)
                    {
                        var (pb,_,tick,l)=XaiverTeaTypedReplay.Build(9,job,12,delay:delay,providedPlan:plan);
                        Check(l.HasValue&&pb.NextLiveSkill()==null&&pb.CompletePartyRaidwideLease(l.Value,tick)&&!pb.CompletePartyRaidwideLease(l.Value,tick),"TEA built-in pre-pull native first raidwide/one lease");
                    }
                }
                if(scope.Territory==968)
                {
                    for(int delay=5;delay<=30;delay+=25)
                    {
                        var (pb,_,tick,l)=XaiverDsrTypedReplay.Build(9,job,12,delay:delay,providedPlan:plan);
                        Check(l.HasValue&&pb.NextLiveSkill()==null&&pb.CompletePartyRaidwideLease(l.Value,tick)&&!pb.CompletePartyRaidwideLease(l.Value,tick),"DSR built-in pre-pull native first raidwide/one lease");
                    }
                }
                if(scope.Territory==733)
                {
                    var pb=new XaiverTimelinePlayback();pb.Load(plan);var ctx=new XaiverTimelineContext(9,job,733);
                    Check(pb.Arm(ctx,false,useLiveSkills:true),"UCoB built in eligible");
                    long t=0;
                    XaiverUcobActor A(ulong id,uint oid,uint cast=0,long onset=-1,long duration=0)=>new(id,oid,true,false,cast,onset,NativeCastLength:duration);
                    void Frame(XaiverUcobActor a){pb.Observe(ctx,true,10000+t);pb.ObserveUcobRaid([a],false,false);pb.Process();t+=100;}
                    const uint B=XaiverUcobRaidPreview.Bahamut;
                    Frame(A(10,XaiverUcobRaidPreview.Twintania));Frame(A(11,XaiverUcobRaidPreview.Nael));Frame(A(12,B));
                    for(int round=1;round<=4;round++)
                    {
                        var trio=t;for(int i=0;i<40;i++)Frame(A(12,B,(uint)(9953+round),trio,4000));
                        for(int i=0;i<10;i++)Frame(A(12,B) with {Targetable=false});Frame(A(12,B));
                        var start=t;var cast=A(12,B,9942,start,6000);
                        while(t-start<1100)Frame(cast);
                        var tick=10000+t-100;var lease=pb.PartyRaidwideLease(9,job,tick);
                        Check(lease.HasValue==(job!=24)&&pb.NextLiveSkill()==null,"UCoB built-in actual round "+round);
                        if(lease.HasValue)Check(pb.CompletePartyRaidwideLease(lease.Value,tick)&&!pb.CompletePartyRaidwideLease(lease.Value,tick),"UCoB built-in exact dedup");
                        while(t-start<6000)Frame(cast);Frame(A(12,B));
                    }
                }
            }
            // No user-file mutation, tamper fails closed. Explicit row enable only.
            void Reject(Action<XaiverTimelineDraft,JsonObject,JsonObject> change)
            {
                var bad=New(scope.Territory);var row=TypedRows(bad)[0];var a=Actions(bad)[0];a["Enabled"]=true;change(bad,row,a);
                try{bad.Validate();throw new Exception("tampered builtin accepted "+scope.Territory);}catch(FormatException){}
            }
            Reject((x,_,_)=>x.Root["xaiverUltimateSource"]!["commit"]="tampered");
            Reject((x,_,_)=>x.Root["xaiverUltimateSource"]!["runtimeSync"]=true);
            Reject((_,e,_)=>e["xaiverUltimateCue"]!["sourceSeconds"]=9999);
            Reject((x,e,_)=>e["StartAnchorGuid"]=x.Root["Anchors"]![scope.Territory is 1238 or 887 or 968?1:0]!["Guid"]!.DeepClone());
            Reject((_,e,_)=>e["xaiverUltimateCue"]!["line"]=99);
            Reject((_,_,a)=>a["Event"]!["Ordinal"]=99);
            Reject((_,e,_)=>e["Enabled"]=false);
            Reject((x,e,_)=>x.Root["Entries"]!.AsArray().Add(e.DeepClone()));
            Reject((x,_,_)=>x.Root["Entries"]!.AsArray().Add(new JsonObject{["EntryGroup"]=new JsonObject{["Type"]="action",["Actions"]=new JsonArray(new JsonObject{["Type"]="queueaction",["ActionId"]=7535,["JobId"]=32})}}));
        }
        foreach(var scenario in new[]{"skip","cancelpre","early","gap","missing","clone","otherphase","nohide","actor","duration","target","wrongcast","cancel","later","death","invalidsample","wipe","bossdead","branchskip"})
            Check(!XaiverFruTypedReplay.Build(9,19,12,scenario:scenario).Lease.HasValue,"FRU reject "+scenario);
        Check(!XaiverFruTypedReplay.Build(9,19,12,consent:false).Lease.HasValue,"FRU explicit consent");
        var wiped=XaiverFruTypedReplay.Build(9,19,12,scenario:"wipe");
        var fresh=XaiverFruTypedReplay.Build(9,19,13,providedPlayback:wiped.Playback);
        Check(fresh.Lease is { Boss:13 } && fresh.Playback.CompletePartyRaidwideLease(fresh.Lease.Value,fresh.Tick),"FRU explicit new pull different boss and no retired lease replay");
        foreach(var scenario in new[]{"noprep","oneprep","stale","combatpre","notfull","precast","preclone","premissing","nocombatflag","actor","latecast","gap","missing","clone","hand","phase","bossdead","hidden","invalidsample","othercast","duration","target","cancel","later","wipe","death"})
            Check(!XaiverTeaTypedReplay.Build(9,19,12,scenario:scenario).Lease.HasValue,"TEA reject "+scenario);
        Check(!XaiverTeaTypedReplay.Build(9,19,12,consent:false).Lease.HasValue,"TEA explicit consent");
        var teaLate=new XaiverTimelinePlayback();teaLate.Load(XaiverTeaTypedReplay.BuiltIn());
        Check(!teaLate.Arm(new(9,19,887),true,useLiveSkills:true),"TEA cannot arm in combat");
        var teaWiped=XaiverTeaTypedReplay.Build(9,19,12,scenario:"wipe");
        var teaFresh=XaiverTeaTypedReplay.Build(9,19,13,providedPlayback:teaWiped.Playback);
        Check(teaFresh.Lease is { Boss:13 }&&teaFresh.Playback.CompletePartyRaidwideLease(teaFresh.Lease.Value,teaFresh.Tick),"TEA new explicit pull");
        foreach(var scenario in new[]{"noprep","oneprep","stale","combatpre","notfull","precast","preclone","premissing","prehidden","charibert","nocombatflag","othernocombat","actor","latecast","gap","missing","clone","othernew","phase","bossdead","otherdead","hidden","invalidsample","othercast","grinnauxcast","duration","target","cancel","later","wipe","death"})
            Check(!XaiverDsrTypedReplay.Build(9,19,12,scenario:scenario).Lease.HasValue,"DSR reject "+scenario);
        Check(!XaiverDsrTypedReplay.Build(9,19,12,consent:false).Lease.HasValue,"DSR explicit consent");
        var dsrLate=new XaiverTimelinePlayback();dsrLate.Load(XaiverDsrTypedReplay.BuiltIn());
        Check(!dsrLate.Arm(new(9,19,968),true,useLiveSkills:true),"DSR cannot arm in combat");
        var dsrWiped=XaiverDsrTypedReplay.Build(9,19,12,scenario:"wipe");
        var dsrFresh=XaiverDsrTypedReplay.Build(9,19,13,providedPlayback:dsrWiped.Playback);
        Check(dsrFresh.Lease is { Boss:13 }&&dsrFresh.Playback.CompletePartyRaidwideLease(dsrFresh.Lease.Value,dsrFresh.Tick),"DSR new explicit pull");
        Console.WriteLine("PASS built-in original 10 rows, all 21 jobs and all 10 verified native ordinal routes, no nominal queue, source tamper/legacy/cross-dungeon/dedup.");
    }
}
