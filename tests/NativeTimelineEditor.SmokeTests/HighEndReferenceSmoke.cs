using System.Text.Json.Nodes;
using XaiverRotation.Engine;
using static Xaiver.Dalamud.XaiverTimelineEditorData;

internal static class HighEndReferenceSmoke
{
    static void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
    static void Reject(Action a){try{a();}catch(FormatException){return;}throw new Exception("High-end reference accepted unsafe execution.");}

    internal static void Run()
    {
        var expected=new (string Id,int Phases,int Events,int Sync,int Edges,int Unknown)[]{
            ("m9s",4,42,35,7,8),("m10s",4,84,33,6,26),("m11s",3,41,32,4,22),("m12s",3,68,48,6,35),
            ("ex74",5,32,23,8,6),("ex75",4,33,23,7,14)};
        int sumPh=0,sumE=0,sumS=0,sumTr=0,sumUnknown=0;
        foreach(var e in XaiverHighEndTimelines.Encounters)
        {
            var x=expected.Single(v=>v.Id==e.Id);var definitions=XaiverHighEndTimelines.Phases(e);
            Check(definitions.Count==x.Phases&&definitions.Sum(p=>p.Events)==x.Events&&definitions.Sum(p=>p.Sync)==x.Sync&&
                definitions.Sum(p=>p.Transitions)==x.Edges&&definitions.Sum(p=>p.Unresolved)==x.Unknown,"Exact source fact counts "+e.Id);
            sumPh+=x.Phases;sumE+=x.Events;sumS+=x.Sync;sumTr+=x.Edges;sumUnknown+=x.Unknown;
            var draft=XaiverHighEndTimelines.CreateFullDraft(e);
            var plan=draft.Validate();
            Check(draft.IsHighEndReference&&draft.IsFullUltimateReference&&plan.ReferenceOnly&&!plan.CanArm&&!plan.HasLiveSkillNodes&&
                !plan.HasNativePartyRaidwideIntents&&!plan.CanAutoFollowHints&&plan.Territory==e.Territory,"Reference-only original PTL "+e.Id);
            Check(plan.CueCount==x.Events+x.Sync&&plan.ReferenceRehearsal().Count==plan.CueCount,"All source event + sync rows retained");
            var anchors=draft.Root["Anchors"]!.AsArray();var entries=draft.Root["Entries"]!.AsArray();
            Check(anchors.Count==x.Phases+1,"Original phase/end anchors + distinct layout");
            for(int i=0;i<definitions.Count;i++)
            {
                Check(XaiverHighEndTimelines.PhaseIndex(draft,e,i)==i,"Native phase entry selection");
                var phase=anchors[i]!.AsObject();var rows=XaiverUltimateTimelines.BossTrack(draft,phase);
                Check(rows.Count==definitions[i].Events+definitions[i].Sync,"Same original boss lane rows");
                Check(XaiverTimelineDraft.Seconds(anchors[i+1]!.AsObject(),"Time")-XaiverTimelineDraft.Seconds(phase,"Time")>
                    rows.Select(r=>r.PhaseSeconds).DefaultIfEmpty(0).Max(),"Never clip rows beyond median phase length");
                foreach(var r in rows)
                {
                    var detail=XaiverHighEndTimelines.Describe(draft,phase,entries[r.EntryIndex]!.AsObject());
                    Check(detail is not null&&detail.PhaseId==definitions[i].Id&&detail.SourceClock==definitions[i].SourceClock&&
                        detail.Kind is "參考事件" or "參考同步","Actual source local clock, repeated AID row identities");
                }
                Check(XaiverHighEndTimelines.PhaseNotes(draft,phase).Count(n=>n.StartsWith("來源分支／轉場"))==definitions[i].Transitions,
                    "Untimed branch shown as metadata, not fabricated timeline offset");
                Check(XaiverTimelineDraft.Text(phase["Sync"]!.AsObject(),"Type")== (i==0?"InCombat":"None"),"Never generate a live source CastStart anchor");
                if(e.Id=="m12s"&&i==2)Check(definitions[i].SourceClock=="m12s-p2"&&rows.Any(r=>r.SourceSeconds==0),
                    "Second fight independent source clock not shifted to concatenated nominal time");
            }
            var playback=new XaiverTimelinePlayback();playback.Load(plan);
            foreach(bool consent in new[]{false,true})
            {
                var ctx=new XaiverTimelineContext(9,32,e.Territory);
                Check(!playback.Arm(ctx,false,useLiveSkills:consent),"No arm even with live consent");
                playback.Observe(ctx,true,100000);playback.Process();Check(playback.NextLiveSkill()==null,"No real queue from nominal timing");
            }
            Reject(()=>draft.SharedAnchorDraft());Reject(()=>XaiverUltimateTimelines.CreatePhaseSyncTest(draft,0,32));
            foreach(string tamper in new[]{"action","scope","preview","source","marker"})
            {
                var copy=XaiverTimelineDraft.Open(draft.ToJson());
                switch(tamper)
                {
                    case "action": copy.Root["Entries"]![0]!["EntryGroup"]!["Actions"]![0]!["Type"]="queueaction";break;
                    case "scope":copy.Root["Meta"]!["TerritoryId"]=733;break;
                    case "preview":copy.Root["xaiverRaidPreview"]=XaiverUwuRaidPreview.Kind;break;
                    case "source":copy.Root["xaiverUltimateSource"]!["sha256"]="invalid";break;
                    case "marker":copy.Root["xaiverUltimateSource"]!["kind"]="custom";break;
                }
                Reject(()=>copy.Validate());
            }
            var folder=Directory.CreateTempSubdirectory("high-end-reference");
            try
            {
                var path=Path.Combine(folder.FullName,"draft.json");
                WriteNewDraftFile(path,draft.ToJson());var (copy,_)=ReadDraftFile(path);
                Check(JsonNode.DeepEquals(draft.Root,copy.Root)&&copy.Validate().ReferenceOnly&&XaiverHighEndTimelines.Source(copy)==e,
                    "Actual editor file save/open preserves original source facts");
            }
            finally{folder.Delete(true);}
        }
        Check((sumPh,sumE,sumS,sumTr,sumUnknown)==(23,300,194,38,111),"All 6 source counts");
        Console.WriteLine("PASS: six high-end references in original PTL editor, 23 phases/300 events/194 sync/38 transitions/111 unresolved, independent clock, source guards and save/reopen, never arm.");
    }
}
