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

    def test_custom_accent_does_not_replace_themes_surfaces(self):
        code = (PLUGIN / "AppearanceCatalog.cs").read_text()
        fn = code.split('internal static XaiverLook ResolveDisplay', 1)[1].split('internal static XaiverLook Resolve', 1)[0]
        self.assertIn('return look with { Accent', fn)
        for surface in ('Background =', 'Separator =', 'TertiaryBackground ='):
            self.assertNotIn(surface, fn)
