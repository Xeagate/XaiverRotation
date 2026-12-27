using XaiverRotation.Engine;
using System.Text.Json.Nodes;

namespace XaiverRotation.SmokeTests;

internal static class XaiverUwuAnchorAuditTests
{
    public static void Run()
    {
        const uint G=XaiverUwuRaidPreview.Garuda,I=XaiverUwuRaidPreview.Ifrit,T=XaiverUwuRaidPreview.Titan,U=XaiverUwuRaidPreview.Ultima;
        const ulong garuda=11,ifrit=12,titan=13,ultima=14;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        XaiverUwuActor A(ulong id,uint oid,long start=0,uint cast=0,bool targetable=true,uint hp=100,bool dead=false,long len=0)
            =>new(id,oid,targetable,dead,hp,cast,start,NativeCastLength:len);
        foreach (var delay in new long[]{100,35_000})
        {
            var w=new XaiverUwuRaidPreview();long now=0;
            void Frame(params XaiverUwuActor[] a){w.Observe(now,a,false);now+=100;}
            Frame(A(garuda,G),A(garuda+100,G));Check(w.Phase==0,"Duplicate Garuda cannot select arbitrary opening actor.");
            Frame(A(garuda,G));Check(w.Phase==1,"Unique Garuda observed");
            Frame(A(garuda,G,targetable:false),A(ifrit,I,now,11102));Check(w.Phase==1&&!w.MayHoldIntermission,"Garuda living downtime is not exit.");
            Frame(A(ifrit,I,now,11102));Check(w.Phase==1,"Missing Garuda sample is not exit.");
            now+=delay;Frame(A(garuda,G));Check(w.Phase==1,"Returning same Garuda retains phase.");
            Frame(A(garuda,G,hp:1),A(ifrit,I,now,11102));Check(w.Phase==1,"HP1 while targetable is not exit.");
            Frame(A(garuda+100,G,targetable:false,hp:1),A(ifrit,I,now,11102));Check(w.Phase==1,"Wrong Garuda instance cannot end phase.");
            Frame(A(garuda,G,targetable:false,hp:1),A(ifrit,I,now,11102),A(ifrit+100,I,now,11097));Check(w.Phase==1&&w.MayHoldIntermission,"Verified prior exit, ambiguous four-Ifrit-family candidate not chosen.");
            now+=delay;Frame(A(ifrit,I,now,11102),A(ifrit+200,I,now,11097,targetable:false));Check(w.Phase==2,"Unique selectable actual Ifrit after verified exit.");
            Frame(A(ifrit,I,targetable:false),A(titan,T,now,11517,targetable:false));Check(w.Phase==2&&!w.MayHoldIntermission,"Ifrit downtime not Titan transition.");
            Frame(A(titan,T,now,11517,targetable:false));Check(w.Phase==2,"Ifrit disappearance alone not exit.");
            Frame(A(ifrit,I),A(titan,T,now,11517,targetable:false));Check(w.Phase==2,"Returning Ifrit unchanged.");
            Frame(A(ifrit+200,I,targetable:false,hp:1),A(titan,T,now,11517,targetable:false));Check(w.Phase==2,"Ifrit clone HP1 not actual exit.");
            Frame(A(ifrit,I,dead:true,targetable:false,hp:0),A(titan,T,now,11517,targetable:false),A(titan+200,T,now,11517,targetable:false));Check(w.Phase==2&&w.MayHoldIntermission,"Verified Ifrit dead but two Titans ambiguous.");
            now+=delay;Frame(A(titan,T,now,11517,targetable:false));Check(w.Phase==3,"Fresh unique Titan opening after valid prior exit.");
            Frame(A(titan,T,targetable:false),A(ultima,U,now,11147,targetable:false));Check(w.Phase==3,"Alive Titan hidden, Ultima cannot open.");
            Frame(A(ultima,U,now,11147,targetable:false));Check(w.Phase==3,"Absent Titan not exit.");
            Frame(A(titan,T,targetable:false,hp:1),A(ultima,U,now,11147,targetable:false),A(ultima+200,U,now,11147,targetable:false));Check(w.Phase==3&&w.MayHoldIntermission,"Verified Titan exit, two Ultimas ambiguous.");
            Frame(A(ultima,U,now,11147,targetable:false));Check(w.Phase==4&&w.CurrentAttackableBoss is null,"Actual debut 11147 only phase, not targetability.");
            Frame(A(ultima+200,U,now,11143,len:4000));Check(w.CurrentAttackableBoss is null,"Different Ultima cannot bind.");
            Frame(A(ultima,U));Check(w.CurrentAttackableBoss?.Instance==ultima,"Positive bound Ultima becomes selectable.");
            foreach(var len in new long[]{0,3849,3850,4000,4150,4151})
            {
                now+=4000;
                var cues=w.Observe(now,[A(ultima,U,now,11143,len:len)],false);
                Check(cues.Single(x=>x.Action==11143).ExecutableBossCast.HasValue==(len is >=3850 and <=4150),"Hint may show but only exact 4s native cast can bind.");
            }
            w.Reset();Check(w.Phase==0&&!w.MayHoldIntermission&&w.CurrentAttackableBoss is null,"Reset clears prior phase/target proof.");
            Frame(A(ultima,U,now,11143,len:4000));Check(w.Phase==0,"No old-pull resurrection.");
        }
        // Full public read-only plan can be loaded unchanged and armed for every
        // general combat job; positive intermission is bounded and never queues
        // a skill even when the player's consent switch is on.
        var original=XaiverTimelinePlan.UwuRaidPreviewSource();
        foreach(var row in XaiverRoleLab.Jobs)
        {
            var plan=XaiverTimelinePlan.Parse(original);var pb=new XaiverTimelinePlayback();pb.Load(plan);
            var ctx=new XaiverTimelineContext(9,row.Row,777);Check(pb.Arm(ctx,false,useLiveSkills:true),"All-job original observer arm "+row.Row);
            pb.Observe(ctx,true,100000);pb.ObserveUwuRaid([A(garuda,G)]);
            pb.Observe(ctx,true,100100);pb.ObserveUwuRaid([A(garuda,G,targetable:false,hp:1)]);
            pb.Observe(ctx,false,120000);Check(pb.InProgress,"Observed real Garuda retirement holds short out-of-combat intermission.");
            pb.Observe(ctx,true,120100);pb.ObserveUwuRaid([A(ifrit,I,20100,11102)]);
            Check(pb.Recent.Any(x=>x.Label.Contains("伊弗利特"))&&pb.NextLiveSkill() is null,"Cross-job observed actual phase, no default skills.");
            pb.OnDutyWipe(false);Check(!pb.InProgress&&pb.NextLiveSkill() is null,"Wipe clears prior phase and no automatic skills.");
        }
        // Hold is specifically bounded; no polling or fixed seconds can
        // authorize the next pull after the allowed intermission expires.
        var endHold=new XaiverTimelinePlayback();var holdContext=new XaiverTimelineContext(9,31,777);
        endHold.Load(XaiverTimelinePlan.Parse(original));Check(endHold.Arm(holdContext,false),"Observed read-only arm.");
        endHold.Observe(holdContext,true,1000);endHold.ObserveUwuRaid([A(garuda,G)]);
        endHold.Observe(holdContext,true,1100);endHold.ObserveUwuRaid([A(garuda,G,targetable:false,hp:1)]);
        endHold.Observe(holdContext,false,91101);Check(!endHold.InProgress,"Intermission lease expires, no old pull continuation.");
        // Import through the same editor file-reader entry point. Original
        // embedded 221 hints are preserved; annotation cannot grant execution.
        var dir=new DirectoryInfo(AppContext.BaseDirectory);
        while(dir is not null&&!File.Exists(Path.Combine(dir.FullName,"examples/uwu-anchor-audit/uwu-reference-audit.json")))dir=dir.Parent;
        Check(dir is not null,"Reference audit original file present.");
        var file=Path.Combine(dir!.FullName,"examples/uwu-anchor-audit/uwu-reference-audit.json");
        var (reference,origin)=Xaiver.Dalamud.XaiverTimelineEditorData.ReadDraftFile(file);
        var parsed=reference.Validate();var embeddedDraft=XaiverUltimateTimelines.CreateFullDraft(XaiverUltimateTimelines.Encounters.Single(x=>x.Territory==777));
        var embedded=embeddedDraft.Validate();
        Check(reference.IsFullUltimateReference&&parsed.CueCount==221&&parsed.CueCount==embedded.CueCount&&
            parsed.ReferenceOnly&&!parsed.CanArm&&!parsed.HasLiveSkillNodes&&parsed.ReferenceRehearsal().Count==221,
            "Original full UWU 221 cues preserved, reference annotations never execute.");
        Check(reference.Root["xaiverUwuAnchorAudit"]!["Rows"]!.AsArray().Count==38&&
            reference.Root["Entries"]!.AsArray().OfType<JsonObject>().Count(e=>e["xaiverUwuAnchorAudit"] is not null)==127,
            "All source row mappings retained in original editor and 127 annotated source cue rows.");
        // Compare everything except fresh GUID identity and documented labels /
        // metadata. Original source-line, branch, phase, offset, ordering and
        // relative anchor positions must remain identical.
        JsonObject[] Nodes(XaiverTimelineDraft a,string k)=>a.Root[k]!.AsArray().OfType<JsonObject>().ToArray();
        var beforeAnchors=Nodes(embeddedDraft,"Anchors");var afterAnchors=Nodes(reference,"Anchors");
        Check(beforeAnchors.Length==afterAnchors.Length,"No phase anchors changed.");
        for(int index=0;index<beforeAnchors.Length;index++)
        {
            var before=(JsonObject)beforeAnchors[index].DeepClone();var after=(JsonObject)afterAnchors[index].DeepClone();
            before.Remove("Guid");after.Remove("Guid");Check(JsonNode.DeepEquals(before,after),"Original identical anchor values "+index);
        }
        var beforeEntries=Nodes(embeddedDraft,"Entries");var afterEntries=Nodes(reference,"Entries");
        for(int index=0;index<beforeEntries.Length;index++)
        {
            var before=(JsonObject)beforeEntries[index].DeepClone();var after=(JsonObject)afterEntries[index].DeepClone();
            var bi=Array.FindIndex(beforeAnchors,a=>XaiverTimelineDraft.Text(a,"Guid")==XaiverTimelineDraft.Text(before,"StartAnchorGuid"));
            var ai=Array.FindIndex(afterAnchors,a=>XaiverTimelineDraft.Text(a,"Guid")==XaiverTimelineDraft.Text(after,"StartAnchorGuid"));
            Check(ai==bi&&ai>=0,"Original entry assigned to identical phase index.");
            before.Remove("Guid");after.Remove("Guid");before.Remove("StartAnchorGuid");after.Remove("StartAnchorGuid");
            // The new built-in action is the sole permitted additive difference;
            // the archived reference file and every original action stay intact.
            var actions=before["EntryGroup"]!["Actions"]!.AsArray();
            foreach(var typed in actions.OfType<JsonObject>().Where(a=>XaiverTimelineDraft.Text(a,"Type")=="partyMitigationByJob").ToArray())
            {
                Check(!XaiverTimelineDraft.Flag(typed,"Enabled")&&(before["xaiverUltimateCue"]!["line"]!.GetValue<int>() is 172 or 234),"Only two reviewed UWU default-off original rows differ.");
                actions.Remove(typed);
            }
            if(after.Remove("xaiverUwuAnchorAudit"))
            {
                var label=before["Name"]!.GetValue<string>();Check(after["Name"]!.GetValue<string>().StartsWith(label+"｜AID "),"Only documented annotation added to original name.");
                after["Name"]=before["Name"]!.DeepClone();
                after["EntryGroup"]!["Actions"]![0]!["Message"]=before["EntryGroup"]!["Actions"]![0]!["Message"]!.DeepClone();
            }
            Check(JsonNode.DeepEquals(before,after),"Every original reference row's source, branch, time and behavior unchanged: "+index);
        }
        foreach(var job in XaiverRoleLab.Jobs)
        {
            var copy=XaiverTimelineDraft.Open(reference.ToJson());copy.Root["Meta"]!["JobId"]=job.Row;
            var scoped=copy.Validate();Check(scoped.Matches(job.Row,777)&&scoped.ReferenceOnly&&!scoped.CanArm&&!scoped.HasLiveSkillNodes,
                "Reference editor can switch job without importing executable skills.");
        }
        // Existing explicit protected binding only. A 4s native cast works,
        // a canceled cast retires pending work and duplicates never requeue.
        var draft=JsonNode.Parse(original)!.AsObject();
        draft["xaiverRaidBindings"]=JsonNode.Parse("""[{"TriggerActionId":11143,"RequireObservedBoss":true,"Action":{"Type":"queueaction","ActionId":2878,"JobId":31}}]""");
        var p=new XaiverTimelinePlayback();var context=new XaiverTimelineContext(9,31,777);p.Load(XaiverTimelinePlan.Parse(draft.ToJsonString()));
        Check(p.Arm(context,false,useLiveSkills:true),"Already-authorized existing binding.");
        long at=0;const long start=500000;
        void F(params XaiverUwuActor[] a){p.Observe(context,true,start+at);p.ObserveUwuRaid(a);at+=100;}
        F(A(garuda,G));F(A(garuda,G,targetable:false,hp:1),A(ifrit,I,at,11102));
        F(A(ifrit,I,targetable:false,hp:1),A(titan,T,at,11517,targetable:false));
        F(A(titan,T,targetable:false,hp:1),A(ultima,U,at,11147,targetable:false));F(A(ultima,U));
        F(A(ultima,U,at,11143,len:3000));Check(p.NextLiveSkill() is null,"Wrong native duration cannot queue.");
        at+=4000;long observed=at;F(A(ultima,U,at,11143,len:4000));
        Check(p.NextLiveSkill() is { ScopedUwuPurgeCastAt:not null },"Exact valid 4s current cast creates scoped ticket.");
        F(A(ultima,U));Check(p.NextLiveSkill() is null,"Interrupted cast retires pending ticket.");
        F(A(ultima,U,observed,11143,len:4000));Check(p.NextLiveSkill() is null,"Same old cast is not requeued.");
        Console.WriteLine("PASS: UWU verified actual primal retirement, duplicate actors, missing/return/downtime, early/late transitions, 21-job hints, exact native Tank Purge length and cancellation.");
    }
}
