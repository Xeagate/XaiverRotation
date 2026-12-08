from pathlib import Path
import unittest

PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


def source(file):
    return (PLUGIN / file).read_text(encoding="utf-8")


class MetallicThemeChromeTests(unittest.TestCase):
    def test_rounded_glass_double_rim_and_scoped_chrome(self):
        plugin = source("Plugin.cs")
        surface = source("XaiverWindowSurface.cs")
        self.assertIn("XaiverSurfaceStyle.Density(Configuration.DensityFor(look))", plugin)
        self.assertIn("if (metallic) ImGui.PopStyleVar(4)", plugin)
        self.assertNotIn("Tactical", plugin + surface)
        self.assertIn("IsMetallic ? 15f : 11f", source("XaiverLook.cs"))
        self.assertIn("if (metalRim)\n            DrawRim", surface)
        self.assertIn("var gleam = metalRim", surface)

    def test_floating_follow_and_neutral_off_are_preserved(self):
        floating = source("FloatingControlWindow.cs")
        combat = source("JobCombatOptionsWindow.cs")
        self.assertIn("configuration.FloatingFollowTheme && appearance.Look.IsMetallic", floating)
        self.assertIn("neutral: mode == XaiverFloatingMode.Off", floating)
        self.assertIn("neutral ? XaiverColor.FromHex(look.IsLight ? 0xCDCDCDu : 0x383838u)", floating)
        self.assertIn("highlight ? look.Accent", floating)
        self.assertIn("appearance.Look.OnAccent", floating)
        self.assertIn("lit && look.IsMetallic ? look.Accent", combat)
        self.assertIn("lit && look.IsMetallic ? look.OnAccent", combat)
