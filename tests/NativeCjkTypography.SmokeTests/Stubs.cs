using System.Text.Unicode;

namespace Dalamud
{
    public enum DalamudAsset { NotoSansCjkRegular }
}
namespace Dalamud.Interface.GameFonts
{
    public enum GameFontFamily { Axis, JupiterNumeric }
    public record GameFontStyle(GameFontFamily Family, float Size);
}
namespace Dalamud.Interface.ManagedFontAtlas
{
    using global::Dalamud.Interface.GameFonts;
    public enum FontAtlasAutoRebuildMode { Async }
    public readonly record struct Font(int Id) {public bool IsNull=>Id==0;}
    public record struct SafeFontConfig(int FontNo,float SizePx,ushort[]? GlyphRanges,Font MergeFont);
    public interface IFontHandle : IDisposable
    {
        bool Available { get; }
        Exception? LoadException {get;}
        IDisposable Push();
    }
    public sealed class FakeHandle : IFontHandle
    {
        public bool Available {get;set;}=true;
        public Exception? LoadException=>null;
        public bool Disposed {get;private set;}
        public IDisposable Push()=>this;
        public void Dispose()=>Disposed=true;
    }
    public sealed class Scope : IDisposable { public void Dispose(){} }
    public sealed class BuildEvent(FakeToolkit toolkit)
    {
        public void OnPreBuild(Action<FakeToolkit> action)=>action(toolkit);
    }
    public interface IFontAtlas : IDisposable
    {
        IDisposable SuppressAutoRebuild();
        IFontHandle NewGameFontHandle(GameFontStyle style);
        IFontHandle NewDelegateFontHandle(Action<BuildEvent> callback);
    }
    public sealed class FakeToolkit
    {
        public static bool FailAxis,FailPreferred;
        public Font Font {get;set;}
        public List<(GameFontStyle Style,ushort[] Ranges)> Axis {get;}=new();
        public List<SafeFontConfig> Preferred {get;}=new();
        public List<SafeFontConfig> Fallback {get;}=new();
        public Font AddGameGlyphs(GameFontStyle style,ushort[] ranges,Font merge)
        { Axis.Add((style,ranges));return FailAxis?default:new Font(8); }
        public Font AddFontFromFile(string p,SafeFontConfig config)
        { Preferred.Add(config);if(FailPreferred)throw new InvalidOperationException("test unavailable preferred");return new(8); }
        public Font AddDalamudAssetFont(global::Dalamud.DalamudAsset asset,SafeFontConfig config)
        { Fallback.Add(config);return config.MergeFont.IsNull?new(9):config.MergeFont; }
    }
    public sealed class FakeAtlas : IFontAtlas
    {
        public List<GameFontStyle> GameFonts {get;}=new();
        public List<FakeToolkit> Builds {get;}=new();
        public List<FakeHandle> Handles {get;}=new();
        public bool Disposed {get;private set;}
        public IDisposable SuppressAutoRebuild()=>new Scope();
        public IFontHandle NewGameFontHandle(GameFontStyle style){GameFonts.Add(style);return New();}
        public IFontHandle NewDelegateFontHandle(Action<BuildEvent> callback)
        { var build=new FakeToolkit();Builds.Add(build);callback(new(build));return New(); }
        private FakeHandle New(){var h=new FakeHandle();Handles.Add(h);return h;}
        public void Dispose()=>Disposed=true;
    }
}
namespace Dalamud.Interface
{
    using global::Dalamud.Interface.ManagedFontAtlas;
    public interface IUiBuilder
    {
        IFontAtlas CreateFontAtlas(FontAtlasAutoRebuildMode mode,bool global,string name);
    }
    public sealed class FakeBuilder : IUiBuilder
    {
        public List<FakeAtlas> Atlases {get;}=new();
        public IFontAtlas CreateFontAtlas(FontAtlasAutoRebuildMode mode,bool global,string name)
        {var a=new FakeAtlas();Atlases.Add(a);return a;}
    }
}
namespace Dalamud.Interface.Utility
{
    public static class ImGuiHelpers
    {
        public static ushort[] CreateImGuiRangesFrom(params UnicodeRange[] ranges) =>
            [..ranges.SelectMany(r=>new[]{(ushort)r.FirstCodePoint,(ushort)(r.FirstCodePoint+r.Length-1)}),0];
    }
}
namespace Xaiver.Dalamud
{
    internal static class XaiverWindowsUiFont
    {
        internal static (string Path,int Index)? Face;
        internal static (string Path,int Index)? FindInstalled()=>Face;
    }
    internal static class UiZhTw
    {
        internal static UnicodeRange[] FontRanges() => [new(0x20,0xe0),new(0x2000,0x70),new(0x3000,0x130),new(0x4e00,0x5200)];
    }
    internal static class Plugin
    {
        internal static Logger Log {get;}=new();
        internal sealed class Logger { internal void Debug(Exception e,string s){} }
    }
}
