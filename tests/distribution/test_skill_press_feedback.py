import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class SkillPressFeedbackTests(unittest.TestCase):
    def test_feedback_uses_action_trace_and_no_input_or_command(self):
        trace = (ROOT / "ControlWidgets.cs").read_text().split("public static void DrawTrace", 1)[1]
        self.assertIn("Plugin.Trace.NewestFirst()", trace)
        self.assertIn("var now = inCombat ? Environment.TickCount64 : 0;", trace)
        self.assertRegex(trace, r"inCombat && Plugin.ShowsSkillPressFeedback\s*\? XaiverSkillPressFrame.Sample\(now, last.Tick\)")
        self.assertIn("ImGui.Dummy(size)", trace)
        self.assertNotIn("UseAction(", trace)
        self.assertNotIn("SendInput", trace)
        self.assertNotIn("ImGui.Button", trace)

    def test_show_skill_press_can_be_disabled(self):
        self.assertIn("設定", (ROOT / "SettingsWindow.cs").read_text())
        self.assertIn('ImGui.Checkbox("顯示技能按下動畫", ref pressFeedback)', (ROOT / "SettingsWindow.cs").read_text())
        self.assertIn("public bool ShowSkillPressFeedback", (ROOT / "Configuration.cs").read_text())
