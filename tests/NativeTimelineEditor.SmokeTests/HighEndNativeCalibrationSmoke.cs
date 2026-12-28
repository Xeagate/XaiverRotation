using System.Text.Json.Nodes;
using XaiverRotation.Engine;
using Model=XaiverRotation.Engine.XaiverHighEndNativeCalibration;
using static Xaiver.Dalamud.XaiverTimelineEditorData;

internal static class HighEndNativeCalibrationSmoke
{
    private static void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
    internal static void Run()
    {
        foreach(uint territory in new[]{1321u,1362u,1325u})
        {
            var s=Model.For(territory)!.Value;
            var encounter=XaiverHighEndTimelines.Encounters.Single(e=>e.Territory==territory);
            var draft=XaiverHighEndTimelines.CreateFullDraft(encounter);
            var phase=draft.Root["Anchors"]![0]!.AsObject();
            var rows=XaiverUltimateTimelines.BossTrack(draft,phase);
            var details=rows.Select(r=>XaiverHighEndTimelines.Describe(draft,phase,draft.Root["Entries"]![r.EntryIndex]!.AsObject())!).ToArray();
            var evt=details.Single(x=>x.SourceId==s.EventId);var syn=details.SingleOrDefault(x=>x.SourceId==s.SyncId);
            Check(evt.PhaseId=="p1"&&s.Shape.Radius==(territory==1362?40:60)&&s.Shape.AttackType==(territory==1325?3u:5u),
                "Exact source first event/radius/damage type");
            if(territory==1325)Check(syn is null&&s.SyncId is null&&!details.Any(x=>x.Kind=="參考同步"),"M11S source P1 has no sync row; no invented one");
            else Check(syn?.PhaseId=="p1","Existing source sync same provenance");
            Check(rows.Single(r=>XaiverHighEndTimelines.Describe(draft,phase,draft.Root["Entries"]![r.EntryIndex]!.AsObject())!.SourceId==s.EventId).SourceSeconds==s.ReferenceMs/1000m,
                "Exact opening source coordinate retained without use as trigger");
            Check(XaiverNativeDamageEventSpec.Find(territory,s.Aid)==null&&XaiverPartyRaidwideSpec.For(territory)==null,"No skill authority registration");
            Check(s.Shape.Matches(territory,s.BossOid,s.Aid,5,s.Aid,false,false,false,s.Category,50,2,0,s.Radius,s.AttackType,true,false),
                "Native Action sheet exact scope");
            Check(!s.Shape.Matches(territory,s.BossOid,s.Aid,5,s.Aid,false,false,false,s.Category,50,2,0,s.Radius+1,s.AttackType,true,false),"Wrong shape");
            Check(!s.Shape.Matches(territory,s.BossOid,s.Aid,5,s.Aid,false,false,false,s.Category,50,2,0,s.Radius,s.AttackType==3?5u:3u,true,false),"Wrong physical/magical metadata");
            foreach(long delay in new[]{400L,25_000L})
            {
                var tracker=new Model();long now=100_000; const ulong id=0x10001;
                Model.Actor A(bool combat=true,bool casting=false,long elapsed=0,uint aid=0,ulong instance=id,bool shape=true,bool native=true,ulong target=id,bool interruptible=false,long duration=5000,bool eligible=true)
                    =>new(instance,s.BossOid,eligible,combat,casting,aid,native,shape,interruptible,target,elapsed,duration);
                void Frame(bool combat,params Model.Actor[] a){tracker.Observe(new(now,s.Territory,s.ContentFinder,9,true,combat,a));now+=100;}
                Check(!tracker.Prepare(s.Territory,s.ContentFinder,9,true,true),"No midpull prep");
                Check(tracker.Prepare(s.Territory,s.ContentFinder,9,true,false),"Read-only prep");
                Frame(false,A(false));Frame(false,A(false));Frame(true,A());
                for(long t=0;t<delay;t+=100)Frame(true,A());
                long begin=now;
                Frame(true,A(casting:true,aid:s.Aid));
                tracker.Observe(new(now-100,s.Territory,s.ContentFinder,9,true,true,[A(casting:true,aid:s.Aid)]));
                Frame(true,A(casting:true,elapsed:100,aid:s.Aid));
                var ev=tracker.Evidence!.Value;
                Check(tracker.State==Model.Status.ObservedStart&&ev.Start==begin-100200&&ev.End-ev.Start==5000&&ev.Boss==id,
                    "Actual first readbar may start early or late without reference window");
                Check(tracker.Project(draft,evt) is not null&&(syn is null||tracker.Project(draft,syn)==tracker.Project(draft,evt)),
                    "Same readbar projects into exact original source event and sync without extra occurrence");
                foreach(var other in details.Where(x=>x.SourceId!=evt.SourceId&&x.SourceId!=syn?.SourceId&&x.SourceId!=Model.ForNext(territory)?.SyncId))
                    Check(tracker.Project(draft,other)==null,"Other source rows remain reference only");
                foreach(var later in draft.Root["Anchors"]!.AsArray().OfType<JsonObject>().Skip(1)
                    .Where(a=>XaiverTimelineDraft.Flag(a,"IsPhaseAnchor")))
                    foreach(var laterRow in XaiverUltimateTimelines.BossTrack(draft,later))
                    {
                        var laterDetail=XaiverHighEndTimelines.Describe(draft,later,draft.Root["Entries"]![laterRow.EntryIndex]!.AsObject())!;
                        Check(tracker.Project(draft,laterDetail)==null,"Later phase never borrows opening evidence");
                    }
                var otherDraft=XaiverHighEndTimelines.CreateFullDraft(XaiverHighEndTimelines.Encounters.First(e=>e.Territory!=territory));
                Check(tracker.Project(otherDraft,evt)==null,"Other source cannot borrow same fact");
                for(long t=200;t<5000;t+=100)Frame(true,A(casting:true,elapsed:t,aid:s.Aid));
                Frame(true,A());
                Check(tracker.State==Model.Status.RetainedStart&&tracker.Evidence!.Value.Start==ev.Start&&
                    tracker.Note.Contains("不代表效果"),"Readbar cessation not an effect");
                Frame(true,A(casting:true,aid:s.Aid));
                Check(tracker.Evidence!.Value.Start==ev.Start,"Later duplicate readbar cannot rebind ordinal");
                var dupe=XaiverTimelineDraft.Open(draft.ToJson());
                var original=dupe.Root["Entries"]!.AsArray().OfType<JsonObject>().Single(a=>
                    XaiverTimelineDraft.Text(a["xaiverUltimateCue"]?.AsObject(),"factId")==evt.SourceId);
                dupe.Root["Entries"]!.AsArray().Add(original.DeepClone());
                Check(tracker.Project(dupe,evt)==null,"Duplicate source rows cannot double-project");
                tracker.Reset();Check(tracker.Evidence is null&&tracker.Project(draft,evt)==null,"Wipe/reset clears");
            }
            // Independent negative fixtures. The start cannot be synthesized from a
            // late first sample or an already observed wrong primary action.
            foreach(string flaw in new[]{"wrongDuty","wrongActor","gap","order","late","duplicate","foreignCast","badShape","badNative","badTarget","badDuration","interruption","duplicateConflict","wrongFirst","missing","noPrepull","otherBoss","scope","owner","quiet"})
            {
                var t=new Model();long now=1000;const ulong id=11;
                Model.Actor A(bool combat=true,bool casting=false,long progress=0,uint aid=0,ulong instance=id,bool shape=true,bool native=true,ulong target=id,long duration=5000)
                    =>new(instance,s.BossOid,true,combat,casting,aid,native,shape,false,target,progress,duration);
                void F(bool combat,params Model.Actor[] a){t.Observe(new(now,s.Territory,s.ContentFinder,9,true,combat,a));now+=100;}
                Check(t.Prepare(s.Territory,s.ContentFinder,9,true,false),"Explicit prep");
                if(flaw!="noPrepull")F(false,A(false));
                F(true,A());
                if(flaw=="wrongDuty")t.Observe(new(now,s.Territory,s.ContentFinder+1,9,true,true,[A(casting:true,aid:s.Aid)]));
                else if(flaw=="wrongActor")F(true,A(casting:true,aid:s.Aid,instance:99));
                else if(flaw=="gap"){now+=900;F(true,A(casting:true,aid:s.Aid));}
                else if(flaw=="order"){now-=200;F(true,A(casting:true,aid:s.Aid));}
                else if(flaw=="late")F(true,A(casting:true,progress:1000,aid:s.Aid));
                else if(flaw=="duplicate")F(true,A(casting:true,aid:s.Aid),A(casting:true,aid:s.Aid,instance:98));
                else if(flaw=="foreignCast")F(true,A(casting:true,aid:s.Aid),A(casting:true,aid:s.Aid,instance:98) with {Oid=s.BossOid+1});
                else if(flaw=="badShape")F(true,A(casting:true,aid:s.Aid,shape:false));
                else if(flaw=="badNative")F(true,A(casting:true,aid:s.Aid,native:false));
                else if(flaw=="badTarget")F(true,A(casting:true,aid:s.Aid,target:9));
                else if(flaw=="badDuration")F(true,A(casting:true,aid:s.Aid,duration:4900) with {DurationMs=4700});
                else if(flaw=="interruption"){F(true,A(casting:true,aid:s.Aid));F(true,A());}
                else if(flaw=="duplicateConflict"){F(true,A(casting:true,aid:s.Aid));t.Observe(new(now-100,s.Territory,s.ContentFinder,9,true,true,[A()]));}
                else if(flaw=="wrongFirst"){F(true,A(casting:true,aid:s.Aid+1));F(true,A(casting:true,aid:s.Aid));}
                else if(flaw=="missing")F(true);
                else if(flaw=="otherBoss")t.Observe(new(now,s.Territory,s.ContentFinder,9,true,true,[A(casting:true,aid:s.Aid)],true));
                else if(flaw=="scope")t.Observe(new(now,733,s.ContentFinder,9,true,true,[A(casting:true,aid:s.Aid)]));
                else if(flaw=="owner")t.Observe(new(now,s.Territory,s.ContentFinder,10,true,true,[A(casting:true,aid:s.Aid)]));
                else if(flaw=="quiet")t.Observe(new(now,s.Territory,s.ContentFinder,9,false,true,[A(casting:true,aid:s.Aid)]));
                Check(t.Evidence is null&&t.Project(draft,evt)==null,"Negative evidence: "+flaw);
            }
            Check(draft.Validate().ReferenceOnly&&!draft.Validate().CanArm,"Original chart never gains runtime authority");
            var tmp=Directory.CreateTempSubdirectory("high-end-native-calibration");
            try
            {
                var file=Path.Combine(tmp.FullName,"source.json");
                WriteNewDraftFile(file,draft.ToJson());var (read,_)=ReadDraftFile(file);
                Check(JsonNode.DeepEquals(read.Root,draft.Root)&&read.Validate().ReferenceOnly,"Original source save/reopen unchanged");
            }
            finally{tmp.Delete(true);}
        }
        // The first primary M10S cast is Hot Impact, not Divers' Dare.
        // Never expand an opening observer to a later P1 raidwide based on reference time.
        var m10=XaiverHighEndTimelines.CreateFullDraft(XaiverHighEndTimelines.Encounters.Single(e=>e.Territory==1323));
        var m10phase=m10.Root["Anchors"]![0]!.AsObject();
        var m10rows=XaiverUltimateTimelines.BossTrack(m10,m10phase);
        Check(m10rows.Any(r=>r.Name.Contains("46520"))&&m10rows.First().Name.Contains("46518")&&Model.For(1323)==null,
            "M10S valid later P1 source, but first primary cast distinct; no shortcut");
        var rejected=new Model();
        Check(!rejected.Prepare(1323,1071,9,true,false)&&m10.Validate().ReferenceOnly&&!m10.Validate().CanArm,
            "M10S remains reference-only in this opening witness");
        Console.WriteLine("PASS: M9S/EX75/M11S original source first event + existing sync read-only opening readbar, real early/late pull edges, invalid/gap/foreign/duplicate/cancel/wipe, no effect or action authority.");
    }
}
