import pathlib
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]

def read(path):
    return (ROOT / path).read_text(encoding="utf-8")

class UcobDrkOpeningControlWiring(unittest.TestCase):
    def test_actual_same_lease_and_offensive_only(self):
        tank = read("src/DalamudPlugin/PvE/TankAutoRotation.cs")
        self.assertIn("bool holdTeamOpening=Plugin.TimelinePlayback.ObserveDrkTeamOpening(teamScope,teamElapsed,observedTeamBurst);", tank)
        self.assertNotIn("if(holdTeamOpening)carve=drain=default;", tank)
        self.assertNotIn("if(holdTeamOpening) {delirium=default;salt=default;}", tank)
        self.assertIn('near && Prior("Syphon Strike") ? Ready("Souleater", singleTarget)', tank)
        self.assertNotRegex(tank, r"if\s*\(holdTeamOpening\)\s*return")
        self.assertIn("if (weave && TryOffGcd(m, gcdReference, livingShadow,", tank)
        self.assertIn("!Plugin.AllowsSkill(action.Id)", tank)
        playback = read("src/RotationEngine/XaiverTimelinePlayback.cs")
        self.assertIn("drkOpening.Observe(DrkOpeningAuthorized && nativeScope", playback)
        self.assertIn("drkOpening.ReleaseManually(DrkOpeningAuthorized && nativeScope", playback)
        self.assertIn("XaiverTimelineBurstControls.Overrides(job,lanes)", playback)
        self.assertIn("Plan?.DrkOpeningNodes.Lanes", playback)
        self.assertGreaterEqual(playback.count("drkOpening.Reset();"), 2)
        control = read("src/RotationEngine/PvE/XaiverTimelineBurstControl.cs")
        self.assertIn("XaiverSixtySecondBurst.Holds(job,false,row,adjusted,level)", control)
        self.assertNotIn("32=>[3625,3639,3643,3641]", control)
        self.assertIn("list.Add(new(Align60Key,false))", control)
        self.assertIn("list.Add(new(Hold120Key,false))", control)
        host = read("src/DalamudPlugin/Plugin.cs")
        self.assertIn("XaiverTimelineJobControls.EffectiveSkill", host)
        self.assertIn("XaiverTimelineBurstControls.HoldsExplicitStarter", host)

    def test_actual_timeline_editor_controls_registry_no_overlay_addition(self):
        ui = read("src/DalamudPlugin/JobCombatOptionsWindow.cs")
        self.assertNotIn("DrawDrkTeamOpening",ui)
        self.assertNotIn('Add("P1延後／放行"',ui)
        self.assertNotIn("DrkOpeningState",ui)
        self.assertIn('AddOption(XaiverJobCombatOption.HoldBurst, "120爆發"',ui)
        self.assertIn('Add("60爆發", DrawTankAlignment60)',ui)
        self.assertIn("XaiverTimelineJobControls.HasOverride(row, \"tank-align-60\")",ui)
        controls=read("src/DalamudPlugin/XaiverTimelineJobControls.cs")
        self.assertIn("Plugin.TimelinePlayback.JobOptionsFor(job)",controls)
        editor=read("src/DalamudPlugin/XaiverTimelineEditorPanel.cs")
        self.assertIn("XaiverUcobDrkOpeningControl.Label(Plugin.TimelinePlayback.DrkOpeningState)",editor)
        self.assertIn("DrawTimelineBurstControl(action,skillJob",editor)
        self.assertIn('ImGui.Button("手動放行本場爆發（還原原設定）")',editor)
        self.assertIn("ReleaseOpening?.Invoke()",editor)
        core=read("src/RotationEngine/XaiverTimelinePlan.cs")
        self.assertIn("XaiverTimelineBurstControls.HoldType or XaiverTimelineBurstControls.ReleaseType",core)
        self.assertIn("XaiverTimelineBurstControls.ExtractUcobNodes",core)
        self.assertIn("c.BurstControl.HasValue",core)

    def test_display_names_routes_unchanged(self):
        status = read("src/DalamudPlugin/StatusWindow.cs")
        self.assertIn('ImGui.Button("時間軸編輯器##Xaiver時間軸", new Vector2(-1, 0))) ToggleTimeline?.Invoke()', status)
        self.assertIn('ImGui.Button("小夜 BMR##XaiverBossModLauncher", new Vector2(-1, 0))) ToggleBossModAi?.Invoke()', status)
        self.assertIn('ImGui.Button("更新資訊##XaiverUpdateNotes", new Vector2(-1, 0))) OpenUpdateNotes?.Invoke()', status)
