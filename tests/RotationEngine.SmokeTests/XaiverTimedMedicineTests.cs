using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;
internal static class XaiverTimedMedicineTests
{
    internal static void Run()
    {
        int checks=0;
        void Need(bool x,string n){if(!x)throw new Exception("Timed medicine "+n);checks++;}
        var plan=new XaiverTimedMedicinePlan(10,280,550);
        var two=new XaiverTimedMedicinePlan(0,200,-1);
        Need(plan.Valid&&plan.Count==3&&two.Valid&&two.Count==2,"2/3 validated");
        Need(!new XaiverTimedMedicinePlan(10,10,-1).Valid&&!new XaiverTimedMedicinePlan(30,10,-1).Valid&&
            !XaiverTimedMedicinePlan.Unset.Valid&&!new XaiverTimedMedicinePlan(0,1,3601).Valid,"invalid rejected");
        var w=new XaiverTimedMedicineWindow();
        const long start=1000;const uint item=123;const ulong actor=100;const uint job=32,zone=733;
        var scope=new XaiverTimedMedicineWindow.Scope(actor,job,zone,start);
        void Fresh(bool fresh=true,bool timed=true,XaiverTimedMedicinePlan? p=null,uint selected=item)
        {
            w=new();
            w.Activate(fresh,false,scope,timed,p??plan,selected);
        }
        bool At(long elapsed,bool legal=true,XaiverTimedMedicinePlan? current=null,uint selected=item,bool timed=true)
            =>w.MayAttempt(start+elapsed,elapsed,actor,job,zone,timed,current??plan,selected,legal);
        Fresh(timed:false);Need(!At(10000,true,plan,item,false),"default real burst only");
        Fresh(fresh:false);Need(!At(10000),"not fresh pull");
        Fresh(selected:0);Need(!At(10000),"no selected potion at activation");
        Fresh();Need(!At(9999),"not early");
        Need(!At(10000,false),"no legal weave");
        Need(At(11000),"within 4s retry");
        Need(At(12000),"rejected native does not consume");
        w.Accepted();Need(!At(13000),"accepted slot once");
        Need(!At(285000),"second missed, no catch-up");
        w.Suspend();Need(!At(550000),"suspended no send");
        w.Activate(false,true,scope,true,plan,item);
        Need(!At(549999),"same encounter transition before third");
        Need(At(550000),"third actual time after native resume");
        w.Accepted();w.Suspend();w.Activate(false,true,scope,true,plan,item);
        Need(!At(551000),"third once across resume");
        Fresh();Need(!At(10000,current:two),"changed schedule refused");
        Need(!At(10001),"cannot re-enable changed schedule mid-pull");
        Fresh();Need(!At(10000,selected:124),"changed item refused");
        Need(!At(10001),"cannot re-enable changed item");
        Fresh();Need(!At(10000,timed:false),"mode switch not live");
        Need(!At(10001),"cannot re-enable changed mode");
        Fresh();Need(!w.MayAttempt(11000,null,actor,job,zone,true,plan,item,true),"no independent observed elapsed");
        Fresh();Need(!w.MayAttempt(11000,12000,actor,job,zone,true,plan,item,true),"clock disagreement");
        Fresh();Need(!w.MayAttempt(11000,10000,actor+1,job,zone,true,plan,item,true),"actor changed");
        Fresh();Need(!w.MayAttempt(11000,10000,actor,job+1,zone,true,plan,item,true),"job changed");
        Fresh();Need(!w.MayAttempt(11000,10000,actor,job,zone+1,true,plan,item,true),"territory changed");
        Fresh(p:two);Need(w.MayAttempt(start,0,actor,job,zone,true,two,item,true),"first at zero real elapsed");
        w.Accepted();Need(!w.MayAttempt(start+1,1,actor,job,zone,true,two,item,true),"zero consumed");
        Fresh();Need(At(10000),"fresh reset");
        w.Accepted();w.Suspend();w.Activate(false,true,scope with{StartedAt=9000},true,plan,item);
        Need(!w.MayAttempt(19000,10000,actor,job,zone,true,plan,item,true),"wrong resumed clock cannot arm");
        w.Activate(true,false,scope with{StartedAt=20000},true,plan,item);
        Need(w.MayAttempt(30000,10000,actor,job,zone,true,plan,item,true),"new observed pull re-arms");
        Console.WriteLine($"PASS timed medicine {checks} scope, plan, exact elapsed, acceptance, resume and no-catchup cases.");
    }
}
