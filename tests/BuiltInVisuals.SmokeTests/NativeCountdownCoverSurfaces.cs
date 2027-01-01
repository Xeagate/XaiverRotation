// Mock native lifecycle surface only. Actual StandardCount and host proof are linked.
namespace Dalamud.Game.Addon.Lifecycle
{
    public enum AddonEvent { PostSetup,PostShow,PreDraw,PreFinalize }
}
namespace Dalamud.Game.Addon.Lifecycle.AddonArgTypes
{
    public readonly record struct AddonRef(nint Address);
    public sealed class AddonArgs { public AddonRef Addon {get;init;} }
}
namespace Dalamud.Plugin.Services
{
    using Dalamud.Game.Addon.Lifecycle;
    using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
    public interface IAddonLifecycle
    {
        void RegisterListener(AddonEvent ev,string name,Action<AddonEvent,AddonArgs> callback);
        void UnregisterListener(Action<AddonEvent,AddonArgs> callback);
    }
    public interface IGameGui { AddonRef GetAddonByName(string name); }
    public interface IPluginLog { void Error(Exception ex,string text); }
    internal sealed class MockLifecycle : IAddonLifecycle
    {
        private readonly Dictionary<AddonEvent,Action<AddonEvent,AddonArgs>> listeners=[];
        public void RegisterListener(AddonEvent ev,string name,Action<AddonEvent,AddonArgs> callback)
        { if(name!="ScreenInfo_CountDown")throw new Exception("unexpected native addon");listeners.Add(ev,callback); }
        public void UnregisterListener(Action<AddonEvent,AddonArgs> callback)
        { foreach(var k in listeners.Where(x=>x.Value==callback).Select(x=>x.Key).ToArray())listeners.Remove(k); }
        public void Raise(AddonEvent ev,nint address)
        { if(listeners.TryGetValue(ev,out var callback))callback(ev,new(){Addon=new(address)}); }
        public int Count=>listeners.Count;
    }
    internal sealed class MockGui : IGameGui
    {
        public nint Address;
        public AddonRef GetAddonByName(string name)=>new(Address);
    }
    internal sealed class MockLog : IPluginLog
    {
        public int ErrorCount;
        public void Error(Exception ex,string text)=>ErrorCount++;
    }
}
namespace FFXIVClientStructs.FFXIV.Component.GUI
{
    public struct AtkUnitBase {public bool IsVisible;}
}
