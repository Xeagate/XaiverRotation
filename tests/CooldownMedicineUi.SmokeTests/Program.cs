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
        // Actual Configuration source: legacy saved master-off, independent
        // action edits, persistence, group commands and other-job isolation.
        var old=JsonSerializer.Deserialize<Configuration>("""{"TankAlign60ByJob":{"19":false},"DisabledSkillsByJob":{"19":[20]}}""")!;
        Need(!old.SavedSixtyEnabled(19)&&!old.SavedSixtyMemberEnabled(19,100,7383),"old profile group off does not inherit default standalone");
        old.SetSixtyStandalone(19,new uint[]{7383},true);
        Need(!old.SavedSixtyEnabled(19)&&old.SavedSixtyMemberEnabled(19,100,36921)&&!old.SavedSixtyMemberEnabled(19,100,20),
            "independent magic family enabled; group remains off");
        old.SetTankAlign60For(37,false);old.SetSixtyStandalone(37,new uint[]{16164},true);
        var standaloneCopy=JsonSerializer.Deserialize<Configuration>(JsonSerializer.Serialize(old))!;
        Need(standaloneCopy.SavedSixtyMemberEnabled(19,100,36921)&&standaloneCopy.SavedSixtyMemberEnabled(37,100,16164),"independent permission persists per job");
        standaloneCopy.SetTankAlign60For(19,true);
        Need(standaloneCopy.SavedSixtyEnabled(19)&&standaloneCopy.Standalone60ByJob.GetValueOrDefault(19u)==null&&
            !XaiverSkillSwitches.Allows(standaloneCopy.DisabledSkillsByJob,19,20)&&standaloneCopy.SavedSixtyMemberEnabled(37,100,16164),
            "group ON clears own standalone only, preserves disabled raw skill and other job");
        standaloneCopy.SetTankAlign60For(19,false);
        Need(!standaloneCopy.SavedSixtyMemberEnabled(19,100,36921),"group OFF returns linked member gray");
        standaloneCopy.MeleeQuickOptionsByJob[30]=XaiverMeleeQuickOption.No60;
        standaloneCopy.SetSixtyStandalone(30,new uint[]{2264},true);
        Need(!standaloneCopy.SavedSixtyEnabled(30)&&standaloneCopy.SavedSixtyMemberEnabled(30,100,2264)&&
            !standaloneCopy.SavedSixtyMemberEnabled(30,100,36958),"legacy melee group stays off while Kassatsu alone allowed");
        standaloneCopy.ClearSixtyStandalone(30);
        Need(!standaloneCopy.SavedSixtyMemberEnabled(30,100,2264),"legacy explicit command clears solo permission");
        Console.WriteLine("PASS 7 actual Configuration standalone 60 legacy/persistence/group command assertions.");
        StandaloneGate.Run();
        NativeHarness.Run();
        Console.WriteLine("PASS 6 actual SettingsWindow selection/disabled/legacy/persistence assertions (synthetic ImGui).");
    }
}
