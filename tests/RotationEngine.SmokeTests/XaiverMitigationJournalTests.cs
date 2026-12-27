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
        journal.Record(scope,"本人死刑",9,123,10000,5000,XaiverMitigationJournal.Decision.Observed,"observed");
        journal.Record(scope,"本人死刑",9,123,10100,6000,XaiverMitigationJournal.Decision.Selected,"selected");
        journal.Record(scope,"本人死刑",9,123,10100,6100,XaiverMitigationJournal.Decision.Accepted,"accepted",7393);
        journal.Record(scope,"本人死刑",9,123,10100,6200,XaiverMitigationJournal.Decision.Skipped,"duplicate");
        journal.Record(other,"本人死刑",9,123,10100,6200,XaiverMitigationJournal.Decision.Accepted,"foreign",42);
        if(journal.Snapshot().SingleOrDefault() is not {State:XaiverMitigationJournal.Decision.Accepted,Skill:7393})
            throw new Exception("Actual accepted evidence is terminal and job scoped.");
        journal.Record(scope,"團傷候選",0,0,12000,7000,XaiverMitigationJournal.Decision.Rejected,"BMR rejected",7535);
        journal.Record(scope,"團傷候選",9,123,12000,7000,XaiverMitigationJournal.Decision.Observed,"native distinct");
        if(journal.Snapshot().Length!=3) throw new Exception("BMR cannot masquerade as native caster identity.");
        journal.Begin(other);
        if(journal.Snapshot().Length!=0)throw new Exception("Changing job resets encounter scope.");
        for(uint i=1;i<=100;i++)journal.Record(other,"未分類",i,i,10000,7000,XaiverMitigationJournal.Decision.Observed,"unknown");
        if(journal.Snapshot().Length!=64)throw new Exception("Observation memory must remain bounded.");
        journal.Reset();
        if(journal.Snapshot().Length!=0)throw new Exception("Reset must clear old duty evidence.");
        Console.WriteLine("PASS: bounded native/BMR mitigation observation, exact accepted receipt, distinct source, job/duty scope.");
    }
}
