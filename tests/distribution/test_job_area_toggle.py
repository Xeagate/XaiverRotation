import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PANEL = (ROOT / "src/DalamudPlugin/JobCombatOptionsWindow.cs").read_text(encoding="utf-8")


class SharedAreaToggleTests(unittest.TestCase):
    def test_one_area_switch_available_for_all_supported_jobs(self):
        buttons = PANEL.split("private void BuildButtons(", 1)[1].split("private void DrawArea()", 1)[0]
        self.assertEqual(1, buttons.count('Add("單體／群體", DrawArea);'))
        self.assertEqual(1, buttons.count("DrawArea"))
        self.assertIn("if (XaiverRoleLab.Find(row).Row != 0)", buttons)
        self.assertLess(buttons.index('Add("單體／群體"'), buttons.index("if (row == Paladin)"))

    def test_control_toggles_saved_job_preference_without_starting_rotation(self):
        draw = PANEL.split("private void DrawArea()", 1)[1].split("private void DrawSamurai(", 1)[0]
        self.assertIn("AreaPreferenceFor(configuration, row)", draw)
        self.assertIn('area ? "群體" : "單體", !area,', draw)
        self.assertIn("TrySetAreaPreference(configuration, row, !area)", draw)
        self.assertIn("!pvp && configuration.RotationEnabledFor(row)", draw)
        self.assertNotIn("Start(", draw)

    def test_floating_controls_keep_clickable_modes_without_a_second_area_rail(self):
        floating = (ROOT / "src/DalamudPlugin/FloatingControlWindow.cs").read_text(encoding="utf-8")
        self.assertNotIn("DrawAreaModes", floating)
        self.assertEqual(1, floating.count("TrySetAreaPreference("))
        self.assertIn("look.MinHit, XaiverFloatingMode.Off", floating)
        self.assertIn('ImGui.InvisibleButton(Modes[i] + "##Mode"', floating)
        self.assertIn("startRotation(mode == XaiverFloatingMode.Auto)", floating)
        self.assertIn("rotation.Stop()", floating)
