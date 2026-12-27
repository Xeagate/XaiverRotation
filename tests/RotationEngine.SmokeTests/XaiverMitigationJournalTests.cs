using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;
internal static class XaiverMitigationJournalTests
{
    public static void Run()
    {
        var journal = new XaiverMitigationJournal();
        var scope = new XaiverMitigationJournal.Scope(733,32,7);
        var other = scope with { Job=35 };
        journal.Begin(scope);
        journal.Record(scope,"本人死刑",9,123,10000,5000,XaiverMitigationJournal.Decision.Observed,"observed",
            native:new(111,222,"Enemy fixture",7,XaiverMitigationJournal.TargetEvidence.LocalPlayer,"Cast fixture"));
        journal.Record(scope,"本人死刑",9,123,10000,5100,XaiverMitigationJournal.Decision.Deferred,"gate",
            reason:XaiverMitigationJournal.Diagnostic.Timeline);
        if(journal.Snapshot().Single().Reason!=XaiverMitigationJournal.Diagnostic.Timeline)throw new Exception("Deferred gate recorded");
        journal.Record(scope,"本人死刑",9,123,10100,6000,XaiverMitigationJournal.Decision.Selected,"selected");
        journal.Record(scope,"本人死刑",9,123,10100,6100,XaiverMitigationJournal.Decision.Accepted,"accepted",7393,new(SkillName:"Defense fixture"));
        journal.Record(scope,"本人死刑",9,123,10100,6200,XaiverMitigationJournal.Decision.Skipped,"duplicate");
        journal.Record(other,"本人死刑",9,123,10100,6200,XaiverMitigationJournal.Decision.Accepted,"foreign",42);
        if(journal.Snapshot().SingleOrDefault() is not {State:XaiverMitigationJournal.Decision.Accepted,Skill:7393,Native:{BossBaseId:111,BossNameId:222,Target:7,ActionName:"Cast fixture",SkillName:"Defense fixture"}})
            throw new Exception("Actual accepted evidence is terminal and job scoped.");
        journal.Record(scope,"本人死刑",9,123,10100,6300,XaiverMitigationJournal.Decision.Observed,"changed target",native:new(Target:8,TargetKind:XaiverMitigationJournal.TargetEvidence.Other));
        var merged=journal.Snapshot().Single();
        if(merged.State!=XaiverMitigationJournal.Decision.Accepted||merged.Native.Target!=0||merged.Native.TargetKind!=XaiverMitigationJournal.TargetEvidence.Changed)
            throw new Exception("Conflicting target remains unknown, accepted decision terminal");
        journal.Record(scope,"團傷候選",0,0,12000,7000,XaiverMitigationJournal.Decision.Rejected,"BMR rejected",7535);
        journal.Record(scope,"團傷候選",9,123,12000,7000,XaiverMitigationJournal.Decision.Observed,"native distinct");
        if(journal.Snapshot().Length!=3) throw new Exception("BMR cannot masquerade as native caster identity.");
        journal.Record(scope,"未分類敵方技能",91,987,15000,10000,XaiverMitigationJournal.Decision.Observed,"native unknown",native:new(ActionName:"Read before classification"));
        journal.Record(scope,"團傷候選",91,987,15000,10010,XaiverMitigationJournal.Decision.Accepted,"actual typed",7535);
        if(journal.Snapshot().Count(x=>x.Source==91)!=1||journal.Snapshot().Single(x=>x.Source==91).Native.ActionName!="Read before classification")
            throw new Exception("Same native event actual typed decision enriches one passive row");
        journal.Begin(other);
        if(journal.Snapshot().Length!=0)throw new Exception("Changing job resets encounter scope.");
        for(uint i=1;i<=100;i++)journal.Record(other,"未分類",i,i,10000,7000,XaiverMitigationJournal.Decision.Observed,"unknown");
        if(journal.Snapshot().Length!=64)throw new Exception("Observation memory must remain bounded.");
        journal.Reset();
        if(journal.Snapshot().Length!=0)throw new Exception("Reset must clear old duty evidence.");
        Console.WriteLine("PASS: bounded native/BMR mitigation observation, exact accepted receipt, distinct source, job/duty scope.");
    }
}
