using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Xaiver.Dalamud;

namespace XaiverRotation.SmokeTests;

internal static class XaiverStockBmrActionHoldTests
{
    private sealed class Provider : IDalamudPluginInterface
    {
        internal readonly Dictionary<string,object> Gates=new();
        internal readonly List<string> Calls=[];
        internal bool Loaded=true, ForkLoaded=false, VanillaLoaded=false;
        public IEnumerable<ReplayPlugin> InstalledPlugins
        {
            get
            {
                if (Loaded) yield return new(true,XaiverBossModRoute.Original,"BossMod");
                if (ForkLoaded) yield return new(true,XaiverBossModRoute.Fork,"Xaiver BMR");
                if (VanillaLoaded) yield return new(true,"BossMod","BossMod");
            }
        }
        internal void Add<T>(string key, Func<T> read)
        {
            Gates[key]=new Gate<T>(()=> { Calls.Add(key); return read(); });
        }
        internal void Route(string prefix,int mode=1,float seconds=.5f)
        {
            Add(prefix+"HasActiveModule",()=>true);
            Add<string?>(prefix+"ActiveModuleName",()=>"boss");
            Add<string?>(prefix+"ActiveModuleType",()=>"BossMod.Duty.Boss");
            Add(prefix+"Hints.SpecialModeType",()=>mode);
            Add(prefix+"Hints.SpecialModeIn",()=>seconds);
        }
        public ICallGateSubscriber<T> GetIpcSubscriber<T>(string key) =>
            Gates.TryGetValue(key,out var gate)?(ICallGateSubscriber<T>)gate:new Gate<T>(()=>throw new Exception(key)){HasFunction=false};
        public ICallGateSubscriber<T,R> GetIpcSubscriber<T,R>(string key) => throw new Exception("Unexpected control IPC: "+key);
        public ICallGateSubscriber<T,U,R> GetIpcSubscriber<T,U,R>(string key) => throw new Exception("Unexpected control IPC: "+key);
        public ICallGateSubscriber<T,U,V,R> GetIpcSubscriber<T,U,V,R>(string key) =>
            Gates.TryGetValue(key,out var gate)?(ICallGateSubscriber<T,U,V,R>)gate:
                new Gate<T,U,V,R>((_,_,_)=>throw new Exception(key)){HasFunction=false};
    }

    public static void Run()
    {
        const string L="BossMod.",N="BossModReborn.";
        void Check(bool ok,string label) { if(!ok)throw new Exception("Stock BMR read-only hold: "+label); }
        var scope=new XaiverStockBmrActionHold.Scope(123,733,280);
        bool Hold(Provider p,Func<XaiverStockBmrActionHold.Scope?>? context=null,Func<long>? clock=null) =>
            new XaiverStockBmrActionHold(p).ShouldHold(context??(()=>scope),clock??(()=>1000));
        var legacy=new Provider(); legacy.Route(L);
        Check(Hold(legacy)&&legacy.Calls.All(s=>s.StartsWith(L)),"legacy 0.5s only legacy reads");
        using(var bridge=new XaiverBossModPositionBridge(legacy))
            Check(bridge.ReadStockActionHold(()=>scope,()=>1000),"actual routed bridge reaches opt-in public reader");
        var changing=new Provider(); changing.Route(L);
        int liveMode=1; float liveTime=.5f;
        changing.Add(L+"Hints.SpecialModeType",()=>liveMode);
        changing.Add(L+"Hints.SpecialModeIn",()=>liveTime);
        using(var bridge=new XaiverBossModPositionBridge(changing))
        {
            Check(bridge.ReadStockActionHold(()=>scope,()=>1000),"same bridge active Pyretic");
            liveTime=-.1f;
            Check(!bridge.ReadStockActionHold(()=>scope,()=>1020),"same bridge expires; no cached previous positive");
            liveMode=0; liveTime=0;
            Check(!bridge.ReadStockActionHold(()=>scope,()=>1040),"same bridge no special mode");
            liveMode=1; liveTime=.5f;
            Check(bridge.ReadStockActionHold(()=>scope,()=>1060),"distinct new active mechanic still holds");
        }
        var modern=new Provider(); modern.Route(N); modern.Add(N+"ApiVersion",()=>(1,0));
        Check(Hold(modern)&&modern.Calls.All(s=>s.StartsWith(N)),"documented v2 handshake only new reads");
        modern.Add(N+"ApiVersion",()=>(9,0));
        Check(!Hold(modern),"unknown API version rejected");
        var both=new Provider();both.Route(L);both.Route(N);both.Add(N+"ApiVersion",()=>(1,0));
        Check(!Hold(both)&&both.Calls.Count==0,"overlapping namespaces rejected without invoking either");
        var incomplete=new Provider();incomplete.Route(L);incomplete.Add(N+"ApiVersion",()=>(1,0));
        Check(!Hold(incomplete)&&incomplete.Calls.Count==0,"new partial does not fall back to legacy");
        var missing=new Provider();missing.Route(L);missing.Gates.Remove(L+"ActiveModuleType");
        Check(!Hold(missing),"missing same-module identity");
        var enhanced=new Provider();enhanced.Route(L);
        enhanced.Gates[L+"Hints.GetExternalActionBlockReason"]=new Gate<ulong,uint,ulong,int>((_,_,_)=>0){HasFunction=true};
        Check(!Hold(enhanced)&&enhanced.Calls.Count==0,"do not duplicate exact external action block");
        foreach(var bad in new (int mode,float t)[]{(0,.5f),(2,.5f),(3,.5f),(4,.5f),(1,1.01f),(1,-.01f),(1,float.NaN),(1,float.PositiveInfinity),(1,float.MaxValue)})
        {
            var p=new Provider();p.Route(L,bad.mode,bad.t);
            Check(!Hold(p),$"unknown, movement-only, future, elapsed or invalid {bad}");
        }
        foreach(float value in new[]{0f,1f}){var p=new Provider();p.Route(L,1,value);Check(Hold(p),"exact window boundary");}
        var absent=new Provider();absent.Route(L);absent.Loaded=false;
        Check(!Hold(absent)&&absent.Calls.Count==0,"provider absent");
        var fork=new Provider();fork.Route(L);fork.ForkLoaded=true;
        Check(!Hold(fork)&&fork.Calls.Count==0,"two providers");
        fork.Loaded=false; Check(!Hold(fork)&&fork.Calls.Count==0,"fork is never stock");
        var vanilla=new Provider();vanilla.Route(L);vanilla.VanillaLoaded=true;
        Check(!Hold(vanilla)&&vanilla.Calls.Count==0,"overlapping upstream legacy provider");
        var lost=new Provider();lost.Route(L);lost.Add(L+"Hints.SpecialModeType",()=> {lost.Loaded=false;return 1;});
        Check(!Hold(lost),"unload during reads");
        var switched=new Provider();switched.Route(L);
        int modeReads=0;switched.Add(L+"Hints.SpecialModeType",()=>++modeReads==1?1:3);
        Check(!Hold(switched),"torn mode");
        int timerReads=0;switched.Route(L);switched.Add(L+"Hints.SpecialModeIn",()=>++timerReads==1?.2f:.8f);
        Check(!Hold(switched),"torn activation");
        var module=new Provider();module.Route(L);
        int names=0;module.Add<string?>(L+"ActiveModuleName",()=>++names==1?"old":"new");
        Check(!Hold(module),"same namespace but changed module");
        var inactive=new Provider();inactive.Route(L);int active=0;
        inactive.Add(L+"HasActiveModule",()=>++active==1);
        Check(!Hold(inactive),"module disappeared");
        var thrown=new Provider();thrown.Route(L);thrown.Add<float>(L+"Hints.SpecialModeIn",()=>throw new InvalidOperationException());
        Check(!Hold(thrown),"IPC fault");
        var changed=new Provider();changed.Route(L);int contextReads=0;
        Check(!Hold(changed,()=>++contextReads==1?scope:scope with{Duty=999}),"changed duty scope");
        contextReads=0;Check(!Hold(changed,()=>++contextReads==1?scope:scope with{Actor=456}),"changed local actor");
        contextReads=0;Check(!Hold(changed,()=>++contextReads==1?scope:scope with{Territory=999}),"changed territory");
        Check(!Hold(changed,()=>null),"no valid combat scope");
        int clockReads=0;Check(!Hold(changed,clock:()=>++clockReads==1?1000:1051),"slow IPC sample stale");
        clockReads=0;Check(!Hold(changed,clock:()=>++clockReads==1?1000:999),"clock rollback");
        Console.WriteLine("PASS: original BMR legacy/V2 public Pyretic-only pre-activation gate; stale, ambiguous, missing, changed-scope and non-Pyretic hints rejected.");
    }
}
