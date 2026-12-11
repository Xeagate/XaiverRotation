from pathlib import Path
import unittest


ROOT = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"


class CombatUiTests(unittest.TestCase):
    def test_trace_only_calculates_age_and_animation_during_combat(self):
        source = (ROOT / "ControlWidgets.cs").read_text(encoding="utf-8")
        draw = source.split("public static void DrawTrace", 1)[1]
        self.assertIn("var now = inCombat ? Environment.TickCount64 : 0;", draw)
        self.assertIn("var feedback = inCombat && Plugin.ShowsSkillPressFeedback", draw)
        self.assertRegex(draw, r"if \(inCombat\)\s*\{\s*var seconds = Math.Max\(0, now - entry.Tick\)")
        self.assertRegex(draw, r"else\s*\{\s*ImGui.BulletText\(UiZhTw.Label\(entry.Name\)\);")

    def test_update_notes_manual_button_opens_same_window(self):
        ui = (ROOT / "StatusWindow.cs").read_text(encoding="utf-8")
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        self.assertLess(ui.index('Button("BossModReborn##'), ui.index('Button("更新資訊##'))
        self.assertIn("OpenUpdateNotes?.Invoke();", ui)
        self.assertIn("statusWindow.OpenUpdateNotes = () => updateNotesWindow.IsOpen = true;", plugin)
        self.assertIn("updateNotesWindow.ShowUnread();", plugin)
