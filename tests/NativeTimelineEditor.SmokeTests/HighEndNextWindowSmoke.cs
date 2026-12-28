using System.Text.Json.Nodes;
using XaiverRotation.Engine;
using Model=XaiverRotation.Engine.XaiverHighEndNativeCalibration;

internal static class HighEndNextWindowSmoke
{
    static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    internal static void Run()
    {
        foreach(uint territory in new[]{1321u,1362u,1325u})
        {
            var s=Model.For(territory)!.Value;var sourceNext=Model.ForNext(territory);
            var encounter=XaiverHighEndTimelines.Encounters.Single(x=>x.Territory==territory);
            var draft=XaiverHighEndTimelines.CreateFullDraft(encounter);string original=draft.ToJson();
            var phase=draft.Root["Anchors"]![0]!.AsObject();
            var rows=XaiverUltimateTimelines.BossTrack(draft,phase);
            var entries=draft.Root["Entries"]!.AsArray();
            var details=rows.Select(r=>XaiverHighEndTimelines.Describe(draft,phase,entries[r.EntryIndex]!.AsObject())!).ToArray();
            if(sourceNext is { } ns)
            {
                var detail=details.Single(d=>d.SourceId==ns.SyncId);
                Check(detail.Kind=="參考同步"&&detail.SourceClock==encounter.Id&&
                    rows.Single(r=>XaiverHighEndTimelines.Describe(draft,phase,entries[r.EntryIndex]!.AsObject())!.SourceId==ns.SyncId).SourceSeconds==ns.ReferenceMs/1000m,
                    "Exact pinned source second start");
                Check(ns.ReferenceMs-s.ReferenceMs==(territory==1321?10162:12558),"Same source clock, start-to-start delta");
                Check(ns.NativeVisualVerified==(territory==1321)&&ns.SourceHash==XaiverHighEndTimelines.SourceHash(encounter),"Pinned source clock; EX75 visual row unverified");
                if(territory==1321)
                {
                    Check(ns.MatchVisual(1321,0x4ADF,45914,3,45914,false,false,false,4,30,1,0,0,0,true,false),"Exact native visual row");
                    Check(!ns.MatchVisual(1321,0x4ADF,45914,3,45914,false,false,false,4,30,1,0,0,5,true,false),"Reject damage classification borrowed by visual");
                    Check(!ns.MatchVisual(1321,0x4ADF,45951,5,45951,false,false,false,4,50,2,100,6,5,false,true),"Helper effect not visual start");
                }
                else Check(!ns.MatchVisual(1362,0x4DC1,49975,7,49975,false,false,false,2,70,1,0,0,0,true,false),"Never claim EX75 next native row from guessed fields");
            }
            else Check(territory==1325&&!details.Any(d=>d.Kind=="參考同步"),"M11S has no P1 sync, no invented projection");
            foreach(long firstDelay in new[]{500L,25_000L})
            foreach(long secondDelay in new[]{7000L,16000L})
            {
                var model=new Model();const ulong actor=19,boss=101;long tick=100000;
                Model.Actor A(bool combat=true,bool casting=false,uint aid=0,long progress=0,long length=5000,ulong instance=boss,bool shape=true)
                    =>new(instance,s.BossOid,true,combat,casting,aid,true,shape,false,instance,progress,length);
                void F(bool combat,Model.Actor a,bool boundary=false,bool competitor=false){model.Observe(new(tick,s.Territory,s.ContentFinder,actor,true,combat,[a],competitor,boundary));tick+=100;}
                Check(model.Prepare(territory,s.ContentFinder,actor,true,false),"Prepare explicit read-only");
                F(false,A(false));F(false,A(false));F(true,A());
                for(long i=0;i<firstDelay;i+=100)F(true,A());
                long initial=tick;F(true,A(casting:true,aid:s.Aid));
                var first=model.Evidence!.Value;
                if(sourceNext is { } nw)
                {
                    var window=model.ProjectNext(draft)!.Value;
                    Check(window.State==Model.NextStatus.Estimated&&window.EstimatedStart==first.Start+nw.ReferenceMs-s.ReferenceMs&&
                        window.Lower==window.EstimatedStart-3000&&window.Upper==window.EstimatedStart+3000&&window.Actual is null,
                        "Shift only next nominal readbar range; no effect claim");
                    var detail=details.Single(x=>x.SourceId==nw.SyncId);
                    Check(model.Project(draft,detail)!.Contains("估計"),"Original next sync row advisory label");
                    foreach(var other in details.Where(d=>d.SourceId!=nw.SyncId&&d.SourceId!=s.EventId&&d.SourceId!=s.SyncId))
                        Check(model.Project(draft,other)==null,"No other source row, helper or effect projected");
                    foreach(string tamper in new[]{"missing","duplicate","clock","offset","phase","source","anchor"})
                    {
                        var copy=XaiverTimelineDraft.Open(original);
                        var copyEntries=copy.Root["Entries"]!.AsArray();
                        var row=copyEntries.OfType<JsonObject>().Single(r=>XaiverTimelineDraft.Text(r["xaiverUltimateCue"]!.AsObject(),"factId")==nw.SyncId);
                        switch(tamper)
                        {
                            case "missing":copyEntries.Remove(row);break;
                            case "duplicate":copyEntries.Add(row.DeepClone());break;
                            case "clock":row["xaiverUltimateCue"]!["sourceClock"]="unknown-clock";break;
                            case "offset":row["Offset"]=987;break;
                            case "phase":row["StartAnchorGuid"]=copy.Root["Anchors"]![1]!["Guid"]!.DeepClone();break;
                            case "source":copy.Root["xaiverUltimateSource"]!["sha256"]="unknown";break;
                            case "anchor":copy.Root["Anchors"]![0]!["Sync"]!["Type"]="None";break;
                        }
                        Check(model.ProjectNext(copy)==null,"Edited or missing source: "+tamper);
                    }
                }
                else Check(model.ProjectNext(draft)==null,"No M11S next estimate");
                for(long t=100;t<5000;t+=100)F(true,A(casting:true,aid:s.Aid,progress:t));
                F(true,A());
                if(sourceNext is not { } next)continue;
                for(long t=5100;t<secondDelay;t+=100)F(true,A());
                var pending=model.ProjectNext(draft)!.Value;
                if(secondDelay>next.ReferenceMs-s.ReferenceMs+next.AfterMs+100)
                    Check(pending.State==Model.NextStatus.Expired&&model.Project(draft,details.Single(d=>d.SourceId==next.SyncId))==null,
                        "Expired source search range no longer pretends future time");
                F(true,A(casting:true,aid:next.Aid,length:territory==1321?3000:7000));
                var observed=model.ProjectNext(draft)!.Value;
                if(territory==1321)
                {
                    Check(observed.State==Model.NextStatus.ObservedStart&&observed.Actual?.Start==first.Start+secondDelay&&
                        observed.ErrorMs==secondDelay-(next.ReferenceMs-s.ReferenceMs),"Independent early or late actual second readbar and measured estimate error");
                    Check(model.Project(draft,details.Single(d=>d.SourceId==next.SyncId))!.Contains("本場第二讀條"),"Original next source sync now shows actual readbar only");
                    for(long t=100;t<3000;t+=100)F(true,A(casting:true,aid:next.Aid,progress:t,length:3000));
                    F(true,A());
                    Check(model.ProjectNext(draft)!.Value.State==Model.NextStatus.RetainedStart,"Second readbar disappearance not effect");
                    F(true,A(casting:true,aid:next.Aid,length:3000));
                    Check(model.ProjectNext(draft)!.Value.Actual?.Start==observed.Actual?.Start,"No later duplicate replaces second");
                }
                else Check(observed.State==Model.NextStatus.UnverifiedCandidate&&observed.Actual is null&&
                    model.Project(draft,details.Single(d=>d.SourceId==next.SyncId))==null,"EX75 readbar candidate evidence missing game metadata; no native second");
                foreach(var later in draft.Root["Anchors"]!.AsArray().OfType<JsonObject>().Skip(1).Where(a=>XaiverTimelineDraft.Flag(a,"IsPhaseAnchor")))
                    foreach(var row in XaiverUltimateTimelines.BossTrack(draft,later))
                        Check(model.Project(draft,XaiverHighEndTimelines.Describe(draft,later,entries[row.EntryIndex]!.AsObject())!)==null,"Never cross source phase/branch");
                model.Reset();Check(model.ProjectNext(draft)==null,"Wipe/stop clears both");
            }
            if(sourceNext is { } n)
            foreach(string scenario in new[]{"firstCancel","branch","otherCast","helper","otherBoss","missing","badVisual","secondCancel","gap","quiet","wipe","foreign"})
            {
                var m=new Model();long t=10000;const ulong owner=9,id=10;
                Model.Actor A(bool combat=true,bool cast=false,uint aid=0,long progress=0,long length=5000,bool shape=true,ulong instance=id)
                    =>new(instance,s.BossOid,true,combat,cast,aid,true,shape,false,instance,progress,length);
                void F(bool combat,Model.Actor a,bool boundary=false,bool competitor=false)
                {m.Observe(new(t,s.Territory,s.ContentFinder,owner,true,combat,[a],competitor,boundary));t+=100;}
                Check(m.Prepare(territory,s.ContentFinder,owner,true,false),"Negative prep");F(false,A(false));F(true,A());
                F(true,A(cast:true,aid:s.Aid));
                if(scenario=="firstCancel")
                {F(true,A());Check(m.Evidence is null&&m.ProjectNext(draft)==null,"First cancel removes projection");continue;}
                for(long i=100;i<5000;i+=100)F(true,A(cast:true,aid:s.Aid,progress:i));F(true,A());
                if(scenario=="branch")F(true,A(),boundary:true);
                else if(scenario=="otherCast")F(true,A(cast:true,aid:n.Aid+1));
                else if(scenario=="helper")F(true,A(cast:true,aid:45951));
                else if(scenario=="otherBoss")F(true,A(),competitor:true);
                else if(scenario=="missing"){m.Observe(new(t,s.Territory,s.ContentFinder,owner,true,true,[]));t+=100;}
                else if(scenario=="badVisual")F(true,A(cast:true,aid:n.Aid,shape:false,length:3000));
                else if(scenario=="secondCancel"){F(true,A(cast:true,aid:n.Aid,length:3000));F(true,A());}
                else if(scenario=="gap"){t+=500;F(true,A());}
                else if(scenario=="quiet"){m.Observe(new(t,s.Territory,s.ContentFinder,owner,false,true,[A()]));t+=100;}
                else if(scenario=="wipe")m.Reset();
                else if(scenario=="foreign"){m.Observe(new(t,s.Territory,s.ContentFinder,owner,true,true,[A(),A(cast:true,aid:n.Aid,instance:99) with {Oid=s.BossOid+1}]));t+=100;}
                Check(m.ProjectNext(draft) is not {State:Model.NextStatus.Estimated or Model.NextStatus.ObservedStart}&&
                    m.ProjectNext(draft)?.Actual is null,"Stop projection without verified next: "+scenario);
                if(scenario is "branch" or "otherCast" or "helper" or "otherBoss" or "missing" or "badVisual" or "secondCancel" or "foreign")
                    Check(m.Evidence is not null,"Keep prior first actual evidence, do not fake second "+scenario);
            }
            Check(draft.ToJson()==original&&draft.Validate().ReferenceOnly&&!draft.Validate().CanArm,"No mutation or live authority");
        }
        Console.WriteLine("PASS: bounded same-source next-start estimate M9/EX75, independent M9 visual actual/error, EX75 reference-only candidate, M11 no forecast; branch/source/gap/cancel/duplicate/expiry never project effects or later phases.");
    }
}
