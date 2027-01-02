// Only native interface and asset enum/type surfaces are stubs; actual state and
// render-scene source files are linked directly above.
namespace Dalamud.Configuration { public interface IPluginConfiguration { int Version {get;set;} } }
namespace DebuffBand {public enum UiLanguage {Auto=0,Japanese=1,English=2} }
namespace DebuffBand.Drawing { public enum BandDesign {Plate=0,Star=1,Gear=2,Line=3} internal static class BandLayout{public const int MaxLines=3;} }
namespace DebuffBand.Reading { internal sealed record DebuffInfo(uint Id,string Name,string Effect,uint Icon,int MaxStacks,bool IsPermanent); }
namespace CountdownFlare.Reading { internal readonly record struct SeenCount(bool Active,float Left,float Before,bool Showing); }
namespace CountdownFlare {public enum UiLanguage {Auto,Japanese,English} }
namespace CountdownFlare.Drawing {
    public enum CountLook {Simple,Arcs,Core,Dial,Slam,Quiet}
    public enum NumberFace {Auto,Stone,Book,Square,Round,Pixel}
    public enum CountColor {Auto,Cyan,Purple,Gold,Blue,Red,Silver}
}
