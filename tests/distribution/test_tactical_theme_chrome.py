from pathlib import Path
import unittest

PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


def source(file):
    return (PLUGIN / file).read_text(encoding="utf-8")


class TacticalThemeChromeTests(unittest.TestCase):
    def test_window_chrome_and_density_are_scoped(self):
        plugin = source("Plugin.cs")
        surface = source("XaiverWindowSurface.cs")
        self.assertIn("XaiverSurfaceStyle.Density(Configuration.DensityFor(look))", plugin)
        self.assertIn("if (tactical)", plugin)
        self.assertIn("ImGuiStyleVar.WindowBorderSize, Configuration.UseGlassBackground || native ? 0f : 1f", plugin)
        self.assertIn("ImGuiStyleVar.PopupBorderSize, 1f", plugin)
        self.assertIn("if (tactical) ImGui.PopStyleVar(4)", plugin)
        self.assertIn("XaiverWindowSurface.TacticalChrome = false", plugin)
        self.assertIn("TacticalRadius = 4f", surface)
        matte = surface.index("if (look.IsTactical)")
        self.assertIn("DrawRim(start, end, look.Separator.ToAbgr(), radius, 1f, 1f);", surface[matte:])
        self.assertLess(surface.index("return;", matte), surface.index("var gleam"))

    def test_floating_follow_and_neutral_off_are_preserved(self):
        floating = source("FloatingControlWindow.cs")
        combat = source("JobCombatOptionsWindow.cs")
        self.assertIn("configuration.FloatingFollowTheme && appearance.Look.IsTactical", floating)
        self.assertIn("neutral: mode == XaiverFloatingMode.Off", floating)
        self.assertIn("neutral ? XaiverColor.FromHex(look.IsLight ? 0xCDCDCDu : 0x383838u)", floating)
        self.assertIn("highlight ? look.Fill", floating)
        self.assertIn("lit && look.IsTactical ? look.Fill", combat)
        self.assertIn(") : offFill;", combat)

    def test_cooldown_line_preserves_readout_and_legacy_resource_bars(self):
        surface = source("XaiverWindowSurface.cs")
        self.assertIn("if (TacticalChrome && height > 0)", surface)
        self.assertIn("Math.Clamp(height * .18f, 1f, 4f)", surface)
        self.assertIn("captionAbove ? string.Empty : label", surface)
        self.assertIn("XaiverWindowSurface.ResourceBar(Math.Clamp(elapsed / total, 0, 1)", source("ControlWidgets.cs"))


if __name__ == "__main__":
    unittest.main()
