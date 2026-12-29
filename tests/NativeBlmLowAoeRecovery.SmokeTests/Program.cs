using FFXIVClientStructs.FFXIV.Client.Game;
using R=Xaiver.Dalamud.XaiverBlackMageLowAoeRecovery;

unsafe
{
    static void Check(bool yes,string what){if(!yes)throw new Exception(what);}
    var receipt=new R();
    var manager=new ActionManager();
    const ulong self=0xE0000000;
    foreach(uint level in new uint[]{17,18,19,20,27,30,34,35,90,100})
    foreach(int mp in new[]{0,100,399,400,799,800,1599,3000,9000})
    {
        var expected=level is >=18 and <35 && mp<800;
        Check(R.Starved(level,true,true,false,true,false,mp)==expected,"scope/MP boundary");
        Check(!R.Starved(level,true,true,false,false,true,mp) &&
            !R.Starved(level,true,true,false,false,false,mp) &&
            !R.Starved(level,true,true,false,true,true,mp) &&
            !R.Starved(level,false,true,false,true,false,mp) &&
            !R.Starved(level,true,false,false,true,false,mp) &&
            !R.Starved(level,true,true,true,true,false,mp),"neutral, ice, contradictory, single, out of combat, downtime");
        Check(R.NativeReady(&manager,R.Transpose,level,self,true)==(level is >=18 and <35),"native transpose rank");
        Check(R.NativeReady(&manager,R.Manafont,level,self,true)==(level is >=30 and <35),"native manafont rank");
        var scope=new R.Scope(9,970,789,level);
        receipt.Reset();
        var choice=receipt.Decide(scope,1000,expected,true,false,false,false,
            R.NativeReady(&manager,R.Manafont,level,self,true), R.NativeReady(&manager,R.Transpose,level,self,true));
        Check(choice==(!expected?R.Decision.Existing:level>=30?R.Decision.UseManafont:R.Decision.UseTranspose),
            "live native priority and low-only idle");
    }
    manager.ActionQueued=true;Check(!R.NativeReady(&manager,R.Transpose,34,self,true),"queue occupied");manager.ActionQueued=false;
    foreach(float anim in new[]{.3f,float.NaN,-.1f})
    {manager.AnimationLock=anim;Check(!R.NativeReady(&manager,R.Transpose,34,self,true),"animation lock");}
    manager.AnimationLock=0;manager.Active=true;Check(!R.NativeReady(&manager,R.Transpose,34,self,true),"cooldown");manager.Active=false;
    manager.Status=582;Check(!R.NativeReady(&manager,R.Transpose,34,self,true),"native refusal");manager.Status=0;
    manager.BadForm=R.Transpose;Check(!R.NativeReady(&manager,R.Transpose,34,self,true),"wrong adjusted row");manager.BadForm=0;
    ActionManager.CastMs=1000;Check(!R.NativeReady(&manager,R.Transpose,34,self,true),"unexpected cast");ActionManager.CastMs=0;
    Check(!R.NativeReady(&manager,R.Transpose,34,self,false)&&!R.NativeReady(&manager,R.Transpose,34,9,true)&&
          !R.NativeReady(null,R.Transpose,34,self,true)&&!R.NativeReady(&manager,147,34,self,true),"learned/self/missing/unknown");
    var c=new R.Scope(9,970,789,34);
    R.Decision D(long t,bool idle=false,bool weave=false,bool queue=false,bool mana=false,bool transpose=true,bool pending=false,
        bool starved=true,R.Scope? context=null) => receipt.Decide(context??c,t,starved,idle,weave,queue,pending,mana,transpose);
    receipt.Reset();
    Check(D(1000,weave:true,mana:true)==R.Decision.UseManafont,"existing weave priority");
    Check(D(1000,queue:true,mana:true)==R.Decision.Hold,"never use ability in speculative GCD queue");
    Check(D(1000,queue:true)==R.Decision.Hold,"reserve legal transpose for idle");
    Check(D(1000,queue:true,transpose:false)==R.Decision.Existing,"unavailable transpose never blocks affordable fallback");
    Check(D(1000,idle:true,pending:true)==R.Decision.Hold,"prior Manafont pending");
    Check(D(1000,idle:true,mana:true)==R.Decision.UseManafont,"manafont attempt");
    receipt.Rejected(c,R.Manafont,1000);
    Check(D(1001,idle:true,mana:true)==R.Decision.UseTranspose,"manafont rejected use distinct legal action");
    receipt.Rejected(c,R.Transpose,1001);
    Check(D(1002,idle:true,mana:true)==R.Decision.Existing,"both rejected, normal native fallback");
    Check(D(1500,weave:true,mana:true)==R.Decision.UseManafont,"bounded rejection backoff");
    receipt.Accepted(c,R.Manafont,1500,0);
    Check(D(2099,idle:true)==R.Decision.Hold,"exact accepted mana receipt");
    Check(D(2100,idle:true,transpose:true)==R.Decision.UseTranspose,"expired mana evidence releases");
    receipt.Accepted(c,R.Transpose,2100,0);
    Check(D(3299,idle:true)==R.Decision.Hold,"phase pending");
    Check(D(3300,idle:true,transpose:false)==R.Decision.Existing,"bounded timeout, don't stall");
    receipt.Accepted(c,R.BlizzardII,4000,3000);
    Check(D(8500,idle:true)==R.Decision.Hold,"cast+queue+gauge grace");
    Check(D(8700,idle:true)==R.Decision.UseTranspose,"finite fallback after max deadline");
    receipt.Accepted(c,R.Blizzard,9000,2000);
    Check(D(9200,idle:true,starved:false)==R.Decision.Existing,"observed neutral/ice resets");
    Check(D(9201,idle:true)==R.Decision.UseTranspose,"no stale phase pending");
    receipt.Accepted(c,R.Transpose,9201,0);
    Check(D(9202,idle:true,context:c with{Actor=10})==R.Decision.UseTranspose,"different actor no stale effect");
    Check(D(9202,idle:true,context:c with{Level=35})==R.Decision.Existing,"wrong synced level");
    Console.WriteLine("PASS actual linked low BLM recovery native readiness, level/MP/phase, Manafont/Transpose priority, idle/weave/queue, bounded accepted/rejected and fallback.");
}
