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
        self.assertIn('palette.SecondaryBackground, palette.Separator', ui)

    def test_overall_swatch_updates_all_surfaces_and_keeps_saved_appearance(self):
        code = (PLUGIN / "AppearanceCatalog.cs").read_text()
        fn = code.split('internal static XaiverLook ResolveDisplay', 1)[1].split('internal static XaiverLook Resolve', 1)[0]
        for surface in ('Background = background', 'SecondaryBackground = panel', 'Separator = edge', 'TertiaryBackground = hover'):
            self.assertIn(surface, fn)
        ui = (PLUGIN / "SettingsWindow.cs").read_text()
        theme = ui.split('private void DrawThemeSelector()', 1)[1].split('private void DrawMode', 1)[0]
        self.assertIn('AppearanceCatalog.ThemeCardColumns(availableWidth, minimum, gap)', theme)
        for setting in ('TeachingOutlineEnabled', 'TeachingEffectsEnabled', 'TeachingHighlightColor', 'AppearanceDensity ='):
            self.assertNotIn(setting, theme)

    def test_quick_theme_swatches_reuse_the_full_theme_selection(self):
        ui = (PLUGIN / "SettingsWindow.cs").read_text()
        quick = ui.split('var quickSize', 1)[1].split('var minimum', 1)[0]
        for token in ('AppearanceCatalog.PrimaryThemeCount', '##QuickTheme-', 'Select(option)',
                      'quickColumns', 'ImGui.IsItemFocused()', 'palette.Accent'):
            self.assertIn(token, quick)
        self.assertNotIn('AccentColor', quick)

    def test_appearance_has_one_visible_editor_and_keeps_window_settings(self):
        ui = (PLUGIN / "SettingsWindow.cs").read_text()
        status = (PLUGIN / "StatusWindow.cs").read_text()
        plugin = (PLUGIN / "Plugin.cs").read_text()
        self.assertNotIn('DrawTab("顯示", DrawDisplay)', ui)
        self.assertNotIn('("顯示", "主題', ui)
        self.assertIn('DrawTab("視窗與提示", DrawQuickPanelSettings)', ui)
        self.assertIn('DrawAppearanceSettings?.Invoke()', status)
        self.assertIn('statusWindow.DrawAppearanceSettings = settingsWindow.DrawDisplay;', plugin)
