using XaiverRotation.Engine;
internal static class XaiverCooldownMedicineTests
{
    public static void Run()
    {
        int tested=0;
        void Need(bool ok,string message){if(!ok)throw new Exception("Cooldown medicine "+message);tested++;}
        foreach(var job in XaiverBurstMedicineChoice.JobProfiles)
        {
            if(!XaiverBurstMedicineChoice.HasAutomaticTiming(job))continue;
            const ulong actor=123;const uint territory=733,item=49234,hq=item+1_000_000;long start=10000;
            var w=new XaiverCooldownMedicineWindow();
            var scope=new XaiverTimedMedicineWindow.Scope(actor,job,territory,start);
            bool At(long offset,bool legal=true,bool ready=true,bool cooling=false,uint id=hq,uint selected=item,bool mode=true,
                ulong whom=actor,uint zone=territory,long? clock=null)
                =>w.MayAttempt(start+offset,clock??offset,whom,job,zone,mode,selected,id,cooling,ready,legal);
            w.Activate(false,false,scope,true,item);
            Need(!At(100),"no unwitnessed pull");
            w.Activate(true,false,scope,true,item);
            Need(!At(200),"same unauthorized activation cannot rearm");
            var real=new XaiverTimedMedicineWindow.Scope(actor,job,territory,start+1000);
            w.Activate(true,false,real,true,item);
            Need(!w.MayAttempt(start+999,0,actor,job,territory,true,item,hq,false,true,true),"no precombat");
            start+=2000;
            var valid=new XaiverTimedMedicineWindow.Scope(actor,job,territory,start);
            w.Activate(true,false,valid,true,item);
            Need(!At(300,legal:false),"no legal weave");
            Need(!At(350,ready:false),"cooldown/native rejection");
            Need(!At(400,id:999),"wrong native item");
            Need(At(450),"first native-ready legal attempt");
            Need(!w.Claim(start+451,hq)&&!w.Claim(start+450,item),"exact time and quality");
            Need(w.Claim(start+450,hq),"claim immediately before native request");
            Need(!w.Claim(start+450,hq)&&!At(500),"no repeat without observed recast, including native refusal or ambiguous acceptance");
            w.Suspend();Need(!At(600),"suspended");
            w.Activate(false,true,valid,true,item);
            Need(!At(700),"same pull resume preserves claim");
            Need(!At(800,cooling:true,ready:false),"native cooling");
            Need(!At(900,cooling:true,ready:true),"previous exact cooldown still active");
            Need(!At(1000,ready:false),"previous cooldown complete but current item native refused");
            Need(At(1100,id:item)&&w.Claim(start+1100,item),"same base item can use NQ after previous HQ timer observed complete");
            Need(!At(1200),"second request not duplicated");
            Need(!At(1250,mode:false),"mode changes invalidate encounter");
            w.Activate(false,true,valid,true,item);Need(!At(1300),"cannot rearm old fight after mode change");
            w.Activate(true,false,new(actor,job,territory,start+2000),true,item);
            Need(w.MayAttempt(start+2100,100,actor,job,territory,true,item,hq,false,true,true),"new witnessed pull");
            Need(!w.MayAttempt(start+2200,200,actor+1,job,territory,true,item,hq,false,true,true),"actor mismatch");
            w.Activate(true,false,valid,true,item);Need(!At(2300),"old encounter timestamp cannot rearm");
        }
        var invalid=new XaiverCooldownMedicineWindow();
        invalid.Activate(true,false,new(123,32,733,10),true,0);
        Need(!invalid.MayAttempt(11,1,123,32,733,true,0,0,false,true,true),"no selected item");
        Console.WriteLine($"PASS cooldown medicine {tested} all-job state/claim/cooldown/lifecycle assertions.");
    }
}
