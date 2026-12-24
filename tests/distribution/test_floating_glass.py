from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]
PLUGIN = ROOT / "src/DalamudPlugin"


class FloatingGlassTests(unittest.TestCase):
    def test_small_window_independent_alpha_and_local_readability(self):
        source = (PLUGIN / "FloatingControlWindow.cs").read_text()
        configuration = (PLUGIN / "Configuration.cs").read_text()
        settings = (PLUGIN / "SettingsWindow.cs").read_text()
        self.assertIn("public int FloatingControlDensity { get; set; } = XaiverFloatingGlass.DefaultDensityPercent;", configuration)
        self.assertIn("XaiverFloatingGlass.Density(configuration.FloatingControlDensity)", source)
        frame = source.split("private void DrawFrame", 1)[1].split("private void DrawRunIndicator", 1)[0]
        self.assertIn("XaiverFloatingGlass.Panel(SurfaceDensity)", frame)
        self.assertNotIn("appearance.PanelOpacity()", frame)
        self.assertNotIn("DrawMatteWash", frame)
        self.assertIn("XaiverFloatingGlass.Control(SurfaceDensity, alpha)", source)
        self.assertIn("XaiverFloatingGlass.Selection(SurfaceDensity)", source)
        self.assertIn("XaiverFloatingGlass.GlyphBackingOpacity", source)
        self.assertIn("DrawOutlinedText", source)
        self.assertIn("NoBackground", source)
        self.assertNotIn("ImGuiStyleVar.Alpha", source)
        self.assertNotIn("FloatingControlDensity", (PLUGIN / "JobCombatOptionsWindow.cs").read_text())
        self.assertNotIn("FloatingControlDensity", (PLUGIN / "XaiverWindowSurface.cs").read_text())
        self.assertIn('ImGui.SliderInt("##FloatingControlDensity"', settings)
        self.assertIn("configuration.FloatingControlDensity = XaiverFloatingGlass.DefaultDensityPercent;", settings)

    def test_no_second_wind_on_four_tank_overlays_without_changing_area_toggle(self):
        overlay = (PLUGIN / "JobCombatOptionsWindow.cs").read_text()
        policy = (ROOT / "src/RotationEngine/PvE/XaiverTankDefensePolicy.cs").read_text()
        self.assertIn("Supported(uint job) => job is 19 or 21 or 32 or 37", policy)
        self.assertIn('if (!XaiverTankDefensePolicy.Supported(row) || !floatingOverlay)\n            AddOption(XaiverJobCombatOption.AllowSelfProtection, "內丹"', overlay)
        self.assertEqual(1, overlay.count('Add("單體／群體", DrawArea);'))
        self.assertIn('area ? "群體" : "單體", !area,', overlay)
        self.assertIn('rotation.TrySetAreaPreference(configuration, row, !area)', overlay)
