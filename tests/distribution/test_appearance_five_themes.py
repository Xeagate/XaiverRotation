from pathlib import Path
import unittest

PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class FiveThemes(unittest.TestCase):
    def test_one_theme_list_and_two_display_modes(self):
        ui = (PLUGIN / "SettingsWindow.cs").read_text()
        self.assertIn('ImGui.BeginTable("XaiverThemeModes", 2', ui)
        self.assertIn('DrawMode("晝出", AppearanceCatalog.Day)', ui)
        self.assertIn('DrawMode("夜幕", AppearanceCatalog.Night)', ui)
        self.assertNotIn('DrawMode("原版"', ui)
        self.assertNotIn('組內樣式', ui)
        self.assertIn('AppearanceCatalog.Themes', ui)
        self.assertIn('SelectedLook.SecondaryBackground, SelectedLook.Separator', ui)

    def test_overall_swatch_updates_all_surfaces_and_keeps_saved_appearance(self):
        code = (PLUGIN / "AppearanceCatalog.cs").read_text()
        fn = code.split('internal static XaiverLook ResolveDisplay', 1)[1].split('internal static XaiverLook Resolve', 1)[0]
        for surface in ('Background = background', 'SecondaryBackground = panel', 'Separator = edge', 'TertiaryBackground = hover'):
            self.assertIn(surface, fn)
        ui = (PLUGIN / "SettingsWindow.cs").read_text()
        theme = ui.split('private void DrawThemeSelector()', 1)[1].split('private void DrawMode', 1)[0]
        self.assertIn('精緻金屬玻璃', theme)
        for setting in ('TeachingOutlineEnabled', 'TeachingEffectsEnabled', 'TeachingHighlightColor', 'AppearanceDensity ='):
            self.assertNotIn(setting, theme)
