using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;
internal static class XaiverBlackMagePolyglotTests
{
    public static void Run()
    {
        static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
        var g=new XaiverBlackMagePolyglotGuard();const long t=10000;const ulong target=100;
        const uint xeno=16507,foul=7422,fire=3577;
        foreach(var row in new[]{xeno,foul})
        {
            Check(g.CanSelect(25,row,row,target,t),"Exact ready BLM");
            Check(!g.CanSelect(25,row,0,target,t)&&!g.CanSelect(25,row,36986,target,t),"BLM wrong/zero morph");
            g.LateMismatch(25,row,target,t);
            Check(!g.CanSelect(25,row,row,target,t+99)&&g.CanSelect(25,row,row,target,t+100),"Late mismatch separate bounded deferral");
            Check(g.CanSelect(25,row,row,target+1,t)&&g.CanSelect(25,fire,fire,target,t),"Late mismatch isolated");
            g.Rejected(25,row,target,t+100);
            Check(!g.CanSelect(25,row,row,target,t+599)&&g.CanSelect(25,row,row,target,t+600),"Real rejection bounded exactly 500ms");
            Check(g.CanSelect(25,row,row,target+1,t+100)&&g.CanSelect(25,row==xeno?foul:xeno,row==xeno?foul:xeno,target,t+100),"Independent target and other Polyglot");
            Check(g.CanSelect(25,row,row,target,t+100,true)&&!g.CanSelect(25,row,0,target,t+100,true),"Teaching not blocked, still exact row");
            foreach(uint job in new uint[]{19,20,21,22,23,24,27,28,30,31,32,33,34,35,37,38,39,40,41,42})
            {
                g.Rejected(job,row,target,t);g.LateMismatch(job,row,target,t);
                Check(g.CanSelect(job,row,0,target,t)&&g.CanSelect(job,row,row,target,t),"Other job unrestricted");
            }
            g.Reset();Check(g.CanSelect(25,row,row,target,t),"Reset clears evidence");
            g.LateMismatch(25,row,target,t);Check(g.CanSelect(25,row,row,target,t-1),"Clock rollback clears");
            for(ulong i=1;i<=100;i++)g.LateMismatch(25,row,i,t+(long)i);
            Check(g.CanSelect(25,row,row,target+1,t+101),"Unseen target unaffected");
            g.Reset();
        }
        var help=XaiverUltimateTimelines.BuiltInPartyGuidance();
        uint[] ids=[9942,11143,18470,25300,31573,40170];
        Check(ids.All(id=>help.Contains(id.ToString()))&&help.Split('；').Length==6&&!help.Contains("50722"),"Actual six event guidance: DMU not falsely executable");
        Check(help.Contains("70級")&&help.Contains("80級")&&help.Contains("90級")&&help.Contains("100級"),"Dynamic levels");
        Console.WriteLine("PASS BLM exact-only native identity and separate bounded per-row/target actual rejection vs late mismatch, other 20 jobs untouched, reset; dynamic six scope help.");
    }
}
