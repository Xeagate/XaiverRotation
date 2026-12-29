import pathlib
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]

def read(path):
    return (ROOT / path).read_text(encoding="utf-8")

class UcobDrkOpeningControlWiring(unittest.TestCase):
    def test_actual_same_lease_and_offensive_only(self):
        tank = read("src/DalamudPlugin/PvE/TankAutoRotation.cs")
        self.assertIn("bool holdTeamOpening=Plugin.TimelinePlayback.ObserveDrkTeamOpening(teamScope,teamElapsed,observedTeamBurst);", tank)
        self.assertIn("if(holdTeamOpening)carve=drain=default;", tank)
        self.assertIn("if(holdTeamOpening) {delirium=default;salt=default;}", tank)
        self.assertIn('near && Prior("Syphon Strike") ? Ready("Souleater", singleTarget)', tank)
        self.assertNotRegex(tank, r"if\s*\(holdTeamOpening\)\s*return")
        self.assertIn("if (weave && TryOffGcd(m, gcdReference, livingShadow,", tank)
        self.assertIn("if (!Plugin.AllowsSkill", tank) if "if (!Plugin.AllowsSkill" in tank else self.assertIn("!Plugin.AllowsSkill(action.Id)", tank)
        playback = read("src/RotationEngine/XaiverTimelinePlayback.cs")
        self.assertIn("drkOpening.Observe(DrkTeamBurstActive && nativeScope", playback)
        self.assertIn("drkOpening.ReleaseManually(DrkTeamBurstActive && nativeScope", playback)
        self.assertIn("drkOpening.Snapshot(DrkTeamBurstActive, ObservedUcobPhase)", playback)
        self.assertGreaterEqual(playback.count("drkOpening.Reset();"), 2)

    def test_user_button_is_not_a_saved_preference_or_sender(self):
        ui = read("src/DalamudPlugin/JobCombatOptionsWindow.cs")
        bar = ui.split("private void DrawDrkTeamOpening()", 1)[1].split("private void DrawTankAlignment60()",1)[0]
        self.assertIn("Plugin.TimelinePlayback.DrkOpeningState", bar)
        self.assertIn("rotation.CanReleaseDrkTeamOpening", bar)
        self.assertIn("rotation.TryReleaseDrkTeamOpening()", bar)
        self.assertNotIn("configuration.", bar)
        self.assertNotIn("UseAction", bar)
        self.assertIn('Add("P1延後／放行", DrawDrkTeamOpening)', ui)
        self.assertIn('AddOption(XaiverJobCombatOption.HoldBurst, "120爆發"', ui)
        host = read("src/DalamudPlugin/PvE/CombatAutoRotation.cs")
        lease = host.split("internal bool CanReleaseDrkTeamOpening",1)[1].split("public bool IsEnabled",1)[0]
        self.assertIn("Plugin.TimelinePlayback.ReleaseDrkTeamOpening(true, elapsed)", lease)
        self.assertIn("ActiveJob != 32", lease)
        self.assertIn("Plugin.TimelinePlayback.DrkTeamBurstActive", lease)
        self.assertNotIn("UseAction", lease)
        self.assertNotIn("Configuration", lease)
        editor = read("src/DalamudPlugin/XaiverTimelineEditorPanel.cs")
        self.assertIn("XaiverUcobDrkOpeningControl.Label(Plugin.TimelinePlayback.DrkOpeningState)", editor)

    def test_display_names_routes_unchanged(self):
        status = read("src/DalamudPlugin/StatusWindow.cs")
        self.assertIn('ImGui.Button("時間軸編輯器##Xaiver時間軸", new Vector2(-1, 0))) ToggleTimeline?.Invoke()', status)
        self.assertIn('ImGui.Button("小夜 BMR##XaiverBossModLauncher", new Vector2(-1, 0))) ToggleBossModAi?.Invoke()', status)
        self.assertIn('ImGui.Button("更新資訊##XaiverUpdateNotes", new Vector2(-1, 0))) OpenUpdateNotes?.Invoke()', status)
