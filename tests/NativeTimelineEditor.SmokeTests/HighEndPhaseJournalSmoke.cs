using System.Text.Json.Nodes;
using XaiverRotation.Engine;
using M=XaiverRotation.Engine.XaiverHighEndNativeCalibration;
using J=XaiverRotation.Engine.XaiverHighEndPhaseJournal;

internal static class HighEndPhaseJournalSmoke
{
    static void Check(bool x,string msg){if(!x)throw new InvalidOperationException(msg);}
    internal static void Run()
    {
        var s=M.For(1321)!.Value;
        var encounter=XaiverHighEndTimelines.Encounters.Single(e=>e.Id=="m9s");
        var draft=XaiverHighEndTimelines.CreateFullDraft(encounter);string original=draft.ToJson();
        var phase=draft.Root["Anchors"]![0]!.AsObject();
        var entries=draft.Root["Entries"]!.AsArray();
        XaiverHighEndTimelines.Detail D(string id)=>XaiverUltimateTimelines.BossTrack(draft,phase)
            .Select(row=>XaiverHighEndTimelines.Describe(draft,phase,entries[row.EntryIndex]!.AsObject())!)
            .Single(d=>d.SourceId==id);
        Check(J.ForShape(1321,45898,0x4ADF)!.Value.Match(0x4ADF,45898,4.1f,45898,false,false,true,4,41,1,100,0,0,false,false),
            "Ground visual exact local row, no target claim");
        Check(!J.ForShape(1321,45898,0x4ADF)!.Value.Match(0x4ADF,45898,5f,45898,false,false,true,4,41,1,100,0,0,false,false),
            "Animation duration not actual readbar");
        Check(J.ForShape(1321,45941,0x4ADF)==null&&J.ForShape(1321,46854,0x4AE0)==null,"Actor role and unbound fallback distinct");
        foreach(string scenario in new[]{"early","late","wrongThird","cancelThird","duplicateActor","wrongCohort","noCohort","cancelFifth","earlyBoundary","unknownPrimary","duplicateAdd","gap","sameSample","wipe"})
        {
            var m=new M();long tick=100000;const ulong owner=15,boss=100;
            M.Actor A(uint aid=0,long progress=0,long length=0,bool eligible=true,bool combat=true)=>new(boss,0x4ADF,eligible,combat,aid!=0,aid,true,true,false,boss,progress,length,true,eligible);
            M.Actor C(ulong instance,uint aid=45941,long progress=0,long length=1000,uint oid=0x4C2F,bool targetable=true)=>new(instance,oid,true,true,aid!=0,aid,true,true,false,instance,progress,length,true,targetable);
            void F(M.Actor a,params M.Actor[] extras)
            {
                m.Observe(new(tick,1321,s.ContentFinder,owner,true,true,[a,..extras],extras.Length>0,
                    extras.Any(x=>x.Aid is 46853 or 46854||x.Oid==0x4AE0&&x.Targetable)));tick+=100;
            }
            void Cast(uint aid,long length)
            {for(long p=0;p<length;p+=100)F(A(aid,p,length));F(A());}
            Check(m.Prepare(1321,s.ContentFinder,owner,true,false),"prep");
            m.Observe(new(tick,1321,s.ContentFinder,owner,true,false,[A(combat:false)]));tick+=100;
            F(A());Cast(45956,5000);Cast(45914,3000);
            Check(m.PhaseJournal.State==J.Stage.AwaitThird&&m.Evidence is not null&&m.ProjectNext(draft)?.Actual is not null,"prior actual retained");
            if(scenario=="sameSample")
            {var f=new M.Frame(tick,1321,s.ContentFinder,owner,true,true,[A()]);m.Observe(f);m.Observe(f);tick+=100;Check(m.PhaseJournal.State==J.Stage.AwaitThird,"same frame re-sample ignored");}
            if(scenario=="wrongThird"){F(A(45898,0,5000));Check(m.PhaseJournal.Third is null&&m.PhaseJournal.State==J.Stage.Stopped,"wrong readbar length");continue;}
            if(scenario=="earlyBoundary"){F(A(),C(801,46853,0,4500,0x4AE0,false));Check(m.PhaseJournal.BoundaryCandidates.Count==0&&m.PhaseJournal.State==J.Stage.Stopped,"early branch never claims phase");continue;}
            if(scenario=="unknownPrimary"){F(A(99999,0,4000));Check(m.PhaseJournal.Third is null&&m.PhaseJournal.State==J.Stage.Stopped,"unknown primary");continue;}
            if(scenario=="gap"){tick+=500;F(A());Check(m.PhaseJournal.State==J.Stage.Stopped&&m.Evidence is not null&&m.ProjectNext(draft)?.Actual is not null,"later gap retains historical reads");continue;}
            if(scenario=="late")for(int i=0;i<200;i++)F(A());
            if(scenario=="cancelThird"){F(A(45898,0,4100));F(A());Check(m.PhaseJournal.Third is null&&m.PhaseJournal.State==J.Stage.Stopped,"cancel third");continue;}
            Cast(45898,4100);
            Check(m.PhaseJournal.Third is {Retained:true}&&m.Project(draft,D("sync-p1-2"))!.Contains("本場原王"),"actual third source map");
            if(scenario=="duplicateActor"){F(A(),C(600),C(600));Check(m.PhaseJournal.State==J.Stage.Stopped&&m.PhaseJournal.Cohort.Count==0,"duplicate sample actor");continue;}
            if(scenario=="wrongCohort"){F(A(),C(600,oid:0x233C));Check(m.PhaseJournal.State==J.Stage.Stopped&&m.PhaseJournal.Cohort.Count==0,"helper not vampette identity");continue;}
            if(scenario=="noCohort"){F(A(45875,0,5000));Check(m.PhaseJournal.Fifth is null&&m.PhaseJournal.State==J.Stage.Stopped,"no skip cohort");continue;}
            for(int p=0;p<1000;p+=100)F(A(),C(601,progress:p),C(602,progress:p));
            F(A());
            Check(m.PhaseJournal.Cohort.Count==2&&m.PhaseJournal.Cohort.All(w=>w.Retained)&&m.Project(draft,D("sync-p1-3")) is null,"two different cohort witnesses no source-row projection");
            if(scenario=="cancelFifth"){F(A(45875,0,5000));F(A());Check(m.PhaseJournal.Fifth is null&&m.PhaseJournal.Third is not null,"cancel later retains third");continue;}
            Cast(45875,5000);
            Check(m.PhaseJournal.Fifth is {Retained:true}&&m.Project(draft,D("sync-p1-4"))!.Contains("本場原王"),"actual later same-primary cast");
            if(scenario=="duplicateAdd"){F(A(),C(801,46853,0,4500,0x4AE0,false),C(802,46853,0,4500,0x4AE0,false));Check(m.PhaseJournal.BoundaryCandidates.Count==0&&m.PhaseJournal.State==J.Stage.Stopped,"ambiguous boss");continue;}
            F(A(),C(801,0,oid:0x4AE0,targetable:false) with{Eligible=false});
            for(int p=0;p<4500;p+=100)F(A(),C(801,46853,p,4500,0x4AE0,false) with{Eligible=false});
            F(A(),C(801,0,oid:0x4AE0,targetable:true));
            F(A(),C(801,46854,0,5000,0x4AE0,true));
            Check(m.PhaseJournal.BoundaryCandidates.Count==3&&m.PhaseJournal.BoundaryCandidates.Select(c=>c.Aid).Order().SequenceEqual(new uint[]{0,46853,46854}),
                "separate main readbar, true rising edge, actor-unverified fallback; not actual phase transition");
            foreach(var row in XaiverUltimateTimelines.BossTrack(draft,draft.Root["Anchors"]![1]!.AsObject()))
                Check(m.Project(draft,XaiverHighEndTimelines.Describe(draft,draft.Root["Anchors"]![1]!.AsObject(),entries[row.EntryIndex]!.AsObject())!)==null,"never project P2 clock");
            foreach(string bad in new[]{"duplicate","offset","clock","phase"})
            {
                var copy=XaiverTimelineDraft.Open(original);
                var row=copy.Root["Entries"]!.AsArray().OfType<JsonObject>().Single(r=>XaiverTimelineDraft.Text(r["xaiverUltimateCue"]!.AsObject(),"factId")=="sync-p1-3");
                if(bad=="duplicate")copy.Root["Entries"]!.AsArray().Add(row.DeepClone());
                else if(bad=="offset")row["Offset"]=99;
                else if(bad=="clock")row["xaiverUltimateCue"]!["sourceClock"]="other";
                else row["StartAnchorGuid"]=copy.Root["Anchors"]![1]!["Guid"]!.DeepClone();
                Check(m.Project(copy,D("sync-p1-4"))==null,"edited preceding source chain invalidates map: "+bad);
            }
            if(scenario=="wipe"){m.Reset();Check(!m.PhaseJournal.Started&&m.PhaseJournal.BoundaryCandidates.Count==0,"wipe reset");}
        }
        Check(draft.ToJson()==original&&draft.Validate().ReferenceOnly&&!draft.Validate().CanArm,"Original chart unchanged and no execution");
        Console.WriteLine("PASS: M9 phase-local third/fifth actual readbars; multi-instance cohort separate; transition candidates only, no phase authority.");
    }
}
