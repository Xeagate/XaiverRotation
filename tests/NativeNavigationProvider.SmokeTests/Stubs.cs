using System.Numerics;
using Dalamud.Plugin.Ipc;

namespace Dalamud.Plugin
{
    internal interface IActivePluginsChangedEventArgs { IEnumerable<string> AffectedInternalNames { get; } }
    internal record Change(params string[] Names) : IActivePluginsChangedEventArgs { public IEnumerable<string> AffectedInternalNames => Names; }
    internal record Exposed(string InternalName, Version Version, bool IsLoaded = true);
    internal interface IDalamudPluginInterface
    {
        IEnumerable<Exposed> InstalledPlugins { get; }
        event Action<IActivePluginsChangedEventArgs> ActivePluginsChanged;
        ICallGateSubscriber<T> GetIpcSubscriber<T>(string name);
        ICallGateSubscriber<A,B,R> GetIpcSubscriber<A,B,R>(string name);
        ICallGateSubscriber<A,B,C,D,E,R> GetIpcSubscriber<A,B,C,D,E,R>(string name);
    }
    internal sealed class Fake : IDalamudPluginInterface
    {
        public List<Exposed> Plugins = [];
        public IEnumerable<Exposed> InstalledPlugins => Plugins;
        public event Action<IActivePluginsChangedEventArgs>? ActivePluginsChanged;
        public int Listeners => ActivePluginsChanged?.GetInvocationList().Length ?? 0;
        public void Changed(params string[] names) => ActivePluginsChanged?.Invoke(new Change(names));
        public HashSet<string> Missing = [];
        public bool Ready = true, Running, Manual;
        public int Special, Queries, Moves, Stops;
        public Action? BeforeWaypoints, BeforeReady;
        public TaskCompletionSource<List<Vector3>> Path = new();
        public List<Vector3> Remaining = [];
        public Vector3 Destination;
        public ICallGateSubscriber<T> GetIpcSubscriber<T>(string name) => new Gate<T>(this,name);
        public ICallGateSubscriber<A,B,R> GetIpcSubscriber<A,B,R>(string name) => new Gate<A,B,R>(this,name);
        public ICallGateSubscriber<A,B,C,D,E,R> GetIpcSubscriber<A,B,C,D,E,R>(string name) => new Gate<A,B,C,D,E,R>(this,name);
        public object Value(string n)
        {
            switch (n)
            {
                case "vnavmesh.Nav.IsReady": BeforeReady?.Invoke(); return Ready;
                case "vnavmesh.Path.IsRunning": return Running;
                case "vnavmesh.Path.ListWaypoints": BeforeWaypoints?.Invoke(); return Remaining;
                case "BossMod.Movement.IsMoveRequested": return Manual;
                case "BossMod.Hints.SpecialModeType": return Special;
                default: throw new Exception(n);
            }
        }
    }
}

namespace Dalamud.Plugin.Ipc
{
    internal interface ICallGateSubscriber<T> { bool HasFunction {get;} bool HasAction {get;} T InvokeFunc(); void InvokeAction(); }
    internal interface ICallGateSubscriber<A,B,R> { bool HasAction {get;} void InvokeAction(A a,B b); }
    internal interface ICallGateSubscriber<A,B,C,D,E,R> { bool HasFunction {get;} R InvokeFunc(A a,B b,C c,D d,E e); }
    internal sealed class Gate<T>(Dalamud.Plugin.Fake f,string name) : ICallGateSubscriber<T>
    {
        public bool HasFunction => !f.Missing.Contains(name);
        public bool HasAction => HasFunction;
        public T InvokeFunc() => (T)f.Value(name);
        public void InvokeAction()
        {
            if (name != "vnavmesh.Path.Stop") throw new Exception(name);
            f.Stops++; f.Running=false;
        }
    }
    internal sealed class Gate<A,B,R>(Dalamud.Plugin.Fake f,string name) : ICallGateSubscriber<A,B,R>
    {
        public bool HasAction => !f.Missing.Contains(name);
        public void InvokeAction(A a,B b)
        {
            if (name != "vnavmesh.Path.MoveTo") throw new Exception(name);
            f.Moves++; f.Running=true; f.Remaining = new((List<Vector3>)(object)a!);
        }
    }
    internal sealed class Gate<A,B,C,D,E,R>(Dalamud.Plugin.Fake f,string name) : ICallGateSubscriber<A,B,C,D,E,R>
    {
        public bool HasFunction => !f.Missing.Contains(name);
        public R InvokeFunc(A a,B b,C c,D d,E e)
        {
            if (name != "vnavmesh.Nav.PathfindAvoid") throw new Exception(name);
            f.Queries++; f.Destination=(Vector3)(object)b!;
            return (R)(object)f.Path.Task;
        }
    }
}
namespace Xaiver.Dalamud
{
    internal static class XaiverBossModRoute
    {
        internal const string Original="BossModReborn";
        internal static string Name(string id,string endpoint)=>endpoint;
        internal static string? Resolve(global::Dalamud.Plugin.IDalamudPluginInterface pi)=>Original;
    }
}
