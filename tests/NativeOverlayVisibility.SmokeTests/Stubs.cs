using System.Numerics;
using XaiverRotation.Engine;

namespace Dalamud.Game.ClientState.Conditions
{
    public enum ConditionFlag { InCombat, BoundByDuty, BoundByDuty56, BoundByDuty95, LoggingOut, CreatingCharacter, BetweenAreas, BetweenAreas51 }
}
namespace Dalamud.Bindings.ImGui
{
    [Flags] public enum ImGuiWindowFlags { NoBackground = 1, NoCollapse = 2 }
    public enum ImGuiCond { FirstUseEver, Always }
    public record Viewport(Vector2 WorkPos, Vector2 WorkSize);
    public static class ImGui
    {
        public static List<string> Labels { get; } = new();
        public static Viewport GetMainViewport() => new(Vector2.Zero, new(1000, 800));
        public static void SetNextWindowPos(Vector2 p, ImGuiCond c) { }
        public static void SetNextWindowFocus() { }
        public static void TextUnformatted(string s) => Labels.Add(s);
        public static void TextDisabled(string s) => Labels.Add(s);
        public static void TextWrapped(string s) => Labels.Add(s);
        public static void Separator() { }
    }
}
namespace Dalamud.Interface.Windowing
{
    using Dalamud.Bindings.ImGui;
    internal abstract class Window(string name)
    {
        public string Name { get; } = name;
        public bool IsOpen { get; set; }
        public Vector2 Size { get; set; }
        public ImGuiCond SizeCondition { get; set; }
        public ImGuiWindowFlags Flags { get; set; }
        public virtual void PreDraw() { }
        public virtual void OnClose() { }
        public virtual bool DrawConditions() => true;
        public abstract void Draw();
    }
}
namespace Xaiver.Dalamud
{
    using global::Dalamud.Game.ClientState.Conditions;
    internal sealed class State { public bool IsLoggedIn { get; set; } }
    internal sealed record Job(uint RowId);
    internal sealed record Actor(nint Address, ulong GameObjectId, Job ClassJob);
    internal sealed class Objects { public Actor? LocalPlayer { get; set; } }
    internal sealed class Conditions : HashSet<ConditionFlag>
    {
        public bool this[ConditionFlag flag] => Contains(flag);
    }
    internal static class Plugin
    {
        internal static State ClientState { get; } = new();
        internal static Objects ObjectTable { get; } = new();
        internal static Conditions Condition { get; } = new();
        internal static bool Transitioning => Condition[ConditionFlag.BetweenAreas] || Condition[ConditionFlag.BetweenAreas51];
        internal static bool IsTraining => false;
    }
    internal sealed class XaiverAppearance { }
    internal sealed class CombatAutoRotation { }
    internal sealed class Configuration
    {
        internal XaiverOverlayVisibilityMode HudVisibility { get; set; }
        internal bool HudShowNextAction { get; set; } = true;
    }
    internal static class XaiverWindowSurface { internal static void DrawGlass(XaiverAppearance a, float f) { } }
    internal static class ControlWidgets
    {
        internal static int LiveReads { get; set; }
        internal static void GcdBar() => LiveReads++;
        internal static void DisabledWrapped(string s) => global::Dalamud.Bindings.ImGui.ImGui.Labels.Add(s);
        internal static void DrawNextAction(CombatAutoRotation r, bool traceTeachingHud) => LiveReads++;
        internal static void DrawTrace(bool compact, bool includeTraining) => LiveReads++;
    }
}
