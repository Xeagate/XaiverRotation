from pathlib import Path
import unittest
ROOT = Path(__file__).parents[2] / "src" / "DalamudPlugin"

class TimelineQuickModeWiring(unittest.TestCase):
    def test_default_quick_and_existing_advanced_are_independent(self):
        c = (ROOT / "Configuration.cs").read_text()
        self.assertIn("public bool TimelineAdvancedMode { get; set; }", c)
        s = (ROOT / "ActionTimelineWindow.cs").read_text()
        head = s.split("public override void Draw()",1)[1].split("private void DrawQuickPlan",1)[0]
        self.assertIn("if (activeAdvanced) advanced = true", head)
        self.assertIn("configuration.Save()", head)
        self.assertLess(head.index("DrawQuickPlan()"), head.index("ImGui.BeginTabBar"))
        self.assertIn("editor.Draw(dialogs, loadedSource, ApplyEditorDraft)", head)

    def test_advanced_plan_not_armed_in_quick_mode_and_no_implicit_consent(self):
        s = (ROOT / "ActionTimelineWindow.cs").read_text()
        quick = s.split("private void DrawQuickPlan()",1)[1].split("private void DrawPlan()",1)[0]
        self.assertIn("!XaiverTimelineQuickMode.IsPassive(plan)", quick)
        self.assertIn("DrawPlaybackControls(plan, simple: true)", quick)
        self.assertIn("LoadQuickPlan(observation)",quick)
        self.assertNotIn("rotation.Start(",quick)
        controls=s.split("private void DrawPlaybackControls(",1)[1].split("private void DrawRaidApplication(",1)[0]
        self.assertIn("if (simple && !XaiverTimelineQuickMode.IsPassive(plan)) return;", controls)
        for gate in ("!simple && useHudSettings","!simple && useLiveSkills","!simple && useJobOptions","!simple && useBardSettings"):
            self.assertIn(gate,controls)
