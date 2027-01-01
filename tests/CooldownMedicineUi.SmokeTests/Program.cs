using Xaiver.Dalamud;
using XaiverRotation.Engine;
using System.Text.Json;
internal enum ConditionFlag { InCombat, Unconscious }
internal static partial class Plugin { internal static Dictionary<ConditionFlag,bool> Condition {get;}=new(){{ConditionFlag.InCombat,false},{ConditionFlag.Unconscious,false}}; }
internal static class ImGui
{
    internal static bool Disabled;
    internal static string? Selected;
    internal static string? Display;
    internal static void BeginDisabled(bool b)=>Disabled=b;
    internal static void EndDisabled()=>Disabled=false;
    internal static bool BeginCombo(string label,string display){Display=display;return !Disabled;}
    internal static bool Selectable(string label,bool active)=>!Disabled&&label==Selected;
    internal static void EndCombo(){}
}
internal static partial class RouteHarness
{
    internal static void Main()
    {
        var config=new Configuration();
        void Need(bool ok,string why){if(!ok)throw new Exception(why);}
        ImGui.Selected="冷卻完成就使用";
        RouteHarness.Draw(config,32);
        Need(config.MedicineTimingFor(32)==XaiverMedicineTiming.CooldownReady,"actual combo changes requested job");
        Need(config.MedicineTimingFor(19)==XaiverMedicineTiming.Burst,"other job default unchanged");
        Plugin.Condition[ConditionFlag.InCombat]=true;
        ImGui.Selected="自訂戰鬥時間";
        RouteHarness.Draw(config,32);
        Need(config.MedicineTimingFor(32)==XaiverMedicineTiming.CooldownReady&&ImGui.Display=="冷卻完成就使用","combat disables change");
        Plugin.Condition[ConditionFlag.InCombat]=false;
        RouteHarness.Draw(config,32);
        Need(config.MedicineTimingFor(32)==XaiverMedicineTiming.Elapsed,"actual combo selects elapsed");
        ImGui.Selected="依實際爆發";
        RouteHarness.Draw(config,32);
        Need(config.MedicineTimingFor(32)==XaiverMedicineTiming.Burst,"actual combo selects previous mode");
        ImGui.Selected="冷卻完成就使用";
        RouteHarness.Draw(config,31);
        var copy=JsonSerializer.Deserialize<Configuration>(JsonSerializer.Serialize(config))!;
        Need(copy.MedicineTimingFor(31)==XaiverMedicineTiming.CooldownReady&&copy.MedicineTimingFor(32)==XaiverMedicineTiming.Burst,"per job persisted");
        NativeHarness.Run();
        Console.WriteLine("PASS 6 actual SettingsWindow selection/disabled/legacy/persistence assertions (synthetic ImGui).");
    }
}
