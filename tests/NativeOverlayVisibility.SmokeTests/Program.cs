using Dalamud.Game.ClientState.Conditions;
using Xaiver.Dalamud;
using XaiverRotation.Engine;
using Dalamud.Bindings.ImGui;

var valid = new Actor(1, 123, new Job(1));
var actorStates = new Actor?[] { null, valid, new(0,123,new(1)), new(1,0,new(1)), new(1,0xE0000000,new(1)), new(1,123,new(0)) };
var flags = Enum.GetValues<ConditionFlag>();
var n = 0;
foreach (var logged in new[] {false,true})
foreach (var actor in actorStates)
foreach (var mode in Enum.GetValues<XaiverOverlayVisibilityMode>())
foreach (var open in new[] {false,true})
for (var mask = 0; mask < 1 << flags.Length; mask++)
{
    Plugin.ClientState.IsLoggedIn = logged;
    Plugin.ObjectTable.LocalPlayer = actor;
    Plugin.Condition.Clear();
    for(var i=0;i<flags.Length;i++) if ((mask & (1 << i)) != 0) Plugin.Condition.Add(flags[i]);
    var ready = logged && actor == valid && (mask & 0xF0) == 0;
    var combat = (mask & 1) != 0;
    var duty = (mask & 14) != 0;
    var expected = open && ready && (mode == XaiverOverlayVisibilityMode.Always ||
        mode == XaiverOverlayVisibilityMode.CombatOnly && combat ||
        mode == XaiverOverlayVisibilityMode.DutyOnly && duty ||
        mode == XaiverOverlayVisibilityMode.CombatOrDuty && (combat || duty));
    if (XaiverOverlayVisibilityCondition.InGame != ready ||
        XaiverOverlayVisibilityCondition.Allows(mode, open) != expected)
        throw new Exception("Actual native adapter mismatch.");
    n++;
}
void State(bool logged, Actor? actor, params ConditionFlag[] conditions)
{
    Plugin.ClientState.IsLoggedIn = logged;
    Plugin.ObjectTable.LocalPlayer = actor;
    Plugin.Condition.Clear();
    foreach (var flag in conditions) Plugin.Condition.Add(flag);
}
void Check(bool x, string label) { if (!x) throw new Exception(label); }
var cfg = new Configuration { HudVisibility = XaiverOverlayVisibilityMode.CombatOnly };
var hud = new ActionHudWindow(new(),cfg,new()) {IsOpen=true};
State(false,null);
Check(!hud.DrawConditions(), "Offline live HUD absent");
hud.Locate();
Check(hud.DrawConditions(), "Explicit offline locate works");
hud.PreDraw();
hud.Draw();
Check(ControlWidgets.LiveReads == 0 && ImGui.Labels.Any(s => s.Contains("無即時技能資料")), "Offline locator uses only static text");
State(true,valid);
Check(!hud.DrawConditions(), "Offline locate canceled on entering game");
hud.Locate();
Check(hud.DrawConditions(), "Explicit online locate works outside combat");
hud.Draw();
Check(ControlWidgets.LiveReads == 3, "Online HUD still draws live widgets");
State(true,valid,ConditionFlag.LoggingOut);
Check(!hud.DrawConditions(), "Online preview hidden immediately on logout");
State(false,null);
Check(!hud.DrawConditions(), "No stale online preview after logout");
hud.Locate();
Check(hud.DrawConditions(), "New offline locator");
State(false,null,ConditionFlag.CreatingCharacter);
Check(!hud.DrawConditions(), "No preview during character creation");
State(false,null);
Check(!hud.DrawConditions(), "No stale preview after creation");
hud.Locate();
hud.OnClose();
hud.IsOpen=false;
Check(!hud.DrawConditions(), "Manual close wins");
State(true,valid,ConditionFlag.InCombat);
hud.IsOpen=true;
Check(hud.DrawConditions(), "Combat-only mode restored in game");
State(true,valid,ConditionFlag.InCombat,ConditionFlag.BetweenAreas51);
Check(!hud.DrawConditions(), "Area transition suppresses combat overlay");
State(true,valid,ConditionFlag.InCombat);
Check(hud.IsOpen && hud.DrawConditions(), "Overlay resumes without changing manual open state");
Console.WriteLine($"PASS: {n} actual native overlay adapter states and HUD offline/online locator transitions.");
