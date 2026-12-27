using Dalamud.Bindings.ImGui;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Xaiver.Dalamud;
using XaiverRotation.Engine;

namespace Dalamud.Bindings.ImGui
{
    internal static partial class ImGui
    {
        internal static bool? AnimationClick;
        internal static bool AnimationDisabled;
        internal static void BeginDisabled(bool disabled) => AnimationDisabled = disabled;
        internal static void EndDisabled() => AnimationDisabled = false;
        internal static bool Checkbox(string label, ref bool value)
        {
            if (AnimationDisabled || AnimationClick is not { } desired) return false;
            value = desired;
            AnimationClick = null;
            return true;
        }
        internal static void SetTooltip(string _) {}
    }
}
namespace Xaiver.Dalamud
{
    internal static partial class Plugin
    {
        internal static ReplayLog Log { get; } = new();
        internal sealed class ReplayLog { public void Warning(string _) {} }
    }
}
namespace XaiverRotation.SmokeTests
{
    internal static class XaiverBmrAnimationProviderTests
    {
        private sealed class Provider : IDalamudPluginInterface
        {
            internal bool OriginalLoaded, ForkLoaded, ForkIdentity = true, Competing;
            internal bool OriginalEnabled, ForkEnabled, Protection = true;
            internal readonly List<(string Provider,string Owner)> Sets = [], Clears = [];
            private readonly Dictionary<string,object> gates = [];
            internal Provider()
            {
                gates[XaiverBossModRoute.Fork + ".Provider.Identity"] =
                    new Gate<string>(()=>ForkIdentity ? XaiverBossModRoute.Fork : "invalid");
                foreach(var id in new[]{XaiverBossModRoute.Original,XaiverBossModRoute.Fork})
                {
                    bool fork = id == XaiverBossModRoute.Fork;
                    gates[XaiverBossModRoute.Name(id,"BossMod.Config.Get")] = new Gate<string,string?>(path=>path switch {
                        XaiverBmrAnimationLockLease.EnabledPath => (fork ? ForkEnabled : OriginalEnabled).ToString(),
                        XaiverBmrAnimationLockLease.ConflictProtectionPath => Protection.ToString(),
                        XaiverBmrAnimationLockLease.DelayPath => "30", _=>null });
                    gates[XaiverBossModRoute.Name(id,"BossMod.Config.SetTemporary")] =
                        new Gate<string,string,string,bool>((owner,path,value)=>{
                            if(path != XaiverBmrAnimationLockLease.EnabledPath || value!="true") throw new Exception("unexpected config write");
                            Sets.Add((id,owner)); if(fork) ForkEnabled=true; else OriginalEnabled=true; return true;
                        }) { HasFunction=true };
                    gates[XaiverBossModRoute.Name(id,"BossMod.Config.ClearTemporary")] =
                        new Gate<string,int>(owner=>{ Clears.Add((id,owner)); if(fork) ForkEnabled=false; else OriginalEnabled=false; return 1; });
                }
            }
            public IEnumerable<ReplayPlugin> InstalledPlugins
            {
                get
                {
                    if(OriginalLoaded) yield return new(true,XaiverBossModRoute.Original,"Original");
                    if(ForkLoaded) yield return new(true,XaiverBossModRoute.Fork,"Fork");
                    if(Competing) yield return new(true,"NoClippy","NoClippy");
                }
            }
            public ICallGateSubscriber<R> GetIpcSubscriber<R>(string key)=>(ICallGateSubscriber<R>)gates[key];
            public ICallGateSubscriber<T,R> GetIpcSubscriber<T,R>(string key)=>(ICallGateSubscriber<T,R>)gates[key];
            public ICallGateSubscriber<T,U,R> GetIpcSubscriber<T,U,R>(string key)=>(ICallGateSubscriber<T,U,R>)gates[key];
            public ICallGateSubscriber<T,U,V,R> GetIpcSubscriber<T,U,V,R>(string key)=>(ICallGateSubscriber<T,U,V,R>)gates[key];
        }
        private static void Click(XaiverBmrAnimationLockDelegation bridge,bool value,long now)
        {
            ImGui.AnimationClick=value; bridge.Draw(); bridge.Tick(now,true); ImGui.AnimationClick=null;
        }
        internal static void Run()
        {
            var p=new Provider { ForkLoaded=true };
            using var bridge=new XaiverBmrAnimationLockDelegation(p);
            bridge.Tick(1000,true);
            if(p.Sets.Count!=0) throw new Exception("Polling must not write the fork setting.");
            Click(bridge,true,2000);
            if(p.Sets.Count!=1 || p.Sets[0].Provider!=XaiverBossModRoute.Fork || !p.ForkEnabled || p.OriginalEnabled)
                throw new Exception("Explicit fork request must use only exact namespaced temporary IPC.");
            p.OriginalLoaded=true;
            bridge.Tick(3000,true);
            if(p.Clears.Count!=0 || p.Sets.Count!=1) throw new Exception("An ambiguous source must not write or clear a new provider.");
            p.OriginalLoaded=false;
            bridge.Tick(4000,true);
            if(p.Clears.Count!=1 || p.Clears[0]!=p.Sets[0] || p.ForkEnabled)
                throw new Exception("Recovery must clear only the original exact fork owner.");
            p.ForkLoaded=false; p.OriginalLoaded=true;
            bridge.Tick(5000,true);
            if(p.Sets.Count!=1) throw new Exception("Replacement provider cannot be automatically enabled.");
            Click(bridge,true,6000);
            if(p.Sets.Count!=2 || p.Sets[1].Provider!=XaiverBossModRoute.Original || !p.OriginalEnabled)
                throw new Exception("Original provider remains available with explicit consent.");
            p.OriginalLoaded=false; p.ForkLoaded=true; p.OriginalEnabled=false;
            bridge.Tick(7000,true);
            if(p.Clears.Count!=1 || p.Sets.Count!=2 || p.ForkEnabled)
                throw new Exception("Confirmed old provider unload must not clear or enable replacement provider.");
            p.Competing=true;
            Click(bridge,true,8000);
            p.Competing=false; p.Protection=false;
            Click(bridge,true,9000);
            p.Protection=true; p.ForkIdentity=false;
            Click(bridge,true,10000);
            p.ForkIdentity=true; p.ForkEnabled=true;
            Click(bridge,true,11000);
            if(p.Sets.Count!=2 || p.Clears.Count!=1 || !p.ForkEnabled)
                throw new Exception("Conflict, failed identity, no protection, external true may not be claimed or changed.");
            Console.WriteLine("PASS: actual original/fork animation compensation routing, exact receipt, overlap and unload cleanup, no automatic enable.");
        }
    }
}
