from pathlib import Path
import unittest
ROOT = Path(__file__).parents[2] / "src" / "DalamudPlugin"

class TimelineQuickModeWiring(unittest.TestCase):
    def test_original_tabs_have_no_mode_switch(self):
        s = (ROOT / "ActionTimelineWindow.cs").read_text()
        head = s.split("public override void Draw()",1)[1].split("private void DrawCurrentDutyShortcut",1)[0]
        self.assertNotIn("configuration.TimelineAdvancedMode", head)
        self.assertNotIn("開啟進階模式", head)
        self.assertIn("ImGui.BeginTabBar", head)
        self.assertIn("editor.Draw(dialogs, loadedSource, ApplyEditorDraft)", head)
        self.assertIn("DrawCurrentDutyShortcut();", s)

    def test_observation_shortcut_never_arms(self):
        s = (ROOT / "ActionTimelineWindow.cs").read_text()
        quick = s.split("private void DrawCurrentDutyShortcut()",1)[1].split("private void DrawPlan()",1)[0]
        self.assertIn("!XaiverTimelineQuickMode.IsPassive(plan)", quick)
        self.assertIn("LoadQuickPlan(observation)",quick)
        self.assertNotIn("rotation.Start(",quick)
        self.assertNotIn("playback.Arm(",quick)
        controls=s.split("private void DrawPlaybackControls(",1)[1].split("private void DrawRaidApplication(",1)[0]
        self.assertIn("if (simple && !XaiverTimelineQuickMode.IsPassive(plan)) return;", controls)
        for gate in ("!simple && useHudSettings","!simple && useLiveSkills","!simple && useJobOptions","!simple && useBardSettings"):
            self.assertIn(gate,controls)
